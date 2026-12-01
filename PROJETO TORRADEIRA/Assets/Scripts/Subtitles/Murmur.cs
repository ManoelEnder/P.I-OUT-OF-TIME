using UnityEngine;

public static class Murmur
{
    private const int Rate = 32000;

    private struct Voice
    {
        public float pitch, formant, breath, radio, speed, volume;
    }

    private static readonly float[,] Vowels =
    {
        { 730f, 1090f }, { 530f, 1840f }, { 300f, 2240f }, { 570f, 840f }, { 330f, 870f }, { 660f, 1700f }, { 440f, 1020f },
    };

    private static AudioSource source;
    private static float lastPlayed = -10f;

    public static void Play(Speaker speaker, string text, int tier = 0)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (Time.unscaledTime - lastPlayed < 0.15f) return;
        lastPlayed = Time.unscaledTime;
        Voice v = VoiceFor(speaker, tier);
        AudioClip clip = Build(text, v, Random.Range(int.MinValue, int.MaxValue));
        AudioSource s = Source();
        s.pitch = 1f;
        s.PlayOneShot(clip, v.volume * GameSettings.VoiceVolume);
        Object.Destroy(clip, clip.length + 0.5f);
    }

    private static AudioSource Source()
    {
        if (source != null) return source;
        GameObject go = new GameObject("Murmur");
        go.hideFlags = HideFlags.HideInHierarchy;
        Object.DontDestroyOnLoad(go);
        source = go.AddComponent<AudioSource>();
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        source.bypassListenerEffects = true;
        return source;
    }

    private static Voice VoiceFor(Speaker s, int tier)
    {
        float r = Random.Range(-1f, 1f);
        switch (s)
        {
            case Speaker.Player:
                return new Voice { pitch = 168f + r * 10f, formant = 1.12f, breath = 0.35f, radio = 0f, speed = 1.08f, volume = 0.32f };
            case Speaker.Narrator:
                return new Voice { pitch = 102f + r * 5f, formant = 0.94f, breath = 0.12f, radio = 0.4f, speed = 0.88f, volume = 0.36f };
            default:
                return new Voice { pitch = 108f + tier * 9f + r * 6f, formant = 0.96f, breath = 0.1f, radio = 0.4f, speed = 0.95f + tier * 0.06f, volume = 0.3f + tier * 0.025f };
        }
    }

    private static AudioClip Build(string text, Voice v, int seed)
    {
        System.Random rng = new System.Random(seed);
        int syllables = 0, pauses = 0;
        bool question = text.TrimEnd().EndsWith("?");
        foreach (string word in text.Split(' '))
        {
            int vowels = 0;
            foreach (char ch in word) if ("aeiouáéíóúâêôãõàAEIOUÁÉÍÓÚÂÊÔÃÕ".IndexOf(ch) >= 0) vowels++;
            syllables += Mathf.Clamp(vowels, 1, 3);
            if (word.EndsWith(",") || word.EndsWith(".") || word.EndsWith("!") || word.EndsWith("?") || word.EndsWith("…")) pauses++;
        }
        syllables = Mathf.Clamp(Mathf.RoundToInt(syllables * 0.55f), 2, 16);
        float sylLen = 0.12f / v.speed;
        float total = syllables * sylLen + pauses * 0.12f + 0.25f;
        int n = Mathf.CeilToInt(total * Rate);
        float[] data = new float[n];

        float phase = 0f;
        float b0 = 0f, b1 = 0f, c0 = 0f, c1 = 0f;
        float lpState = 0f, hpState = 0f, hpPrev = 0f;
        int sampleIndex = 0;
        int prevVowel = rng.Next(Vowels.GetLength(0));
        int pauseEvery = pauses > 0 ? Mathf.Max(2, syllables / (pauses + 1)) : 999;

        for (int s = 0; s < syllables; s++)
        {
            int vowel = rng.Next(Vowels.GetLength(0));
            if (vowel == prevVowel) vowel = (vowel + 1 + rng.Next(3)) % Vowels.GetLength(0);
            float f1a = Vowels[prevVowel, 0] * v.formant, f2a = Vowels[prevVowel, 1] * v.formant;
            float f1b = Vowels[vowel, 0] * v.formant, f2b = Vowels[vowel, 1] * v.formant;
            prevVowel = vowel;
            float len = sylLen * (0.75f + (float)rng.NextDouble() * 0.6f);
            int sn = Mathf.Min((int)(len * Rate), n - sampleIndex - 1);
            bool consonant = rng.NextDouble() < 0.55;
            float stress = 0.75f + (float)rng.NextDouble() * 0.4f;
            for (int i = 0; i < sn; i++, sampleIndex++)
            {
                float k = i / (float)sn;
                float tAll = sampleIndex / (float)n;
                float contour = 1f + 0.06f * Mathf.Sin(tAll * 6.3f + seed) - 0.12f * tAll + (question && tAll > 0.75f ? (tAll - 0.75f) * 1.2f : 0f);
                float f0 = v.pitch * contour * (1f + 0.012f * Mathf.Sin(sampleIndex * 0.0011f)) * (stress > 1f ? 1.04f : 1f);
                phase += f0 / Rate;
                if (phase >= 1f) phase -= 1f;
                float pulse = phase < 0.4f ? Mathf.Sin(phase / 0.4f * Mathf.PI) : 0f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float src = pulse * (1f - v.breath) + noise * v.breath * 0.5f;

                float kk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 2.5f));
                float f1 = Mathf.Lerp(f1a, f1b, kk), f2 = Mathf.Lerp(f2a, f2b, kk);
                float y1 = Resonate(src, f1, 90f, ref b0, ref b1);
                float y2 = Resonate(src, f2, 140f, ref c0, ref c1);
                float voiced = y1 + y2 * 0.55f;

                float env = Mathf.Clamp01(k / 0.12f) * Mathf.Clamp01((1f - k) / 0.25f) * stress;
                float sample = voiced * env;
                if (consonant && k < 0.14f)
                    sample += noise * (1f - k / 0.14f) * 0.18f;
                data[sampleIndex] = sample;
            }
            if ((s + 1) % pauseEvery == 0) sampleIndex = Mathf.Min(n - 1, sampleIndex + (int)(0.12f * Rate));
            else sampleIndex = Mathf.Min(n - 1, sampleIndex + (int)(0.012f * Rate));
        }

        float peak = 0.0001f;
        float lpCoef = v.radio > 0f ? Mathf.Lerp(0.55f, 0.35f, v.radio) : 0.6f;
        for (int i = 0; i < n; i++)
        {
            float x = data[i];
            lpState += (x - lpState) * lpCoef;
            x = lpState;
            float hp = x - hpPrev + 0.97f * hpState;
            hpPrev = x;
            hpState = hp;
            x = Mathf.Lerp(x, hp, v.radio * 0.8f);
            if (v.radio > 0f) x = (float)System.Math.Tanh(x * (1f + v.radio * 2f));
            data[i] = x;
            peak = Mathf.Max(peak, Mathf.Abs(x));
        }
        float gain = 0.8f / peak;
        int fade = Mathf.Min(n / 4, Rate / 50);
        for (int i = 0; i < n; i++)
        {
            float f = i < fade ? i / (float)fade : i > n - fade ? (n - i) / (float)fade : 1f;
            data[i] *= gain * f;
        }
        if (v.radio > 0f)
            for (int i = 0; i < n; i++)
                data[i] += (float)(rng.NextDouble() * 2.0 - 1.0) * 0.015f * v.radio;

        AudioClip clip = AudioClip.Create("Murmur", n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static float Resonate(float x, float freq, float bw, ref float y1, ref float y2)
    {
        float r = Mathf.Exp(-Mathf.PI * bw / Rate);
        float c = 2f * r * Mathf.Cos(2f * Mathf.PI * freq / Rate);
        float y = (1f - r) * x + c * y1 - r * r * y2;
        y2 = y1;
        y1 = y;
        return y;
    }
}
