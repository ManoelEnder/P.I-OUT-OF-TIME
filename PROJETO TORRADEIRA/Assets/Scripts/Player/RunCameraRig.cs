using Unity.Cinemachine;
using UnityEngine;

public class RunCameraRig : MonoBehaviour
{
    [Header("Inclinacao correndo")]
    [SerializeField] private float forwardLean = 5f;
    [SerializeField] private float strafeLean = 4f;
    [SerializeField] private float turnLean = 5f;
    [SerializeField] private float stepLean = 1.6f;
    [SerializeField] private float leanSmooth = 6f;
    [SerializeField] private float runFovBoost = 1.08f;

    [Header("Ruido (Perlin)")]
    [SerializeField] private float noiseWalk = 0.25f;
    [SerializeField] private float noiseRun = 1.1f;

    public static RunCameraRig Instance { get; private set; }

    private PlayerMovement movement;
    private Camera cam;

    [SerializeField, HideInInspector] private CinemachineBrain brain;
    [SerializeField, HideInInspector] private CinemachineCamera vcam;
    [SerializeField, HideInInspector] private CinemachineRecomposer recomposer;
    [SerializeField, HideInInspector] private CinemachineBasicMultiChannelPerlin noise;
    public NoiseSettings noiseProfile;
    private float tilt, dutch, run;

    public void SetBrainEnabled(bool on)
    {
        if (brain != null) brain.enabled = on;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        movement = GetComponent<PlayerMovement>();
        cam = brain != null ? brain.GetComponent<Camera>() : Camera.main;
        if (vcam == null)
            Build();
        if (vcam == null)
            enabled = false;
    }

    public void Build()
    {
        movement = GetComponent<PlayerMovement>();

        PhotoCamera pc = FindFirstObjectByType<PhotoCamera>(FindObjectsInactive.Include);
        cam = pc != null && pc.playerCam != null ? pc.playerCam : Camera.main;
        if (movement == null || cam == null || movement.cameraTransform == null)
            return;

        foreach (Camera other in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (other == cam) continue;
            foreach (FovBridge fb in other.GetComponents<FovBridge>()) SceneBake.Kill(fb);
            foreach (CinemachineBrain b in other.GetComponents<CinemachineBrain>()) SceneBake.Kill(b);
        }
        if (vcam != null)
            SceneBake.Kill(vcam.gameObject);
        foreach (FovBridge fb in cam.GetComponents<FovBridge>())
            SceneBake.Kill(fb);
        if (movement.cameraTransform.name == "CameraAnchor")
        {
            Transform oldAnchor = movement.cameraTransform;
            movement.cameraTransform = cam.transform.parent == oldAnchor.parent ? cam.transform : oldAnchor;
            if (movement.cameraTransform == oldAnchor) return;
            SceneBake.Kill(oldAnchor.gameObject);
        }

        Transform moved = movement.cameraTransform;
        GameObject anchor = new GameObject("CameraAnchor");
        anchor.transform.SetParent(moved.parent, false);
        anchor.transform.localPosition = moved.localPosition;
        anchor.transform.localRotation = moved.localRotation;
        Transform eye = new GameObject("CameraEye").transform;
        eye.SetParent(anchor.transform, false);
        eye.position = cam.transform.position;
        eye.rotation = cam.transform.rotation;
        movement.cameraTransform = anchor.transform;
        float startFov = cam.fieldOfView > 1f ? cam.fieldOfView : 60f;

        brain = cam.GetComponent<CinemachineBrain>();
        if (brain == null) brain = cam.gameObject.AddComponent<CinemachineBrain>();
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;

        GameObject vgo = new GameObject("CM PlayerCamera");
        vgo.SetActive(false);
        vcam = vgo.AddComponent<CinemachineCamera>();
        vcam.Follow = eye;
        vcam.LookAt = null;
        vcam.Priority = 10;

        LensSettings lens = LensSettings.FromCamera(cam);
        lens.FieldOfView = startFov;
        vcam.Lens = lens;
        vgo.AddComponent<CinemachineHardLockToTarget>();
        vgo.AddComponent<CinemachineRotateWithFollowTarget>();
        recomposer = vgo.AddComponent<CinemachineRecomposer>();

        recomposer.ZoomScale = 1f;
        recomposer.FollowAttachment = 1f;
        recomposer.LookAtAttachment = 1f;
        recomposer.ApplyAfter = CinemachineCore.Stage.Aim;
        noise = vgo.AddComponent<CinemachineBasicMultiChannelPerlin>();
        noise.NoiseProfile = noiseProfile != null ? noiseProfile : BuildNoise();
        noise.AmplitudeGain = noiseWalk;
        noise.FrequencyGain = 1f;

        vgo.SetActive(true);

        FovBridge bridge = cam.gameObject.AddComponent<FovBridge>();
        bridge.Init(cam, vcam, this, startFov);
    }

