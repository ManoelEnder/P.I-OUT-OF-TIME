using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum HideKind { Closet, UnderTable }

// Esconderijo (armario ou embaixo da mesa). Clique para entrar/sair.
// O Enemy perde o jogador se nao o viu entrando; se viu, vem conferir e pode abrir (chance pela dificuldade).
// Os esconderijos sao criados sozinhos na cena Principal a partir dos moveis (nome + tamanho).
public class HidingSpot : MonoBehaviour, IInteractable, IInteractionAnchor
{
    public HideKind kind;
    public Vector3 EntryPoint { get; private set; }

    private Bounds bounds;

    public void Setup(HideKind k, Bounds b)
    {
        kind = k;
        bounds = b;
    }

    public Vector3 HidePoint => kind == HideKind.Closet
        ? new Vector3(bounds.center.x, bounds.min.y + 1.5f, bounds.center.z)
        : new Vector3(bounds.center.x, bounds.min.y + 0.45f, bounds.center.z);

    public bool CanInteract() => !PlayerHiding.IsHidden && !DefeatController.IsDefeated && !RadioMessageUI.CameraOpen;
    public string GetInteractionMessage() => string.Empty;

    public void Interact()
    {
        PlayerMovement p = FindFirstObjectByType<PlayerMovement>();
        if (p == null) return;
        Vector3 from = p.transform.position;
        Vector3 dir = from - bounds.center;
        dir.y = 0f;
        float reach = Mathf.Max(bounds.extents.x, bounds.extents.z) + 0.6f;
        EntryPoint = new Vector3(bounds.center.x, from.y, bounds.center.z) + dir.normalized * reach;
        PlayerHiding.Enter(this, p);
    }

    public Vector3 IconPosition(Vector3 viewer)
    {
        Vector3 dir = viewer - bounds.center;
        dir.y = 0f;
        Vector3 face = bounds.center + dir.normalized * Mathf.Min(bounds.extents.x, bounds.extents.z);
        face.y = kind == HideKind.Closet ? bounds.min.y + 1.2f : bounds.max.y + 0.1f;
        return face;
    }

    // O Enemy abriu: o jogador e pego.
    public void RevealedByEnemy()
    {
        if (PlayerHiding.Spot != this) return;
        PlayerHiding.ForceExit();
        DefeatController d = FindFirstObjectByType<DefeatController>();
        if (d != null) d.TriggerDefeat();
    }

    // ---------- Criacao automatica ----------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => { if (s.name == "Principal") CreateSpots(); };
        if (SceneManager.GetActiveScene().name == "Principal") CreateSpots();
    }

    private static readonly string[] ClosetNames = { "closet", "armario", "armário", "wardrobe", "locker", "cabinet" };
    private static readonly string[] TableNames = { "table", "mesa", "desk", "bench", "bancada" };

    private static void CreateSpots()
    {
        if (FindFirstObjectByType<HidingSpot>() != null) return;
        int count = 0;
        foreach (Collider col in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (count >= 16 || col.isTrigger) continue;
            Transform t = col.attachedRigidbody != null ? col.attachedRigidbody.transform : col.transform;
            Transform root = t;
            while (root.parent != null && root.parent.GetComponent<Collider>() == null && root.parent.childCount < 8) root = root.parent;
            if (root.GetComponentInChildren<HidingSpot>() != null || root.GetComponentInParent<IInteractable>() != null) continue;
            string n = root.name.ToLowerInvariant();
            bool closet = Matches(n, ClosetNames), table = Matches(n, TableNames);
            if (!closet && !table) continue;
            Renderer[] rs = root.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            Vector3 s = b.size;
            if (closet && s.y > 1.5f && Mathf.Max(s.x, s.z) > 0.7f && Mathf.Min(s.x, s.z) > 0.35f)
                root.gameObject.AddComponent<HidingSpot>().Setup(HideKind.Closet, b);
            else if (table && s.y > 0.6f && s.y < 1.2f && s.x * s.z > 0.6f)
                root.gameObject.AddComponent<HidingSpot>().Setup(HideKind.UnderTable, b);
            else continue;
            count++;
        }
    }

    private static bool Matches(string n, string[] keys)
    {
        foreach (string k in keys) if (n.Contains(k)) return true;
        return false;
    }
}

// Estado do jogador escondido: camera vai para dentro do esconderijo, movimento trava,
// o som fica abafado, respiracao baixa, e a visao fica entre frestas.
public class PlayerHiding : MonoBehaviour
{
    public static bool IsHidden => current != null && current.hidden;
    public static HidingSpot Spot => current != null ? current.spot : null;

    private static PlayerHiding current;
    private HidingSpot spot;
    private PlayerMovement player;
    private bool hidden, moving;
    private Vector3 savedPos;
    private Quaternion savedRot;
    private float enteredAt;
    private GameObject overlay;
    private AudioLowPassFilter muffle;
    private AudioSource breath;

    public static void Enter(HidingSpot s, PlayerMovement p)
    {
        if (IsHidden) return;
        if (current == null) current = p.gameObject.AddComponent<PlayerHiding>();
        current.player = p;
        current.StartCoroutine(current.EnterRoutine(s));
    }

    public static void ForceExit()
    {
        if (current == null || !current.hidden) return;
        current.StopAllCoroutines();
        current.Restore(current.spot.EntryPoint);
    }

    public static void Clear()
    {
        if (current != null && current.hidden) ForceExit();
    }

