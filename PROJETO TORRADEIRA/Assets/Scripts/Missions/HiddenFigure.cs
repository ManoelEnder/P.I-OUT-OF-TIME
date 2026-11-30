using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Figura escondida: so aparece no visor da camera com zoom (com um leve tremor ao surgir).
public class HiddenFigure : MonoBehaviour
{
    private static readonly System.Collections.Generic.List<HiddenFigure> all = new System.Collections.Generic.List<HiddenFigure>();

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    // Chamado quando uma foto e tirada: se o Miguel aparecia no visor e esta enquadrado, conquista.
    public static void CheckPhoto(Camera cam)
    {
        if (cam == null) return;
        foreach (HiddenFigure f in all)
        {
            if (f.rend == null || !f.rend.enabled) continue;
            Vector3 v = cam.WorldToViewportPoint(f.rend.bounds.center);
            if (v.z <= 0f || v.x < 0.05f || v.x > 0.95f || v.y < 0.05f || v.y > 0.95f) continue;
            Achievements.Unlock("photo_miguel", "Olá, Miguel");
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
        // Ao surgir, pisca algumas vezes (como interferencia de fita).
        float t = shownSince < 0f ? 0f : Time.time - shownSince;
        rend.enabled = show && (t > 0.35f || Mathf.Repeat(t * 14f, 1f) < 0.5f);
    }
}
