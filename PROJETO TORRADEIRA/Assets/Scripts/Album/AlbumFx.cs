using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class AlbumFx : MonoBehaviour
{
    public const float P = 4f;

    private static AlbumFx runner;
    private static Texture2D trashTex, cornerTex, tapeTex, keyTex;
    private static readonly Dictionary<long, Texture2D> sized = new Dictionary<long, Texture2D>();
    private static readonly Dictionary<Texture, Sprite> pixelPhotos = new Dictionary<Texture, Sprite>();
    private static AudioClip flipClip, ripClip, stampClip;
    private static AudioSource audioSrc;

    public static readonly Color Ink = new Color(0.07f, 0.065f, 0.06f);
    public static readonly Color Paper = new Color(0.78f, 0.75f, 0.68f);
    public static readonly Color PaperDark = new Color(0.66f, 0.63f, 0.56f);
    public static readonly Color PaperLight = new Color(0.86f, 0.84f, 0.78f);
    private static readonly Color BookDark = new Color(0.075f, 0.07f, 0.065f);
    private static readonly Color BookMid = new Color(0.12f, 0.11f, 0.1f);
    private static readonly Color BookLight = new Color(0.2f, 0.185f, 0.165f);
    private static readonly Color Stitch = new Color(0.32f, 0.29f, 0.25f);
    private static readonly Color Dim = new Color(0.55f, 0.55f, 0.52f);

    private static readonly int[,] Bayer =
    {
        { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 },
    };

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

    public static float Snap(float v) => Mathf.Round(v / P) * P;

    // Se o álbum fechar no meio de uma animação, a flag não pode ficar presa para sempre.
    private static bool turning;
    private static float turningSince;
    public static bool Turning
    {
        get => turning && Time.unscaledTime - turningSince < 1.5f;
        private set { turning = value; if (value) turningSince = Time.unscaledTime; }
    }

    public static void PlayOpen(GameObject panel)
    {
        Runner().StartCoroutine(Book(panel, true, null));
        Play(Flip(), 0.6f);
    }

    public static void PlayClose(GameObject panel, Action done)
    {
        Runner().StartCoroutine(Book(panel, false, done));
        Play(Flip(), 0.45f);
    }

    private static RawImage HalfPage(RectTransform panel, RawImage book, string name, Color tint)
    {
        RectTransform br = book.rectTransform;
        RawImage page = NewRaw(name, panel, book.texture, tint);
        page.uvRect = new Rect(0.5f, 0f, 0.5f, 1f);
        RectTransform r = page.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0f, 0.5f);
        r.anchoredPosition = br.anchoredPosition;
        r.sizeDelta = new Vector2(br.sizeDelta.x * 0.5f, br.sizeDelta.y);
        r.SetAsLastSibling();
        return page;
    }

    private static IEnumerator Book(GameObject panelGo, bool opening, Action done)
    {
        RectTransform panel = panelGo.transform as RectTransform;
        CanvasGroup g = panelGo.GetComponent<CanvasGroup>();
        if (g == null) g = panelGo.AddComponent<CanvasGroup>();
        g.alpha = 1f;
        Transform bt = panel != null ? panel.Find("PaperBook") : null;
        RawImage book = bt != null ? bt.GetComponent<RawImage>() : null;
        if (book == null) { done?.Invoke(); yield break; }

        Turning = true;
        RawImage cover = HalfPage(panel, book, "Capa", new Color(0.8f, 0.76f, 0.72f));
        RectTransform cr = cover.rectTransform;
        float halfW = cr.sizeDelta.x;
        Image band = NewImg("Faixa", cr, new Color(0.04f, 0.035f, 0.03f));
        band.rectTransform.anchorMin = new Vector2(0.12f, 0.42f);
        band.rectTransform.anchorMax = new Vector2(0.88f, 0.58f);
        band.rectTransform.offsetMin = band.rectTransform.offsetMax = Vector2.zero;
        TextMeshProUGUI title = NewText("Titulo", cr, Localization.T("ÁLBUM"), 52f, PaperLight);
        title.rectTransform.anchorMin = Vector2.zero; title.rectTransform.anchorMax = Vector2.one;
        title.rectTransform.offsetMin = title.rectTransform.offsetMax = Vector2.zero;
        title.characterSpacing = 8f;

        RectMask2D mask = panel.gameObject.AddComponent<RectMask2D>();
        float panelHalf = panel.rect.width * 0.5f;
        float spine = cr.anchoredPosition.x;
        const int steps = 9;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            if (!opening) t = 1f - t;
            float sx = Mathf.Cos(t * Mathf.PI);
            if (Mathf.Abs(sx) < 0.04f) sx = 0.04f * Mathf.Sign(sx == 0f ? 1f : sx);
            cr.localScale = new Vector3(sx, 1f, 1f);
            band.enabled = title.enabled = sx > 0.2f;
            cover.color = sx > 0f ? new Color(0.8f, 0.76f, 0.72f) : new Color(0.55f, 0.52f, 0.48f);
            float left = sx < 0f ? halfW * sx : 0f;
            mask.padding = new Vector4(Mathf.Max(0f, panelHalf + spine + left - (sx < -0.99f ? panelHalf : 0f)), 0f, 0f, 0f);
            for (float w = 0f; w < 0.04f; w += Time.unscaledDeltaTime) yield return null;
        }
        if (opening)
        {
            UnityEngine.Object.Destroy(mask);
            UnityEngine.Object.Destroy(cover.gameObject);
            Turning = false;
        }
        else
        {
            done?.Invoke();
            if (mask != null) UnityEngine.Object.Destroy(mask);
            if (cover != null) UnityEngine.Object.Destroy(cover.gameObject);
            Turning = false;
        }
    }

    public static void PageTurn(RectTransform panel, bool forward, Action mid)
    {
        Runner().StartCoroutine(PageTurnRoutine(panel, forward, mid));
        Play(Flip(), 0.5f);
    }

    private static IEnumerator PageTurnRoutine(RectTransform panel, bool forward, Action mid)
    {
        Transform bt = panel != null ? panel.Find("PaperBook") : null;
        RawImage book = bt != null ? bt.GetComponent<RawImage>() : null;
        if (book == null) { mid?.Invoke(); yield break; }
        Turning = true;
        RawImage page = HalfPage(panel, book, "Pagina", new Color(1f, 0.97f, 0.92f));
        RectTransform pr = page.rectTransform;
        bool swapped = false;
        const int steps = 8;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float sx = forward ? Mathf.Cos(t * Mathf.PI) : -Mathf.Cos(t * Mathf.PI);
            if (Mathf.Abs(sx) < 0.04f) sx = forward ? -0.04f : 0.04f;
            pr.localScale = new Vector3(sx, 1f, 1f);
            page.color = Mathf.Abs(sx) > 0.6f ? new Color(1f, 0.97f, 0.92f) : new Color(0.7f, 0.68f, 0.64f);
            if (!swapped && (forward ? sx < 0f : sx > 0f))
            {
                swapped = true;
                mid?.Invoke();
            }
            for (float w = 0f; w < 0.035f; w += Time.unscaledDeltaTime) yield return null;
        }
        if (!swapped) mid?.Invoke();
        UnityEngine.Object.Destroy(page.gameObject);
        Turning = false;
    }

    private static IEnumerator Slide(GameObject panel, bool opening, Action done)
    {
        RectTransform r = panel.transform as RectTransform;
        CanvasGroup g = panel.GetComponent<CanvasGroup>();
        if (g == null) g = panel.AddComponent<CanvasGroup>();
        Vector2 basePos = r != null ? r.anchoredPosition : Vector2.zero;
        const float time = 0.2f;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            float k = t / time;
            float e = opening ? 1f - Mathf.Pow(1f - k, 3f) : k * k;
            float shown = opening ? e : 1f - e;
            g.alpha = Mathf.Round(shown * 4f) / 4f;
            if (r != null) r.anchoredPosition = basePos + Vector2.down * Snap((1f - shown) * 48f);
            yield return null;
        }
        g.alpha = opening ? 1f : 0f;
        if (r != null) r.anchoredPosition = basePos;
        if (!opening) g.alpha = 1f;
        done?.Invoke();
    }

    public static void DressBook(RectTransform panel)
    {
        if (panel == null) return;
        // tira o painel escuro que ficava atrás do livro (o próprio painel e a camada "Background")
        Graphic self = panel.GetComponent<Graphic>();
        if (self != null) self.color = Color.clear;
        Transform bg = panel.Find("Background");
        Graphic bgGraphic = bg != null ? bg.GetComponent<Graphic>() : null;
        if (bgGraphic != null) bgGraphic.color = Color.clear;
        Transform old = panel.Find("PaperBook");
        if (old != null) return;
        Canvas.ForceUpdateCanvases();
        Vector2 size = panel.rect.size - new Vector2(60f, 60f);
        int w = Mathf.Max(32, Mathf.RoundToInt(size.x / P));
        int h = Mathf.Max(32, Mathf.RoundToInt(size.y / P));
        RawImage book = NewRaw("PaperBook", panel, BookTexture(w, h), Color.white);
        RectTransform b = book.rectTransform;
        b.anchorMin = b.anchorMax = new Vector2(0.5f, 0.5f);
        b.sizeDelta = new Vector2(w * P, h * P);
        b.anchoredPosition = Vector2.zero;
        b.SetAsFirstSibling();
    }

    public static void AddCorners(RectTransform card)
    {
        if (card.Find("PhotoCorner") != null) return;
        for (int i = 0; i < 4; i++)
        {
            RawImage c = NewRaw("PhotoCorner", card, CornerTexture(), Color.white);
            RectTransform r = c.rectTransform;
            Vector2 a = new Vector2(i % 2, i / 2);
            r.anchorMin = r.anchorMax = r.pivot = a;
            r.sizeDelta = new Vector2(7f * P, 7f * P);
            r.anchoredPosition = new Vector2(a.x > 0 ? P : -P, a.y > 0 ? P : -P);
            c.uvRect = new Rect(a.x, a.y, a.x > 0 ? -1f : 1f, a.y > 0 ? -1f : 1f);
        }
    }

    public static GameObject EmptySlot(Transform container)
    {
        GameObject go = new GameObject("EmptyPhoto", typeof(RectTransform));
        go.transform.SetParent(container, false);
        GridLayoutGroup grid = container.GetComponent<GridLayoutGroup>();
        Vector2 cell = grid != null ? grid.cellSize : new Vector2(440f, 340f);
        int w = Mathf.RoundToInt(cell.x / P), h = Mathf.RoundToInt(cell.y / P);
        RawImage frame = NewRaw("Borda", (RectTransform)go.transform, DashedTexture(w, h), Color.white);
        frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        frame.rectTransform.sizeDelta = new Vector2(w * P, h * P);
        TextMeshProUGUI q = NewText("Silhouette", (RectTransform)go.transform, "?", 72f, new Color(Dim.r, Dim.g, Dim.b, 0.35f));
        q.rectTransform.anchorMin = Vector2.zero; q.rectTransform.anchorMax = Vector2.one;
        q.rectTransform.offsetMin = q.rectTransform.offsetMax = Vector2.zero;
        return go;
    }

    public static GameObject TrashButton(RectTransform card, Action onClick)
    {
        RawImage t = NewRaw("TrashButton", card, TrashTexture(), Color.white);
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f);
        r.sizeDelta = new Vector2(12f * P, 12f * P);
        r.anchoredPosition = new Vector2(4f * P, -4f * P);
        t.raycastTarget = true;
        AddClick(t.gameObject, onClick);
        return t.gameObject;
    }

    public static GameObject Stamp(RectTransform card, Action yes, Action no)
    {
        GameObject root = new GameObject("Stamp", typeof(RectTransform));
        root.transform.SetParent(card, false);
        RectTransform rr = (RectTransform)root.transform;
        rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one;
        rr.offsetMin = rr.offsetMax = Vector2.zero;
        Color red = GameSettings.Accent;

        Image shade = NewImg("Sombra", rr, new Color(0f, 0f, 0f, 0.55f));
        shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;

        int sw = 64, sh = 15;
        RawImage frame = NewRaw("Moldura", rr, FrameTexture(sw, sh, red, 2, new Color(0f, 0f, 0f, 0.6f)), Color.white);
        RectTransform fr = frame.rectTransform;
        fr.anchorMin = fr.anchorMax = new Vector2(0.5f, 0.6f);
        fr.sizeDelta = new Vector2(sw * P, sh * P);
        TextMeshProUGUI word = NewText("Texto", fr, Localization.T("DESCARTAR?"), 34f, red);
        word.rectTransform.anchorMin = Vector2.zero; word.rectTransform.anchorMax = Vector2.one;
        word.rectTransform.offsetMin = word.rectTransform.offsetMax = Vector2.zero;
        word.characterSpacing = 4f;

        KeyButton(rr, "Y", Localization.T("SIM"), new Vector2(0.3f, 0.24f), red, yes);
        KeyButton(rr, "N", Localization.T("NÃO"), new Vector2(0.7f, 0.24f), PaperLight, no);
        Runner().StartCoroutine(Punch(fr));
        Play(StampSound(), 0.8f);
        return root;
    }

    private static void KeyButton(RectTransform parent, string key, string label, Vector2 anchor, Color labelColor, Action click)
    {
        RectTransform r = new GameObject("Botao", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = anchor;
        r.sizeDelta = new Vector2(30f * P, 11f * P);
        Image hit = r.GetComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0.001f);
        hit.raycastTarget = true;

        RawImage k = NewRaw("Tecla", r, KeyTexture(), Color.white);
        RectTransform kr = k.rectTransform;
        kr.anchorMin = kr.anchorMax = kr.pivot = new Vector2(0f, 0.5f);
        kr.sizeDelta = new Vector2(11f * P, 11f * P);
        TextMeshProUGUI kt = NewText("Letra", kr, key, 26f, Ink);
        kt.rectTransform.anchorMin = Vector2.zero; kt.rectTransform.anchorMax = Vector2.one;
        kt.rectTransform.offsetMin = new Vector2(0f, P); kt.rectTransform.offsetMax = Vector2.zero;

        TextMeshProUGUI t = NewText("Texto", r, label, 26f, labelColor);
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.offsetMin = new Vector2(14f * P, 0f); t.rectTransform.offsetMax = Vector2.zero;
        AddClick(r.gameObject, click);
    }

    private static IEnumerator Punch(RectTransform r)
    {
        int[] steps = { 3, 2, 2, 1 };
        foreach (int s in steps)
        {
            r.localScale = Vector3.one * (1f + s * 0.12f);
            for (float t = 0f; t < 0.035f; t += Time.unscaledDeltaTime) yield return null;
        }
        r.localScale = Vector3.one;
    }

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
        int frames = 7;
        for (int i = 1; i <= frames && card != null; i++)
        {
            float k = i / (float)frames;
            card.anchoredPosition = start + new Vector2((i % 2 == 0 ? 1f : -1f) * P * 2f, -Snap(k * 56f));
            g.alpha = 1f - Mathf.Floor(k * 4f) / 4f;
            for (float t = 0f; t < 0.05f; t += Time.unscaledDeltaTime) yield return null;
        }
        done?.Invoke();
    }

    public static Sprite Pixelate(Sprite source, int texW, int texH)
    {
        if (source == null || source.texture == null) return source;
        if (pixelPhotos.TryGetValue(source.texture, out Sprite cached) && cached != null) return cached;
        Rect sr = source.textureRect;
        float aspect = sr.width / sr.height;
        int w = Mathf.Max(8, texW), h = Mathf.Max(8, Mathf.RoundToInt(texW / aspect));
        if (h > texH) { h = Mathf.Max(8, texH); w = Mathf.Max(8, Mathf.RoundToInt(texH * aspect)); }
        RenderTexture mid = RenderTexture.GetTemporary(w * 2, h * 2, 0);
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 0);
        Vector2 scale = new Vector2(sr.width / source.texture.width, sr.height / source.texture.height);
        Vector2 offset = new Vector2(sr.x / source.texture.width, sr.y / source.texture.height);
        Graphics.Blit(source.texture, mid, scale, offset);
        Graphics.Blit(mid, rt);
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGB24, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "FotoPixel" };
        t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        Color[] px = t.GetPixels();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = px[y * w + x];
                float d = (Bayer[y & 3, x & 3] / 16f - 0.5f) / 10f;
                c.r = Mathf.Round(Mathf.Clamp01(c.r + d) * 10f) / 10f;
                c.g = Mathf.Round(Mathf.Clamp01(c.g + d) * 10f) / 10f;
                c.b = Mathf.Round(Mathf.Clamp01(c.b + d) * 10f) / 10f;
                px[y * w + x] = c;
            }
        t.SetPixels(px);
        t.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        RenderTexture.ReleaseTemporary(mid);
        Sprite s = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        pixelPhotos[source.texture] = s;
        return s;
    }

    public static Texture2D CardTexture(int w, int h, int border, int caption)
    {
        long key = 1L << 40 | (long)w << 20 | (long)h << 8 | (long)(border * 16 + caption);
        if (sized.TryGetValue(key, out Texture2D cached) && cached != null) return cached;
        Texture2D t = NewTex(w, h);
        var r = new System.Random(w * 31 + h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool outline = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                bool win = x >= border && x < w - border && y >= caption && y < h - border;
                bool winEdge = win && (x == border || y == caption || x == w - border - 1 || y == h - border - 1);
                Color c;
                if (outline) c = Ink;
                else if (winEdge) c = Ink;
                else if (win) c = new Color(0.04f, 0.04f, 0.04f);
                else
                {
                    float n = Mathf.PerlinNoise(x * 0.15f, y * 0.15f) + (float)r.NextDouble() * 0.4f;
                    c = n * 16f > Bayer[y & 3, x & 3] + 9 ? PaperDark : Paper;
                    if (y == h - 2 || x == 1) c = PaperLight;
                    if (y == 1 || x == w - 2) c = PaperDark;
                }
                t.SetPixel(x, y, c);
            }
        t.Apply();
        sized[key] = t;
        return t;
    }

    public static Texture2D FrameTexture(int w, int h, Color color, int thick, Color fill)
    {
        Texture2D t = NewTex(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool edge = x < thick || y < thick || x >= w - thick || y >= h - thick;
                bool corner = (x < thick && y < thick) || (x < thick && y >= h - thick) || (x >= w - thick && y < thick) || (x >= w - thick && y >= h - thick);
                t.SetPixel(x, y, corner ? Color.clear : edge ? color : fill);
            }
        t.Apply();
        return t;
    }

    public static Texture2D SelectionTexture(int w, int h)
    {
        long key = 2L << 40 | (long)w << 20 | (long)h;
        if (sized.TryGetValue(key, out Texture2D cached) && cached != null) return cached;
        Texture2D t = FrameTexture(w, h, GameSettings.Accent, 2, Color.clear);
        sized[key] = t;
        return t;
    }

    private static Texture2D BookTexture(int w, int h)
    {
        Texture2D t = NewTex(w, h);
        var r = new System.Random(7);
        int spine = w / 2;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.04f, y * 0.04f) * 0.7f + Mathf.PerlinNoise(x * 0.3f, y * 0.3f) * 0.3f + (float)r.NextDouble() * 0.15f;
                int lvl = Mathf.Clamp(Mathf.FloorToInt(n * 16f), 0, 16);
                Color c = lvl > Bayer[y & 3, x & 3] + 2 ? BookMid : BookDark;
                int ds = Mathf.Abs(x - spine);
                if (ds <= 2) c = ds == 2 ? BookLight : new Color(0.04f, 0.035f, 0.03f);
                else if (ds == 6 && (y % 6) < 2 && y > 4 && y < h - 4) c = Stitch;
                bool outer = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                bool rim = x == 1 || y == h - 2;
                bool rimDark = x == w - 2 || y == 1;
                if (outer) c = Color.black;
                else if (rim) c = BookLight;
                else if (rimDark) c = new Color(0.04f, 0.035f, 0.03f);
                else if ((x == 3 || x == w - 4 || y == 3 || y == h - 4) && ((x + y) % 4 == 0)) c = Stitch;
                t.SetPixel(x, y, c);
            }
        t.Apply();
        return t;
    }

    private static Texture2D DashedTexture(int w, int h)
    {
        long key = 3L << 40 | (long)w << 20 | (long)h;
        if (sized.TryGetValue(key, out Texture2D cached) && cached != null) return cached;
        Texture2D t = NewTex(w, h);
        Color line = new Color(Dim.r, Dim.g, Dim.b, 0.35f);
        int m = 3;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool hor = (y == m || y == h - 1 - m) && x >= m && x < w - m && (x / 3) % 2 == 0;
                bool ver = (x == m || x == w - 1 - m) && y >= m && y < h - m && (y / 3) % 2 == 0;
                t.SetPixel(x, y, hor || ver ? line : Color.clear);
            }
        t.Apply();
        sized[key] = t;
        return t;
    }

    public static Texture2D TapeTexture()
    {
        if (tapeTex != null) return tapeTex;
        const int w = 18, h = 6;
        tapeTex = NewTex(w, h);
        Color a = new Color(0.86f, 0.84f, 0.74f, 0.8f), b = new Color(0.76f, 0.74f, 0.64f, 0.8f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool cut = (x == 0 && y % 2 == 0) || (x == w - 1 && y % 2 == 1);
                tapeTex.SetPixel(x, y, cut ? Color.clear : ((x + y) % 5 == 0 ? b : a));
            }
        tapeTex.Apply();
        return tapeTex;
    }

    private static Texture2D CornerTexture()
    {
        if (cornerTex != null) return cornerTex;
        const int s = 7;
        cornerTex = NewTex(s, s);
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool inside = x + y < s;
                bool hi = inside && x + y == s - 1;
                cornerTex.SetPixel(x, y, !inside ? Color.clear : hi ? new Color(0.22f, 0.2f, 0.18f) : new Color(0.03f, 0.03f, 0.03f));
            }
        cornerTex.Apply();
        return cornerTex;
    }

    private static Texture2D KeyTexture()
    {
        if (keyTex != null) return keyTex;
        const int s = 11;
        keyTex = NewTex(s, s);
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool corner = (x == 0 || x == s - 1) && (y == 0 || y == s - 1);
                Color c = corner ? Color.clear : y <= 1 ? PaperDark * 0.7f : (x == 0 || x == s - 1 || y == s - 1) ? PaperDark : PaperLight;
                c.a = corner ? 0f : 1f;
                keyTex.SetPixel(x, y, c);
            }
        keyTex.Apply();
        return keyTex;
    }

    private static Texture2D TrashTexture()
    {
        if (trashTex != null) return trashTex;
        string[] art =
        {
            "....####....",
            ".##########.",
            ".##########.",
            "............",
            "..########..",
            "..#.#..#.#..",
            "..#.#..#.#..",
            "..#.#..#.#..",
            "..#.#..#.#..",
            "..#.#..#.#..",
            "..########..",
            "............",
        };
        const int s = 12;
        trashTex = NewTex(s, s);
        Color red = GameSettings.Accent;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                char ch = art[s - 1 - y][x];
                bool edge = ch != '#' && Near(art, x, s - 1 - y, s);
                trashTex.SetPixel(x, y, ch == '#' ? red : edge ? Color.black : Color.clear);
            }
        trashTex.Apply();
        return trashTex;
    }

    private static bool Near(string[] a, int x, int y, int s)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int xx = x + dx, yy = y + dy;
                if (xx >= 0 && yy >= 0 && xx < s && yy < s && a[yy][xx] == '#') return true;
            }
        return false;
    }

    private static Texture2D NewTex(int w, int h)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
    }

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

    public static RawImage NewRaw(string name, RectTransform parent, Texture tex, Color c)
    {
        RawImage i = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        i.transform.SetParent(parent, false);
        i.texture = tex;
        i.color = c;
        i.raycastTarget = false;
        return i;
    }

    public static TextMeshProUGUI NewText(string name, RectTransform parent, string text, float size, Color c)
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
