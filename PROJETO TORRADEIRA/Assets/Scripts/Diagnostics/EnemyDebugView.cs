using UnityEngine;
using UnityEngine.InputSystem;

// Debug do Enemy (so Editor e Development Build, F4 liga/desliga):
// cone de visao (com e sem lanterna), visao periferica, "sentir de perto", alcance de audicao
// andando/correndo e a linha ate o jogador: verde = nao ve, amarelo = suspeitando, vermelho = vendo.
public class EnemyDebugView : MonoBehaviour
{
    private static bool visible;
    private TemporalEraserController enemy;
    private TemporalEraserVision vision;
    private LineRenderer cone, peri, sense, hearWalk, hearRun, sight, flash;
    private GUIStyle style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (!Debug.isDebugBuild) return;
        GameObject go = new GameObject("EnemyDebugView");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        go.AddComponent<EnemyDebugView>();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f4Key.wasPressedThisFrame) visible = !visible;
        if (enemy == null)
        {
            enemy = FindFirstObjectByType<TemporalEraserController>();
            vision = enemy != null ? enemy.GetComponent<TemporalEraserVision>() : null;
            if (enemy != null && cone == null) Build();
        }
        bool show = visible && enemy != null && vision != null;
        foreach (LineRenderer l in new[] { cone, peri, sense, hearWalk, hearRun, sight, flash })
            if (l != null) l.enabled = show;
        if (!show) return;

        Vector3 eye = vision.EyePosition;
        Vector3 fwd = enemy.transform.forward;
        fwd.y = 0f;
        Arc(cone, eye, fwd, vision.BaseRange, vision.FieldOfView);
        Arc(flash, eye, fwd, vision.EffectiveRange, vision.FieldOfView);
        flash.enabled = vision.EffectiveRange > vision.BaseRange + 0.1f;
        Arc(peri, eye, fwd, vision.PeripheralRange, vision.PeripheralFieldOfView);
        Arc(sense, eye, fwd, vision.SenseRange, 360f);
        Vector3 feet = enemy.transform.position + Vector3.up * 0.05f;
        Arc(hearWalk, feet, fwd, enemy.HearWalkRange, 360f);
        Arc(hearRun, feet, fwd, enemy.HearSprintRange, 360f);

        PlayerMovement p = FindFirstObjectByType<PlayerMovement>();
        if (p != null)
        {
            bool sees = vision.CanSeePlayer();
            float suspicion = enemy.SightProgress;
            Color c = sees ? (suspicion >= 1f || enemy.IsChasing ? Color.red : Color.yellow) : Color.green;
            sight.startColor = sight.endColor = c;
            sight.positionCount = 2;
            sight.SetPosition(0, eye);
            sight.SetPosition(1, p.transform.position + Vector3.up * 1.4f);
        }
    }

    private void OnGUI()
    {
        if (!visible || enemy == null) return;
        if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Color.white } };
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(8, 72, 330, 70), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(16, 76, 330, 22), $"Enemy: {enemy.StateName}   ({GameSettings.Difficulty})", style);
        GUI.Label(new Rect(16, 98, 330, 22), $"Suspeita: {enemy.SightProgress * 100f:0}%   Escondido: {PlayerHiding.IsHidden}", style);
        GUI.Label(new Rect(16, 120, 330, 22), $"Visao: {vision.EffectiveRange:0.0} m (base {vision.BaseRange:0.0})", style);
    }

    private void Build()
    {
        cone = Line(new Color(1f, 1f, 1f, 0.9f));
        flash = Line(new Color(1f, 0.85f, 0.2f, 0.9f));
        peri = Line(new Color(0.6f, 0.6f, 1f, 0.8f));
        sense = Line(new Color(1f, 0.3f, 0.3f, 0.8f));
        hearWalk = Line(new Color(0.3f, 1f, 1f, 0.5f));
        hearRun = Line(new Color(0.3f, 0.6f, 1f, 0.5f));
        sight = Line(Color.green);
    }

    private LineRenderer Line(Color c)
    {
        LineRenderer l = new GameObject("Linha").AddComponent<LineRenderer>();
        l.transform.SetParent(transform, false);
        l.widthMultiplier = 0.04f;
        l.material = new Material(Shader.Find("Sprites/Default"));
        l.startColor = l.endColor = c;
        l.useWorldSpace = true;
        l.enabled = false;
        return l;
    }

    private static void Arc(LineRenderer l, Vector3 origin, Vector3 fwd, float radius, float angle)
    {
        const int seg = 40;
        bool full = angle >= 359f;
        l.positionCount = full ? seg + 1 : seg + 3;
        int k = 0;
        if (!full) l.SetPosition(k++, origin);
        for (int i = 0; i <= seg; i++)
        {
            float a = -angle * 0.5f + angle * i / seg;
            l.SetPosition(k++, origin + Quaternion.Euler(0f, a, 0f) * fwd.normalized * radius);
        }
        if (!full) l.SetPosition(k, origin);
    }
}
