using System;
using System.Collections.Generic;
using UnityEngine;

// Biblioteca única de efeitos curtos, todos sintetizados aqui (nada de arquivo faltando).
// Play = 2D (interface). PlayAt = 3D no mundo.
public static class UiSound
{
    public enum Kind
    {
        Hover, Click, Back, Toggle, Slider,
        Open, Close, PageTurn, Write, Stamp,
        Pickup, Battery, Piece, TapePiece, CameraBack,
        Save, Denied, Objective, Discover,
        RadarUp, RadarDown,
        ChairScrape, ChairCreak, Cloth, Keyboard, CrtOn, CrtOff, Sit, Stand,
        SquelchIn, SquelchOut, PageBump,
        DoorLocked, DoorUnlock,
    }

    private const int Rate = 44100;
    private static readonly Dictionary<Kind, AudioClip> cache = new Dictionary<Kind, AudioClip>();
    private static AudioSource ui;
    private static readonly Dictionary<Kind, float> last = new Dictionary<Kind, float>();

    public static void Play(Kind kind, float volume = 1f)
    {
        if (!Ready(kind)) return;
        AudioSource s = Source();
        s.pitch = 1f;
        s.PlayOneShot(Get(kind), volume * BaseVolume(kind) * GameSettings.EffectsVolume);
    }

    public static void PlayAt(Kind kind, Vector3 position, float volume = 1f, float maxDistance = 12f)
    {
        if (!Ready(kind)) return;
        GameObject go = new GameObject("Sfx_" + kind);
        go.transform.position = position;
        AudioSource s = go.AddComponent<AudioSource>();
        s.spatialBlend = 1f;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.minDistance = 1f;
        s.maxDistance = maxDistance;
        s.dopplerLevel = 0f;
        s.pitch = UnityEngine.Random.Range(0.96f, 1.04f);
        AudioClip c = Get(kind);
        s.PlayOneShot(c, volume * BaseVolume(kind) * GameSettings.EffectsVolume);
        UnityEngine.Object.Destroy(go, c.length + 0.2f);
    }

    // Evita metralhar o mesmo som (hover passando por vários botões, slider arrastando).
    private static bool Ready(Kind kind)
    {
        float gap = kind == Kind.Slider ? 0.06f : kind == Kind.Hover ? 0.04f : 0.02f;
        float now = Time.unscaledTime;
        if (last.TryGetValue(kind, out float t) && now - t < gap) return false;
        last[kind] = now;
        return true;
    }

    private static AudioSource Source()
    {
        if (ui != null) return ui;
        GameObject go = new GameObject("UiSound");
        go.hideFlags = HideFlags.HideInHierarchy;
        UnityEngine.Object.DontDestroyOnLoad(go);
        ui = go.AddComponent<AudioSource>();
        ui.spatialBlend = 0f;
        ui.ignoreListenerPause = true;
        ui.bypassListenerEffects = true;
        ui.playOnAwake = false;
        return ui;
    }

    private static float BaseVolume(Kind k) => k switch
    {
        Kind.Hover => 0.18f,
        Kind.Slider => 0.2f,
        Kind.Click or Kind.Back or Kind.Toggle => 0.4f,
        Kind.Keyboard => 0.35f,
        Kind.SquelchIn or Kind.SquelchOut => 0.28f,
        _ => 0.6f,
    };

    public static AudioClip Get(Kind kind)
    {
        if (cache.TryGetValue(kind, out AudioClip c) && c != null) return c;
        c = Build(kind);
        cache[kind] = c;
        return c;
    }

