using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

public class LorePC : MonoBehaviour, IInteractable
{
    private const string PcLocation = "first_pc";

    [Header("Cena de sentar (vazio = automático)")]
    [Tooltip("Cadeira que o jogador puxa e senta. Vazio: procura a cadeira mais perto do PC.")]
    public Transform chair;
    [Tooltip("Onde ficam os olhos sentado (ponto e direção). Vazio: calcula pela cadeira.")]
    public Transform seatEye;
    [Tooltip("Ponto da tela para onde a câmera vai no fim. Vazio: centro do PC.")]
    public Transform screenPoint;
    [Tooltip("Altura dos olhos sentado, acima do chão.")]
    public float seatedEyeHeight = 1.18f;

    public static LorePC Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => { if (s.name == "Principal") Install(); };
        if (SceneManager.GetActiveScene().name == "Principal") Install();
    }

    private static void Install()
    {
        if (!GameSave.Continuing) { LoreCutscenePlayer.Watched = false; TapeQuestion.Asked = false; }
        if (FindFirstObjectByType<LorePC>() != null) return;
        foreach (PhotoLocation p in FindObjectsByType<PhotoLocation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (p.Id != PcLocation) continue;
            AddTo(p.gameObject);
            return;
        }
    }

    public static LorePC AddTo(GameObject go)
    {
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
        LorePC pc = go.GetComponent<LorePC>();
        return pc != null ? pc : go.AddComponent<LorePC>();
    }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    // Aparece no radar quando a fita está completa e ainda não foi assistida.
    public static bool ShowOnRadar => Instance != null && VhsTape.CollectedCount >= VhsTape.Tapes.Length && !LoreCutscenePlayer.Watched;

    public Bounds ScreenBounds
    {
        get
        {
            Renderer[] rs = GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(transform.position + Vector3.up * 0.5f, Vector3.one * 0.6f);
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }

    public Vector3 ScreenCenter => screenPoint != null ? screenPoint.position : ScreenBounds.center + Vector3.up * ScreenBounds.extents.y * 0.25f;

    // A cadeira mais perto do PC (objeto cujo nome tem "chair"/"cadeira"), subindo até a raiz dela.
    public Transform FindChair()
    {
        if (chair != null) return chair;
        Vector3 c = ScreenBounds.center;
        Transform best = null;
        float bestD = 3f;
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            string n = r.name.ToLowerInvariant();
            if (!n.Contains("chair") && !n.Contains("cadeira")) continue;
            Vector3 d = r.bounds.center - c;
            d.y = 0f;
            if (d.magnitude >= bestD) continue;
            bestD = d.magnitude;
            best = r.transform;
        }
        if (best == null) return null;
        Transform root = best;
        while (root.parent != null)
        {
            string n = root.parent.name.ToLowerInvariant();
            if (!n.Contains("chair") && !n.Contains("cadeira")) break;
            root = root.parent;
        }
        return root;
    }

    public string GetInteractionMessage() => string.Empty;

    public bool CanInteract() => !LoreCutscenePlayer.IsPlaying && !RadioMessageUI.CameraOpen && VhsTape.CollectedCount > 0;

    public void Interact()
    {
        int have = VhsTape.CollectedCount, total = VhsTape.Tapes.Length;
        if (have < total)
        {
            UiSound.Play(UiSound.Kind.Denied, 0.6f);
            SubtitleSystem.ShowTimed(Speaker.Player, string.Format(Localization.T("A fita ainda está em pedaços. {0}/{1}"), have, total), 2.6f);
            return;
        }
        LoreCutscenePlayer.Play(this);
    }
}

public class LoreCutscenePlayer : MonoBehaviour
{
    private const float Fade = 0.6f;

    public static bool IsPlaying => instance != null;
    public static bool Watched;
    private static LoreCutscenePlayer instance;

    private VideoPlayer player;
    private RenderTexture rt;
    private RawImage screen;
    private Image back;
    private float prevScale = 1f;
    private bool prevPause, paused;
    private PlayerMovement movement;
    private Camera playerCam, cine;
    private Canvas hud;
    private bool videoDone, finishing;
    private float lastEsc = -10f;

    // estado da cadeira (volta para o lugar no fim)
    private Transform chair;
    private Vector3 chairHome;
    private Collider[] chairColliders;

    public static void Play(LorePC pc)
    {
        if (instance != null) return;
        VideoClip clip = LocalizedVideo.Load("lore_cutscene");
        if (clip == null) return;
        GameObject go = new GameObject("LoreCutscene");
        instance = go.AddComponent<LoreCutscenePlayer>();
        instance.StartCoroutine(instance.Run(clip, pc));
    }

