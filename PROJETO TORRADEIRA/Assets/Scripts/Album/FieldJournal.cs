using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Cabeçalho e rodapé do álbum: título, contador de fotos e página, dicas de tecla.
// (As missões saíram daqui: agora ficam na MissionBoard.)
public class FieldJournal : MonoBehaviour
{
    private static readonly Color Ink = new Color(0.93f, 0.93f, 0.9f, 1f);
    private static readonly Color Dim = new Color(0.62f, 0.62f, 0.6f, 1f);
    private const string AccentHex = "#D23A32";

    private RectTransform panel;
    private TMP_FontAsset font;
    private TextMeshProUGUI title, counter, footer;
    private RectTransform counterBox;
    private bool built;

    public bool OnMissionsPage => false;

    public void Init(GameObject albumPanel, Transform photoContainer, TMP_FontAsset textFont)
    {
        panel = albumPanel != null ? albumPanel.transform as RectTransform : null;
        font = textFont;
    }

    public void OnOpened(int startPage)
    {
        Build();
        Refresh();
    }

    public void ShowPage(int target) { }
    public void TogglePage() { }

    private void LateUpdate()
    {
        if (built && panel != null && panel.gameObject.activeInHierarchy) Refresh();
    }

    private void Refresh()
    {
        AlbumController album = GetComponent<AlbumController>();
        if (!built || album == null) return;
        int count = album.Count;
        string fotos = count == 1 ? Localization.T("1 FOTO") : string.Format(Localization.T("{0} FOTOS"), count);
        counter.text = "<color=" + AccentHex + ">●</color> " + fotos +
                       "   <color=#6A6A66>·</color>   " + string.Format(Localization.T("PÁGINA {0}/{1}"), album.Page + 1, album.PageCount);
        float w = counter.GetPreferredValues(counter.text, Mathf.Infinity, 40f).x + 44f;
        counterBox.sizeDelta = new Vector2(w, 40f);
        footer.text = Localization.T("[←→] trocar foto   [SCROLL] página   [X] descartar   [TAB] fechar");
    }

    private void Build()
    {
        if (built || panel == null) return;

        RectTransform header = NewRect("AlbumHeader", panel);
        header.anchorMin = header.anchorMax = new Vector2(0.5f, 1f);
        header.pivot = new Vector2(0.5f, 1f);
        header.sizeDelta = new Vector2(700f, 110f);
        header.anchoredPosition = new Vector2(0f, -18f);

        title = Label(header, "Titulo", Localization.T("ÁLBUM DE CAMPO"), 34f, Ink, TextAlignmentOptions.Center);
        Place(title.rectTransform, new Vector2(0f, -22f), new Vector2(700f, 44f));

        // contador como uma etiqueta de fita: fundo escuro, ponto vermelho, centralizado sob o título
        counterBox = NewRect("Contador", header);
        counterBox.anchorMin = counterBox.anchorMax = new Vector2(0.5f, 1f);
        counterBox.pivot = new Vector2(0.5f, 1f);
        counterBox.anchoredPosition = new Vector2(0f, -54f);
        Image tag = counterBox.gameObject.AddComponent<Image>();
        tag.color = new Color(0f, 0f, 0f, 0.55f);
        tag.raycastTarget = false;
        counter = Label(counterBox, "Texto", "", 24f, Ink, TextAlignmentOptions.Center);
        RectTransform cr = counter.rectTransform;
        cr.anchorMin = Vector2.zero; cr.anchorMax = Vector2.one; cr.offsetMin = cr.offsetMax = Vector2.zero;

        footer = Label(panel, "Dicas", "", 22f, Dim, TextAlignmentOptions.Center);
        RectTransform f = footer.rectTransform;
        f.anchorMin = f.anchorMax = new Vector2(0.5f, 0f);
        f.pivot = new Vector2(0.5f, 0f);
        f.sizeDelta = new Vector2(1000f, 30f);
        f.anchoredPosition = new Vector2(0f, 16f);

        foreach (string old in new[] { "JournalTabs", "MissionsPage", "JournalHint", "AlbumCounter" })
        {
            Transform t = panel.Find(old);
            if (t != null) Destroy(t.gameObject);
        }
        built = true;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        TextMeshProUGUI label = go.GetComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = align;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return label;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }
}
