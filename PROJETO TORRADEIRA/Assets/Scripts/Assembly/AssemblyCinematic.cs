using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public class AssemblyCinematic : MonoBehaviour
{
    private ClawMachine claw;
    private Transform prototype;
    private Camera playerCam, cine;
    private Vector3 vantage, startPos, focus;
    private Canvas hudCanvas;
    private Quaternion startRot;
    private float startedAt, skipHeld;
    private int total, done;
    private bool skipping, ended, outro;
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

        GameObject go = new GameObject("AssemblyCamera");
        cine = go.AddComponent<Camera>();
        cine.CopyFrom(playerCam);
        cine.depth = playerCam.depth + 5;
        UniversalAdditionalCameraData data = cine.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        go.AddComponent<AudioListener>().enabled = false;
        startPos = playerCam.transform.position;
        startRot = playerCam.transform.rotation;
        go.transform.SetPositionAndRotation(startPos, startRot);

        Transform tray = station != null ? station.Tray : null;
        Vector3 trayPos = tray != null ? tray.position : proto.position;
        focus = Vector3.Lerp(proto.position, trayPos, 0.4f) + Vector3.up * 0.3f;
        Vector3 toPlayer = startPos - focus;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude < 0.01f) toPlayer = -proto.forward;
        Vector3 side = Quaternion.Euler(0f, 35f, 0f) * toPlayer.normalized;
        float span = Mathf.Max(1.2f, Vector3.Distance(proto.position, trayPos));
        vantage = focus + side * Mathf.Max(2.3f, span * 0.8f) + Vector3.up * 1.0f;
        cine.fieldOfView = 58f;
        cine.nearClipPlane = 0.05f;
        playerCam.enabled = false;
        GameObject hud = GameObject.Find("HUDCanvas");
        hudCanvas = hud != null ? hud.GetComponent<Canvas>() : null;
        if (hudCanvas != null) hudCanvas.enabled = false;
        BuildUi();
    }

    public void SetProgress(int n)
    {
        done = n;
    }

    private void LateUpdate()
    {
        if (cine == null || ended || outro) return;
        float t = Time.unscaledTime - startedAt;

        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.1f));
        Vector3 drift = new Vector3(Mathf.Sin(t * 0.2f), Mathf.Sin(t * 0.15f) * 0.2f, 0f) * 0.12f * GameSettings.ShakeScale;
        Vector3 pos = Vector3.Lerp(startPos, vantage + drift, k);
        Quaternion look = Quaternion.LookRotation(focus - pos);
        cine.transform.SetPositionAndRotation(pos, Quaternion.Slerp(startRot, look, k));

        if (label != null)
            label.text = Localization.T("MONTANDO PROTÓTIPO") + "   " + new string('■', done) +
                         "<color=#555555>" + new string('■', Mathf.Max(0, total - done)) + "</color>   " + done + "/" + total;
        Keyboard kb = Keyboard.current;
        Gamepad g = Gamepad.current;
        bool held = (kb != null && (kb.escapeKey.isPressed || kb.enterKey.isPressed)) || (g != null && g.buttonSouth.isPressed);
        skipHeld = held ? skipHeld + Time.unscaledDeltaTime : 0f;
        if (hint != null)
            hint.text = string.Empty;
        if (!skipping && skipHeld > 1f)
        {
            skipping = true;
            Time.timeScale = 6f;
        }
    }

    // Final: a câmera mergulha na lente do protótipo e a tela escurece, sem voltar para o player.
    public System.Collections.IEnumerator Outro(Transform lens, Vector3 outward, float duration = 2.6f)
    {
        if (cine == null || lens == null) yield break;
        outro = true;
        if (skipping) { Time.timeScale = 1f; skipping = false; }
        if (ui != null) Destroy(ui);

        Image black = BuildBlack();
        Vector3 fromPos = cine.transform.position;
        Quaternion fromRot = cine.transform.rotation;
        float fromFov = cine.fieldOfView;
        Vector3 lensPos = lens.position;
        Vector3 endPos = lensPos + outward.normalized * 0.09f;
        Vector3 mid = Vector3.Lerp(fromPos, endPos, 0.5f) + Vector3.up * 0.25f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duration);
            float e = k * k;
            Vector3 a = Vector3.Lerp(fromPos, mid, e), b = Vector3.Lerp(mid, endPos, e);
            Vector3 pos = Vector3.Lerp(a, b, e);
            cine.transform.SetPositionAndRotation(pos, Quaternion.Slerp(fromRot, Quaternion.LookRotation(lensPos - pos), Mathf.Clamp01(k * 1.6f)));
            cine.fieldOfView = Mathf.Lerp(fromFov, 38f, e);
            black.color = new Color(0f, 0f, 0f, Mathf.Clamp01((t / duration - 0.55f) / 0.45f));
            yield return null;
        }
        black.color = Color.black;
    }

    private Image BuildBlack()
    {
        GameObject go = new GameObject("AssemblyFade", typeof(RectTransform));
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 31900;
        Image img = new GameObject("Preto", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(go.transform, false);
        RectTransform r = img.rectTransform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        img.color = Color.clear;
        img.raycastTarget = false;
        return img;
    }

    public void End()
    {
        if (ended) return;
        ended = true;
        if (skipping) Time.timeScale = 1f;
        if (ui != null) Destroy(ui);

        if (playerCam != null) playerCam.enabled = true;
        if (cine != null) Destroy(cine.gameObject);
        if (hudCanvas != null) hudCanvas.enabled = true;
    }

    private void OnDisable() => End();

    private void BuildUi()
    {
        ui = new GameObject("AssemblyUi", typeof(RectTransform));
        Canvas c = ui.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 30000;
        CanvasScaler cs = ui.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.matchWidthOrHeight = 0.5f;
        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        label = Text(ui.transform, art, 34f, new Vector2(0f, -60f));
        hint = Text(ui.transform, art, 24f, new Vector2(0f, -110f));
        hint.color = new Color(0.7f, 0.7f, 0.66f);
    }

    private static TextMeshProUGUI Text(Transform parent, LoadingScreenArt art, float size, Vector2 pos)
    {
        TextMeshProUGUI t = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        if (art != null && art.font != null) t.font = art.font;
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Top;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.outlineWidth = 0.12f;
        t.outlineColor = new Color32(0, 0, 0, 220);
        t.raycastTarget = false;
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = pos;
        r.sizeDelta = new Vector2(1400f, 50f);
        return t;
    }
}
