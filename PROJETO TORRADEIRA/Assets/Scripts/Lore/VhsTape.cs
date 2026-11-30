using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Fitas VHS colecionaveis com a historia do laboratorio (lore: "os viajantes apagados").
// 6 fitas espalhadas pela cena Principal (posicoes fixas, sorteadas sempre igual a partir do NavMesh).
// Ao pegar, a fita toca numa TV de tubo (texto digitado + chiado). As pegas ficam no save.
// No album, a tecla V abre a lista de fitas para rever.
public class VhsTape : MonoBehaviour, IInteractable
{
    public struct Tape { public string title; public string[] lines; }

    public static readonly Tape[] Tapes =
    {
        new Tape { title = "FITA 1 — KODAK, 1975", lines = new[] {
            "Teste número 12 do sensor. A imagem tem cem por cem pontos.",
            "Na terceira gravação apareceu uma silhueta no canto da sala.",
            "Não havia ninguém no laboratório além de mim.",
            "Anotei como ruído. Só ruído. — S. Sasson" } },
        new Tape { title = "FITA 2 — VIAGEM Nº 1", lines = new[] {
            "Registro do laboratório, 2026. Primeira viagem.",
            "O voluntário chegou em 1975 às 03:12. A imagem estava limpa.",
            "Às 03:40 o sinal ficou cheio de chiado. Depois, nada.",
            "Ninguém lembra o nome dele. Nem eu. Isso não é normal." } },
        new Tape { title = "FITA 3 — VIAGEM Nº 4: PAMPLONA", lines = new[] {
            "Pamplona disse que alguém estava fotografando ELE.",
            "Disse que ouvia passos iguais aos dele, um segundo atrasados.",
            "A última foto que ele mandou mostra dois Pamplonas.",
            "Um deles não tem rosto." } },
        new Tape { title = "FITA 4 — CÂMERA DE SEGURANÇA", lines = new[] {
            "Câmera 2, corredor leste. Gravação contínua.",
            "Uma figura de jaleco atravessa o quadro sem fazer sombra.",
            "Ela para na frente da câmera. A fita salta 14 segundos.",
            "Quando volta, o corredor está vazio. As portas, abertas." } },
        new Tape { title = "FITA 5 — CONFISSÃO", lines = new[] {
            "Se você achou esta fita, eu te devo uma explicação.",
            "Os viajantes que eu perdi não morreram. Foram apagados do tempo.",
            "O que sobra deles anda pelo laboratório. Junto. Com raiva.",
            "Ele não te caça. Ele quer ser lembrado." } },
        new Tape { title = "FITA 6 — A ÚLTIMA FOTO", lines = new[] {
            "Uma foto digital guarda um instante para sempre.",
            "Se o protótipo for montado, cada instante volta a existir.",
            "Talvez eles voltem a existir também. Talvez o Pamplona volte.",
            "Termine a missão. Por eles. E, sim… por mim." } },
    };

    public static readonly HashSet<int> Collected = new HashSet<int>();
    public static int CollectedCount => Collected.Count;

    private int index;
    private float spin;

    public bool CanInteract() => !Collected.Contains(index) && !RadioMessageUI.CameraOpen;
    public string GetInteractionMessage() => string.Empty;

    public void Interact()
    {
        if (Collected.Contains(index)) return;
        Collected.Add(index);
        VhsViewer.Play(index);
        gameObject.SetActive(false);
    }

    private void Update()
    {
        spin += Time.deltaTime * 40f;
        transform.localRotation = Quaternion.Euler(0f, spin, 0f);
    }

