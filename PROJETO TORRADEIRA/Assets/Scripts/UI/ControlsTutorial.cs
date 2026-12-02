using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Tutorial do começo (só em jogo novo): o cientista ensina visor, correr e agachar
// e fica cobrando até o jogador fazer. Um botão "C" pulsa no canto até a primeira porta.
public class ControlsTutorial : MonoBehaviour
{
    public static bool Active { get; private set; }

    private class Step
    {
        public string action;
        public string intro;
        public string[] nags;
        public string done;
        public bool completed, asked, thanked;
        public int nagIndex;
    }

    private static readonly Step[] Template =
    {
        new Step
        {
            action = "Camera",
            intro = "Tá me ouvindo? Aperta {0} pra abrir o visor da câmera. Sem ele você não enxerga o que importa.",
            nags = new[]
            {
                "Aperta {0}. O visor. Agora.",
                "Ainda nada? {0}! Abre o visor!",
                "É UM botão. {0}. Eu fiz esse protótipo à prova de estagiário e mesmo assim...",
                "{0}! {0}! {0}! Eu vou repetir até você apertar!",
            },
            done = "Isso. Só não deixa o visor aberto muito tempo, ele esquenta.",
        },
        new Step
        {
            action = "Sprint",
            intro = "Agora segura {0} enquanto anda pra correr. Você vai precisar, confia.",
            nags = new[]
            {
                "Segura {0} e corre. Só um pouquinho, pra eu ver que funciona.",
                "Corre! {0}! Finge que aquela coisa tá atrás de você.",
                "Seus sinais vitais dizem que você tá ENTEDIADO. Segura {0} e CORRE.",
                "{0}. Correr. Não é tão difícil assim!",
            },
            done = "Ótimo. Mas correr faz barulho. Ele escuta.",
        },
        new Step
        {
            action = "Crouch",
            intro = "Segura {0} pra agachar. Abaixado você faz menos barulho.",
            nags = new[]
            {
                "{0}. Agacha. Abaixa essa cabeça.",
                "AGACHA! {0}! Se ele te ouvir, eu não vou te buscar de novo... tá, eu vou. Mas vai doer.",
                "Faz isso por mim. {0}. Agacha. Por favor.",
                "Tô começando a achar que você tá fazendo de propósito. {0}!",
            },
            done = "Isso. Agachado ele quase não te ouve.",
        },
    };

    private const string FinalLine = "Pronto, esse é o básico. Destravei a porta... agora vai procurar as peças.";

    // Jogador tentando abrir a porta antes de terminar: o cientista trancou daqui.
    private static readonly string[] LockedLines =
    {
        "Ah, não. Eu tranquei essa porta daqui. Primeiro: {0}.",
        "Trancada. E vai continuar trancada até você fazer o que eu pedi: {0}.",
        "Pode puxar o quanto quiser, eu controlo as fechaduras. Antes: {0}!",
        "Você vai arrancar a maçaneta! Primeiro {0}, DEPOIS a porta!",
        "Isso é o que você ganha por não me ouvir. Agora: {0}.",
    };

    // O que fazer em cada passo, dito por extenso na bronca da porta (correr precisa andar segurando).
    private static readonly string[] HowTo = { "aperta {0}", "segura {0} e anda", "segura {0}" };
    private static readonly int[] LockedTier = { 1, 1, 2, 3, 3 };
    private static readonly int[] NagTier = { 1, 1, 2, 3 };

