using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class OptionsMenu : MonoBehaviour
{
    private class Row
    {
        public string label;
        public Func<string> value;
        public Action left, right, activate;
        public RectTransform rect;
        public TextMeshProUGUI labelText, valueText;
        public Image marker;
        public Func<float> getF;
        public Action<float> setF;
        public RectTransform bar;
        public Image[] segs;
        public RectTransform leftHit, rightHit;
    }

    public static bool IsOpen => instance != null;
    private static OptionsMenu instance;

    private static readonly string[] Tabs = { "ÁUDIO", "VÍDEO E EFEITOS", "LEGENDAS", "CONTROLES", "JOGO" };
    private const float MaxRowHeight = 44f;
    // Altura da lista: cabe tudo entre as abas e o aviso no rodape.
    private const float ListHeight = 616f;
    // Linhas encolhem quando a aba tem muitas opcoes (ex.: CONTROLES), para nenhuma ficar escondida.
    private float RowHeight = MaxRowHeight;
    private int VisibleRows => Mathf.Max(1, Mathf.FloorToInt(ListHeight / RowHeight + 0.01f));

    private Action onClose;
    private int tab, selected, scroll;
    private readonly List<Row> rows = new List<Row>();
    private RectTransform listRoot, panel;
    private TextMeshProUGUI[] tabTexts;
    private TextMeshProUGUI hint, notice;
    private CanvasGroup group;
    private TMP_FontAsset font;
    private float openedAt, noticeUntil;
    private bool rebinding, rebindPad, closing;
    private AudioSource sfx;
    private static AudioClip tickClip;

    public static void Open(Action onClosed)
    {
        if (instance != null) return;
        GameObject go = new GameObject("OptionsMenu", typeof(RectTransform));
        DontDestroyOnLoad(go);
        instance = go.AddComponent<OptionsMenu>();
        instance.onClose = onClosed;
        instance.Build();
    }

    private void Build()
    {
        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        font = art != null ? art.font : null;
        Canvas c = gameObject.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 31600;
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        if (EventSystem.current == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.ignoreListenerPause = true;
        sfx.spatialBlend = 0f;

        RectTransform root = (RectTransform)transform;
        Image dim = Img(root, "Fundo", new Color(0f, 0f, 0f, 0.86f));
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        panel = Rect(root, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500f, 900f));
        TextMeshProUGUI title = Text(panel, Localization.T("OPÇÕES"), 46f, Color.white, TextAlignmentOptions.TopLeft);
        Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(20f, -10f), new Vector2(800f, 60f));
        TextMeshProUGUI tape = Text(panel, "LAB 1975   " + Localization.T("FITA") + " 01", 22f, new Color(0.55f, 0.55f, 0.52f), TextAlignmentOptions.TopRight);
        Place(tape.rectTransform, new Vector2(1f, 1f), new Vector2(-20f, -22f), new Vector2(600f, 40f));

        tabTexts = new TextMeshProUGUI[Tabs.Length];
        float x = 20f;
        for (int i = 0; i < Tabs.Length; i++)
        {
            int index = i;
            TextMeshProUGUI t = Text(panel, Localization.T(Tabs[i]), 26f, Color.white, TextAlignmentOptions.Left);
            t.raycastTarget = true;
            float w = t.GetPreferredValues().x + 40f;
            Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(x, -90f), new Vector2(w, 40f));
            AddClick(t.gameObject, () => SetTab(index));
            tabTexts[i] = t;
            x += w + 10f;
        }
        Image line = Img(panel, "Row", new Color(1f, 1f, 1f, 0.15f));
        Place(line.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(1460f, 2f));

        RectTransform mask = Rect(panel, "List", new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(1460f, ListHeight));
        mask.gameObject.AddComponent<RectMask2D>();
        listRoot = Rect(mask, "Linhas", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1460f, 10f));

        notice = Text(panel, "", 24f, GameSettings.Accent, TextAlignmentOptions.Center);
        Place(notice.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1400f, 36f));
        hint = Text(panel, "", 28f, new Color(0.82f, 0.82f, 0.78f), TextAlignmentOptions.Center);
        Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1460f, 44f));

        openedAt = Time.unscaledTime;
        SetTab(0);
    }

    private void Fill()
    {
        foreach (Row r in rows) if (r.rect != null) Destroy(r.rect.gameObject);
        rows.Clear();
        switch (tab)
        {
            case 0:
                Slider("VOLUME GERAL", () => PlayerPrefs.GetFloat("GameVolume", 1f), v => SetMaster(v));
                Slider("MÚSICA", () => GameSettings.MusicVolume, v => GameSettings.MusicVolume = v);
                Slider("VOZ DO RÁDIO", () => GameSettings.VoiceVolume, v => GameSettings.VoiceVolume = v);
                Slider("AMBIENTE", () => GameSettings.AmbientVolume, v => GameSettings.AmbientVolume = v);
                break;
            case 1:
                Choice("QUALIDADE", new[] { "BAIXA", "MÉDIA", "ALTA" }, () => (int)GameSettings.Quality, i => GameSettings.Quality = (GraphicsQuality)i);
                Slider("BRILHO", () => PlayerPrefs.GetFloat("GameBrightness", 1f), SetBrightness);
                Toggle("FLASHES", () => FlashSettings.Enabled, v => FlashSettings.Enabled = v);
                Toggle("TREMOR DE TELA", () => GameSettings.ScreenShake, v => GameSettings.ScreenShake = v);
                Toggle("GLITCH", () => GameSettings.Glitch, v => GameSettings.Glitch = v);
                Toggle("GRÃO", () => GameSettings.Grain, v => GameSettings.Grain = v);
                Toggle("MOTION BLUR", () => GameSettings.MotionBlur, v => GameSettings.MotionBlur = v);
                Toggle("BALANÇO DA CÂMERA", () => GameSettings.HeadBob, v => GameSettings.HeadBob = v);
                Choice("DALTONISMO", new[] { "DESLIGADO", "PROTANOPIA", "DEUTERANOPIA", "TRITANOPIA" },
                    () => (int)GameSettings.ColorBlind, i => GameSettings.ColorBlind = (ColorBlindMode)i);
                break;
            case 2:
                Toggle("LEGENDAS", () => GameSettings.Subtitles, v => GameSettings.Subtitles = v);
                Choice("TAMANHO", new[] { "PEQUENO", "MÉDIO", "GRANDE", "ENORME" },
                    () => (int)GameSettings.SubtitleSize, i => GameSettings.SubtitleSize = (SubtitleSize)i);
                Toggle("FUNDO ESCURO", () => GameSettings.SubtitleBackground, v => GameSettings.SubtitleBackground = v);
                Action("TESTAR LEGENDA", () => SubtitleSystem.ShowTimed(Speaker.Scientist, Localization.T("Dica importante: não morra. De nada."), 3f, true));
                break;
            case 3:
                Slider("SENSIBILIDADE", () => PlayerPrefs.GetFloat("MouseSensitivity", 1f), SetSensitivity);
                Slider("ANALÓGICO", () => (GameSettings.GamepadLookSpeed - 0.3f) / 2.7f, v => GameSettings.GamepadLookSpeed = 0.3f + v * 2.7f);
                Toggle("INVERTER EIXO Y", () => GameSettings.InvertY, v => GameSettings.InvertY = v);
                Choice("TROCAR TECLAS DO", new[] { "TECLADO", "CONTROLE" }, () => rebindPad ? 1 : 0, i => { rebindPad = i == 1; Refresh(); });
                foreach ((string label, string action) in GameInput.Rebindable)
                {
                    string a = action;
                    rows.Add(new Row { label = label, value = () => "[ " + GameInput.BindingText(a, rebindPad) + " ]", activate = () => Rebind(a) });
                }
                Action("RESTAURAR TECLAS", () => { GameInput.ResetBindings(); Notice(Localization.T("Teclas restauradas.")); });
                break;
            case 4:
                Choice("IDIOMA", new[] { Localization.NativeName(Language.PortugueseBrazil), Localization.NativeName(Language.English), Localization.NativeName(Language.Spanish) },
                    () => (int)Localization.Current, i => { Localization.Current = (Language)i; Rebuild(); }, false);
                Choice("DIFICULDADE", new[] { "FÁCIL", "NORMAL", "DIFÍCIL" }, () => (int)GameSettings.Difficulty, i => GameSettings.Difficulty = (Difficulty)i);
                Toggle("SUSTO ATENUADO", () => GameSettings.MildJumpscare, v => GameSettings.MildJumpscare = v);
                Action("RESTAURAR PADRÃO", () => { GameSettings.ResetAll(); Notice(Localization.T("Opções restauradas.")); });
                break;
        }
        Action("VOLTAR", Close);
        BuildRows();
    }

    private void Slider(string label, Func<float> get, Action<float> set)
    {
        rows.Add(new Row
        {
            label = label,
            value = () => Mathf.RoundToInt(Mathf.Clamp01(get()) * 10f) * 10 + "%",
            getF = get,
            setF = set,
            left = () => set(Mathf.Clamp01(Mathf.Round(get() * 10f - 1f) / 10f)),
            right = () => set(Mathf.Clamp01(Mathf.Round(get() * 10f + 1f) / 10f)),
        });
        rows[rows.Count - 1].activate = rows[rows.Count - 1].right;
    }

    private void Toggle(string label, Func<bool> get, Action<bool> set)
    {
        Action flip = () => set(!get());
        rows.Add(new Row { label = label, value = () => "[ " + Localization.T(get() ? "LIGADO" : "DESLIGADO") + " ]", left = flip, right = flip, activate = flip });
    }

    private void Choice(string label, string[] options, Func<int> get, Action<int> set, bool translate = true)
    {
        int n = options.Length;
        rows.Add(new Row
        {
            label = label,
            value = () => "◄  " + (translate ? Localization.T(options[Mathf.Clamp(get(), 0, n - 1)]) : options[Mathf.Clamp(get(), 0, n - 1)]) + "  ►",
            left = () => set((get() + n - 1) % n),
            right = () => set((get() + 1) % n),
            activate = () => set((get() + 1) % n),
        });
    }

    private void Action(string label, Action act)
    {
        rows.Add(new Row { label = label, value = () => string.Empty, activate = act });
    }

    private void BuildRows()
    {
        RowHeight = Mathf.Min(MaxRowHeight, ListHeight / Mathf.Max(1, rows.Count));
        for (int i = 0; i < rows.Count; i++)
        {
            Row r = rows[i];
            int index = i;
            r.rect = Rect(listRoot, "Row", new Vector2(0.5f, 1f), new Vector2(0f, -i * RowHeight), new Vector2(1460f, RowHeight));
            Image hit = Img(r.rect, "HitArea", new Color(1f, 1f, 1f, 0.001f));
            Stretch(hit.rectTransform);
            hit.raycastTarget = true;
            AddClick(hit.gameObject, () => { Select(index); Use(r.activate); }, () => Select(index));
            r.marker = Img(r.rect, "Marker", GameSettings.Accent);
            Place(r.marker.rectTransform, new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(6f, 28f));
            r.labelText = Text(r.rect, Localization.T(r.label), 28f, Color.white, TextAlignmentOptions.MidlineLeft);
            Place(r.labelText.rectTransform, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(700f, RowHeight));
            r.valueText = Text(r.rect, string.Empty, 28f, Color.white, TextAlignmentOptions.MidlineRight);
            Place(r.valueText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(700f, RowHeight));
            if (r.setF != null) BuildBar(r, index);
            else if (r.left != null && r.left != r.right)
            {
                r.leftHit = ArrowHit(r, index, () => r.left);
                r.rightHit = ArrowHit(r, index, () => r.right);
            }
        }
        selected = Mathf.Clamp(selected, 0, rows.Count - 1);
        Refresh();
    }

    private void BuildBar(Row r, int index)
    {
        r.bar = Rect(r.rect, "Barra", new Vector2(1f, 0.5f), new Vector2(-130f, 0f), new Vector2(340f, 22f));
        Image hit = Img(r.bar, "HitArea", new Color(1f, 1f, 1f, 0.001f));
        Place(hit.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, RowHeight));
        hit.raycastTarget = true;
        r.segs = new Image[10];
        for (int i = 0; i < 10; i++)
        {
            Image seg = Img(r.bar, "Seg", Color.white);
            Place(seg.rectTransform, new Vector2(0f, 0.5f), new Vector2(i * 34f, 0f), new Vector2(28f, 18f));
            r.segs[i] = seg;
        }
        EventTrigger et = hit.gameObject.AddComponent<EventTrigger>();
        void Hook(EventTriggerType type)
        {
            var e = new EventTrigger.Entry { eventID = type };
            e.callback.AddListener(d => { Select(index); SetFromPointer(r, (PointerEventData)d); });
            et.triggers.Add(e);
        }
        Hook(EventTriggerType.PointerDown);
        Hook(EventTriggerType.Drag);
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => Select(index));
        et.triggers.Add(enter);
    }

    private void SetFromPointer(Row r, PointerEventData d)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(r.bar, d.position, d.pressEventCamera, out Vector2 local)) return;
        float k = Mathf.Clamp01((local.x - r.bar.rect.xMin + 3f) / r.bar.rect.width);
        float v = Mathf.Round(k * 10f) / 10f;
        if (Mathf.Approximately(v, r.getF())) return;
        r.setF(v);
        Tick();
        Refresh();
    }

    private RectTransform ArrowHit(Row r, int index, Func<Action> action)
    {
        RectTransform h = Rect(r.rect, "Seta", new Vector2(1f, 0.5f), Vector2.zero, new Vector2(56f, RowHeight));
        Image img = Img(h, "HitArea", new Color(1f, 1f, 1f, 0.001f));
        Stretch(img.rectTransform);
        img.raycastTarget = true;
        AddClick(img.gameObject, () => { Select(index); Use(action()); }, () => Select(index));
        return h;
    }

    private void Rebuild()
    {
        Destroy(gameObject);
        instance = null;
        Open(onClose);
        instance.SetTab(4);
    }

    private void SetTab(int t)
    {
        tab = (t + Tabs.Length) % Tabs.Length;
        selected = 0;
        scroll = 0;
        for (int i = 0; i < tabTexts.Length; i++)
        {
            tabTexts[i].color = i == tab ? Color.white : new Color(0.5f, 0.5f, 0.48f);
            tabTexts[i].text = (i == tab ? "► " : "  ") + Localization.T(Tabs[i]);
        }
        Fill();
        Tick();
    }

    private void Refresh()
    {
        if (selected < scroll) scroll = selected;
        if (selected >= scroll + VisibleRows) scroll = selected - VisibleRows + 1;
        listRoot.anchoredPosition = new Vector2(0f, scroll * RowHeight);
        for (int i = 0; i < rows.Count; i++)
        {
            Row r = rows[i];
            bool sel = i == selected;
            r.marker.enabled = sel;
            r.labelText.color = sel ? Color.white : new Color(0.62f, 0.62f, 0.6f);
            r.valueText.color = r.labelText.color;
            r.valueText.text = r.value != null ? r.value() : string.Empty;
            if (r.segs != null)
            {
                int lit = Mathf.RoundToInt(Mathf.Clamp01(r.getF()) * 10f);
                Color on = sel ? Color.white : new Color(0.62f, 0.62f, 0.6f);
                for (int s = 0; s < r.segs.Length; s++) r.segs[s].color = s < lit ? on : new Color(0.27f, 0.27f, 0.26f);
            }
            if (r.leftHit != null)
            {
                float w = r.valueText.GetPreferredValues(r.valueText.text).x;
                r.rightHit.anchoredPosition = new Vector2(-20f + 10f, 0f);
                r.leftHit.anchoredPosition = new Vector2(-20f - w + 46f, 0f);
            }
        }
        hint.text = Localization.T(rebinding
            ? "Aperte a nova tecla...  [ESC] cancela"
            : "[↑↓] escolher   [←→] ajustar   [TAB] trocar aba   [ESC] voltar");
    }

    private void Update()
    {
        float t = Time.unscaledTime - openedAt;
        if (!closing)
        {
            group.alpha = Mathf.Clamp01(t / 0.2f);
            panel.anchoredPosition = new Vector2(0f, Mathf.Lerp(-30f, 0f, 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.25f), 3f)));
        }
        if (Time.unscaledTime > noticeUntil) notice.text = string.Empty;
        if (rebinding || closing || t < 0.15f) return;

        Keyboard k = Keyboard.current;
        Gamepad g = Gamepad.current;
        bool up = (k != null && (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame)) || (g != null && g.dpad.up.wasPressedThisFrame);
        bool down = (k != null && (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame)) || (g != null && g.dpad.down.wasPressedThisFrame);
        bool left = (k != null && (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame)) || (g != null && g.dpad.left.wasPressedThisFrame);
        bool right = (k != null && (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame)) || (g != null && g.dpad.right.wasPressedThisFrame);
        bool ok = (k != null && (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) || (g != null && g.buttonSouth.wasPressedThisFrame);
        bool back = (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame);
        bool shift = k != null && (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed);
        bool tabKey = k != null && k.tabKey.wasPressedThisFrame;
        bool prevTab = (tabKey && shift) || (g != null && g.leftShoulder.wasPressedThisFrame);
        bool nextTab = (tabKey && !shift) || (g != null && g.rightShoulder.wasPressedThisFrame);
        float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
        if (wheel > 0.01f) up = true;
        else if (wheel < -0.01f) down = true;

        if (back) { Close(); return; }
        if (prevTab) SetTab(tab - 1);
        else if (nextTab) SetTab(tab + 1);
        else if (up) Select((selected + rows.Count - 1) % rows.Count);
        else if (down) Select((selected + 1) % rows.Count);
        else if (left) Use(rows[selected].left);
        else if (right) Use(rows[selected].right);
        else if (ok) Use(rows[selected].activate);
    }

    private void Select(int i)
    {
        if (i == selected) return;
        selected = i;
        Tick();
        Refresh();
    }

    private void Use(Action a)
    {
        if (a == null) return;
        a();
        Tick();
        if (instance == this && !closing) Refresh();
    }

    private void Rebind(string action)
    {
        rebinding = true;
        Refresh();
        GameInput.StartRebind(action, rebindPad, conflict =>
        {
            rebinding = false;
            if (this == null) return;
            if (!string.IsNullOrEmpty(conflict))
                Notice(string.Format(Localization.T("Atenção: a mesma tecla já é usada em \"{0}\"."), Localization.T(conflict)));
            Refresh();
        });
    }

    private void Notice(string text)
    {
        notice.text = text;
        noticeUntil = Time.unscaledTime + 3f;
    }

    private void Close()
    {
        if (closing) return;
        closing = true;
        StartCoroutine(CloseRoutine());
    }

    private System.Collections.IEnumerator CloseRoutine()
    {
        for (float t = 0f; t < 0.15f; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / 0.15f;
            yield return null;
        }
        instance = null;
        Action cb = onClose;
        Destroy(gameObject);
        cb?.Invoke();
    }

    private static void SetMaster(float v)
    {
        PlayerPrefs.SetFloat("GameVolume", v);
        PlayerPrefs.Save();
        AudioListener.volume = v;
        if (MusicManager.instance != null) MusicManager.instance.ApplyChannelVolume();
        AudioSettings a = FindFirstObjectByType<AudioSettings>();
        if (a != null) a.SetVolume(v);
    }

    private static void SetBrightness(float v)
    {
        PlayerPrefs.SetFloat("GameBrightness", v);
        PlayerPrefs.Save();
        BrightnessSettings b = FindFirstObjectByType<BrightnessSettings>();
        if (b != null) b.SetBrightness(v);
    }

    private static void SetSensitivity(float v)
    {
        v = Mathf.Max(0.05f, v);
        PlayerPrefs.SetFloat("MouseSensitivity", v);
        PlayerPrefs.Save();
        SensitivitySettings s = FindFirstObjectByType<SensitivitySettings>();
        if (s != null) s.SetSensitivity(v);
        PlayerMovement p = FindFirstObjectByType<PlayerMovement>();
        if (p != null) p.ReloadSensitivity();
    }

    private void Tick()
    {
        if (tickClip == null)
        {
            const int rate = 44100;
            int n = rate / 40;
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float x = (float)i / rate;
                d[i] = Mathf.Sin(2f * Mathf.PI * 1800f * x) * Mathf.Exp(-x * 220f) * 0.5f;
            }
            tickClip = AudioClip.Create("UiTick", n, 1, rate, false);
            tickClip.SetData(d, 0);
        }
        sfx.PlayOneShot(tickClip, 0.35f);
    }

    private void AddClick(GameObject go, Action click, Action hover = null)
    {
        EventTrigger et = go.AddComponent<EventTrigger>();
        var c = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        c.callback.AddListener(_ => click());
        et.triggers.Add(c);
        if (hover != null)
        {
            var h = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            h.callback.AddListener(_ => hover());
            et.triggers.Add(h);
        }
    }

    private TextMeshProUGUI Text(RectTransform parent, string value, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject("Texto", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = value;
        t.fontSize = size * (GameSettings.LargeUI ? 1.15f : 1f);
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    private static Image Img(RectTransform parent, string name, Color color)
    {
        Image i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        i.transform.SetParent(parent, false);
        i.color = color;
        i.raycastTarget = false;
        return i;
    }

    private static RectTransform Rect(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = anchor;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        return r;
    }

    private static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = r.pivot = anchor;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }
}
