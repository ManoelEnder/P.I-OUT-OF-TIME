using UnityEngine;

public class MenuSpin : MonoBehaviour
{
    [SerializeField] private Vector3 axis = Vector3.forward;
    [SerializeField] private float degreesPerSecond = 180f;

    private void Update()
    {
        transform.Rotate(axis, degreesPerSecond * Time.unscaledDeltaTime, Space.Self);
    }
}
