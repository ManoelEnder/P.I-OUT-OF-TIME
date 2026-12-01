using UnityEngine;

// Caixa (em espaço local) onde as fitas VHS não podem nascer.
public class TapeExclusionZone : MonoBehaviour
{
    public Vector3 center;
    public Vector3 size = new Vector3(4f, 4f, 4f);

    public static bool Contains(Vector3 p)
    {
        foreach (TapeExclusionZone z in FindObjectsByType<TapeExclusionZone>(FindObjectsSortMode.None))
        {
            Vector3 local = z.transform.InverseTransformPoint(p) - z.center;
            Vector3 h = z.size * 0.5f;
            if (Mathf.Abs(local.x) <= h.x && Mathf.Abs(local.y) <= h.y && Mathf.Abs(local.z) <= h.z) return true;
        }
        return false;
    }

    private void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.25f);
        Gizmos.DrawCube(center, size);
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.9f);
        Gizmos.DrawWireCube(center, size);
    }
}
