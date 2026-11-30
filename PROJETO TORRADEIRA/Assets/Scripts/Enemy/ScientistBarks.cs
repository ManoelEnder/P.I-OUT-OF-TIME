using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Falas do cientista pelo radio, dirigidas por dados (Resources/Barks/scientist_barks.json).
// Grupos: idle (aleatorias), stuck (jogador parado), first_piece, location_photo, almost_done,
// bad_photo, album_full, near_enemy, lore. Cada grupo tem prioridade, cooldown e humor (tier).
// Regras: nunca fala durante perseguicao, susto, transicao, pausa, montagem ou com o radio ocupado;
// eventos importantes vencem os aleatorios; nunca repete a mesma fala em sequencia.
public class ScientistBarks : MonoBehaviour
{
    [Serializable] private class Group { public string id; public int priority; public float cooldown; public int tier; public string[] lines; }
    [Serializable] private class Data { public Group[] groups; }

    private static ScientistBarks instance;
    private readonly Dictionary<string, Group> groups = new Dictionary<string, Group>();
    private readonly Dictionary<string, float> nextAllowed = new Dictionary<string, float>();
    private readonly Dictionary<string, List<int>> bags = new Dictionary<string, List<int>>();
    private string pending;
    private int pendingPriority = -1;
    private float nextIdle, stillSince, lastGlobal = -100f;
    private Vector3 lastPos;
    private int lastPieces, lastLocations, lastTapes;
    private bool firstPieceDone, almostDoneDone;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => TryInstall(s);
        TryInstall(SceneManager.GetActiveScene());
    }

    private static void TryInstall(Scene s)
    {
        if (s.name != "Principal" || FindFirstObjectByType<ScientistBarks>() != null) return;
        new GameObject("ScientistBarks").AddComponent<ScientistBarks>();
    }

    private void Awake()
    {
        instance = this;
        TextAsset json = Resources.Load<TextAsset>("Barks/scientist_barks");
        if (json != null)
        {
            Data d = JsonUtility.FromJson<Data>(json.text);
            if (d != null && d.groups != null)
                foreach (Group g in d.groups) groups[g.id] = g;
        }
        nextIdle = Time.time + UnityEngine.Random.Range(70f, 110f);
    }

    // Outros sistemas pedem uma fala por evento (ex.: Bark("bad_photo")).
    public static void Bark(string id)
    {
        if (instance == null || !instance.groups.TryGetValue(id, out Group g)) return;
        if (Time.time < instance.NextAllowed(id)) return;
        if (g.priority > instance.pendingPriority)
        {
            instance.pending = id;
            instance.pendingPriority = g.priority;
        }
    }

    private float NextAllowed(string id) => nextAllowed.TryGetValue(id, out float t) ? t : 0f;

    private void Update()
    {
        WatchProgress();
        WatchStill();
        if (Time.time >= nextIdle)
        {
            nextIdle = Time.time + UnityEngine.Random.Range(80f, 140f);
            Bark(lastTapes >= 2 && UnityEngine.Random.value < 0.4f ? "lore" : "idle");
        }
        NearEnemy();

        if (pending == null || !CanTalk()) return;
        Say(pending);
        pending = null;
        pendingPriority = -1;
    }

    private bool CanTalk()
    {
        if (ScientistRadio.IsTalking || Time.time - lastGlobal < 12f) return false;
        if (PauseMenu.IsPaused || DefeatController.IsDefeated || LoadingScreen.IsLoading || Time.timeScale <= 0f) return false;
        if (AssemblyStation.Instance != null && AssemblyStation.Instance.Running) return false;
        TemporalEraserController e = FindEnemy();
        return e == null || !e.IsChasing;
    }

    private void Say(string id)
    {
        Group g = groups[id];
        if (g.lines == null || g.lines.Length == 0) return;
        if (!bags.TryGetValue(id, out List<int> bag) || bag.Count == 0)
        {
            bag = new List<int>();
            for (int i = 0; i < g.lines.Length; i++) bag.Add(i);
            bags[id] = bag;
        }
        int pick = bag[UnityEngine.Random.Range(0, bag.Count)];
        bag.Remove(pick);
        nextAllowed[id] = Time.time + g.cooldown;
        lastGlobal = Time.time;
        ScientistRadio.SayLine(g.lines[pick], g.tier, 0.2f);
    }

    // ---------- Gatilhos ----------
    private void WatchProgress()
    {
        MissionSystem m = FindMissions();
        if (m == null) return;
        int pieces = m.GetPieceCount(), locs = m.GetLocationCount();
        if (pieces > lastPieces && !firstPieceDone) { firstPieceDone = true; Bark("first_piece"); }
        if (locs > lastLocations) Bark("location_photo");
        bool almost = pieces >= m.PiecesRequired - 1 && locs >= m.LocationsRequired - 1 && !m.ReadyToDeliver;
        if (almost && !almostDoneDone && pieces > 0) { almostDoneDone = true; Bark("almost_done"); }
        lastPieces = pieces;
        lastLocations = locs;
        lastTapes = VhsTape.CollectedCount;
    }

    private void WatchStill()
    {
        PlayerMovement p = FindPlayer();
        if (p == null) return;
        if ((p.transform.position - lastPos).sqrMagnitude > 0.25f || PlayerHiding.IsHidden)
        {
            lastPos = p.transform.position;
            stillSince = Time.time;
        }
        else if (Time.time - stillSince > 45f)
        {
            stillSince = Time.time;
            Bark("stuck");
        }
    }

    private float nextNearCheck;

    private void NearEnemy()
    {
        if (Time.time < nextNearCheck) return;
        nextNearCheck = Time.time + 1f;
        TemporalEraserController e = FindEnemy();
        PlayerMovement p = FindPlayer();
        if (e == null || p == null || e.IsChasing) return;
        if (Vector3.Distance(e.transform.position, p.transform.position) < 11f) Bark("near_enemy");
    }

    private MissionSystem missions;
    private PlayerMovement player;
    private TemporalEraserController enemy;
    private MissionSystem FindMissions() => missions != null ? missions : missions = FindFirstObjectByType<MissionSystem>();
    private PlayerMovement FindPlayer() => player != null ? player : player = FindFirstObjectByType<PlayerMovement>();
    private TemporalEraserController FindEnemy() => enemy != null ? enemy : enemy = FindFirstObjectByType<TemporalEraserController>();
}
