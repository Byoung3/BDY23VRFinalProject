using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas), typeof(GraphicRaycaster))]
public class VRPauseMenuHUD : MonoBehaviour
{
    [Header("Camera & Placement")]
    public Camera targetCamera;
    [Tooltip("Distance in meters in front of the camera.")]
    public float distanceFromCamera = 1.4f;
    [Tooltip("Vertical offset relative to the camera's forward ray (0 = eye level / centered).")]
    public float verticalOffset = 0f;
    [Tooltip("Horizontal offset (0 = centered).")]
    public float horizontalOffset = 0f;

    [Header("Smoothing & Scale")]
    public float followSpeed = 14f;
    [Tooltip("Set to true for snappy lock, false for smooth damping.")]
    public bool snapImmediately = false;
    public Vector3 canvasScale = new Vector3(0.0015f, 0.0015f, 0.0015f);

    private Canvas menuCanvas;
    private bool initialized = false;

    void Awake()
    {
        menuCanvas = GetComponent<Canvas>();
        if (menuCanvas.renderMode != RenderMode.WorldSpace)
        {
            menuCanvas.renderMode = RenderMode.WorldSpace;
        }

        transform.localScale = canvasScale;
    }

    void OnEnable()
    {
        initialized = false;
        SyncTransform(immediate: true);
    }

    void LateUpdate()
    {
        SyncTransform(immediate: snapImmediately || !initialized);
        initialized = true;
    }

    private void SyncTransform(bool immediate)
    {
        Camera cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam == null)
        {
            cam = FindFirstObjectByType<Camera>();
        }
        if (cam == null) return;

        if (menuCanvas != null && menuCanvas.worldCamera == null)
        {
            menuCanvas.worldCamera = cam;
        }

        Vector3 desiredPos = cam.transform.position
            + cam.transform.forward * distanceFromCamera
            + cam.transform.up * verticalOffset
            + cam.transform.right * horizontalOffset;

        Vector3 lookDir = transform.position - cam.transform.position;
        if (lookDir.sqrMagnitude < 0.0001f)
        {
            lookDir = cam.transform.forward;
        }
        Quaternion desiredRot = Quaternion.LookRotation(lookDir.normalized, cam.transform.up);

        if (immediate)
        {
            transform.position = desiredPos;
            transform.rotation = desiredRot;
            return;
        }

        float t = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);
        transform.position = Vector3.Lerp(transform.position, desiredPos, t);
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, t);
    }
}