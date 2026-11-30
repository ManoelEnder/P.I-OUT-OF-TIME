using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Cutscene curta da sala de montagem: camera propria que sai da visao do jogador, sobe para um
// ponto que enxerga a garra e o prototipo, e acompanha a cabeca da garra com movimento suave.
// Mostra o progresso (pecas montadas) e pode ser pulada segurando ESC/ENTER/A (acelera o resto).
// Ao terminar ou ser interrompida, devolve a camera do jogador (sem estado preso).
public class AssemblyCinematic : MonoBehaviour
{
    private ClawMachine claw;
    private Transform prototype;
    private Camera playerCam, cine;
    private Vector3 vantage, startPos;
    private Quaternion startRot;
    private float startedAt, skipHeld;
    private int total, done;
    private bool skipping, ended;
    private GameObject ui;
    private TextMeshProUGUI label, hint;

    public void Begin(AssemblyStation station, ClawMachine machine, Transform proto, int pieces)
    {
        claw = machine;
        prototype = proto;
        total = pieces;
        startedAt = Time.unscaledTime;
        playerCam = Camera.main;
        if (playerCam == null) return;

        GameObject go = new GameObject("CameraMontagem");
        cine = go.AddComponent<Camera>();
        cine.CopyFrom(playerCam);
        cine.depth = playerCam.depth + 5;
        UniversalAdditionalCameraData data = cine.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        go.AddComponent<AudioListener>().enabled = false;
        startPos = playerCam.transform.position;
        startRot = playerCam.transform.rotation;
        go.transform.SetPositionAndRotation(startPos, startRot);

        // Ponto de vista: na frente e acima do prototipo, de onde se ve a garra descendo.
        Vector3 toPlayer = startPos - proto.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude < 0.01f) toPlayer = -proto.forward;
        vantage = proto.position + toPlayer.normalized * 2.6f + Vector3.up * 1.9f;
        playerCam.enabled = false;
        BuildUi();
    }

    public void SetProgress(int n)
    {
        done = n;
    }

    private void LateUpdate()
    {
        if (cine == null || ended) return;
        float t = Time.unscaledTime - startedAt;
        // Entra suave (0,9 s) e depois balanca de leve acompanhando a garra.
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.9f));
        Vector3 drift = new Vector3(Mathf.Sin(t * 0.35f), Mathf.Sin(t * 0.27f) * 0.3f, 0f) * 0.25f * GameSettings.ShakeScale;
        Vector3 pos = Vector3.Lerp(startPos, vantage + drift, k);
        Vector3 focus = Vector3.Lerp(prototype.position, claw != null ? claw.HeadPosition : prototype.position, 0.55f);
        Quaternion look = Quaternion.LookRotation(focus - pos);
        cine.transform.SetPositionAndRotation(pos, Quaternion.Slerp(startRot, look, k));

        // Progresso e pular.
        if (label != null)
            label.text = Localization.T("MONTANDO PROTÓTIPO") + "   " + new string('■', done) +
                         "<color=#555555>" + new string('■', Mathf.Max(0, total - done)) + "</color>   " + done + "/" + total;
        Keyboard kb = Keyboard.current;
        Gamepad g = Gamepad.current;
        bool held = (kb != null && (kb.escapeKey.isPressed || kb.enterKey.isPressed)) || (g != null && g.buttonSouth.isPressed);
        skipHeld = held ? skipHeld + Time.unscaledDeltaTime : 0f;
        if (hint != null)
            hint.text = skipping ? Localization.T("PULANDO...") : Localization.T("Segure [ESC] para pular") + (held ? "  " + new string('■', Mathf.CeilToInt(skipHeld / 0.25f)) : "");
        if (!skipping && skipHeld > 1f)
        {
            skipping = true;
            Time.timeScale = 6f;   // acelera o resto da montagem
        }
    }

    public void End()
    {
        if (ended) return;
        ended = true;
        if (skipping) Time.timeScale = 1f;
        if (ui != null) Destroy(ui);
        // A cena muda logo depois (cutscene final); a camera do jogador volta mesmo assim.
        if (playerCam != null) playerCam.enabled = true;
        if (cine != null) Destroy(cine.gameObject);
    }

    private void OnDisable() => End();

    private void BuildUi()
    {
        ui = new GameObject("UiMontagem", typeof(RectTransform));
        Canvas c = ui.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 30000;
        CanvasScaler cs = ui.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.matchWidthOrHeight = 0.5f;
        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        label = Text(ui.transform, art, 32f, new Vector2(0f, 120f));
        hint = Text(ui.transform, art, 22f, new Vector2(0f, 70f));
        hint.color = new Color(0.65f, 0.65f, 0.62f);
    }

    private static TextMeshProUGUI Text(Transform parent, LoadingScreenArt art, float size, Vector2 pos)
    {
        TextMeshProUGUI t = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        if (art != null && art.font != null) t.font = art.font;
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Bottom;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.outlineWidth = 0.12f;
        t.outlineColor = new Color32(0, 0, 0, 220);
        t.raycastTarget = false;
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0f);
        r.anchoredPosition = pos;
        r.sizeDelta = new Vector2(1400f, 50f);
        return t;
    }
}
