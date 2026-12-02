using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Cabeçalho e rodapé do álbum, um em cada página do livro (nada cruza a lombada do meio):
// página esquerda = título e quantidade de fotos; página direita = número da página.
// (As missões saíram daqui: agora ficam na MissionBoard.)
public class FieldJournal : MonoBehaviour
{
    private static readonly Color Ink = new Color(0.93f, 0.93f, 0.9f, 1f);
    private static readonly Color Dim = new Color(0.8f, 0.8f, 0.76f, 1f);
    private static readonly Color Accent = new Color(0.82f, 0.23f, 0.2f, 1f);
    private const float Margin = 100f;

    private RectTransform panel;
    private TMP_FontAsset font;
    private TextMeshProUGUI title, count, page, dots, footLeft, footRight;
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
        int n = album.Count;
        count.text = "<color=#D23A32>●</color> " + (n == 1 ? Localization.T("1 FOTO") : string.Format(Localization.T("{0} FOTOS"), n));
        page.text = string.Format(Localization.T("PÁGINA {0}/{1}"), album.Page + 1, album.PageCount);

        // bolinhas de página: ● atual, ○ outras (até 9; depois disso só o número)
        int pages = album.PageCount;
        if (pages <= 9)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < pages; i++) sb.Append(i == album.Page ? "<color=#D23A32>●</color>" : "○").Append(i < pages - 1 ? " " : "");
            dots.text = sb.ToString();
        }
        else dots.text = string.Empty;
    }

    private void Build()
    {
        if (built || panel == null) return;

        foreach (string old in new[] { "JournalTabs", "MissionsPage", "JournalHint", "AlbumCounter", "AlbumHeader", "Dicas" })
        {
            Transform t = panel.Find(old);
            if (t != null) Destroy(t.gameObject);
        }

        title = Label("Titulo", Localization.T("ÁLBUM DE CAMPO"), 40f, Ink, TextAlignmentOptions.TopLeft);
        title.characterSpacing = 6f;
        Corner(title.rectTransform, new Vector2(0f, 1f), new Vector2(Margin, -36f), new Vector2(620f, 50f));
        // traço vermelho curto embaixo do título (mesmo estilo do painel de objetivos)
        Image rule = new GameObject("Traco", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        rule.transform.SetParent(panel, false);
        rule.color = Accent;
        rule.raycastTarget = false;
        Corner(rule.rectTransform, new Vector2(0f, 1f), new Vector2(Margin + 2f, -86f), new Vector2(120f, 3f));
        count = Label("Fotos", "", 22f, Dim, TextAlignmentOptions.TopLeft);
        Corner(count.rectTransform, new Vector2(0f, 1f), new Vector2(Margin + 2f, -98f), new Vector2(420f, 30f));

        page = Label("Pagina", "", 24f, Ink, TextAlignmentOptions.TopRight);
        Corner(page.rectTransform, new Vector2(1f, 1f), new Vector2(-Margin, -48f), new Vector2(420f, 34f));
        dots = Label("Bolinhas", "", 20f, Dim, TextAlignmentOptions.TopRight);
        Corner(dots.rectTransform, new Vector2(1f, 1f), new Vector2(-Margin, -84f), new Vector2(420f, 28f));

        footLeft = Label("DicasEsquerda", Localization.T("[←→] foto   [SCROLL] página"), 20f, Dim, TextAlignmentOptions.BottomLeft);
        Corner(footLeft.rectTransform, new Vector2(0f, 0f), new Vector2(Margin, 36f), new Vector2(520f, 28f));
        footRight = Label("DicasDireita", Localization.T("[X] descartar   [TAB] fechar"), 20f, Dim, TextAlignmentOptions.BottomRight);
        Corner(footRight.rectTransform, new Vector2(1f, 0f), new Vector2(-Margin, 36f), new Vector2(520f, 28f));

        built = true;
    }

    private static void Corner(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = r.pivot = anchor;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    private TextMeshProUGUI Label(string name, string text, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.layer = panel.gameObject.layer;
        go.transform.SetParent(panel, false);
        TextMeshProUGUI label = go.GetComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = align;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        // sem fundo escuro: contorno + sombra para ler em cima do jogo
        label.outlineWidth = 0.18f;
        label.outlineColor = new Color32(0, 0, 0, 235);
        Material m = label.fontMaterial;
        m.EnableKeyword("UNDERLAY_ON");
        m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.8f));
        m.SetFloat("_UnderlayOffsetX", 0.7f);
        m.SetFloat("_UnderlayOffsetY", -0.7f);
        m.SetFloat("_UnderlayDilate", 0.5f);
        m.SetFloat("_UnderlaySoftness", 0.25f);
        return label;
    }
}
