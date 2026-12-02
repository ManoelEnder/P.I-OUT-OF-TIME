using UnityEngine;
using UnityEngine.SceneManagement;

// Jogo novo: missões e álbum ficam travados até o jogador abrir a primeira porta.
public static class FirstRoomLock
{
    public static bool Locked { get; private set; }
    private static bool warned;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => OnScene(s);
        OnScene(SceneManager.GetActiveScene());
        Door.PlayerOpened += () => Locked = false;
    }

    private static void OnScene(Scene s)
    {
        Locked = s.name == "Principal" && !GameSave.Continuing;
        warned = false;
    }

    // true = bloqueado (toca o som de negado e, na primeira vez, o cientista explica)
    public static bool Deny()
    {
        if (!Locked) return false;
        UiSound.Play(UiSound.Kind.Denied);
        if (!warned)
        {
            warned = true;
            ScientistRadio.SayLine("@" + Localization.T("Primeiro sai dessa sala. Álbum e missões ficam pra depois."), 1, 0.1f, 6f);
        }
        return true;
    }
}
