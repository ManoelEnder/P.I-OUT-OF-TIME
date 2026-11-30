using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Conquistas: desbloqueiam uma vez (salvas em PlayerPrefs) e mostram um aviso curto no topo.
// Uso: Achievements.Unlock("photo_miguel", "Olá, Miguel"); o nome passa pela traducao.
public static class Achievements
{
    private const string Prefix = "Achievement_";

    public static bool IsUnlocked(string id) => PlayerPrefs.GetInt(Prefix + id, 0) == 1;

    public static void Unlock(string id, string name)
    {
        if (IsUnlocked(id)) return;
        PlayerPrefs.SetInt(Prefix + id, 1);
        PlayerPrefs.Save();
        Show(Localization.T("CONQUISTA DESBLOQUEADA"), Localization.T(name));
    }

    private static void Show(string title, string name)
    {
        GameObject go = new GameObject("Achievement", typeof(RectTransform));
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 31300;
        CanvasScaler cs = go.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.matchWidthOrHeight = 0.5f;
        CanvasGroup g = go.AddComponent<CanvasGroup>();
        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        Label(go.transform, art, title, 26f, new Color(1f, 0.85f, 0.1f), -60f);
        Label(go.transform, art, name, 40f, Color.white, -96f);
        go.AddComponent<Toast>().group = g;

        AudioClip clip = Resources.Load<AudioClip>("Sfx/cam_on");
        if (clip != null)
        {
            AudioSource s = go.AddComponent<AudioSource>();
            s.spatialBlend = 0f;
            s.ignoreListenerPause = true;
            s.PlayOneShot(clip, 0.5f);
        }
    }

    private static void Label(Transform parent, LoadingScreenArt art, string text, float size, Color color, float y)
    {
        GameObject go = new GameObject("Texto", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (art != null && art.font != null) t.font = art.font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.outlineWidth = 0.12f;
        t.outlineColor = new Color32(0, 0, 0, 230);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.sizeDelta = new Vector2(1200f, 50f);
        r.anchoredPosition = new Vector2(0f, y);
    }

    private class Toast : MonoBehaviour
    {
        public CanvasGroup group;
        private float t;

        private void Update()
        {
            t += Time.unscaledDeltaTime;
            group.alpha = t < 0.3f ? t / 0.3f : t < 4f ? 1f : 1f - (t - 4f) / 0.6f;
            if (t > 4.6f) Destroy(gameObject);
        }
    }
}
