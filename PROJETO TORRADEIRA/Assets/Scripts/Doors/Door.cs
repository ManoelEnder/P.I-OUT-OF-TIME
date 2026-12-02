using UnityEngine;

public class Door : MonoBehaviour, IInteractable, IInteractionAnchor
{
    [Header("Configuracao")]
    [SerializeField] private float openAngle = 90f;

    [Header("Mola ao abrir")]
    [SerializeField] private float openStiffness = 55f;
    [SerializeField] private float openDamping = 10f;

    [Header("Mola ao fechar")]
    [SerializeField] private float closeStiffness = 70f;
    [SerializeField] private float closeDamping = 13f;
    [Tooltip("Quanto da velocidade volta quando a porta bate no batente.")]
    [SerializeField, Range(0f, 0.6f)] private float closeRebound = 0.25f;

    private bool isOpen;
    private float angle;
    private float angularVelocity;
    private float side = 1f;
    private Quaternion closedRotation;
    private Vector3 leafLocal;
    private Collider[] doorColliders;
    private CharacterController playerController;

    private void Start()
    {
        closedRotation = transform.rotation;
        doorColliders = GetComponentsInChildren<Collider>();
        PlayerMovement pm = FindFirstObjectByType<PlayerMovement>();
        if (pm != null) playerController = pm.GetComponent<CharacterController>();

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers)
                b.Encapsulate(r.bounds);
            leafLocal = Quaternion.Inverse(closedRotation) * (b.center - transform.position);
        }
        leafLocal.y = 0f;
        if (leafLocal.sqrMagnitude < 0.01f)
            leafLocal = Vector3.right * 0.5f;
    }

    public bool IsOpen => isOpen;

    // O jogador abriu uma porta (não conta as que abrem sozinhas nos eventos aleatórios).
    public static System.Action PlayerOpened;

    // Alguém (o cientista no tutorial) segurando a porta: devolve true para impedir o jogador de abrir.
    public static System.Func<Door, bool> BlockPlayer;

    private float rattleUntil, nextKick;

    // Porta trancada: a folha bate no batente algumas vezes, com som de maçaneta e trinco.
    public void RattleLocked()
    {
        rattleUntil = Time.time + 0.45f;
        nextKick = 0f;
        if (Mathf.Approximately(angle, 0f)) side = SideAwayFromPlayer();
        UiSound.PlayAt(UiSound.Kind.DoorLocked, transform.position + transform.rotation * leafLocal + Vector3.up * 1f, 1f, 18f);
    }

    public void PlayUnlock() =>
        UiSound.PlayAt(UiSound.Kind.DoorUnlock, transform.position + transform.rotation * leafLocal + Vector3.up * 1f, 1f, 18f);

    private float? floorY;

    public Vector3 IconPosition(Vector3 viewer)
    {
        Vector3 leafNow = transform.rotation * leafLocal;
        Vector3 handle = transform.position + leafNow * 1.75f;
        if (floorY == null)
        {
            Renderer[] rs = GetComponentsInChildren<Renderer>();
            floorY = rs.Length > 0 ? rs[0].bounds.min.y : transform.position.y;
        }
        float floor = floorY.Value;
        handle.y = floor + 1.0f;

        Vector3 normal = Vector3.Cross(leafNow.normalized, Vector3.up);
        if (Vector3.Dot(viewer - handle, normal) < 0f) normal = -normal;
        return handle + normal * 0.06f;
    }

    public bool CanInteract()
    {
        return true;
    }

    public string GetInteractionMessage()
    {
        return isOpen ? "E para fechar" : "E para abrir";
    }

    public void Interact()
    {
        isOpen = !isOpen;
        if (isOpen) PlayCreak();
        else creakFading = true;

        if (isOpen && angle < 5f)
            side = SideAwayFromPlayer();
    }

    private AudioSource doorAudio;
    private float nextSlam;
    private float lastCreak = -10f;
    private bool creakFading;
    private static AudioClip slamClip;

    private AudioSource DoorAudio()
    {
        if (doorAudio != null) return doorAudio;
        GameObject go = new GameObject("DoorAudio");
        go.transform.SetParent(transform, false);
        Vector3 leafNow = transform.rotation * leafLocal;
        go.transform.position = transform.position + leafNow + Vector3.up * 0.2f;
        doorAudio = go.AddComponent<AudioSource>();
        doorAudio.playOnAwake = false;
        doorAudio.spatialBlend = 1f;
        doorAudio.rolloffMode = AudioRolloffMode.Linear;
        doorAudio.minDistance = 1.5f;
        doorAudio.maxDistance = 20f;
        doorAudio.dopplerLevel = 0f;
        return doorAudio;
    }

    private void PlayCreak()
    {
        if (Time.time - lastCreak < 0.35f) return;
        AudioClip clip = Resources.Load<AudioClip>("Sfx/door_open");
        if (clip == null) return;
        lastCreak = Time.time;
        AudioSource s = DoorAudio();
        s.Stop();
        s.clip = clip;
        s.pitch = Random.Range(0.92f, 1.1f);
        s.volume = 0.45f;
        creakFading = false;
        s.Play();
    }

    private void PlaySlam(float strength)
    {
        AudioSource s = DoorAudio();
        if (s.clip != null && s.isPlaying) s.Stop();
        s.volume = 1f;
        creakFading = false;
        if (slamClip == null) slamClip = BuildSlam();
        s.pitch = Random.Range(0.92f, 1.06f);
        s.PlayOneShot(slamClip, Mathf.Lerp(0.35f, 0.9f, strength));
    }

    private static AudioClip BuildSlam()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.6f);
        float[] d = new float[n];
        var rng = new System.Random(17);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = (float)i / rate;

            float body = Mathf.Sin(2f * Mathf.PI * (95f - 30f * x) * x) * Mathf.Exp(-x * 14f);

            float noise = (float)(rng.NextDouble() * 2 - 1);
            lp += (noise - lp) * 0.25f;
            float hit = lp * Mathf.Exp(-x * 45f);

            float lx = x - 0.045f;
            float latch = lx > 0f ? Mathf.Sin(2f * Mathf.PI * 2300f * lx) * Mathf.Exp(-lx * 90f) * 0.35f : 0f;
            d[i] = Mathf.Clamp(body * 0.9f + hit * 1.2f + latch, -1f, 1f) * 0.8f;
        }
        AudioClip c = AudioClip.Create("PortaBatendo", n, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }

    private float SideAwayFromPlayer()
    {
        Transform player = null;
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null) player = movement.transform;
        else if (Camera.main != null) player = Camera.main.transform;
        if (player == null)
            return 1f;

        Vector3 axis = closedRotation * Vector3.up;
        Vector3 leaf = closedRotation * leafLocal;

        Vector3 move = Quaternion.AngleAxis(10f, axis) * leaf - leaf;
        Vector3 toPlayer = Vector3.ProjectOnPlane(player.position - transform.position, axis);
        return Vector3.Dot(move, toPlayer) > 0f ? -1f : 1f;
    }

    private void Update()
    {
        // tranco: empurrões curtos que a mola devolve contra o batente
        if (!isOpen && Time.time < rattleUntil && Time.time >= nextKick)
        {
            nextKick = Time.time + 0.13f;
            angularVelocity = Mathf.Max(angularVelocity, 55f);
        }

        float target = isOpen ? openAngle : 0f;
        float k = isOpen ? openStiffness : closeStiffness;
        float c = isOpen ? openDamping : closeDamping;

        float remaining = Mathf.Min(Time.deltaTime, 0.1f);
        while (remaining > 0f)
        {
            float dt = Mathf.Min(remaining, 1f / 120f);
            angularVelocity += (k * (target - angle) - c * angularVelocity) * dt;
            angle += angularVelocity * dt;
            remaining -= dt;

            if (angle < 0f)
            {
                if (!isOpen && angularVelocity < -25f && Time.time > nextSlam)
                {
                    nextSlam = Time.time + 0.3f;
                    PlaySlam(Mathf.Clamp01(-angularVelocity / 250f));
                }
                angle = 0f;
                angularVelocity = isOpen ? 0f : -angularVelocity * closeRebound;
            }
        }

        if (creakFading && doorAudio != null && doorAudio.isPlaying && doorAudio.clip != null)
        {
            doorAudio.volume = Mathf.MoveTowards(doorAudio.volume, 0f, Time.deltaTime * 4f);
            if (doorAudio.volume <= 0.001f) { doorAudio.Stop(); creakFading = false; }
        }

        if (!isOpen && angle < 0.02f && Mathf.Abs(angularVelocity) < 0.5f)
        {
            angle = 0f;
            angularVelocity = 0f;
        }

        Quaternion previous = transform.rotation;
        transform.rotation = closedRotation * Quaternion.Euler(0f, angle * side, 0f);

        if (previous != transform.rotation && OverlapsPlayer())
        {
            transform.rotation = previous;
            angle = Mathf.Abs(Quaternion.Angle(closedRotation, previous));
            angularVelocity = 0f;
        }
    }

    private static readonly Collider[] overlapBuffer = new Collider[16];

    // A porta não pode entrar no jogador: se entrasse, o CharacterController o expulsaria com força.
    // (ComputePenetration não funciona com CharacterController, então o teste é uma cápsula do tamanho dele.)
    private bool OverlapsPlayer()
    {
        if (playerController == null || doorColliders == null || !playerController.enabled) return false;
        Transform pt = playerController.transform;
        Vector3 scale = pt.lossyScale;
        float radius = playerController.radius * Mathf.Max(scale.x, scale.z) + 0.06f;
        float height = Mathf.Max(playerController.height * scale.y, radius * 2f);
        Vector3 center = pt.TransformPoint(playerController.center);
        Vector3 half = pt.up * (height * 0.5f - radius);
        Physics.SyncTransforms();
        int n = Physics.OverlapCapsuleNonAlloc(center + half, center - half, radius, overlapBuffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            foreach (Collider c in doorColliders)
                if (c == overlapBuffer[i] && c.enabled && !c.isTrigger) return true;
        return false;
    }
}
