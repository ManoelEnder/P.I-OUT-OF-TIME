using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using System.Collections;

public class PhotoCamera : MonoBehaviour
{
    [Header("Cameras")]
    public Camera photoCam;
    public Camera playerCam;

    [Header("HUD")]
    public GameObject crosshair;
    public GameObject cameraHUD;

    [Header("Pause")]
    [SerializeField] private PauseMenu pauseMenu;

    [Header("Zoom")]
    public float normalFOV = 60f;
    public float zoomFOV = 40f;
    public float minZoomFOV = 25f;
    public float maxZoomFOV = 60f;
    public float zoomSpeed = 2.5f;

    [Header("Battery")]
    [SerializeField] private CameraBattery battery;

    [Header("Flash")]
    public Image flashImage;
    public float flashDuration = 0.07f;
    public float flashFadeDuration = 0.1f;

    [Header("Transition")]
    public float enterTransitionTime = 0.4f;
    public float exitTransitionTime = 0.35f;

    [Header("Camera Effects")]
    [SerializeField] private CameraBlink cameraBlink;
    [SerializeField] private CameraBlackBorders blackBorders;
    [SerializeField] private CameraHUDZoom cameraHUDZoom;

    [Header("Temporal Objects")]
    public float tempoRevelado = 30f;

    [Header("Photo Data")]
    [SerializeField] private CameraPhotoData photoData;

    [Header("Superaquecimento")]
    [SerializeField] private CameraOverheat cameraOverheat;

    private CameraPhotoCapture photoCapture;
    private CameraTemporalController temporalController;

    private float targetFOV;

    private bool cameraMode;
    private bool canShoot = true;
    private bool isTransitioning;
    private bool hasCamera = true;
    private bool closeRequested;

    private Coroutine transitionCoroutine;
    private Coroutine pauseRestoreCoroutine;

    public bool IsCameraMode => cameraMode;
    public Camera PlayerCamera => playerCam;

    public float ZoomAmount => playerCam == null ? 0f : Mathf.Clamp01(Mathf.InverseLerp(zoomFOV, minZoomFOV, playerCam.fieldOfView));
    public bool HasCamera => hasCamera;
    public bool IsTransitioning => isTransitioning;

    public bool CanLoseCamera =>
        hasCamera &&
        canShoot &&
        !isTransitioning;

    public static PhotoCamera Current { get; private set; }

    private void Awake()
    {
        Current = this;
        if (battery == null)
            battery = GetComponent<CameraBattery>();

        if (battery == null)
        {
            Debug.LogError(
                "PhotoCamera precisa de um CameraBattery.",
                this
            );

            enabled = false;
            return;
        }

        battery.Initialize();

        photoCapture = GetComponent<CameraPhotoCapture>();

        if (photoCapture == null)
            photoCapture = gameObject.AddComponent<CameraPhotoCapture>();

        photoCapture.Initialize(
            photoCam,
            playerCam,
            photoData,
            flashImage,
            flashDuration,
            flashFadeDuration
        );

        temporalController =
            GetComponent<CameraTemporalController>();

        if (temporalController == null)
        {
            temporalController =
                gameObject.AddComponent<CameraTemporalController>();
        }

        temporalController.Initialize(tempoRevelado);

        if (cameraOverheat == null)
            cameraOverheat = GetComponent<CameraOverheat>();

        targetFOV = normalFOV;

        if (playerCam != null)
            playerCam.fieldOfView = normalFOV;
    }

    private void Start()
    {
        if (cameraHUD != null)
            cameraHUD.SetActive(false);

        if (crosshair != null)
            crosshair.SetActive(true);

        SetVisorCameras(false);

        ResetEffects();
        temporalController.SetCameraMode(false);
    }