    public float RunFov(float baseFov) => baseFov;

    private void Update()
    {
        if (movement == null || vcam == null)
            return;

        float dt = Time.deltaTime;
        bool sprinting = movement.IsSprinting && movement.MoveBlend > 0.2f && !PauseMenu.IsPaused;
        run = Mathf.MoveTowards(run, sprinting ? 1f : 0f, dt * (sprinting ? 2.5f : 3.5f));

        Vector2 input = movement.MoveInput;
        float turn = Mathf.Clamp(movement.LookDelta.x * 0.35f, -1f, 1f);
        float step = Mathf.Sin(movement.StepPhase * Mathf.PI);

        float targetTilt = forwardLean * run * Mathf.Max(0f, input.y);
        float targetDutch = (-input.x * strafeLean - turn * turnLean) * run + step * stepLean * run;

        targetDutch += -input.x * 0.8f * movement.MoveBlend * (1f - run);

        float k = 1f - Mathf.Exp(-leanSmooth * dt);
        tilt = Mathf.Lerp(tilt, targetTilt, k);
        dutch = Mathf.Lerp(dutch, targetDutch, k);
        recomposer.Tilt = tilt;
        recomposer.Dutch = dutch;

        noise.AmplitudeGain = Mathf.Lerp(noiseWalk * movement.MoveBlend, noiseRun, run);
        noise.FrequencyGain = Mathf.Lerp(1f, 1.8f, run);
    }

    public static NoiseSettings BuildNoise()
    {
        NoiseSettings n = ScriptableObject.CreateInstance<NoiseSettings>();
        n.name = "RunHandheld";
        n.PositionNoise = new[]
        {
            new NoiseSettings.TransformNoiseParams
            {
                X = new NoiseSettings.NoiseParams { Frequency = 0.9f, Amplitude = 0.004f },
                Y = new NoiseSettings.NoiseParams { Frequency = 1.7f, Amplitude = 0.006f },
                Z = new NoiseSettings.NoiseParams { Frequency = 0.6f, Amplitude = 0.002f },
            },
        };
        n.OrientationNoise = new[]
        {
            new NoiseSettings.TransformNoiseParams
            {
                X = new NoiseSettings.NoiseParams { Frequency = 1.1f, Amplitude = 0.35f },
                Y = new NoiseSettings.NoiseParams { Frequency = 0.8f, Amplitude = 0.3f },
                Z = new NoiseSettings.NoiseParams { Frequency = 0.6f, Amplitude = 0.25f },
            },
            new NoiseSettings.TransformNoiseParams
            {
                X = new NoiseSettings.NoiseParams { Frequency = 3.1f, Amplitude = 0.08f },
                Y = new NoiseSettings.NoiseParams { Frequency = 2.7f, Amplitude = 0.08f },
                Z = new NoiseSettings.NoiseParams { Frequency = 2.3f, Amplitude = 0.05f },
            },
        };
        return n;
    }
}
