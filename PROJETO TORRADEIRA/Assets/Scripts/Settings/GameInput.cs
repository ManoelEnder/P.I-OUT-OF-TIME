using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Entrada central do jogo (teclado/mouse e controle), com troca de teclas salva.
// Os scripts leem daqui em vez de Keyboard.current, entao a troca vale para tudo.
public static class GameInput
{
    private const string SaveKey = "Opt_Bindings";
    private static InputActionMap map;

    public static InputAction Move, Look, Sprint, Jump, Interact, CameraToggle, Shoot, Zoom, Album, Throw, Tapes,
                               Missions, Flashlight, Radar, Pause, Pee, Delete, Confirm, Cancel;

    // Acoes que aparecem na tela de troca de teclas (nome mostrado passa pela traducao).
    public static readonly (string label, string action)[] Rebindable =
    {
        ("Interagir", "Interact"), ("Abrir/fechar visor", "Camera"), ("Tirar foto", "Shoot"), ("Álbum", "Album"),
        ("Missões", "Missions"), ("Lanterna", "Flashlight"), ("Levantar radar", "Radar"), ("Correr", "Sprint"),
        ("Pular", "Jump"), ("Arremessar", "Throw"),
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init() => Ensure();

    public static void Ensure()
    {
        if (map != null) return;
        map = new InputActionMap("Gameplay");

        Move = map.AddAction("Move", InputActionType.Value);
        Move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        Move.AddBinding("<Gamepad>/leftStick");

        Look = map.AddAction("Look", InputActionType.Value);
        Look.AddBinding("<Mouse>/delta");
        Look.AddBinding("<Gamepad>/rightStick");

        Sprint = Button("Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
        Jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
        Interact = Button("Interact", "<Mouse>/leftButton", "<Gamepad>/buttonWest");
        CameraToggle = Button("Camera", "<Keyboard>/c", "<Gamepad>/leftShoulder");
        Shoot = Button("Shoot", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
        Album = Button("Album", "<Keyboard>/tab", "<Gamepad>/select");
        Missions = Button("Missions", "<Keyboard>/m", "<Gamepad>/dpad/up");
        Flashlight = Button("Flashlight", "<Keyboard>/l", "<Gamepad>/dpad/right");
        Radar = Button("Radar", "<Keyboard>/q", "<Gamepad>/rightShoulder");
        Pause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");
        Pee = Button("Pee", "<Keyboard>/u", "<Gamepad>/rightStickPress");
        Throw = Button("Throw", "<Keyboard>/g", "<Gamepad>/dpad/left");
        Tapes = Button("Tapes", "<Keyboard>/v", "<Gamepad>/dpad/down");
        Delete = Button("Delete", "<Keyboard>/x", "<Gamepad>/buttonNorth");
        Delete.AddBinding("<Keyboard>/delete");
        Delete.AddBinding("<Keyboard>/backspace");
        Confirm = Button("Confirm", "<Keyboard>/y", "<Gamepad>/buttonSouth");
        Cancel = Button("Cancel", "<Keyboard>/n", "<Gamepad>/buttonEast");

        Zoom = map.AddAction("Zoom", InputActionType.Value);
        Zoom.AddBinding("<Mouse>/scroll/y");
        Zoom.AddCompositeBinding("1DAxis").With("Positive", "<Gamepad>/dpad/up").With("Negative", "<Gamepad>/dpad/down");

        string saved = PlayerPrefs.GetString(SaveKey, string.Empty);
        if (!string.IsNullOrEmpty(saved))
        {
            try { map.LoadBindingOverridesFromJson(saved); }
            catch { PlayerPrefs.DeleteKey(SaveKey); }
        }
        map.Enable();
    }

    private static InputAction Button(string name, string key, string pad)
    {
        InputAction a = map.AddAction(name, InputActionType.Button);
        a.AddBinding(key).WithGroup("Keyboard");
        a.AddBinding(pad).WithGroup("Gamepad");
        return a;
    }

    public static InputAction Find(string name)
    {
        Ensure();
        return map.FindAction(name);
    }

    // Leituras prontas.
    public static Vector2 MoveValue { get { Ensure(); return Move.ReadValue<Vector2>(); } }
    public static Vector2 LookDelta
    {
        get
        {
            Ensure();
            Vector2 d = Look.ReadValue<Vector2>();
            // Analogico: vira "pixels de mouse por quadro" (mesma sensibilidade do mouse).
            if (Look.activeControl != null && Look.activeControl.device is Gamepad)
                d *= 1500f * Time.deltaTime * GameSettings.GamepadLookSpeed;
            if (GameSettings.InvertY) d.y = -d.y;
            return d;
        }
    }
    public static float ZoomValue { get { Ensure(); return Zoom.ReadValue<float>(); } }
    public static bool Pressed(InputAction a) { Ensure(); return a != null && a.WasPressedThisFrame(); }
    public static bool Held(InputAction a) { Ensure(); return a != null && a.IsPressed(); }

    // ---------- Troca de teclas ----------
    public static string BindingText(string action, bool gamepad)
    {
        InputAction a = Find(action);
        if (a == null) return "-";
        int i = BindingIndex(a, gamepad);
        return i < 0 ? "-" : a.GetBindingDisplayString(i).ToUpperInvariant();
    }

    private static int BindingIndex(InputAction a, bool gamepad)
    {
        for (int i = 0; i < a.bindings.Count; i++)
        {
            InputBinding b = a.bindings[i];
            if (b.isComposite || b.isPartOfComposite) continue;
            bool isPad = b.effectivePath.StartsWith("<Gamepad>");
            if (isPad == gamepad) return i;
        }
        return -1;
    }

    public static void StartRebind(string action, bool gamepad, System.Action<string> done)
    {
        InputAction a = Find(action);
        int index = a != null ? BindingIndex(a, gamepad) : -1;
        if (index < 0) { done?.Invoke(null); return; }
        map.Disable();
        var op = a.PerformInteractiveRebinding(index)
            .WithControlsExcluding("<Mouse>/position")
            .WithControlsExcluding("<Mouse>/delta")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(0.1f);
        op.WithControlsHavingToMatchPath(gamepad ? "<Gamepad>" : "<Keyboard>");
        if (!gamepad) op.WithControlsHavingToMatchPath("<Mouse>");
        op.OnComplete(o =>
        {
            o.Dispose();
            map.Enable();
            Save();
            done?.Invoke(Conflict(action, gamepad));
        });
        op.OnCancel(o =>
        {
            o.Dispose();
            map.Enable();
            done?.Invoke(null);
        });
        op.Start();
    }

    // Outra acao com a mesma tecla? (Interagir e Tirar foto podem dividir: um so vale com o visor aberto.)
    public static string Conflict(string action, bool gamepad)
    {
        InputAction a = Find(action);
        int i = BindingIndex(a, gamepad);
        if (i < 0) return null;
        string path = a.bindings[i].effectivePath;
        foreach ((string label, string other) in Rebindable)
        {
            if (other == action) continue;
            if ((action == "Interact" && other == "Shoot") || (action == "Shoot" && other == "Interact")) continue;
            InputAction b = Find(other);
            int j = BindingIndex(b, gamepad);
            if (j >= 0 && b.bindings[j].effectivePath == path) return label;
        }
        return null;
    }

    public static void ResetBindings()
    {
        Ensure();
        map.RemoveAllBindingOverrides();
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
    }

    private static void Save()
    {
        PlayerPrefs.SetString(SaveKey, map.SaveBindingOverridesAsJson());
        PlayerPrefs.Save();
    }

    // Texto da tela de controles da pausa, com as teclas atuais.
    public static string ControlsList()
    {
        var sb = new System.Text.StringBuilder();
        void Add(string key, string label) => sb.Append("<color=#FFFFFF>").Append(key).Append("</color><pos=170>").Append(Localization.T(label)).Append('\n');
        Add("WASD", "Mover");
        Add(BindingText("Sprint", false), "Correr");
        Add(BindingText("Jump", false), "Pular");
        Add("MOUSE", "Olhar");
        Add(BindingText("Camera", false), "Abrir/fechar visor");
        Add(BindingText("Shoot", false), "Tirar foto (visor)");
        Add("SCROLL", "Zoom do visor");
        Add(BindingText("Interact", false), "Interagir/coletar");
        Add(BindingText("Album", false), "Álbum de fotos");
        Add(BindingText("Missions", false), "Missões");
        Add(BindingText("Radar", false), "Levantar radar");
        Add(BindingText("Flashlight", false), "Lanterna (com o visor)");
        Add(BindingText("Throw", false), "Arremessar (distrai)");
        Add(BindingText("Pause", false), "Pausar");
        return sb.ToString().TrimEnd();
    }

    // Lista de teclas atuais para a tela de controles.
    public static List<(string label, string key)> Describe()
    {
        var list = new List<(string, string)>();
        foreach ((string label, string action) in Rebindable)
            list.Add((label, BindingText(action, false)));
        return list;
    }
}
