using UnityEngine;

public class VRTopCenterHUD : MonoBehaviour
{
    [Header("Camera & Placement")]
    public Camera targetCamera;
    [Tooltip("Distance in meters in front of the camera.")]
    public float distanceFromCamera = 1.6f;
    [Tooltip("Vertical offset relative to the camera's forward ray (positive = up toward top center).")]
    public float topVerticalOffset = 0.28f;
    [Tooltip("Horizontal offset (0 = centered).")]
    public float horizontalOffset = 0f;

    [Header("Smoothing & Scale")]
    public float followSpeed = 14f;
    [Tooltip("Set to true for snappy lock, false for smooth damping.")]
    public bool snapImmediately = false;
    public Vector3 canvasScale = new Vector3(0.0015f, 0.0015f, 0.0015f);

    private bool initialized = false;

    void Awake()
    {
        transform.localScale = canvasScale;
    }

    void OnEnable()
    {
        initialized = false;
    }

    void LateUpdate()
    {
        Camera cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam == null) return;

        Vector3 desiredPos = cam.transform.position
            + cam.transform.forward * distanceFromCamera
            + cam.transform.up * topVerticalOffset
            + cam.transform.right * horizontalOffset;

        Vector3 lookDir = transform.position - cam.transform.position;
        if (lookDir.sqrMagnitude < 0.0001f)
        {
            lookDir = cam.transform.forward;
        }
        Quaternion desiredRot = Quaternion.LookRotation(lookDir.normalized, cam.transform.up);

        if (!initialized || snapImmediately)
        {
            transform.position = desiredPos;
            transform.rotation = desiredRot;
            initialized = true;
            return;
        }

        float t = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, desiredPos, t);
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, t);
    }
}