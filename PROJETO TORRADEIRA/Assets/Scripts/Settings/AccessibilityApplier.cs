using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Aplica as opcoes nas cenas: grao e motion blur dos Volumes, filtro de daltonismo e
// volume dos canais de musica e ambiente. Roda em toda cena e quando uma opcao muda.
public class AccessibilityApplier : MonoBehaviour
{
    private static AccessibilityApplier instance;
    private readonly Dictionary<VolumeComponent, float> original = new Dictionary<VolumeComponent, float>();
    private Volume colorVolume;
    private ChannelMixer mixer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        GameObject go = new GameObject("AccessibilityApplier");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        instance = go.AddComponent<AccessibilityApplier>();
        SceneManager.sceneLoaded += (s, m) => instance.Invoke(nameof(Apply), 0.1f);
        GameSettings.Changed += () => instance.Apply();
        instance.Apply();
    }

    private void Apply()
    {
        original.Clear();
        foreach (Volume v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
        {
            if (v == colorVolume || v.sharedProfile == null && v.profile == null) continue;
            VolumeProfile p = v.HasInstantiatedProfile() ? v.profile : v.sharedProfile;
            if (p == null) continue;
            if (p.TryGet(out FilmGrain grain)) Scale(grain, grain.intensity, GameSettings.Grain);
            if (p.TryGet(out MotionBlur blur)) Scale(blur, blur.intensity, GameSettings.MotionBlur);
        }
        ApplyColorBlind();
        ApplyAudio();
        ApplyQuality();
    }

    // Guarda o valor original da cena uma vez e liga/desliga a partir dele.
    private static readonly Dictionary<VolumeComponent, float> baseValues = new Dictionary<VolumeComponent, float>();

    private static void Scale(VolumeComponent c, ClampedFloatParameter p, bool on)
    {
        if (!baseValues.TryGetValue(c, out float b))
        {
            b = p.value;
            baseValues[c] = b;
        }
        p.Override(on ? b : 0f);
    }

    // Filtro de daltonismo (aproximado) com Channel Mixer, acima dos outros volumes.
    private void ApplyColorBlind()
    {
        ColorBlindMode mode = GameSettings.ColorBlind;
        if (mode == ColorBlindMode.Off)
        {
            if (colorVolume != null) colorVolume.weight = 0f;
            return;
        }
        if (colorVolume == null)
        {
            colorVolume = gameObject.AddComponent<Volume>();
            colorVolume.isGlobal = true;
            colorVolume.priority = 500f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            colorVolume.profile = profile;
            mixer = profile.Add<ChannelMixer>(true);
        }
        colorVolume.weight = 1f;
        // Desloca o que a pessoa nao distingue para canais que ela enxerga (valores em %).
        Vector3 r, g, b;
        switch (mode)
        {
            case ColorBlindMode.Protanopia: r = new Vector3(56.7f, 43.3f, 0f); g = new Vector3(55.8f, 44.2f, 0f); b = new Vector3(0f, 24.2f, 75.8f); break;
            case ColorBlindMode.Deuteranopia: r = new Vector3(62.5f, 37.5f, 0f); g = new Vector3(70f, 30f, 0f); b = new Vector3(0f, 30f, 70f); break;
            default: r = new Vector3(95f, 5f, 0f); g = new Vector3(0f, 43.3f, 56.7f); b = new Vector3(0f, 47.5f, 52.5f); break;
        }
        // Inverso aproximado: realca a diferenca em vez de simular a perda.
        mixer.redOutRedIn.Override(200f - r.x); mixer.redOutGreenIn.Override(-r.y); mixer.redOutBlueIn.Override(-r.z);
        mixer.greenOutRedIn.Override(-g.x * 0.5f); mixer.greenOutGreenIn.Override(100f + g.x * 0.5f); mixer.greenOutBlueIn.Override(0f);
        mixer.blueOutRedIn.Override(r.y * 0.5f); mixer.blueOutGreenIn.Override(0f); mixer.blueOutBlueIn.Override(100f);
    }

    private static void ApplyQuality()
    {
        int levels = QualitySettings.names.Length;
        int target = GameSettings.Quality == GraphicsQuality.Low ? 0 : levels - 1;
        if (QualitySettings.GetQualityLevel() != target) QualitySettings.SetQualityLevel(target, true);
    }

    private static void ApplyAudio()
    {
        if (MusicManager.instance != null) MusicManager.instance.ApplyChannelVolume();
        foreach (AmbientSoundManager a in FindObjectsByType<AmbientSoundManager>(FindObjectsSortMode.None))
            a.ApplyChannelVolume();
    }
}
