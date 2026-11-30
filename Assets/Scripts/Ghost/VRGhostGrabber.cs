using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public class VRGhostGrabber : MonoBehaviour
{
    [Header("Grab Settings")]
    public Transform holdAnchor;
    public float grabRadius = 2.5f;
    public LayerMask ghostLayerMask = ~0;

    private GhostEnemy heldGhost;
    private bool prevLeftSecondary = false;
    private bool prevRightSecondary = false;

    void Update()
    {
        bool pressed = WasSecondaryButtonJustPressed() || Input.GetKeyDown(KeyCode.B) || Input.GetKeyDown(KeyCode.Y);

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

    private bool WasSecondaryButtonJustPressed()
    {
        bool leftNow = ReadHandSecondary(XRNode.LeftHand);
        bool rightNow = ReadHandSecondary(XRNode.RightHand);

        bool justPressed = (leftNow && !prevLeftSecondary) || (rightNow && !prevRightSecondary);

        prevLeftSecondary = leftNow;
        prevRightSecondary = rightNow;
        return justPressed;
    }

    private bool ReadHandSecondary(XRNode node)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (!device.isValid) return false;

        if (device.TryGetFeatureValue(CommonUsages.secondaryButton, out bool isPressed))
        {
            return isPressed;
        }
        return false;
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