using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class LanguageEggs
{
    public static string Code => Localization.Current switch
    {
        Language.English => "en",
        Language.Spanish => "es",
        _ => "pt",
    };

    public static string[] PlayerLines => Localization.Current switch
    {
        Language.English => new[] { "Nope. Nope. Nope.", "Well, that's just great.", "Oh, come on.", "I should have stayed home." },
        Language.Spanish => new[] { "¡Ay, caramba!", "Madre mía...", "¿Qué onda con este lugar?", "Ni loco vuelvo aquí." },
        _ => new[] { "Eita.", "Misericórdia...", "Que isso, meu Deus.", "Ô lugarzinho, viu." },
    };

    public static string Tip => Localization.Current switch
    {
        Language.English => "Tip: the scientist's coffee comes from the future. Do not ask.",
        Language.Spanish => "Consejo: la Llorona no está aquí. Probablemente.",
        _ => "Dica: na dúvida, tire foto. Na certeza, também.",
    };

    public static string MenuFooter => Localization.Current switch
    {
        Language.English => "CCD PROTOTYPE 100x100   SAY CHEESE",
        Language.Spanish => "PROTOTIPO CCD 100x100   DI PATATA",
        _ => "PROTOTIPO CCD 100x100   DIGA XIS",
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => Apply(s);
        Localization.Changed += () => Apply(SceneManager.GetActiveScene());
        Apply(SceneManager.GetActiveScene());
    }

    private static void Apply(Scene s)
    {
        if (s.name != "Menu" && s.name != "TelaInicio") return;
        foreach (TMP_Text t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == "Footer" && t.text.Contains("100x100")) t.text = MenuFooter;
    }
}
