using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class SaveSlotsPanel : MonoBehaviour
{
    private class Entry
    {
        public GameObject go;
        public Action action;
        public ButtonHoverEffect hover;
    }

    public static bool IsOpen => instance != null;
    private static SaveSlotsPanel instance;

    private static readonly Color Paper = new Color(0.95f, 0.95f, 0.92f, 1f);
    private static readonly Color Frame = new Color(0.85f, 0.85f, 0.82f, 0.9f);

    private readonly List<Entry> entries = new List<Entry>();
    private readonly List<GameObject> hiddenButtons = new List<GameObject>();
    private RectTransform screen;
    private Button template;
    private TMP_Text header;
    private string headerText;
    private GameObject backCanvas;
    private CanvasGroup rowsGroup;
    private RectTransform rows;
    private int selected;
    private float openedAt;
    private int focusSlot = -1;
    private bool asking;
    private bool closing;
    private int lastActivateFrame = -1;
    private AudioSource sfx;

    public static void Open()
    {
        if (instance != null || OptionsMenu.IsOpen || LoadingScreen.IsLoading) return;
        GameObject ms = GameObject.Find("MenuScreen");
        if (ms == null) return;
        GameObject go = new GameObject("SaveSlots");
        instance = go.AddComponent<SaveSlotsPanel>();
        instance.Build((RectTransform)ms.transform);
    }

    private void Build(RectTransform menuScreen)
    {
        screen = menuScreen;
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;
        sfx.ignoreListenerPause = true;

        foreach (Button b in screen.GetComponentsInChildren<Button>(false))
        {
            if (template == null || b.name == "Credits") template = b;
            hiddenButtons.Add(b.gameObject);
        }
        foreach (GameObject b in hiddenButtons) b.SetActive(false);

        Transform h = screen.Find("Header");
        header = h != null ? h.GetComponent<TMP_Text>() : null;
        if (header != null) headerText = header.text;

        rows = new GameObject("SlotRows", typeof(RectTransform)).GetComponent<RectTransform>();
        rows.SetParent(screen, false);
        rows.anchorMin = Vector2.zero;
        rows.anchorMax = Vector2.one;
        rows.offsetMin = rows.offsetMax = Vector2.zero;
        rowsGroup = rows.gameObject.AddComponent<CanvasGroup>();

        BuildBackBox();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        ShowSlots();
    }

    private void BuildBackBox()
    {
        backCanvas = new GameObject("SaveSlotsBack", typeof(RectTransform));
        backCanvas.transform.SetParent(transform, false);
        Canvas c = backCanvas.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 31500;
        CanvasScaler cs = backCanvas.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1280f, 720f);
        cs.matchWidthOrHeight = 0.5f;
        backCanvas.AddComponent<GraphicRaycaster>();

        RectTransform box = Rect((RectTransform)backCanvas.transform, "Back", Vector2.zero, new Vector2(36f, 32f), new Vector2(250f, 58f));
        Image hit = box.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0.35f);
        Button bb = box.gameObject.AddComponent<Button>();
        bb.transition = Selectable.Transition.None;
        bb.navigation = new Navigation { mode = Navigation.Mode.None };
        bb.onClick.AddListener(Back);
        Line(box, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 2f));
        Line(box, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 2f));
        Line(box, Vector2.zero, new Vector2(0f, 1f), new Vector2(2f, 0f));
        Line(box, new Vector2(1f, 0f), Vector2.one, new Vector2(2f, 0f));

        RectTransform key = Rect(box, "EscKey", new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(62f, 34f));
        key.pivot = new Vector2(1f, 0.5f);
        key.gameObject.AddComponent<Image>().color = new Color(0.85f, 0.85f, 0.82f, 1f);
        TMP_Text kt = Label(key, "ESC", 20f, new Color(0.03f, 0.03f, 0.03f, 1f));
        kt.alignment = TextAlignmentOptions.Center;

        TMP_Text lt = Label(box, "< " + Localization.T("VOLTAR"), 24f, Paper);
        lt.alignment = TextAlignmentOptions.Center;
        lt.rectTransform.offsetMax = new Vector2(-80f, 0f);
    }

    private void Line(RectTransform parent, Vector2 min, Vector2 max, Vector2 size)
    {
        RectTransform r = new GameObject("Frame", typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = min;
        r.anchorMax = max;
        r.pivot = new Vector2(min.x, min.y);
        r.sizeDelta = size;
        r.anchoredPosition = Vector2.zero;
        Image i = r.gameObject.AddComponent<Image>();
        i.color = Frame;
        i.raycastTarget = false;
    }

    private TMP_Text Label(RectTransform parent, string text, float size, Color color)
    {
        RectTransform r = new GameObject("Label", typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        TextMeshProUGUI t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (header != null) t.font = header.font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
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

    private void SetHeader(string text)
    {
        if (header == null) return;
        header.text = text;
        ((RectTransform)header.transform).anchoredPosition = new Vector2(0f, -40f);
    }

    private void ShowSlots()
    {
        focusSlot = -1;
        asking = false;
        SetHeader(Localization.T("ESCOLHA UMA FITA"));
        Clear();
        for (int i = 1; i <= GameSave.SlotCount; i++)
        {
            int slot = i;
            GameSave.SlotInfo info = GameSave.Peek(slot);
            string head = Localization.T("FITA") + " " + slot.ToString("00");
            string body = info.used
                ? string.Format(Localization.T("FOTOS {0}/{1}  PEÇAS {2}/{3}"), info.photos, Mathf.Max(info.photosRequired, info.photos),
                    info.pieces, Mathf.Max(info.piecesRequired, info.pieces))
                : Localization.T("VAZIA");
            Add(head + "\n<size=46%>" + body + "</size>", () => { if (info.used) ShowSlot(slot); else GameSave.NewGame(slot); }, 42f, 92f);
        }
        Select(0);
    }

    private void ShowSlot(int slot)
    {
        focusSlot = slot;
        asking = false;
        SetHeader(Localization.T("FITA") + " " + slot.ToString("00"));
        Clear();
        Add(Localization.T("CONTINUAR"), () => GameSave.ContinueGame(slot), 44f, 70f);
        Add(Localization.T("NOVO JOGO"), () => Ask(Localization.T("Gravar um jogo novo por cima desta fita?"), () => GameSave.NewGame(slot)), 44f, 70f);
        Add(Localization.T("APAGAR FITA"), () => Ask(Localization.T("Apagar esta fita para sempre?"), () => { GameSave.Delete(slot); ShowSlots(); }), 44f, 70f);
        Select(0);
    }

    private void Ask(string question, Action yes)
    {
        asking = true;
        SetHeader(question);
        Clear();
        Add(Localization.T("NÃO"), () => { if (focusSlot > 0) ShowSlot(focusSlot); else ShowSlots(); }, 56f, 80f);
        Add(Localization.T("SIM"), yes, 56f, 80f);
        Select(0);
    }

    private void Clear()
    {
        foreach (Entry e in entries) if (e.go != null) Destroy(e.go);
        entries.Clear();
        openedAt = Time.unscaledTime;
    }

    private void Add(string text, Action action, float fontSize, float height)
    {
        float y = -104f;
        foreach (Entry e in entries) y -= ((RectTransform)e.go.transform).sizeDelta.y + 14f;

        GameObject go = Instantiate(template.gameObject, rows);
        go.name = "Row";
        go.SetActive(true);
        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = new Vector2(0f, y);
        r.sizeDelta = new Vector2(600f, height);

        Button b = go.GetComponent<Button>();
        b.onClick = new Button.ButtonClickedEvent();
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        int index = entries.Count;
        b.onClick.AddListener(() => { Select(index); Activate(); });

        TMP_Text label = go.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.richText = true;
            label.fontSize = fontSize;
            label.lineSpacing = 4f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = text;
        }
        ButtonHoverEffect hover = go.GetComponent<ButtonHoverEffect>();
        if (hover != null)
        {
            hover.SetBaseText(text);
            hover.SetHoverScale(1f);
        }

        EventTrigger et = go.AddComponent<EventTrigger>();
        EventTrigger.Entry enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => Select(index));
        et.triggers.Add(enter);

        entries.Add(new Entry { go = go, action = action, hover = hover });
    }

    private void Select(int i)
    {
        if (entries.Count == 0) return;
        selected = Mathf.Clamp(i, 0, entries.Count - 1);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(entries[selected].go);
    }

    private void Activate()
    {
        if (closing || selected < 0 || selected >= entries.Count || lastActivateFrame == Time.frameCount) return;
        lastActivateFrame = Time.frameCount;
        Action a = entries[selected].action;
        Click();
        a?.Invoke();
        if (LoadingScreen.IsLoading) closing = true;
    }

    private void Back()
    {
        if (closing) return;
        Click();
        if (asking && focusSlot > 0) ShowSlot(focusSlot);
        else if (asking || focusSlot > 0) ShowSlots();
        else Close();
    }

    private void Update()
    {
        float t = Time.unscaledTime - openedAt;
        rowsGroup.alpha = Mathf.Clamp01(t / 0.12f) * (Mathf.Repeat(t * 37f, 1f) > 0.25f || t > 0.2f ? 1f : 0.4f);
        if (closing || t < 0.12f || entries.Count == 0) return;

        Keyboard k = Keyboard.current;
        Gamepad g = Gamepad.current;
        bool up = (k != null && (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame)) || (g != null && g.dpad.up.wasPressedThisFrame);
        bool down = (k != null && (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame)) || (g != null && g.dpad.down.wasPressedThisFrame);
        bool ok = (k != null && (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) || (g != null && g.buttonSouth.wasPressedThisFrame);
        bool back = (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame);

        if (back) Back();
        else if (up) Select((selected + entries.Count - 1) % entries.Count);
        else if (down) Select((selected + 1) % entries.Count);
        else if (ok) Activate();
    }

    private void Close()
    {
        if (closing) return;
        closing = true;
        Clear();
        if (rows != null) Destroy(rows.gameObject);
        SetHeader(headerText);
        foreach (GameObject b in hiddenButtons) if (b != null) b.SetActive(true);
        if (EventSystem.current != null && hiddenButtons.Count > 0) EventSystem.current.SetSelectedGameObject(hiddenButtons[0]);
        instance = null;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (rows != null) Destroy(rows.gameObject);
    }

    private void Click()
    {
        AudioClip clip = Resources.Load<AudioClip>("Sfx/cam_off");
        if (clip != null) sfx.PlayOneShot(clip, 0.25f);
    }
}
