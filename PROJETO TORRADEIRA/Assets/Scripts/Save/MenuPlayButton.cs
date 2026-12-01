using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class MenuPlayButton
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => TryInstall(s);
        TryInstall(SceneManager.GetActiveScene());
    }

    private static void TryInstall(Scene s)
    {
        if (s.name != "Menu") return;

        Button play = null;
        foreach (Button b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
            if (label != null && label.text.Trim().ToUpperInvariant() is "PLAY" or "JUGAR" or "JOGAR") { play = b; break; }
        }
        if (play == null) return;

        play.onClick = new Button.ButtonClickedEvent();
        play.onClick.AddListener(SaveSlotsPanel.Open);
    }
}
