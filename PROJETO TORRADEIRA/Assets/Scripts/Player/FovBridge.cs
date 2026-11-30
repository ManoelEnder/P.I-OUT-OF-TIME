using Unity.Cinemachine;
using UnityEngine;

[DefaultExecutionOrder(-10000)]
public class FovBridge : MonoBehaviour
{
    [SerializeField, HideInInspector] private Camera cam;
    [SerializeField, HideInInspector] private CinemachineCamera vcam;
    [SerializeField, HideInInspector] private RunCameraRig rig;
    [SerializeField, HideInInspector] private float lastApplied = -1f;
    [SerializeField, HideInInspector] private float requested;

    public void Init(Camera c, CinemachineCamera v, RunCameraRig r, float startFov)
    {
        InitValues(c, v, r, startFov);
    }

    private void InitValues(Camera c, CinemachineCamera v, RunCameraRig r, float startFov)
    {
        cam = c;
        vcam = v;
        rig = r;
        requested = startFov;
        lastApplied = startFov;
    }

    private void LateUpdate()
    {
        if (cam == null || vcam == null)
            return;

        if (Mathf.Abs(cam.fieldOfView - lastApplied) > 0.001f && cam.fieldOfView > 1f)
            requested = cam.fieldOfView;
        float fov = rig != null ? rig.RunFov(requested) : requested;
        LensSettings lens = vcam.Lens;
        lens.FieldOfView = fov;
        lens.NearClipPlane = cam.nearClipPlane;
        vcam.Lens = lens;
        lastApplied = fov;
    }
}
