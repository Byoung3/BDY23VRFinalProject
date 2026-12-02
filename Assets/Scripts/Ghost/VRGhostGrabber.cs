using UnityEngine;
using UnityEngine.InputSystem;

public class VRGhostGrabber : MonoBehaviour
{
    [Header("Transforms & Offset")]
    [Tooltip("Controller transform used for the Z-axis offset when cursor is inactive.")]
    public Transform rightController;
    [Tooltip("Optional cursor transform (may disable itself when Play mode starts).")]
    public Transform rightCursor;
    [Tooltip("Optional persistent anchor transform updated each frame. If null, one is created at runtime.")]
    public Transform grabPoint;
    [Tooltip("Z-axis offset in local space from the controller/anchor.")]
    public float controllerZOffset = 0.03f;

    [Header("Detection")]
    public float grabRadius = 0.6f;
    public LayerMask ghostLayer;
    public int maxOverlapHits = 16;

    [Header("B & Y Button Inputs")]
    public InputActionProperty bButtonAction;
    public InputActionProperty yButtonAction;

    [Header("Debug")]
    public bool logDebug = true;

    private Collider[] overlapBuffer;
    private GhostEnemy grabbedGhost;
    private bool ownsRuntimeGrabPoint;

    void Awake()
    {
        overlapBuffer = new Collider[Mathf.Max(1, maxOverlapHits)];

        if (grabPoint == null)
        {
            GameObject anchorObj = new GameObject("RuntimeGhostGrabPoint");
            anchorObj.transform.SetParent(transform, false);
            grabPoint = anchorObj.transform;
            ownsRuntimeGrabPoint = true;
        }

        UpdateGrabPointPosition();
    }

    void OnEnable()
    {
        if (bButtonAction.action != null) bButtonAction.action.Enable();
        if (yButtonAction.action != null) yButtonAction.action.Enable();
    }

    void OnDisable()
    {
        if (grabbedGhost != null)
        {
            grabbedGhost.Release(this);
            grabbedGhost = null;
        }

        if (bButtonAction.action != null) bButtonAction.action.Disable();
        if (yButtonAction.action != null) yButtonAction.action.Disable();
    }

    void OnDestroy()
    {
        if (ownsRuntimeGrabPoint && grabPoint != null)
        {
            Destroy(grabPoint.gameObject);
        }
    }

    private void UpdateGrabPointPosition()
    {
        if (grabPoint == null) return;

        if (rightCursor != null && rightCursor.gameObject.activeInHierarchy)
        {
            grabPoint.position = rightCursor.position;
            grabPoint.rotation = rightCursor.rotation;
        }
        else if (rightController != null)
        {
            grabPoint.position = rightController.TransformPoint(new Vector3(0f, 0f, controllerZOffset));
            grabPoint.rotation = rightController.rotation;
        }
        else
        {
            grabPoint.position = transform.TransformPoint(new Vector3(0f, 0f, controllerZOffset));
            grabPoint.rotation = transform.rotation;
        }
    }

    void Update()
    {
        UpdateGrabPointPosition();

        if (grabbedGhost != null && !grabbedGhost.IsGrabbed)
        {
            grabbedGhost = null;
        }

        bool bPressed = bButtonAction.action != null && bButtonAction.action.WasPressedThisFrame();
        bool yPressed = yButtonAction.action != null && yButtonAction.action.WasPressedThisFrame();
        bool grabPressedThisFrame = bPressed || yPressed;

        bool bHeld = bButtonAction.action != null && bButtonAction.action.IsPressed();
        bool yHeld = yButtonAction.action != null && yButtonAction.action.IsPressed();
        bool grabHeld = bHeld || yHeld;

        if (grabbedGhost == null)
        {
            if (grabPressedThisFrame)
            {
                if (logDebug)
                {
                    Debug.Log($"[VRGhostGrabber] Grab pressed on '{name}' at {grabPoint.position} (zOffset={controllerZOffset}).", this);
                }
                TryGrabNearestGhost();
            }
        }
        else
        {
            if (grabHeld)
            {
                grabbedGhost.UpdateSqueeze(this, Time.deltaTime);
            }
            else
            {
                if (logDebug)
                {
                    Debug.Log($"[VRGhostGrabber] Released '{grabbedGhost.name}' early from '{name}'.", this);
                }
                grabbedGhost.Release(this);
                grabbedGhost = null;
            }
        }
    }

    private void TryGrabNearestGhost()
    {
        Vector3 origin = grabPoint != null ? grabPoint.position : transform.position;
        int hitCount = Physics.OverlapSphereNonAlloc(
            origin,
            grabRadius,
            overlapBuffer,
            ghostLayer,
            QueryTriggerInteraction.Collide
        );

        GhostEnemy closestGhost = null;
        float closestGhostDistSqr = float.MaxValue;

        GroundLightBoostPickup closestPickup = null;
        float closestPickupDistSqr = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = overlapBuffer[i];
            if (hit == null) continue;

            GhostEnemy ghost = hit.GetComponentInParent<GhostEnemy>();
            if (ghost != null && !ghost.IsGrabbed)
            {
                float distSqr = (ghost.transform.position - origin).sqrMagnitude;
                if (distSqr < closestGhostDistSqr)
                {
                    closestGhostDistSqr = distSqr;
                    closestGhost = ghost;
                }
                continue;
            }

            GroundLightBoostPickup pickup = hit.GetComponentInParent<GroundLightBoostPickup>();
            if (pickup != null)
            {
                float distSqr = (pickup.transform.position - origin).sqrMagnitude;
                if (distSqr < closestPickupDistSqr)
                {
                    closestPickupDistSqr = distSqr;
                    closestPickup = pickup;
                }
            }
        }

        if (closestGhost != null && closestGhost.TryGrab(this, grabPoint))
        {
            grabbedGhost = closestGhost;
            if (logDebug)
            {
                Debug.Log($"[VRGhostGrabber] '{name}' grabbed '{grabbedGhost.name}'.", grabbedGhost);
            }
            return;
        }

        if (closestPickup != null && closestPickup.TryGrab())
        {
            if (logDebug)
            {
                Debug.Log($"[VRGhostGrabber] '{name}' grabbed ground boost '{closestPickup.name}'.", closestPickup);
            }
            return;
        }

        if (logDebug)
        {
            Debug.LogWarning($"[VRGhostGrabber] '{name}' found no available ghost or boost within {grabRadius}m on mask {ghostLayer.value} (hits={hitCount}) at {origin}.", this);
        }
    }
}