    private static AudioClip Build(Kind k)
    {
        var r = new System.Random((int)k * 7919 + 13);
        switch (k)
        {
            case Kind.Hover: return Make(k, 0.035f, (t, n) => Tone(t, 2600f) * Exp(t, 140f) * 0.5f + Noise(r) * Exp(t, 300f) * 0.25f);
            case Kind.Click: return Make(k, 0.07f, (t, n) => Noise(r) * Exp(t, 180f) * 0.8f + Tone(t, 1500f) * Exp(t, 90f) * 0.45f + Tone(t, 380f) * Exp(t, 60f) * 0.3f);
            case Kind.Back: return Make(k, 0.08f, (t, n) => Noise(r) * Exp(t, 160f) * 0.7f + Tone(t, 900f) * Exp(t, 70f) * 0.4f + Tone(t, 240f) * Exp(t, 50f) * 0.35f);
            case Kind.Toggle: return Make(k, 0.11f, (t, n) => (t < 0.045f ? Noise(r) * Exp(t, 200f) : Noise(r) * Exp(t - 0.05f, 220f) * 0.8f) + Tone(t, 1100f) * Exp(t, 80f) * 0.25f);
            case Kind.Slider: return Make(k, 0.025f, (t, n) => Tone(t, 3200f) * Exp(t, 250f) * 0.5f);
            case Kind.Open: return Swish(k, r, 0.28f, 0.04f, 0.4f, 0f);
            case Kind.Close: return Swish(k, r, 0.24f, 0.35f, 0.05f, 0f);
            case Kind.PageTurn: return Swish(k, r, 0.34f, 0.1f, 0.5f, 0.6f);
            case Kind.Write: return Make(k, 0.45f, (t, n) => Noise(r) * (0.5f + 0.5f * Mathf.Sin(t * 70f)) * Win(t, 0.45f) * 0.35f);
            case Kind.Stamp: return Make(k, 0.2f, (t, n) => Tone(t, Mathf.Lerp(120f, 60f, t / 0.2f)) * Exp(t, 25f) + Noise(r) * Exp(t, 90f) * 0.6f);
            case Kind.Pickup: return Make(k, 0.3f, (t, n) => Noise(r) * Exp(t, 140f) * 0.6f + Metal(t, 1700f, 40f) * 0.35f + Tone(t, 140f) * Exp(t, 35f) * 0.4f);
            case Kind.Battery: return Make(k, 0.75f, (t, n) => Noise(r) * Exp(t, 160f) * 0.7f + Metal(t, 2300f, 55f) * 0.3f + (t > 0.13f ? Noise(r) * Exp(t - 0.13f, 260f) * 0.5f + Metal(t - 0.13f, 3400f, 90f) * 0.25f : 0f) + (t > 0.2f ? Tone(t, 50f + 900f * Mathf.Clamp01((t - 0.2f) / 0.5f)) * Win(t - 0.2f, 0.55f) * 0.05f : 0f));
            case Kind.Piece: return Make(k, 1.1f, (t, n) => Tone(t, Mathf.Lerp(95f, 60f, Mathf.Clamp01(t / 0.3f))) * Exp(t, 9f) * 0.8f + Noise(r) * Exp(t, 70f) * 0.5f + Metal(t, 410f, 6f) * 0.35f + Noise(r) * Win(t - 0.15f, 0.8f) * 0.06f);
            case Kind.TapePiece: return Make(k, 0.4f, (t, n) => Noise(r) * Exp(t, 90f) * 0.7f + Tone(t, 160f) * Exp(t, 30f) * 0.5f + (t > 0.12f ? Noise(r) * Exp(t - 0.12f, 120f) * 0.5f : 0f));
            case Kind.CameraBack: return Make(k, 0.55f, (t, n) => Noise(r) * Exp(t, 150f) * 0.7f + Metal(t, 1900f, 45f) * 0.3f + (t > 0.18f ? Noise(r) * Exp(t - 0.18f, 200f) * 0.6f + Tone(t - 0.18f, 160f) * Exp(t - 0.18f, 30f) * 0.4f : 0f));
            case Kind.Save: return Make(k, 0.22f, (t, n) => Noise(r) * (Exp(t, 260f) + (t > 0.11f ? Exp(t - 0.11f, 260f) : 0f)) * 0.7f);
            case Kind.Denied: return Make(k, 0.28f, (t, n) => Square(t, 140f) * Win(t, 0.28f) * 0.25f + Square(t, 147f) * Win(t, 0.28f) * 0.2f);
            case Kind.Objective: return Make(k, 0.5f, (t, n) => Noise(r) * Exp(t, 200f) * 0.5f + (t > 0.09f ? Noise(r) * Exp(t - 0.09f, 200f) * 0.4f : 0f) + Tone(t, 120f) * Exp(t, 20f) * 0.3f);
            case Kind.Discover: return Make(k, 1.4f, (t, n) => (Tone(t, 55f) * 0.5f + Tone(t, 82.4f) * 0.25f + Noise(r) * 0.15f) * Win(t, 1.4f) * 0.6f);
            case Kind.RadarUp: return Make(k, 0.3f, (t, n) => Noise(r) * Mathf.Sin(t * 600f) * Win(t, 0.22f) * 0.25f + (t > 0.22f ? Tone(t, 1800f) * Exp(t - 0.22f, 40f) * 0.4f : 0f));
            case Kind.RadarDown: return Make(k, 0.22f, (t, n) => Noise(r) * Mathf.Sin(t * 500f) * Win(t, 0.22f) * 0.25f);
            case Kind.ChairScrape: return Make(k, 0.6f, (t, n) => Bandpass(r, t, 0.6f) * (0.6f + 0.4f * Mathf.Sin(t * 95f)) * Win(t, 0.6f) * 0.8f);
            case Kind.ChairCreak: return Make(k, 0.5f, (t, n) => Saw(t, 180f + Mathf.Sin(t * 9f) * 40f + t * 60f) * Win(t, 0.5f) * (0.5f + 0.5f * Mathf.Sin(t * 47f)) * 0.22f);
            case Kind.Cloth: return Swish(k, r, 0.4f, 0.2f, 0.3f, 0.9f);
            case Kind.Keyboard: return Make(k, 0.5f, (t, n) => KeyClacks(r, t));
            case Kind.CrtOn: return Make(k, 0.9f, (t, n) => Tone(t, 15700f) * Win(t, 0.9f) * 0.05f + Tone(t, Mathf.Lerp(40f, 60f, t)) * Exp(t, 6f) * 0.6f + Noise(r) * Exp(t, 30f) * 0.4f);
            case Kind.CrtOff: return Make(k, 0.5f, (t, n) => Tone(t, Mathf.Lerp(900f, 60f, t / 0.5f)) * Exp(t, 8f) * 0.3f + Noise(r) * Exp(t, 40f) * 0.3f);
            case Kind.Sit: return Make(k, 0.45f, (t, n) => Tone(t, 90f) * Exp(t, 14f) * 0.6f + Bandpass(r, t, 0.45f) * Exp(t, 9f) * 0.4f);
            case Kind.Stand: return Make(k, 0.4f, (t, n) => Bandpass(r, t, 0.4f) * Win(t, 0.4f) * 0.4f + Tone(t, 120f) * Exp(t, 20f) * 0.3f);
            case Kind.SquelchIn: return Make(k, 0.14f, (t, n) => Noise(r) * Win(t, 0.14f) * 0.45f + (t < 0.05f ? Tone(t, 1400f) * 0.2f : 0f));
            case Kind.PageBump: return Make(k, 0.25f, (t, n) => Tone(t, Mathf.Lerp(140f, 80f, t / 0.25f)) * Exp(t, 22f) * 0.7f + Noise(r) * Exp(t, 90f) * 0.35f);
            case Kind.DoorLocked: return Make(k, 0.8f, (t, n) => LockedRattle(r, t));
            case Kind.DoorUnlock: return Make(k, 0.7f, (t, n) => Saw(t, 180f + 260f * t) * Win(t, 0.32f) * 0.05f + Noise(r) * Win(t, 0.32f) * 0.04f
                + (t > 0.33f ? Tone(t - 0.33f, 105f) * Exp(t - 0.33f, 28f) * 0.6f + Metal(t - 0.33f, 1750f, 70f) * 0.4f + Noise(r) * Exp(t - 0.33f, 220f) * 0.55f : 0f));
            case Kind.SquelchOut: return Make(k, 0.18f, (t, n) => Noise(r) * Exp(t, 22f) * 0.45f + (t > 0.03f && t < 0.08f ? Tone(t, 1000f) * 0.2f : 0f));
        }
        return Make(k, 0.05f, (t, n) => 0f);
    }

