using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

public class LorePC : MonoBehaviour, IInteractable
{
    private const string PcLocation = "first_pc";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => { if (s.name == "Principal") Install(); };
        if (SceneManager.GetActiveScene().name == "Principal") Install();
    }

    private static void Install()
    {
        if (FindFirstObjectByType<LorePC>() != null) return;
        foreach (PhotoLocation p in FindObjectsByType<PhotoLocation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (p.Id != PcLocation) continue;
            GameObject go = p.gameObject;
            if (go.GetComponentInChildren<Collider>() == null)
            {
                Renderer[] rs = go.GetComponentsInChildren<Renderer>();
                BoxCollider box = go.AddComponent<BoxCollider>();
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                    box.center = go.transform.InverseTransformPoint(b.center);
                    Vector3 size = go.transform.InverseTransformVector(b.size);
                    box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                }
            }
            go.AddComponent<LorePC>();
            return;
        }
    }

    public string GetInteractionMessage() => string.Empty;

    public bool CanInteract() => !LoreCutscenePlayer.IsPlaying && !RadioMessageUI.CameraOpen && VhsTape.CollectedCount > 0;

    public void Interact()
    {
        int have = VhsTape.CollectedCount, total = VhsTape.Tapes.Length;
        if (have < total)
        {
            SubtitleSystem.ShowTimed(Speaker.Player, string.Format(Localization.T("Preciso de todas as fitas. {0}/{1}"), have, total), 2.6f);
            return;
        }
        LoreCutscenePlayer.Play();
    }
}

public class LoreCutscenePlayer : MonoBehaviour
{
    public static bool IsPlaying => instance != null;
    private static LoreCutscenePlayer instance;

    private VideoPlayer player;
    private RenderTexture rt;
    private float prevScale = 1f;
    private bool prevPause;
    private PlayerMovement movement;
    private bool started, done;
    private float lastEsc = -10f;

    public static void Play()
    {
        if (instance != null) return;
        VideoClip clip = Resources.Load<VideoClip>("Video/lore_cutscene");
        if (clip == null) return;
        GameObject go = new GameObject("LoreCutscene");
        instance = go.AddComponent<LoreCutscenePlayer>();
        instance.Build(clip);
    }

    private void Build(VideoClip clip)
    {
        PhotoCamera pc = FindFirstObjectByType<PhotoCamera>();
        if (pc != null) pc.ForceCloseImmediate();
        ScientistRadio.StopAll();
        movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null) movement.enabled = false;
        prevScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        prevPause = AudioListener.pause;
        AudioListener.pause = true;

        Canvas c = gameObject.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 31100;
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight = 0.5f;
        RectTransform root = (RectTransform)transform;
        Image back = new GameObject("Fundo", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        back.transform.SetParent(root, false);
        back.color = Color.black;
        Stretch(back.rectTransform);

        rt = new RenderTexture(640, 360, 0) { filterMode = FilterMode.Point };
        RawImage screen = new GameObject("Video", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        screen.transform.SetParent(root, false);
        screen.texture = rt;
        Stretch(screen.rectTransform);
        AspectRatioFitter fit = screen.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 16f / 9f;

        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.clip = clip;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = rt;
        player.audioOutputMode = VideoAudioOutputMode.Direct;
        player.SetDirectAudioVolume(0, GameSettings.EffectsVolume * PlayerPrefs.GetFloat("GameVolume", 1f));
        player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        player.loopPointReached += _ => Finish();
        player.prepareCompleted += p => { p.Play(); started = true; };
        player.Prepare();
        CutsceneSubtitles.Attach(player, "lore");
    }

    private void Update()
    {
        Keyboard k = Keyboard.current;
        Gamepad g = Gamepad.current;
        bool skip = (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame);
        if (skip)
        {
            if (Time.unscaledTime - lastEsc < 1.2f) Finish();
            lastEsc = Time.unscaledTime;
        }
        if (started && player != null && !player.isPlaying && player.frame > 0 && (ulong)player.frame >= player.frameCount - 2) Finish();
    }

    private void Finish()
    {
        if (done) return;
        done = true;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        Time.timeScale = prevScale;
        AudioListener.pause = prevPause;
        if (movement != null) movement.enabled = true;
        if (rt != null) { rt.Release(); Destroy(rt); }
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }
}
