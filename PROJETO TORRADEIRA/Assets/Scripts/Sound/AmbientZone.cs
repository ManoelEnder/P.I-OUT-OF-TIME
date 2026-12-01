using UnityEngine;

public enum AmbientArea { Auto, Corridor, Office, Kitchen, Bathroom, Storage, Machines, Hall }

// Caixa (em espaço local) que diz qual é o "clima sonoro" do lugar.
// Sem zona, o AmbientDirector descobre sozinho olhando o tamanho do espaço e os objetos em volta.
public class AmbientZone : MonoBehaviour
{
    public AmbientArea area = AmbientArea.Office;
    public Vector3 center;
    public Vector3 size = new Vector3(6f, 4f, 6f);
    [Tooltip("Quando duas zonas se sobrepõem, vale a de maior prioridade.")]
    public int priority;

    public bool Contains(Vector3 p)
    {
        Vector3 local = transform.InverseTransformPoint(p) - center;
        Vector3 h = size * 0.5f;
        return Mathf.Abs(local.x) <= h.x && Mathf.Abs(local.y) <= h.y && Mathf.Abs(local.z) <= h.z;
    }

    public static AmbientArea At(Vector3 p)
    {
        AmbientZone best = null;
        foreach (AmbientZone z in FindObjectsByType<AmbientZone>(FindObjectsSortMode.None))
            if (z.area != AmbientArea.Auto && z.Contains(p) && (best == null || z.priority > best.priority)) best = z;
        return best != null ? best.area : AmbientArea.Auto;
    }

    private void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.2f, 0.7f, 1f, 0.8f);
        Gizmos.DrawWireCube(center, size);
    }
}
