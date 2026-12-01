using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public class VRGhostGrabber : MonoBehaviour
{
    public enum FallbackXRButton
    {
        SecondaryButton,
        PrimaryButton
    }

    [Header("Input Action (Assign in Inspector)")]
    public InputActionReference grabButtonAction;

    [Header("Fallback XR Button (Used if Action is unassigned)")]
    public FallbackXRButton fallbackButton = FallbackXRButton.SecondaryButton;
    public XRNode fallbackHand = XRNode.RightHand;
    public bool allowEditorKeyboardFallback = true;

    [Header("Grab Settings")]
    public Transform holdAnchor;
    public float grabRadius = 2.5f;
    public LayerMask ghostLayerMask = ~0;

    private GhostEnemy heldGhost;
    private bool prevFallbackPressed = false;

    void OnEnable()
    {
        if (grabButtonAction != null && grabButtonAction.action != null)
        {
            grabButtonAction.action.Enable();
        }
    }

    void OnDisable()
    {
        if (grabButtonAction != null && grabButtonAction.action != null)
        {
            grabButtonAction.action.Disable();
        }
    }

    void Update()
    {
        bool pressed = WasGrabButtonJustPressed();

        if (pressed)
        {
            if (heldGhost != null)
            {
                ReleaseGhost();
            }
            else
            {
                TryGrabNearestGhost();
            }
        }

        if (heldGhost != null && holdAnchor != null)
        {
            CharacterController cc = heldGhost.GetComponent<CharacterController>();
            if (cc != null)
            {
                cc.enabled = false;
                heldGhost.transform.position = holdAnchor.position;
                heldGhost.transform.rotation = holdAnchor.rotation;
                cc.enabled = true;
            }
            else
            {
                heldGhost.transform.position = holdAnchor.position;
                heldGhost.transform.rotation = holdAnchor.rotation;
            }
        }
    }

    private bool WasGrabButtonJustPressed()
    {
        if (grabButtonAction != null && grabButtonAction.action != null)
        {
            return grabButtonAction.action.WasPressedThisFrame();
        }

        bool nowPressed = ReadFallbackXRButton();
        if (allowEditorKeyboardFallback && Keyboard.current != null)
        {
            nowPressed = nowPressed || Keyboard.current.bKey.isPressed || Keyboard.current.yKey.isPressed;
        }

        bool justPressed = nowPressed && !prevFallbackPressed;
        prevFallbackPressed = nowPressed;
        return justPressed;
    }

    private bool ReadFallbackXRButton()
    {
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(fallbackHand);
        if (!device.isValid) return false;

        InputFeatureUsage<bool> usage = fallbackButton == FallbackXRButton.PrimaryButton
            ? UnityEngine.XR.CommonUsages.primaryButton
            : UnityEngine.XR.CommonUsages.secondaryButton;

        return device.TryGetFeatureValue(usage, out bool isPressed) && isPressed;
    }

    private void TryGrabNearestGhost()
    {
        Vector3 origin = holdAnchor != null ? holdAnchor.position : transform.position;
        Collider[] hits = Physics.OverlapSphere(origin, grabRadius, ghostLayerMask, QueryTriggerInteraction.Collide);

        GhostEnemy closest = null;
        float bestDist = float.MaxValue;

        foreach (Collider hit in hits)
        {
            GhostEnemy ghost = hit.GetComponentInParent<GhostEnemy>();
            if (ghost == null) continue;

            float d = Vector3.Distance(origin, ghost.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                closest = ghost;
            }
        }

        if (closest != null)
        {
            heldGhost = closest;
            heldGhost.SendMessage("OnGrabbed", SendMessageOptions.DontRequireReceiver);
        }
    }

    private void ReleaseGhost()
    {
        if (heldGhost != null)
        {
            heldGhost.SendMessage("OnReleased", SendMessageOptions.DontRequireReceiver);
            heldGhost = null;
        }
    }
}