    private static float Ease(float t) => t * t * (3f - 2f * t);

    // Move a câmera de A para B olhando para "look", com um leve balanço de cabeça.
    private IEnumerator Move(Vector3 toPos, Vector3 look, float seconds, float fov, float bob = 0f, float dip = 0f)
    {
        Vector3 fromPos = cine.transform.position;
        Quaternion fromRot = cine.transform.rotation;
        float fromFov = cine.fieldOfView;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            float k = Ease(Mathf.Clamp01(t / seconds));
            Vector3 pos = Vector3.Lerp(fromPos, toPos, k);
            pos.y += Mathf.Sin(k * Mathf.PI * 2f * 2f) * bob * (1f - k) - Mathf.Sin(k * Mathf.PI) * dip;
            Quaternion want = Quaternion.LookRotation(look - pos);
            cine.transform.SetPositionAndRotation(pos, Quaternion.Slerp(fromRot, want, Ease(Mathf.Clamp01(t / (seconds * 0.8f)))));
            cine.fieldOfView = Mathf.Lerp(fromFov, fov, k);
            yield return null;
        }
        cine.transform.SetPositionAndRotation(toPos, Quaternion.LookRotation(look - toPos));
        cine.fieldOfView = fov;
    }

    private IEnumerator SlideChair(Vector3 to, float seconds)
    {
        if (chair == null) yield break;
        Vector3 from = chair.position;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            chair.position = Vector3.Lerp(from, to, Ease(Mathf.Clamp01(t / seconds)));
            yield return null;
        }
        chair.position = to;
    }

    private static IEnumerator Wait(float s)
    {
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime) yield return null;
    }

    private static void Step(Vector3 at)
    {
        AudioClip c = Resources.Load<AudioClip>("Sfx/step_" + Random.Range(0, 5));
        if (c != null) AudioSource.PlayClipAtPoint(c, at, 0.5f * GameSettings.EffectsVolume);
    }

    private IEnumerator Run(VideoClip clip, LorePC pc)
    {
        PhotoCamera photo = FindFirstObjectByType<PhotoCamera>();
        if (photo != null) photo.ForceCloseImmediate();
        movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null) movement.enabled = false;
        GameObject hudGo = GameObject.Find("HUDCanvas");
        hud = hudGo != null ? hudGo.GetComponent<Canvas>() : null;
        if (hud != null) hud.enabled = false;

        BuildUi();
        ScientistRadio.SayLine("NÃO! Desliga isso! Você não sabe o que vai ver!", 3, 0.1f);

        playerCam = Camera.main;
        if (playerCam == null || pc == null)
        {
            back.color = Color.black;
        }
        else
        {
            cine = new GameObject("LoreCamera").AddComponent<Camera>();
            cine.CopyFrom(playerCam);
            cine.depth = playerCam.depth + 5;
            cine.nearClipPlane = 0.03f;
            cine.transform.SetPositionAndRotation(playerCam.transform.position, playerCam.transform.rotation);
            float fov = playerCam.fieldOfView;
            playerCam.enabled = false;

            // ---- geometria da cena ----
            Vector3 screenAt = pc.ScreenCenter;
            chair = pc.FindChair();
            Transform chairFound = chair;
            // o pivô do modelo da cadeira pode estar longe da malha: usa o centro visual
            Vector3 chairCenter = chair != null ? VisualCenter(chair) : Vector3.zero;
            Vector3 away = cine.transform.position - screenAt;
            if (chair != null) away = chairCenter - screenAt;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -pc.transform.forward;
            away.Normalize();
            Vector3 seatBase = chair != null ? new Vector3(chairCenter.x, 0f, chairCenter.z) : new Vector3(screenAt.x, 0f, screenAt.z) + away * 0.75f;
            // cadeira com batching estático não se mexe na tela: usa só a posição dela
            if (chair != null)
                foreach (Renderer r in chair.GetComponentsInChildren<Renderer>())
                    if (r is MeshRenderer mr && mr.isPartOfStaticBatch) { chair = null; break; }
            float floor = FloorY(seatBase + Vector3.up * (screenAt.y + 0.5f), screenAt.y - 1.1f, chairFound);
            seatBase.y = floor;
            float standEye = Mathf.Max(floor + 1.5f, cine.transform.position.y);
            Vector3 seatEye = pc.seatEye != null ? pc.seatEye.position : seatBase + Vector3.up * pc.seatedEyeHeight;
            Vector3 keyboard = screenAt - away * 0.05f + Vector3.down * 0.32f + away * 0.28f;
            if (chair != null)
            {
                chairHome = chair.position;
                chairColliders = chair.GetComponentsInChildren<Collider>();
                foreach (Collider c in chairColliders) c.enabled = false;
            }

            // 1) anda até atrás da cadeira
            Vector3 stand = seatBase + away * 0.55f + Vector3.up * (standEye - floor);
            Step(stand);
            yield return Move(stand, screenAt, 1.3f, fov, 0.025f);
            Step(stand);

            // 2) puxa a cadeira
            if (chair != null)
            {
                UiSound.PlayAt(UiSound.Kind.ChairScrape, VisualCenter(chair), 0.9f);
                StartCoroutine(SlideChair(chairHome + away * 0.32f, 0.55f));
                yield return Move(stand + away * 0.1f + Vector3.down * 0.08f, VisualCenter(chair) + Vector3.up * 0.2f, 0.6f, fov);
            }

            // 3) senta: desce, afunda um pouco e volta
            UiSound.Play(UiSound.Kind.Cloth, 0.7f);
            Vector3 seated = (pc.seatEye != null ? seatEye : seatEye + away * 0.32f);
            yield return Move(seated, screenAt, 0.85f, fov, 0f, 0.06f);
            UiSound.Play(UiSound.Kind.Sit, 0.8f);
            if (chair != null) UiSound.PlayAt(UiSound.Kind.ChairCreak, VisualCenter(chair), 0.8f);
            yield return Wait(0.2f);

            // 4) chega a cadeira para frente
            if (chair != null)
            {
                UiSound.PlayAt(UiSound.Kind.ChairScrape, VisualCenter(chair), 0.5f);
                StartCoroutine(SlideChair(chairHome, 0.6f));
            }
            yield return Move(seatEye, screenAt, 0.6f, fov);

            // 5) se ajeita: olha o teclado, digita, liga o monitor
            yield return Move(seatEye + Vector3.down * 0.02f, keyboard, 0.5f, fov);
            UiSound.Play(UiSound.Kind.Keyboard, 0.8f);
            yield return Wait(0.55f);
            UiSound.PlayAt(UiSound.Kind.CrtOn, screenAt, 0.8f);
            yield return Move(seatEye, screenAt, 0.55f, fov);
            yield return Wait(0.35f);

            // 6) aproxima da tela e escurece
            Vector3 close = screenAt + (seatEye - screenAt).normalized * 0.42f;
            Vector3 from = cine.transform.position;
            Quaternion fromRot = cine.transform.rotation;
            for (float t = 0f; t < 1.4f; t += Time.unscaledDeltaTime)
            {
                float k = Ease(t / 1.4f);
                Vector3 p = Vector3.Lerp(from, close, k);
                cine.transform.SetPositionAndRotation(p, Quaternion.Slerp(fromRot, Quaternion.LookRotation(screenAt - p), k));
                cine.fieldOfView = Mathf.Lerp(fov, 44f, k);
                back.color = new Color(0f, 0f, 0f, Mathf.Clamp01((t - 0.8f) / 0.6f));
                yield return null;
            }
            back.color = Color.black;

            // ---- vídeo ----
            yield return VideoPhase(clip);

            // ---- saída: afasta da tela, levanta, devolve a cadeira, volta para o jogador ----
            UiSound.PlayAt(UiSound.Kind.CrtOff, screenAt, 0.7f);
            StartCoroutine(FadeBack(0.7f));
            yield return Move(seatEye, screenAt, 1.0f, fov);
            if (chair != null)
            {
                UiSound.PlayAt(UiSound.Kind.ChairScrape, VisualCenter(chair), 0.8f);
                StartCoroutine(SlideChair(chairHome + away * 0.32f, 0.5f));
            }
            UiSound.Play(UiSound.Kind.Stand, 0.8f);
            UiSound.Play(UiSound.Kind.Cloth, 0.6f);
            yield return Move(stand + away * 0.1f, screenAt, 0.9f, fov, 0f, -0.03f);
            Step(stand);
            if (chair != null) StartCoroutine(SlideChair(chairHome, 0.7f));
            Vector3 home = playerCam.transform.position;
            Vector3 homeLook = home + playerCam.transform.forward * 4f;
            yield return Move(home, homeLook, 1.2f, playerCam.fieldOfView, 0.02f);
            Step(home);
            cine.transform.rotation = playerCam.transform.rotation;
        }

        if (cine == null) yield return VideoPhase(clip);
        Cleanup();
        LoreArgument.Begin();
        Destroy(gameObject);
    }

    private IEnumerator VideoPhase(VideoClip clip)
    {
        ScientistRadio.StopAll();
        prevScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        prevPause = AudioListener.pause;
        AudioListener.pause = true;
        paused = true;
        yield return PlayVideo(clip);
        Watched = true;
        Time.timeScale = prevScale;
        AudioListener.pause = prevPause;
        paused = false;
    }

    private IEnumerator FadeBack(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            back.color = new Color(0f, 0f, 0f, 1f - t / seconds);
            yield return null;
        }
        back.color = Color.clear;
    }

    private static Vector3 VisualCenter(Transform t)
    {
        Renderer[] rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return t.position;
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b.center;
    }

    // Chão embaixo do ponto, ignorando a própria cadeira (o raio batia no encosto).
    private static float FloorY(Vector3 from, float fallback, Transform ignore)
    {
        float best = float.MinValue;
        foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (ignore != null && hit.transform.IsChildOf(ignore)) continue;
            if (hit.collider.GetComponentInParent<CharacterController>() != null) continue;
            if (hit.point.y > best) best = hit.point.y;
        }
        return best > float.MinValue ? best : fallback;
    }

    private IEnumerator PlayVideo(VideoClip clip)
    {
        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.clip = clip;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = rt;
        player.audioOutputMode = VideoAudioOutputMode.Direct;
        float volume = GameSettings.EffectsVolume * PlayerPrefs.GetFloat("GameVolume", 1f);
        player.SetDirectAudioVolume(0, volume);
        player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        player.loopPointReached += _ => videoDone = true;
        player.prepareCompleted += p => p.Play();
        player.Prepare();
        CutsceneSubtitles.Attach(player, "lore");

        float waited = 0f;
        while (!videoDone && (!player.isPlaying || player.frame < 1) && waited < 5f)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        for (float t = 0f; t < Fade && !videoDone && !finishing; t += Time.unscaledDeltaTime)
        {
            screen.color = new Color(1f, 1f, 1f, t / Fade);
            yield return null;
        }
        screen.color = Color.white;

        while (!videoDone && !finishing)
        {
            if (player.frame > 0 && !player.isPlaying && (ulong)player.frame >= player.frameCount - 2) videoDone = true;
            yield return null;
        }

        for (float t = 0f; t < Fade; t += Time.unscaledDeltaTime)
        {
            float k = t / Fade;
            screen.color = new Color(1f, 1f, 1f, 1f - k);
            player.SetDirectAudioVolume(0, volume * (1f - k));
            yield return null;
        }
        screen.color = Color.clear;
        player.Stop();
    }

    private void BuildUi()
    {
        Canvas c = gameObject.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 31100;
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight = 0.5f;
        RectTransform root = (RectTransform)transform;
        back = new GameObject("Fundo", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        back.transform.SetParent(root, false);
        back.color = Color.clear;
        back.raycastTarget = false;
        Stretch(back.rectTransform);

        rt = new RenderTexture(640, 360, 0) { filterMode = FilterMode.Point };
        screen = new GameObject("Video", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        screen.transform.SetParent(root, false);
        screen.texture = rt;
        screen.color = Color.clear;
        screen.raycastTarget = false;
        Stretch(screen.rectTransform);
        AspectRatioFitter fit = screen.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 16f / 9f;
    }

    private void Update()
    {
        if (!paused) return;
        Keyboard k = Keyboard.current;
        Gamepad g = Gamepad.current;
        bool skip = (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame);
        if (skip)
        {
            if (Time.unscaledTime - lastEsc < 1.2f) finishing = true;
            lastEsc = Time.unscaledTime;
        }
    }

    private void Cleanup()
    {
        if (cine != null) Destroy(cine.gameObject);
        cine = null;
        if (playerCam != null) playerCam.enabled = true;
        if (hud != null) hud.enabled = true;
        if (movement != null) movement.enabled = true;
        if (chair != null)
        {
            chair.position = chairHome;
            if (chairColliders != null) foreach (Collider c in chairColliders) if (c != null) c.enabled = true;
            chair = null;
        }
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (paused)
        {
            Time.timeScale = prevScale;
            AudioListener.pause = prevPause;
        }
        Cleanup();
        if (rt != null) { rt.Release(); Destroy(rt); }
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }
}


// Conversa roteirizada entre jogador e cientista: uma fala por vez, na ordem, sem atropelar.
public class Conversation : MonoBehaviour
{
    public struct Line
    {
        public Speaker who;
        public string text;
        public int tier;
        public Line(Speaker who, string text, int tier = 1) { this.who = who; this.text = text; this.tier = tier; }
    }

    public static bool Running { get; private set; }

    private Line[] script;
    private float startDelay;

    public static void Play(Line[] lines, float delay = 1f)
    {
        if (Running || lines == null || lines.Length == 0) return;
        Conversation c = new GameObject("Conversation").AddComponent<Conversation>();
        c.script = lines;
        c.startDelay = delay;
        Running = true;
    }

    private IEnumerator Start()
    {
        Running = true;
        for (float t = 0f; t < startDelay; t += Time.deltaTime) yield return null;
        // espera a fala que estiver tocando terminar antes de começar
        float settle = 15f;
        while ((SubtitleSystem.Busy || SubtitleSystem.Waiting > 0 || ScientistRadio.IsTalking) && settle > 0f) { settle -= Time.unscaledDeltaTime; yield return null; }

        foreach (Line l in script)
        {
            if (DefeatController.IsDefeated) break;
            while (PauseMenu.IsPaused || Time.timeScale <= 0f) yield return null;
            if (l.who == Speaker.Scientist)
            {
                ScientistRadio.SayLine(l.text, l.tier, 0.1f);
                float timeout = 25f;
                yield return null;
                while (ScientistRadio.IsTalking && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            }
            else
            {
                string text = Localization.T(l.text);
                SubtitleSystem.ShowTimed(l.who, text, 1.4f + text.Length * 0.045f);
                float timeout = 25f;
                yield return null;
                while ((SubtitleSystem.Busy || SubtitleSystem.Waiting > 0) && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            }
            for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime) yield return null;
        }
        Running = false;
        Destroy(gameObject);
    }

    private void OnDestroy() => Running = false;
}

// Depois da lore: o player confronta o cientista.
public static class LoreArgument
{
    public static bool Running => Conversation.Running;

    private static readonly Conversation.Line[] Script =
    {
        new Conversation.Line(Speaker.Player, "Você sabia. Você sabia o tempo todo!"),
        new Conversation.Line(Speaker.Scientist, "Eu... ia te contar. No momento certo.", 1),
        new Conversation.Line(Speaker.Player, "Aquela coisa são as pessoas que você mandou antes de mim?!"),
        new Conversation.Line(Speaker.Scientist, "Viajantes. Voluntários. Eles sabiam dos riscos... a maioria.", 1),
        new Conversation.Line(Speaker.Player, "E o Pamplona? Você disse que ele tinha sido transferido!"),
        new Conversation.Line(Speaker.Scientist, "O que eu ia dizer? Que ele virou estática num corredor de 1975?", 2),
        new Conversation.Line(Speaker.Player, "Por que eu deveria confiar em você agora?"),
        new Conversation.Line(Speaker.Scientist, "Porque se o protótipo for montado, talvez eles voltem. Talvez ele volte.", 2),
        new Conversation.Line(Speaker.Player, "Ou talvez eu seja o próximo."),
        new Conversation.Line(Speaker.Scientist, "...Então não seja. Termine a missão.", 1),
    };

    public static void Begin() => Conversation.Play(Script, 1.2f);
}

// Primeira vez que os pedaços da fita aparecem no radar: o jogador pergunta, o cientista desconversa.
public static class TapeQuestion
{
    public static bool Asked;

    private static readonly Conversation.Line[] Script =
    {
        new Conversation.Line(Speaker.Player, "Ei... o que são esses pontos laranja no radar?"),
        new Conversation.Line(Speaker.Scientist, "Pontos laranja? Ah. Isso. É... interferência. Eu acho.", 0),
        new Conversation.Line(Speaker.Player, "Interferência que fica parada no mesmo lugar?"),
        new Conversation.Line(Speaker.Scientist, "Eu... não sei o que é, tá bom? E não precisa pegar. Sério. Deixa isso aí.", 0),
        new Conversation.Line(Speaker.Player, "Você ficou nervoso."),
        new Conversation.Line(Speaker.Scientist, "Foca nas peças. Por favor.", 0),
    };

    public static void Ask()
    {
        if (Asked || Conversation.Running) return;
        Asked = true;
        Conversation.Play(Script, 0.4f);
    }
}
