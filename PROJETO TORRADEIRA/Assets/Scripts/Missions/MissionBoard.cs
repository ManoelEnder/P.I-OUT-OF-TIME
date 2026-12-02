using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Prancheta de objetivos, separada do álbum. Desliza da esquerda sem pausar o jogo.
// Abre/fecha só com a tecla de Missões (M).
public class MissionBoard : MonoBehaviour
{
    private static readonly Color Ink = new Color(0.93f, 0.93f, 0.9f, 1f);
    private static readonly Color Dim = new Color(0.55f, 0.55f, 0.53f, 1f);
    private static readonly Color Done = new Color(0.5f, 0.5f, 0.48f, 1f);
    private static readonly Color Accent = new Color(0.85f, 0.12f, 0.12f, 1f);
    private const float Width = 660f;

    public static MissionBoard Instance { get; private set; }
    public bool IsOpen => open;
    public bool Visible => show > 0.02f;

    private class Row
    {
        public RectTransform Root;
        public TextMeshProUGUI Check, Title, Count;
        public Image[] Segments, BoxEdges;
        public Image BoxFill;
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
        if (!blocked && GameInput.Pressed(GameInput.Missions) && (open || !FirstRoomLock.Deny())) Toggle();
        if (open && GameInput.Pressed(GameInput.Pause)) open = false;

        // só atualiza o conteúdo; a prancheta aparece apenas quando o jogador aperta a tecla
        string sig = Signature();
        if (sig != lastSignature)
        {
            lastSignature = sig;
            Refresh();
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
        nextStep.text = Localization.T(next);
        title.text = Localization.T("OBJETIVOS");
        nextLabel.text = Localization.T("PRÓXIMO PASSO");
        Layout();
    }

    // Empilha as linhas pela altura real do texto (título longo quebra em 2 linhas, nada encolhe).
    private void Layout()
    {
        float y = -96f;
        foreach (Row row in rows)
        {
            if (!row.Root.gameObject.activeSelf) continue;
            row.Title.ForceMeshUpdate();
            float th = Mathf.Max(30f, row.Title.GetPreferredValues(row.Title.text, TitleW, 0f).y);
            row.Title.rectTransform.sizeDelta = new Vector2(TitleW, th);
            foreach (Image seg in row.Segments)
            {
                RectTransform sr = seg.rectTransform;
                sr.anchoredPosition = new Vector2(sr.anchoredPosition.x, -th - 12f);
            }
            float h = th + 30f;
            Top(row.Root, 0f, y, Width, h);
            y -= h + 10f;
        }
        nextLabel.rectTransform.anchoredPosition = new Vector2(36f, y - 8f);
        nextStep.ForceMeshUpdate();
        float nh = Mathf.Max(30f, nextStep.GetPreferredValues(nextStep.text, Width - 96f, 0f).y);
        Top(nextStep.rectTransform, 62f, y - 40f, Width - 96f, nh);
        y -= 40f + nh + 22f;
        keyHint.rectTransform.anchoredPosition = new Vector2(36f, y);
        card.sizeDelta = new Vector2(Width, -y + 30f);
        rail.rectTransform.sizeDelta = new Vector2(3f, -y + 6f);
    }

    private void SetRow(Row row, string title, int value, int required)
    {
        required = Mathf.Max(1, required);
        value = Mathf.Clamp(value, 0, required);
        bool complete = value >= required;
        if (complete && !row.WasDone && lastSignature != null && show > 0.01f) UiSound.Play(UiSound.Kind.Write, 0.8f);
        row.WasDone = complete;

        // caixinha desenhada: vazia, ou cheia de vermelho com o ✓
        row.BoxFill.enabled = complete;
        foreach (Image e in row.BoxEdges) e.color = complete ? Accent : Ink;
        row.Check.text = complete ? "X" : "";

        string t = Localization.T(title);
        row.Title.text = complete ? "<s>" + t + "</s>" : t;
        row.Title.color = complete ? Done : Ink;
        row.Count.text = value + "<color=#C8C8C0>/" + required + "</color>";
        row.Count.color = complete ? Accent : Ink;

        // barra fina: trilho claro + preenchimento (vermelho quando completa)
        int n = row.Segments.Length;
        int filled = Mathf.RoundToInt((float)value / required * n);
        for (int i = 0; i < n; i++)
            row.Segments[i].color = i < filled ? (complete ? Accent : Ink) : new Color(1f, 1f, 1f, 0.18f);
    }

    private const float TitleW = Width - 210f;
    private Image rail;
    private TextMeshProUGUI nextLabel, title;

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

        // sem fundo: só um trilho vermelho fino à esquerda, como marcação de prancheta
        rail = NewImage("Trilho", card, Accent);
        Top(rail.rectTransform, 12f, -12f, 3f, 540f);