    private IEnumerator EnterRoutine(HidingSpot s)
    {
        spot = s;
        moving = true;
        enteredAt = Time.time;

        // Se o Enemy esta te vendo (ou perseguindo perto) agora, ele viu voce entrar.
        TemporalEraserController enemy = FindFirstObjectByType<TemporalEraserController>();
        TemporalEraserVision vision = enemy != null ? enemy.GetComponent<TemporalEraserVision>() : null;
        bool seen = false;
        if (enemy != null)
            seen = (vision != null && vision.CanSeePlayer()) ||
                   (enemy.IsChasing && Vector3.Distance(enemy.transform.position, transform.position) < 14f);
        hidden = true;

        player.enabled = false;
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        savedPos = transform.position;
        savedRot = transform.rotation;

        Transform cam = Camera.main != null ? Camera.main.transform : transform;
        float eye = cam.position.y - transform.position.y;
        Vector3 target = s.HidePoint - Vector3.up * eye;
        Vector3 look = s.EntryPoint - s.HidePoint;
        look.y = 0f;
        Quaternion rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : transform.rotation;
        yield return Move(transform.position, target, transform.rotation, rot, 0.35f);

        overlay = BuildOverlay(s.kind);
        AudioListener l = FindFirstObjectByType<AudioListener>();
        if (l != null)
        {
            muffle = l.GetComponent<AudioLowPassFilter>();
            if (muffle == null) muffle = l.gameObject.AddComponent<AudioLowPassFilter>();
            muffle.enabled = true;
            muffle.cutoffFrequency = 1400f;
        }
        PlayBreath(true);
        moving = false;
        if (enemy != null) enemy.OnPlayerHid(s, seen);
    }

    private void Update()
    {
        if (!hidden || moving || DefeatController.IsDefeated) return;
        if (Time.time - enteredAt > 0.6f && GameInput.Pressed(GameInput.Interact))
            StartCoroutine(ExitRoutine());
    }

    private IEnumerator ExitRoutine()
    {
        moving = true;
        if (overlay != null) Destroy(overlay);
        Vector3 to = spot.EntryPoint;
        to.y = savedPos.y;
        yield return Move(transform.position, to, transform.rotation, transform.rotation, 0.3f);
        Restore(to);
    }

    private void Restore(Vector3 pos)
    {
        if (overlay != null) Destroy(overlay);
        if (muffle != null) { muffle.cutoffFrequency = 22000f; muffle.enabled = false; }
        PlayBreath(false);
        transform.position = new Vector3(pos.x, savedPos.y, pos.z);
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = true;
        player.enabled = true;
        Physics.SyncTransforms();
        hidden = false;
        moving = false;
        spot = null;
    }

    private IEnumerator Move(Vector3 a, Vector3 b, Quaternion ra, Quaternion rb, float time)
    {
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / time);
            transform.SetPositionAndRotation(Vector3.Lerp(a, b, k), Quaternion.Slerp(ra, rb, k));
            yield return null;
        }
        transform.SetPositionAndRotation(b, rb);
    }

    // Frestas do armario (ripas) ou o tampo da mesa escurecendo em cima.
    private static GameObject BuildOverlay(HideKind kind)
    {
        GameObject go = new GameObject("VisaoEscondido", typeof(RectTransform));
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 40;
        CanvasScaler cs = go.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        RectTransform root = (RectTransform)go.transform;
        if (kind == HideKind.Closet)
        {
            for (int i = 0; i < 9; i++)
            {
                Image slat = Bar(root, new Color(0.02f, 0.02f, 0.02f, 0.96f));
                slat.rectTransform.anchorMin = new Vector2(0f, i / 9f);
                slat.rectTransform.anchorMax = new Vector2(1f, i / 9f + 0.08f);
            }
        }
        else
        {
            Image top = Bar(root, new Color(0.02f, 0.02f, 0.02f, 0.97f));
            top.rectTransform.anchorMin = new Vector2(0f, 0.62f);
            top.rectTransform.anchorMax = Vector2.one;
        }
        Image edges = Bar(root, new Color(0f, 0f, 0f, 0.35f));
        edges.rectTransform.anchorMin = Vector2.zero;
        edges.rectTransform.anchorMax = Vector2.one;
        return go;
    }

    private static Image Bar(RectTransform parent, Color c)
    {
        Image i = new GameObject("Faixa", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        i.transform.SetParent(parent, false);
        i.color = c;
        i.raycastTarget = false;
        i.rectTransform.offsetMin = i.rectTransform.offsetMax = Vector2.zero;
        return i;
    }

    private void PlayBreath(bool on)
    {
        if (!on) { if (breath != null) breath.Stop(); return; }
        if (breath == null)
        {
            breath = gameObject.AddComponent<AudioSource>();
            breath.loop = true;
            breath.spatialBlend = 0f;
            breath.bypassListenerEffects = true;
            breath.clip = BuildBreath();
        }
        breath.volume = 0.25f;
        breath.Play();
    }

    // Respiracao contida (ruido filtrado em ciclo lento), em loop.
    private static AudioClip BuildBreath()
    {
        const int rate = 44100;
        int n = rate * 3;
        float[] d = new float[n];
        var r = new System.Random(8);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = (float)i / rate;
            float cycle = Mathf.Repeat(x / 1.5f, 1f);
            float env = Mathf.Pow(Mathf.Sin(cycle * Mathf.PI), 2f) * (cycle < 0.45f ? 1f : 0.6f);
            lp += ((float)(r.NextDouble() * 2 - 1) - lp) * 0.08f;
            d[i] = lp * env * 0.5f;
        }
        AudioClip c = AudioClip.Create("RespiracaoEscondido", n, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }
}
