using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PhotoGuide : MonoBehaviour
{
    private static PhotoGuide instance;
    private RectTransform root;
    private RectTransform[] corners;
    private Image[] bars;
    private TextMeshProUGUI label;
    private RectTransform gauge, band, cursor;
    private Image bandImg, cursorImg;
    private static readonly Color Far = new Color(0.93f, 0.93f, 0.9f, 0.85f);
    private static readonly Color Near = new Color(1f, 0.82f, 0.2f, 1f);
    private static readonly Color Good = new Color(0.35f, 0.95f, 0.45f, 1f);
    private PhotoLocation target;
    private PhotoCheck check = PhotoCheck.OutOfFrame;
    private float nextEval, okSince = -1f, flashUntil;
    private string flashText;
    private AudioSource sfx;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => TryInstall(s);
        TryInstall(SceneManager.GetActiveScene());
    }

    private static void TryInstall(Scene s)
    {
        if (s.name != "Principal" || FindFirstObjectByType<PhotoGuide>() != null) return;
        new GameObject("PhotoGuide").AddComponent<PhotoGuide>().Build();
    }

    private void Build()
    {
        instance = this;
        Canvas c = gameObject.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 60;
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.matchWidthOrHeight = 0.5f;
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;

        root = new GameObject("Guide", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(transform, false);
        root.anchorMin = root.anchorMax = new Vector2(0f, 0f);
        corners = new RectTransform[4];
        bars = new Image[8];
        for (int i = 0; i < 4; i++)
        {
            RectTransform cr = new GameObject("Corner", typeof(RectTransform)).GetComponent<RectTransform>();
            cr.SetParent(root, false);
            Vector2 a = new Vector2(i % 2, i / 2);
            cr.anchorMin = cr.anchorMax = cr.pivot = a;
            corners[i] = cr;
            for (int j = 0; j < 2; j++)
            {
                Image b = new GameObject("Bar", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                b.transform.SetParent(cr, false);
                b.raycastTarget = false;
                RectTransform br = b.rectTransform;
                br.anchorMin = br.anchorMax = br.pivot = a;
                br.sizeDelta = j == 0 ? new Vector2(34f, 4f) : new Vector2(4f, 34f);
                bars[i * 2 + j] = b;
            }
        }
        label = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(root, false);
        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        if (art != null && art.font != null) label.font = art.font;
        label.fontSize = 22f;
        label.alignment = TextAlignmentOptions.Top;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.outlineWidth = 0.12f;
        label.outlineColor = new Color32(0, 0, 0, 220);
        label.raycastTarget = false;
        RectTransform lr = label.rectTransform;
        lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0f);
        lr.pivot = new Vector2(0.5f, 1f);
        lr.sizeDelta = new Vector2(500f, 30f);
        lr.anchoredPosition = new Vector2(0f, -10f);

        gauge = new GameObject("ZoomGauge", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        gauge.SetParent(root, false);
        gauge.anchorMin = new Vector2(1f, 0.1f);
        gauge.anchorMax = new Vector2(1f, 0.9f);
        gauge.pivot = new Vector2(0f, 0.5f);
        gauge.sizeDelta = new Vector2(8f, 0f);
        gauge.anchoredPosition = new Vector2(18f, 0f);
        Image gi = gauge.GetComponent<Image>();
        gi.color = new Color(0f, 0f, 0f, 0.55f);
        gi.raycastTarget = false;
        bandImg = new GameObject("Alvo", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        band = bandImg.rectTransform;
        band.SetParent(gauge, false);
        band.anchorMin = new Vector2(0f, 0f);
        band.anchorMax = new Vector2(1f, 0f);
        band.pivot = new Vector2(0.5f, 0.5f);
        bandImg.raycastTarget = false;
        cursorImg = new GameObject("Atual", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        cursor = cursorImg.rectTransform;
        cursor.SetParent(gauge, false);
        cursor.anchorMin = new Vector2(0f, 0f);
        cursor.anchorMax = new Vector2(1f, 0f);
        cursor.pivot = new Vector2(0.5f, 0.5f);
        cursor.sizeDelta = new Vector2(10f, 4f);
        cursorImg.color = Color.white;
        cursorImg.raycastTarget = false;
        root.gameObject.SetActive(false);
    }

    private void Update()
    {
        PhotoCamera pc = PhotoCamera.Current;
        Camera cam = Camera.main;
        bool open = pc != null && pc.IsCameraMode && cam != null && !PauseMenu.IsPaused;

        if (!open)
        {
            root.gameObject.SetActive(false);
            target = null;
            return;
        }

        if (Time.unscaledTime >= nextEval)
        {
            nextEval = Time.unscaledTime + 0.1f;
            target = Pick(cam);
            PhotoCheck before = check;
            check = target != null ? target.Evaluate(cam, pc.ZoomAmount) : PhotoCheck.OutOfFrame;
            if (check == PhotoCheck.Ok && before != PhotoCheck.Ok)
            {
                okSince = Time.unscaledTime;
                AudioClip clip = Resources.Load<AudioClip>("Sfx/zoom_loop");
                if (clip != null) { sfx.pitch = 1.6f; sfx.PlayOneShot(clip, 0.25f); }
            }
        }

        bool show = target != null && check != PhotoCheck.OutOfFrame;
        root.gameObject.SetActive(show || Time.unscaledTime < flashUntil);
        if (!show) { DrawFlashOnly(); return; }

        Vector3 sp = cam.WorldToScreenPoint(target.TargetPoint);
        RectTransform canvasRect = (RectTransform)transform;
        float scale = canvasRect.rect.width / Screen.width;
        float dist = Vector3.Distance(cam.transform.position, target.TargetPoint);
        float size = Mathf.Clamp(900f / Mathf.Max(1f, dist) * (1f + pc.ZoomAmount), 110f, 420f);
        bool ok = check == PhotoCheck.Ok;
        float pulse = ok ? Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((Time.unscaledTime - okSince) / 0.2f)) : 1f;
        root.anchoredPosition = new Vector2(sp.x * scale, sp.y * scale);
        root.sizeDelta = Vector2.one * size * pulse;
        root.pivot = new Vector2(0.5f, 0.5f);

        float match = target.ZoomMatch(pc.ZoomAmount);
        bool zoomIssue = check == PhotoCheck.NeedZoom || check == PhotoCheck.TooMuchZoom;
        Color col = ok ? Good : (zoomIssue ? (match >= 0.6f ? Near : Far) : Far);
        float gh = gauge.rect.height;
        band.sizeDelta = new Vector2(0f, Mathf.Max(6f, PhotoLocation.ZoomTolerance * 2f * gh));
        band.anchoredPosition = new Vector2(0f, target.TargetZoom * gh);
        bandImg.color = ok ? Good : Near;
        cursor.anchoredPosition = new Vector2(0f, Mathf.Clamp01(pc.ZoomAmount) * gh);
        cursorImg.color = ok ? Good : Color.white;
        for (int i = 0; i < 4; i++)
        {
            corners[i].sizeDelta = Vector2.one * 40f;
            corners[i].anchoredPosition = ok ? Vector2.zero : new Vector2(i % 2 == 0 ? -14f : 14f, i / 2 == 0 ? -14f : 14f);
        }
        foreach (Image b in bars)
        {
            b.color = col;
            b.rectTransform.sizeDelta = b.rectTransform.sizeDelta.x > b.rectTransform.sizeDelta.y
                ? new Vector2(ok ? 44f : 28f, ok ? 6f : 3f)
                : new Vector2(ok ? 6f : 3f, ok ? 44f : 28f);
        }
        if (Time.unscaledTime < flashUntil) label.text = flashText;
        else if (ok) label.text = Localization.T("OK") + "  100%";
        else if (zoomIssue) label.text = Localization.T(PhotoLocation.Reason(check)) + "  " + Mathf.RoundToInt(match * 100f) + "%";
        else label.text = Localization.T(PhotoLocation.Reason(check));
        label.color = col;
    }

    private void DrawFlashOnly()
    {
        if (Time.unscaledTime >= flashUntil) return;
        foreach (Image b in bars) b.color = Color.clear;
        RectTransform canvasRect = (RectTransform)transform;
        root.anchoredPosition = new Vector2(canvasRect.rect.width * 0.5f, canvasRect.rect.height * 0.32f);
        label.text = flashText;
        label.color = Color.white;
    }

    private static PhotoLocation Pick(Camera cam)
    {
        PhotoLocation best = null;
        float bestScore = float.MaxValue;
        foreach (PhotoLocation p in PhotoLocation.All)
        {
            if (p == null || p.Photographed || !p.isActiveAndEnabled) continue;
            Vector3 vp = cam.WorldToViewportPoint(p.TargetPoint);
            if (vp.z <= 0f || vp.x < -0.1f || vp.x > 1.1f || vp.y < -0.1f || vp.y > 1.1f) continue;
            float d = Vector3.Distance(cam.transform.position, p.TargetPoint);
            if (d > p.MaxDistance * 1.5f) continue;
            float score = d + Vector2.Distance(new Vector2(vp.x, vp.y), new Vector2(0.5f, 0.5f)) * 20f;
            if (score < bestScore) { bestScore = score; best = p; }
        }
        return best;
    }

    public static void OnPhotoTaken(Camera cam)
    {
        if (instance == null || cam == null) return;
        PhotoCamera pc = PhotoCamera.Current;
        PhotoLocation t = Pick(cam);
        if (t == null) return;
        PhotoCheck c = t.Evaluate(cam, pc != null ? pc.ZoomAmount : 0f);
        if (c == PhotoCheck.OutOfFrame) return;
        instance.flashText = c == PhotoCheck.Ok
            ? Localization.T("LOCAL REGISTRADO")
            : "X " + Localization.T("FOTO RECUSADA") + ": " + Localization.T(PhotoLocation.Reason(c));
        instance.flashUntil = Time.unscaledTime + 1.6f;
        if (c != PhotoCheck.Ok) ScientistBarks.Bark("bad_photo");
    }
}
