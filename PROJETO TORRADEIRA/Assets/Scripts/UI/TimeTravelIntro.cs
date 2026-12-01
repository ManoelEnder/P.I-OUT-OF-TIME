using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Intro da cena Principal ("A primeira foto").
// 1. O registro das viagens aparece e os viajantes anteriores são apagados na frente do jogador.
// 2. "VIAJANTE Nº 8 ... VOCÊ".
// 3. A chegada vira a primeira foto digital: 100x100, cinza, lida da fita linha a linha.
//    Na foto há uma silhueta (o Apagador, que Sasson anotou como "ruído").
// 4. A foto cresce até ocupar a tela, ganha resolução e cor, e a silhueta some. Começa o jogo.
// Tudo é montado em tempo de execução; segurar ESC/ENTER (ou A no controle) pula.
public class TimeTravelIntro : MonoBehaviour
{
    [Header("UI da Intro")]
    [SerializeField] private CanvasGroup canvasGroup;
    [Tooltip("Só empresta a fonte. Fica escondido.")]
    [SerializeField] private TMP_Text yearText;
    [SerializeField] private TMP_Text glitchText;
    [SerializeField] private GameObject crosshair;

    [Header("Canvas Principal")]
    [SerializeField] private GameObject mainCanvas;
    [SerializeField] private CanvasGroup mainCanvasGroup;
    [SerializeField] private float mainCanvasFadeDuration = 0.8f;

    [Header("Intro Volume (antigo, fica desligado)")]
    [SerializeField] private Volume introVolume;

    [Header("Controles Bloqueados")]
    [SerializeField] private Behaviour[] playerControls;

