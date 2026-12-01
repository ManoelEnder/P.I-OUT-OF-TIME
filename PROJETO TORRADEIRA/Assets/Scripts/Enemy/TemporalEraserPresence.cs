using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class TemporalEraserPresence : MonoBehaviour
{
    [Header("Animacao")]
    [SerializeField] private Animator animator;
    [SerializeField] private float clipWalkSpeed = 1.3f;
    [SerializeField] private float maxAnimationSpeed = 2.2f;

    [Header("Som")]
    [SerializeField] private AudioSource droneSource;
    [SerializeField] private AudioSource stepSource;
    [SerializeField] private float roamingVolume = 0.35f;
    [SerializeField] private float chasingVolume = 0.8f;
    [SerializeField] private float strideLength = 0.8f;

    [Header("Glitch")]
    [SerializeField] private Transform model;
    [SerializeField] private Renderer[] renderers;
    [SerializeField] private Vector2 glitchInterval = new Vector2(0.6f, 2.5f);
    [SerializeField] private float jitter = 0.06f;

    private NavMeshAgent agent;
    private TemporalEraserController controller;
    private Vector3 modelRest;
    private float nextGlitch;
    private float glitchEnd;
    private float stepDistance;

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private bool hasSpeedParameter;

    private const float Loudness = 0.4f;

    [Header("Audição (distância pelo caminho, paredes e andares)")]
    [SerializeField] private float stepAudibleMeters = 16f;
    [SerializeField] private float droneAudibleMeters = 12f;
    [SerializeField] private float otherFloorHeight = 2.4f;
    [SerializeField, Range(0f, 1f)] private float wallMuffle = 0.5f;

    // Distância "de ouvido": comprimento do caminho no NavMesh até o jogador.
    public float EffectiveDistance { get; private set; } = 999f;
    public bool SameFloor { get; private set; }
    public bool Occluded { get; private set; }

    private Transform listener;
    private NavMeshPath path;
    private float nextHearing, stepGain, droneGain, lastStep;
    private AudioLowPassFilter stepFilter, droneFilter;
    private Vector3 lastPos;

    private static AudioClip droneClip;
    private static AudioClip stepClip;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        controller = GetComponent<TemporalEraserController>();

        if (controller != null && FindFirstObjectByType<EnemyProximityWarning>() == null)
        {
            var warning = new GameObject("EnemyProximityWarning").AddComponent<EnemyProximityWarning>();
            warning.Init(controller);
        }

        if (model != null)
            modelRest = model.localPosition;

        if (animator != null)
        {
            animator.applyRootMotion = false;

            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == SpeedId && parameter.type == AnimatorControllerParameterType.Float)
                    hasSpeedParameter = true;
            }
        }

        if (droneSource != null)
        {
            if (droneClip == null)
                droneClip = BuildDrone();

            droneSource.clip = droneClip;
            droneSource.loop = true;
            droneSource.volume = 0f;
            Make3D(droneSource);
            droneFilter = Filter(droneSource);
            droneSource.Play();
        }
        if (stepSource != null)
        {
            Make3D(stepSource);
            stepFilter = Filter(stepSource);
        }

        if (stepClip == null)
            stepClip = BuildStep();

        path = new NavMeshPath();
        lastPos = transform.position;
        ScheduleGlitch();
    }

    private static AudioLowPassFilter Filter(AudioSource s)
    {
        AudioLowPassFilter f = s.GetComponent<AudioLowPassFilter>();
        if (f == null) f = s.gameObject.AddComponent<AudioLowPassFilter>();
        f.cutoffFrequency = 22000f;
        return f;
    }

    // Quanto o jogador consegue ouvir: caminho real (portas, escadas), parede no meio e andar diferente.
    private void UpdateHearing()
    {
        if (Time.time < nextHearing) return;
        nextHearing = Time.time + 0.25f;
        if (listener == null)
        {
            AudioListener l = FindFirstObjectByType<AudioListener>();
            listener = l != null ? l.transform : null;
            if (listener == null) return;
        }
        Vector3 ear = listener.position;
        Vector3 me = transform.position;
        float straight = Vector3.Distance(me, ear);
        float floorGap = Mathf.Abs(me.y + 1.2f - ear.y);
        SameFloor = floorGap < otherFloorHeight;

        float walk = straight;
        if (straight < 40f && NavMesh.SamplePosition(ear, out NavMeshHit to, 2.5f, NavMesh.AllAreas) &&
            NavMesh.SamplePosition(me, out NavMeshHit from, 1.5f, NavMesh.AllAreas) &&
            NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path))
        {
            if (path.status == NavMeshPathStatus.PathComplete)
            {
                walk = 0f;
                for (int i = 1; i < path.corners.Length; i++) walk += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            }
            else walk = straight * 2f;
        }
        else if (straight >= 40f) walk = straight;
        EffectiveDistance = Mathf.Max(straight, walk);

        Vector3 head = me + Vector3.up * 1.4f;
        Occluded = Physics.Linecast(head, ear, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) &&
                   !hit.transform.IsChildOf(transform) && hit.collider.GetComponentInParent<CharacterController>() == null;

        float floor = SameFloor ? 1f : 0.06f;
        float wall = Occluded ? wallMuffle : 1f;
        stepGain = Fall(EffectiveDistance, stepAudibleMeters) * floor * wall;
        droneGain = Fall(EffectiveDistance, droneAudibleMeters) * floor * wall;
        float cutoff = !SameFloor ? 600f : Occluded ? 1400f : Mathf.Lerp(22000f, 5000f, Mathf.InverseLerp(4f, stepAudibleMeters, EffectiveDistance));
        if (stepFilter != null) stepFilter.cutoffFrequency = cutoff;
        if (droneFilter != null) droneFilter.cutoffFrequency = cutoff;
    }

    private static float Fall(float d, float max)
    {
        if (d >= max) return 0f;
        float k = Mathf.Clamp01((d - 1.5f) / (max - 1.5f));
        return Mathf.Pow(1f - k, 2f);
    }

    private void Update()
    {
        bool chasing = controller != null && controller.IsChasing;
        float speed = agent.velocity.magnitude;

        if (animator != null)
        {
            if (hasSpeedParameter)
            {
                animator.speed = 1f;
                animator.SetFloat(SpeedId, speed, 0.12f, Time.deltaTime);
            }
            else
            {
                animator.speed = Mathf.Clamp(speed / Mathf.Max(0.1f, clipWalkSpeed), 0f, maxAnimationSpeed);
            }
        }

        UpdateHearing();

        if (droneSource != null)
        {
            float target = (chasing ? chasingVolume : roamingVolume) * Loudness * droneGain;
            droneSource.volume = Mathf.MoveTowards(droneSource.volume, target, Time.deltaTime * 0.6f);
            droneSource.pitch = Mathf.MoveTowards(droneSource.pitch, chasing ? 1.15f : 1f, Time.deltaTime * 0.5f);
        }

        // velocidade pelo deslocamento real: teleporte (respawn, jumpscare) não vira rajada de passos
        Vector3 moved = transform.position - lastPos;
        lastPos = transform.position;
        float realSpeed = Time.deltaTime > 0f ? new Vector3(moved.x, 0f, moved.z).magnitude / Time.deltaTime : 0f;
        UpdateSteps(Mathf.Min(speed, realSpeed > 12f ? 0f : realSpeed + 0.01f), chasing);
        UpdateGlitch(chasing);
    }

    private void UpdateSteps(float speed, bool chasing)
    {
        if (stepSource == null || speed < 0.6f || !enabled)
            return;

        stepDistance += speed * Time.deltaTime;

        if (stepDistance < strideLength || Time.time - lastStep < 0.28f)
            return;

        stepDistance = 0f;
        lastStep = Time.time;
        if (stepGain <= 0.01f) return;
        stepSource.pitch = Random.Range(0.85f, 1.05f);
        stepSource.PlayOneShot(stepClip, (chasing ? 0.75f : 0.45f) * Loudness * stepGain);
    }

    // O volume pela distância é calculado aqui (caminho real), então a fonte não atenua sozinha:
    // ela só posiciona o som no espaço (esquerda/direita).
    private static void Make3D(AudioSource s)
    {
        s.spatialBlend = 1f;
        s.rolloffMode = AudioRolloffMode.Custom;
        s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
        s.minDistance = 1f;
        s.maxDistance = 60f;
        s.dopplerLevel = 0f;
        s.spread = 60f;
    }

    private void UpdateGlitch(bool chasing)
    {
        if (model == null || Time.timeScale <= 0f)
            return;

        if (Time.time < glitchEnd)
        {
            model.localPosition = modelRest + Random.insideUnitSphere * jitter;

            if (FlashSettings.Enabled)
                SetVisible(Random.value > 0.45f);

            return;
        }

        if (glitchEnd > 0f)
        {
            glitchEnd = 0f;
            model.localPosition = modelRest;
            SetVisible(true);
        }

        if (Time.time >= nextGlitch)
        {
            glitchEnd = Time.time + Random.Range(0.06f, chasing ? 0.25f : 0.15f);
            ScheduleGlitch(chasing ? 0.4f : 1f);
        }
    }

    public void Shock(float seconds)
    {
        glitchEnd = Time.time + seconds;
        ScheduleGlitch(2f);
    }

    private void ScheduleGlitch(float scale = 1f)
    {
        nextGlitch = Time.time + Random.Range(glitchInterval.x, glitchInterval.y) * scale;
    }

    private void SetVisible(bool visible)
    {
        if (renderers == null)
            return;

        foreach (Renderer r in renderers)
        {
            if (r != null)
                r.enabled = visible;
        }
    }

    private void OnDisable()
    {
        if (model != null)
            model.localPosition = modelRest;

        SetVisible(true);
    }

    private static AudioClip BuildDrone()
    {
        const int rate = 44100;
        const float seconds = 4f;
        int length = (int)(rate * seconds);
        float[] data = new float[length];
        var random = new System.Random(1975);
        float noise = 0f;

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)rate;

            float s = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.35f
                    + Mathf.Sin(2f * Mathf.PI * 55.5f * t) * 0.3f
                    + Mathf.Sin(2f * Mathf.PI * 110.25f * t) * 0.12f;

            noise = noise * 0.97f + (float)(random.NextDouble() * 2.0 - 1.0) * 0.03f;
            float crackle = Mathf.Sin(2f * Mathf.PI * 0.75f * t) > 0.92f ? noise * 4f : 0f;

            data[i] = Mathf.Clamp((s + noise * 1.5f + crackle) * 0.6f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("EraserDrone", length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip BuildStep()
    {
        const int rate = 44100;
        int length = (int)(rate * 0.18f);
        float[] data = new float[length];
        var random = new System.Random(7);

        for (int i = 0; i < length; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Exp(-t * 28f);
            float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(90f, 45f, t / 0.18f) * t);
            float grit = (float)(random.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 60f) * 0.35f;
            data[i] = (thump * 0.8f + grit) * env;
        }

        AudioClip clip = AudioClip.Create("EraserStep", length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
