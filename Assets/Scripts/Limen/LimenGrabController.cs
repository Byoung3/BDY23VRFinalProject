using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

public class LimenGrabController : MonoBehaviour
{
    public enum HandSide
    {
        Auto,
        Left,
        Right
    }

    [Header("VR Input (By Reference)")]
    [Tooltip("Assign the shared A-button InputActionReference asset used to grab/release a Limen.")]
    [SerializeField] private InputActionReference grabInputReference;
    [Tooltip("Optional InputActionReference (Vector2) to push/pull a grabbed Limen forward/back along the ray.")]
    [SerializeField] private InputActionReference pushPullJoystickReference;
    [Tooltip("If true, prevents grabbing a Limen while currently holding a piece of light ore.")]
    public bool blockGrabWhileHoldingOre = true;

    public float maxRaycastDistance = 12f;
    public LayerMask limenLayerMask = ~0;

    [Header("Haptic Feedback")]
    public HandSide handSide = HandSide.Auto;
    public HapticImpulsePlayer hapticPlayer;
    [Range(0f, 1f)] public float grabHapticAmplitude = 0.45f;
    [Min(0.01f)] public float grabHapticDuration = 0.12f;
    [Range(0f, 1f)] public float releaseHapticAmplitude = 0.2f;
    [Min(0.01f)] public float releaseHapticDuration = 0.06f;

    [Header("Optional Ray Visual")]
    public LineRenderer rayLine;
    public Color idleColor = Color.white;
    public Color hoveredOrGrabbedColor = new Color(0.45f, 0.8f, 1f, 1f);

    private LimenMiner hoveredLimen;
    private LimenMiner grabbedLimen;
    private HandLightOreFeeder oreFeeder;
    private Vector3 rayEndPoint;
    private bool consumedPressThisFrame = false;
    private readonly List<UnityEngine.XR.InputDevice> cachedDevices = new List<UnityEngine.XR.InputDevice>();

    public bool IsGrabbingLimen => grabbedLimen != null;
    public bool HasHoveredLimen => hoveredLimen != null;
    public bool ConsumedPressThisFrame => consumedPressThisFrame;

    private InputAction GrabAction => grabInputReference != null ? grabInputReference.action : null;
    private InputAction PushPullAction => pushPullJoystickReference != null ? pushPullJoystickReference.action : null;

    void Awake()
    {
        oreFeeder = GetComponent<HandLightOreFeeder>();
        if (oreFeeder == null)
        {
            oreFeeder = GetComponentInParent<HandLightOreFeeder>();
        }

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

        if (PushPullAction != null && !PushPullAction.enabled)
        {
            PushPullAction.Enable();
        }
    }

    void OnDisable()
    {
        ReleaseCurrentGrab(playHaptic: false);
        consumedPressThisFrame = false;
    }

    void Update()
    {
        consumedPressThisFrame = false;

        if (Time.timeScale == 0f ||
            (PauseSaveLoadManager.Instance != null && PauseSaveLoadManager.Instance.IsPaused) ||
            (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded))
        {
            ReleaseCurrentGrab(playHaptic: false);
            if (rayLine != null) rayLine.enabled = false;
            return;
        }

        InputAction grab = GrabAction;

        if (grabbedLimen != null)
        {
            if (grabbedLimen.IsDead || !grabbedLimen.IsGrabbed)
            {
                grabbedLimen = null;
            }
            else if (PushPullAction != null)
            {
                float forwardAxis = PushPullAction.ReadValue<Vector2>().y;
                grabbedLimen.SetGrabForwardInput(forwardAxis);
            }

            if (grab != null && (grab.WasReleasedThisFrame() || !grab.IsPressed()))
            {
                ReleaseCurrentGrab(playHaptic: true);
                consumedPressThisFrame = true;
            }

            Vector3 endPos = grabbedLimen != null ? grabbedLimen.transform.position : rayEndPoint;
            UpdateRayVisual(hasTarget: grabbedLimen != null, endPoint: endPos);
            return;
        }

        if (blockGrabWhileHoldingOre && oreFeeder != null && oreFeeder.IsHoldingOre)
        {
            hoveredLimen = null;
            if (rayLine != null) rayLine.enabled = false;
            return;
        }

        ScanForLimen();
        UpdateRayVisual(hasTarget: hoveredLimen != null, endPoint: rayEndPoint);

        if (hoveredLimen != null && grab != null && grab.WasPressedThisFrame())
        {
            if (hoveredLimen.TryBeginGrab(transform))
            {
                grabbedLimen = hoveredLimen;
                hoveredLimen = null;
                consumedPressThisFrame = true;
                SendHaptic(grabHapticAmplitude, grabHapticDuration);
            }
        }
    }

    private void ScanForLimen()
    {
        hoveredLimen = null;
        Ray ray = new Ray(transform.position, transform.forward);
        rayEndPoint = ray.origin + ray.direction * maxRaycastDistance;

        if (Physics.Raycast(ray, out RaycastHit hit, maxRaycastDistance, limenLayerMask, QueryTriggerInteraction.Ignore))
        {
            rayEndPoint = hit.point;
            LimenMiner limen = hit.collider.GetComponentInParent<LimenMiner>();
            if (limen != null && !limen.IsDead)
            {
                hoveredLimen = limen;
            }
        }
    }

    private void ReleaseCurrentGrab(bool playHaptic)
    {
        if (grabbedLimen != null)
        {
            grabbedLimen.ReleaseGrab();
            grabbedLimen = null;
            if (playHaptic)
            {
                SendHaptic(releaseHapticAmplitude, releaseHapticDuration);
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

    private void UpdateRayVisual(bool hasTarget, Vector3 endPoint)
    {
        if (rayLine == null) return;
        if (!rayLine.enabled) rayLine.enabled = true;

        rayLine.positionCount = 2;
        rayLine.useWorldSpace = true;
        rayLine.SetPosition(0, transform.position);
        rayLine.SetPosition(1, endPoint);

        Color c = hasTarget ? hoveredOrGrabbedColor : idleColor;
        rayLine.startColor = c;
        rayLine.endColor = c;
    }
}