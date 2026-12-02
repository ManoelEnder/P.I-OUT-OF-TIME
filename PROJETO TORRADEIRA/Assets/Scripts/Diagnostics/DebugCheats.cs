using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

public class DebugCheats : MonoBehaviour
{
    private string last;
    private float lastUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (!Debug.isDebugBuild) return;
        GameObject go = new GameObject("DebugCheats");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        go.AddComponent<DebugCheats>();
    }

    private void Update()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return;
        if (k.f6Key.wasPressedThisFrame) GivePieces();
        if (k.f7Key.wasPressedThisFrame) TeleportToAssembly();
        if (k.f8Key.wasPressedThisFrame) EnemyBehindPlayer();
        if (k.f9Key.wasPressedThisFrame) KillPlayer();
        if (k.f10Key.wasPressedThisFrame) SkipIntro();
        if (k.f11Key.wasPressedThisFrame) TestLovebombing();
        if (k.f12Key.wasPressedThisFrame) EnemyAdmireMiguel();
    }

    private void Say(string s)
    {
        last = s;
        lastUntil = Time.unscaledTime + 2f;
        Debug.Log("[Debug] " + s);
    }

    private void OnGUI()
    {
        if (Time.unscaledTime > lastUntil || last == null) return;
        GUI.Label(new Rect(16, Screen.height - 40, 600, 30), "[DEBUG] " + last);
    }

    private void GivePieces()
    {
        MissionSystem m = FindFirstObjectByType<MissionSystem>();
        if (m == null) return;
        m.RestoreProgress(m.PhotosRequired, m.PiecesRequired, m.PhotographedLocationIds);
        Say("pecas e fotos completas");
    }

    private void TeleportToAssembly()
    {
        AssemblyStation st = AssemblyStation.Instance;
        PlayerMovement p = FindFirstObjectByType<PlayerMovement>();
        if (st == null || p == null) return;
        if (NavMesh.SamplePosition(st.floorCenter, out NavMeshHit hit, 6f, NavMesh.AllAreas))
            Teleport(p, hit.position);
        Say("teleporte para a sala de montagem");
    }

    private void EnemyBehindPlayer()
    {
        TemporalEraserController e = FindFirstObjectByType<TemporalEraserController>();
        PlayerMovement p = FindFirstObjectByType<PlayerMovement>();
        if (e == null || p == null) return;
        Vector3 spot = p.transform.position - p.transform.forward * 8f;
        if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 4f, NavMesh.AllAreas))
        {
            NavMeshAgent agent = e.GetComponent<NavMeshAgent>();
            if (agent != null) agent.Warp(hit.position);
        }
        Say("enemy atras do jogador");
    }

    private void KillPlayer()
    {
        DefeatController d = FindFirstObjectByType<DefeatController>();
        if (d != null) d.TriggerDefeat();
        Say("derrota forcada");
    }

    private void TestLovebombing()
    {
        if (Conversation.Running) { Say("conversa ja rodando"); return; }
        HiddenFigure.PlayRareTake();
        Say("falas do lovebombing");
    }

    // Leva o inimigo para perto do Miguel e força ele a ficar admirando (sem chance/cooldown).
    private void EnemyAdmireMiguel()
    {
        TemporalEraserController e = FindFirstObjectByType<TemporalEraserController>();
        HiddenFigure miguel = HiddenFigure.First;
        if (e == null || miguel == null) { Say("sem inimigo ou sem Miguel na cena"); return; }
        Vector3 near = miguel.transform.position + Random.insideUnitSphere * 8f;
        if (NavMesh.SamplePosition(near, out NavMeshHit hit, 6f, NavMesh.AllAreas))
        {
            NavMeshAgent agent = e.GetComponent<NavMeshAgent>();
            if (agent != null) agent.Warp(hit.position);
        }
        e.ActivateNow();
        Say(e.TryAdmire(miguel.transform.position, true) ? "enemy admirando o Miguel" : "enemy ocupado (perseguindo/atordoado)");
    }

    private void SkipIntro()
    {
        TimeTravelIntro intro = FindFirstObjectByType<TimeTravelIntro>();
        if (intro != null && intro.enabled) intro.enabled = false;
        Say("intro pulada");
    }

    private static void Teleport(PlayerMovement p, Vector3 pos)
    {
        CharacterController cc = p.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        p.transform.position = pos;
        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();
    }
}
