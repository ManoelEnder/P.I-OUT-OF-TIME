using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Rede de segurança: se o player entrar numa ForbiddenArea ou cair do mapa, o vazio puxa ele,
// ele volta atordoado num lugar seguro e o cientista reclama, cada vez mais bravo.
public class VoidRescue : MonoBehaviour
{
    private const float SampleEvery = 0.25f;
    private const int History = 24;
    private const int StepsBack = 8;
    private const float FallMargin = 12f;
    private const float PullTime = 1.3f;
    private const float BlackTime = 0.5f;

    private static readonly string[][] Lines =
    {
        new[]
        {
            "Opa! Seu sinal sumiu do mapa. Te puxei de volta do vazio. Não vá para lá.",
            "O que foi isso? Por um segundo você saiu do tempo. Ali não tem nada, só o vazio.",
        },
        new[]
        {
            "De novo no vazio? Ali não existe NADA. Nem chão, nem tempo. Fique onde dá para pisar.",
            "Te tirei do vazio outra vez. Aquilo não é atalho, é um buraco no tempo!",
        },
        new[]
        {
            "Você está fazendo isso de PROPÓSITO?! O vazio quase te apagou! FIQUE. NO. MAPA.",
            "Eu não sou salva-vidas temporal! PARE de pular no nada!",
        },
        new[]
        {
            "{0} vezes no vazio! {0}! Na próxima eu deixo você lá!",
            "Já é a {0}ª vez! Eu tenho uma missão para salvar e você brincando de cair no nada?!",
        },
    };

    public static int Count { get; private set; }
    public static bool Active { get; private set; }
    public static void RestoreCount(int value) => Count = Mathf.Max(0, value);

