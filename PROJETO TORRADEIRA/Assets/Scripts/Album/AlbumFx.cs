using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Visual de album fisico: livro aberto de papel, cantoneiras nas fotos, espacos vazios com
// silhueta, lixeira desenhada, carimbo "DESCARTAR?" e foto sendo rasgada. Sons de papel.
// Tudo em tempo nao escalado (o album pausa o jogo).
public class AlbumFx : MonoBehaviour
{
    private static AlbumFx runner;
    private static Texture2D paperTex, trashTex, cornerTex;
    private static AudioClip flipClip, ripClip, stampClip;
    private static AudioSource audioSrc;

    private static readonly Color Ink = new Color(0.16f, 0.14f, 0.12f);
    private static readonly Color PaperColor = new Color(0.86f, 0.82f, 0.72f);

    private static AlbumFx Runner()
    {
        if (runner != null) return runner;
        GameObject go = new GameObject("AlbumFx");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        runner = go.AddComponent<AlbumFx>();
        audioSrc = go.AddComponent<AudioSource>();
        audioSrc.spatialBlend = 0f;
        audioSrc.ignoreListenerPause = true;
        return runner;
    }

    // ---------- Abrir / fechar ----------
    public static void PlayOpen(GameObject panel)
    {
        Runner().StartCoroutine(Slide(panel, true, null));
        Play(Flip(), 0.6f);
    }

    public static void PlayClose(GameObject panel, Action done)
    {
        Runner().StartCoroutine(Slide(panel, false, done));
        Play(Flip(), 0.45f);
    }

