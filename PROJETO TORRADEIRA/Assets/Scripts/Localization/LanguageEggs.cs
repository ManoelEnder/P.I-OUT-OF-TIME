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
        Language.English => new[] { "Nope. Nope. Nope.", "Well, that's just great.", "Oh, come on.", "I should have stayed home.", "This is fine.", "Big mood.", "I'm in danger.", "Bruh." },
        Language.Spanish => new[] { "¡Ay, caramba!", "Madre mía...", "¿Qué onda con este lugar?", "Ni loco vuelvo aquí.", "No contaban con mi astucia.", "Qué miedo, ¿no?", "Ay, no, qué oso.", "Me quiero ir, señor Científico." },
        _ => new[] { "Eita.", "Misericórdia...", "Que isso, meu Deus.", "Ô lugarzinho, viu.", "Ah, para, né.", "Tô nem aí. Mentira, tô sim.", "Ai, que medo.", "Rapaz..." },
    };

    private static readonly string[] TipsEn =
    {
        "Tip: the scientist's coffee comes from the future. Do not ask.",
        "Tip: it's dangerous to go alone. Take a camera.",
        "Tip: if you hear footsteps that aren't yours... this is fine.",
    };
    private static readonly string[] TipsEs =
    {
        "Consejo: la Llorona no está aquí. Probablemente.",
        "Consejo: que no panda el cúnico.",
        "Consejo: si ves al chupacabras, sácale una foto.",
    };
    private static readonly string[] TipsPt =
    {
        "Dica: na dúvida, tire foto. Na certeza, também.",
        "Dica: calma, calabreso. Andar devagar faz menos barulho.",
        "Dica: o pão de queijo na bancada não é seu. Não coma.",
    };

    public static string Tip
    {
        get
        {
            string[] pool = Localization.Current switch
            {
                Language.English => TipsEn,
                Language.Spanish => TipsEs,
                _ => TipsPt,
            };
            return pool[Random.Range(0, pool.Length)];
        }
    }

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
