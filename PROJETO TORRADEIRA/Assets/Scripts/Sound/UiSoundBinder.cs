using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Dá som a toda interface do jogo: qualquer botão, toggle, slider ou dropdown (inclusive os
// criados por código depois) ganha som de passar por cima e de clicar.
public class UiSoundBinder : MonoBehaviour
{
    private float nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        GameObject go = new GameObject("UiSoundBinder");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        go.AddComponent<UiSoundBinder>();
        SceneManager.sceneLoaded += (s, m) => Scan();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + 0.75f;
        Scan();
    }

    private static void Scan()
    {
        foreach (Selectable s in FindObjectsByType<Selectable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (s != null && s.GetComponent<UiSoundHook>() == null && s.GetComponent<NoUiSound>() == null)
                s.gameObject.AddComponent<UiSoundHook>();
    }
}

// Coloque num Selectable para ele ficar mudo (quando o próprio script já toca um som).
public class NoUiSound : MonoBehaviour { }

public class UiSoundHook : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IPointerDownHandler
{
    private Selectable selectable;
    private bool customHover;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
        customHover = GetComponent<ButtonHoverEffect>() != null;
        if (selectable is Button b) b.onClick.AddListener(() => UiSound.Play(IsBack(b) ? UiSound.Kind.Back : UiSound.Kind.Click));
        else if (selectable is Toggle t) t.onValueChanged.AddListener(_ => UiSound.Play(UiSound.Kind.Toggle));
        else if (selectable is Slider s) s.onValueChanged.AddListener(_ => { if (s.gameObject.activeInHierarchy) UiSound.Play(UiSound.Kind.Slider); });
        else if (selectable is TMP_Dropdown d) d.onValueChanged.AddListener(_ => UiSound.Play(UiSound.Kind.Click));
    }

    public void OnPointerEnter(PointerEventData e) => Hover();

    public void OnSelect(BaseEventData e)
    {
        if (e is PointerEventData) return;
        Hover();
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (selectable is TMP_Dropdown && selectable.IsInteractable()) UiSound.Play(UiSound.Kind.Open);
    }

    private void Hover()
    {
        if (customHover || selectable == null || !selectable.IsInteractable()) return;
        UiSound.Play(UiSound.Kind.Hover);
    }

    private static bool IsBack(Button b)
    {
        string n = b.name.ToLowerInvariant();
        return n.Contains("back") || n.Contains("voltar") || n.Contains("close") || n.Contains("fechar") || n.Contains("resume") || n.Contains("continuar") || n.Contains("cancel");
    }
}
