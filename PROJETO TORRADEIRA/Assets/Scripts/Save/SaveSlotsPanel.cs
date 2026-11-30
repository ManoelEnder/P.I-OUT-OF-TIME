using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Escolha de slots de save (botao JOGAR do menu), no estilo de etiquetas de fita VHS.
// Cada slot mostra vazio/ocupado, fotos, pecas e data do ultimo save.
// Slot vazio: novo jogo. Slot ocupado: continuar, novo jogo (sobrescreve) ou apagar, com confirmacao.
// Mouse, teclado e controle; tempo nao escalado.
public class SaveSlotsPanel : MonoBehaviour
{
    private class Entry
    {
        public string text;
        public Action action;
        public RectTransform rect;
        public TextMeshProUGUI label;
        public Image marker, tape;
    }

    public static bool IsOpen => instance != null;
    private static SaveSlotsPanel instance;

    private readonly List<Entry> entries = new List<Entry>();
    private RectTransform list, panel;
    private TextMeshProUGUI title, hint;
    private CanvasGroup group;
    private TMP_FontAsset font;
    private int selected;
    private float openedAt;
    private int focusSlot = -1;
    private string confirm;          // acao pendente de confirmacao
    private Action confirmAction;
    private bool closing;
    private AudioSource sfx;

    public static void Open()
    {
        if (instance != null || OptionsMenu.IsOpen) return;
        GameObject go = new GameObject("SaveSlots", typeof(RectTransform));
        instance = go.AddComponent<SaveSlotsPanel>();
        instance.Build();
    }

