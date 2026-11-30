using UnityEngine;

// Reacoes do player ao cientista. Quanto mais o cientista fala, mais impaciente o player fica
// (da educacao ao "vou desligar esse radio"). Nao responde toda vez, para nao virar ping-pong.
public static class PlayerBarks
{
    private static int heard;
    private static float lastBark = -100f;

    // Intensidade cresce com o tanto que o cientista ja falou.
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
        if (Time.time - lastBark < 25f) return;
        // Responde mais quanto mais irritado esta (1 em 3 no comeco, quase sempre no fim).
        int level = Mathf.Clamp(Mathf.Max(heard / 4, scientistTier), 0, Reactions.Length - 1);
        if (Random.value > Mathf.Lerp(0.35f, 0.85f, level / 3f)) return;
        lastBark = Time.time;
        string[] pool = Reactions[level];
        SubtitleSystem.ShowTimed(Speaker.Player, Localization.T(pool[Random.Range(0, pool.Length)]), 2.2f);
    }
}
