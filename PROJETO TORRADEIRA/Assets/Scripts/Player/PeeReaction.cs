using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Easter egg: urinar no TemporalEraser.
// 1a e 2a vez: ele trava em curto-circuito, solta um "glitch de nojo" e FOGE de voce.
// 3a vez: a paciencia dele acaba -> fica FURIOSO (sabe onde voce esta e corre mais).
// O cientista comenta tudo pelo radio, e a 1a vez desbloqueia uma "conquista".
public static class PeeReaction
{
    private static int hits;
    private static float cooldownUntil;
    private static readonly ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[400];

    // Ao renascer: zera a reacao para nada "vazar" da vida anterior.
    public static void ResetState()
    {
        hits = 0;
        cooldownUntil = Time.time + 3f;
    }

    // Urinar na maquina de montagem / ponto de entrega: o cientista reclama (cada vez uma fala).
    private static float machineCooldown;
    private static int machineHits;
    private static readonly string[] MachineLines =
    {
        "Você... urinou na máquina do tempo?! Isso é equipamento de pesquisa!",
        "De novo na máquina?! Se der curto, quem vai explicar pra Kodak sou eu!",
        "Ótimo. Agora o protótipo vai cheirar a 1975 E a banheiro.",
    };

    public static void CheckMachine(ParticleSystem stream)
    {
        AssemblyStation st = AssemblyStation.Instance;
        if (stream == null || st == null || Time.time < machineCooldown) return;
        if (machineBoundsFor != st)
        {
            machineBoundsFor = st;
            Renderer[] rs = st.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            machineBounds = rs[0].bounds;
            foreach (Renderer r in rs) machineBounds.Encapsulate(r.bounds);
        }
        int n = stream.GetParticles(buffer);
        int inside = 0;
        for (int i = 0; i < n; i++)
            if (machineBounds.Contains(buffer[i].position) && ++inside >= 4) break;
        if (inside < 4) return;
        machineCooldown = Time.time + 30f;
        ScientistRadio.SayLine(MachineLines[machineHits++ % MachineLines.Length], Mathf.Min(3, 1 + machineHits), 0.3f);
    }

    private static AssemblyStation machineBoundsFor;
    private static Bounds machineBounds;

    public static void CheckHit(ParticleSystem stream)
    {
        if (stream == null || Time.time < cooldownUntil) return;
        TemporalEraserController enemy = Object.FindFirstObjectByType<TemporalEraserController>();
        if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsEnraged || enemy.IsFleeing || enemy.IsStunned) return;
        if (DefeatController.IsDefeated) return;

        Renderer[] rs = enemy.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        b.Expand(0.15f);

        int n = stream.GetParticles(buffer);
        int inside = 0;
        for (int i = 0; i < n; i++)
            if (b.Contains(buffer[i].position) && ++inside >= 3)
                break;
        if (inside < 3) return;

        cooldownUntil = Time.time + 6f;
        hits++;
        enemy.StartCoroutine(React(enemy, hits));
    }

    private static IEnumerator React(TemporalEraserController enemy, int count)
    {
        // Curto-circuito: trava e treme (o Stun ja faz o glitch visual dele).
        enemy.Stun(1.3f);
        PlayClip(enemy.transform.position, ShortCircuit(), 0.7f);

        if (count == 1)
        {
            Achievements.Unlock("pee_eraser", "Marcando território temporal");
            ScientistRadio.SayLine("Você... URINOU no apagador temporal?! E... ele está FUGINDO?! Vou anotar isso.", 0, 0.8f);
        }
        else if (count == 2)
        {
            ScientistRadio.SayLine("De novo?! A criatura está com nojo de você! Isso vai virar um artigo científico.", 1, 0.8f);
        }
        else
        {
            ScientistRadio.SayLine("Ok. Agora ele ficou FURIOSO. Eu avisaria antes... CORRE!!!", 3, 0.6f);
        }

        yield return new WaitForSeconds(1.3f);
        if (enemy == null || DefeatController.IsDefeated) yield break;

        if (count < 3)
        {
            PlayClip(enemy.transform.position, Disgust(), 0.6f);
            enemy.Flee(9f);
        }
        else
        {
            PlayClip(enemy.transform.position, Disgust(), 0.9f, 0.55f); // o mesmo grito, grave e bravo
            enemy.Enrage(12f);
            hits = 0;
        }
    }

    // ---------- Sons (gerados em codigo) ----------
    private static AudioClip shortCircuit, disgust;

    private static void PlayClip(Vector3 pos, AudioClip clip, float volume, float pitch = 1f)
    {
        GameObject go = new GameObject("PeeReactionAudio");
        go.transform.position = pos;
        AudioSource s = go.AddComponent<AudioSource>();
        s.spatialBlend = 0.7f;
        s.maxDistance = 30f;
        s.pitch = pitch;
        s.PlayOneShot(clip, volume);
        Object.Destroy(go, clip.length / pitch + 0.2f);
    }

    // Chiado eletrico com estalos: "agua no circuito".
    private static AudioClip ShortCircuit()
    {
        if (shortCircuit != null) return shortCircuit;
        const int rate = 44100;
        int n = (int)(rate * 1.2f);
        float[] d = new float[n];
        var rng = new System.Random(21);
        float hold = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = (float)i / rate;
            if (i % 40 == 0) hold = (float)(rng.NextDouble() * 2 - 1);            // ruido "bitcrush"
            float crackle = rng.NextDouble() < 0.004 ? (float)(rng.NextDouble() * 2 - 1) * 3f : 0f;
            float buzz = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 60f * x)) * 0.25f;  // zumbido de 60 Hz
            d[i] = Mathf.Clamp((hold * 0.35f + crackle + buzz) * Mathf.Exp(-x * 1.6f), -1f, 1f) * 0.7f;
        }
        shortCircuit = AudioClip.Create("CurtoCircuito", n, 1, rate, false);
        shortCircuit.SetData(d, 0);
        return shortCircuit;
    }

    // Grito "de nojo" digital: tom que desce tremendo, quebrado em pedacos.
    private static AudioClip Disgust()
    {
        if (disgust != null) return disgust;
        const int rate = 44100;
        int n = (int)(rate * 0.9f);
        float[] d = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = (float)i / rate;
            float k = x / 0.9f;
            float f = Mathf.Lerp(900f, 140f, k * k) * (1f + 0.08f * Mathf.Sin(x * 70f));
            phase += 2f * Mathf.PI * f / rate;
            float s = Mathf.Sin(phase) + 0.5f * Mathf.Sin(phase * 2.01f);
            float gate = Mathf.Repeat(x * 18f, 1f) < 0.75f ? 1f : 0.15f;     // "picotado"
            d[i] = Mathf.Round(s * 6f) / 6f * gate * Mathf.Sin(Mathf.PI * k) * 0.5f;
        }
        disgust = AudioClip.Create("Nojo", n, 1, rate, false);
        disgust.SetData(d, 0);
        return disgust;
    }
}
