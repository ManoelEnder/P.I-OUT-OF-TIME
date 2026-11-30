using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Barulho que distrai: o jogador arremessa um parafuso/peca de metal (tecla G ou seta esquerda do controle).
// Ao bater no chao faz barulho e o Enemy vai investigar o ponto (se estiver no raio).
// Cargas limitadas que recarregam; objetos reaproveitados (pool).
public class NoiseThrower : MonoBehaviour
{
    public static int MaxCharges = 3;
    public static float RechargeSeconds = 40f;
    public static float Cooldown = 1.2f;
    public static float NoiseRadius = 16f;

    private int charges;
    private float rechargeAt, nextThrow, hudUntil;
    private readonly Queue<Rigidbody> pool = new Queue<Rigidbody>();
    private TextMeshProUGUI hud;
    private static AudioClip clank;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => Install();
        Install();
    }

    private static void Install()
    {
        PlayerMovement p = FindFirstObjectByType<PlayerMovement>();
        if (p != null && p.GetComponent<NoiseThrower>() == null) p.gameObject.AddComponent<NoiseThrower>();
    }

    private void Start()
    {
        charges = MaxCharges;
        for (int i = 0; i < MaxCharges; i++) pool.Enqueue(Make());
    }

    private void Update()
    {
        if (charges < MaxCharges && Time.time >= rechargeAt)
        {
            charges++;
            rechargeAt = Time.time + RechargeSeconds;
        }
        if (hud != null) hud.alpha = Mathf.MoveTowards(hud.alpha, Time.time < hudUntil ? 1f : 0f, Time.deltaTime * 3f);

        bool blocked = PauseMenu.IsPaused || DefeatController.IsDefeated || PlayerHiding.IsHidden || RadioMessageUI.CameraOpen || Time.timeScale <= 0f;
        if (blocked || !GameInput.Pressed(GameInput.Throw) || Time.time < nextThrow) return;
        if (charges <= 0) { ShowHud(); return; }
        Throw();
    }

    private void Throw()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        charges--;
        if (charges < MaxCharges && rechargeAt < Time.time) rechargeAt = Time.time + RechargeSeconds;
        nextThrow = Time.time + Cooldown;
        Rigidbody rb = pool.Count > 0 ? pool.Dequeue() : Make();
        rb.gameObject.SetActive(true);
        rb.transform.position = cam.transform.position + cam.transform.forward * 0.6f + Vector3.down * 0.2f;
        rb.linearVelocity = cam.transform.forward * 11f + Vector3.up * 2.5f;
        rb.angularVelocity = Random.insideUnitSphere * 10f;
        rb.GetComponent<NoiseObject>().Arm(this);
        ShowHud();
    }

    public void Return(Rigidbody rb)
    {
        rb.gameObject.SetActive(false);
        pool.Enqueue(rb);
    }

    private Rigidbody Make()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "PecaBarulho";
        go.transform.localScale = new Vector3(0.06f, 0.06f, 0.12f);
        Renderer r = go.GetComponent<Renderer>();
        r.material.color = new Color(0.55f, 0.55f, 0.52f);
        Rigidbody rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.3f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        go.AddComponent<NoiseObject>();
        go.SetActive(false);
        return rb;
    }

    public static void PlayClank(Vector3 at)
    {
        if (clank == null) clank = BuildClank();
        AudioSource.PlayClipAtPoint(clank, at, 0.9f);
    }

    // Metal batendo e quicando no chao.
    private static AudioClip BuildClank()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.7f);
        float[] d = new float[n];
        float[] hits = { 0f, 0.16f, 0.27f, 0.34f };
        float[] amp = { 1f, 0.45f, 0.25f, 0.12f };
        for (int h = 0; h < hits.Length; h++)
        {
            int s0 = (int)(hits[h] * rate);
            for (int i = s0; i < n; i++)
            {
                float t = (i - s0) / (float)rate;
                float v = Mathf.Sin(2f * Mathf.PI * 1830f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 2710f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 4410f * t) * 0.2f;
                d[i] += v * Mathf.Exp(-t * 30f) * amp[h] * 0.6f;
            }
        }
        AudioClip c = AudioClip.Create("MetalBatendo", n, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }

    // Contador discreto: losangos cheios/vazios + quanto falta, aparece ao arremessar.
    private void ShowHud()
    {
        hudUntil = Time.time + 2f;
        if (hud == null)
        {
            GameObject go = new GameObject("HudBarulho", typeof(RectTransform));
            Canvas c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 70;
            CanvasScaler cs = go.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920, 1080);
            hud = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            hud.transform.SetParent(go.transform, false);
            LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
            if (art != null && art.font != null) hud.font = art.font;
            hud.fontSize = 26f;
            hud.alignment = TextAlignmentOptions.BottomLeft;
            hud.raycastTarget = false;
            RectTransform r = hud.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = Vector2.zero;
            r.anchoredPosition = new Vector2(96f, 60f);
            r.sizeDelta = new Vector2(500f, 40f);
            hud.alpha = 0f;
        }
        hud.text = new string('◆', charges) + "<color=#555555>" + new string('◇', MaxCharges - charges) + "</color>";
    }
}

public class NoiseObject : MonoBehaviour
{
    private NoiseThrower owner;
    private bool noisy;
    private float returnAt;

    public void Arm(NoiseThrower o)
    {
        owner = o;
        noisy = true;
        returnAt = Time.time + 6f;
    }

    private void OnCollisionEnter(Collision c)
    {
        if (!noisy || c.collider.GetComponentInParent<PlayerMovement>() != null) return;
        noisy = false;
        NoiseThrower.PlayClank(transform.position);
        foreach (TemporalEraserController e in FindObjectsByType<TemporalEraserController>(FindObjectsSortMode.None))
            e.HearNoise(transform.position, NoiseThrower.NoiseRadius);
    }

    private void Update()
    {
        if (owner != null && Time.time > returnAt)
            owner.Return(GetComponent<Rigidbody>());
    }
}