    private void Update()
    {
        if (IsGamePaused())
            return;

        HandleInput();

        if (!cameraMode)
        {
            battery.UpdateLowWarning(false);

            if (hasCamera && !isTransitioning)
                battery.TickRecharge(Time.deltaTime);

            return;
        }

        if (isTransitioning)
            return;

        HandleCameraInput();

        battery.Tick(Time.deltaTime);
        battery.UpdateLowWarning(true);

        if (battery.IsEmpty)
        {
            BatteryWarning.Show(false);
            CloseCamera();
        }
    }

    private void LateUpdate()
    {
        SyncPhotoCamera();
    }

    private void SyncPhotoCamera()
    {
        if (!cameraMode)
            return;

        if (photoCam == null || playerCam == null)
            return;

        if (photoCam == playerCam)
            return;

        photoCam.transform.SetPositionAndRotation(
            playerCam.transform.position,
            playerCam.transform.rotation
        );

        photoCam.fieldOfView = playerCam.fieldOfView;
    }

    private static bool IsGamePaused()
    {
        return PauseMenu.IsPaused || Time.timeScale <= 0f || DefeatController.IsDefeated || LoreCutscenePlayer.IsPlaying;
    }

    private void HandleInput()
    {
        if (GameInput.Pressed(GameInput.Pause))
        {
            if (cameraMode)
            {
                TryExitCameraMode();
                return;
            }
        }

        if (GameInput.Pressed(GameInput.CameraToggle))
            ToggleCameraMode();
    }

    private void HandleCameraInput()
    {
        HandleZoom();

        if (
            GameInput.Pressed(GameInput.Shoot) &&
            canShoot
        )
        {
            StartCoroutine(TakePhoto());
        }
    }

    private const float ZoomStepPerNotch = 5f;
    private const float ZoomHoldSpeed = 70f;
    private const float ZoomSmoothTime = 0.07f;
    private float zoomVelocity;

