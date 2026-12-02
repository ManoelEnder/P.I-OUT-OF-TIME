using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

public class IntroVideoCutscene : MonoBehaviour
{
    public VideoPlayer player;
    public RawImage screen;
    public Image fade;
    public TMP_Text skipHint;
    public string nextScene = "Principal";
    public float exitFade = 0.4f;
    public float enterFade = 1f;
    [Tooltip("Tempo do fade de saída quando a próxima cena é a de agradecimentos (final do jogo).")]
    public float endingExitFade = 1.6f;
    public float skipConfirmWindow = 3f;

    private bool exiting;
    private float skipHintUntil = -1f;
    private CursorLockMode savedLock;
    private bool savedVisible;
    private RenderTexture renderTarget;

    private void Start()
    {
        Time.timeScale = 1f;
        savedLock = Cursor.lockState;
        savedVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (MusicManager.instance != null) MusicManager.instance.FadeOut(1.5f);
        if (skipHint != null) skipHint.alpha = 0f;

        if (player == null || screen == null)
        {
            Debug.LogError("IntroVideoCutscene: configure VideoPlayer e RawImage.", this);
            LoadingScreen.Load(nextScene);
            return;
        }

        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName == "IntroCutsceneVideo")
            player.clip = LocalizedVideo.Load("intro", player.clip);
        else if (sceneName == "OutroCutsceneVideo")
            player.clip = LocalizedVideo.Load("outro", player.clip);

        renderTarget = new RenderTexture(640, 360, 0) { filterMode = FilterMode.Point };
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = renderTarget;
        screen.texture = renderTarget;
        player.loopPointReached += _ => Finish();
        player.errorReceived += (_, msg) => { Debug.LogError("Cutscene: " + msg); Finish(); };
        if (fade != null) fade.color = Color.black;
        player.Play();
        StartCoroutine(FadeInWhenPlaying());
    }

    // Começa no preto e só clareia quando o vídeo já tem imagem: a entrada fica sem corte seco.
    private IEnumerator FadeInWhenPlaying()
    {
        float waited = 0f;
        while (player != null && (!player.isPlaying || player.frame < 1) && waited < 3f)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        for (float t = 0f; t < enterFade && !exiting; t += Time.unscaledDeltaTime)
        {
            if (fade != null) fade.color = new Color(0f, 0f, 0f, 1f - Mathf.SmoothStep(0f, 1f, t / enterFade));
            yield return null;
        }
        if (!exiting && fade != null) fade.color = Color.clear;
    }

    private void Update()
    {
        if (exiting) return;

        bool pressed =
            (Keyboard.current != null &&
             (Keyboard.current.escapeKey.wasPressedThisFrame ||
              Keyboard.current.spaceKey.wasPressedThisFrame ||
              Keyboard.current.enterKey.wasPressedThisFrame)) ||
            (Gamepad.current != null &&
             (Gamepad.current.startButton.wasPressedThisFrame || Gamepad.current.buttonSouth.wasPressedThisFrame));

        if (pressed)
        {
            if (Time.unscaledTime < skipHintUntil) { Finish(); return; }
            skipHintUntil = Time.unscaledTime + skipConfirmWindow;
        }
        if (skipHint != null)
            skipHint.alpha = 0f;
    }

    public void Finish()
    {
        if (exiting) return;
        exiting = true;
        StartCoroutine(Exit());
    }

    private IEnumerator Exit()
    {
        bool ending = nextScene == "Agradecimentos";
        float dur = ending ? endingExitFade : exitFade;
        float v0 = player.GetDirectAudioVolume(0);
        float a0 = fade != null ? fade.color.a : 0f;
        for (float e = 0f; e < dur; e += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, e / dur);
            if (fade != null) fade.color = new Color(0f, 0f, 0f, Mathf.Lerp(a0, 1f, k));
            player.SetDirectAudioVolume(0, v0 * (1f - k));
            yield return null;
        }
        if (fade != null) fade.color = Color.black;
        player.Stop();
        Cursor.lockState = savedLock;
        Cursor.visible = savedVisible;

        LoadingScreen.Load(nextScene, fadeIn: false, showScreen: !ending);
    }

    private void OnDestroy()
    {
        if (renderTarget == null) return;
        if (player != null && player.targetTexture == renderTarget) player.targetTexture = null;
        renderTarget.Release();
        Destroy(renderTarget);
    }
}
