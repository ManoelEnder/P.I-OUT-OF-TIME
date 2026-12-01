using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CameraHudFx : MonoBehaviour
{
    private static CameraHudFx instance;

    private PhotoCamera photo;

    [SerializeField, HideInInspector] private RectTransform hud;
    [SerializeField, HideInInspector] private RawImage scan, noise, band;
    [SerializeField, HideInInspector] private Image recDot;
    [SerializeField, HideInInspector] private TextMeshProUGUI recText, modeText, zoomText, message;
    private Texture2D noiseTex;
    private float openedAt;
    private bool wasOpen;
    private float messageUntil;

    public static void Message(string text)
    {
        if (instance == null || instance.message == null) return;
        instance.message.text = text;
        instance.messageUntil = Time.unscaledTime + 2.6f;
    }

    private void Awake()
    {
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (noiseTex != null) Destroy(noiseTex);
    }

    private void Start()
    {
        photo = FindFirstObjectByType<PhotoCamera>();
        if (hud == null)
            Build();
        if (photo == null || hud == null || noise == null)
        {
            enabled = false;
            return;
        }

        Canvas canvas = hud.GetComponentInParent<Canvas>(true);
        if (canvas != null)
        {
            RectTransform canvasRect = canvas.rootCanvas.GetComponent<RectTransform>();
            hud.position = canvasRect.position;
            hud.sizeDelta = canvasRect.rect.size;
        }
        noiseTex = new Texture2D(192, 108, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        noise.texture = noiseTex;
        message.alpha = 0f;
        Restyle();
    }

    private Image[] zoomTicks;
    private float albumPulseAt = -10f;
    private AlbumController album;
    private AudioSource osdAudio;

    public static void AlbumFull()
    {
        if (instance == null) return;
        instance.albumPulseAt = Time.unscaledTime;
        ScientistBarks.Bark("album_full");
        AudioClip clip = Resources.Load<AudioClip>("Sfx/battery_denied");
        if (clip == null) return;
        if (instance.osdAudio == null)
        {
            instance.osdAudio = instance.gameObject.AddComponent<AudioSource>();
            instance.osdAudio.playOnAwake = false;
            instance.osdAudio.spatialBlend = 0f;
        }
        instance.osdAudio.PlayOneShot(clip, 0.5f);
    }

    private TextMeshProUGUI photosText;

    private void Restyle()
    {
        if (band != null) band.gameObject.SetActive(false);
        if (scan != null) scan.gameObject.SetActive(false);
        if (noise != null) noise.gameObject.SetActive(false);
        Transform vignette = hud.Find("Vinheta");
        if (vignette != null) vignette.gameObject.SetActive(false);
        if (modeText != null) modeText.transform.parent.gameObject.SetActive(false);
        if (zoomText != null) zoomText.gameObject.SetActive(false);
        album = FindFirstObjectByType<AlbumController>();

        Color ink = new Color(0.93f, 0.93f, 0.9f, 0.9f);
        TMP_FontAsset font = recText != null ? recText.font : null;

        RectTransform pr = Rect("Fotos", hud, new Vector2(1f, 1f), new Vector2(-335f, -62f), new Vector2(260f, 40f));
        photosText = Text(pr, font, 24f, Vector2.zero, TextAlignmentOptions.Right, ink);

        RectTransform zr = Rect("ZoomRuler", hud, new Vector2(1f, 0f), new Vector2(-40f, 58f), new Vector2(10 * 10f + 64f, 24f));
        TextMeshProUGUI w = Text(zr, font, 22f, Vector2.zero, TextAlignmentOptions.Left, ink);
        w.text = "W";
        TextMeshProUGUI tl = Text(zr, font, 22f, Vector2.zero, TextAlignmentOptions.Right, ink);
        tl.text = "T";
        zoomTicks = new Image[10];
        for (int i = 0; i < 10; i++)
        {
            Image tick = Img("Tick", zr, ink);
            Place(tick.rectTransform, new Vector2(0f, 0.5f), new Vector2(26f + i * 10f, 0f), new Vector2(6f, 12f));
            tick.rectTransform.pivot = new Vector2(0f, 0.5f);
            zoomTicks[i] = tick;
        }

        RectTransform cross = Rect("Centro", hud, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f));
        Place(Img("H", cross, new Color(ink.r, ink.g, ink.b, 0.6f)).rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 2f));
        Place(Img("V", cross, new Color(ink.r, ink.g, ink.b, 0.6f)).rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 24f));
    }

    private void UpdateOsd()
    {
        if (photosText != null && album != null)
        {
            bool full = album.IsFull;
            float since = Time.unscaledTime - albumPulseAt;
            bool pulse = since < 0.9f && (!FlashSettings.Enabled || Mathf.Repeat(since * 5f, 1f) < 0.55f);
            photosText.text = Localization.T("FOTOS") + " " + album.Count + "/" + album.Max;
            photosText.color = full ? (pulse ? new Color(1f, 0.25f, 0.2f, 1f) : new Color(0.85f, 0.16f, 0.14f, 0.95f)) : new Color(0.93f, 0.93f, 0.9f, 0.9f);
        }
        if (zoomTicks != null && photo != null)
        {
            int lit = Mathf.RoundToInt(photo.ZoomAmount * (zoomTicks.Length - 1)) + 1;
            for (int i = 0; i < zoomTicks.Length; i++)
                zoomTicks[i].color = i < lit ? new Color(0.93f, 0.93f, 0.9f, 0.9f) : new Color(0.93f, 0.93f, 0.9f, 0.22f);
        }
    }

    private RectTransform Rect(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.gameObject.layer = parent.gameObject.layer;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = anchor;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        return r;
    }

    private Image Img(string name, RectTransform parent, Color color)
    {
        Image i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        i.gameObject.layer = parent.gameObject.layer;
        i.transform.SetParent(parent, false);
        i.color = color;
        i.raycastTarget = false;
        return i;
    }

    private static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = anchor;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    public void Build()
    {
        photo = FindFirstObjectByType<PhotoCamera>(FindObjectsInactive.Include);
        if (photo == null || photo.cameraHUD == null)
            return;
        if (hud != null) SceneBake.Kill(hud.gameObject);
        Transform oldLayer = photo.cameraHUD.transform.Find("EfeitoCamera");
        if (oldLayer != null) SceneBake.Kill(oldLayer.gameObject);
        RectTransform hudRoot = photo.cameraHUD.GetComponent<RectTransform>();
        Canvas canvas = photo.cameraHUD.GetComponentInParent<Canvas>(true);
        if (hudRoot == null || canvas == null)
            return;

        RectTransform canvasRect = canvas.rootCanvas.GetComponent<RectTransform>();
        hud = new GameObject("EfeitoCamera", typeof(RectTransform)).GetComponent<RectTransform>();
        hud.gameObject.layer = hudRoot.gameObject.layer;
        hud.SetParent(hudRoot, false);
        hud.anchorMin = hud.anchorMax = new Vector2(0.5f, 0.5f);
        hud.pivot = new Vector2(0.5f, 0.5f);
        hud.position = canvasRect.position;
        hud.sizeDelta = canvasRect.rect.size.x > 10f ? canvasRect.rect.size : new Vector2(1920f, 1080f);
        hud.SetAsFirstSibling();

        TMP_FontAsset font = null;
        foreach (TMP_Text t in photo.cameraHUD.GetComponentsInChildren<TMP_Text>(true))
        {
            if (font == null) font = t.font;
            string s = t.text == null ? string.Empty : t.text.Trim();
            if (s.StartsWith("Fotos"))
                t.gameObject.SetActive(false);
            else if (s.Contains("MODO TEMPORAL"))
                t.gameObject.SetActive(false);
        }

        Texture2D lines = new Texture2D(1, 3, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        lines.SetPixels(new[] { new Color(0f, 0f, 0f, 0.12f), Color.clear, Color.clear });
        lines.Apply();
        scan = Raw("Varredura", lines);
        scan.uvRect = new Rect(0f, 0f, 1f, 240f);

        noise = Raw("Granulado", null);
        noise.color = new Color(1f, 1f, 1f, 0.5f);

        Texture2D bandTex = new Texture2D(1, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 32; y++)
            bandTex.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.Sin(y / 31f * Mathf.PI) * 0.025f));
        bandTex.Apply();
        band = Raw("FaixaRolando", bandTex);
        band.rectTransform.anchorMin = new Vector2(0f, 0f);
        band.rectTransform.anchorMax = new Vector2(1f, 0f);
        band.rectTransform.sizeDelta = new Vector2(0f, 40f);

        Texture2D vig = new Texture2D(64, 64, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float dx = (x - 31.5f) / 31.5f, dy = (y - 31.5f) / 31.5f;
                float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
                vig.SetPixel(x, y, new Color(0f, 0f, 0f, Mathf.Clamp01((d - 0.55f) * 1.1f) * 0.55f));
            }
        vig.Apply();
        Raw("Vinheta", vig);

        RectTransform header = new GameObject("Gravacao", typeof(RectTransform)).GetComponent<RectTransform>();
        header.SetParent(hud, false);
        header.anchorMin = header.anchorMax = new Vector2(0f, 1f);
        header.pivot = new Vector2(0f, 1f);
        header.anchoredPosition = new Vector2(40f, -34f);
        header.sizeDelta = new Vector2(400f, 40f);

        recDot = new GameObject("PontoRec", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        recDot.transform.SetParent(header, false);
        recDot.rectTransform.anchorMin = recDot.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        recDot.rectTransform.anchoredPosition = new Vector2(10f, 0f);
        recDot.rectTransform.sizeDelta = new Vector2(14f, 14f);
        recDot.color = new Color(0.86f, 0.16f, 0.14f);
        recDot.raycastTarget = false;
        recText = Text(header, font, 24f, new Vector2(28f, 0f), TextAlignmentOptions.Left, new Color(0.93f, 0.93f, 0.9f));

        RectTransform footer = new GameObject("Modo", typeof(RectTransform)).GetComponent<RectTransform>();
        footer.SetParent(hud, false);
        footer.anchorMin = footer.anchorMax = new Vector2(0f, 0f);
        footer.pivot = new Vector2(0f, 0f);
        footer.anchoredPosition = new Vector2(40f, 58f);
        footer.sizeDelta = new Vector2(520f, 30f);
        modeText = Text(footer, font, 20f, Vector2.zero, TextAlignmentOptions.Left, new Color(0.93f, 0.93f, 0.9f, 0.85f));
        modeText.characterSpacing = 6f;
        modeText.text = "MODO TEMPORAL   LAB 1975";

        RectTransform zoomRect = new GameObject("Zoom", typeof(RectTransform)).GetComponent<RectTransform>();
        zoomRect.SetParent(hud, false);
        zoomRect.anchorMin = zoomRect.anchorMax = new Vector2(1f, 0f);
        zoomRect.pivot = new Vector2(1f, 0f);
        zoomRect.anchoredPosition = new Vector2(-40f, 58f);
        zoomRect.sizeDelta = new Vector2(260f, 30f);
        zoomText = Text(zoomRect, font, 20f, Vector2.zero, TextAlignmentOptions.Right, new Color(0.93f, 0.93f, 0.9f, 0.85f));

        message = Text(hud, font, 22f, new Vector2(0f, -150f), TextAlignmentOptions.Center, new Color(0.95f, 0.95f, 0.92f));
        message.rectTransform.anchorMin = message.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        message.rectTransform.sizeDelta = new Vector2(1100f, 40f);
        message.alpha = 0f;
    }

    private void Update()
    {
        if (photo == null || hud == null || recDot == null || noiseTex == null)
            return;

        bool open = photo.IsCameraMode;
        if (open && !wasOpen) openedAt = Time.time;
        wasOpen = open;
        if (!hud.gameObject.activeInHierarchy)
            return;

        float t = Time.time - openedAt;
        int secs = Mathf.FloorToInt(t);
        bool blink = !FlashSettings.Enabled || Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f;
        recDot.enabled = blink;
        recText.text = "REC  " + (secs / 3600).ToString("00") + ":" + (secs / 60 % 60).ToString("00") + ":" + (secs % 60).ToString("00");
        UpdateOsd();

        if (message != null)
            message.alpha = Mathf.MoveTowards(message.alpha, Time.unscaledTime < messageUntil ? 1f : 0f, Time.unscaledDeltaTime * 4f);
    }

    private RawImage Raw(string name, Texture tex)
    {
        RawImage img = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        img.gameObject.layer = hud.gameObject.layer;
        img.transform.SetParent(hud, false);
        img.transform.SetAsFirstSibling();
        RectTransform r = img.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        img.texture = tex;
        img.raycastTarget = false;
        return img;
    }

    private TextMeshProUGUI Text(RectTransform parent, TMP_FontAsset font, float size, Vector2 pos, TextAlignmentOptions align, Color color)
    {
        TextMeshProUGUI t = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        t.gameObject.layer = parent.gameObject.layer;
        t.transform.SetParent(parent, false);
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.enableWordWrapping = false;
        t.raycastTarget = false;
        RectTransform r = t.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        r.anchoredPosition = pos;
        return t;
    }
}
