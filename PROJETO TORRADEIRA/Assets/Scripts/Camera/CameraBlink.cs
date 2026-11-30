using UnityEngine;
using UnityEngine.UI;
using System.Collections;

// Transicao do visor, em pixel art:
// ABRIR: a camera (vista por tras, nas maos) sobe da parte de baixo ate o rosto e o visor
//        preto cobre a tela; entao o diafragma abre e fica nos cantos como borda da lente.
// FECHAR: o diafragma fecha devagar ate as laminas se encontrarem no centro (preto);
//         depois a camera desce e o mundo volta (PlayReveal).
// O zoom fecha um pouco as laminas (no lugar das faixas pretas).
public class CameraBlink : MonoBehaviour
{
    [Header("Bordas (legado, ficam escondidas)")]
    [SerializeField] private Image top;
    [SerializeField] private Image bottom;

    [Header("HUD")]
    [SerializeField] private CanvasGroup hudGroup;

    [Header("Fade da Tela")]
    [SerializeField] private Image screenFade;

    [Header("Duracao (legado)")]
    [SerializeField] private float openDuration = 0.45f;
    [SerializeField] private float closeDuration = 0.35f;
    [SerializeField] private float fadeInDuration = 0.45f;

    [Header("Camera ate o rosto")]
    [SerializeField] private float raiseTime = 0.2f;
    [SerializeField] private float lowerTime = 0.18f;

    [Header("Diafragma")]
    [SerializeField] private float irisOpenTime = 0.3f;
    [SerializeField] private float irisCloseTime = 0.28f;
    [Tooltip("Abertura com o visor aberto (1 = laminas fora da tela). As laminas ficam nos cantos como borda da lente.")]
    [SerializeField, Range(0.5f, 1f)] private float restAperture = 0.84f;
    [Tooltip("Abertura no zoom maximo (substitui as faixas pretas).")]
    [SerializeField, Range(0.3f, 1f)] private float zoomAperture = 0.62f;
    [SerializeField, Range(3, 12)] private int blades = 6;
    [Tooltip("Quanto as laminas giram (radianos) durante o movimento.")]
    [SerializeField] private float bladeTurn = 0.7f;

    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private static readonly int RotationId = Shader.PropertyToID("_Rotation");
    private static readonly int AspectId = Shader.PropertyToID("_Aspect");
    private static readonly int BladesId = Shader.PropertyToID("_Blades");

    // Desenho da camera (pixels) e o retangulo do visor dentro dele.
    private const int CamW = 96, CamH = 64;
    private static readonly RectInt Eyepiece = new RectInt(40, 30, 16, 12);

    private Image iris;
    private Material irisMaterial;
    private Image held;
    private Coroutine animationCoroutine;

    private bool lensResting;

    // Fechamento por superaquecimento: laminas travando, vermelho, camera caindo das maos.
    private bool overheatClose;

    public void PrepareOverheat()
    {
        overheatClose = true;
    }
    private float zoom;
    private float restRadius;
    private float restRotation;

    private void Awake()
    {
        Setup();
        ResetBlink();
    }

    public Coroutine Play()
    {
        StopAnimation();
        animationCoroutine = StartCoroutine(AnimateOpen());
        return animationCoroutine;
    }

    public Coroutine PlayClose()
    {
        StopAnimation();
        animationCoroutine = StartCoroutine(AnimateClose());
        return animationCoroutine;
    }

    public Coroutine PlayReveal()
    {
        StopAnimation();
        animationCoroutine = StartCoroutine(AnimateReveal());
        return animationCoroutine;
    }

    // ---------- Abrir ----------