    private static AudioClip Make(Kind k, float seconds, Func<float, int, float> f)
    {
        int n = Mathf.Max(1, (int)(Rate * seconds));
        float[] d = new float[n];
        float peak = 0.0001f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float v = f(t, i);
            int fade = Rate / 200;
            if (i > n - fade) v *= (n - i) / (float)fade;
            d[i] = v;
            peak = Mathf.Max(peak, Mathf.Abs(v));
        }
        float gain = peak > 0.95f ? 0.95f / peak : 1f;
        for (int i = 0; i < n; i++) d[i] *= gain;
        AudioClip c = AudioClip.Create("Sfx_" + k, n, 1, Rate, false);
        c.SetData(d, 0);
        return c;
    }

    // Ruído filtrado que abre e fecha: papel, pano, "whoosh".
    private static AudioClip Swish(Kind k, System.Random r, float seconds, float from, float to, float grain)
    {
        float lp = 0f, prev = 0f;
        return Make(k, seconds, (t, n) =>
        {
            float u = t / seconds;
            float bright = Mathf.Lerp(from, to, u) + 0.02f;
            float x = Noise(r);
            lp += (x - lp) * bright;
            float hp = lp - prev;
            prev = lp;
            float crinkle = grain > 0f && r.NextDouble() < 0.004 * grain ? Noise(r) * 2f : 0f;
            return (lp * 0.6f + hp * 1.2f + crinkle) * Mathf.Sin(u * Mathf.PI) * 0.6f;
        });
    }

    private static float KeyClacks(System.Random r, float t)
    {
        float[] at = { 0f, 0.09f, 0.16f, 0.27f, 0.34f };
        float s = 0f;
        foreach (float a in at)
        {
            if (t < a) continue;
            float u = t - a;
            s += Noise(r) * Exp(u, 260f) * 0.6f + Tone(u, 2100f) * Exp(u, 120f) * 0.25f + Tone(u, 300f) * Exp(u, 80f) * 0.2f;
        }
        return s;
    }

    // maçaneta forçada três vezes (lingueta batendo no trinco) + o zumbido da trava elétrica do cientista
    private static float LockedRattle(System.Random r, float t)
    {
        float s = 0f;
        foreach (float a in new[] { 0f, 0.13f, 0.26f })
        {
            if (t < a) continue;
            float u = t - a;
            s += Noise(r) * Exp(u, 170f) * 0.55f + Metal(u, 1150f, 55f) * 0.45f + Tone(u, 82f) * Exp(u, 24f) * 0.55f;
        }
        if (t > 0.42f) s += (Square(t, 96f) * 0.5f + Square(t, 101f) * 0.4f) * Win(t - 0.42f, 0.34f) * 0.09f;
        return Mathf.Clamp(s, -1f, 1f);
    }

    private static float bpLow, bpHigh;
    private static float Bandpass(System.Random r, float t, float len)
    {
        float x = Noise(r);
        bpLow += (x - bpLow) * 0.25f;
        bpHigh += (bpLow - bpHigh) * 0.05f;
        return (bpLow - bpHigh) * 2f;
    }

    private static float Tone(float t, float f) => t < 0f ? 0f : Mathf.Sin(2f * Mathf.PI * f * t);
    // parciais inarmônicos: metal/plástico batendo (nada de nota musical)
    private static float Metal(float t, float f, float decay) => t < 0f ? 0f : (Mathf.Sin(6.2832f * f * t) + Mathf.Sin(6.2832f * f * 1.47f * t) * 0.6f + Mathf.Sin(6.2832f * f * 2.83f * t) * 0.35f) * Mathf.Exp(-t * decay) * 0.5f;
    private static float Square(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t) >= 0f ? 1f : -1f;
    private static float Saw(float t, float f) => 2f * Mathf.Repeat(f * t, 1f) - 1f;
    private static float Exp(float t, float k) => t < 0f ? 0f : Mathf.Exp(-t * k);
    private static float Win(float t, float len) => t < 0f || t > len ? 0f : Mathf.Sin(t / len * Mathf.PI);
    private static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
}