    // ---------- Espalhar na cena ----------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => { if (s.name == "Principal") Spawn(); };
        if (SceneManager.GetActiveScene().name == "Principal") Spawn();
    }

    // Chamado pelo GameSave ao carregar.
    public static void Restore(IEnumerable<int> ids)
    {
        Collected.Clear();
        foreach (int i in ids) Collected.Add(i);
        foreach (VhsTape t in FindObjectsByType<VhsTape>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            t.gameObject.SetActive(!Collected.Contains(t.index));
    }

    private static void Spawn()
    {
        if (FindFirstObjectByType<VhsTape>() != null) return;
        if (!GameSave.Continuing) Collected.Clear();
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        if (tri.indices.Length == 0) return;
        Random.State saved = Random.state;
        Random.InitState(1975);   // sempre os mesmos lugares (o save depende disso)
        List<Vector3> used = new List<Vector3>();
        for (int i = 0, attempt = 0; i < Tapes.Length && attempt < 600; attempt++)
        {
            int t = Random.Range(0, tri.indices.Length / 3) * 3;
            Vector3 a = tri.vertices[tri.indices[t]], b = tri.vertices[tri.indices[t + 1]], c = tri.vertices[tri.indices[t + 2]];
            float r1 = Random.value, r2 = Random.value;
            if (r1 + r2 > 1f) { r1 = 1f - r1; r2 = 1f - r2; }
            Vector3 p = a + (b - a) * r1 + (c - a) * r2;
            bool close = false;
            foreach (Vector3 u in used) if ((u - p).sqrMagnitude < 15f * 15f) { close = true; break; }
            if (close) continue;
            used.Add(p);
            Make(i, p + Vector3.up * 0.25f);
            i++;
        }
        Random.state = saved;
    }

    private static void Make(int index, Vector3 pos)
    {
        GameObject root = new GameObject("VhsTape_" + (index + 1));
        root.transform.position = pos;
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.transform.SetParent(root.transform, false);
        body.transform.localScale = new Vector3(0.19f, 0.025f, 0.1f);
        body.GetComponent<Renderer>().material.color = new Color(0.06f, 0.06f, 0.06f);
        GameObject label = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(label.GetComponent<Collider>());
        label.transform.SetParent(root.transform, false);
        label.transform.localScale = new Vector3(0.12f, 0.027f, 0.05f);
        label.GetComponent<Renderer>().material.color = new Color(0.92f, 0.9f, 0.84f);
        // Area de clique maior que a fita.
        BoxCollider hit = root.AddComponent<BoxCollider>();
        hit.size = new Vector3(0.4f, 0.3f, 0.4f);
        VhsTape tape = root.AddComponent<VhsTape>();
        tape.index = index;
        Light glow = root.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.range = 1.2f;
        glow.intensity = 0.6f;
        glow.color = new Color(0.9f, 0.85f, 0.7f);
        glow.shadows = LightShadows.None;
        root.SetActive(!Collected.Contains(index));
    }
}

// TV de tubo que "toca" a fita: titulo, linhas digitadas, chiado e contador de fitas.
public class VhsViewer : MonoBehaviour
{
    public static bool IsOpen => instance != null;
    private static VhsViewer instance;

    private TextMeshProUGUI title, body, footer;
    private CanvasGroup group;
    private AudioSource sfx;
    private int index;
    private bool library, typing;
    private int libSel;
    private float prevScale;

    public static void Play(int tapeIndex)
    {
        if (instance != null) Destroy(instance.gameObject);
        instance = new GameObject("VhsViewer").AddComponent<VhsViewer>();
        instance.Build();
        instance.StartCoroutine(instance.PlayTape(tapeIndex));
    }

    // Lista das fitas ja encontradas (aberta pelo album com V).
    public static void OpenLibrary()
    {
        if (instance != null || VhsTape.CollectedCount == 0) return;
        instance = new GameObject("VhsViewer").AddComponent<VhsViewer>();
        instance.Build();
        instance.ShowLibrary();
    }

    private void Build()
    {
        prevScale = Time.timeScale;
        Time.timeScale = 0f;
        Canvas c = gameObject.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 31400;
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.matchWidthOrHeight = 0.5f;
        group = gameObject.AddComponent<CanvasGroup>();
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.ignoreListenerPause = true;
        sfx.spatialBlend = 0f;
        RectTransform root = (RectTransform)transform;
        Image bg = Img(root, new Color(0.01f, 0.012f, 0.01f, 0.97f));
        bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one;
        bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;
        Image screen = Img(root, new Color(0.08f, 0.1f, 0.09f, 1f));
        screen.rectTransform.anchorMin = screen.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        screen.rectTransform.sizeDelta = new Vector2(1300f, 760f);
        title = Text(root, 34f, new Vector2(0f, 300f), TextAlignmentOptions.Center, new Color(0.9f, 0.95f, 0.9f));
        body = Text(root, 32f, new Vector2(0f, 20f), TextAlignmentOptions.TopLeft, new Color(0.85f, 0.92f, 0.85f));
        body.rectTransform.sizeDelta = new Vector2(1160f, 480f);
        body.textWrappingMode = TextWrappingModes.Normal;
        footer = Text(root, 22f, new Vector2(0f, -330f), TextAlignmentOptions.Center, new Color(0.55f, 0.6f, 0.55f));
        if (Resources.Load<LoadingScreenArt>("LoadingScreenArt") is LoadingScreenArt art && art.radioStatic != null)
        {
            sfx.clip = art.radioStatic;
            sfx.loop = true;
            sfx.volume = 0.08f;
            sfx.Play();
        }
    }