    private void HandleZoom()
    {
        float raw = GameInput.ZoomValue;
        UnityEngine.InputSystem.InputControl control = GameInput.Zoom != null ? GameInput.Zoom.activeControl : null;
        bool wheel = control != null && control.device is UnityEngine.InputSystem.Mouse;
        float delta = 0f;
        if (wheel)
        {
            float notches = Mathf.Abs(raw) >= 30f ? raw / 120f : Mathf.Sign(raw) * Mathf.Max(1f, Mathf.Abs(raw));
            delta = raw == 0f ? 0f : notches * ZoomStepPerNotch;
        }
        else if (Mathf.Abs(raw) > 0.05f)
        {
            delta = raw * ZoomHoldSpeed * Time.unscaledDeltaTime;
        }

        if (delta != 0f)
        {
            float before = targetFOV;
            targetFOV = Mathf.Clamp(targetFOV - delta, minZoomFOV, maxZoomFOV);
            if (!Mathf.Approximately(before, targetFOV))
                PlayZoomSound(targetFOV < before);
        }
        UpdateZoomSound();

        if (playerCam != null)
            playerCam.fieldOfView = Mathf.SmoothDamp(playerCam.fieldOfView, targetFOV, ref zoomVelocity, ZoomSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

        UpdateZoomHUD();
    }

    private void UpdateZoomHUD()
    {
        float currentFOV = playerCam != null
            ? playerCam.fieldOfView
            : normalFOV;

        float zoomAmount = Mathf.InverseLerp(
            normalFOV,
            minZoomFOV,
            currentFOV
        );

        zoomAmount = Mathf.Clamp01(zoomAmount);

        if (cameraHUDZoom != null)
            cameraHUDZoom.ApplyZoom(zoomAmount);

        if (cameraBlink != null)
            cameraBlink.SetZoom(zoomAmount);
        else if (blackBorders != null)
            blackBorders.SetZoom(zoomAmount);
    }

    private void ToggleCameraMode()
    {
        if (!hasCamera || isTransitioning)
            return;

        if (cameraMode)
            CloseCamera();
        else
            OpenCamera();
    }

    private void OpenCamera()
    {
        if (hasCamera && !cameraMode && !isTransitioning && battery.IsEmpty)
        {
            BatteryWarning.Show(true);
            return;
        }

        if (
            !hasCamera ||
            cameraMode ||
            isTransitioning ||
            battery.IsEmpty
        )
        {
            return;
        }

        cameraMode = true;
        closeRequested = false;

        DisablePauseMenu();

        if (crosshair != null)
            crosshair.SetActive(false);

        SyncPhotoCamera();
        StartTransition(true);
    }

    private void CloseCamera()
    {
        if (!cameraMode || isTransitioning)
            return;

        StartTransition(false);
    }

    private AudioSource visorAudio;

    private void PlayVisorSound(bool entering)
    {
        AudioClip clip = Resources.Load<AudioClip>(entering ? "Sfx/cam_on" : "Sfx/cam_off");
        if (clip == null) return;
        if (visorAudio == null)
        {
            visorAudio = gameObject.AddComponent<AudioSource>();
            visorAudio.playOnAwake = false;
            visorAudio.spatialBlend = 0f;
        }
        visorAudio.pitch = Random.Range(0.97f, 1.03f);
        visorAudio.PlayOneShot(clip, 0.45f);
        StopZoomSound();
    }

    private AudioSource zoomAudio;
    private float zoomSoundUntil;

    private void PlayZoomSound(bool zoomingIn)
    {
        if (zoomAudio == null)
        {
            zoomAudio = gameObject.AddComponent<AudioSource>();
            zoomAudio.playOnAwake = false;
            zoomAudio.loop = true;
            zoomAudio.spatialBlend = 0f;
            zoomAudio.clip = Resources.Load<AudioClip>("Sfx/zoom_loop");
        }
        if (zoomAudio.clip == null) return;
        zoomSoundUntil = Time.unscaledTime + 0.14f;
        zoomAudio.pitch = zoomingIn ? 1.12f : 0.88f;
        zoomAudio.volume = 0.3f;
        if (!zoomAudio.isPlaying) zoomAudio.Play();
    }

    private void UpdateZoomSound()
    {
        if (zoomAudio == null || !zoomAudio.isPlaying) return;
        if (Time.unscaledTime > zoomSoundUntil)
        {
            zoomAudio.volume = Mathf.MoveTowards(zoomAudio.volume, 0f, Time.unscaledDeltaTime * 4f);
            if (zoomAudio.volume <= 0.001f) zoomAudio.Stop();
        }
    }

    private void StopZoomSound()
    {
        if (zoomAudio != null) zoomAudio.Stop();
    }

    private void StartTransition(bool entering)
    {
        PlayVisorSound(entering);
        if (transitionCoroutine != null)
            StopCoroutine(transitionCoroutine);

        transitionCoroutine = StartCoroutine(
            PlayTransition(entering)
        );
    }

    private IEnumerator PlayTransition(bool entering)
    {
        isTransitioning = true;

        float startFOV = playerCam != null
            ? playerCam.fieldOfView
            : normalFOV;

        float target = entering
            ? zoomFOV
            : normalFOV;

        float duration = entering
            ? enterTransitionTime
            : exitTransitionTime;

        duration = Mathf.Max(0.001f, duration);

        Coroutine blinkAnimation = null;
        float time = 0f;

        if (entering)
        {
            SyncPhotoCamera();

            SetVisorCameras(true);

            if (cameraHUD != null)
                cameraHUD.SetActive(true);

            if (blackBorders != null)
            {
                blackBorders.ResetBorders();
                blackBorders.SetActive(cameraBlink == null);
            }

            if (cameraHUDZoom != null)
                cameraHUDZoom.ResetHUD();

            if (cameraBlink != null)
                blinkAnimation = cameraBlink.Play();
        }
        else
        {
            if (cameraBlink != null)
                blinkAnimation = cameraBlink.PlayClose();
        }

        while (time < duration)
        {
            time += Time.deltaTime;

            float progress = Mathf.Clamp01(
                time / duration
            );

            float smooth = Mathf.SmoothStep(
                0f,
                1f,
                progress
            );

            if (playerCam != null)
            {
                playerCam.fieldOfView = Mathf.Lerp(
                    startFOV,
                    target,
                    smooth
                );
            }

            targetFOV = Mathf.Lerp(
                startFOV,
                target,
                smooth
            );

            if (entering)
                UpdateZoomHUD();

            yield return null;
        }

        if (blinkAnimation != null)
            yield return blinkAnimation;

        if (entering && cameraMode)
            temporalController.SetCameraMode(true);

        if (playerCam != null)
            playerCam.fieldOfView = target;

        targetFOV = target;

        if (!entering)
        {
            cameraMode = false;
            closeRequested = false;

            temporalController.SetCameraMode(false);

            SetVisorCameras(false);

            if (cameraHUD != null)
                cameraHUD.SetActive(false);

            if (blackBorders != null)
            {
                blackBorders.ResetBorders();
                blackBorders.SetActive(false);
            }

            if (cameraHUDZoom != null)
                cameraHUDZoom.ResetHUD();

            if (crosshair != null)
                crosshair.SetActive(true);

            if (cameraBlink != null)
            {
                Coroutine revealAnimation =
                    cameraBlink.PlayReveal();

                if (revealAnimation != null)
                    yield return revealAnimation;

                cameraBlink.ResetBlink();
            }

            RestorePauseMenu();
        }

        isTransitioning = false;
        transitionCoroutine = null;

        if (entering && (closeRequested || !hasCamera))
            CloseCamera();
    }

    private IEnumerator TakePhoto()
    {
        AlbumController albumCheck = FindFirstObjectByType<AlbumController>();
        if (albumCheck != null && albumCheck.IsFull && cameraMode && !isTransitioning)
        {
            CameraHudFx.AlbumFull();
            yield break;
        }

        if (
            !hasCamera ||
            !canShoot ||
            battery.IsEmpty ||
            !cameraMode ||
            isTransitioning
        )
        {
            yield break;
        }

        canShoot = false;

        SyncPhotoCamera();
        photoCapture.PrepareCamera();

        yield return new WaitForEndOfFrame();

        SyncPhotoCamera();

        temporalController.Detect(playerCam, this);

        if (photoData != null && playerCam != null)
        {
            photoData.RegisterPhotographedLocations(
                playerCam
            );
        }

        HiddenFigure.CheckPhoto(playerCam);
        PhotoGuide.OnPhotoTaken(playerCam);

        Texture2D photo = photoCapture.Capture();

        photoCapture.ProcessPhoto(photo);
        TryStunEnemy();

        if (photo != null && cameraOverheat != null)
            cameraOverheat.RegisterPhotoHeat();

        yield return StartCoroutine(
            photoCapture.PlayFlash()
        );

        if (photoData != null)
        {
            yield return new WaitForSeconds(
                photoData.PreviewDuration
            );

            yield return new WaitForSeconds(
                photoData.Cooldown
            );
        }

        battery.Use(1);

        if (battery.IsEmpty && cameraMode && !isTransitioning)
            CloseCamera();

        canShoot = true;
    }

    [Header("Flash contra o inimigo")]
    [SerializeField] private float stunRange = 7f;
    [SerializeField] private float stunSeconds = 4f;

    private TemporalEraserController enemyCache;

    private void TryStunEnemy()
    {
        if (playerCam == null)
            return;

        if (enemyCache == null)
            enemyCache = FindFirstObjectByType<TemporalEraserController>();
        if (enemyCache == null || !enemyCache.isActiveAndEnabled)
            return;

        Vector3 chest = enemyCache.transform.position + Vector3.up * 1.3f;
        Vector3 view = playerCam.WorldToViewportPoint(chest);
        if (view.z <= 0f || view.z > stunRange || Mathf.Abs(view.x - 0.5f) > 0.3f || Mathf.Abs(view.y - 0.5f) > 0.35f)
            return;

        GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
        Transform playerRoot = playerGo != null ? playerGo.transform : transform;
        Vector3 from = playerCam.transform.position;
        foreach (RaycastHit hit in Physics.RaycastAll(from, (chest - from).normalized, Vector3.Distance(from, chest), ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(enemyCache.transform) || hit.transform.IsChildOf(playerRoot))
                continue;
            return;
        }

        enemyCache.Stun(stunSeconds);
    }

    public void ForceCloseImmediate()
    {
        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }
        StopZoomSound();
        bool wasOpen = cameraMode || isTransitioning;
        if (cameraBlink != null) cameraBlink.StopAllCoroutines();
        cameraMode = false;
        closeRequested = false;
        isTransitioning = false;
        zoomVelocity = 0f;
        targetFOV = normalFOV;
        if (playerCam != null) playerCam.fieldOfView = normalFOV;
        if (!wasOpen) return;
        if (temporalController != null) temporalController.SetCameraMode(false);
        SetVisorCameras(false);
        if (cameraHUD != null) cameraHUD.SetActive(false);
        if (blackBorders != null)
        {
            blackBorders.ResetBorders();
            blackBorders.SetActive(false);
        }
        if (cameraHUDZoom != null) cameraHUDZoom.ResetHUD();
        if (crosshair != null) crosshair.SetActive(true);
        if (cameraBlink != null) cameraBlink.ResetBlink();
        RestorePauseMenu();
    }

