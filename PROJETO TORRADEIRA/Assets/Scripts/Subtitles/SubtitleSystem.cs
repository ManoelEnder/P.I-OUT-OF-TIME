using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum Speaker { Scientist, Player, Narrator }

public class SubtitleSystem : MonoBehaviour
{
    public class Line
    {
        public TextMeshProUGUI Text;
        public TextMeshProUGUI Name;
        public RectTransform Root;
        public CanvasGroup Group;
        public Image Background;
        public Vector2 BasePos;
        public float MaxWidth;
        public float NameHeight;
        public bool UseBackground;
    }

    private static SubtitleSystem instance;
    private Canvas canvas;
    private Line current;

    private static SubtitleSystem Get()
    {
        if (instance != null) return instance;
        GameObject go = new GameObject("Subtitles", typeof(RectTransform));
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SubtitleSystem>();
        instance.canvas = go.AddComponent<Canvas>();
        instance.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        instance.canvas.sortingOrder = 31200;
        CanvasScaler cs = go.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.matchWidthOrHeight = 0.5f;
        return instance;
    }

    public static string SpeakerName(Speaker s) => s switch
    {
        Speaker.Scientist => "● " + Localization.T("RADIO") + "  //  " + Localization.T("CIENTISTA"),
        Speaker.Player => "▶ " + Localization.T("VOCÊ"),
        _ => string.Empty,
    };

    private static Color SpeakerColor(Speaker s) => s switch
    {
        Speaker.Scientist => GameSettings.Accent,
        Speaker.Player => new Color(0.75f, 0.85f, 0.95f),
        _ => new Color(0.93f, 0.95f, 0.9f),
    };

    public static Line Begin(Speaker speaker, Color textColor)
    {
        SubtitleSystem s = Get();
        s.Clear();
        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        float scale = GameSettings.SubtitleScale;

        GameObject rootGo = new GameObject("Row", typeof(RectTransform), typeof(CanvasGroup));
        rootGo.transform.SetParent(s.transform, false);
        Line line = new Line { Root = (RectTransform)rootGo.transform, Group = rootGo.GetComponent<CanvasGroup>() };
        line.Root.anchorMin = line.Root.anchorMax = new Vector2(0.5f, 0f);
        line.Root.pivot = new Vector2(0.5f, 0f);
        line.MaxWidth = 1300f * Mathf.Min(scale, 1.25f);
        line.Root.sizeDelta = new Vector2(line.MaxWidth, 60f * scale);

        line.BasePos = line.Root.anchoredPosition = new Vector2(0f, 46f);
        line.Group.alpha = 0f;

        line.Background = new GameObject("Fundo", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        line.Background.transform.SetParent(line.Root, false);
        RectTransform br = line.Background.rectTransform;
        br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = new Vector2(-22f, -12f); br.offsetMax = new Vector2(22f, 10f);
        line.Background.color = new Color(0f, 0f, 0f, 0.78f);
        line.Background.raycastTarget = false;
        line.UseBackground = speaker == Speaker.Narrator && GameSettings.SubtitleBackground;
        line.Background.enabled = line.UseBackground;

        if (speaker != Speaker.Narrator)
        {
            line.NameHeight = 32f * scale;
            line.Name = NewText(line.Root, art, SpeakerName(speaker), 26f * scale, SpeakerColor(speaker));
            RectTransform nr = line.Name.rectTransform;
            nr.anchorMin = new Vector2(0f, 1f); nr.anchorMax = new Vector2(1f, 1f);
            nr.pivot = new Vector2(0.5f, 1f);
            nr.offsetMin = new Vector2(0f, -line.NameHeight); nr.offsetMax = Vector2.zero;
        }
        line.Text = NewText(line.Root, art, string.Empty, 40f * scale, textColor);
        line.Text.textWrappingMode = TextWrappingModes.Normal;
        RectTransform tr = line.Text.rectTransform;
        tr.anchorMin = new Vector2(0f, 0f); tr.anchorMax = new Vector2(1f, 1f);
        tr.offsetMin = Vector2.zero; tr.offsetMax = new Vector2(0f, -line.NameHeight);
        line.Text.alignment = TextAlignmentOptions.Bottom;
        line.Text.lineSpacing = 8f;

        rootGo.SetActive(GameSettings.Subtitles);
        s.current = line;
        return line;
    }

    private void LateUpdate()
    {
        if (current != null && current.Root != null && current.Text != null) Fit(current);
    }

    private static void Fit(Line l)
    {
        Vector2 free = l.Text.GetPreferredValues(l.Text.text, Mathf.Infinity, Mathf.Infinity);
        float nameW = l.Name != null ? l.Name.GetPreferredValues(l.Name.text, Mathf.Infinity, Mathf.Infinity).x : 0f;
        float w = Mathf.Clamp(Mathf.Max(free.x, nameW) + 4f, 40f, l.MaxWidth);
        float h = string.IsNullOrEmpty(l.Text.text) ? 0f : l.Text.GetPreferredValues(l.Text.text, w, Mathf.Infinity).y;
        l.Root.sizeDelta = new Vector2(w, h + l.NameHeight);
        if (l.Background != null) l.Background.gameObject.SetActive(h > 0f && l.UseBackground);
    }

    public static void End(Line line)
    {
        if (line != null && line.Root != null) Destroy(line.Root.gameObject);
        if (instance != null && instance.current == line) instance.current = null;
    }

    private void Clear()
    {
        if (current != null && current.Root != null) Destroy(current.Root.gameObject);
        current = null;
    }

    public static Line ShowTimed(Speaker speaker, string text, float seconds)
    {
        Line line = Begin(speaker, new Color(0.95f, 0.95f, 0.92f));
        line.Text.text = text;
        line.Group.alpha = 1f;
        Fit(line);
        Get().StartCoroutine(Get().AutoEnd(line, seconds));
        return line;
    }

    private System.Collections.IEnumerator AutoEnd(Line line, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        for (float t = 0f; t < 0.25f && line.Root != null; t += Time.unscaledDeltaTime)
        {
            line.Group.alpha = 1f - t / 0.25f;
            yield return null;
        }
        End(line);
    }

    private static TextMeshProUGUI NewText(RectTransform parent, LoadingScreenArt art, string value, float size, Color color)
    {
        GameObject go = new GameObject("Texto", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (art != null && art.font != null) t.font = art.font;
        t.text = value;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.outlineWidth = 0.18f;
        t.outlineColor = new Color32(0, 0, 0, 255);
        t.raycastTarget = false;
        return t;
    }
}
