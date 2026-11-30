using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

// Legendas das cutscenes em video, desenhadas pelo jogo (no idioma escolhido) e sincronizadas
// com o tempo do video. Os videos foram renderizados SEM legenda queimada (Cutscene-Remotion,
// prop "captions": false). Os tempos da abertura ja descontam o tutorial cortado (51 s a 100 s).
public class CutsceneSubtitles : MonoBehaviour
{
    private struct Cue
    {
        public float at, dur;
        public string key;
        public Cue(float at, float dur, string key) { this.at = at; this.dur = dur; this.key = key; }
    }

    private static readonly Cue[] Intro =
    {
        new Cue(1.0f, 9.4f, "Em 1975, Steve Sasson montou, num laboratório da Kodak, um protótipo capaz de gravar uma foto em fita magnética."),
        new Cue(18.0f, 2.6f, "Era o começo da fotografia digital."),
        new Cue(21.8f, 4.2f, "Então alguém voltou àquela noite. Destruiu o protótipo,"),
        new Cue(29.0f, 2.6f, "e o futuro perdeu décadas de avanços."),
        new Cue(33.3f, 2.7f, "Algumas peças ficaram presas no tempo."),
        new Cue(38.4f, 5.4f, "Se você está ouvindo esta gravação, a câmera que deixei no laboratório chegou até você."),
        new Cue(44.4f, 3.9f, "Use-a para encontrar essas peças e reconstruir o protótipo."),
        new Cue(51.2f, 1.7f, "Traga as peças de volta."),
        new Cue(52.9f, 3.4f, "E, se vir alguém nas gravações, preste atenção."),
        new Cue(56.5f, 2.7f, "Eu ainda não sei se aquela pessoa foi embora."),
    };

    private static readonly Cue[] Outro =
    {
        new Cue(0.6f, 4.6f, "As peças atravessaram o tempo de volta para aquela noite."),
        new Cue(7.5f, 5.5f, "Em 1975, num laboratório da Kodak, o protótipo foi montado outra vez."),
        new Cue(14.0f, 4.5f, "Cada peça no lugar. Nenhuma sombra na porta."),
        new Cue(19.0f, 4.5f, "A primeira foto digital ficou gravada na fita."),
        new Cue(28.0f, 3.6f, "E o futuro começou a voltar."),
        new Cue(32.5f, 5.0f, "As fotos voltaram ao arquivo, as câmeras voltaram a ser digitais."),
        new Cue(40.0f, 4.0f, "Obrigado. A gravação termina aqui."),
    };

    private VideoPlayer player;
    private Cue[] cues;
    private int shown = -1;
    private SubtitleSystem.Line line;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => TryInstall(s);
        TryInstall(SceneManager.GetActiveScene());
    }

    private static void TryInstall(Scene s)
    {
        Cue[] set = s.name == "IntroCutsceneVideo" ? Intro : s.name == "OutroCutsceneVideo" ? Outro : null;
        if (set == null) return;
        VideoPlayer vp = FindFirstObjectByType<VideoPlayer>();
        if (vp == null) return;
        CutsceneSubtitles c = vp.gameObject.AddComponent<CutsceneSubtitles>();
        c.player = vp;
        c.cues = set;
    }

    private void Update()
    {
        if (player == null || !player.isPlaying) return;
        float t = (float)player.time;
        int index = -1;
        for (int i = 0; i < cues.Length; i++)
            if (t >= cues[i].at && t < cues[i].at + cues[i].dur + 0.3f) { index = i; break; }
        if (index == shown) return;
        shown = index;
        SubtitleSystem.End(line);
        line = null;
        if (index >= 0)
            line = SubtitleSystem.ShowTimed(Speaker.Narrator, Localization.T(cues[index].key), cues[index].dur + 0.3f);
    }

    private void OnDestroy() => SubtitleSystem.End(line);
}