    public bool TryExitCameraMode()
    {
        if (!cameraMode)
            return isTransitioning;

        if (!isTransitioning)
            CloseCamera();

        return true;
    }

    private void DisablePauseMenu()
    {
        if (pauseMenu != null)
            pauseMenu.enabled = false;
    }

    private void RestorePauseMenu()
    {
        if (pauseMenu == null)
            return;

        if (pauseRestoreCoroutine != null)
            StopCoroutine(pauseRestoreCoroutine);

        pauseRestoreCoroutine = StartCoroutine(
            RestorePauseMenuNextFrame()
        );
    }

    private IEnumerator RestorePauseMenuNextFrame()
    {
        yield return null;

        if (pauseMenu != null)
            pauseMenu.enabled = true;

        pauseRestoreCoroutine = null;
    }

    private void ResetEffects()
    {
        targetFOV = normalFOV;

        if (playerCam != null)
            playerCam.fieldOfView = normalFOV;

        if (blackBorders != null)
        {
            blackBorders.ResetBorders();
            blackBorders.SetActive(false);
        }

        if (cameraHUDZoom != null)
            cameraHUDZoom.ResetHUD();

        if (cameraBlink != null)
            cameraBlink.ResetBlink();
    }

    public void AddBattery(int amount)
    {
        if (battery != null)
            battery.Add(amount);
    }

    public bool CanReceiveBattery()
    {
        return battery != null && battery.CanReceive;
    }

    public bool IsBatteryFull()
    {
        return battery != null && battery.IsFull;
    }

    public void OnCameraLost()
    {
        if (!hasCamera)
            return;

        hasCamera = false;

        if (!cameraMode)
            return;

        if (cameraBlink != null)
            cameraBlink.PrepareOverheat();

        if (isTransitioning)
            closeRequested = true;
        else
            CloseCamera();
    }

    public void OnCameraRecovered()
    {
        hasCamera = true;
    }

    private void OnDisable()
    {
        if (playerCam != null)
            playerCam.enabled = true;

        if (gameObject.activeInHierarchy)
            return;

        canShoot = true;
        isTransitioning = false;
        transitionCoroutine = null;
    }

    private void SetVisorCameras(bool visor)
    {
        if (photoCam == null || playerCam == null || photoCam == playerCam)
            return;

        photoCam.enabled = visor;
        playerCam.enabled = !visor;
    }

    private void OnDestroy()
    {
        if (pauseRestoreCoroutine != null)
            StopCoroutine(pauseRestoreCoroutine);

        photoCapture?.Release();
    }
}