        title = Label(card, "Titulo", Localization.T("OBJETIVOS"), 40f, Ink, TextAlignmentOptions.TopLeft);
        title.characterSpacing = 6f;
        Top(title.rectTransform, 34f, -10f, 360f, 48f);
        TextMeshProUGUI lab = Label(card, "Sub", "LAB · 1975", 20f, Accent, TextAlignmentOptions.TopRight);
        Top(lab.rectTransform, Width - 230f, -24f, 200f, 30f);
        Image line = NewImage("Linha", card, new Color(1f, 1f, 1f, 0.55f));
        Top(line.rectTransform, 36f, -64f, 120f, 3f);
        Image line2 = NewImage("Linha2", card, new Color(1f, 1f, 1f, 0.18f));
        Top(line2.rectTransform, 160f, -65f, Width - 196f, 1f);

        rows = new Row[6];
        for (int i = 0; i < rows.Length; i++) rows[i] = BuildRow(card);

        nextLabel = Label(card, "ProximoTitulo", Localization.T("PRÓXIMO PASSO"), 18f, Accent, TextAlignmentOptions.TopLeft);
        nextLabel.characterSpacing = 4f;
        nextLabel.rectTransform.anchorMin = nextLabel.rectTransform.anchorMax = nextLabel.rectTransform.pivot = new Vector2(0f, 1f);
        nextLabel.rectTransform.sizeDelta = new Vector2(Width - 72f, 26f);
        Image arrow = NewImage("Seta", nextLabel.rectTransform, Accent);
        arrow.rectTransform.anchorMin = arrow.rectTransform.anchorMax = arrow.rectTransform.pivot = new Vector2(0f, 1f);
        arrow.rectTransform.anchoredPosition = new Vector2(0f, -34f);
        arrow.rectTransform.sizeDelta = new Vector2(14f, 14f);

        nextStep = Label(card, "Proximo", "", 24f, Ink, TextAlignmentOptions.TopLeft);
        nextStep.textWrappingMode = TextWrappingModes.Normal;
        keyHint = Label(card, "Tecla", "", 18f, Dim, TextAlignmentOptions.TopLeft);
        keyHint.rectTransform.anchorMin = keyHint.rectTransform.anchorMax = keyHint.rectTransform.pivot = new Vector2(0f, 1f);
        keyHint.rectTransform.sizeDelta = new Vector2(300f, 24f);
    }

    private Row BuildRow(RectTransform parent)
    {
        RectTransform r = NewRect("Linha", parent);
        Top(r, 0f, 0f, Width, 60f);
        Row row = new Row
        {
            Root = r,
            Check = Label(r, "Check", "", 22f, Ink, TextAlignmentOptions.Center),
            Title = Label(r, "Titulo", "", 24f, Ink, TextAlignmentOptions.TopLeft),
            Count = Label(r, "Conta", "", 24f, Ink, TextAlignmentOptions.TopRight),
        };

        // caixinha 22x22: sombra, preenchimento e 4 bordas
        Image shadow = NewImage("Sombra", r, new Color(0f, 0f, 0f, 0.55f));
        Top(shadow.rectTransform, 38f, -6f, 24f, 24f);
        row.BoxFill = NewImage("Caixa", r, Accent);
        Top(row.BoxFill.rectTransform, 36f, -4f, 22f, 22f);
        row.BoxEdges = new[]
        {
            NewImage("Borda", r, Ink), NewImage("Borda", r, Ink), NewImage("Borda", r, Ink), NewImage("Borda", r, Ink),
        };
        Top(row.BoxEdges[0].rectTransform, 36f, -4f, 22f, 3f);
        Top(row.BoxEdges[1].rectTransform, 36f, -23f, 22f, 3f);
        Top(row.BoxEdges[2].rectTransform, 36f, -4f, 3f, 22f);
        Top(row.BoxEdges[3].rectTransform, 55f, -4f, 3f, 22f);
        row.Check.transform.SetAsLastSibling();
        Top(row.Check.rectTransform, 36f, -2f, 22f, 24f);

        Top(row.Title.rectTransform, 76f, 0f, TitleW, 30f);
        row.Title.textWrappingMode = TextWrappingModes.Normal;
        row.Title.lineSpacing = -8f;
        Top(row.Count.rectTransform, Width - 130f, 0f, 96f, 30f);

        row.Segments = new Image[10];
        float barW = Width - 76f - 34f;
        float segW = barW / 10f;
        for (int s = 0; s < 10; s++)
        {
            Image seg = NewImage("Seg", r, Dim);
            Top(seg.rectTransform, 76f + s * segW, -40f, segW - 4f, 5f);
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
        // sem painel atrás: contorno + sombra para ler em cima de qualquer parede
        t.outlineWidth = 0.18f;
        t.outlineColor = new Color32(0, 0, 0, 235);
        Material m = t.fontMaterial;
        m.EnableKeyword("UNDERLAY_ON");
        m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.8f));
        m.SetFloat("_UnderlayOffsetX", 0.7f);
        m.SetFloat("_UnderlayOffsetY", -0.7f);
        m.SetFloat("_UnderlayDilate", 0.5f);
        m.SetFloat("_UnderlaySoftness", 0.25f);
        return t;
    }
}