    private static IEnumerator Slide(GameObject panel, bool opening, Action done)
    {
        RectTransform r = panel.transform as RectTransform;
        CanvasGroup g = panel.GetComponent<CanvasGroup>();
        if (g == null) g = panel.AddComponent<CanvasGroup>();
        Vector2 basePos = r != null ? r.anchoredPosition : Vector2.zero;
        const float time = 0.22f;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            float k = t / time;
            float e = opening ? 1f - Mathf.Pow(1f - k, 3f) : k * k;
            float shown = opening ? e : 1f - e;
            g.alpha = shown;
            if (r != null) r.anchoredPosition = basePos + Vector2.down * (1f - shown) * 70f;
            yield return null;
        }
        g.alpha = opening ? 1f : 0f;
        if (r != null) r.anchoredPosition = basePos;
        if (!opening) g.alpha = 1f;
        done?.Invoke();
    }

    // ---------- Livro de papel atras das fotos ----------
    public static void DressBook(RectTransform panel)
    {
        if (panel == null || panel.Find("PaperBook") != null) return;
        RawImage book = NewRaw("PaperBook", panel, PaperTexture(), PaperColor);
        RectTransform b = book.rectTransform;
        b.anchorMin = Vector2.zero; b.anchorMax = Vector2.one;
        b.offsetMin = new Vector2(30f, 30f); b.offsetMax = new Vector2(-30f, -30f);
        b.SetAsFirstSibling();
        Shadow s = book.gameObject.AddComponent<Shadow>();
        s.effectColor = new Color(0f, 0f, 0f, 0.6f);
        s.effectDistance = new Vector2(8f, -10f);
        // Lombada no meio.
        Image spine = NewImg("Spine", b, new Color(0.3f, 0.26f, 0.2f, 0.45f));
        spine.rectTransform.anchorMin = new Vector2(0.5f, 0f); spine.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        spine.rectTransform.sizeDelta = new Vector2(6f, 0f);
    }

    // ---------- Fotos ----------
    public static void AddCorners(RectTransform card)
    {
        if (card.Find("PhotoCorner") != null) return;
        for (int i = 0; i < 4; i++)
        {
            RawImage c = NewRaw("PhotoCorner", card, CornerTexture(), new Color(0.12f, 0.1f, 0.09f, 0.95f));
            RectTransform r = c.rectTransform;
            Vector2 a = new Vector2(i % 2, i / 2);
            r.anchorMin = r.anchorMax = r.pivot = a;
            r.sizeDelta = new Vector2(26f, 26f);
            r.anchoredPosition = Vector2.zero;
            r.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 0f : i == 1 ? 90f : i == 2 ? -90f : 180f);
        }
    }

    // Espaco vazio: moldura tracejada com silhueta de camera e "?" (falta foto aqui).
    public static GameObject EmptySlot(Transform container)
    {
        GameObject go = new GameObject("EmptyPhoto", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(container, false);
        Image bg = go.GetComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.07f);
        bg.raycastTarget = false;
        for (int i = 0; i < 4; i++)
        {
            Image line = NewImg("Borda", (RectTransform)go.transform, new Color(Ink.r, Ink.g, Ink.b, 0.35f));
            RectTransform r = line.rectTransform;
            bool horizontal = i < 2;
            r.anchorMin = horizontal ? new Vector2(0.08f, i) : new Vector2(i - 2, 0.08f);
            r.anchorMax = horizontal ? new Vector2(0.92f, i) : new Vector2(i - 2, 0.92f);
            r.sizeDelta = horizontal ? new Vector2(0f, 3f) : new Vector2(3f, 0f);
        }
        TextMeshProUGUI q = NewText("Silhouette", (RectTransform)go.transform, "?", 64f, new Color(Ink.r, Ink.g, Ink.b, 0.3f));
        q.rectTransform.anchorMin = Vector2.zero; q.rectTransform.anchorMax = Vector2.one;
        q.rectTransform.offsetMin = q.rectTransform.offsetMax = Vector2.zero;
        return go;
    }

    // Lixeira desenhada no canto da foto selecionada (clique = descartar).
    public static GameObject TrashButton(RectTransform card, Action onClick)
    {
        RawImage t = NewRaw("TrashButton", card, TrashTexture(), Color.white);
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f);
        r.sizeDelta = new Vector2(44f, 44f);
        r.anchoredPosition = new Vector2(12f, -12f);
        t.raycastTarget = true;
        AddClick(t.gameObject, onClick);
        return t.gameObject;
    }

    // Carimbo vermelho sobre a foto + botoes de confirmar/cancelar.
    public static GameObject Stamp(RectTransform card, Action yes, Action no)
    {
        GameObject root = new GameObject("Stamp", typeof(RectTransform));
        root.transform.SetParent(card, false);
        RectTransform rr = (RectTransform)root.transform;
        rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one;
        rr.offsetMin = rr.offsetMax = Vector2.zero;
        Color red = GameSettings.Accent;
        Image frame = NewImg("Moldura", rr, new Color(red.r, red.g, red.b, 0.15f));
        frame.rectTransform.anchorMin = new Vector2(0.05f, 0.35f); frame.rectTransform.anchorMax = new Vector2(0.95f, 0.65f);
        frame.rectTransform.sizeDelta = Vector2.zero;
        frame.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 12f);
        TextMeshProUGUI word = NewText("Texto", frame.rectTransform, Localization.T("DESCARTAR?"), 34f, red);
        word.rectTransform.anchorMin = Vector2.zero; word.rectTransform.anchorMax = Vector2.one;
        word.rectTransform.offsetMin = word.rectTransform.offsetMax = Vector2.zero;
        word.characterSpacing = 4f;
        // Botoes redondos: SIM (Y / A) e NAO (N / B), com letra e simbolo (nao so cor).
        Button(rr, "✔ Y", new Vector2(0.28f, 0.12f), red, yes);
        Button(rr, "✖ N", new Vector2(0.72f, 0.12f), Ink, no);
        Runner().StartCoroutine(Punch(frame.rectTransform));
        Play(StampSound(), 0.8f);
        return root;
    }

    private static void Button(RectTransform parent, string label, Vector2 anchor, Color color, Action click)
    {
        Image b = NewImg("Botao", parent, new Color(PaperColor.r, PaperColor.g, PaperColor.b, 0.95f));
        RectTransform r = b.rectTransform;
        r.anchorMin = r.anchorMax = anchor;
        r.sizeDelta = new Vector2(90f, 40f);
        b.raycastTarget = true;
        UnityEngine.UI.Outline o = b.gameObject.AddComponent<UnityEngine.UI.Outline>();
        o.effectColor = color;
        o.effectDistance = new Vector2(2f, -2f);
        TextMeshProUGUI t = NewText("Texto", r, label, 24f, color);
        t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
        AddClick(b.gameObject, click);
    }

    private static IEnumerator Punch(RectTransform r)
    {
        for (float t = 0f; t < 0.18f; t += Time.unscaledDeltaTime)
        {
            r.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, t / 0.18f);
            yield return null;
        }
        r.localScale = Vector3.one;
    }

    // Foto sendo rasgada: as duas metades se separam girando e somem; depois chama done.
    public static void Rip(RectTransform card, Action done)
    {
        Play(RipSound(), 0.8f);
        Runner().StartCoroutine(RipRoutine(card, done));
    }

    private static IEnumerator RipRoutine(RectTransform card, Action done)
    {
        if (card == null) { done?.Invoke(); yield break; }
        CanvasGroup g = card.GetComponent<CanvasGroup>();
        if (g == null) g = card.gameObject.AddComponent<CanvasGroup>();
        Vector2 start = card.anchoredPosition;
        Quaternion rot = card.localRotation;
        for (float t = 0f; t < 0.35f && card != null; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.35f;
            card.localScale = new Vector3(1f - k * 0.3f, 1f + k * 0.05f, 1f);
            card.localRotation = rot * Quaternion.Euler(0f, 0f, Mathf.Sin(k * 40f) * 6f * (1f - k) + k * 18f);
            card.anchoredPosition = start + new Vector2(0f, -k * 60f);
            g.alpha = 1f - k;
            yield return null;
        }
        done?.Invoke();
    }

    // ---------- Utilitarios ----------
    private static void AddClick(GameObject go, Action click)
    {
        EventTrigger et = go.AddComponent<EventTrigger>();
        var e = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        e.callback.AddListener(_ => click?.Invoke());
        et.triggers.Add(e);
    }

    private static void Play(AudioClip clip, float vol)
    {
        Runner();
        audioSrc.PlayOneShot(clip, vol);
    }

    private static Image NewImg(string name, RectTransform parent, Color c)
    {
        Image i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        i.transform.SetParent(parent, false);
        i.color = c;
        i.raycastTarget = false;
        return i;
    }

    private static RawImage NewRaw(string name, RectTransform parent, Texture tex, Color c)
    {
        RawImage i = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        i.transform.SetParent(parent, false);
        i.texture = tex;
        i.color = c;
        i.raycastTarget = false;
        return i;
    }

    private static TextMeshProUGUI NewText(string name, RectTransform parent, string text, float size, Color c)
    {
        TextMeshProUGUI t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        if (art != null && art.font != null) t.font = art.font;
        t.text = text;
        t.fontSize = size;
        t.color = c;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    // Papel: fibras e manchas leves (pixel), repetido.
    private static Texture2D PaperTexture()
    {
        if (paperTex != null) return paperTex;
        const int s = 128;
        paperTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        var r = new System.Random(5);
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float n = (float)r.NextDouble() * 0.06f + Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 0.08f;
                if (r.NextDouble() < 0.004) n += 0.15f;
                float v = 1f - n;
                paperTex.SetPixel(x, y, new Color(v, v, v, 1f));
            }
        paperTex.Apply();
        return paperTex;
    }

    private static Texture2D CornerTexture()
    {
        if (cornerTex != null) return cornerTex;
        const int s = 12;
        cornerTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
                cornerTex.SetPixel(x, y, x + y < s ? Color.white : Color.clear);
        cornerTex.Apply();
        return cornerTex;
    }

    // Lixeira em pixel art 16x16.
    private static Texture2D TrashTexture()
    {
        if (trashTex != null) return trashTex;
        string[] art =
        {
            "................",
            "......####......",
            "..############..",
            "..############..",
            "................",
            "...##########...",
            "...#.#..#..#.#..",
            "...#.#..#..#.#..",
            "...#.#..#..#.#..",
            "...#.#..#..#.#..",
            "...#.#..#..#.#..",
            "...#.#..#..#.#..",
            "...#.#..#..#.#..",
            "...##########...",
            "................",
            "................",
        };
        trashTex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color ink = new Color(0.12f, 0.1f, 0.09f);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                char ch = art[15 - y][x];
                bool edge = ch != '#' && (Near(art, x, 15 - y));
                trashTex.SetPixel(x, y, ch == '#' ? ink : edge ? new Color(0.92f, 0.9f, 0.84f, 1f) : Color.clear);
            }
        trashTex.Apply();
        return trashTex;
    }

    private static bool Near(string[] a, int x, int y)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int xx = x + dx, yy = y + dy;
                if (xx >= 0 && yy >= 0 && xx < 16 && yy < 16 && a[yy][xx] == '#') return true;
            }
        return false;
    }

    // ---------- Sons de papel (gerados em codigo) ----------
    private static AudioClip Flip()
    {
        if (flipClip != null) return flipClip;
        flipClip = Noise("Folhear", 0.28f, 0.18f, (k) => Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.5f)) * (0.6f + 0.4f * Mathf.Sin(k * 40f)));
        return flipClip;
    }

    private static AudioClip RipSound()
    {
        if (ripClip != null) return ripClip;
        var r = new System.Random(3);
        ripClip = Noise("Rasgar", 0.45f, 0.45f, (k) => (0.4f + 0.6f * (float)r.NextDouble() * (r.NextDouble() < 0.3 ? 1f : 0.3f)) * (1f - k));
        return ripClip;
    }

    private static AudioClip StampSound()
    {
        if (stampClip != null) return stampClip;
        stampClip = Noise("Carimbo", 0.18f, 0.08f, (k) => Mathf.Exp(-k * 18f));
        return stampClip;
    }

    private static AudioClip Noise(string name, float seconds, float brightness, Func<float, float> env)
    {
        const int rate = 44100;
        int n = (int)(rate * seconds);
        float[] d = new float[n];
        var r = new System.Random(name.GetHashCode());
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = (float)(r.NextDouble() * 2 - 1);
            lp += (x - lp) * brightness;
            d[i] = (x - lp) * env(i / (float)n) * 0.7f;
        }
        AudioClip c = AudioClip.Create(name, n, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }
}
