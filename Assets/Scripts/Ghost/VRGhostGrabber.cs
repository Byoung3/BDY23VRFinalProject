using UnityEngine;
using UnityEngine.InputSystem;

public class VRGhostGrabber : MonoBehaviour
{
    [Header("Input & Raycast Settings")]
    [Tooltip("Bind to B (Right Controller) or Y (Left Controller) secondary button.")]
    public InputActionProperty grabAction;
    public float maxGrabRange = 15f;
    public float holdDistance = 1.6f;
    public float holdFollowSpeed = 18f;
    public LayerMask grabLayerMask = ~0;

    [Header("Optional Raycast Visual")]
    public LineRenderer grabRayLine;
    public Color canGrabColor = Color.cyan;
    public Color holdingColor = Color.yellow;
    public Color idleColor = new Color(1f, 1f, 1f, 0.25f);

    [Header("Ghost Banish Stretch & Shrink")]
    public float holdBanishDuration = 0.85f;
    [Tooltip("How tall the ghost stretches vertically (Y) before vanishing.")]
    public float upwardStretchMultiplier = 2.4f;

    private GhostEnemy heldGhost;
    private Vector3 heldGhostInitialScale = Vector3.one;
    private float holdTimer = 0f;
    private bool wasGhostKinematic = false;
    private bool wasGhostGravity = true;

    private GhostEnemy hoveredGhost;
    private GroundLightBoostPickup hoveredPickup;
    private Vector3 rayEndPoint;

    void OnEnable()
    {
        if (grabAction.action != null)
        {
            grabAction.action.Enable();
        }
    }

    void Update()
    {
        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded)
        {
            ReleaseHeldGhost();
            SetRayVisible(false);
            return;
        }

        if (heldGhost != null)
        {
            UpdateHeldGhost();
            UpdateRayVisual(true, false);

            if (grabAction.action != null && (grabAction.action.WasReleasedThisFrame() || !grabAction.action.IsPressed()))
            {
                ReleaseHeldGhost();
            }
            return;
        }

        ScanRaycastTarget();
        UpdateRayVisual(false, hoveredGhost != null || hoveredPickup != null);

        if (grabAction.action != null && grabAction.action.WasPressedThisFrame())
        {
            if (hoveredPickup != null)
            {
                hoveredPickup.TryGrab();
                hoveredPickup = null;
            }
            else if (hoveredGhost != null)
            {
                StartHoldingGhost(hoveredGhost);
                hoveredGhost = null;
            }
        }
    }

    private void ScanRaycastTarget()
    {
        hoveredGhost = null;
        hoveredPickup = null;

        Ray ray = new Ray(transform.position, transform.forward);
        rayEndPoint = ray.origin + ray.direction * maxGrabRange;

        if (!Physics.Raycast(ray, out RaycastHit hit, maxGrabRange, grabLayerMask, QueryTriggerInteraction.Collide))
        {
            return;
        }

        rayEndPoint = hit.point;

        GroundLightBoostPickup pickup = hit.collider.GetComponentInParent<GroundLightBoostPickup>();
        if (pickup != null)
        {
            hoveredPickup = pickup;
            return;
        }

        GhostEnemy ghost = hit.collider.GetComponentInParent<GhostEnemy>();
        if (ghost != null)
        {
            hoveredGhost = ghost;
        }
    }

    private void StartHoldingGhost(GhostEnemy ghost)
    {
        if (ghost == null) return;

        heldGhost = ghost;
        heldGhostInitialScale = heldGhost.transform.localScale;
        holdTimer = 0f;

        Rigidbody ghostRb = heldGhost.GetComponent<Rigidbody>();
        if (ghostRb != null)
        {
            wasGhostKinematic = ghostRb.isKinematic;
            wasGhostGravity = ghostRb.useGravity;
            ghostRb.useGravity = false;
            ghostRb.linearVelocity = Vector3.zero;
            ghostRb.angularVelocity = Vector3.zero;
        }
    }

    private void UpdateHeldGhost()
    {
        if (heldGhost == null) return;

        Vector3 desiredHoldPos = transform.position + transform.forward * holdDistance;
        Rigidbody ghostRb = heldGhost.GetComponent<Rigidbody>();

        if (ghostRb != null && !ghostRb.isKinematic)
        {
            Vector3 toTarget = desiredHoldPos - ghostRb.position;
            ghostRb.linearVelocity = toTarget * holdFollowSpeed;
        }
        else
        {
            heldGhost.transform.position = Vector3.Lerp(
                heldGhost.transform.position,
                desiredHoldPos,
                Mathf.Clamp01(holdFollowSpeed * Time.deltaTime)
            );
        }

        holdTimer += Time.deltaTime;
        float progress = holdBanishDuration > 0f ? Mathf.Clamp01(holdTimer / holdBanishDuration) : 1f;

        // Shrink X and Z down to near-zero while stretching Y upward
        float sideScaleFactor = Mathf.Lerp(1f, 0.001f, progress);
        float topScaleY = Mathf.Max(0.001f, heldGhostInitialScale.y * upwardStretchMultiplier);
        float currentY = Mathf.Lerp(heldGhostInitialScale.y, topScaleY, progress);

        heldGhost.transform.localScale = new Vector3(
            heldGhostInitialScale.x * sideScaleFactor,
            currentY,
            heldGhostInitialScale.z * sideScaleFactor
        );

        if (progress >= 1f)
        {
            GhostEnemy ghostToDestroy = heldGhost;
            heldGhost = null;
            holdTimer = 0f;
            Destroy(ghostToDestroy.gameObject);
        }
    }

    private void ReleaseHeldGhost()
    {
        if (heldGhost != null)
        {
            heldGhost.transform.localScale = heldGhostInitialScale;

            Rigidbody ghostRb = heldGhost.GetComponent<Rigidbody>();
            if (ghostRb != null)
            {
                ghostRb.useGravity = wasGhostGravity;
                ghostRb.isKinematic = wasGhostKinematic;
            }
            heldGhost = null;
        }
        holdTimer = 0f;
    }

    private void UpdateRayVisual(bool isHolding, bool hasTarget)
    {
        if (grabRayLine == null) return;

        SetRayVisible(true);
        grabRayLine.positionCount = 2;
        grabRayLine.useWorldSpace = true;
        grabRayLine.SetPosition(0, transform.position);
        grabRayLine.SetPosition(1, isHolding && heldGhost != null ? heldGhost.transform.position : rayEndPoint);

        Color c = isHolding ? holdingColor : (hasTarget ? canGrabColor : idleColor);
        grabRayLine.startColor = c;
        grabRayLine.endColor = c;
    }

    private void SetRayVisible(bool visible)
    {
        if (grabRayLine != null && grabRayLine.enabled != visible)
        {
            grabRayLine.enabled = visible;
        }
    }
}