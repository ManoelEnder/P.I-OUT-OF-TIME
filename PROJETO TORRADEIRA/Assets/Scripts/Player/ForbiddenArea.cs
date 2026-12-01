using UnityEngine;

// Caixa (em espaço local) onde o player nunca deveria estar. Se entrar, o VoidRescue puxa ele de volta.
public class ForbiddenArea : MonoBehaviour
{
    public Vector3 center;
    public Vector3 size = new Vector3(4f, 4f, 4f);

    public static bool Contains(Vector3 p)
    {
        foreach (ForbiddenArea a in FindObjectsByType<ForbiddenArea>(FindObjectsSortMode.None))
        {
            Vector3 local = a.transform.InverseTransformPoint(p) - a.center;
            Vector3 h = a.size * 0.5f;
            if (Mathf.Abs(local.x) <= h.x && Mathf.Abs(local.y) <= h.y && Mathf.Abs(local.z) <= h.z) return true;
        }
        return false;
    }

    private void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.6f, 0.1f, 1f, 0.9f);
        Gizmos.DrawWireCube(center, size);
    }
}
