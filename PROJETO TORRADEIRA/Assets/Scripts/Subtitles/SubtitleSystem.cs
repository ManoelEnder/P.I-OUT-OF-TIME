using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum Speaker { Scientist, Player, Narrator }

// Sistema unico de legendas: cutscenes, radio do cientista e falas do player.
// Le as opcoes (ligada, tamanho, fundo) e mostra quem fala por NOME + simbolo, nunca so por cor.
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

    // Abre uma linha de legenda (o texto e preenchido por quem chamou, ex.: maquina de escrever).
    // Com legendas desligadas devolve uma linha invisivel (quem chamou nao precisa checar).
    public static Line Begin(Speaker speaker, Color textColor)
    {
        SubtitleSystem s = Get();
        s.Clear();
        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        float scale = GameSettings.SubtitleScale;

        GameObject rootGo = new GameObject("Linha", typeof(RectTransform), typeof(CanvasGroup));
        rootGo.transform.SetParent(s.transform, false);
        Line line = new Line { Root = (RectTransform)rootGo.transform, Group = rootGo.GetComponent<CanvasGroup>() };
        line.Root.anchorMin = line.Root.anchorMax = new Vector2(0.5f, 0f);
        line.Root.pivot = new Vector2(0.5f, 0f);
        line.Root.sizeDelta = new Vector2(1240f * Mathf.Min(scale, 1.25f), 170f * scale);
        // Area segura de TV: 5% acima da borda.
        line.BasePos = line.Root.anchoredPosition = new Vector2(0f, 1080f * 0.05f + 40f);
        line.Group.alpha = 0f;

        line.Background = new GameObject("Fundo", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        line.Background.transform.SetParent(line.Root, false);
        RectTransform br = line.Background.rectTransform;
        br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = new Vector2(-24f, -14f); br.offsetMax = new Vector2(24f, 10f);
        line.Background.color = new Color(0f, 0f, 0f, 0.72f);
        line.Background.raycastTarget = false;
        line.Background.enabled = GameSettings.SubtitleBackground;

        if (speaker != Speaker.Narrator)
        {
            line.Name = NewText(line.Root, art, SpeakerName(speaker), 24f * scale, SpeakerColor(speaker));
            line.Name.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            line.Name.rectTransform.sizeDelta = new Vector2(line.Root.sizeDelta.x, 30f * scale);
            line.Name.rectTransform.anchorMin = line.Name.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            line.Name.rectTransform.pivot = new Vector2(0.5f, 1f);
        }
        line.Text = NewText(line.Root, art, string.Empty, 34f * scale, textColor);
        line.Text.textWrappingMode = TextWrappingModes.Normal;
        RectTransform tr = line.Text.rectTransform;
        tr.anchorMin = new Vector2(0f, 0f); tr.anchorMax = new Vector2(1f, 1f);
        tr.offsetMin = Vector2.zero; tr.offsetMax = new Vector2(0f, speaker == Speaker.Narrator ? 0f : -34f * scale);
        line.Text.alignment = TextAlignmentOptions.Top;

        rootGo.SetActive(GameSettings.Subtitles);
        s.current = line;
        return line;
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

    // Legenda simples com tempo (usada pelas cutscenes e pelas reacoes do player).
    public static Line ShowTimed(Speaker speaker, string text, float seconds)
    {
        Line line = Begin(speaker, new Color(0.95f, 0.95f, 0.92f));
        line.Text.text = text;
        line.Group.alpha = 1f;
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
        t.outlineWidth = 0.12f;
        t.outlineColor = new Color32(0, 0, 0, 230);
        t.raycastTarget = false;
        return t;
    }
}
