using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuOptionsButton : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => TryInstall(s);
        TryInstall(SceneManager.GetActiveScene());
    }

    private static void TryInstall(Scene s)
    {
        if (s.name != "Menu" || FindFirstObjectByType<MenuOptionsButton>() != null) return;
        GameObject screen = GameObject.Find("MenuScreen");
        if (screen == null) return;
        Transform credits = screen.transform.Find("Credits");
        Transform quit = screen.transform.Find("Leave");
        if (credits == null || quit == null) return;

        GameObject go = Instantiate(credits.gameObject, credits.parent);
        go.name = "Options";
        go.transform.SetSiblingIndex(quit.GetSiblingIndex());
        string text = Localization.T("OPTIONS");
        foreach (TMP_Text t in go.GetComponentsInChildren<TMP_Text>(true)) t.text = text;
        ButtonHoverEffect hover = go.GetComponent<ButtonHoverEffect>();
        if (hover != null) hover.SetBaseText(text);
        Button b = go.GetComponent<Button>();
        b.onClick = new Button.ButtonClickedEvent();
        MenuOptionsButton mob = go.AddComponent<MenuOptionsButton>();
        b.onClick.AddListener(mob.OpenOptions);

        List<RectTransform> rows = new List<RectTransform>();
        foreach (Transform child in screen.transform)
            if (child.GetComponent<Button>() != null) rows.Add((RectTransform)child);
        rows.Sort((x, y) => x.GetSiblingIndex().CompareTo(y.GetSiblingIndex()));
        float step = 72f;
        float top = -128f;
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].sizeDelta = new Vector2(rows[i].sizeDelta.x, 68f);
            rows[i].anchoredPosition = new Vector2(0f, top - i * step);
            foreach (TMP_Text t in rows[i].GetComponentsInChildren<TMP_Text>(true)) t.fontSize = 58f;
        }
        Transform header = screen.transform.Find("Header");
        if (header != null && header.TryGetComponent(out TMP_Text ht))
        {
            ht.fontSize = 34f;
            ht.characterSpacing = 6f;
            ((RectTransform)header).anchoredPosition = new Vector2(0f, -28f);
        }
    }

    private void Update()
    {
        if (OptionsMenu.IsOpen || SaveSlotsPanel.IsOpen) return;
        var k = UnityEngine.InputSystem.Keyboard.current;
        var g = UnityEngine.InputSystem.Gamepad.current;
        if ((k != null && k.f2Key.wasPressedThisFrame) || (g != null && g.selectButton.wasPressedThisFrame))
            OpenOptions();
    }

    private void OpenOptions()
    {
        if (OptionsMenu.IsOpen || SaveSlotsPanel.IsOpen) return;
        OptionsMenu.Open(null);
    }
}
