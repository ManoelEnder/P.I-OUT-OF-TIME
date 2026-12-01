using System.Collections.Generic;
using UnityEngine;

public enum PhotoCheck { Ok, OutOfFrame, TooFar, TooClose, WrongAngle, NeedZoom, NotCentered, Blocked, TooMuchZoom }

public class PhotoLocation : MonoBehaviour
{
    public static readonly List<PhotoLocation> All = new List<PhotoLocation>();

    [SerializeField] private string locationId = "praca";
    [SerializeField] private string displayName = "Praça";
    [SerializeField] private float maxDistance = 25f;
    [Header("Regras do enquadramento")]
    [SerializeField] private float minDistance = 0.6f;
    [Tooltip("Angulo maximo entre a frente do ponto e a camera (180 = de qualquer lado).")]
    [SerializeField, Range(10f, 180f)] private float maxViewAngle = 180f;
    [Tooltip("Zoom minimo exigido (0 = nenhum, 1 = zoom maximo).")]
    [SerializeField, Range(0f, 1f)] private float requiredZoom = 0f;
    [Tooltip("Distancia maxima do centro da tela (0.5 = em qualquer lugar do quadro).")]
    [SerializeField, Range(0.05f, 0.5f)] private float centerTolerance = 0.42f;
    [SerializeField] private bool requireLineOfSight = true;
    [SerializeField] private bool useRendererBounds = true;
    [SerializeField] private bool debugLog = true;

    [SerializeField] private GameObject marker;
    [SerializeField] private bool billboard = true;
    [SerializeField] private bool hideMarkerWhenPhotographed = true;
    [SerializeField] private float bobHeight = 0.15f;
    [SerializeField] private float bobSpeed = 2f;

    [SerializeField, HideInInspector] private bool requireZoom;
    [SerializeField, HideInInspector] private Transform losOwner;

    private Renderer[] renderers;
    private Vector3 markerStartLocalPos;
    private Camera mainCam;

    public string Id => locationId;
    public string DisplayName => displayName;

    public Vector3 TargetPoint
    {
        get
        {
            if (!useRendererBounds || renderers == null || renderers.Length == 0)
                return transform.position;

            Bounds bounds = renderers[0].bounds;

            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            return bounds.center;
        }
    }

    private void Awake()
    {
        renderers = CollectRenderers();

        if (marker != null)
            markerStartLocalPos = marker.transform.localPosition;
    }

    private void OnEnable()
    {
        if (!All.Contains(this))
            All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private void LateUpdate()
    {
        if (marker == null || !marker.activeSelf)
            return;

        if (billboard)
        {
            if (mainCam == null)
                mainCam = Camera.main;

            if (mainCam != null)
                marker.transform.rotation = mainCam.transform.rotation;
        }

        if (bobHeight > 0f)
        {
            marker.transform.localPosition =
                markerStartLocalPos +
                Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        }
    }

    public void Configure(string id, string name, GameObject newMarker, float distance, bool zoomOnly, Transform owner)
    {
        locationId = id;
        displayName = name;
        maxDistance = distance;
        requireZoom = zoomOnly;
        losOwner = owner;
        useRendererBounds = false;
        debugLog = false;
        bobHeight = 0.08f;
        if (newMarker != null)
        {
            if (marker != null && marker != newMarker)
                marker.SetActive(false);
            marker = newMarker;
            markerStartLocalPos = marker.transform.localPosition;
        }
        renderers = CollectRenderers();
    }

    public bool HasMarker => marker != null;

    public bool Photographed { get; private set; }

    public void MarkPhotographed()
    {
        Photographed = true;
        if (marker != null && hideMarkerWhenPhotographed)
            marker.SetActive(false);
    }

    public float MaxDistance => maxDistance;

    public const float ZoomTolerance = 0.12f;
    private static readonly float[] ZoomLevels = { 1f / 3f, 1f, 2f / 3f, 0f, 1f / 3f, 2f / 3f };

    public float TargetZoom
    {
        get
        {
            if (requiredZoom > 0f) return requiredZoom;
            List<string> ids = new List<string>();
            foreach (PhotoLocation p in All) if (p != null && !ids.Contains(p.locationId)) ids.Add(p.locationId);
            ids.Sort(System.StringComparer.Ordinal);
            int i = Mathf.Max(0, ids.IndexOf(locationId));
            float z = ZoomLevels[i % ZoomLevels.Length];
            if (requireZoom) z = Mathf.Max(z, 1f / 3f);
            return z;
        }
    }

    public float ZoomMatch(float zoom)
    {
        float d = Mathf.Abs(zoom - TargetZoom);
        return d <= ZoomTolerance ? 1f : Mathf.Clamp01(1f - (d - ZoomTolerance) / 0.55f);
    }

    public PhotoCheck Evaluate(Camera cam, float zoom)
    {
        Vector3 pos = TargetPoint;
        Vector3 vp = cam.WorldToViewportPoint(pos);
        if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) return PhotoCheck.OutOfFrame;
        float distance = Vector3.Distance(cam.transform.position, pos);
        if (distance > maxDistance) return PhotoCheck.TooFar;
        if (distance < minDistance) return PhotoCheck.TooClose;
        if (maxViewAngle < 179f)
        {
            Vector3 toCam = cam.transform.position - pos;
            toCam.y = 0f;
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            if (Vector3.Angle(fwd, toCam) > maxViewAngle) return PhotoCheck.WrongAngle;
        }
        float tz = TargetZoom;
        if (zoom < tz - ZoomTolerance) return PhotoCheck.NeedZoom;
        if (zoom > tz + ZoomTolerance) return PhotoCheck.TooMuchZoom;
        if (Mathf.Abs(vp.x - 0.5f) > centerTolerance || Mathf.Abs(vp.y - 0.5f) > centerTolerance) return PhotoCheck.NotCentered;
        if (requireLineOfSight && Blocked(cam, pos)) return PhotoCheck.Blocked;
        return PhotoCheck.Ok;
    }

