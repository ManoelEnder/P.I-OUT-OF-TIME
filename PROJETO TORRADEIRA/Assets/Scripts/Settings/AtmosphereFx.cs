using UnityEngine;
using UnityEngine.SceneManagement;

// Poeira no ar em volta do jogador (pontinhos que flutuam devagar e pegam a luz da lanterna),
// so na qualidade Alta. Barato: um ParticleSystem pequeno que acompanha a camera.
public class AtmosphereFx : MonoBehaviour
{
    private ParticleSystem dust;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => TryInstall(s);
        TryInstall(SceneManager.GetActiveScene());
    }

    private static void TryInstall(Scene s)
    {
        if (s.name != "Principal" || FindFirstObjectByType<AtmosphereFx>() != null) return;
        new GameObject("AtmosphereFx").AddComponent<AtmosphereFx>().Build();
    }

    private void Build()
    {
        dust = gameObject.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = dust.main;
        main.loop = true;
        main.startLifetime = 9f;
        main.startSpeed = 0.02f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f);
        main.startColor = new Color(0.9f, 0.88f, 0.8f, 0.35f);
        main.maxParticles = 160;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = dust.emission;
        emission.rateOverTime = 16f;
        var shape = dust.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(7f, 3f, 7f);
        var noise = dust.noise;
        noise.enabled = true;
        noise.strength = 0.05f;
        noise.frequency = 0.2f;
        var col = dust.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        ParticleSystemRenderer r = GetComponent<ParticleSystemRenderer>();
        r.material = new Material(Shader.Find("Sprites/Default"));
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        dust.Play();
        GameSettings.Changed += Apply;
        Apply();
    }

    private void OnDestroy() => GameSettings.Changed -= Apply;

    private void Apply()
    {
        if (dust == null) return;
        bool on = GameSettings.Quality == GraphicsQuality.High;
        var e = dust.emission;
        e.enabled = on;
        if (!on) dust.Clear();
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam != null) transform.position = cam.transform.position;
    }
}
