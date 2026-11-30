using UnityEngine;
using UnityEngine.InputSystem;

// Contador de FPS / tempo de quadro para reproduzir travamentos.
// So existe no Editor e em Development Build. F3 liga/desliga.
public class DebugOverlay : MonoBehaviour
{
    public static bool Visible { get; private set; }

    private float smoothedMs;
    private float worstMs;
    private float worstResetAt;
    private GUIStyle style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (!Debug.isDebugBuild) return;
        GameObject go = new GameObject("DebugOverlay");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        go.AddComponent<DebugOverlay>();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
            Visible = !Visible;

        float ms = Time.unscaledDeltaTime * 1000f;
        smoothedMs = Mathf.Lerp(smoothedMs <= 0f ? ms : smoothedMs, ms, 0.1f);
        if (Time.unscaledTime > worstResetAt)
        {
            worstMs = 0f;
            worstResetAt = Time.unscaledTime + 2f;
        }
        worstMs = Mathf.Max(worstMs, ms);
    }

    private void OnGUI()
    {
        if (!Visible) return;
        if (style == null)
            style = new GUIStyle(GUI.skin.label) { fontSize = 18, normal = { textColor = Color.white } };
        float fps = smoothedMs > 0f ? 1000f / smoothedMs : 0f;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(8, 8, 260, 58), Texture2D.whiteTexture);
        GUI.color = worstMs > 50f ? new Color(1f, 0.4f, 0.4f) : Color.white;
        GUI.Label(new Rect(16, 12, 260, 24), $"{fps:0} FPS   {smoothedMs:0.0} ms", style);
        GUI.Label(new Rect(16, 36, 260, 24), $"pior (2 s): {worstMs:0.0} ms", style);
        GUI.color = Color.white;
    }
}
