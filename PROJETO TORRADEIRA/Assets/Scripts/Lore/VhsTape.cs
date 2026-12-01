using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class VhsTape : MonoBehaviour, IInteractable
{
    public struct Tape { public string title; public string[] lines; }

    public static readonly Tape[] Tapes =
    {
        new Tape { title = "FITA 1: KODAK, 1975", lines = new[] {
            "Teste número 12 do sensor. A imagem tem cem por cem pontos.",
            "Na terceira gravação apareceu uma silhueta no canto da sala.",
            "Não havia ninguém no laboratório além de mim.",
            "Anotei como ruído. Só ruído. — S. Sasson" } },
        new Tape { title = "FITA 2: VIAGEM Nº 1", lines = new[] {
            "Registro do laboratório, 2026. Primeira viagem.",
            "O voluntário chegou em 1975 às 03:12. A imagem estava limpa.",
            "Às 03:40 o sinal ficou cheio de chiado. Depois, nada.",
            "Ninguém lembra o nome dele. Nem eu. Isso não é normal." } },
        new Tape { title = "FITA 3: VIAGEM Nº 4: PAMPLONA", lines = new[] {
            "Pamplona disse que alguém estava fotografando ELE.",
            "Disse que ouvia passos iguais aos dele, um segundo atrasados.",
            "A última foto que ele mandou mostra dois Pamplonas.",
            "Um deles não tem rosto." } },
        new Tape { title = "FITA 4: CÂMERA DE SEGURANÇA", lines = new[] {
            "Câmera 2, corredor leste. Gravação contínua.",
            "Uma figura de jaleco atravessa o quadro sem fazer sombra.",
            "Ela para na frente da câmera. A fita salta 14 segundos.",
            "Quando volta, o corredor está vazio. As portas, abertas." } },
        new Tape { title = "FITA 5: CONFISSÃO", lines = new[] {
            "Se você achou esta fita, eu te devo uma explicação.",
            "Os viajantes que eu perdi não morreram. Foram apagados do tempo.",
            "O que sobra deles anda pelo laboratório. Junto. Com raiva.",
            "Ele não te caça. Ele quer ser lembrado." } },
        new Tape { title = "FITA 6: A ÚLTIMA FOTO", lines = new[] {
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => { if (s.name == "Principal") Spawn(); };
        if (SceneManager.GetActiveScene().name == "Principal") Spawn();
    }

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
        Random.InitState(1975);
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

public class VhsViewer : MonoBehaviour
{
    public static bool IsOpen => instance != null;
    private static VhsViewer instance;

    private const float P = 5f;
    private const int TvW = 236, TvH = 150, DeckW = 200, DeckH = 24;
    private static readonly Color Osd = new Color(0.92f, 0.94f, 0.9f);
    private static readonly Color OsdDim = new Color(0.55f, 0.58f, 0.55f);
    private static readonly int[,] Bayer = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };
    private static Texture2D tvTex, deckTex;

    private TextMeshProUGUI mode, title, body, counter, tapeCount, deckText;
    private string bodyText = string.Empty;
    private RawImage led;
    private CanvasGroup screenGroup;
    private AudioSource sfx, motor;
    private int index;
    private bool library, typing, playing;
    private int libSel;
    private float prevScale, playStart;

    public static void Play(int tapeIndex)
    {
        if (instance != null) Destroy(instance.gameObject);
        instance = new GameObject("VhsViewer").AddComponent<VhsViewer>();
        instance.Build();
        instance.StartCoroutine(instance.PlayTape(tapeIndex));
    }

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
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.ignoreListenerPause = true;
        sfx.spatialBlend = 0f;
        motor = gameObject.AddComponent<AudioSource>();
        motor.ignoreListenerPause = true;
        motor.spatialBlend = 0f;
        motor.loop = true;
        motor.clip = Resources.Load<AudioClip>("Sfx/vhs_motor");
        motor.volume = 0f;

        RectTransform root = (RectTransform)transform;
        Image bg = Img(root, new Color(0f, 0f, 0f, 0.9f));
        bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one;
        bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;

        Vector2 tvPos = new Vector2(0f, 70f);
        Raw(root, TvTexture(), new Vector2(TvW * P, TvH * P), tvPos);
        Raw(root, DeckTexture(), new Vector2(DeckW * P, DeckH * P), new Vector2(0f, tvPos.y - TvH * P * 0.5f - DeckH * P * 0.5f - 2f * P));

        float left = tvPos.x - TvW * P * 0.5f, bottom = tvPos.y - TvH * P * 0.5f;
        Rect scr = new Rect(left + 16f * P, bottom + 18f * P, 152f * P, 114f * P);
        RectTransform screen = new GameObject("Tela", typeof(RectTransform)).GetComponent<RectTransform>();
        screen.SetParent(root, false);
        screen.anchorMin = screen.anchorMax = new Vector2(0.5f, 0.5f);
        screen.sizeDelta = scr.size;
        screen.anchoredPosition = scr.center;
        screenGroup = screen.gameObject.AddComponent<CanvasGroup>();
        screenGroup.alpha = 0f;

        float pad = 6f * P;
        mode = Text(screen, 40f, TextAlignmentOptions.TopLeft, Osd, new Vector2(pad, -pad), new Vector2(scr.width - pad * 2f, 50f), new Vector2(0f, 1f));
        title = Text(screen, 28f, TextAlignmentOptions.TopLeft, OsdDim, new Vector2(pad, -pad - 52f), new Vector2(scr.width - pad * 2f, 40f), new Vector2(0f, 1f));
        body = Text(screen, 30f, TextAlignmentOptions.TopLeft, Osd, new Vector2(pad, -pad - 112f), new Vector2(scr.width - pad * 2f, scr.height - 200f), new Vector2(0f, 1f));
        body.textWrappingMode = TextWrappingModes.Normal;
        body.lineSpacing = 10f;
        tapeCount = Text(screen, 26f, TextAlignmentOptions.BottomLeft, OsdDim, new Vector2(pad, pad), new Vector2(400f, 36f), new Vector2(0f, 0f));
        counter = Text(screen, 26f, TextAlignmentOptions.BottomRight, OsdDim, new Vector2(-pad, pad), new Vector2(400f, 36f), new Vector2(1f, 0f));

        Vector2 deckCenter = new Vector2(0f, tvPos.y - TvH * P * 0.5f - DeckH * P * 0.5f - 2f * P);
        deckText = Text(root, 26f, TextAlignmentOptions.Center, GameSettings.Accent, deckCenter + new Vector2(59f * P, 0f), new Vector2(56f * P, 12f * P), new Vector2(0.5f, 0.5f));
        led = Raw(root, Pixel(), new Vector2(2f * P, 2f * P), new Vector2(left + 222f * P, bottom + 14f * P));
        led.color = GameSettings.Accent;
    }

    private IEnumerator PowerOn()
    {
        float[] steps = { 0.35f, 0.1f, 0.7f, 0.5f, 1f };
        foreach (float s in steps)
        {
            screenGroup.alpha = s;
            for (float w = 0f; w < 0.04f; w += Time.unscaledDeltaTime) yield return null;
        }
    }

    private IEnumerator PlayTape(int i)
    {
        index = i;
        library = false;
        typing = true;
        playing = true;
        VhsTape.Tape t = VhsTape.Tapes[i];
        mode.text = "PLAY ►";
        title.text = Localization.T(t.title);
        tapeCount.text = string.Format(Localization.T("FITAS {0}/{1}"), VhsTape.CollectedCount, VhsTape.Tapes.Length);
        deckText.text = "PLAY";
        bodyText = string.Empty;
        Play("vhs_insert", 0.8f);
        for (float w = 0f; w < 0.9f; w += Time.unscaledDeltaTime) yield return null;
        if (motor.clip != null && !motor.isPlaying) motor.Play();
        StartCoroutine(FadeMotor(0.22f));
        yield return PowerOn();
        playStart = Time.unscaledTime;

        string all = string.Empty;
        foreach (string line in t.lines)
        {
            string l = Localization.T(line);
            Play("vhs_line", 0.5f);
            for (int c = 1; c <= l.Length; c++)
            {
                bodyText = all + l.Substring(0, c);
                if (Skip()) { c = l.Length; }
                for (float w = 0f; w < 0.028f; w += Time.unscaledDeltaTime) yield return null;
            }
            all += l + "\n\n";
            bodyText = all;
            for (float w = 0f; w < 0.55f && !Skip(); w += Time.unscaledDeltaTime) yield return null;
        }
        typing = false;
    }

    private IEnumerator FadeMotor(float target)
    {
        float from = motor.volume;
        for (float w = 0f; w < 0.4f; w += Time.unscaledDeltaTime)
        {
            motor.volume = Mathf.Lerp(from, target, w / 0.4f) * GameSettings.EffectsVolume;
            yield return null;
        }
    }

    private void ShowLibrary()
    {
        library = true;
        playing = false;
        mode.text = "STOP ■";
        title.text = Localization.T("FITAS ENCONTRADAS");
        tapeCount.text = string.Format(Localization.T("FITAS {0}/{1}"), VhsTape.CollectedCount, VhsTape.Tapes.Length);
        deckText.text = "STOP";
        counter.text = string.Empty;
        StartCoroutine(PowerOn());
        RefreshLibrary();
    }

    private void RefreshLibrary()
    {
        var sb = new System.Text.StringBuilder();
        int k = 0;
        for (int i = 0; i < VhsTape.Tapes.Length; i++)
        {
            bool have = VhsTape.Collected.Contains(i);
            if (have)
            {
                string name = Localization.T(VhsTape.Tapes[i].title);
                sb.Append(k == libSel ? "► " + name : "<color=#8C908C>  " + name + "</color>");
                k++;
            }
            else sb.Append("<color=#3A3D3A>  - - - - - -</color>");
            sb.Append('\n');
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
        float now = Time.unscaledTime;
        if (playing)
        {
            int s = Mathf.FloorToInt(now - playStart);
            counter.text = string.Format("SP {0}:{1:00}:{2:00}", s / 3600, s / 60 % 60, s % 60);
        }
        led.enabled = !playing || Mathf.Repeat(now, 1f) < 0.6f;
        if (!library)
        {
            bool blink = Mathf.Repeat(now, 0.8f) < 0.45f && screenGroup.alpha > 0.9f;
            body.text = bodyText + (blink ? "_" : " ");
        }

        Keyboard k = Keyboard.current;
        Gamepad g = Gamepad.current;
        bool back = (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame);
        if (library)
        {
            List<int> owned = new List<int>();
            for (int i = 0; i < VhsTape.Tapes.Length; i++) if (VhsTape.Collected.Contains(i)) owned.Add(i);
            bool up = (k != null && (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame)) || (g != null && g.dpad.up.wasPressedThisFrame);
            bool down = (k != null && (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame)) || (g != null && g.dpad.down.wasPressedThisFrame);
            if (owned.Count > 0 && up) { libSel = (libSel + owned.Count - 1) % owned.Count; RefreshLibrary(); Play("vhs_button", 0.5f); }
            if (owned.Count > 0 && down) { libSel = (libSel + 1) % owned.Count; RefreshLibrary(); Play("vhs_button", 0.5f); }
            if (Skip() && owned.Count > 0) { Play("vhs_button", 0.6f); StartCoroutine(PlayTape(owned[libSel])); }
            if (back) Close();
            return;
        }
        if (!typing && (Skip() || back)) Close();
    }

    private void Play(string clip, float vol)
    {
        AudioClip a = Resources.Load<AudioClip>("Sfx/" + clip);
        if (a != null) sfx.PlayOneShot(a, vol * GameSettings.EffectsVolume);
    }

    private void Close()
    {
        AudioClip eject = Resources.Load<AudioClip>("Sfx/vhs_eject");
        if (eject != null && playing)
        {
            GameObject go = new GameObject("VhsEject");
            DontDestroyOnLoad(go);
            AudioSource s = go.AddComponent<AudioSource>();
            s.spatialBlend = 0f;
            s.ignoreListenerPause = true;
            s.PlayOneShot(eject, 0.7f * GameSettings.EffectsVolume);
            Destroy(go, eject.length + 0.1f);
        }
        Time.timeScale = prevScale > 0f ? prevScale : 1f;
        instance = null;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (instance == this) { instance = null; Time.timeScale = prevScale > 0f ? prevScale : 1f; }
    }

    private static Texture2D NewTex(int w, int h)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
    }

    private static Texture2D Pixel()
    {
        Texture2D t = NewTex(1, 1);
        t.SetPixel(0, 0, Color.white);
        t.Apply();
        return t;
    }

    private static bool Rounded(int x, int y, int x0, int y0, int x1, int y1, int r)
    {
        if (x < x0 || x > x1 || y < y0 || y > y1) return false;
        int cx = x < x0 + r ? x0 + r : x > x1 - r ? x1 - r : x;
        int cy = y < y0 + r ? y0 + r : y > y1 - r ? y1 - r : y;
        int dx = x - cx, dy = y - cy;
        return dx * dx + dy * dy <= r * r;
    }

    private static Color Shade(Color a, Color b, float n, int x, int y)
    {
        return n * 16f > Bayer[y & 3, x & 3] ? b : a;
    }

    private static Texture2D TvTexture()
    {
        if (tvTex != null) return tvTex;
        Texture2D t = NewTex(TvW, TvH);
        var r = new System.Random(4);
        Color body = new Color(0.15f, 0.145f, 0.14f), body2 = new Color(0.12f, 0.115f, 0.11f);
        Color hi = new Color(0.27f, 0.26f, 0.25f), lo = new Color(0.07f, 0.068f, 0.065f);
        Color bezel = new Color(0.06f, 0.058f, 0.056f), bezelHi = new Color(0.1f, 0.098f, 0.095f);
        for (int y = 0; y < TvH; y++)
            for (int x = 0; x < TvW; x++)
            {
                Color c = Color.clear;
                if (Rounded(x, y, 0, 0, TvW - 1, TvH - 1, 5))
                {
                    bool edge = !Rounded(x, y, 1, 1, TvW - 2, TvH - 2, 5);
                    float n = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.6f + (float)r.NextDouble() * 0.25f;
                    c = edge ? Color.black : Shade(body, body2, n, x, y);
                    if (!edge && y >= TvH - 3) c = hi;
                    else if (!edge && x <= 2) c = hi * 0.85f;
                    else if (!edge && (y <= 2 || x >= TvW - 3)) c = lo;

                    if (Rounded(x, y, 8, 10, 178, 140, 8)) c = Rounded(x, y, 9, 11, 177, 139, 8) ? bezel : lo;
                    if (Rounded(x, y, 9, 138, 177, 139, 8) && y == 139) c = bezelHi;
                    if (Rounded(x, y, 14, 16, 172, 134, 10))
                    {
                        float u = (x - 93f) / 79f, v = (y - 75f) / 59f;
                        float glow = Mathf.Clamp01(1f - (u * u * 0.7f + v * v * 0.9f));
                        c = Shade(new Color(0.015f, 0.02f, 0.022f), new Color(0.035f, 0.045f, 0.05f), glow, x, y);
                        if (x - 14 + (134 - y) < 22 && x - 14 + (134 - y) > 14 && ((x + y) & 1) == 0) c = new Color(0.06f, 0.07f, 0.075f);
                    }

                    if (x >= 188 && x <= 226 && y >= 74 && y <= 134 && (x - 188) % 3 == 0 && (y - 74) % 3 == 0) c = lo;
                    Knob(ref c, x, y, 207, 46, 10);
                    Knob(ref c, x, y, 207, 20, 6);
                    if (x >= 216 && x <= 226 && y >= 12 && y <= 16) c = (x == 216 || x == 226 || y == 12 || y == 16) ? lo : new Color(0.04f, 0.04f, 0.04f);
                }
                t.SetPixel(x, y, c);
            }
        t.Apply();
        tvTex = t;
        return t;
    }

    private static void Knob(ref Color c, int x, int y, int cx, int cy, int rad)
    {
        int dx = x - cx, dy = y - cy;
        int d2 = dx * dx + dy * dy;
        if (d2 > rad * rad) return;
        if (d2 > (rad - 1) * (rad - 1)) { c = Color.black; return; }
        float lit = (-dx + dy) / (float)rad;
        c = lit > 0.45f ? new Color(0.38f, 0.37f, 0.35f) : lit < -0.45f ? new Color(0.14f, 0.135f, 0.13f) : new Color(0.25f, 0.245f, 0.235f);
        if (dx == 0 && dy > 1) c = new Color(0.06f, 0.06f, 0.06f);
    }

    private static Texture2D DeckTexture()
    {
        if (deckTex != null) return deckTex;
        Texture2D t = NewTex(DeckW, DeckH);
        var r = new System.Random(9);
        Color body = new Color(0.2f, 0.195f, 0.19f), body2 = new Color(0.17f, 0.165f, 0.16f);
        Color hi = new Color(0.32f, 0.31f, 0.3f), lo = new Color(0.08f, 0.078f, 0.075f);
        for (int y = 0; y < DeckH; y++)
            for (int x = 0; x < DeckW; x++)
            {
                bool inside = Rounded(x, y, 0, 0, DeckW - 1, DeckH - 1, 2);
                Color c = Color.clear;
                if (inside)
                {
                    bool edge = !Rounded(x, y, 1, 1, DeckW - 2, DeckH - 2, 2);
                    float n = (float)r.NextDouble() * 0.5f + ((y % 2 == 0) ? 0.1f : 0f);
                    c = edge ? Color.black : Shade(body, body2, n, x, y);
                    if (!edge && y == DeckH - 2) c = hi;
                    if (!edge && y == 1) c = lo;
                    if (x >= 14 && x <= 96 && y >= 8 && y <= 16) c = (y == 16 || x == 14 || x == 96) ? lo : y == 12 ? new Color(0.09f, 0.09f, 0.09f) : new Color(0.03f, 0.03f, 0.03f);
                    if (x >= 130 && x <= 188 && y >= 5 && y <= 19) c = (x == 130 || x == 188 || y == 5 || y == 19) ? lo : new Color(0.025f, 0.02f, 0.02f);
                    for (int b = 0; b < 3; b++)
                    {
                        int bx = 104 + b * 8;
                        if (x >= bx && x <= bx + 5 && y >= 9 && y <= 13) c = y == 13 ? hi : (y == 9 ? lo : new Color(0.26f, 0.255f, 0.25f));
                    }
                }
                t.SetPixel(x, y, c);
            }
        t.Apply();
        deckTex = t;
        return t;
    }

    private static Image Img(RectTransform p, Color c)
    {
        Image i = new GameObject("Image", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        i.transform.SetParent(p, false);
        i.color = c;
        i.raycastTarget = false;
        return i;
    }

    private static RawImage Raw(RectTransform p, Texture tex, Vector2 size, Vector2 pos)
    {
        RawImage i = new GameObject("Arte", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        i.transform.SetParent(p, false);
        i.texture = tex;
        i.raycastTarget = false;
        RectTransform r = i.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = size;
        r.anchoredPosition = pos;
        return i;
    }

    private static TextMeshProUGUI Text(RectTransform p, float size, TextAlignmentOptions align, Color color, Vector2 pos, Vector2 box, Vector2 anchor)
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
        t.outlineWidth = 0.08f;
        t.outlineColor = new Color32(0, 0, 0, 200);
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = anchor;
        r.sizeDelta = box;
        r.anchoredPosition = pos;
        return t;
    }
}
