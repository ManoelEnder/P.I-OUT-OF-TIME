using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ScientistRadio : MonoBehaviour
{
    private static readonly string[][] Lines =
    {
        new[]
        {
            "Consegui colocar você de volta no passado. Tome cuidado.",
            "Peguei seu sinal! Você está de volta em 1975. Fique longe daquela coisa.",
            "Te puxei de volta bem a tempo. Respira... e continua a missão.",
        },
        new[]
        {
            "De novo? A máquina não aguenta muitas viagens assim. Presta atenção!",
            "Te coloquei de volta no passado. Mais uma vez. Evite aquela criatura!",
            "Isso gasta muita energia, sabia? Tome mais cuidado dessa vez.",
        },
        new[]
        {
            "Você quer quebrar a máquina?! Eu mal consegui te trazer de volta!",
            "Quantas vezes eu vou ter que fazer isso?! FIQUE LONGE DELE!",
            "O protótipo está superaquecendo por sua causa. FOCO!",
        },
        new[]
        {
            "CHEGA! Já é a {0}ª vez! Voltou. De novo. NÃO MORRA!",
            "Eu devia ter mandado o Pamplona! {0} viagens! VOLTA LÁ E SOBREVIVE!",
            "Sabe quanto custa uma viagem no tempo?! {0} vezes! PARA DE MORRER!",
        },
    };

    private int deaths;
    private float delay;
    private string custom;
    private int customTier = -1;

    // Entra na fila: nunca corta outra fala. Linhas repetidas ou fila cheia são descartadas.
    public static ScientistRadio SayLine(string line, int tier, float delay, float maxWait = 20f)
    {
        if (string.IsNullOrEmpty(line)) return null;
        int pending = 0;
        foreach (ScientistRadio o in FindObjectsByType<ScientistRadio>(FindObjectsSortMode.None))
        {
            if (o.custom == line) return null;
            pending++;
        }
        if (pending >= 3) return null;
        ScientistRadio r = new GameObject("ScientistRadio").AddComponent<ScientistRadio>();
        SubtitleSystem.Enqueue(r);
        r.custom = line;
        r.customTier = tier;
        r.delay = delay;
        r.maxWait = maxWait;
        return r;
    }

    private float maxWait = 40f;
    private bool cancelled;

    // Corta a fala (ficou velha): some rápido e libera a vez.
    public void Cancel() => cancelled = true;

    // Outra legenda "imediata" (cutscene, teste nas opções) pode ter apagado a nossa linha:
    // nesse caso o rádio precisa sair, senão fica "falando" para sempre e trava a fila inteira.
    private bool LineLost => subLine == null || subLine.Root == null || subLine.Text == null;

    public static int CameraLosses { get; private set; }
    public static void ResetCameraLosses() => CameraLosses = 0;

    private static readonly string[][] LostLines =
    {
        new[] { "Perdi o sinal da câmera! A ruptura jogou ela para outro lugar do laboratório. Encontre-a!",
                "A câmera superaqueceu e sumiu no tempo. Procure pelo laboratório, ela não foi longe." },
        new[] { "De novo a câmera?! Eu falei para deixar ela esfriar! Vá procurar.",
                "Outra ruptura! O visor não é para ficar aberto o tempo todo. Ache a câmera." },
        new[] { "Você está FRITANDO o protótipo! Ache essa câmera e PARE de deixar o visor aberto!",
                "Quantas vezes?! A câmera NÃO aguenta! Vai buscar AGORA!" },
        new[] { "{0} vezes! A câmera NÃO é um forno! Vai buscar e NÃO superaqueça de novo!",
                "Já é a {0}ª ruptura! Se queimar de vez, a missão acabou. ACHE A CÂMERA!" },
    };

    private static readonly string[] RecoveredLines =
    {
        "Isso, achou! Agora deixe ela esfriar antes de abrir o visor.",
        "Pegou de volta. Dessa vez, deixe esfriar, por favor.",
        "Finalmente. ESFRIA a câmera antes de usar de novo!",
        "Achou. Não vou repetir: DEIXE. ELA. ESFRIAR.",
    };

    public static void CameraLost()
    {
        CameraLosses++;
        int tier = Tier(CameraLosses);
        string[] pool = LostLines[tier];
        SayLine(string.Format(Localization.T(pool[Random.Range(0, pool.Length)]), CameraLosses), tier, 0.9f);
    }

    public static void CameraRecovered()
    {
        int tier = Tier(CameraLosses);
        SayLine(Localization.T(RecoveredLines[tier]), tier, 0.3f);
    }

    public static void StopAll()
    {
        foreach (ScientistRadio old in FindObjectsByType<ScientistRadio>(FindObjectsSortMode.None))
            Destroy(old.gameObject);
    }

    public static void Say(int deaths, float delay)
    {
        StopAll();
        ScientistRadio r = new GameObject("ScientistRadio").AddComponent<ScientistRadio>();
        r.deaths = deaths;
        r.delay = delay;
    }

    private bool paused;
    private SubtitleSystem.Line subLine;

    private static int talking;
    public static bool IsTalking => talking > 0;

    private void Awake() => talking++;

    private void OnDestroy()
    {
        talking = Mathf.Max(0, talking - 1);
        SubtitleSystem.End(subLine);
        SubtitleSystem.Release(this);
    }
    private void Update()
    {
        bool p = PauseMenu.IsPaused || Time.timeScale <= 0f;
        if (p == paused) return;
        paused = p;
        foreach (AudioSource a in GetComponents<AudioSource>())
        {
            if (p) a.Pause();
            else a.UnPause();
        }
        if (subLine != null && subLine.Root != null) subLine.Root.gameObject.SetActive(!p && GameSettings.Subtitles);
    }

    private static int Tier(int d) => d <= 1 ? 0 : d <= 3 ? 1 : d <= 5 ? 2 : 3;

    private IEnumerator Start()
    {
        int tier = customTier >= 0 ? customTier : Tier(deaths);
        string[] pool = Lines[tier];
        string line = custom != null
            ? (custom.StartsWith("@") ? custom.Substring(1) : Localization.T(custom))
            : string.Format(Localization.T(pool[Random.Range(0, pool.Length)]), deaths);

        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.spatialBlend = 0f;
        src.bypassListenerEffects = true;

        float t0 = Time.time;
        while (Time.time - t0 < delay && !cancelled) yield return null;

        // espera a vez: se outra fala estiver na tela, aguarda ela acabar.
        // Fala que esperou demais já perdeu o sentido (reação atrasada): é descartada.
        SubtitleSystem.Enqueue(this);
        float waited = 0f;
        while (!SubtitleSystem.IsTurn(this))
        {
            if (!paused) waited += Time.unscaledDeltaTime;
            if (cancelled || waited > maxWait) { Destroy(gameObject); yield break; }
            yield return null;
        }
        if (cancelled) { Destroy(gameObject); yield break; }

        Color anger = Color.Lerp(new Color(0.93f, 0.95f, 0.9f), new Color(0.95f, 0.18f, 0.15f), tier / 3f);
        subLine = SubtitleSystem.Begin(Speaker.Scientist, anger);
        TextMeshProUGUI text = subLine.Text;
        CanvasGroup group = subLine.Group;
        float voice = GameSettings.VoiceVolume;
        src.volume = voice;

        // só um chiado curto de "liga" e "desliga": nada de estática tocando a fala inteira
        src.PlayOneShot(UiSound.Get(UiSound.Kind.SquelchIn), 0.35f);
        if (text.font != null) text.font.TryAddCharacters(line + "\u25cf/", out _);
        text.text = line;
        text.maxVisibleCharacters = 0;
        text.ForceMeshUpdate();
        for (float t = 0f; t < 0.15f && !LineLost; t += Time.deltaTime) { group.alpha = t / 0.15f; yield return null; }
        if (LineLost) { Abort(); yield break; }
        group.alpha = 1f;

        // digita\u00e7\u00e3o mais r\u00e1pida e pausas curtas: a fala acompanha o que est\u00e1 acontecendo
        float charTime = Mathf.Lerp(0.028f, 0.022f, tier / 3f);
        Murmur.Play(Speaker.Scientist, line, tier);
        Vector2 basePos = text.rectTransform.anchoredPosition;
        float shake = GameSettings.ShakeScale;
        for (int i = 1; i <= line.Length && !cancelled; i++)
        {
            if (LineLost) { Abort(); yield break; }
            text.maxVisibleCharacters = i;
            char ch = line[i - 1];
            float wait = charTime * (ch == '.' || ch == '!' || ch == '?' ? 3f : ch == ',' ? 2f : 1f);
            for (float t = 0f; t < wait; t += Time.deltaTime)
            {
                if (tier >= 2 && !LineLost) text.rectTransform.anchoredPosition = basePos + Random.insideUnitCircle * (tier - 1) * 1.5f * shake;
                yield return null;
            }
        }
        if (LineLost) { Abort(); yield break; }
        text.maxVisibleCharacters = line.Length;
        text.rectTransform.anchoredPosition = basePos;
        src.pitch = 1f;

        float hold = cancelled ? 0f : Mathf.Clamp(0.9f + line.Length * 0.018f, 1.4f, 2.8f);
        for (float t = 0f; t < hold && !cancelled && !LineLost; t += Time.deltaTime) yield return null;
        if (LineLost) { Abort(); yield break; }

        src.PlayOneShot(UiSound.Get(UiSound.Kind.SquelchOut), 0.3f);
        float fade = cancelled ? 0.15f : 0.25f;
        for (float t = 0f; t < fade && !LineLost; t += Time.deltaTime)
        {
            group.alpha = 1f - t / fade;
            yield return null;
        }
        SubtitleSystem.End(subLine);
        SubtitleSystem.Release(this);
        if (!cancelled) PlayerBarks.OnScientistSpoke(tier);
        Destroy(gameObject);
    }

    private void Abort()
    {
        SubtitleSystem.Release(this);
        Destroy(gameObject);
    }

    private static TextMeshProUGUI Label(RectTransform parent, LoadingScreenArt art, string value, float size, Color color)
    {
        GameObject go = new GameObject("Texto", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (art != null && art.font != null) t.font = art.font;
        t.text = value;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;

        t.outlineWidth = 0.12f;
        t.outlineColor = new Color32(0, 0, 0, 230);
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
        r.pivot = new Vector2(0f, 1f);
        r.sizeDelta = new Vector2(1040f, 30f);
        return t;
    }

    private static AudioClip click;

    private static AudioClip Click()
    {
        if (click != null) return click;
        const int rate = 44100;
        int n = (int)(rate * 0.12f);
        float[] d = new float[n];
        var rng = new System.Random(4);
        for (int i = 0; i < n; i++)
        {
            float x = (float)i / rate;
            float pop = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-x * 120f);
            float beep = x > 0.03f && x < 0.1f ? Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 1400f * x)) * 0.12f : 0f;
            d[i] = pop * 0.8f + beep;
        }
        click = AudioClip.Create("RadioClick", n, 1, rate, false);
        click.SetData(d, 0);
        return click;
    }
}
