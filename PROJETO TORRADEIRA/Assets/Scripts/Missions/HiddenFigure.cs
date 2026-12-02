using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class HiddenFigure : MonoBehaviour
{
    private static readonly System.Collections.Generic.List<HiddenFigure> all = new System.Collections.Generic.List<HiddenFigure>();

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    public static void CheckPhoto(Camera cam)
    {
        if (cam == null) return;
        foreach (HiddenFigure f in all)
        {
            if (f.rend == null || !f.rend.enabled) continue;
            Vector3 v = cam.WorldToViewportPoint(f.rend.bounds.center);
            if (v.z <= 0f || v.x < 0.05f || v.x > 0.95f || v.y < 0.05f || v.y > 0.95f) continue;
            Achievements.Unlock("photo_miguel", "Olá, Miguel");
            TemporalEraserController enemy = FindFirstObjectByType<TemporalEraserController>();
            if (enemy != null) enemy.TryAdmire(f.transform.position);
            return;
        }
    }

    private Renderer rend;
    private PhotoCamera photo;
    private float shownSince = -1f;

    private void Start()
    {
        rend = GetComponent<Renderer>();
        photo = FindFirstObjectByType<PhotoCamera>();
        rend.enabled = false;
    }

    private void Update()
    {
        bool show = photo != null && photo.IsCameraMode && photo.ZoomAmount > 0.45f;
        if (show && shownSince < 0f) shownSince = Time.time;
        if (!show) shownSince = -1f;

        float t = shownSince < 0f ? 0f : Time.time - shownSince;
        rend.enabled = show && (t > 0.35f || Mathf.Repeat(t * 14f, 1f) < 0.5f);

        if (rend.enabled && t > 0.5f && !reacted && OnScreen(photo.PlayerCamera) && !Conversation.Running)
        {
            reacted = true;
            React();
        }
    }

    // Primeira vez que o jogador vê o Miguel no visor: susto, e o cientista reage de um jeito sorteado.
    private static bool reacted;
    public static void ResetRun() => reacted = false;

    private bool OnScreen(Camera cam)
    {
        if (cam == null) return false;
        Vector3 v = cam.WorldToViewportPoint(rend.bounds.center);
        return v.z > 0f && v.x > 0.1f && v.x < 0.9f && v.y > 0.1f && v.y < 0.9f;
    }

    private static readonly Conversation.Line[][] ScientistTakes =
    {
        // surpreso
        new[] { new Conversation.Line(Speaker.Scientist, "Espera... MIGUEL? Ele não devia aparecer em gravação nenhuma!", 1),
                new Conversation.Line(Speaker.Scientist, "Fotografa ele. Rápido. Ninguém vai acreditar.", 1) },
        // bravo
        new[] { new Conversation.Line(Speaker.Scientist, "MIGUEL! Eu falei pra você ficar FORA das fitas!", 3),
                new Conversation.Line(Speaker.Scientist, "...Ignora ele. Ele sempre faz isso.", 2) },
        // susto
        new[] { new Conversation.Line(Speaker.Scientist, "AAAH! Não faz isso! Quase derrubei o café no protótipo!", 2),
                new Conversation.Line(Speaker.Scientist, "Como ele foi parar aí?!", 2) },
    };

    // Fala rara: o jogador reconhece o Miguel e o cientista confirma (a Fernanda contou).
    private const float RareTakeChance = 0.12f;
    private static readonly Conversation.Line[] RareTake =
    {
        new Conversation.Line(Speaker.Player, "Peraí... esse é o Miguel do lovebombing?"),
        new Conversation.Line(Speaker.Scientist, "Ele mesmo. A Fernanda contou tudo pra gente.", 1),
        new Conversation.Line(Speaker.Scientist, "Não elogia ele. Ele começa a mandar flores.", 2),
    };

    // Debug: toca direto a fala rara do lovebombing.
    public static void PlayRareTake()
    {
        var script = new Conversation.Line[RareTake.Length + 1];
        script[0] = new Conversation.Line(Speaker.Player, "MIGUEL?!");
        RareTake.CopyTo(script, 1);
        Conversation.Play(script, 0.1f);
    }

    public static HiddenFigure First => all.Count > 0 ? all[0] : null;

    private static void React()
    {
        Conversation.Line[] take = Random.value < RareTakeChance
            ? RareTake
            : ScientistTakes[Random.Range(0, ScientistTakes.Length)];
        var script = new Conversation.Line[take.Length + 1];
        script[0] = new Conversation.Line(Speaker.Player, "MIGUEL?!");
        take.CopyTo(script, 1);
        Conversation.Play(script, 0.1f);
    }
}