    private IEnumerator PlayTape(int i)
    {
        index = i;
        library = false;
        typing = true;
        VhsTape.Tape t = VhsTape.Tapes[i];
        title.text = "► PLAY   " + Localization.T(t.title);
        footer.text = string.Format(Localization.T("FITAS {0}/{1}"), VhsTape.CollectedCount, VhsTape.Tapes.Length) + "      " + Localization.T("[ENTER] continuar");
        body.text = string.Empty;
        AudioClip click = Resources.Load<LoadingScreenArt>("LoadingScreenArt")?.tapeClick;
        if (click != null) sfx.PlayOneShot(click, 0.8f);
        string all = string.Empty;
        foreach (string line in t.lines)
        {
            string l = Localization.T(line);
            for (int c = 1; c <= l.Length; c++)
            {
                body.text = all + l.Substring(0, c);
                if (Skip()) { c = l.Length; }
                for (float w = 0f; w < 0.025f; w += Time.unscaledDeltaTime) yield return null;
            }
            all += l + "\n\n";
            body.text = all;
            for (float w = 0f; w < 0.5f && !Skip(); w += Time.unscaledDeltaTime) yield return null;
        }
        typing = false;
    }

    private void ShowLibrary()
    {
        library = true;
        title.text = Localization.T("FITAS ENCONTRADAS");
        footer.text = Localization.T("[↑↓] escolher   [ENTER] assistir   [ESC] voltar");
        RefreshLibrary();
    }

    private void RefreshLibrary()
    {
        var sb = new System.Text.StringBuilder();
        int k = 0;
        for (int i = 0; i < VhsTape.Tapes.Length; i++)
        {
            bool have = VhsTape.Collected.Contains(i);
            string name = have ? Localization.T(VhsTape.Tapes[i].title) : Localization.T("— FITA NÃO ENCONTRADA —");
            sb.Append(have && k == libSel ? "▶ " : "   ").Append(have ? name : "<color=#555555>" + name + "</color>").Append('\n');
            if (have) k++;
        }
        body.text = sb.ToString();
    }

    private static bool Skip()
    {
        Keyboard k = Keyboard.current;
        Gamepad g = Gamepad.current;
        return (k != null && (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) || (g != null && g.buttonSouth.wasPressedThisFrame);
    }

    private void Update()
    {
        Keyboard k = Keyboard.current;
        Gamepad g = Gamepad.current;
        bool back = (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame);
        if (library)
        {
            List<int> owned = new List<int>();
            for (int i = 0; i < VhsTape.Tapes.Length; i++) if (VhsTape.Collected.Contains(i)) owned.Add(i);
            bool up = (k != null && k.upArrowKey.wasPressedThisFrame) || (g != null && g.dpad.up.wasPressedThisFrame);
            bool down = (k != null && k.downArrowKey.wasPressedThisFrame) || (g != null && g.dpad.down.wasPressedThisFrame);
            if (up) { libSel = (libSel + owned.Count - 1) % owned.Count; RefreshLibrary(); }
            if (down) { libSel = (libSel + 1) % owned.Count; RefreshLibrary(); }
            if (Skip() && owned.Count > 0) StartCoroutine(PlayTape(owned[libSel]));
            if (back) Close();
            return;
        }
        if (!typing && (Skip() || back)) Close();
    }

    private void Close()
    {
        Time.timeScale = prevScale > 0f ? prevScale : 1f;
        instance = null;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (instance == this) { instance = null; Time.timeScale = prevScale > 0f ? prevScale : 1f; }
    }

    private static Image Img(RectTransform p, Color c)
    {
        Image i = new GameObject("Image", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        i.transform.SetParent(p, false);
        i.color = c;
        i.raycastTarget = false;
        return i;
    }

    private static TextMeshProUGUI Text(RectTransform p, float size, Vector2 pos, TextAlignmentOptions align, Color color)
    {
        TextMeshProUGUI t = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(p, false);
        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        if (art != null && art.font != null) t.font = art.font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(1200f, 60f);
        r.anchoredPosition = pos;
        return t;
    }
}
