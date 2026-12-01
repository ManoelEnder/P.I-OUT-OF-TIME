using UnityEditor;
using UnityEngine;

public static class ResetAchievements
{
    [MenuItem("Ferramentas/Conquistas/Resetar conquistas")]
    private static void Reset()
    {
        foreach (string id in new[] { "photo_miguel", "pee_eraser" })
            PlayerPrefs.DeleteKey("Achievement_" + id);
        PlayerPrefs.Save();
        Debug.Log("Conquistas resetadas.");
    }
}
