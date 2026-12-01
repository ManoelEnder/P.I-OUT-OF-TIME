using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public class VhsTape : MonoBehaviour, IInteractable
{
    public struct Tape { public string title; public string[] lines; }

    public static readonly Tape[] Tapes =
    {
        new Tape { title = "FITA 1: KODAK, 1975", lines = new[] {
            "Teste número 12 do sensor. A imagem tem cem por cem pontos.",
            "Na terceira gravação apareceu uma silhueta no canto da sala.",
            "Não havia ninguém no laboratório além de mim.",
            "Anotei como ruído. Só ruído. — S. Sasson" } },
        new Tape { title = "FITA 2: VIAGEM Nº 1", lines = new[] {
            "Registro do laboratório, 2026. Primeira viagem.",
            "O voluntário chegou em 1975 às 03:12. A imagem estava limpa.",
            "Às 03:40 o sinal ficou cheio de chiado. Depois, nada.",
            "Ninguém lembra o nome dele. Nem eu. Isso não é normal." } },
        new Tape { title = "FITA 3: VIAGEM Nº 4: PAMPLONA", lines = new[] {
            "Pamplona disse que alguém estava fotografando ELE.",
            "Disse que ouvia passos iguais aos dele, um segundo atrasados.",
            "A última foto que ele mandou mostra dois Pamplonas.",
            "Um deles não tem rosto." } },
        new Tape { title = "FITA 4: CÂMERA DE SEGURANÇA", lines = new[] {
            "Câmera 2, corredor leste. Gravação contínua.",
            "Uma figura de jaleco atravessa o quadro sem fazer sombra.",
            "Ela para na frente da câmera. A fita salta 14 segundos.",
            "Quando volta, o corredor está vazio. As portas, abertas." } },
        new Tape { title = "FITA 5: CONFISSÃO", lines = new[] {
            "Se você achou esta fita, eu te devo uma explicação.",
            "Os viajantes que eu perdi não morreram. Foram apagados do tempo.",
            "O que sobra deles anda pelo laboratório. Junto. Com raiva.",
            "Ele não te caça. Ele quer ser lembrado." } },
        new Tape { title = "FITA 6: A ÚLTIMA FOTO", lines = new[] {
            "Uma foto digital guarda um instante para sempre.",
            "Se o protótipo for montado, cada instante volta a existir.",
            "Talvez eles voltem a existir também. Talvez o Pamplona volte.",
            "Termine a missão. Por eles. E, sim… por mim." } },
    };

    public static readonly HashSet<int> Collected = new HashSet<int>();
    public static int CollectedCount => Collected.Count;

    private int index;
    private float spin;

    public bool CanInteract() => !Collected.Contains(index) && !RadioMessageUI.CameraOpen;
    public string GetInteractionMessage() => string.Empty;

    public void Interact()
    {
        if (Collected.Contains(index)) return;
        Collected.Add(index);
        AudioClip clip = Resources.Load<AudioClip>("Sfx/vhs_button");
        if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position, 0.8f * GameSettings.EffectsVolume);
        SubtitleSystem.ShowTimed(Speaker.Player, Localization.T("Uma fita.") + "  " + string.Format(Localization.T("FITAS {0}/{1}"), CollectedCount, Tapes.Length), 2.4f);
        gameObject.SetActive(false);
    }

    private void Update()
    {
        spin += Time.deltaTime * 40f;
        transform.localRotation = Quaternion.Euler(0f, spin, 0f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => { if (s.name == "Principal") Spawn(); };
        if (SceneManager.GetActiveScene().name == "Principal") Spawn();
    }

    public static void Restore(IEnumerable<int> ids)
    {
        Collected.Clear();
        foreach (int i in ids) Collected.Add(i);
        foreach (VhsTape t in FindObjectsByType<VhsTape>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            t.gameObject.SetActive(!Collected.Contains(t.index));
    }

    private static void Spawn()
    {
        if (FindFirstObjectByType<VhsTape>() != null) return;
        if (!GameSave.Continuing) Collected.Clear();
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        if (tri.indices.Length == 0) return;
        Random.State saved = Random.state;
        Random.InitState(1975);
        List<Vector3> used = new List<Vector3>();
        for (int i = 0, attempt = 0; i < Tapes.Length && attempt < 600; attempt++)
        {
            int t = Random.Range(0, tri.indices.Length / 3) * 3;
            Vector3 a = tri.vertices[tri.indices[t]], b = tri.vertices[tri.indices[t + 1]], c = tri.vertices[tri.indices[t + 2]];
            float r1 = Random.value, r2 = Random.value;
            if (r1 + r2 > 1f) { r1 = 1f - r1; r2 = 1f - r2; }
            Vector3 p = a + (b - a) * r1 + (c - a) * r2;
            if (TapeExclusionZone.Contains(p)) continue;
            bool close = false;
            foreach (Vector3 u in used) if ((u - p).sqrMagnitude < 15f * 15f) { close = true; break; }
            if (close) continue;
            used.Add(p);
            Make(i, p + Vector3.up * 0.25f);
            i++;
        }
        Random.state = saved;
    }

    private static void Make(int index, Vector3 pos)
    {
        GameObject root = new GameObject("VhsTape_" + (index + 1));
        root.transform.position = pos;
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.transform.SetParent(root.transform, false);
        body.transform.localScale = new Vector3(0.19f, 0.025f, 0.1f);
        body.GetComponent<Renderer>().material.color = new Color(0.06f, 0.06f, 0.06f);
        GameObject label = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(label.GetComponent<Collider>());
        label.transform.SetParent(root.transform, false);
        label.transform.localScale = new Vector3(0.12f, 0.027f, 0.05f);
        label.GetComponent<Renderer>().material.color = new Color(0.92f, 0.9f, 0.84f);

        BoxCollider hit = root.AddComponent<BoxCollider>();
        hit.size = new Vector3(0.4f, 0.3f, 0.4f);
        VhsTape tape = root.AddComponent<VhsTape>();
        tape.index = index;
        Light glow = root.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.range = 1.2f;
        glow.intensity = 0.6f;
        glow.color = new Color(0.9f, 0.85f, 0.7f);
        glow.shadows = LightShadows.None;
        root.SetActive(!Collected.Contains(index));
    }
}