    private Step[] steps;
    private float quiet, sprintTime;
    private bool finalSaid;
    private ScientistRadio speaking;
    private static readonly System.Collections.Generic.List<ScientistRadio> mine = new System.Collections.Generic.List<ScientistRadio>();
    private Step speakingStep;
    private Door lockedDoor;
    private int lockedTries;
    private float nextLockedLine;
    private PlayerMovement player;
    private PhotoCamera photo;
    private TemporalEraserController enemy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => TryInstall(s);
        TryInstall(SceneManager.GetActiveScene());
    }

    private static void TryInstall(Scene s)
    {
        if (s.name != "Principal" || GameSave.Continuing || FindFirstObjectByType<ControlsTutorial>() != null) return;
        new GameObject("ControlsTutorial").AddComponent<ControlsTutorial>();
    }

    private void Awake()
    {
        steps = new Step[Template.Length];
        for (int i = 0; i < Template.Length; i++)
        {
            Step t = Template[i];
            steps[i] = new Step { action = t.action, intro = t.intro, nags = t.nags, done = t.done };
        }
    }

    private void OnDestroy()
    {
        Active = false;
        Door.PlayerOpened -= OnDoorOpened;
        if (Door.BlockPlayer == BlockDoor) Door.BlockPlayer = null;
        StopRumble();
    }

    private IEnumerator Start()
    {
        // espera a intro acabar e o jogador ganhar o controle
        TimeTravelIntro intro = FindFirstObjectByType<TimeTravelIntro>();
        while (intro != null && intro.isActiveAndEnabled) yield return null;
        player = FindFirstObjectByType<PlayerMovement>();
        while (player == null || !player.enabled || Time.timeScale <= 0f || LoadingScreen.IsLoading)
        {
            if (player == null) player = FindFirstObjectByType<PlayerMovement>();
            yield return null;
        }
        photo = PhotoCamera.Current != null ? PhotoCamera.Current : FindFirstObjectByType<PhotoCamera>();
        enemy = FindFirstObjectByType<TemporalEraserController>();

        Active = true;
        Door.PlayerOpened += OnDoorOpened;
        Door.BlockPlayer = BlockDoor;
        BuildKeyHint();
        quiet = -1.5f; // um respiro depois da intro antes da primeira fala
    }

    private void Update()
    {
        UpdateKeyHint();
        if (!Active) return;
        Track();

        if (Quiet()) quiet += Time.deltaTime;
        else quiet = Mathf.Min(quiet, 0f);

        if (quiet < 1.2f) return;
        Step s = Next();
        if (s == null)
        {
            if (!finalSaid)
            {
                finalSaid = true;
                Say(FinalLine, 0, 0.2f);
                if (lockedDoor != null) lockedDoor.PlayUnlock();
            }
            if (Door.BlockPlayer == BlockDoor) Door.BlockPlayer = null;
            Active = false; // o botão continua até a primeira porta
            return;
        }

        if (!s.asked)
        {
            s.asked = true;
            Speak(s, s.intro, 0, 0.2f);
            return;
        }

        float gap = s.nagIndex == 0 ? 9f : s.nagIndex < s.nags.Length ? 8f : 12f;
        if (quiet < gap) return;
        int i = s.nagIndex < s.nags.Length ? s.nagIndex : s.nags.Length - 2 + (s.nagIndex % 2);
        int tier = NagTier[Mathf.Min(s.nagIndex, NagTier.Length - 1)];
        s.nagIndex++;
        Speak(s, s.nags[i], tier, 0.1f);
    }

    // Conferido sempre, mesmo com fala tocando: se o jogador já fez antes de ouvir, o passo é pulado.
    private void Track()
    {
        if (photo == null) photo = PhotoCamera.Current;
        bool cam = (photo != null && (photo.IsCameraMode || photo.IsTransitioning)) || GameInput.Pressed(GameInput.CameraToggle);
        bool sprintHeld = (player != null && player.IsSprinting) || GameInput.Held(GameInput.Sprint);
        sprintTime = sprintHeld ? sprintTime + Time.deltaTime : 0f;
        Complete(0, cam);
        Complete(1, sprintTime > 0.4f);
        Complete(2, player != null && player.IsCrouching);
    }

    private void Complete(int index, bool now)
    {
        Step s = steps[index];
        if (s.completed || !now) return;
        s.completed = true;
        // a fala pedindo isso ficou velha: corta na hora e responde já
        if (speaking != null && speakingStep == s) speaking.Cancel();
        if (s.asked && !s.thanked)
        {
            s.thanked = true;
            Say(s.done, 0, 0.1f);
            quiet = Mathf.Min(quiet, 0f);
        }
    }

    private Step Next()
    {
        foreach (Step s in steps) if (!s.completed) return s;
        return null;
    }

    private bool Quiet()
    {
        if (ScientistRadio.IsTalking || SubtitleSystem.Busy || SubtitleSystem.Waiting > 0) return false;
        if (Conversation.Running || LoreCutscenePlayer.IsPlaying) return false;
        if (PauseMenu.IsPaused || LoadingScreen.IsLoading || DefeatController.IsDefeated || Time.timeScale <= 0f) return false;
        if (AssemblyStation.Instance != null && AssemblyStation.Instance.Running) return false;
        if (enemy == null) enemy = FindFirstObjectByType<TemporalEraserController>();
        return enemy == null || !enemy.IsChasing;
    }

    private void Speak(Step s, string line, int tier, float delay)
    {
        ScientistRadio r = Say(line, tier, delay, Key(s.action));
        if (r != null) { speaking = r; speakingStep = s; }
    }

    private static ScientistRadio Say(string line, int tier, float delay, string key = null)
    {
        string text = Localization.T(line);
        if (key != null) text = string.Format(text, key);
        ScientistRadio r = ScientistRadio.SayLine("@" + text, tier, delay, 8f);
        if (r != null) mine.Add(r);
        return r;
    }

    // ---------------------------------------------------------------- porta trancada

    private CameraOverheat overheat;

    private bool BlockDoor(Door door)
    {
        Step s = Next();
        if (s == null) return false;

        // A câmera superaqueceu e caiu fora da sala: a porta não pode prender o jogador longe dela.
        if (overheat == null) overheat = FindFirstObjectByType<CameraOverheat>();
        if (overheat != null && overheat.IsCameraLost) return false;

        lockedDoor = door;
        door.RattleLocked();
        if (player != null) player.Jolt(0.55f);
        Rumble(0.45f, 0.8f, 0.3f);

        if (Time.time >= nextLockedLine)
        {
            nextLockedLine = Time.time + 2.5f;
            // a fala de cobrança na tela vira a bronca da porta, sem empilhar
            if (speaking != null) speaking.Cancel();
            int i = lockedTries < LockedLines.Length ? lockedTries : LockedLines.Length - 2 + (lockedTries % 2);
            int tier = LockedTier[Mathf.Min(lockedTries, LockedTier.Length - 1)];
            lockedTries++;
            s.asked = true;
            string how = string.Format(Localization.T(HowTo[System.Array.IndexOf(steps, s)]), Key(s.action));
            ScientistRadio r = ScientistRadio.SayLine("@" + string.Format(Localization.T(LockedLines[i]), how), tier, 0.15f, 8f);
            if (r != null) mine.Add(r);
            if (r != null) { speaking = r; speakingStep = s; }
            quiet = Mathf.Min(quiet, 0f);
        }
        return true;
    }

    private Coroutine rumble;

    private void Rumble(float low, float high, float seconds)
    {
        UnityEngine.InputSystem.Gamepad g = UnityEngine.InputSystem.Gamepad.current;
        if (g == null || GameSettings.ShakeScale <= 0f) return;
        if (rumble != null) StopCoroutine(rumble);
        rumble = StartCoroutine(RumbleFor(g, low, high, seconds));
    }

    private IEnumerator RumbleFor(UnityEngine.InputSystem.Gamepad g, float low, float high, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / seconds;
            g.SetMotorSpeeds(low * k, high * k * (Mathf.Repeat(t * 8f, 1f) < 0.5f ? 1f : 0.3f));
            yield return null;
        }
        StopRumble();
    }

    private void StopRumble()
    {
        rumble = null;
        UnityEngine.InputSystem.Gamepad g = UnityEngine.InputSystem.Gamepad.current;
        if (g != null) g.SetMotorSpeeds(0f, 0f);
    }

    public static string Key(string action)
    {
        string k = GameInput.BindingText(action, false).Replace("LEFT ", "").Replace("RIGHT ", "");
        return k == "CONTROL" ? "CTRL" : k;
    }

    // ---------------------------------------------------------------- botão "C" pulsando

    private CanvasGroup hintGroup;
    private RectTransform cap, ring;
    private Image ringFill;
    private Image[] ringBars;
    private TextMeshProUGUI capLetter, capLabel;
    private bool hintLeaving;
    private float hintShown, nextLabel;

    // Saiu da primeira sala: o tutorial acaba na hora e as falas dele param (sem cobrança atrasada lá fora).
    private void OnDoorOpened()
    {
        Door.PlayerOpened -= OnDoorOpened;
        hintLeaving = true;
        foreach (Step st in steps) { st.completed = true; st.thanked = true; }
        finalSaid = true;
        Active = false;
        if (Door.BlockPlayer == BlockDoor) Door.BlockPlayer = null;
        foreach (ScientistRadio r in mine) if (r != null) r.Cancel();
        mine.Clear();
    }

    private void BuildKeyHint()
    {
        GameObject go = new GameObject("TutorialKeyHint", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);
        Canvas c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 65;
        CanvasScaler sc = go.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 0.5f;
        hintGroup = go.GetComponent<CanvasGroup>();
        hintGroup.alpha = 0f;
        hintGroup.blocksRaycasts = false;
        hintGroup.interactable = false;

        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        TMP_FontAsset font = art != null ? art.font : null;

        // canto inferior esquerdo: longe das legendas (centro) e do HUD do visor
        RectTransform root = new GameObject("Hint", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(go.transform, false);
        root.anchorMin = root.anchorMax = new Vector2(0f, 0f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = new Vector2(120f, 170f);
        root.sizeDelta = new Vector2(96f, 96f);

        Color ink = new Color(0.93f, 0.95f, 0.9f);

        ring = Box(root, "Onda", Vector2.zero, new Vector2(84f, 84f), Color.clear);
        ringBars = Frame(ring, 3f, ink);

        cap = Box(root, "Tecla", Vector2.zero, new Vector2(84f, 84f), new Color(0.04f, 0.05f, 0.045f, 0.88f));
        Box(cap, "Base", new Vector2(0f, -39f), new Vector2(84f, 6f), new Color(0f, 0f, 0f, 0.6f));
        Frame(cap, 3f, ink);

        capLetter = Label(cap, font, Key("Camera"), 50f, ink);
        capLetter.rectTransform.anchoredPosition = new Vector2(0f, 3f);

        capLabel = Label(root, font, Localization.T("VISOR"), 22f, ink);
        RectTransform lr = capLabel.rectTransform;
        lr.sizeDelta = new Vector2(240f, 30f);
        lr.anchoredPosition = new Vector2(0f, -66f);
    }

    private void UpdateKeyHint()
    {
        if (hintGroup == null) return;

        bool hidden = (photo != null && photo.IsCameraMode) || PauseMenu.IsPaused || Time.timeScale <= 0f
                      || (MissionBoard.Instance != null && MissionBoard.Instance.Visible)
                      || LoadingScreen.IsLoading || LoreCutscenePlayer.IsPlaying || DefeatController.IsDefeated;
        float target = hintLeaving || hidden ? 0f : 1f;
        float speed = hintLeaving ? 2.2f : 4f;
        hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, target, Time.unscaledDeltaTime * speed);
        if (hintLeaving && hintGroup.alpha <= 0f)
        {
            Destroy(hintGroup.gameObject);
            hintGroup = null;
            if (!Active) Destroy(gameObject);
            return;
        }

        hintShown += Time.unscaledDeltaTime;
        float beat = Mathf.Repeat(hintShown, 1.3f) / 1.3f;
        float pump = Mathf.Sin(beat * Mathf.PI);
        cap.localScale = Vector3.one * (1f + 0.07f * pump);
        ring.localScale = Vector3.one * Mathf.Lerp(1f, 1.75f, beat);
        Color rc = ringBars[0].color;
        rc.a = (1f - beat) * 0.8f;
        foreach (Image b in ringBars) b.color = rc;
        capLetter.color = Color.Lerp(new Color(0.93f, 0.95f, 0.9f), new Color(1f, 0.82f, 0.35f), pump);

        if (Time.unscaledTime >= nextLabel)
        {
            nextLabel = Time.unscaledTime + 1f;
            capLetter.text = Key("Camera");
            capLabel.text = Localization.T("VISOR");
        }
    }

    private void LateUpdate()
    {
        // o tutorial de fala acabou e o botão já saiu: limpa tudo
        if (!Active && hintGroup == null && finalSaid) Destroy(gameObject);
    }

    private static RectTransform Box(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        RectTransform r = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        Image img = r.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return r;
    }

    private static Image[] Frame(RectTransform parent, float t, Color color)
    {
        Vector2 s = parent.sizeDelta;
        return new[]
        {
            Box(parent, "Cima", new Vector2(0f, (s.y - t) / 2f), new Vector2(s.x, t), color).GetComponent<Image>(),
            Box(parent, "Baixo", new Vector2(0f, -(s.y - t) / 2f), new Vector2(s.x, t), color).GetComponent<Image>(),
            Box(parent, "Esq", new Vector2(-(s.x - t) / 2f, 0f), new Vector2(t, s.y), color).GetComponent<Image>(),
            Box(parent, "Dir", new Vector2((s.x - t) / 2f, 0f), new Vector2(t, s.y), color).GetComponent<Image>(),
        };
    }

    private static TextMeshProUGUI Label(RectTransform parent, TMP_FontAsset font, string value, float size, Color color)
    {
        TextMeshProUGUI t = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.rectTransform.SetParent(parent, false);
        if (font != null) t.font = font;
        t.text = value;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        t.outlineWidth = 0.15f;
        t.outlineColor = new Color32(0, 0, 0, 220);
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(120f, 70f);
        return t;
    }
}