    [Header("Áudio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField][Range(0f, 1f)] private float sfxVolume = 0.55f;

    [Header("Ritmo")]
    [SerializeField] private float typeSpeed = 55f;
    [SerializeField] private float readoutDuration = 3.2f;
    [SerializeField] private float expandDuration = 1.6f;

    private const int PhotoRes = 100;
    private const float SkipHold = 0.8f;
    private const string Junk = "#%&@/?X01";

    private static readonly Color Red = new Color(0.86f, 0.12f, 0.12f);
    private static readonly Color Dim = new Color(0.62f, 0.62f, 0.62f);
    private static readonly Color Faint = new Color(0.34f, 0.34f, 0.34f);

    // Silhueta na foto. Procurada no mundo (chão livre na frente da câmera, onde caberia alguém
    // em pé); se não achar, usa este lugar padrão (pixels da foto, origem embaixo à esquerda).
    private const int GhostFallbackFeet = -48, GhostFallbackHeight = 125;
    private const float GhostWorldHeight = 1.75f;
    private int ghostTopLine;

    private float previousTimeScale = 1f;
    private bool running, finishing;
    private float skipHeld, startTime;
    private Coroutine sequence;
    private LoadingScreenArt art;
    private TMP_FontAsset font;

    private RectTransform root, photo, mask, head;
    private RawImage image, ghost;
    private Image flash;
    private TextMeshProUGUI log, topLabel, bottomLabel, noiseLabel, recLabel, timecode, skipHint;

    private Camera sourceCam, captureCam;
    private RenderTexture rt;
    private float camAspect = 16f / 9f;
    private Volume fx;
    private ColorAdjustments fxColor;
    private FilmGrain fxGrain;
    private AudioSource dataSource;
    private Texture2D ghostTex;

    private class Line
    {
        public string text = string.Empty;
        public int shown;
        public Color color = Color.white;
    }

    private readonly List<Line> lines = new List<Line>();
    private string logHeader = string.Empty;
    private int cursorLine = -1;

    // ---------------------------------------------------------------- ciclo de vida

    private void Awake()
    {
        if (mainCanvasGroup != null) mainCanvasGroup.alpha = 0f;
    }

    private void Start()
    {
        HideOldText();
        if (introVolume != null) introVolume.weight = 0f;

        if (GameSave.Continuing)
        {
            SkipIntro();
            return;
        }

        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        SetPlayerControls(false);
        if (crosshair != null) crosshair.SetActive(false);
        if (mainCanvas != null) mainCanvas.SetActive(false);

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        PlayerRespawn.ResetDeaths();
        art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        font = yearText != null ? yearText.font : (art != null ? art.font : null);

        BuildUI();
        SetupCapture();

        running = true;
        startTime = Time.unscaledTime;
        sequence = StartCoroutine(Sequence());
    }

    private void Update()
    {
        if (!running) return;

        if (crosshair != null && crosshair.activeSelf) crosshair.SetActive(false);

        UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
        UnityEngine.InputSystem.Gamepad pad = UnityEngine.InputSystem.Gamepad.current;
        bool held = (kb != null && (kb.escapeKey.isPressed || kb.enterKey.isPressed)) || (pad != null && pad.buttonSouth.isPressed);
        skipHeld = held ? skipHeld + Time.unscaledDeltaTime : 0f;

        if (skipHint != null)
            skipHint.alpha = finishing ? 0f : Mathf.Lerp(0.3f, 1f, skipHeld / SkipHold);

        if (!finishing && skipHeld > SkipHold)
        {
            if (sequence != null) StopCoroutine(sequence);
            StartCoroutine(Final(true));
        }

        float elapsed = Time.unscaledTime - startTime;
        if (timecode != null)
        {
            int total = 3 * 3600 + 11 * 60 + 57 + (int)elapsed;
            int frames = (int)(elapsed * 30f) % 30;
            timecode.text = string.Format("{0:00}:{1:00}:{2:00}:{3:00}", total / 3600, total / 60 % 60, total % 60, frames);
        }
        if (recLabel != null)
        {
            bool dot = (elapsed % 1f) < 0.6f;
            string dotColor = dot ? ColorUtility.ToHtmlStringRGB(Red) : "000000";
            recLabel.text = "<color=#" + dotColor + ">●</color> REC   " + T("FITA") + " 08";
        }
    }

    private void OnDisable()
    {
        if (!running) return;
        // Desligado de fora (cheat "pular intro", troca de cena): termina na hora.
        StopAllCoroutines();
        Cleanup();
        if (canvasGroup != null) canvasGroup.alpha = 0f;
        if (mainCanvas != null) mainCanvas.SetActive(true);
        if (mainCanvasGroup != null) mainCanvasGroup.alpha = 1f;
        RestoreGameplay();
    }

    private void OnDestroy()
    {
        Cleanup();
    }

    private void SkipIntro()
    {
        if (canvasGroup != null) canvasGroup.alpha = 0f;
        if (mainCanvas != null) mainCanvas.SetActive(true);
        if (mainCanvasGroup != null) mainCanvasGroup.alpha = 1f;
        if (crosshair != null) crosshair.SetActive(true);
        SetPlayerControls(true);
        Time.timeScale = 1f;
        running = false;
        enabled = false;
    }

    // ---------------------------------------------------------------- sequência

    private IEnumerator Sequence()
    {
        yield return Wait(0.35f);
        Play(Hum(), 0.7f);
        yield return Wait(0.6f);

        // 1. registro das viagens
        logHeader = Paint(Faint, T("REGISTRO DE VIAGENS") + "  ·  LAB 2026") + "\n\n";
        string[] fates = { T("SINAL PERDIDO"), "PAMPLONA", T("NINGUÉM VOLTOU") };
        int[] numbers = { 1, 4, 7 };
        string[] prefixes = new string[3];
        for (int i = 0; i < 3; i++)
        {
            prefixes[i] = T("VIAJANTE Nº") + " " + numbers[i];
            lines.Add(new Line { text = prefixes[i] + " " + Dots(prefixes[i]) + " " + fates[i], color = Dim });
            yield return Type(lines.Count - 1);
            yield return Wait(0.18f);
        }
        yield return Wait(0.5f);

        // 2. os nomes são apagados
        yield return Erase(prefixes);
        yield return Wait(0.45f);

        // 3. você
        string me = T("VIAJANTE Nº") + " 8";
        lines.Add(new Line { text = me + " " + Dots(me) + " ", color = Color.white });
        int meLine = lines.Count - 1;
        yield return Type(meLine);
        cursorLine = meLine;
        for (float t = 0f; t < 1.1f; t += Time.unscaledDeltaTime)
        {
            RenderLog(t % 0.5f < 0.28f);
            yield return null;
        }
        cursorLine = -1;
        lines[meLine].text += T("VOCÊ");
        yield return Type(meLine, 0.45f);
        Play(Clack(), 0.35f);
        yield return Wait(1.0f);

        // 4. corte seco
        log.gameObject.SetActive(false);
        Play(Clack(), 1f);
        yield return Wait(0.6f);

        // 5. leitura da foto, linha a linha
        PlaceGhost();
        photo.gameObject.SetActive(true);
        topLabel.gameObject.SetActive(true);
        bottomLabel.gameObject.SetActive(true);
        recLabel.gameObject.SetActive(true);
        timecode.gameObject.SetActive(true);
        SetReveal(0);
        if (dataSource != null)
        {
            dataSource.clip = Data(readoutDuration);
            dataSource.volume = sfxVolume * 0.5f;
            dataSource.Play();
        }
        for (float t = 0f; t < readoutDuration; t += Time.unscaledDeltaTime)
        {
            int row = Mathf.Clamp(Mathf.FloorToInt(t / readoutDuration * PhotoRes) + 1, 1, PhotoRes);
            SetReveal(row);
            bottomLabel.text = T("GRAVANDO NA FITA") + "   " + T("LINHA") + " " + row.ToString("000") + "/" + PhotoRes;
            yield return null;
        }
        SetReveal(PhotoRes);
        if (dataSource != null) dataSource.Stop();
        Play(Tick(), 1f);
        bottomLabel.text = T("IMAGEM 1") + "   100 x 100   0,01 MEGAPIXEL";
        yield return Wait(0.7f);

        // a silhueta: "ruído"
        noiseLabel.text = "< " + T("RUÍDO NA LINHA") + " " + ghostTopLine.ToString("000");
        noiseLabel.gameObject.SetActive(true);
        Play(Tick(), 0.6f);
        yield return Wait(1.2f);

        // 6. a foto vira o presente
        yield return Expand();
        sequence = null;
        yield return Final(false);
    }

    private IEnumerator Type(int index, float speedScale = 1f)
    {
        Line line = lines[index];
        float acc = 0f;
        while (line.shown < line.text.Length)
        {
            acc += Time.unscaledDeltaTime * typeSpeed * speedScale;
            while (acc >= 1f && line.shown < line.text.Length)
            {
                acc -= 1f;
                char c = line.text[line.shown++];
                if (c != ' ' && c != '.') Play(Tick(), 0.35f);
            }
            RenderLog(false);
            yield return null;
        }
        RenderLog(false);
    }

    private IEnumerator Erase(string[] prefixes)
    {
        Play(Hiss(), 0.9f);
        const float duration = 1.1f, stagger = 0.16f;
        string[] full = new string[prefixes.Length];
        for (int i = 0; i < prefixes.Length; i++) full[i] = lines[i].text;

        float total = duration + stagger * (prefixes.Length - 1);
        for (float t = 0f; t < total; t += Time.unscaledDeltaTime)
        {
            for (int i = 0; i < prefixes.Length; i++)
            {
                float p = Mathf.Clamp01((t - stagger * i) / duration);
                if (p <= 0f) continue;
                int keep = prefixes[i].Length + Mathf.RoundToInt((1f - p) * (full[i].Length - prefixes[i].Length));
                char[] c = full[i].Substring(0, keep).ToCharArray();
                for (int k = Mathf.Max(prefixes[i].Length + 1, keep - 4); k < keep; k++)
                    if (c[k] != ' ') c[k] = Junk[Random.Range(0, Junk.Length)];
                lines[i].text = new string(c);
                lines[i].shown = lines[i].text.Length;
                lines[i].color = p < 1f ? Red : Faint;
            }
            RenderLog(false);
            yield return null;
        }
        for (int i = 0; i < prefixes.Length; i++)
        {
            lines[i].text = prefixes[i];
            lines[i].shown = prefixes[i].Length;
            lines[i].color = Faint;
        }
        RenderLog(false);
    }

    private IEnumerator Expand()
    {
        Vector2 from = photo.sizeDelta;
        Vector2 to = root.rect.size;
        int[] steps = { 160, 260, 420, 720 };
        float[] stepAt = { 0.05f, 0.3f, 0.55f, 0.8f };
        int s = 0;

        for (float t = 0f; t < expandDuration; t += Time.unscaledDeltaTime)
        {
            float u = t / expandDuration;
            float k = u < 0.5f ? 4f * u * u * u : 1f - Mathf.Pow(-2f * u + 2f, 3f) / 2f;
            photo.sizeDelta = Vector2.Lerp(from, to, k);
            UpdateUv();

            if (fxColor != null)
            {
                fxColor.saturation.Override(Mathf.Lerp(-100f, 0f, k));
                fxColor.contrast.Override(Mathf.Lerp(35f, 0f, k));
            }
            if (fxGrain != null) fxGrain.intensity.Override(Mathf.Lerp(0.8f, 0f, k));

            float labels = 1f - Mathf.Clamp01(u * 3f);
            topLabel.alpha = labels;
            bottomLabel.alpha = labels;

            while (s < steps.Length && u >= stepAt[s])
            {
                SetResolution(steps[s]);
                Play(StepClick(), 0.8f);
                if (s == 0)
                {
                    ghost.enabled = false;
                    noiseLabel.gameObject.SetActive(false);
                }
                s++;
            }
            yield return null;
        }
        photo.sizeDelta = to;
        UpdateUv();
    }

    private IEnumerator Final(bool skipped)
    {
        finishing = true;
        if (dataSource != null) dataSource.Stop();
        if (fxColor != null)
        {
            fxColor.saturation.Override(0f);
            fxColor.contrast.Override(0f);
        }

        Play(Whoosh(), 0.7f);
        if (!skipped) Play(Clack(), 0.6f);

        float peak = skipped ? 0f : (FlashSettings.Enabled ? 0.9f : 0.2f);
        if (flash != null) flash.gameObject.SetActive(true);

        const float fade = 0.5f;
        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            float u = t / fade;
            if (canvasGroup != null) canvasGroup.alpha = 1f - u * u;
            if (flash != null) flash.color = new Color(1f, 1f, 1f, peak * (1f - u));
            yield return null;
        }
        if (canvasGroup != null) canvasGroup.alpha = 0f;
        Cleanup();

        if (mainCanvas != null)
        {
            mainCanvas.SetActive(true);
            if (mainCanvasGroup != null)
            {
                for (float t = 0f; t < mainCanvasFadeDuration; t += Time.unscaledDeltaTime)
                {
                    mainCanvasGroup.alpha = Mathf.SmoothStep(0f, 1f, t / mainCanvasFadeDuration);
                    yield return null;
                }
                mainCanvasGroup.alpha = 1f;
            }
        }

        RestoreGameplay();
    }

    private IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
    }