    private void Build()
    {
        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        font = art != null ? art.font : null;
        Canvas c = gameObject.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 31500;
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;
        if (EventSystem.current == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

        RectTransform root = (RectTransform)transform;
        Image dim = Img(root, new Color(0f, 0f, 0f, 0.88f));
        dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one;
        dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
        dim.raycastTarget = true;

        panel = Rect(root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 820f));
        title = Text(panel, "", 44f, Color.white, TextAlignmentOptions.Top);
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(1200f, 60f));
        list = Rect(panel, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(1200f, 600f));
        hint = Text(panel, Localization.T("[↑↓] escolher   [ENTER] confirmar   [ESC] voltar"), 20f, new Color(0.6f, 0.6f, 0.57f), TextAlignmentOptions.Center);
        Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(1200f, 36f));

        openedAt = Time.unscaledTime;
        ShowSlots();
    }

    // ---------- Telas ----------
    private void ShowSlots()
    {
        focusSlot = -1;
        confirm = null;
        title.text = Localization.T("ESCOLHA UMA FITA");
        Clear();
        for (int i = 1; i <= GameSave.SlotCount; i++)
        {
            int slot = i;
            GameSave.SlotInfo info = GameSave.Peek(slot);
            string head = Localization.T("FITA") + " " + slot.ToString("00");
            string body = info.used
                ? string.Format(Localization.T("FOTOS {0}/{1}   PEÇAS {2}/{3}   {4}"), info.photos, Mathf.Max(info.photosRequired, info.photos),
                    info.pieces, Mathf.Max(info.piecesRequired, info.pieces), info.savedAt.ToString("dd/MM/yyyy  HH:mm"))
                : "<color=#6E6E6A>" + Localization.T("— VAZIA —") + "</color>";
            Add(head + "\n<size=70%>" + body + "</size>", () => { if (info.used) ShowSlot(slot); else GameSave.NewGame(slot); }, 150f, true);
        }
        Add(Localization.T("VOLTAR"), Close, 70f, false);
        Select(0);
    }

    private void ShowSlot(int slot)
    {
        focusSlot = slot;
        confirm = null;
        title.text = Localization.T("FITA") + " " + slot.ToString("00");
        Clear();
        Add(Localization.T("CONTINUAR"), () => GameSave.ContinueGame(slot), 80f, false);
        Add(Localization.T("NOVO JOGO (APAGA ESTA FITA)"), () => Ask(Localization.T("Gravar um jogo novo por cima desta fita?"), () => GameSave.NewGame(slot)), 80f, false);
        Add(Localization.T("APAGAR FITA"), () => Ask(Localization.T("Apagar esta fita para sempre?"), () => { GameSave.Delete(slot); ShowSlots(); }), 80f, false);
        Add(Localization.T("VOLTAR"), ShowSlots, 80f, false);
        Select(0);
    }

    private void Ask(string question, Action yes)
    {
        confirm = question;
        confirmAction = yes;
        title.text = question;
        Clear();
        Add(Localization.T("NÃO"), () => { if (focusSlot > 0) ShowSlot(focusSlot); else ShowSlots(); }, 80f, false);
        Add("<color=#D23A32>" + Localization.T("SIM") + "</color>", () => confirmAction?.Invoke(), 80f, false);
        Select(0); // padrao seguro: NAO
    }

    // ---------- Linhas ----------
    private void Clear()
    {
        foreach (Entry e in entries) if (e.rect != null) Destroy(e.rect.gameObject);
        entries.Clear();
    }

    private void Add(string text, Action action, float height, bool tape)
    {
        float y = 0f;
        foreach (Entry e in entries) y += e.rect.sizeDelta.y + 16f;
        Entry en = new Entry { text = text, action = action };
        en.rect = Rect(list, new Vector2(0.5f, 1f), new Vector2(0f, -y), new Vector2(1200f, height));
        int index = entries.Count;
        // Etiqueta de fita: retangulo claro com faixa escura (so nos slots).
        en.tape = Img(en.rect, tape ? new Color(0.9f, 0.88f, 0.82f, 0.08f) : new Color(1f, 1f, 1f, 0.001f));
        en.tape.rectTransform.anchorMin = Vector2.zero; en.tape.rectTransform.anchorMax = Vector2.one;
        en.tape.rectTransform.offsetMin = en.tape.rectTransform.offsetMax = Vector2.zero;
        en.tape.raycastTarget = true;
        EventTrigger et = en.tape.gameObject.AddComponent<EventTrigger>();
        var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        click.callback.AddListener(_ => { Select(index); Activate(); });
        var hover = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        hover.callback.AddListener(_ => Select(index));
        et.triggers.Add(click);
        et.triggers.Add(hover);
        en.marker = Img(en.rect, GameSettings.Accent);
        Place(en.marker.rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(8f, height * 0.5f));
        en.label = Text(en.rect, text, tape ? 36f : 32f, Color.white, TextAlignmentOptions.MidlineLeft);
        en.label.textWrappingMode = TextWrappingModes.Normal;
        Place(en.label.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(1140f, height));
        entries.Add(en);
    }

    private void Select(int i)
    {
        selected = Mathf.Clamp(i, 0, entries.Count - 1);
        for (int k = 0; k < entries.Count; k++)
        {
            bool on = k == selected;
            entries[k].marker.enabled = on;
            entries[k].label.color = on ? Color.white : new Color(0.62f, 0.62f, 0.6f);
        }
    }

    private void Activate()
    {
        if (selected < 0 || selected >= entries.Count) return;
        Action a = entries[selected].action;
        Click();
        a?.Invoke();
        if (LoadingScreen.IsLoading) Close();
    }

    private void Update()
    {
        float t = Time.unscaledTime - openedAt;
        if (!closing)
        {
            group.alpha = Mathf.Clamp01(t / 0.2f);
            panel.anchoredPosition = new Vector2(0f, Mathf.Lerp(-30f, 0f, 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.25f), 3f)));
        }
        if (closing || t < 0.15f || entries.Count == 0) return;

        Keyboard k = Keyboard.current;
        Gamepad g = Gamepad.current;
        bool up = (k != null && (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame)) || (g != null && g.dpad.up.wasPressedThisFrame);
        bool down = (k != null && (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame)) || (g != null && g.dpad.down.wasPressedThisFrame);
        bool ok = (k != null && (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) || (g != null && g.buttonSouth.wasPressedThisFrame);
        bool back = (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame);

        if (back)
        {
            if (confirm != null || focusSlot > 0) { if (confirm != null && focusSlot > 0) ShowSlot(focusSlot); else ShowSlots(); }
            else Close();
            Click();
        }
        else if (up) { Select((selected + entries.Count - 1) % entries.Count); Click(); }
        else if (down) { Select((selected + 1) % entries.Count); Click(); }
        else if (ok) Activate();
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
        Destroy(gameObject);
    }

    private void Click()
    {
        AudioClip clip = Resources.Load<AudioClip>("Sfx/cam_off");
        if (clip != null) sfx.PlayOneShot(clip, 0.25f);
    }

    // ---------- UI ----------
    private TextMeshProUGUI Text(RectTransform parent, string value, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject("Texto", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = value;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    private static Image Img(RectTransform parent, Color color)
    {
        Image i = new GameObject("Image", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        i.transform.SetParent(parent, false);
        i.color = color;
        i.raycastTarget = false;
        return i;
    }

    private static RectTransform Rect(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform r = new GameObject("Rect", typeof(RectTransform)).GetComponent<RectTransform>();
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
}
