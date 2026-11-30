using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Botao "OPCOES" no canto do menu principal (dentro: idioma, audio, acessibilidade, controles).
// Fica dentro da area segura de TV e tambem abre com F2 ou Select do controle.
public class MenuOptionsButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    private TextMeshProUGUI label;
    private bool hover;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => TryInstall(s);
        TryInstall(SceneManager.GetActiveScene());
    }

    private static void TryInstall(Scene s)
    {
        if (s.name != "Menu" || FindFirstObjectByType<MenuOptionsButton>() != null) return;
        GameObject root = new GameObject("OptionsButton", typeof(RectTransform));
        Canvas c = root.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 500;
        CanvasScaler cs = root.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();
        if (EventSystem.current == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

        GameObject btn = new GameObject("Options", typeof(RectTransform), typeof(Image));
        btn.transform.SetParent(root.transform, false);
        RectTransform r = (RectTransform)btn.transform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 1f);
        r.anchoredPosition = new Vector2(-96f, -54f); // 5% de margem (overscan de TV)
        r.sizeDelta = new Vector2(360f, 56f);
        btn.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);

        MenuOptionsButton b = btn.AddComponent<MenuOptionsButton>();
        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        b.label = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        b.label.transform.SetParent(btn.transform, false);
        RectTransform lr = b.label.rectTransform;
        lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
        if (art != null && art.font != null) b.label.font = art.font;
        b.label.fontSize = 30f;
        b.label.alignment = TextAlignmentOptions.MidlineRight;
        b.label.raycastTarget = false;
        b.Refresh();
    }

    private void Refresh()
    {
        if (label == null) return;
        string arrow = hover ? "<color=#D23A32>▶</color> " : "  ";
        label.text = arrow + Localization.T("OPÇÕES") + "  <color=#8C8C88>[F2]</color>";
    }

    private void Update()
    {
        if (OptionsMenu.IsOpen) return;
        var k = UnityEngine.InputSystem.Keyboard.current;
        var g = UnityEngine.InputSystem.Gamepad.current;
        if ((k != null && k.f2Key.wasPressedThisFrame) || (g != null && g.selectButton.wasPressedThisFrame))
            OpenOptions();
    }

    private void OpenOptions()
    {
        OptionsMenu.Open(Refresh);
    }

    public void OnPointerEnter(PointerEventData e) { hover = true; Refresh(); }
    public void OnPointerExit(PointerEventData e) { hover = false; Refresh(); }
    public void OnPointerClick(PointerEventData e) => OpenOptions();
}