    private void RestoreGameplay()
    {
        if (crosshair != null) crosshair.SetActive(true);
        SetPlayerControls(true);
        Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
        running = false;
        enabled = false;
    }

    // ---------------------------------------------------------------- texto

    private void RenderLog(bool cursor)
    {
        if (log == null) return;
        StringBuilder sb = new StringBuilder(logHeader);
        for (int i = 0; i < lines.Count; i++)
        {
            Line l = lines[i];
            sb.Append(Paint(l.color, l.text.Substring(0, Mathf.Min(l.shown, l.text.Length))));
            if (i == cursorLine) sb.Append(cursor ? "_" : " ");
            sb.Append('\n');
        }
        log.text = sb.ToString();
    }

    private static string Dots(string prefix) => new string('.', Mathf.Max(3, 20 - prefix.Length));

    private static string Paint(Color c, string s) => "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">" + s + "</color>";

    private static string T(string pt) => Localization.T(pt);

    private void HideOldText()
    {
        if (yearText != null) yearText.gameObject.SetActive(false);
        if (glitchText != null) glitchText.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- montagem da UI

    private void BuildUI()
    {
        root = NewRect("IntroPrimeiraFoto", transform);
        Stretch(root);
        root.SetAsLastSibling();
        AddImage(root, Color.black);
        Canvas.ForceUpdateCanvases();

        float h = root.rect.height > 1f ? root.rect.height : 450f;
        float side = Mathf.Round(h * 0.6f);

        log = NewText("Registro", root, 20f, Color.white, TextAlignmentOptions.TopLeft);
        Place(log.rectTransform, new Vector2(0f, 10f), new Vector2(560f, 220f));
        log.lineSpacing = 18f;

        photo = NewRect("Foto", root);
        Place(photo, Vector2.zero, new Vector2(side, side));
        photo.gameObject.AddComponent<RectMask2D>();

        image = NewRect("Imagem", photo).gameObject.AddComponent<RawImage>();
        Stretch(image.rectTransform);
        image.raycastTarget = false;

        ghost = NewRect("Ruido", photo).gameObject.AddComponent<RawImage>();
        ghost.raycastTarget = false;
        ghost.enabled = false;

        mask = NewRect("Mascara", photo);
        AddImage(mask, Color.black);

        head = NewRect("Cabecote", photo);
        AddImage(head, Red);

        Frame(photo, new Color(0.45f, 0.45f, 0.45f), 2f);
        photo.gameObject.SetActive(false);

        topLabel = NewText("Topo", root, 13f, Dim, TextAlignmentOptions.Bottom);
        Place(topLabel.rectTransform, new Vector2(0f, side * 0.5f + 22f), new Vector2(600f, 24f));
        topLabel.text = T("PROTÓTIPO") + "   KODAK   ROCHESTER, 1975";
        topLabel.gameObject.SetActive(false);

        bottomLabel = NewText("Base", root, 13f, Dim, TextAlignmentOptions.Top);
        Place(bottomLabel.rectTransform, new Vector2(0f, -side * 0.5f - 22f), new Vector2(600f, 24f));
        bottomLabel.gameObject.SetActive(false);

        noiseLabel = NewText("RuidoLegenda", root, 12f, Red, TextAlignmentOptions.Left);
        Place(noiseLabel.rectTransform, new Vector2(side * 0.5f + 14f + 120f, 0f), new Vector2(240f, 20f));
        noiseLabel.gameObject.SetActive(false);

        recLabel = NewText("Rec", root, 13f, Color.white, TextAlignmentOptions.TopLeft);
        Corner(recLabel.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -18f));
        recLabel.gameObject.SetActive(false);

        timecode = NewText("Timecode", root, 13f, Dim, TextAlignmentOptions.TopRight);
        Corner(timecode.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -18f));
        timecode.gameObject.SetActive(false);

