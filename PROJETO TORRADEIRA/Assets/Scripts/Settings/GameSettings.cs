using System;
using UnityEngine;

public enum SubtitleSize { Small = 0, Medium = 1, Large = 2, Huge = 3 }
public enum ColorBlindMode { Off = 0, Protanopia = 1, Deuteranopia = 2, Tritanopia = 3 }
public enum Difficulty { Easy = 0, Normal = 1, Hard = 2 }
public enum GraphicsQuality { Low = 0, Medium = 1, High = 2 }

// Opcoes do jogo (acessibilidade, audio, controles e dificuldade), salvas entre sessoes.
// Todo sistema que tem efeito visual, sonoro ou de dificuldade le daqui.
public static class GameSettings
{
    public static event Action Changed;

    private static int GetI(string k, int d) => PlayerPrefs.GetInt("Opt_" + k, d);
    private static float GetF(string k, float d) => PlayerPrefs.GetFloat("Opt_" + k, d);

    private static void SetI(string k, int v)
    {
        PlayerPrefs.SetInt("Opt_" + k, v);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    private static void SetF(string k, float v)
    {
        PlayerPrefs.SetFloat("Opt_" + k, v);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // ---------- Legendas ----------
    public static bool Subtitles { get => GetI("Subtitles", 1) == 1; set => SetI("Subtitles", value ? 1 : 0); }
    public static SubtitleSize SubtitleSize { get => (SubtitleSize)GetI("SubtitleSize", 1); set => SetI("SubtitleSize", (int)value); }
    public static bool SubtitleBackground { get => GetI("SubtitleBg", 0) == 1; set => SetI("SubtitleBg", value ? 1 : 0); }

    public static float SubtitleScale => SubtitleSize switch
    {
        SubtitleSize.Small => 0.8f,
        SubtitleSize.Large => 1.3f,
        SubtitleSize.Huge => 1.65f,
        _ => 1f,
    };

    // ---------- Reducao de efeitos ----------
    public static bool ScreenShake { get => GetI("Shake", 1) == 1; set => SetI("Shake", value ? 1 : 0); }
    public static bool Glitch { get => GetI("Glitch", 1) == 1; set => SetI("Glitch", value ? 1 : 0); }
    public static bool Grain { get => GetI("Grain", 1) == 1; set => SetI("Grain", value ? 1 : 0); }
    public static bool MotionBlur { get => GetI("MotionBlur", 1) == 1; set => SetI("MotionBlur", value ? 1 : 0); }
    public static bool HeadBob { get => GetI("HeadBob", 1) == 1; set => SetI("HeadBob", value ? 1 : 0); }
    public static bool MildJumpscare { get => GetI("MildJumpscare", 0) == 1; set => SetI("MildJumpscare", value ? 1 : 0); }
    public static ColorBlindMode ColorBlind { get => (ColorBlindMode)GetI("ColorBlind", 0); set => SetI("ColorBlind", (int)value); }
    public static bool LargeUI { get => GetI("LargeUI", 0) == 1; set => SetI("LargeUI", value ? 1 : 0); }

    // Fatores prontos para os sistemas usarem (0 = efeito desligado).
    public static float ShakeScale => ScreenShake ? (FlashSettings.Enabled ? 1f : 0.6f) : 0f;
    public static float GlitchScale => Glitch ? (FlashSettings.Enabled ? 1f : 0.45f) : 0.1f;
    public static float BobScale => HeadBob ? 1f : 0f;

    // ---------- Controles ----------
    public static bool InvertY { get => GetI("InvertY", 0) == 1; set => SetI("InvertY", value ? 1 : 0); }
    public static float GamepadLookSpeed { get => GetF("PadLook", 1f); set => SetF("PadLook", Mathf.Clamp(value, 0.3f, 3f)); }

    // ---------- Audio (canais) ----------
    // Volume geral fica no AudioSettings (AudioListener). Estes multiplicam cada canal.
    public static float MusicVolume { get => GetF("VolMusic", 1f); set => SetF("VolMusic", Mathf.Clamp01(value)); }
    public static float VoiceVolume { get => GetF("VolVoice", 1f); set => SetF("VolVoice", Mathf.Clamp01(value)); }
    public static float AmbientVolume { get => GetF("VolAmbient", 1f); set => SetF("VolAmbient", Mathf.Clamp01(value)); }
    public static float EffectsVolume { get => GetF("VolFx", 1f); set => SetF("VolFx", Mathf.Clamp01(value)); }

    // ---------- Graficos ----------
    // Baixa = perfil Mobile do URP; Media = PC; Alta = PC + poeira no ar.
    public static GraphicsQuality Quality { get => (GraphicsQuality)GetI("Quality", 2); set => SetI("Quality", (int)value); }

    // ---------- Dificuldade ----------
    public static Difficulty Difficulty { get => (Difficulty)GetI("Difficulty", 1); set => SetI("Difficulty", (int)value); }

    public static void ResetAll()
    {
        foreach (string k in new[] { "Subtitles", "SubtitleSize", "SubtitleBg", "Shake", "Glitch", "Grain", "MotionBlur", "HeadBob",
                                     "MildJumpscare", "ColorBlind", "LargeUI", "InvertY", "PadLook", "VolMusic", "VolVoice",
                                     "VolAmbient", "VolFx", "Difficulty", "Quality" })
            PlayerPrefs.DeleteKey("Opt_" + k);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // Cor de destaque (o vermelho do jogo) trocada para quem tem daltonismo vermelho/verde.
    public static Color Accent => ColorBlind switch
    {
        ColorBlindMode.Protanopia => new Color(0.95f, 0.75f, 0.1f),
        ColorBlindMode.Deuteranopia => new Color(0.95f, 0.75f, 0.1f),
        ColorBlindMode.Tritanopia => new Color(0.9f, 0.2f, 0.45f),
        _ => new Color(0.85f, 0.12f, 0.12f),
    };
}