    private readonly Vector3[] safePos = new Vector3[History];
    private readonly Quaternion[] safeRot = new Quaternion[History];
    private int safeCount, safeHead;
    private float nextSample;
    private float killY = float.NaN;
    private PlayerMovement player;
    private CharacterController cc;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => TryInstall(s);
        TryInstall(SceneManager.GetActiveScene());
    }

    private static void TryInstall(Scene s)
    {
        if (s.name != "Principal" || FindFirstObjectByType<VoidRescue>() != null) return;
        if (!GameSave.Continuing) Count = 0;
        Active = false;
        new GameObject("VoidRescue").AddComponent<VoidRescue>();
    }

    private void OnDestroy() => Active = false;

    private void Update()
    {
        if (Active || !FindPlayer()) return;
        if (!player.enabled || !cc.enabled || Time.timeSinceLevelLoad < 2f) return;
        if (PauseMenu.IsPaused || DefeatController.IsDefeated || LoadingScreen.IsLoading || LoreCutscenePlayer.IsPlaying || Time.timeScale <= 0f) return;

        Vector3 p = player.transform.position;
        bool fell = p.y < KillY();
        if (fell || ForbiddenArea.Contains(p))
        {
            StartCoroutine(Pull(fell));
            return;
        }

        if (Time.time >= nextSample)
        {
            nextSample = Time.time + SampleEvery;
            Remember(p);
        }
    }

    public static void Trigger()
    {
        VoidRescue v = FindFirstObjectByType<VoidRescue>();
        if (v != null && !Active && v.FindPlayer()) v.StartCoroutine(v.Pull(false));
    }

    private bool FindPlayer()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerMovement>();
            cc = player != null ? player.GetComponent<CharacterController>() : null;
        }
        return player != null && cc != null;
    }

    private float KillY()
    {
        if (!float.IsNaN(killY)) return killY;
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        if (tri.vertices.Length == 0) return float.NegativeInfinity;
        float min = float.MaxValue;
        foreach (Vector3 v in tri.vertices) min = Mathf.Min(min, v.y);
        killY = min - FallMargin;
        return killY;
    }

    private void Remember(Vector3 p)
    {
        if (!cc.isGrounded) return;
        if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1.2f, NavMesh.AllAreas)) return;
        Vector3 d = hit.position - p;
        d.y = 0f;
        if (d.sqrMagnitude > 0.75f * 0.75f || ForbiddenArea.Contains(hit.position)) return;
        safePos[safeHead] = hit.position;
        safeRot[safeHead] = player.transform.rotation;
        safeHead = (safeHead + 1) % History;
        safeCount = Mathf.Min(safeCount + 1, History);
    }

    private bool PickRespawn(Vector3 from, out Vector3 pos, out Quaternion rot)
    {
        rot = player.transform.rotation;
        TemporalEraserController enemy = FindFirstObjectByType<TemporalEraserController>();
        for (int back = Mathf.Min(StepsBack, safeCount - 1); back < safeCount; back++)
        {
            int i = ((safeHead - 1 - back) % History + History) % History;
            if (enemy != null && Vector3.Distance(enemy.transform.position, safePos[i]) < 10f) continue;
            pos = safePos[i];
            rot = safeRot[i];
            return true;
        }
        Vector3 enemyPos = enemy != null ? enemy.transform.position : from + Vector3.forward * 999f;
        if (PlayerRespawn.FindSpawn(enemyPos, from, out pos)) return true;
        if (safeCount > 0)
        {
            pos = safePos[((safeHead - 1) % History + History) % History];
            return true;
        }
        return false;
    }

    private IEnumerator Pull(bool fell)
    {
        Active = true;
        Count++;
        player.enabled = false;
        ScientistRadio.StopAll();

        Transform cam = player.cameraTransform;
        Quaternion camStart = cam != null ? cam.localRotation : Quaternion.identity;
        Vector3 start = player.transform.position;
        Vector3 dir = fell ? Vector3.down : (player.transform.forward * 0.6f + Vector3.down * 0.4f).normalized;
        float pullDistance = fell ? 4f : 1.5f;

        Fx fx = new Fx(transform);
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.spatialBlend = 0f;
        src.bypassListenerEffects = true;
        src.volume = GameSettings.EffectsVolume;
        src.PlayOneShot(Suck());

        cc.enabled = false;
        for (float t = 0f; t < PullTime; t += Time.deltaTime)
        {
            float k = t / PullTime;
            float e = k * k;
            player.transform.position = start + dir * pullDistance * e;
            if (cam != null) cam.localRotation = camStart * Quaternion.Euler(0f, 0f, 150f * e * GameSettings.ShakeScale);
            fx.Set(k, e);
            yield return null;
        }
        fx.Set(1f, 1f);
        fx.Black(1f);

        if (!PickRespawn(start, out Vector3 spawn, out Quaternion rot))
        {
            spawn = start;
            rot = player.transform.rotation;
        }
        player.transform.SetPositionAndRotation(spawn + Vector3.up * 0.05f, rot);
        if (cam != null) cam.localRotation = camStart;
        player.ResetMotion();
        cc.enabled = true;
        Physics.SyncTransforms();

        for (float t = 0f; t < BlackTime; t += Time.deltaTime) yield return null;

        PlayerStunned old = player.GetComponent<PlayerStunned>();
        if (old != null) DestroyImmediate(old);
        player.gameObject.AddComponent<PlayerStunned>();
        yield return null;
        yield return null;
        fx.Dispose();
        Destroy(src);

        player.enabled = true;
        Active = false;

        int tier = Count <= 1 ? 0 : Count == 2 ? 1 : Count <= 4 ? 2 : 3;
        string[] pool = Lines[tier];
        string line = string.Format(Localization.T(pool[Random.Range(0, pool.Length)]), Count);
        ScientistRadio.SayLine("@" + line, tier, 1.8f);
    }

    private class Fx
    {
        private readonly GameObject root;
        private readonly LensDistortion lens;
        private readonly ChromaticAberration chroma;
        private readonly ColorAdjustments color;
        private readonly Vignette vignette;
        private readonly Image black;

        public Fx(Transform parent)
        {
            root = new GameObject("VoidFx");
            root.transform.SetParent(parent, false);
            Volume v = root.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 210f;
            VolumeProfile p = ScriptableObject.CreateInstance<VolumeProfile>();
            v.profile = p;
            lens = p.Add<LensDistortion>(true);
            chroma = p.Add<ChromaticAberration>(true);
            color = p.Add<ColorAdjustments>(true);
            vignette = p.Add<Vignette>(true);
            vignette.color.Override(Color.black);
            vignette.smoothness.Override(1f);
            vignette.rounded.Override(true);

            GameObject c = new GameObject("VoidBlack", typeof(RectTransform));
            c.transform.SetParent(root.transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31500;
            GameObject i = new GameObject("Black", typeof(RectTransform), typeof(Image));
            i.transform.SetParent(c.transform, false);
            RectTransform r = (RectTransform)i.transform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            black = i.GetComponent<Image>();
            black.raycastTarget = false;
            Black(0f);
        }

        public void Set(float k, float e)
        {
            lens.intensity.Override(-0.85f * e * GameSettings.GlitchScale);
            lens.scale.Override(Mathf.Lerp(1f, 0.6f, e));
            chroma.intensity.Override(k);
            color.saturation.Override(-90f * k);
            color.postExposure.Override(-2.5f * e);
            vignette.intensity.Override(Mathf.Lerp(0.25f, 1f, e));
            Black(Mathf.Clamp01((k - 0.7f) / 0.3f));
        }

        public void Black(float a) => black.color = new Color(0f, 0f, 0f, a);

        public void Dispose()
        {
            if (root != null) Object.Destroy(root);
        }
    }

    private static AudioClip suck;

    private static AudioClip Suck()
    {
        if (suck != null) return suck;
        const int rate = 44100;
        float len = PullTime + 0.05f;
        int n = (int)(rate * len);
        float[] d = new float[n];
        var rng = new System.Random(7);
        float lp = 0f, phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = (float)i / rate;
            float k = Mathf.Clamp01(x / PullTime);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * Mathf.Lerp(0.02f, 0.35f, k * k);
            phase += 2f * Mathf.PI * Mathf.Lerp(70f, 32f, k) / rate;
            float rumble = Mathf.Sin(phase) * 0.6f * k;
            float env = Mathf.Lerp(0.15f, 1f, k * k) * (x > PullTime ? 0f : 1f);
            d[i] = (lp * 0.9f + rumble) * env * 0.7f;
        }
        suck = AudioClip.Create("Vazio", n, 1, rate, false);
        suck.SetData(d, 0);
        return suck;
    }
}