        skipHint = NewText("Pular", root, 10f, Faint, TextAlignmentOptions.BottomRight);
        Corner(skipHint.rectTransform, new Vector2(1f, 0f), new Vector2(-24f, 16f));
        skipHint.text = T("SEGURE ESC PARA PULAR");

        RectTransform f = NewRect("Flash", root);
        Stretch(f);
        flash = AddImage(f, new Color(1f, 1f, 1f, 0f));
        f.gameObject.SetActive(false);

        if (audioSource != null)
        {
            dataSource = gameObject.AddComponent<AudioSource>();
            dataSource.playOnAwake = false;
            dataSource.loop = false;
            dataSource.spatialBlend = 0f;
            dataSource.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
        }
    }

    private void SetReveal(int rows)
    {
        float r = rows / (float)PhotoRes;
        mask.anchorMin = Vector2.zero;
        mask.anchorMax = new Vector2(1f, 1f - r);
        mask.offsetMin = mask.offsetMax = Vector2.zero;

        head.gameObject.SetActive(rows < PhotoRes);
        head.anchorMin = new Vector2(0f, 1f - r);
        head.anchorMax = new Vector2(1f, 1f - r);
        head.sizeDelta = new Vector2(0f, 2f);
        head.anchoredPosition = Vector2.zero;
    }

    private RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = gameObject.layer;
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        return r;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform r, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    private static void Corner(RectTransform r, Vector2 corner, Vector2 offset)
    {
        r.anchorMin = r.anchorMax = r.pivot = corner;
        r.anchoredPosition = offset;
        r.sizeDelta = new Vector2(320f, 24f);
    }

    private static Image AddImage(RectTransform r, Color c)
    {
        Image img = r.gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    private void Frame(RectTransform parent, Color c, float w)
    {
        Vector2[][] edges =
        {
            new[] { new Vector2(0f, 1f), new Vector2(1f, 1f) },
            new[] { new Vector2(0f, 0f), new Vector2(1f, 0f) },
            new[] { new Vector2(0f, 0f), new Vector2(0f, 1f) },
            new[] { new Vector2(1f, 0f), new Vector2(1f, 1f) },
        };
        for (int i = 0; i < 4; i++)
        {
            RectTransform e = NewRect("Borda", parent);
            e.anchorMin = edges[i][0];
            e.anchorMax = edges[i][1];
            e.sizeDelta = i < 2 ? new Vector2(2f * w, w) : new Vector2(w, 2f * w);
            e.anchoredPosition = Vector2.zero;
            AddImage(e, c);
        }
    }

    private TextMeshProUGUI NewText(string name, Transform parent, float size, Color color, TextAlignmentOptions align)
    {
        TextMeshProUGUI t = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.richText = true;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.characterSpacing = 4f;
        t.text = string.Empty;
        return t;
    }

    // Põe a silhueta na foto, com 1 texel = 1 pixel da foto.
    private void PlaceGhost()
    {
        int h, w, col, feetRow;
        if (TryFindGhostSpot(out float u, out int sRow, out int sh))
        {
            // alguém em pé no chão, ao fundo
            h = sh;
            w = Mathf.Max(5, Mathf.CeilToInt(h * 0.34f));
            col = Mathf.Clamp(Mathf.RoundToInt(u * PhotoRes - w * 0.5f), 0, PhotoRes - w);
            feetRow = Mathf.Clamp(sRow, 0, PhotoRes - h);
        }
        else
        {
            // sem espaço na frente (parede perto): alguém bem do seu lado, cortado pela borda
            h = GhostFallbackHeight;
            w = Mathf.CeilToInt(h * 0.34f);
            col = PhotoRes - Mathf.RoundToInt(w * 0.58f);
            feetRow = GhostFallbackFeet;
        }

        if (ghostTex != null) Destroy(ghostTex);
        ghostTex = BuildGhost(w, h);
        RectTransform r = ghost.rectTransform;
        r.anchorMin = new Vector2(col / (float)PhotoRes, feetRow / (float)PhotoRes);
        r.anchorMax = new Vector2((col + w) / (float)PhotoRes, (feetRow + h) / (float)PhotoRes);
        r.offsetMin = r.offsetMax = Vector2.zero;
        ghost.texture = ghostTex;
        ghost.enabled = true;

        ghostTopLine = Mathf.Max(1, PhotoRes - (feetRow + h));
        float side = photo.sizeDelta.y;
        Vector2 p = noiseLabel.rectTransform.anchoredPosition;
        noiseLabel.rectTransform.anchoredPosition = new Vector2(p.x, ((feetRow + h) / (float)PhotoRes - 0.5f) * side - 4f);
    }

    // Procura, no recorte quadrado da foto, um ponto de chão livre onde alguém poderia estar em pé.
    private bool TryFindGhostSpot(out float u, out int feetRow, out int height)
    {
        u = 0f;
        feetRow = height = 0;
        if (captureCam == null) return false;

        const int mask = Physics.DefaultRaycastLayers;
        const QueryTriggerInteraction triggers = QueryTriggerInteraction.Ignore;
        float cropW = 1f / camAspect;
        float x0 = (1f - cropW) * 0.5f;
        float[] columns = { 0.8f, 0.2f, 0.7f, 0.3f, 0.88f, 0.12f, 0.6f, 0.4f };
        float[] rows = { 0.42f, 0.32f, 0.22f, 0.12f, 0.05f };
        float best = -1f;

        foreach (float c in columns)
        foreach (float v in rows)
        {
            // raio da câmera até o chão (normal para cima) a uma distância de "pessoa ao fundo"
            Ray ray = captureCam.ViewportPointToRay(new Vector3(x0 + c * cropW, v, 0f));
            if (!Physics.Raycast(ray, out RaycastHit floor, 15f, mask, triggers)) continue;
            if (floor.normal.y < 0.7f || floor.distance < 2.2f || floor.distance > 10f) continue;

            Vector3 feet = floor.point;
            Vector3 top = feet + Vector3.up * GhostWorldHeight;
            if (Physics.CheckCapsule(feet + Vector3.up * 0.4f, feet + Vector3.up * (GhostWorldHeight - 0.25f), 0.22f, mask, triggers)) continue;
            if (Physics.Linecast(ray.origin, feet + Vector3.up * 1.2f, mask, triggers)) continue;

            Vector3 vf = captureCam.WorldToViewportPoint(feet);
            Vector3 vt = captureCam.WorldToViewportPoint(top);
            if (vf.z <= 0f) continue;
            float pu = (vf.x - x0) / cropW;
            if (pu < 0.08f || pu > 0.92f || vf.y < 0.02f || vt.y > 0.97f) continue;
            int h = Mathf.RoundToInt((vt.y - vf.y) * PhotoRes);
            if (h < 22 || h > 80) continue;

            float score = Mathf.Abs(pu - 0.5f) + (h <= 55 ? 0.5f : 0f);
            if (score <= best) continue;
            best = score;
            u = pu;
            feetRow = Mathf.RoundToInt(vf.y * PhotoRes);
            height = h;
        }
        return best >= 0f;
    }

    private static Texture2D BuildGhost(int width, int height)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "IntroRuido",
        };
        Color32[] px = new Color32[width * height];
        System.Random rng = new System.Random(8);
        float s = height / 46f;
        float cx = width * 0.5f;

        for (int y = 0; y < height; y++)
        {
            float fy = (y + 0.5f) / height;
            float halfW;
            float gap = 0f;
            if (fy > 0.855f)
            {
                float hy = (fy - 0.93f) / 0.075f;
                halfW = 3.4f * Mathf.Sqrt(Mathf.Max(0f, 1f - hy * hy));
            }
            else if (fy > 0.81f) halfW = 1.6f;
            else if (fy > 0.47f)
            {
                halfW = Mathf.Lerp(5.2f, 7.2f, (fy - 0.47f) / 0.29f);
                if (fy > 0.76f) halfW = 7.2f - (fy - 0.76f) / 0.05f * 2.4f;
            }
            else
            {
                halfW = Mathf.Lerp(3.8f, 5.2f, fy / 0.47f);
                if (fy < 0.43f) gap = 0.9f;
            }
            halfW = Mathf.Max(0.6f, halfW * s);
            gap = gap > 0f ? Mathf.Max(0.5f, gap * s) : 0f;

            for (int x = 0; x < width; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - cx);
                if (dx > halfW || dx < gap) continue;
                float edge = Mathf.Min(halfW - dx, gap > 0f ? dx - gap : 99f);
                int a = edge < 1f ? 120 + rng.Next(0, 90) : 215 + rng.Next(0, 35);
                byte v = (byte)rng.Next(4, 18);
                px[y * width + x] = new Color32(v, v, v, (byte)a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }

    // ---------------------------------------------------------------- câmera da foto

    private void SetupCapture()
    {
        sourceCam = FindWorldCamera();
        if (sourceCam == null) return;

        camAspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;

        GameObject go = new GameObject("IntroCameraDaFoto");
        go.transform.SetParent(sourceCam.transform, false);
        captureCam = go.AddComponent<Camera>();
        captureCam.CopyFrom(sourceCam);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        go.tag = "Untagged";
        captureCam.depth = sourceCam.depth - 1f;

        UniversalAdditionalCameraData src = sourceCam.GetUniversalAdditionalCameraData();
        UniversalAdditionalCameraData dst = captureCam.GetUniversalAdditionalCameraData();
        dst.renderType = CameraRenderType.Base;
        dst.renderPostProcessing = true;
        dst.antialiasing = AntialiasingMode.None;
        if (src != null) dst.volumeLayerMask = src.volumeLayerMask;

        SetResolution(PhotoRes);

        GameObject vol = new GameObject("IntroFotoVolume");
        fx = vol.AddComponent<Volume>();
        fx.isGlobal = true;
        fx.priority = 200f;
        VolumeProfile p = ScriptableObject.CreateInstance<VolumeProfile>();
        fx.profile = p;
        fxColor = p.Add<ColorAdjustments>(true);
        fxColor.saturation.Override(-100f);
        fxColor.contrast.Override(35f);
        fxGrain = p.Add<FilmGrain>(true);
        fxGrain.type.Override(FilmGrainLookup.Medium4);
        fxGrain.intensity.Override(0.8f);
    }

    private static Camera FindWorldCamera()
    {
        Camera best = null;
        foreach (Camera c in Camera.allCameras)
        {
            if (c.targetTexture != null || !c.CompareTag("MainCamera")) continue;
            if (c.clearFlags == CameraClearFlags.Nothing || c.clearFlags == CameraClearFlags.Depth) continue;
            if (best == null || c.depth > best.depth) best = c;
        }
        return best != null ? best : Camera.main;
    }

    private void SetResolution(int height)
    {
        if (captureCam == null) return;
        int width = Mathf.Max(1, Mathf.RoundToInt(height * camAspect));
        RenderTexture next = new RenderTexture(width, height, 24)
        {
            filterMode = FilterMode.Point,
            antiAliasing = 1,
            name = "IntroFoto" + height,
        };
        next.Create();
        captureCam.targetTexture = next;
        if (rt != null)
        {
            rt.Release();
            Destroy(rt);
        }
        rt = next;
        if (image != null) image.texture = rt;
        UpdateUv();
    }

    private void UpdateUv()
    {
        if (image == null || photo == null) return;
        Vector2 size = photo.sizeDelta;
        float display = size.x / Mathf.Max(1f, size.y);
        float w = Mathf.Min(1f, display / camAspect);
        image.uvRect = new Rect((1f - w) * 0.5f, 0f, w, 1f);
    }

    private void Cleanup()
    {
        if (captureCam != null)
        {
            captureCam.targetTexture = null;
            Destroy(captureCam.gameObject);
            captureCam = null;
        }
        if (rt != null)
        {
            rt.Release();
            Destroy(rt);
            rt = null;
        }
        if (fx != null)
        {
            if (fx.profile != null) Destroy(fx.profile);
            Destroy(fx.gameObject);
            fx = null;
        }
        if (ghostTex != null)
        {
            Destroy(ghostTex);
            ghostTex = null;
        }
        if (root != null)
        {
            Destroy(root.gameObject);
            root = null;
        }
        if (dataSource != null) dataSource.Stop();
    }

    // ---------------------------------------------------------------- som (gerado em código)

    private void Play(AudioClip clip, float volume)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip, volume * sfxVolume);
    }

    private AudioClip StepClick()
    {
        return art != null && art.tapeClick != null ? art.tapeClick : Tick();
    }

    private const int Rate = 44100;
    private static AudioClip tick, hiss, clack, hum, whoosh;

    private static AudioClip Make(string name, float seconds, System.Func<float, System.Random, float> f)
    {
        int n = Mathf.Max(1, (int)(Rate * seconds));
        float[] d = new float[n];
        System.Random rng = new System.Random(name.Length * 7919);
        for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f(i / (float)Rate, rng), -1f, 1f);
        AudioClip clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    private static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

    // Tecla de terminal: estalo curto.
    private static AudioClip Tick()
    {
        if (tick == null)
            tick = Make("IntroTick", 0.03f, (t, r) =>
                (Noise(r) * 0.55f + Mathf.Sin(2f * Mathf.PI * 2700f * t) * 0.45f) * Mathf.Exp(-t * 240f) * 0.8f);
        return tick;
    }

    // Fita sendo apagada: chiado com estalos.
    private static AudioClip Hiss()
    {
        if (hiss == null)
        {
            float lp = 0f;
            hiss = Make("IntroHiss", 1.4f, (t, r) =>
            {
                float k = t / 1.4f;
                lp += (Noise(r) - lp) * Mathf.Lerp(0.6f, 0.15f, k);
                float crackle = r.NextDouble() < 0.0015 ? Noise(r) * 0.9f : 0f;
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.5f)), 0.7f);
                return (lp * 0.55f + crackle) * env;
            });
        }
        return hiss;
    }

    // Obturador / tecla mecânica pesada.
    private static AudioClip Clack()
    {
        if (clack == null)
            clack = Make("IntroClack", 0.4f, (t, r) =>
            {
                float a = Mathf.Sin(2f * Mathf.PI * 85f * t) * Mathf.Exp(-t * 35f) * 0.8f + Noise(r) * Mathf.Exp(-t * 110f) * 0.7f;
                float t2 = t - 0.075f;
                float b = t2 > 0f ? Mathf.Sin(2f * Mathf.PI * 140f * t2) * Mathf.Exp(-t2 * 45f) * 0.5f + Noise(r) * Mathf.Exp(-t2 * 160f) * 0.5f : 0f;
                return a + b;
            });
        return clack;
    }

    // Motor do gravador ligando.
    private static AudioClip Hum()
    {
        if (hum == null)
        {
            float phase = 0f;
            hum = Make("IntroHum", 1.6f, (t, r) =>
            {
                float k = t / 1.6f;
                float f = Mathf.Lerp(38f, 110f, 1f - Mathf.Pow(1f - Mathf.Min(1f, k * 1.6f), 3f));
                phase += 2f * Mathf.PI * f / Rate;
                float env = Mathf.Min(1f, k * 6f) * (1f - Mathf.Pow(k, 3f));
                return (Mathf.Sin(phase) + 0.45f * Mathf.Sin(2f * phase) + 0.2f * Mathf.Sign(Mathf.Sin(3f * phase))) * env * 0.35f;
            });
        }
        return hum;
    }

    // Dados saindo da fita: um tom por linha da foto.
    private static AudioClip Data(float seconds)
    {
        float line = seconds / PhotoRes;
        float[] tones = { 620f, 930f, 1240f, 1860f, 2480f };
        int lastLine = -1;
        float freq = tones[0];
        float phase = 0f;
        return Make("IntroData", seconds, (t, r) =>
        {
            int l = (int)(t / line);
            if (l != lastLine)
            {
                lastLine = l;
                freq = tones[r.Next(tones.Length)];
            }
            float inLine = t - l * line;
            if (inLine > line * 0.82f) return 0f;
            phase += 2f * Mathf.PI * freq / Rate;
            float env = Mathf.Min(1f, t * 20f) * Mathf.Min(1f, (seconds - t) * 20f);
            return (Mathf.Sign(Mathf.Sin(phase)) * 0.22f + Noise(r) * 0.05f) * env;
        });
    }

    private static AudioClip Whoosh()
    {
        if (whoosh == null)
        {
            float lp = 0f, lp2 = 0f;
            whoosh = Make("IntroWhoosh", 0.9f, (t, r) =>
            {
                float k = t / 0.9f;
                float cutoff = Mathf.Lerp(0.02f, 0.35f, Mathf.Sin(k * Mathf.PI * 0.5f));
                lp += (Noise(r) - lp) * cutoff;
                lp2 += (lp - lp2) * cutoff;
                return lp2 * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.6f)), 2f) * 1.4f;
            });
        }
        return whoosh;
    }

    // ---------------------------------------------------------------- jogador

    private void SetPlayerControls(bool state)
    {
        if (playerControls == null) return;
        foreach (Behaviour control in playerControls)
            if (control != null) control.enabled = state;
    }
}
