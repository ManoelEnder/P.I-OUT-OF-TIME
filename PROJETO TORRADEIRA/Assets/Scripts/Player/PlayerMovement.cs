using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class PlayerMovement : MonoBehaviour
{
    [Header("Velocidade")]
    public float moveSpeed = 3.5f;
    public float sprintSpeed = 6f;
    [Tooltip("m/s ganhos por segundo ao comecar a andar.")]
    public float acceleration = 18f;
    [Tooltip("m/s perdidos por segundo ao soltar as teclas.")]
    public float deceleration = 22f;
    [Range(0f, 1f)] public float airControl = 0.35f;

    [Header("Pulo e gravidade")]
    public float gravity = -9.81f;
    [Tooltip("Altura do pulo em metros.")]
    public float jumpForce = 1f;
    [Tooltip("Gravidade extra subindo / caindo: pulo rapido e firme, sem flutuar.")]
    public float riseGravityMultiplier = 1.7f;
    public float fallGravityMultiplier = 2.3f;
    [Tooltip("Ainda da para pular logo depois de sair de um degrau.")]
    public float coyoteTime = 0.12f;
    [Tooltip("Apertar espaco um pouco antes de pousar ainda pula.")]
    public float jumpBuffer = 0.12f;

    [Header("Agachar")]
    [Tooltip("Altura do CharacterController agachado, em fracao da altura em pe.")]
    [Range(0.3f, 0.9f)] public float crouchHeightFactor = 0.55f;
    public float crouchSpeed = 1.8f;
    [Tooltip("Velocidade da transicao em pe <-> agachado.")]
    public float crouchTransitionSpeed = 7f;
    [Range(0f, 1f)] public float volumePassoAgachado = 0.3f;
    [Tooltip("Multiplica o alcance em que o inimigo ouve os passos.")]
    [Range(0f, 1f)] public float crouchHearFactor = 0.35f;

    [Header("Mouse")]
    public float mouseSensitivity = 2f;

    [Header("Referencias")]
    public Transform cameraTransform;
    public CharacterController controller;
    public TextMeshProUGUI textoInteracao;

    [Header("Passada")]
    [Tooltip("Metros por passo andando / correndo.")]
    public float walkStride = 0.75f;
    public float sprintStride = 1.05f;

    [Header("Balanco da camera")]
    public float bobWalk = 0.035f;
    public float bobSprint = 0.06f;
    public float swayAmount = 0.35f;
    public float stepRoll = 0.6f;
    public float strafeRoll = 1.6f;
    public float breathing = 0.006f;
    public float landingDip = 0.08f;

    [Header("Sons de passo")]
    public AudioSource audioPassos;
    public AudioClip[] sonsPassos;
    [Range(0f, 1f)] public float volumePassoAndando = 0.7f;
    [Range(0f, 1f)] public float volumePassoCorrendo = 1f;

    public float StepPhase { get; private set; }
    public float MoveBlend { get; private set; }

    public bool IsSprinting { get; private set; }
    public bool IsCrouching { get; private set; }
    public Vector2 LookDelta { get; private set; }
    public float LandingOffset => landOffset;

    // Tranco curto na câmera (porta trancada, impacto): reaproveita a mola do pouso.
    public void Jolt(float strength) => landVelocity -= strength * GameSettings.ShakeScale;

    public Vector2 MoveInput { get; private set; }

    private const string SensitivityKey = "MouseSensitivity";

    private float xRotation;
    private float yVelocity;
    private Vector3 planarVelocity;
    private float lastGroundedTime;
    private bool wasGrounded = true;
    private float fallSpeed;
    private float jumpPressedTime = -999f;
    private float airSpeed;

    private float stepDistance;
    private int stepCount;
    private float bobWeight;
    private float rollCurrent;
    private float landOffset;
    private float landVelocity;
    private float sensitivityFactor = 1f;

    private Vector3 cameraStartPosition;
    private float standHeight;
    private Vector3 standCenter;
    private float crouchBlend;
    private readonly RaycastHit[] headHits = new RaycastHit[8];
    private ItemColetavel itemPerto;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (textoInteracao != null)
            textoInteracao.gameObject.SetActive(false);

        if (cameraTransform != null)
            cameraStartPosition = cameraTransform.localPosition;

        if (controller != null)
        {
            standHeight = controller.height;
            standCenter = controller.center;
        }

        RefreshSensitivity();
    }

    private void OnEnable()
    {
        RefreshSensitivity();
    }

    public void RefreshSensitivity()
    {
        sensitivityFactor = Mathf.Lerp(0.15f, 1f, Mathf.Clamp01(PlayerPrefs.GetFloat(SensitivityKey, 1f)));
    }

    private void Update()
    {
        if (PauseMenu.IsPaused || DefeatController.IsDefeated)
            return;

        float dt = Time.deltaTime;
        Vector2 input = ReadMoveInput();
        MoveInput = input;
        bool grounded = controller.isGrounded;

        if (grounded)
            lastGroundedTime = Time.time;

        UpdateCrouch(dt);

        bool sprinting = !IsCrouching && GameInput.Held(GameInput.Sprint) && input.y > 0.1f && grounded && PlayerStamina.CanSprint;
        IsSprinting = sprinting;
        float targetSpeed = sprinting ? sprintSpeed : Mathf.Lerp(moveSpeed, crouchSpeed, crouchBlend);

        if (!grounded && wasGrounded && airSpeed <= 0f)
            airSpeed = new Vector3(planarVelocity.x, 0f, planarVelocity.z).magnitude;

        if (!grounded)
            targetSpeed = Mathf.Max(targetSpeed, airSpeed);
        Vector3 wish = (transform.right * input.x + transform.forward * input.y) * targetSpeed;

        float rate = wish.sqrMagnitude > planarVelocity.sqrMagnitude ? acceleration : deceleration;
        if (!grounded)
            rate *= airControl;
        planarVelocity = Vector3.MoveTowards(planarVelocity, wish, rate * dt);

        if (grounded && yVelocity < 0f)
            yVelocity = -2f;

        if (GameInput.Pressed(GameInput.Jump) && !IsCrouching)
            jumpPressedTime = Time.time;

        if (Time.time - jumpPressedTime <= jumpBuffer && Time.time - lastGroundedTime <= coyoteTime)
        {
            yVelocity = Mathf.Sqrt(jumpForce * -2f * gravity * riseGravityMultiplier);
            lastGroundedTime = -999f;
            jumpPressedTime = -999f;
            airSpeed = new Vector3(planarVelocity.x, 0f, planarVelocity.z).magnitude;

            landVelocity -= landingDip * 3f;
        }

        float g = gravity * (yVelocity > 0f ? riseGravityMultiplier : fallGravityMultiplier);
        yVelocity += g * dt;
        if (!grounded)
            fallSpeed = Mathf.Max(fallSpeed, -yVelocity);

        Vector3 motion = planarVelocity;
        motion.y = yVelocity;
        CollisionFlags flags = controller.Move(motion * dt);

        if ((flags & CollisionFlags.Above) != 0 && yVelocity > 0f)
            yVelocity = 0f;

        if ((flags & CollisionFlags.Sides) != 0)
        {
            Vector3 real = controller.velocity;
            real.y = 0f;
            planarVelocity = Vector3.Lerp(planarVelocity, real, 0.5f);
        }

        bool groundedNow = controller.isGrounded;
        if (groundedNow && !wasGrounded)
        {
            Land();
            airSpeed = 0f;
        }
        wasGrounded = groundedNow;

        Look();
        UpdateSteps(groundedNow, sprinting, dt);
        UpdateCamera(input, sprinting, dt);

        if (itemPerto != null && InteractInput.Pressed)
        {
            Destroy(itemPerto.gameObject);
            itemPerto = null;

            if (textoInteracao != null)
                textoInteracao.gameObject.SetActive(false);
        }
    }

    // Segurar a tecla agacha; ao soltar so levanta se tiver espaco em cima da cabeca.
    private void UpdateCrouch(float dt)
    {
        if (controller == null || standHeight <= 0f)
            return;

        bool want = GameInput.Held(GameInput.Crouch);
        if (want)
            IsCrouching = true;
        else if (IsCrouching && CanStand())
            IsCrouching = false;

        float target = IsCrouching ? 1f : 0f;
        if (Mathf.Approximately(crouchBlend, target))
            return;

        float next = Mathf.MoveTowards(crouchBlend, target, crouchTransitionSpeed * dt);
        float crouchHeight = Mathf.Max(standHeight * crouchHeightFactor, controller.radius * 2f + 0.01f);
        float height = Mathf.Lerp(standHeight, crouchHeight, Mathf.SmoothStep(0f, 1f, next));
        if (height > controller.height && !CanGrowTo(height))
            return;

        crouchBlend = next;
        controller.height = height;
        // Mantem os pes no chao: o centro desce metade do que a capsula encolheu.
        controller.center = standCenter - Vector3.up * ((standHeight - height) * 0.5f);
    }

    private bool CanStand() => CanGrowTo(standHeight);

    private bool CanGrowTo(float height)
    {
        float grow = height - controller.height;
        if (grow <= 0.001f)
            return true;

        float scale = Mathf.Abs(transform.lossyScale.y);
        float radius = controller.radius * 0.95f * scale;
        Vector3 top = transform.TransformPoint(controller.center + Vector3.up * (controller.height * 0.5f - controller.radius));
        int n = Physics.SphereCastNonAlloc(top, radius, Vector3.up, headHits, (grow + controller.skinWidth) * scale, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            if (headHits[i].collider.transform.IsChildOf(transform))
                continue;
            return false;
        }
        return true;
    }

    public void ResetMotion()
    {
        yVelocity = 0f;
        planarVelocity = Vector3.zero;
        fallSpeed = 0f;
        airSpeed = 0f;
        wasGrounded = true;
    }

    private static Vector2 ReadMoveInput()
    {
        Vector2 input = GameInput.MoveValue;
        return input.sqrMagnitude > 1f ? input.normalized : input;
    }

    public void ReloadSensitivity()
    {
        sensitivityFactor = Mathf.Lerp(0.15f, 1f, Mathf.Clamp01(PlayerPrefs.GetFloat(SensitivityKey, 1f)));
    }

    private void Look()
    {
        LookDelta = Vector2.zero;

        if (cameraTransform == null)
            return;

        Vector2 delta = GameInput.LookDelta * mouseSensitivity * sensitivityFactor;
        LookDelta = delta;

        xRotation = Mathf.Clamp(xRotation - delta.y, -89f, 89f);
        transform.Rotate(Vector3.up * delta.x);
    }

    private void UpdateSteps(bool grounded, bool sprinting, float dt)
    {
        float speed = new Vector3(planarVelocity.x, 0f, planarVelocity.z).magnitude;
        float moving = grounded ? Mathf.InverseLerp(0.2f, moveSpeed, speed) : 0f;
        MoveBlend = Mathf.MoveTowards(MoveBlend, moving, dt * 4f);

        if (!grounded || speed < 0.2f)
        {
            StepPhase = Mathf.MoveTowards(StepPhase, Mathf.Round(StepPhase), dt * 2f);
            return;
        }

        float stride = sprinting ? sprintStride : Mathf.Lerp(walkStride, walkStride * 0.8f, crouchBlend);
        stepDistance += speed * dt;
        StepPhase += speed * dt / stride;

        int step = Mathf.FloorToInt(StepPhase);
        if (step != stepCount)
        {
            stepCount = step;
            PlayFootstep(sprinting ? volumePassoCorrendo : IsCrouching ? volumePassoAgachado : volumePassoAndando);
        }
    }

    private static AudioClip[] passosNovos;

    private void PlayFootstep(float volume)
    {
        if (passosNovos == null)
        {
            System.Collections.Generic.List<AudioClip> list = new System.Collections.Generic.List<AudioClip>();
            for (int i = 0; i < 5; i++)
            {
                AudioClip c = Resources.Load<AudioClip>("Sfx/step_" + i);
                if (c != null) list.Add(c);
            }
            passosNovos = list.ToArray();
        }
        if (passosNovos.Length > 0)
            sonsPassos = passosNovos;

        if (audioPassos == null || sonsPassos == null || sonsPassos.Length == 0)
            return;

        audioPassos.pitch = Random.Range(0.9f, 1.08f);
        audioPassos.PlayOneShot(sonsPassos[Random.Range(0, sonsPassos.Length)], volume);
    }

    private void Land()
    {
        float impact = Mathf.Clamp01((fallSpeed - 2f) / 8f);
        landVelocity -= landingDip * 12f * Mathf.Max(0.25f, impact);
        fallSpeed = 0f;

        if (impact > 0.1f)
            PlayFootstep(Mathf.Lerp(0.6f, 1f, impact));
    }

    private void UpdateCamera(Vector2 input, bool sprinting, float dt)
    {
        if (cameraTransform == null)
            return;

        bobWeight = Mathf.MoveTowards(bobWeight, MoveBlend, dt * 3f);
        float amount = Mathf.Lerp(bobWalk, bobSprint, sprinting ? 1f : 0f) * bobWeight * GameSettings.BobScale;
        amount *= Mathf.Lerp(1f, 0.6f, crouchBlend);
        float crouchDrop = controller != null && standHeight > 0f ? standHeight - controller.height : 0f;

        float phase = StepPhase - Mathf.Floor(StepPhase);
        float vertical = -amount * (0.5f + 0.5f * Mathf.Cos(phase * Mathf.PI * 2f));

        float side = Mathf.Sin(StepPhase * Mathf.PI);
        float lateral = side * amount * swayAmount;

        float breath = Mathf.Sin(Time.time * 1.6f) * breathing * (1f - bobWeight);

        float remaining = Mathf.Min(dt, 0.1f);
        while (remaining > 0f)
        {
            float step = Mathf.Min(remaining, 1f / 120f);
            landVelocity += (-landOffset * 120f - landVelocity * 16f) * step;
            landOffset += landVelocity * step;
            remaining -= step;
        }
        if (float.IsNaN(landOffset) || float.IsInfinity(landOffset))
            landOffset = landVelocity = 0f;

        cameraTransform.localPosition = cameraStartPosition + new Vector3(lateral, vertical + breath + landOffset - crouchDrop, 0f);

        float rollTarget = -input.x * strafeRoll + side * stepRoll * bobWeight;
        rollCurrent = Mathf.Lerp(rollCurrent, rollTarget, 1f - Mathf.Exp(-8f * dt));
        float pitchDip = -landOffset * 20f;

        cameraTransform.localRotation = Quaternion.Euler(xRotation + pitchDip, 0f, rollCurrent);
    }

    // CharacterController não empurra Rigidbody sozinho: caixas e livros se mexem ao esbarrar/pisar.
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.rigidbody != null)
            PhysicsProp.PushFromPlayer(hit, controller.velocity);
    }

    private void OnTriggerEnter(Collider other)
    {
        ItemColetavel item = other.GetComponentInParent<ItemColetavel>();

        if (item == null)
            return;

        itemPerto = item;

        if (textoInteracao != null)
        {
            textoInteracao.text = "Clique para coletar " + item.itemNome;
            textoInteracao.gameObject.SetActive(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        ItemColetavel item = other.GetComponentInParent<ItemColetavel>();

        if (item == null || item != itemPerto)
            return;

        itemPerto = null;

        if (textoInteracao != null)
            textoInteracao.gameObject.SetActive(false);
    }
}
