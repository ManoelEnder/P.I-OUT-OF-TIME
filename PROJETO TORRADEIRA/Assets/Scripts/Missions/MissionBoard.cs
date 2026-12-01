using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Prancheta de objetivos, separada do álbum. Desliza da esquerda sem pausar o jogo.
// Abre/fecha com a tecla de Missões (M). Aparece sozinha por alguns segundos quando algo avança.
public class MissionBoard : MonoBehaviour
{
    private static readonly Color Ink = new Color(0.93f, 0.93f, 0.9f, 1f);
    private static readonly Color Dim = new Color(0.55f, 0.55f, 0.53f, 1f);
    private static readonly Color Done = new Color(0.5f, 0.5f, 0.48f, 1f);
    private static readonly Color Accent = new Color(0.85f, 0.12f, 0.12f, 1f);
    private const float Width = 560f;

    public static MissionBoard Instance { get; private set; }
    public bool IsOpen => open;

    private class Row
    {
        public RectTransform Root;
        public TextMeshProUGUI Check, Title, Count;
        public Image[] Segments;
        public bool WasDone;
    }

    private RectTransform card;
    private CanvasGroup group;
    private Row[] rows;
    private TextMeshProUGUI nextStep, keyHint;
    private MissionSystem missions;
    private TMP_FontAsset font;
    private bool open, peeking;
    private float show, peekUntil;
    private string lastSignature;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => TryInstall(s);
        TryInstall(SceneManager.GetActiveScene());
    }

    private static void TryInstall(Scene s)
    {
        if (s.name != "Principal" || FindFirstObjectByType<MissionBoard>() != null) return;
        new GameObject("MissionBoard", typeof(RectTransform)).AddComponent<MissionBoard>();
    }

    private void Awake()
    {
        Instance = this;
        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        font = art != null ? art.font : null;
        Build();
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private bool Blocked
    {
        get
        {
            if (PauseMenu.IsPaused || DefeatController.IsDefeated || LoadingScreen.IsLoading || LoreCutscenePlayer.IsPlaying) return true;
            if (RadioMessageUI.CameraOpen || VoidRescue.Active) return true;
            if (AssemblyStation.Instance != null && AssemblyStation.Instance.Running) return true;
            AlbumController album = FindFirstObjectByType<AlbumController>();
            return album != null && album.IsAlbumOpen;
        }
    }

    public void Toggle()
    {
        open = !open;
        peeking = false;
        UiSound.Play(open ? UiSound.Kind.Open : UiSound.Kind.Close);
        if (open) Refresh();
    }

    public void Peek(float seconds = 4.5f)
    {
        if (open) return;
        peeking = true;
        peekUntil = Time.unscaledTime + seconds;
        Refresh();
    }

    private void Update()
    {
        if (missions == null) missions = FindFirstObjectByType<MissionSystem>();
        bool blocked = Blocked;
        if (!blocked && GameInput.Pressed(GameInput.Missions)) Toggle();
        if (open && GameInput.Pressed(GameInput.Pause)) open = false;

        string sig = Signature();
        if (sig != lastSignature)
        {
            bool first = lastSignature == null;
            lastSignature = sig;
            Refresh();
            if (!first) Peek();
        }

        if (peeking && Time.unscaledTime > peekUntil) peeking = false;
        float target = !blocked && (open || peeking) ? 1f : 0f;
        show = Mathf.MoveTowards(show, target, Time.unscaledDeltaTime / 0.22f);
        float e = 1f - Mathf.Pow(1f - show, 3f);
        card.anchoredPosition = new Vector2(Mathf.Lerp(-Width - 40f, 28f, e), -150f);
        group.alpha = e;
        if (keyHint != null) keyHint.text = "[" + GameInput.BindingText("Missions", false) + "] " + Localization.T(open ? "fechar" : "abrir");
    }

    private string Signature()
    {
        if (missions == null) return "-";
        return missions.GetPhotoCount() + "/" + missions.GetPieceCount() + "/" + missions.GetLocationCount() + "/" +
               (missions.HasDiscoveredPiece() ? 1 : 0) + "/" + (missions.ReadyToDeliver ? 1 : 0) + "/" + VhsTape.CollectedCount;
    }

    private void Refresh()
    {
        if (missions == null || rows == null) return;
        SetRow(rows[0], "Tirar fotos", missions.GetPhotoCount(), missions.PhotosRequired);
        SetRow(rows[1], "Coletar peças da câmera", missions.GetPieceCount(), missions.PiecesRequired);
        SetRow(rows[2], "Descobrir uma peça com o visor", missions.HasDiscoveredPiece() ? 1 : 0, 1);
        SetRow(rows[3], "Fotografar lugares marcados", missions.GetLocationCount(), missions.LocationsRequired);
        SetRow(rows[4], "Entregar as peças no ponto de montagem", missions.Delivered ? 1 : 0, 1);
        bool tapes = VhsTape.CollectedCount > 0;
        rows[5].Root.gameObject.SetActive(tapes);
        if (tapes) SetRow(rows[5], "Opcional: juntar a fita quebrada", VhsTape.CollectedCount, VhsTape.Tapes.Length);

        string next = !missions.HasDiscoveredPiece() ? "Abra o visor e procure onde a imagem falha."
            : missions.GetPieceCount() < missions.PiecesRequired ? "Fotografe as peças escondidas e colete."
            : missions.GetLocationCount() < missions.LocationsRequired ? "Fotografe os lugares marcados no radar."
            : missions.GetPhotoCount() < missions.PhotosRequired ? "Tire mais fotos pelo laboratório."
            : "Leve as peças até o ponto de montagem.";
        nextStep.text = "<color=#D23A32>►</color> " + Localization.T(next);
    }

    private void SetRow(Row row, string title, int value, int required)
    {
        required = Mathf.Max(1, required);
        value = Mathf.Clamp(value, 0, required);
        bool complete = value >= required;
        if (complete && !row.WasDone && lastSignature != null && show > 0.01f) UiSound.Play(UiSound.Kind.Write, 0.8f);
        row.WasDone = complete;
        row.Check.text = complete ? "[X]" : "[ ]";
        row.Check.color = complete ? Accent : Ink;
        string t = Localization.T(title);
        row.Title.text = complete ? "<s>" + t + "</s>" : t;
        row.Title.color = complete ? Done : Ink;
        row.Count.text = value + "/" + required;
        float filled = (float)value / required * row.Segments.Length;
        for (int i = 0; i < row.Segments.Length; i++)
            row.Segments[i].color = i < Mathf.RoundToInt(filled) ? (complete ? Done : Ink) : new Color(0.22f, 0.22f, 0.22f, 1f);
    }

    private void Build()
    {
        Canvas c = gameObject.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 30200;
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight = 0.5f;

        card = NewRect("Prancheta", transform);
        card.anchorMin = card.anchorMax = new Vector2(0f, 1f);
        card.pivot = new Vector2(0f, 1f);
        card.sizeDelta = new Vector2(Width, 560f);
        group = card.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        Image bg = NewImage("Fundo", card, new Color(0.03f, 0.035f, 0.035f, 0.88f));
        Stretch(bg.rectTransform);
        Image bar = NewImage("Faixa", card, Accent);
        bar.rectTransform.anchorMin = new Vector2(0f, 0f);
        bar.rectTransform.anchorMax = new Vector2(0f, 1f);
        bar.rectTransform.pivot = new Vector2(0f, 0.5f);
        bar.rectTransform.sizeDelta = new Vector2(6f, 0f);
        bar.rectTransform.anchoredPosition = Vector2.zero;

        TextMeshProUGUI title = Label(card, "Titulo", "OBJETIVOS", 34f, Ink, TextAlignmentOptions.TopLeft);
        Top(title.rectTransform, 26f, -20f, 300f, 40f);
        TextMeshProUGUI lab = Label(card, "Sub", "LAB 1975", 20f, Accent, TextAlignmentOptions.TopRight);
        Top(lab.rectTransform, Width - 226f, -28f, 200f, 30f);
        Image line = NewImage("Linha", card, new Color(1f, 1f, 1f, 0.12f));
        Top(line.rectTransform, 26f, -68f, Width - 52f, 2f);

        rows = new Row[6];
        for (int i = 0; i < rows.Length; i++) rows[i] = BuildRow(card, -84f - i * 66f);

        nextStep = Label(card, "Proximo", "", 22f, Ink, TextAlignmentOptions.TopLeft);
        nextStep.textWrappingMode = TextWrappingModes.Normal;
        Top(nextStep.rectTransform, 26f, -488f, Width - 52f, 50f);
        keyHint = Label(card, "Tecla", "", 18f, Dim, TextAlignmentOptions.BottomRight);
        keyHint.rectTransform.anchorMin = keyHint.rectTransform.anchorMax = keyHint.rectTransform.pivot = new Vector2(1f, 0f);
        keyHint.rectTransform.anchoredPosition = new Vector2(-18f, 10f);
        keyHint.rectTransform.sizeDelta = new Vector2(300f, 24f);
    }

    private Row BuildRow(RectTransform parent, float y)
    {
        RectTransform r = NewRect("Linha", parent);
        Top(r, 0f, y, Width, 60f);
        Row row = new Row
        {
            Root = r,
            Check = Label(r, "Check", "[ ]", 24f, Ink, TextAlignmentOptions.TopLeft),
            Title = Label(r, "Titulo", "", 24f, Ink, TextAlignmentOptions.TopLeft),
            Count = Label(r, "Conta", "", 22f, Dim, TextAlignmentOptions.TopRight),
        };
        Top(row.Check.rectTransform, 26f, -6f, 60f, 30f);
        Top(row.Title.rectTransform, 80f, -6f, Width - 200f, 30f);
        row.Title.enableAutoSizing = true;
        row.Title.fontSizeMin = 16f;
        row.Title.fontSizeMax = 24f;
        Top(row.Count.rectTransform, Width - 126f, -6f, 100f, 30f);
        row.Segments = new Image[10];
        float segW = (Width - 106f) / 10f;
        for (int s = 0; s < 10; s++)
        {
            Image seg = NewImage("Seg", r, Dim);
            Top(seg.rectTransform, 80f + s * segW, -40f, segW - 5f, 6f);
            row.Segments[s] = seg;
        }
        return row;
    }

    private static void Top(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
        r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(x, y);
        r.sizeDelta = new Vector2(w, h);
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        Image i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        i.transform.SetParent(parent, false);
        i.color = color;
        i.raycastTarget = false;
        return i;
    }

    private TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align)
    {
        TextMeshProUGUI t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.outlineWidth = 0.1f;
        t.outlineColor = new Color32(0, 0, 0, 200);
        return t;
    }
}