    private bool Blocked(Camera cam, Vector3 pos)
    {
        foreach (RaycastHit hit in Physics.RaycastAll(cam.transform.position, (pos - cam.transform.position).normalized,
                     Vector3.Distance(cam.transform.position, pos) - 0.05f, ~0, QueryTriggerInteraction.Ignore))
        {
            Transform t = hit.transform;
            if (t == transform || t.IsChildOf(transform)) continue;
            if (losOwner != null && (t == losOwner || t.IsChildOf(losOwner))) continue;
            if (t.CompareTag("Player") || t.root.CompareTag("Player")) continue;
            string n = t.name.ToLowerInvariant();
            if (n.Contains("glass") || n.Contains("vidro") || n.Contains("window") || n.Contains("janela")) continue;
            return true;
        }
        return false;
    }

    public static string Reason(PhotoCheck c) => c switch
    {
        PhotoCheck.TooFar => "MUITO LONGE",
        PhotoCheck.TooClose => "MUITO PERTO",
        PhotoCheck.WrongAngle => "ÂNGULO ERRADO",
        PhotoCheck.NeedZoom => "MAIS ZOOM",
        PhotoCheck.TooMuchZoom => "MENOS ZOOM",
        PhotoCheck.NotCentered => "CENTRALIZE",
        PhotoCheck.Blocked => "ALGO NA FRENTE",
        _ => string.Empty,
    };

    public bool IsInFrame(Camera cam)
    {
        PhotoCamera pc = PhotoCamera.Current;
        PhotoCheck check = Evaluate(cam, pc != null ? pc.ZoomAmount : 0f);
        Log(check.ToString());
        return check == PhotoCheck.Ok;
    }

    private Renderer[] CollectRenderers()
    {
        Renderer[] all = GetComponentsInChildren<Renderer>();
        List<Renderer> filtered = new List<Renderer>();

        foreach (Renderer r in all)
        {
            if (marker != null && r.transform.IsChildOf(marker.transform))
                continue;

            filtered.Add(r);
        }

        return filtered.ToArray();
    }

    private void Log(string message)
    {
        if (debugLog)
            if (Debug.isDebugBuild) Debug.Log("[PhotoLocation " + locationId + "] " + message, this);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;

        Vector3 point = transform.position;

        if (useRendererBounds)
        {
            Renderer[] found = CollectRenderers();

            if (found.Length > 0)
            {
                Bounds bounds = found[0].bounds;

                for (int i = 1; i < found.Length; i++)
                    bounds.Encapsulate(found[i].bounds);

                point = bounds.center;
            }
        }

        Gizmos.DrawWireSphere(point, 0.5f);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 c = transform.position;
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.6f);
        Gizmos.DrawWireSphere(c, maxDistance);
        Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(c, minDistance);
        if (maxViewAngle < 179f)
        {
            Gizmos.color = Color.yellow;
            Vector3 f = transform.forward;
            f.y = 0f;
            f.Normalize();
            Gizmos.DrawRay(c, Quaternion.Euler(0f, maxViewAngle, 0f) * f * maxDistance);
            Gizmos.DrawRay(c, Quaternion.Euler(0f, -maxViewAngle, 0f) * f * maxDistance);
        }
    }
}
