using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Som ambiente do laboratório, feito do zero e escolhido pela área onde o jogador está.
// Cada área tem um "tom de sala" contínuo bem baixo e eventos aleatórios que nascem em volta
// do jogador (de preferência atrás ou dos lados, fora da vista), abafados se tiver parede no meio.
// A área vem de uma AmbientZone colocada na cena ou é descoberta sozinha (tamanho do espaço,
// objetos próximos e pontos de foto).
public class AmbientDirector : MonoBehaviour
{
    [Header("Intervalo entre eventos (s)")]
    public Vector2 interval = new Vector2(9f, 20f);
    [Header("Distância dos eventos (m)")]
    public Vector2 distance = new Vector2(5f, 13f);
    [Range(0f, 1f)] public float eventVolume = 0.55f;
    [Range(0f, 0.3f)] public float roomToneVolume = 0.07f;

    public static AmbientArea CurrentArea { get; private set; } = AmbientArea.Corridor;

    private enum Ev
    {
        DistantSteps, PipeKnock, VentGust, BuzzFlicker, DoorFar, Creak,
        Typewriter, PaperShuffle, ChairCreak, PhoneRing, DrawerClose, ClockTicks,
        MicrowaveBeep, FridgeKick, CupClink, Drip, Gurgle, FaucetSqueak,
        BoxThud, ShelfRattle, RatScurry, RelayClicks, ServoWhir, ArcBuzz, BeepPattern,
        MetalBang, StructureGroan,
    }

    private static readonly Dictionary<AmbientArea, Ev[]> Palette = new Dictionary<AmbientArea, Ev[]>
    {
        { AmbientArea.Corridor, new[] { Ev.DistantSteps, Ev.PipeKnock, Ev.VentGust, Ev.BuzzFlicker, Ev.DoorFar, Ev.Creak } },
        { AmbientArea.Office, new[] { Ev.Typewriter, Ev.PaperShuffle, Ev.ChairCreak, Ev.PhoneRing, Ev.DrawerClose, Ev.ClockTicks, Ev.BuzzFlicker } },
        { AmbientArea.Kitchen, new[] { Ev.MicrowaveBeep, Ev.FridgeKick, Ev.CupClink, Ev.Drip, Ev.ClockTicks } },
        { AmbientArea.Bathroom, new[] { Ev.Drip, Ev.Gurgle, Ev.FaucetSqueak, Ev.PipeKnock, Ev.Drip } },
        { AmbientArea.Storage, new[] { Ev.BoxThud, Ev.ShelfRattle, Ev.RatScurry, Ev.Creak, Ev.PipeKnock } },
        { AmbientArea.Machines, new[] { Ev.RelayClicks, Ev.ServoWhir, Ev.ArcBuzz, Ev.BeepPattern, Ev.PipeKnock } },
        { AmbientArea.Hall, new[] { Ev.MetalBang, Ev.StructureGroan, Ev.VentGust, Ev.DistantSteps, Ev.DoorFar } },
    };

    private const int Rate = 44100;
    private static readonly Dictionary<Ev, AudioClip> clips = new Dictionary<Ev, AudioClip>();
    private static readonly Dictionary<AmbientArea, AudioClip> tones = new Dictionary<AmbientArea, AudioClip>();

