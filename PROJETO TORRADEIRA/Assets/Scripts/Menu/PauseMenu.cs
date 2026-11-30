using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class PauseMenu : MonoBehaviour
{
    [Header("Menus")]
    [SerializeField] private GameObject pauseMenu;
    [SerializeField] private GameObject settingsMenu;
    [SerializeField] private GameObject controlsMenu;

    [Header("Player")]
    [SerializeField] private GameObject armsObject;
    [SerializeField] private GameObject crosshair;

    [Header("Camera")]
    [SerializeField] private PhotoCamera photoCamera;

    [Header("Other UI")]
    [SerializeField] private GraphicRaycaster otherCanvasRaycaster;

    [Header("Camera Effects")]
    [SerializeField] private Volume globalVolume;

    [Header("Scene")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    public static bool IsPaused { get; private set; }

    private LensDistortion lensDistortion;
    private float originalDistortion;
    private bool hasLensDistortion;
    private int enabledFrame = -1;

    private void OnEnable()
    {
        enabledFrame = Time.frameCount;
    }

    private void OnDestroy()
    {
        if (IsPaused)
        {
            IsPaused = false;
            Time.timeScale = 1f;
        }
    }

    private void Start()
    {
        IsPaused = false;

        if (pauseMenu != null)
            pauseMenu.SetActive(false);

        if (settingsMenu != null)
            settingsMenu.SetActive(false);

        if (controlsMenu != null)
            controlsMenu.SetActive(false);

        SetupLensDistortion();

        // Visual e animacoes do menu (layout em coluna, fundo, cascata, hover).
        if (GetComponent<PauseMenuView>() == null)
            gameObject.AddComponent<PauseMenuView>().Init(pauseMenu, settingsMenu, controlsMenu);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        // A tela de opcoes cuida do proprio Escape; na montagem o ESC pula a cena.
        if (OptionsMenu.IsOpen || (AssemblyStation.Instance != null && AssemblyStation.Instance.Running))
            return;

        // O Escape que fechou o album ou o visor reativa este script no mesmo quadro.
        if (Time.frameCount == enabledFrame)
            return;

        if (GameInput.Pressed(GameInput.Pause))
            HandleEscape();
    }

    private void HandleEscape()
    {
        if (!IsPaused)
        {
            // Intro, derrota (inclusive o jumpscare) ou outro painel modal ja congelou o jogo.
            if (Time.timeScale <= 0f || DefeatController.IsDefeated)
                return;

            if (photoCamera != null && photoCamera.TryExitCameraMode())
                return;

            PauseGame();
            return;
        }

        if (settingsMenu != null && settingsMenu.activeSelf)
        {
            CloseSettings();
            return;
        }

        if (controlsMenu != null && controlsMenu.activeSelf)
        {
            CloseControls();
            return;
        }

        ResumeGame();
    }

    private void SetupLensDistortion()
    {
        if (globalVolume == null)
            return;

        if (globalVolume.profile.TryGet(out lensDistortion))
        {
            originalDistortion = lensDistortion.intensity.value;
            hasLensDistortion = true;
        }
    }

    private void DisableLensDistortion()
    {
        if (!hasLensDistortion)
            return;

        lensDistortion.intensity.Override(0f);
    }

    private void RestoreLensDistortion()
    {
        if (!hasLensDistortion)
            return;

        lensDistortion.intensity.Override(originalDistortion);
    }

    public void PauseGame()
    {
        IsPaused = true;
        Time.timeScale = 0f;

        RestoreLensDistortion();

        if (pauseMenu != null)
            pauseMenu.SetActive(true);

        if (settingsMenu != null)
            settingsMenu.SetActive(false);

        if (controlsMenu != null)
            controlsMenu.SetActive(false);

        if (armsObject != null)
            armsObject.SetActive(false);

        if (crosshair != null)
            crosshair.SetActive(false);

        if (otherCanvasRaycaster != null)
            otherCanvasRaycaster.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResumeGame()
    {
        RestoreLensDistortion();

        IsPaused = false;
        Time.timeScale = 1f;

        if (pauseMenu != null)
            pauseMenu.SetActive(false);

        if (settingsMenu != null)
            settingsMenu.SetActive(false);

        if (controlsMenu != null)
            controlsMenu.SetActive(false);

        if (armsObject != null)
            armsObject.SetActive(true);

        if (crosshair != null)
            crosshair.SetActive(true);

        if (otherCanvasRaycaster != null)
            otherCanvasRaycaster.enabled = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // Configuracoes agora abrem a tela de Opcoes completa (acessibilidade, audio, controles...).
    public void OpenSettings()
    {
        if (pauseMenu != null)
            pauseMenu.SetActive(false);

        if (settingsMenu != null)
            settingsMenu.SetActive(false);

        DisableLensDistortion();
        OptionsMenu.Open(() =>
        {
            RestoreLensDistortion();
            if (IsPaused && pauseMenu != null)
                pauseMenu.SetActive(true);
        });
    }

    public void CloseSettings()
    {
        RestoreLensDistortion();

        if (settingsMenu != null)
            settingsMenu.SetActive(false);

        if (pauseMenu != null)
            pauseMenu.SetActive(true);
    }

    public void OpenControls()
    {
        // Lista de controles montada com as teclas atuais (inclui troca de teclas).
        if (controlsMenu != null)
            foreach (TMPro.TMP_Text t in controlsMenu.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (t.name == "ControlsText")
                    t.text = GameInput.ControlsList();
        RestoreLensDistortion();

        if (pauseMenu != null)
            pauseMenu.SetActive(false);

        if (controlsMenu != null)
            controlsMenu.SetActive(true);
    }

    public void CloseControls()
    {
        if (controlsMenu != null)
            controlsMenu.SetActive(false);

        if (pauseMenu != null)
            pauseMenu.SetActive(true);
    }

    public void GoToMainMenu()
    {
        RestoreLensDistortion();

        IsPaused = false;
        Time.timeScale = 1f;

        if (otherCanvasRaycaster != null)
            otherCanvasRaycaster.enabled = true;

        GameSave.SaveNow();
        LoadingScreen.Load(mainMenuSceneName);
    }
}