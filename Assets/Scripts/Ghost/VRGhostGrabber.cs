using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

public class VRGhostGrabber : MonoBehaviour
{
    public enum HandSide
    {
        Auto,
        Left,
        Right
    }

    [Header("VR Input (By Reference)")]
    [Tooltip("Assign an InputActionReference asset (e.g., B on Right Controller or Y on Left Controller) to grab/banish ghosts and pickups.")]
    [SerializeField] private InputActionReference grabInputReference;

    [Header("Raycast & Hold Settings")]
    public float maxGrabRange = 15f;
    public float holdDistance = 1.1f;
    [Tooltip("Distance along the controller raycast where a ghost is placed when released before banish completes.")]
    [Min(0f)] public float dropRaycastDistance = 10f;
    public float holdFollowSpeed = 18f;
    public LayerMask grabLayerMask = ~0;

    [Header("Haptic Feedback")]
    public HandSide handSide = HandSide.Auto;
    public HapticImpulsePlayer hapticPlayer;
    [Range(0f, 1f)] public float ghostGrabAmplitude = 0.45f;
    [Min(0.01f)] public float ghostGrabDuration = 0.14f;
    [Range(0f, 1f)] public float pickupGrabAmplitude = 0.5f;
    [Min(0.01f)] public float pickupGrabDuration = 0.15f;

    [Header("Optional Raycast Visual")]
    public LineRenderer grabRayLine;
    public Color canGrabColor = Color.cyan;
    public Color holdingColor = Color.yellow;
    public Color idleColor = new Color(1f, 1f, 1f, 0.25f);

    [Header("Ghost Hold Anchor")]
    [Tooltip("Optional anchor transform; if null, this transform is used.")]
    public Transform holdAnchor;

    private GhostEnemy heldGhost;
    private GhostEnemy hoveredGhost;
    private GroundLightBoostPickup hoveredPickup;
    private Vector3 rayEndPoint;
    private readonly List<UnityEngine.XR.InputDevice> cachedDevices = new List<UnityEngine.XR.InputDevice>();

    private InputAction GrabAction => grabInputReference != null ? grabInputReference.action : null;
    private Transform AnchorTransform => holdAnchor != null ? holdAnchor : transform;

    void Awake()
    {
        if (hapticPlayer == null)
        {
            hapticPlayer = GetComponentInParent<HapticImpulsePlayer>();
        }
    }

    void OnEnable()
    {
        if (GrabAction != null && !GrabAction.enabled)
        {
            GrabAction.Enable();
        }
    }

    void OnDisable()
    {
        ReleaseHeldGhost(placeAtDropDistance: false);
    }

    void Update()
    {
        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded)
        {
            ReleaseHeldGhost(placeAtDropDistance: false);
            SetRayVisible(false);
            return;
        }

        InputAction grab = GrabAction;

        if (heldGhost != null)
        {
            UpdateHeldGhost();

            if (heldGhost == null)
            {
                UpdateRayVisual(false, false);
                return;
            }

            UpdateRayVisual(true, false);

            if (grab != null && (grab.WasReleasedThisFrame() || !grab.IsPressed()))
            {
                ReleaseHeldGhost(placeAtDropDistance: true);
            }
            return;
        }

        ScanRaycastTarget();
        UpdateRayVisual(false, hoveredGhost != null || hoveredPickup != null);