    private Transform player;
    private Camera view;
    private AudioSource toneA, toneB, toneCurrent;
    private AmbientArea pendingArea = AmbientArea.Corridor;
    private float nextEvent, nextDetect, toneFade = 1f;
    private readonly List<Ev> recent = new List<Ev>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => TryInstall(s);
        TryInstall(SceneManager.GetActiveScene());
    }

    private static void TryInstall(Scene s)
    {
        if (s.name != "Principal") return;
        if (FindFirstObjectByType<AmbientDirector>() == null)
            new GameObject("AmbientDirector").AddComponent<AmbientDirector>();
    }

    private void Start()
    {
        // os sons ambientes antigos saem de cena
        foreach (AmbientSoundManager old in FindObjectsByType<AmbientSoundManager>(FindObjectsSortMode.None))
        {
            old.StopAllCoroutines();
            AudioSource a = old.GetComponent<AudioSource>();
            if (a != null) a.Stop();
            old.enabled = false;
        }
        toneA = ToneSource();
        toneB = ToneSource();
        toneCurrent = toneA;
        AddKnownZones();
        nextEvent = Time.time + UnityEngine.Random.Range(5f, 9f);
    }

    private AudioSource ToneSource()
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.loop = true;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.playOnAwake = false;
        return s;
    }

    // Banheiro e sala de montagem têm objetos com nome: viram zonas fixas.
    private static void AddKnownZones()
    {
        foreach (string name in new[] { "Bathroom", "SalaMontagem" })
        {
            GameObject go = GameObject.Find(name);
            if (go == null || go.GetComponentInChildren<AmbientZone>() != null) continue;
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, new Vector3(6f, 4f, 6f));
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            GameObject zgo = new GameObject("AmbientZone_" + name);
            zgo.transform.position = b.center;
            AmbientZone z = zgo.AddComponent<AmbientZone>();
            z.area = name == "Bathroom" ? AmbientArea.Bathroom : AmbientArea.Machines;
            z.size = b.size + new Vector3(1f, 2f, 1f);
            z.priority = 1;
        }
    }

    private bool FindPlayer()
    {
        if (player != null) return true;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        player = p != null ? p.transform : null;
        return player != null;
    }

    private bool Quiet =>
        PauseMenu.IsPaused || Time.timeScale <= 0f || DefeatController.IsDefeated || LoadingScreen.IsLoading ||
        LoreCutscenePlayer.IsPlaying || VoidRescue.Active || (AssemblyStation.Instance != null && AssemblyStation.Instance.Running);

    private void Update()
    {
        if (!FindPlayer()) return;
        UpdateTone();
        if (Quiet) return;

        if (Time.time >= nextDetect)
        {
            nextDetect = Time.time + 1.5f;
            AmbientArea a = AmbientZone.At(player.position);
            if (a == AmbientArea.Auto) a = Detect(player.position);
            if (a == pendingArea && a != CurrentArea) { CurrentArea = a; toneFade = 0f; }
            pendingArea = a;
        }

        if (Time.time >= nextEvent)
        {
            nextEvent = Time.time + UnityEngine.Random.Range(interval.x, interval.y);
            PlayEvent();
        }
    }

    // ---------- tom de sala ----------
    private void UpdateTone()
    {
        float target = Quiet ? 0f : roomToneVolume * GameSettings.AmbientVolume;
        if (toneFade < 1f || toneCurrent.clip != Tone(CurrentArea))
        {
            if (toneCurrent.clip != Tone(CurrentArea))
            {
                AudioSource next = toneCurrent == toneA ? toneB : toneA;
                next.clip = Tone(CurrentArea);
                next.volume = 0f;
                next.Play();
                toneCurrent = next;
                toneFade = 0f;
            }
            toneFade = Mathf.MoveTowards(toneFade, 1f, Time.unscaledDeltaTime / 2.5f);
        }
        AudioSource other = toneCurrent == toneA ? toneB : toneA;
        toneCurrent.volume = Mathf.MoveTowards(toneCurrent.volume, target * toneFade, Time.unscaledDeltaTime * 0.2f);
        other.volume = Mathf.MoveTowards(other.volume, 0f, Time.unscaledDeltaTime * 0.1f);
        if (other.volume <= 0f && other.isPlaying) other.Stop();
    }

    // ---------- descobrir a área ----------
    private static readonly string[][] Keywords =
    {
        new[] { "toilet", "sink", "bath", "banh", "wc", "mirror", "urinal", "faucet", "shower", "privada", "pia" },
        new[] { "fridge", "geladeira", "microwave", "microondas", "coffee", "drink", "vending", "cup", "kitchen", "cozinha", "stove", "fogao" },
        new[] { "desk", "chair", "binder", "monitor", "computer", "paper", "cabinet", "drawer", "book", "mesa", "phone", "typewriter", "recep", "cadeira" },
        new[] { "shelf", "box", "crate", "cardboard", "barrel", "rack", "storage", "caixa", "pallet", "estante" },
        new[] { "machine", "terminal", "server", "generator", "garra", "montagem", "tubo", "cabo", "panel", "maquina" },
    };
    private static readonly AmbientArea[] KeywordArea = { AmbientArea.Bathroom, AmbientArea.Kitchen, AmbientArea.Office, AmbientArea.Storage, AmbientArea.Machines };
    private readonly Collider[] overlap = new Collider[96];

    private AmbientArea Detect(Vector3 p)
    {
        int[] score = new int[KeywordArea.Length];
        int n = Physics.OverlapSphereNonAlloc(p + Vector3.up, 6f, overlap, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            Transform t = overlap[i].transform;
            string name = (t.name + " " + (t.parent != null ? t.parent.name : "")).ToLowerInvariant();
            MeshFilter mf = t.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) name += " " + mf.sharedMesh.name.ToLowerInvariant();
            for (int k = 0; k < Keywords.Length; k++)
                foreach (string w in Keywords[k])
                    if (name.Contains(w)) { score[k]++; break; }
        }
        foreach (PhotoLocation loc in PhotoLocation.All)
        {
            if (loc == null || Vector3.Distance(loc.transform.position, p) > 9f || Mathf.Abs(loc.transform.position.y - p.y) > 3f) continue;
            string id = loc.Id ?? string.Empty;
            if (id.Contains("microondas") || id.Contains("geladeira")) score[1] += 3;
            else if (id.Contains("recepcao") || id.Contains("pc")) score[2] += 3;
        }
        if (AssemblyStation.Instance != null && AssemblyStation.Instance.MachineBounds.SqrDistance(p) < 9f) score[4] += 5;

        int best = -1, bestScore = 1;
        for (int k = 0; k < score.Length; k++) if (score[k] > bestScore) { bestScore = score[k]; best = k; }
        if (best >= 0) return KeywordArea[best];

        // sem pista nos objetos: o formato do espaço decide
        float[] d = new float[8];
        for (int i = 0; i < 8; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
            d[i] = Physics.Raycast(p + Vector3.up * 1.2f, dir, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 30f;
        }
        float narrow = float.MaxValue, wide = 0f, sum = 0f;
        for (int i = 0; i < 4; i++)
        {
            float span = d[i] + d[i + 4];
            narrow = Mathf.Min(narrow, span);
            wide = Mathf.Max(wide, span);
        }
        foreach (float x in d) sum += x;
        if (narrow < 3.6f && wide > 9f) return AmbientArea.Corridor;
        if (sum / 8f > 9f) return AmbientArea.Hall;
        if (sum / 8f < 2.6f) return AmbientArea.Storage;
        return CurrentArea == AmbientArea.Office || CurrentArea == AmbientArea.Corridor ? CurrentArea : AmbientArea.Corridor;
    }

    // ---------- eventos ----------
    private void PlayEvent()
    {
        Ev[] pool = Palette[CurrentArea];
        Ev ev = pool[UnityEngine.Random.Range(0, pool.Length)];
        for (int tries = 0; tries < 6 && recent.Contains(ev); tries++) ev = pool[UnityEngine.Random.Range(0, pool.Length)];
        recent.Add(ev);
        if (recent.Count > 2) recent.RemoveAt(0);

        if (!PickSpot(out Vector3 pos)) return;
        GameObject go = new GameObject("Ambiente_" + ev);
        go.transform.position = pos;
        AudioSource s = go.AddComponent<AudioSource>();
        s.spatialBlend = 1f;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.minDistance = 2.5f;
        s.maxDistance = 28f;
        s.spread = 70f;
        s.dopplerLevel = 0f;
        s.reverbZoneMix = 1.1f;
        s.pitch = UnityEngine.Random.Range(0.92f, 1.06f);
        bool wall = view != null && Physics.Linecast(pos, view.transform.position, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) &&
                    hit.collider.GetComponentInParent<CharacterController>() == null;
        AudioLowPassFilter lp = go.AddComponent<AudioLowPassFilter>();
        lp.cutoffFrequency = wall ? 1600f : 9000f;
        AudioClip c = Clip(ev);
        s.PlayOneShot(c, eventVolume * GameSettings.AmbientVolume * (wall ? 0.7f : 1f) * Loudness(ev));
        Destroy(go, c.length + 0.5f);
    }

    private static float Loudness(Ev e) => e switch
    {
        Ev.MetalBang => 0.8f,
        Ev.DoorFar => 0.7f,
        Ev.Drip or Ev.ClockTicks or Ev.CupClink => 0.6f,
        Ev.PhoneRing => 0.45f,
        _ => 0.65f,
    };

    // Atrás ou dos lados do jogador, no mesmo andar, em chão de verdade.
    private bool PickSpot(out Vector3 pos)
    {
        if (view == null) view = Camera.main;
        Vector3 fwd = view != null ? view.transform.forward : player.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();
        for (int i = 0; i < 8; i++)
        {
            float ang = UnityEngine.Random.value < 0.75f ? UnityEngine.Random.Range(100f, 260f) : UnityEngine.Random.Range(-80f, 80f);
            Vector3 dir = Quaternion.Euler(0f, ang, 0f) * fwd;
            Vector3 guess = player.position + dir * UnityEngine.Random.Range(distance.x, distance.y);
            if (NavMesh.SamplePosition(guess, out NavMeshHit h, 3f, NavMesh.AllAreas) && Mathf.Abs(h.position.y - player.position.y) < 2f &&
                !ForbiddenArea.Contains(h.position))
            {
                pos = h.position + Vector3.up * UnityEngine.Random.Range(0.3f, 2.2f);
                return true;
            }
        }
        pos = player.position + Quaternion.Euler(0f, UnityEngine.Random.Range(120f, 240f), 0f) * fwd * distance.x;
        return true;
    }

    // ---------- síntese ----------
    private static AudioClip Clip(Ev e)
    {
        if (clips.TryGetValue(e, out AudioClip c) && c != null) return c;
        var r = new System.Random((int)e * 131 + 7);
        c = e switch
        {
            Ev.DistantSteps => Make(e, 2.6f, t => Seq(t, new[] { 0f, 0.62f, 1.22f, 1.86f, 2.45f }, u => Step(r, u)) * Mathf.Lerp(1f, 0.45f, t / 2.6f)),
            Ev.PipeKnock => Make(e, 1.4f, t => Seq(t, new[] { 0f, 0.32f, 0.55f }, u => Metal(u, 210f, 18f) + Noise(r) * Exp(u, 120f) * 0.4f)),
            Ev.VentGust => Make(e, 3.2f, Filtered(r, 0.015f, 0.12f, 3.2f, 0.9f)),
            Ev.BuzzFlicker => Make(e, 1.6f, t => (Saw(t, 120f) * 0.4f + Saw(t, 240f) * 0.2f) * Flicker(t) * Win(t, 1.6f) * 0.5f),
            Ev.DoorFar => Make(e, 1.2f, t => Noise(r) * Exp(t, 60f) * 0.5f + (t > 0.18f ? Tone(t, 70f) * Exp(t - 0.18f, 9f) + Noise(r) * Exp(t - 0.18f, 30f) * 0.5f : 0f)),
            Ev.Creak => Make(e, 1.3f, t => Saw(t, 140f + Mathf.Sin(t * 5f) * 60f + t * 40f) * (0.5f + 0.5f * Mathf.Sin(t * 37f)) * Win(t, 1.3f) * 0.35f),
            Ev.Typewriter => Make(e, 2.6f, t => Seq(t, new[] { 0f, 0.13f, 0.21f, 0.37f, 0.5f, 0.58f, 0.79f, 0.9f, 1.05f, 1.2f, 1.33f, 1.52f }, u => Noise(r) * Exp(u, 220f) * 0.7f + Tone(u, 1900f) * Exp(u, 110f) * 0.3f)
                                            + (t > 1.9f ? Tone(t, 2637f) * Exp(t - 1.9f, 5f) * 0.25f : 0f)),
            Ev.PaperShuffle => Make(e, 1.1f, Filtered(r, 0.3f, 0.55f, 1.1f, 1.2f)),
            Ev.ChairCreak => UiSound.Get(UiSound.Kind.ChairCreak),
            Ev.PhoneRing => Make(e, 3.4f, t => (t < 1f || (t > 2f && t < 3f) ? (Tone(t, 1000f) + Tone(t, 1050f)) * (Mathf.Repeat(t * 20f, 1f) < 0.5f ? 1f : 0.2f) * 0.22f : 0f)),
            Ev.DrawerClose => Make(e, 0.9f, t => Noise(r) * Win(t, 0.55f) * 0.35f * (0.6f + 0.4f * Mathf.Sin(t * 80f)) + (t > 0.55f ? Tone(t, 160f) * Exp(t - 0.55f, 25f) + Noise(r) * Exp(t - 0.55f, 70f) * 0.5f : 0f)),
            Ev.ClockTicks => Make(e, 4f, t => Seq(t, new[] { 0f, 1f, 2f, 3f }, u => Tone(u, 3200f) * Exp(u, 300f) * 0.5f + Noise(r) * Exp(u, 400f) * 0.4f)),
            Ev.MicrowaveBeep => Make(e, 1.6f, t => Seq(t, new[] { 0f, 0.45f, 0.9f }, u => u < 0.22f ? Square(u, 1950f) * 0.18f : 0f)),
            Ev.FridgeKick => Make(e, 3f, t => (t < 0.08f ? Noise(r) * 0.6f : 0f) + (Tone(t, 50f) * 0.5f + Tone(t, 100f) * 0.25f) * Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01((3f - t) / 1f) * 0.6f),
            Ev.CupClink => Make(e, 0.8f, t => Seq(t, new[] { 0f, 0.16f }, u => (Tone(u, 2700f) + Tone(u, 4100f) * 0.5f) * Exp(u, 18f) * 0.35f)),
            Ev.Drip => Make(e, 2.4f, t => Seq(t, new[] { 0f, 0.9f, 1.6f }, u => Tone(u, Mathf.Lerp(1400f, 700f, Mathf.Clamp01(u / 0.05f))) * Exp(u, 45f) * 0.5f)),
            Ev.Gurgle => Make(e, 1.8f, t => Tone(t, 180f + Mathf.Sin(t * 23f) * 90f + (float)r.NextDouble() * 20f) * (0.5f + 0.5f * Mathf.Sin(t * 31f)) * Win(t, 1.8f) * 0.35f),
            Ev.FaucetSqueak => Make(e, 0.7f, t => Saw(t, 900f + t * 600f) * Win(t, 0.7f) * 0.15f),
            Ev.BoxThud => Make(e, 0.9f, t => Tone(t, Mathf.Lerp(110f, 55f, t)) * Exp(t, 12f) * 0.8f + Noise(r) * Exp(t, 50f) * 0.5f),
            Ev.ShelfRattle => Make(e, 1.1f, t => Metal(t, 520f, 6f) * (Mathf.Repeat(t * 18f, 1f) < 0.3f ? 1f : 0.2f) * Win(t, 1.1f) * 0.5f),
            Ev.RatScurry => Make(e, 1.4f, t => Noise(r) * (Mathf.Repeat(t * 26f, 1f) < 0.18f ? 1f : 0f) * Win(t, 1.4f) * 0.35f),
            Ev.RelayClicks => Make(e, 1.2f, t => Seq(t, new[] { 0f, 0.08f, 0.4f, 0.47f, 0.9f }, u => Noise(r) * Exp(u, 300f) * 0.7f + Tone(u, 2400f) * Exp(u, 200f) * 0.3f)),
            Ev.ServoWhir => Make(e, 1.6f, t => Saw(t, 300f + Mathf.Sin(t * 2f) * 120f) * Win(t, 1.6f) * 0.12f + Noise(r) * Win(t, 1.6f) * 0.05f),
            Ev.ArcBuzz => Make(e, 0.9f, t => (Square(t, 60f) * 0.3f + Noise(r) * 0.4f) * Flicker(t * 2f) * Win(t, 0.9f) * 0.45f),
            Ev.BeepPattern => Make(e, 1.4f, t => Seq(t, new[] { 0f, 0.25f, 0.5f, 1.0f }, u => u < 0.09f ? Tone(u, 1320f) * 0.25f : 0f)),
            Ev.MetalBang => Make(e, 3.2f, t => Metal(t, 95f, 1.6f) * 0.8f + Noise(r) * Exp(t, 20f) * 0.6f),
            Ev.StructureGroan => Make(e, 3.5f, t => Saw(t, 45f + Mathf.Sin(t * 1.3f) * 15f) * Win(t, 3.5f) * 0.25f + Tone(t, 90f + Mathf.Sin(t * 2.1f) * 30f) * Win(t, 3.5f) * 0.25f),
            _ => Make(e, 0.1f, t => 0f),
        };
        clips[e] = c;
        return c;
    }

    private static AudioClip Tone(AmbientArea a)
    {
        if (tones.TryGetValue(a, out AudioClip c) && c != null) return c;
        var r = new System.Random((int)a * 977 + 3);
        float lp = 0f, lp2 = 0f;
        const float len = 6f;
        Func<float, float> f = a switch
        {
            AmbientArea.Office => t => Saw(t, 120f) * 0.05f + Brown(r, ref lp, 0.02f) * 0.6f,
            AmbientArea.Kitchen => t => (Tone(t, 50f) * 0.35f + Tone(t, 100f) * 0.15f) + Brown(r, ref lp, 0.02f) * 0.4f,
            AmbientArea.Bathroom => t => Brown(r, ref lp, 0.05f) * 0.5f + Tone(t, 220f) * 0.02f,
            AmbientArea.Storage => t => Brown(r, ref lp, 0.008f) * 0.8f,
            AmbientArea.Machines => t => Tone(t, 60f) * 0.3f + Tone(t, 180f) * 0.12f + Saw(t, 600f + Mathf.Sin(t) * 20f) * 0.015f + Brown(r, ref lp, 0.02f) * 0.3f,
            AmbientArea.Hall => t => Brown(r, ref lp, 0.006f) * 0.9f + Brown(r, ref lp2, 0.03f) * 0.2f * (0.5f + 0.5f * Mathf.Sin(t * 0.7f)),
            _ => t => Brown(r, ref lp, 0.012f) * 0.8f + Tone(t, 55f) * 0.08f,
        };
        int n = (int)(Rate * len);
        float[] d = new float[n];
        float peak = 0.0001f;
        for (int i = 0; i < n; i++) { d[i] = f((float)i / Rate); peak = Mathf.Max(peak, Mathf.Abs(d[i])); }
        int cross = Rate / 2;
        for (int i = 0; i < cross; i++)
        {
            float k = i / (float)cross;
            d[i] = d[i] * k + d[n - cross + i] * (1f - k);
        }
        float[] loop = new float[n - cross];
        for (int i = 0; i < loop.Length; i++) loop[i] = d[i] * (0.8f / peak);
        c = AudioClip.Create("TomDeSala_" + a, loop.Length, 1, Rate, false);
        c.SetData(loop, 0);
        tones[a] = c;
        return c;
    }

    private static AudioClip Make(Ev e, float seconds, Func<float, float> f)
    {
        int n = (int)(Rate * seconds);
        float[] d = new float[n];
        float peak = 0.0001f;
        for (int i = 0; i < n; i++) { d[i] = f((float)i / Rate); peak = Mathf.Max(peak, Mathf.Abs(d[i])); }
        float g = peak > 0.9f ? 0.9f / peak : 1f;
        int fade = Rate / 100;
        for (int i = 0; i < n; i++) d[i] *= g * (i > n - fade ? (n - i) / (float)fade : 1f);
        AudioClip c = AudioClip.Create("Ambiente_" + e, n, 1, Rate, false);
        c.SetData(d, 0);
        return c;
    }

    private static Func<float, float> Filtered(System.Random r, float from, float to, float len, float gain)
    {
        float lp = 0f, prev = 0f;
        return t =>
        {
            float u = t / len;
            lp += ((float)(r.NextDouble() * 2.0 - 1.0) - lp) * Mathf.Lerp(from, to, Mathf.Sin(u * Mathf.PI));
            float hp = lp - prev;
            prev = lp;
            return (lp + hp * 0.8f) * Mathf.Sin(u * Mathf.PI) * gain;
        };
    }

    private static float Seq(float t, float[] at, Func<float, float> hit)
    {
        float s = 0f;
        foreach (float a in at) if (t >= a) s += hit(t - a);
        return s;
    }

    private static float Step(System.Random r, float u) =>
        Tone(u, Mathf.Lerp(105f, 55f, Mathf.Clamp01(u / 0.2f))) * Exp(u, 28f) * 0.7f + Noise(r) * Exp(u, 70f) * 0.35f;

    private static float Metal(float t, float f, float decay) =>
        (Tone(t, f) + Tone(t, f * 2.76f) * 0.6f + Tone(t, f * 5.4f) * 0.35f + Tone(t, f * 8.93f) * 0.2f) * Exp(t, decay) * 0.4f;

    private static float Flicker(float t) => Mathf.Repeat(Mathf.Sin(t * 13f) * 43758.5453f, 1f) < 0.6f ? 1f : 0.1f;
    private static float Brown(System.Random r, ref float state, float k) { state += ((float)(r.NextDouble() * 2.0 - 1.0) - state) * k; return state * 6f; }
    private static float Tone(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);
    private static float Square(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t) >= 0f ? 1f : -1f;
    private static float Saw(float t, float f) => 2f * Mathf.Repeat(f * t, 1f) - 1f;
    private static float Exp(float t, float k) => t < 0f ? 0f : Mathf.Exp(-t * k);
    private static float Win(float t, float len) => t < 0f || t > len ? 0f : Mathf.Sin(t / len * Mathf.PI);
    private static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
}