    private IEnumerator AnimateOpen()
    {
        SetScreenFade(0f);
        lensResting = false;
        SetHUDAlpha(0f);
        SetHUDScale(1.04f);

        // 1) Camera sobe ate o rosto: o visor preto cobre a tela.
        yield return RaiseCamera(true, raiseTime);

        // 2) Diafragma abre a partir do preto.
        SetIrisActive(true);
        SetHeldVisible(false);

        float duration = Mathf.Max(0.05f, irisOpenTime);
        float target = TargetRadius();
        SetIris(ClosedRadius(), bladeTurn);

        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            float t = Mathf.Clamp01(time / duration);
            float k = EaseOutQuart(t);
            SetIris(Mathf.Lerp(ClosedRadius(), target, k), bladeTurn * (1f - k));

            float hud = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, t));
            SetHUDAlpha(hud);
            SetHUDScale(Mathf.Lerp(1.04f, 1f, hud));
            yield return null;
        }

        restRadius = target;
        restRotation = 0f;
        lensResting = true;
        SetIris(restRadius, restRotation);
        SetHUDAlpha(1f);
        SetHUDScale(1f);
        animationCoroutine = null;
    }

    // ---------- Fechar ----------

    private IEnumerator AnimateClose()
    {
        // Superaquecimento tem animacao propria (vidro rachando), sem o diafragma.
        if (overheatClose)
        {
            yield return OverheatBreak();
            animationCoroutine = null;
            yield break;
        }

        SetScreenFade(0f);
        SetIrisActive(true);

        float duration = Mathf.Max(0.05f, irisCloseTime);
        float from = lensResting ? restRadius : TargetRadius();
        float fromRotation = lensResting ? restRotation : 0f;
        lensResting = false;

        bool overheat = overheatClose;
        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            float t = Mathf.Clamp01(time / duration);
            // Comeca devagar, acelera e desacelera quando as laminas se encontram.
            float k = EaseInOutCubic(t);
            float rotation = Mathf.Lerp(fromRotation, -bladeTurn, k);

            if (overheat)
            {
                // Mecanismo travando: fecha aos trancos (6 batidas) tremendo, piscando vermelho.
                k = Mathf.Floor(t * 6f + 0.5f) / 6f;
                rotation += Mathf.Sin(time * 70f) * 0.06f;
                if (iris != null)
                    iris.color = Mathf.Repeat(time * 9f, 1f) < 0.5f ? new Color(1f, 0.35f, 0.32f) : Color.white;
            }

            SetIris(Mathf.Lerp(from, ClosedRadius(), k), rotation);

            float hud = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.45f, t));
            SetHUDAlpha(hud);
            SetHUDScale(Mathf.Lerp(0.98f, 1f, hud));
            yield return null;
        }

        // Laminas encostadas: segura o preto um instante.
        SetIris(ClosedRadius(), -bladeTurn);
        SetHUDAlpha(0f);
        SetHUDScale(1f);
        yield return WaitUnscaled(0.03f);

        if (iris != null)
            iris.color = Color.white;

        // Fica preto: quem chamou troca a camera e depois usa PlayReveal (camera desce).
        SetScreenFade(1f);
        SetIrisActive(false);
        animationCoroutine = null;
    }

    // Depois de fechar: a camera desce do rosto e o mundo aparece.
    private IEnumerator AnimateReveal()
    {
        SetIrisActive(false);
        SetHUDAlpha(0f);

        if (EnsureHeld())
        {
            SetScreenFade(0f);
            if (overheatClose)
                yield return DropCamera();
            else
                yield return RaiseCamera(false, lowerTime);
        }
        else
        {
            // Sem a arte da camera: fade simples.
            float duration = Mathf.Max(0.001f, fadeInDuration);
            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                SetScreenFade(1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / duration)));
                yield return null;
            }
        }

        overheatClose = false;

        SetScreenFade(0f);
        SetHeldVisible(false);
        animationCoroutine = null;
    }

    public void ResetBlink()
    {
        StopAnimation();
        lensResting = false;
        zoom = 0f;
        SetIrisActive(false);
        SetHeldVisible(false);
        SetHUDAlpha(0f);
        SetHUDScale(1f);
        SetScreenFade(0f);
    }

    // ---------- Zoom ----------

    public void SetZoom(float value)
    {
        zoom = Mathf.Clamp01(value);
    }

    private void Update()
    {
        if (!lensResting || animationCoroutine != null)
            return;

        float k = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
        restRadius = Mathf.Lerp(restRadius, TargetRadius(), k);
        restRotation = Mathf.Lerp(restRotation, zoom * bladeTurn * 0.35f, k);
        SetIris(restRadius, restRotation);
    }

    private float TargetRadius()
    {
        return FullyOpenRadius() * Mathf.Lerp(restAperture, zoomAperture, zoom);
    }

    // Um pouco abaixo de zero: as laminas se sobrepoem e nao sobra buraco no centro.
    private static float ClosedRadius()
    {
        return -0.03f;
    }

    // ---------- Camera nas maos (pixel art) ----------

    // up = true: de baixo ate cobrir a tela com o visor. up = false: o contrario.
    private IEnumerator RaiseCamera(bool up, float duration)
    {
        if (!EnsureHeld())
            yield break;

        RectTransform host = HostRect();
        Vector2 size = host != null ? host.rect.size : new Vector2(1920f, 1080f);
        RectTransform rect = held.rectTransform;

        // Tamanho "na mao": 60% da largura da tela.
        float baseWidth = size.x * 0.6f;
        rect.sizeDelta = new Vector2(baseWidth, baseWidth * CamH / CamW);
        float unit = baseWidth / CamW; // unidades por pixel do desenho

        // Visor (em unidades, relativo ao centro do desenho).
        Vector2 eyeCenter = new Vector2((Eyepiece.x + Eyepiece.width * 0.5f - CamW * 0.5f) * unit, (Eyepiece.y + Eyepiece.height * 0.5f - CamH * 0.5f) * unit);
        Vector2 eyeSize = new Vector2(Eyepiece.width, Eyepiece.height) * unit;
        float coverScale = Mathf.Max(size.x / eyeSize.x, size.y / eyeSize.y) * 1.08f;

        Vector2 below = new Vector2(0f, -size.y * 0.5f - rect.sizeDelta.y * 0.6f);
        Vector2 inHands = new Vector2(0f, -size.y * 0.18f);

        SetHeldVisible(true);
        duration = Mathf.Max(0.05f, duration);

        for (float time = 0f; time <= duration; time += Time.unscaledDeltaTime)
        {
            float t = Mathf.Clamp01(time / duration);
            float s = up ? t : 1f - t;

            // 0..0.55: sobe ate as maos; 0.55..1: encosta no rosto (cresce ate o visor cobrir tudo).
            float lift = EaseOutCubic(Mathf.Clamp01(s / 0.55f));
            float close = EaseInCubic(Mathf.Clamp01((s - 0.55f) / 0.45f));
            float scale = Mathf.Lerp(1f, coverScale, close);

            Vector2 pos = Vector2.Lerp(below, inHands, lift);
            // Ao crescer, o visor vai para o centro da tela.
            pos = Vector2.Lerp(pos, -eyeCenter * scale, close);

            // Balanco leve enquanto sobe.
            float wobble = Mathf.Sin(s * Mathf.PI) * 3f;
            rect.anchoredPosition = pos;
            rect.localScale = Vector3.one * scale;
            rect.localRotation = Quaternion.Euler(0f, 0f, wobble * (1f - close));

            yield return null;
            if (t >= 1f)
                break;
        }

        if (!up)
            SetHeldVisible(false);
    }

    // Superaquecimento: a camera sai do rosto e escorrega das maos, girando para fora da tela.
    // ---------- Superaquecimento: quebra, queima a mao e cai ----------
    // 1) No visor: o vidro RACHA com um estalo, a imagem treme e "cozinha" (laranja -> escuro).
    // 2) Nas maos: a camera esta quente demais -> as maos tremem, ela fica em brasa,
    //    solta fumaca e faiscas, e a borda da tela esquenta.
    // 3) O jogador LARGA: ela cai com peso, girando, e se ouve ela batendo no chao.
    private AudioSource sfx;
    private static Texture2D crackTex, edgeTex, dotTex;

    private void PlaySfx(string path, float volume)
    {
        AudioClip clip = Resources.Load<AudioClip>(path);
        if (clip == null) return;
        if (sfx == null)
        {
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;
            sfx.ignoreListenerPause = true;
        }
        sfx.PlayOneShot(clip, volume);
    }

    private IEnumerator OverheatBreak()
    {
        SetIrisActive(false);
        RectTransform host = HostRect();
        if (host == null)
        {
            SetScreenFade(1f);
            yield break;
        }

        PlaySfx("Sfx/overheat_crack", 0.9f);
        float calm = FlashSettings.Enabled ? 1f : 0.5f;
        RawImage warm = Overlay(host, "VisorQuente", null, new Color(1f, 0.5f, 0.2f, 0f));
        RawImage crack = Overlay(host, "VisorRachado", CrackTexture(), Color.white);

        const float duration = 0.7f;
        float next = 0f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = t / duration;
            if (t >= next)
            {
                // Tranco forte no impacto que vai diminuindo (em degraus de pixel).
                next = t + 0.03f;
                float s = (1f - k) * 18f * calm;
                Vector2 j = new Vector2(Mathf.Round(Random.Range(-s, s) / 3f) * 3f, Mathf.Round(Random.Range(-s, s) / 3f) * 3f);
                crack.rectTransform.anchoredPosition = j;
                warm.rectTransform.anchoredPosition = j;
            }
            // Imagem cozinhando: esquenta em laranja e vai escurecendo.
            warm.color = new Color(Mathf.Lerp(1f, 0.3f, k), Mathf.Lerp(0.5f, 0.06f, k), Mathf.Lerp(0.2f, 0.02f, k), Mathf.Lerp(0.2f, 0.97f, k * k));
            SetHUDAlpha(1f - k * 2f);
            yield return null;
        }

        SetHUDAlpha(0f);
        SetScreenFade(1f);
        Destroy(crack.gameObject);
        Destroy(warm.gameObject);
    }

    private class Particle
    {
        public RectTransform rect;
        public RawImage img;
        public Vector2 vel;
        public float life, age;
        public bool spark;
    }

    // Mais "camera na mao" do que desenho animado: sem giro, sem pulinho, sem faiscas.
    // A mao da um solavanco de dor, segura um instante tremendo de leve e solta;
    // a camera escorrega para baixo com peso, inclinando pouco, borrada pela velocidade.
    private IEnumerator DropCamera()
    {
        yield return RaiseCamera(false, 0.16f);

        RectTransform rect = held.rectTransform;
        RectTransform host = HostRect();
        float height = host != null ? host.rect.height : 1080f;
        SetHeldVisible(true);

        float calm = FlashSettings.Enabled ? 1f : 0.5f;
        Vector2 start = new Vector2(0f, -height * 0.18f);
        RawImage heat = host != null ? Overlay(host, "CalorNaTela", EdgeTexture(), new Color(1f, 0.35f, 0.1f, 0f)) : null;
        if (heat != null) heat.rectTransform.SetSiblingIndex(held.rectTransform.GetSiblingIndex());
        PlaySfx("Sfx/overheat_sizzle", 0.7f);

        // 1) Solavanco de dor (mao recua para baixo e volta) e tremor pequeno segurando.
        const float hold = 0.45f;
        float next = 0f;
        Vector2 jitter = Vector2.zero;
        for (float t = 0f; t < hold; t += Time.unscaledDeltaTime)
        {
            float k = t / hold;
            float jolt = t < 0.12f ? Mathf.Sin(t / 0.12f * Mathf.PI) * height * 0.035f : 0f;
            if (t >= next)
            {
                next = t + 0.04f;
                float a = Mathf.Lerp(2f, 5f, k) * calm;
                jitter = new Vector2(Random.Range(-a, a), Random.Range(-a, a) * 0.5f);
            }
            rect.anchoredPosition = start + jitter + Vector2.down * jolt;
            rect.localRotation = Quaternion.Euler(0f, 0f, jitter.x * 0.25f);
            held.color = Color.Lerp(Color.white, new Color(1f, 0.72f, 0.62f), k);
            if (heat != null) heat.color = new Color(1f, 0.35f, 0.1f, 0.35f * k);
            yield return null;
        }

        // 2) Solta: escorrega para baixo com peso, inclinando um pouco para o lado.
        float side = Random.value < 0.5f ? -1f : 1f;
        Vector2 pos = rect.anchoredPosition;
        Vector2 vel = new Vector2(side * height * 0.06f, -height * 0.25f);
        float gravity = height * 5.5f;
        float fall = 0f;
        while (pos.y > -height * 0.5f - rect.sizeDelta.y * 0.6f && fall < 1f)
        {
            float dt = Time.unscaledDeltaTime;
            fall += dt;
            vel.y -= gravity * dt;
            pos += vel * dt;
            rect.anchoredPosition = pos;
            rect.localRotation = Quaternion.Euler(0f, 0f, side * Mathf.Lerp(0f, 14f, Mathf.Clamp01(fall / 0.3f)));
            // Borrado de movimento: estica um pouco na vertical conforme ganha velocidade.
            float stretch = Mathf.Clamp(-vel.y / height * 0.12f, 0f, 0.25f);
            rect.localScale = new Vector3(1f - stretch * 0.3f, 1f + stretch, 1f);
            if (heat != null) heat.color = new Color(1f, 0.35f, 0.1f, 0.35f);
            yield return null;
        }
        SetHeldVisible(false);
        held.color = Color.white;
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one;

        // 3) Bate no chao (fora da tela) e o calor da mao some devagar.
        bool hit = false;
        for (float t = 0f; t < 1.2f; t += Time.unscaledDeltaTime)
        {
            if (!hit && t >= 0.08f) { hit = true; PlaySfx("Sfx/camera_drop", 0.85f); }
            if (heat != null) heat.color = new Color(1f, 0.35f, 0.1f, 0.35f * (1f - t / 1.2f));
            yield return null;
        }
        if (heat != null) Destroy(heat.gameObject);
    }

    private Particle Spawn(RectTransform host, RectTransform cam, bool spark)
    {
        GameObject go = new GameObject(spark ? "Faisca" : "Fumaca", typeof(RectTransform), typeof(RawImage));
        go.layer = cam.gameObject.layer;
        go.transform.SetParent(host != null ? host : cam.parent, false);
        RawImage img = go.GetComponent<RawImage>();
        img.texture = DotTexture();
        img.raycastTarget = false;
        RectTransform r = img.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        float w = cam.sizeDelta.x * cam.localScale.x;
        // Sai da parte de cima da camera (onde ficam os circuitos).
        r.anchoredPosition = cam.anchoredPosition + new Vector2(Random.Range(-w * 0.35f, w * 0.35f), cam.sizeDelta.y * 0.25f);
        Particle p = new Particle { rect = r, img = img, spark = spark, age = 0f };
        if (spark)
        {
            float size = Mathf.Round(Random.Range(4f, 8f));
            r.sizeDelta = new Vector2(size, size);
            img.color = new Color(1f, Random.Range(0.55f, 0.85f), 0.2f, 1f);
            p.vel = new Vector2(Random.Range(-320f, 320f), Random.Range(180f, 420f));
            p.life = Random.Range(0.25f, 0.5f);
        }
        else
        {
            float size = Mathf.Round(Random.Range(14f, 26f));
            r.sizeDelta = new Vector2(size, size);
            float g = Random.Range(0.25f, 0.45f);
            img.color = new Color(g, g, g, 0.55f);
            p.vel = new Vector2(Random.Range(-35f, 35f), Random.Range(110f, 190f));
            p.life = Random.Range(0.7f, 1.1f);
        }
        r.SetAsLastSibling();
        return p;
    }

    private static void StepFx(System.Collections.Generic.List<Particle> fx, float dt, float height)
    {
        for (int i = fx.Count - 1; i >= 0; i--)
        {
            Particle p = fx[i];
            p.age += dt;
            if (p.rect == null || p.age >= p.life)
            {
                if (p.rect != null) Destroy(p.rect.gameObject);
                fx.RemoveAt(i);
                continue;
            }
            float k = p.age / p.life;
            if (p.spark) p.vel.y -= height * 1.6f * dt;     // faisca cai
            else p.vel *= 1f - dt * 0.8f;                   // fumaca desacelera
            p.rect.anchoredPosition += p.vel * dt;
            Color c = p.img.color;
            c.a = p.spark ? 1f - k : 0.55f * (1f - k);
            p.img.color = c;
            if (!p.spark) p.rect.sizeDelta += Vector2.one * 30f * dt; // fumaca abre
        }
    }

    private RawImage Overlay(RectTransform host, string name, Texture tex, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.layer = host.gameObject.layer;
        go.transform.SetParent(host, false);
        RawImage img = go.GetComponent<RawImage>();
        img.texture = tex;
        img.color = color;
        img.raycastTarget = false;
        RectTransform r = img.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        r.SetAsLastSibling();
        return img;
    }

    // Rachaduras do vidro do visor: linhas tortas saindo de um ponto de impacto (pixel art).
    private static Texture2D CrackTexture()
    {
        if (crackTex != null) return crackTex;
        const int w = 320, h = 180;
        Color32[] px = new Color32[w * h];
        var r = new System.Random(7);
        int cx = w / 2 + r.Next(-40, 40), cy = h / 2 + r.Next(-20, 25);

        void Plot(int x, int y, byte a)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            int i = y * w + x;
            if (px[i].a < a) px[i] = new Color32(235, 240, 245, a);
        }
        void Shadow(int x, int y)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            int i = y * w + x;
            if (px[i].a == 0) px[i] = new Color32(0, 0, 0, 140);
        }
        void Crack(float x, float y, float ang, int len, int depth)
        {
            for (int s = 0; s < len; s++)
            {
                ang += (float)(r.NextDouble() - 0.5) * 0.5f;
                x += Mathf.Cos(ang) * 1.5f;
                y += Mathf.Sin(ang) * 1.5f;
                Plot((int)x, (int)y, 255);
                Shadow((int)x + 1, (int)y - 1);
                if (depth < 2 && r.NextDouble() < 0.025)
                    Crack(x, y, ang + (r.NextDouble() < 0.5 ? -1f : 1f) * (0.5f + (float)r.NextDouble()), len / 3, depth + 1);
            }
        }

        // Ponto de impacto: miolo estilhacado.
        for (int i = 0; i < 40; i++)
            Plot(cx + r.Next(-4, 5), cy + r.Next(-3, 4), 220);
        int arms = 9;
        for (int i = 0; i < arms; i++)
        {
            float ang = i * Mathf.PI * 2f / arms + (float)(r.NextDouble() - 0.5) * 0.5f;
            Crack(cx, cy, ang, r.Next(50, 130), 0);
        }
        // Aneis quebrados em volta do impacto.
        for (int ring = 0; ring < 2; ring++)
        {
            float rad = 14f + ring * 16f;
            for (float a = 0f; a < Mathf.PI * 2f; a += 0.02f)
            {
                if (Mathf.Sin(a * 5f + ring * 2f) < 0.2f) continue;
                float rr = rad + (float)(r.NextDouble() - 0.5) * 3f;
                Plot(cx + (int)(Mathf.Cos(a) * rr), cy + (int)(Mathf.Sin(a) * rr * 0.8f), 200);
            }
        }

        crackTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "VisorRachado" };
        crackTex.SetPixels32(px);
        crackTex.Apply(false, true);
        return crackTex;
    }

    // Borda da tela esquentando (calor na mao).
    private static Texture2D EdgeTexture()
    {
        if (edgeTex != null) return edgeTex;
        const int s = 64;
        edgeTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = Mathf.Abs(x / (s - 1f) - 0.5f) * 2f, v = Mathf.Abs(y / (s - 1f) - 0.5f) * 2f;
                // Mais forte embaixo (onde estao as maos).
                float d = Mathf.Max(Mathf.Pow(u, 6f), Mathf.Pow(v, 5f)) + (y < s / 3 ? (1f - y / (s / 3f)) * 0.6f : 0f);
                edgeTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(d)));
            }
        edgeTex.Apply(false, true);
        return edgeTex;
    }

    private static Texture2D DotTexture()
    {
        if (dotTex != null) return dotTex;
        dotTex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        dotTex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        dotTex.Apply();
        return dotTex;
    }

    private bool EnsureHeld()
    {
        if (held != null)
            return true;

        RectTransform parent = HostRect();
        if (parent == null)
            return false;

        GameObject go = new GameObject("CameraInHands", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);

        held = go.GetComponent<Image>();
        held.sprite = BuildCameraSprite();
        held.raycastTarget = false;
        held.preserveAspect = true;

        RectTransform rect = held.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);

        go.SetActive(false);
        return true;
    }

    private void SetHeldVisible(bool visible)
    {
        if (held == null)
            return;

        if (held.gameObject.activeSelf != visible)
            held.gameObject.SetActive(visible);

        if (visible)
            held.rectTransform.SetAsLastSibling();
    }

    // Camera de 1975 vista por tras (lado do fotografo), segurada pelas duas maos.
    private static Sprite BuildCameraSprite()
    {
        var tex = new Texture2D(CamW, CamH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "CameraInHands" };
        var px = new Color32[CamW * CamH];

        Color32 clear = new Color32(0, 0, 0, 0);
        Color32 outline = new Color32(8, 8, 9, 255);
        Color32 leather = new Color32(28, 28, 30, 255);
        Color32 leatherDot = new Color32(40, 40, 42, 255);
        Color32 chrome = new Color32(150, 152, 154, 255);
        Color32 chromeLight = new Color32(205, 207, 208, 255);
        Color32 chromeDark = new Color32(96, 98, 100, 255);
        Color32 glass = new Color32(5, 5, 6, 255);
        Color32 rubber = new Color32(16, 16, 17, 255);
        Color32 skin = new Color32(168, 150, 136, 255);
        Color32 skinDark = new Color32(122, 106, 96, 255);
        Color32 sleeve = new Color32(54, 52, 46, 255);

        for (int i = 0; i < px.Length; i++)
            px[i] = clear;

        // Corpo com couro texturizado.
        Fill(px, 6, 8, 89, 46, outline);
        for (int y = 9; y < 46; y++)
            for (int x = 7; x < 89; x++)
                Put(px, x, y, ((x * 3 + y * 5) % 7 == 0) ? leatherDot : leather);

        // Tampa superior cromada com brilho.
        Fill(px, 10, 46, 85, 55, outline);
        Fill(px, 11, 47, 84, 54, chrome);
        Fill(px, 11, 53, 84, 53, chromeLight);
        Fill(px, 11, 47, 84, 47, chromeDark);

        // Botao de rebobinar (esq.), disparador e alavanca (dir.).
        Fill(px, 16, 55, 26, 59, outline);
        Fill(px, 17, 56, 25, 58, chromeDark);
        Fill(px, 18, 58, 24, 58, chromeLight);
        Fill(px, 68, 55, 74, 58, outline);
        Fill(px, 69, 56, 73, 57, chromeLight);
        Fill(px, 77, 55, 86, 56, chromeDark);

        // Visor: ocular de borracha com vidro preto.
        Fill(px, Eyepiece.x - 3, Eyepiece.y - 3, Eyepiece.x + Eyepiece.width + 2, Eyepiece.y + Eyepiece.height + 2, outline);
        Fill(px, Eyepiece.x - 2, Eyepiece.y - 2, Eyepiece.x + Eyepiece.width + 1, Eyepiece.y + Eyepiece.height + 1, rubber);
        Fill(px, Eyepiece.x, Eyepiece.y, Eyepiece.x + Eyepiece.width - 1, Eyepiece.y + Eyepiece.height - 1, glass);

        // Contador de fotos e tampa traseira.
        Fill(px, 70, 36, 78, 41, outline);
        Fill(px, 71, 37, 77, 40, chromeDark);
        Fill(px, 72, 38, 73, 39, chromeLight);
        Fill(px, 12, 12, 83, 12, chromeDark);

        // Mao esquerda segurando a lateral.
        Fill(px, 0, 4, 12, 40, outline);
        Fill(px, 1, 5, 11, 39, skin);
        for (int y = 14; y <= 34; y += 6)
            Fill(px, 7, y, 11, y, skinDark);
        Fill(px, 0, 0, 10, 6, sleeve);

        // Mao direita com o indicador no disparador.
        Fill(px, 84, 4, 95, 40, outline);
        Fill(px, 85, 5, 94, 39, skin);
        for (int y = 14; y <= 34; y += 6)
            Fill(px, 85, y, 88, y, skinDark);
        Fill(px, 70, 58, 80, 62, outline);
        Fill(px, 71, 59, 80, 61, skin);
        Fill(px, 80, 40, 86, 61, outline);
        Fill(px, 81, 41, 85, 60, skin);
        Fill(px, 86, 0, 95, 6, sleeve);

        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, CamW, CamH), new Vector2(0.5f, 0.5f), 100f);
    }

    private static void Put(Color32[] px, int x, int y, Color32 c)
    {
        if (x >= 0 && y >= 0 && x < CamW && y < CamH)
            px[y * CamW + x] = c;
    }

    private static void Fill(Color32[] px, int x0, int y0, int x1, int y1, Color32 c)
    {
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                Put(px, x, y, c);
    }

    // ---------- Diafragma ----------

    private void CreateIris()
    {
        RectTransform parent = HostRect();
        if (parent == null)
            return;

        Shader shader = Resources.Load<Shader>("ApertureIris");
        if (shader == null)
        {
            Debug.LogWarning("CameraBlink: shader ApertureIris nao encontrado em Resources.");
            return;
        }

        GameObject go = new GameObject("ApertureIris", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);

        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        irisMaterial = new Material(shader) { name = "ApertureIris (instancia)" };
        irisMaterial.SetFloat(BladesId, blades);

        iris = go.GetComponent<Image>();
        iris.material = irisMaterial;
        iris.color = Color.white;
        iris.raycastTarget = false;

        go.SetActive(false);
    }

    private RectTransform HostRect()
    {
        if (top != null)
            return top.rectTransform.parent as RectTransform;
        if (screenFade != null)
            return screenFade.rectTransform.parent as RectTransform;
        return hudGroup != null ? hudGroup.transform.parent as RectTransform : null;
    }

    private float Aspect()
    {
        RectTransform host = HostRect();
        if (host != null && host.rect.height > 1f)
            return host.rect.width / host.rect.height;
        return Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
    }

    private float FullyOpenRadius()
    {
        float aspect = Aspect();
        return Mathf.Sqrt(aspect * aspect + 1f) * 1.08f;
    }

    private void SetIris(float radius, float rotation)
    {
        if (irisMaterial == null)
            return;

        irisMaterial.SetFloat(RadiusId, radius);
        irisMaterial.SetFloat(RotationId, rotation);
        irisMaterial.SetFloat(AspectId, Aspect());
    }

    private void SetIrisActive(bool active)
    {
        if (iris == null && active)
            CreateIris();
        if (iris == null)
            return;

        if (iris.gameObject.activeSelf != active)
            iris.gameObject.SetActive(active);
        if (active)
            iris.rectTransform.SetAsLastSibling();
    }

    // ---------- Utilitarios ----------

    private static IEnumerator WaitUnscaled(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            yield return null;
    }

    private static float EaseOutQuart(float t)
    {
        t = 1f - Mathf.Clamp01(t);
        return 1f - t * t * t * t;
    }

    private static float EaseOutCubic(float t)
    {
        t = 1f - Mathf.Clamp01(t);
        return 1f - t * t * t;
    }

    private static float EaseInCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t;
    }

    private static float EaseInOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
    }

    private void Setup()
    {
        if (top != null)
        {
            top.raycastTarget = false;
            top.gameObject.SetActive(false);
        }

        if (bottom != null)
        {
            bottom.raycastTarget = false;
            bottom.gameObject.SetActive(false);
        }

        if (screenFade != null)
        {
            RectTransform rect = screenFade.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            screenFade.raycastTarget = false;
        }
    }

    private void SetHUDScale(float scale)
    {
        if (hudGroup != null)
            hudGroup.transform.localScale = new Vector3(scale, scale, 1f);
    }

    private void SetHUDAlpha(float alpha)
    {
        if (hudGroup != null)
            hudGroup.alpha = Mathf.Clamp01(alpha);
    }

    private void SetScreenFade(float alpha)
    {
        if (screenFade == null)
            return;

        alpha = Mathf.Clamp01(alpha);
        if (alpha > 0f)
            screenFade.gameObject.SetActive(true);
        screenFade.color = new Color(0f, 0f, 0f, alpha);
        if (alpha <= 0f)
            screenFade.gameObject.SetActive(false);
    }

    private void StopAnimation()
    {
        if (animationCoroutine == null)
            return;

        StopCoroutine(animationCoroutine);
        animationCoroutine = null;
    }

    private void OnDisable()
    {
        ResetBlink();
    }

    private void OnDestroy()
    {
        if (irisMaterial != null)
            Destroy(irisMaterial);
    }
}