        if (grab != null && grab.WasPressedThisFrame())
        {
            if (hoveredPickup != null)
            {
                if (hoveredPickup.TryGrab())
                {
                    SendHaptic(pickupGrabAmplitude, pickupGrabDuration);
                }
                hoveredPickup = null;
            }
            else if (hoveredGhost != null)
            {
                TryStartHoldingGhost(hoveredGhost);
                hoveredGhost = null;
            }
        }
    }

    private UnityEngine.XR.InputDeviceCharacteristics ResolveTargetCharacteristics()
    {
        UnityEngine.XR.InputDeviceCharacteristics baseChars = UnityEngine.XR.InputDeviceCharacteristics.Controller;

        if (handSide == HandSide.Left)
        {
            return baseChars | UnityEngine.XR.InputDeviceCharacteristics.Left;
        }
        if (handSide == HandSide.Right)
        {
            return baseChars | UnityEngine.XR.InputDeviceCharacteristics.Right;
        }

        string path = $"{name} {(transform.parent != null ? transform.parent.name : string.Empty)}".ToLowerInvariant();
        if (path.Contains("left"))
        {
            return baseChars | UnityEngine.XR.InputDeviceCharacteristics.Left;
        }
        if (path.Contains("right"))
        {
            return baseChars | UnityEngine.XR.InputDeviceCharacteristics.Right;
        }

        return baseChars;
    }

    private void SendHaptic(float amplitude, float duration)
    {
        if (amplitude <= 0f || duration <= 0f) return;

        if (hapticPlayer != null && hapticPlayer.SendHapticImpulse(amplitude, duration))
        {
            return;
        }

        UnityEngine.XR.InputDeviceCharacteristics desiredChars = ResolveTargetCharacteristics();
        InputDevices.GetDevicesWithCharacteristics(desiredChars, cachedDevices);
        for (int i = 0; i < cachedDevices.Count; i++)
        {
            UnityEngine.XR.InputDevice device = cachedDevices[i];
            if (device.isValid && device.TryGetHapticCapabilities(out HapticCapabilities caps) && caps.supportsImpulse)
            {
                device.SendHapticImpulse(0u, amplitude, duration);
                return;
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
        if (ghost != null && !ghost.IsGrabbed)
        {
            hoveredGhost = ghost;
        }
    }

    private void TryStartHoldingGhost(GhostEnemy ghost)
    {
        if (ghost == null) return;

        Transform anchor = AnchorTransform;
        if (!ghost.TryGrab(this, anchor))
        {
            return;
        }

        heldGhost = ghost;
        Vector3 desiredHoldPos = anchor.position + anchor.forward * Mathf.Max(0f, holdDistance);
        heldGhost.transform.position = Vector3.Lerp(
            heldGhost.transform.position,
            desiredHoldPos,
            Mathf.Clamp01(holdFollowSpeed * Time.deltaTime)
        );
        SendHaptic(ghostGrabAmplitude, ghostGrabDuration);
    }

    private void UpdateHeldGhost()
    {
        if (heldGhost == null) return;

        if (!heldGhost.IsGrabbed)
        {
            heldGhost = null;
            return;
        }

        Transform anchor = AnchorTransform;
        Vector3 desiredHoldPos = anchor.position + anchor.forward * Mathf.Max(0f, holdDistance);
        Vector3 smoothedPos = Vector3.Lerp(
            heldGhost.transform.position,
            desiredHoldPos,
            Mathf.Clamp01(holdFollowSpeed * Time.deltaTime)
        );

        heldGhost.UpdateSqueeze(this, Time.deltaTime);

        if (heldGhost == null || !heldGhost.IsGrabbed)
        {
            heldGhost = null;
            return;
        }

        heldGhost.transform.position = smoothedPos;
    }

    private void ReleaseHeldGhost(bool placeAtDropDistance)
    {
        if (heldGhost == null) return;

        GhostEnemy ghostToRelease = heldGhost;
        heldGhost = null;

        ghostToRelease.Release(this);

        if (placeAtDropDistance && ghostToRelease != null)
        {
            Vector3 dropPos = transform.position + transform.forward * Mathf.Max(0f, dropRaycastDistance);
            ghostToRelease.transform.position = dropPos;

            Rigidbody ghostRb = ghostToRelease.GetComponent<Rigidbody>();
            if (ghostRb != null)
            {
                ghostRb.position = dropPos;
                ghostRb.linearVelocity = Vector3.zero;
                ghostRb.angularVelocity = Vector3.zero;
            }
        }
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