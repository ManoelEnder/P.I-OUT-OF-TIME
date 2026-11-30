using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class AlbumPhotoSlot :
    MonoBehaviour,
    IPointerClickHandler
{
    [Header("UI")]
    [SerializeField] private Image photoImage;
    [SerializeField] private GameObject selectionBorder;

    private const int Border = 5;
    private const int CaptionH = 16;

    private AlbumPhoto photo;
    private AlbumController album;
    private int index;
    private bool styled;
    private int texW, texH;
    private TextMeshProUGUI caption;
    private GameObject selection;
    private GameObject trash;

    public int Index => index;

    private void Awake()
    {
        if (selectionBorder != null)
            selectionBorder.SetActive(false);
    }

    public void Initialize(
        AlbumPhoto newPhoto,
        AlbumController newAlbum,
        int newIndex
    )
    {
        photo = newPhoto;
        album = newAlbum;
        index = newIndex;

        if (photoImage == null || photo == null)
            return;

        Style();

        photoImage.sprite = AlbumFx.Pixelate(photo.Sprite, texW - Border * 2 - 2, texH - Border - CaptionH - 2);
        photoImage.color = Color.white;
        photoImage.type = Image.Type.Simple;
        photoImage.preserveAspect = true;

        if (caption != null)
            caption.text = Localization.T("FOTO") + " " + (index + 1).ToString("00");

        SetSelected(
            album != null &&
            album.SelectedIndex == index
        );
    }

    private void Style()
    {
        if (styled)
            return;
        styled = true;

        RectTransform self = (RectTransform)transform;
        GridLayoutGroup grid = transform.parent != null ? transform.parent.GetComponent<GridLayoutGroup>() : null;
        Vector2 size = grid != null ? grid.cellSize : self.rect.size;
        texW = Mathf.Max(40, Mathf.RoundToInt(size.x / AlbumFx.P));
        texH = Mathf.Max(32, Mathf.RoundToInt(size.y / AlbumFx.P));
        float P = AlbumFx.P;

        Image card = GetComponent<Image>();
        if (card != null)
        {
            card.sprite = null;
            card.color = new Color(0f, 0f, 0f, 0.001f);
        }
        if (selectionBorder != null)
            selectionBorder.SetActive(false);
        Transform oldBacking = transform.Find("PhotoBacking");
        if (oldBacking != null) Destroy(oldBacking.gameObject);

        RawImage shadow = AlbumFx.NewRaw("Sombra", self, null, new Color(0f, 0f, 0f, 0.55f));
        Center(shadow.rectTransform, texW * P, texH * P, new Vector2(2f * P, -2f * P));
        shadow.transform.SetAsFirstSibling();

        RawImage paper = AlbumFx.NewRaw("Cartao", self, AlbumFx.CardTexture(texW, texH, Border, CaptionH), Color.white);
        Center(paper.rectTransform, texW * P, texH * P, Vector2.zero);
        paper.transform.SetSiblingIndex(1);

        RectTransform photoRect = photoImage.rectTransform;
        photoRect.anchorMin = photoRect.anchorMax = new Vector2(0.5f, 0.5f);
        float pw = (texW - Border * 2 - 2) * P, ph = (texH - Border - CaptionH - 2) * P;
        photoRect.sizeDelta = new Vector2(pw, ph);
        photoRect.anchoredPosition = new Vector2(0f, ((CaptionH - Border) * 0.5f) * P);
        photoRect.SetAsLastSibling();

        caption = AlbumFx.NewText("Caption", self, string.Empty, 28f, AlbumFx.Ink);
        caption.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform cr = caption.rectTransform;
        cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f);
        cr.sizeDelta = new Vector2((texW - Border * 2) * P, CaptionH * P);
        cr.anchoredPosition = new Vector2(0f, (-texH * 0.5f + CaptionH * 0.5f) * P);

        RawImage tape = AlbumFx.NewRaw("Tape", self, AlbumFx.TapeTexture(), Color.white);
        Center(tape.rectTransform, 18f * P, 6f * P, new Vector2(((index % 3) - 1) * 6f * P, (texH * 0.5f) * P));

        AlbumFx.AddCorners(self);

        RawImage sel = AlbumFx.NewRaw("Selecao", self, AlbumFx.SelectionTexture(texW + 8, texH + 8), Color.white);
        Center(sel.rectTransform, (texW + 8) * P, (texH + 8) * P, Vector2.zero);
        selection = sel.gameObject;
        selection.SetActive(false);

        transform.localRotation = Quaternion.identity;
    }

    private static void Center(RectTransform r, float w, float h, Vector2 offset)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = offset;
    }

    public void SetSelected(bool selected)
    {
        if (selection != null)
            selection.SetActive(selected);
        if (caption != null)
            caption.color = selected ? GameSettings.Accent : AlbumFx.Ink;

        if (selected && trash == null && album != null)
            trash = AlbumFx.TrashButton((RectTransform)transform, () => album.RequestDelete(index));
        if (trash != null)
            trash.SetActive(selected);

        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
    }

    public void OnPointerClick(
        PointerEventData eventData
    )
    {
        if (album != null)
            album.SelectPhoto(index);
    }
}
