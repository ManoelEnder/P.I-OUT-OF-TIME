using UnityEngine;

public static class PlayerBarks
{
    private static int heard;
    private static float lastBark = -100f;

    private static readonly string[][] Reactions =
    {
        new[] { "…sim.", "Entendi.", "Ok, ok.", "Anotado." },
        new[] { "Eu sei.", "Eu SEI.", "Uhum.", "Tá bom, tá bom." },
        new[] { "Dá pra ficar quieto?!", "Você não ajuda.", "Eu tô tentando, tá?", "Respira, cientista." },
        new[] { "Vou desligar esse rádio.", "Por que eu aceitei isso?", "Uma palavra e eu jogo esse rádio fora.", "*suspiro longo*" },
    };

    public static void Reset()
    {
        heard = 0;
        lastBark = -100f;
    }

    public static void OnScientistSpoke(int scientistTier)
    {
        heard++;
        if (LoreArgument.Running || LoreCutscenePlayer.IsPlaying || ControlsTutorial.Active) return;
        if (Time.time - lastBark < 50f) return;

        int level = Mathf.Clamp(Mathf.Max(heard / 4, scientistTier), 0, Reactions.Length - 1);
        if (Random.value > Mathf.Lerp(0.2f, 0.5f, level / 3f)) return;
        lastBark = Time.time;
        string[] eggs = LanguageEggs.PlayerLines;
        if (eggs.Length > 0 && Random.value < 0.5f)
        {
            SubtitleSystem.ShowTimed(Speaker.Player, eggs[Random.Range(0, eggs.Length)], 2.2f);
            return;
        }
        string[] pool = Reactions[level];
        SubtitleSystem.ShowTimed(Speaker.Player, Localization.T(pool[Random.Range(0, pool.Length)]), 2.2f);
    }
}
