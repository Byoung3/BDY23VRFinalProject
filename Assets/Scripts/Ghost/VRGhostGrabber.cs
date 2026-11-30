using UnityEngine;
using UnityEngine.InputSystem;

public class VRGhostGrabber : MonoBehaviour
{
    [Header("VR Input (B on Right Hand / Y on Left Hand)")]
    public InputActionProperty secondaryButtonAction;
    [Tooltip("Optional second button binding if you want both B and Y active on the same controller.")]
    public InputActionProperty alternateButtonAction;

    [Header("Grab Settings")]
    public Transform grabPoint;
    public float grabRadius = 0.22f;
    public LayerMask ghostLayer;

    private GhostEnemy heldGhost;
    private readonly Collider[] overlapBuffer = new Collider[12];

    public bool IsHoldingGhost => heldGhost != null;

    void Update()
    {
        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded)
        {
            ReleaseCurrentGhost();
            return;
        }

        bool buttonPressedThisFrame = IsActionPressedThisFrame(secondaryButtonAction)
                                   || IsActionPressedThisFrame(alternateButtonAction);

        bool buttonHeld = IsActionHeld(secondaryButtonAction)
                       || IsActionHeld(alternateButtonAction);

        if (heldGhost == null)
        {
            if (buttonPressedThisFrame)
            {
                TryGrabNearestGhost();
            }
        }
        else
        {
            if (buttonHeld)
            {
                heldGhost.UpdateSqueeze(Time.deltaTime);
            }
            else
            {
                ReleaseCurrentGhost();
            }
        }
    }

    private bool IsActionPressedThisFrame(InputActionProperty actionProp)
    {
        return actionProp.action != null && actionProp.action.WasPressedThisFrame();
    }

    private bool IsActionHeld(InputActionProperty actionProp)
    {
        return actionProp.action != null && actionProp.action.IsPressed();
    }

    private void TryGrabNearestGhost()
    {
        Transform anchor = grabPoint != null ? grabPoint : transform;
        int hitCount = Physics.OverlapSphereNonAlloc(
            anchor.position,
            grabRadius,
            overlapBuffer,
            ghostLayer,
            QueryTriggerInteraction.Collide
        );

        GhostEnemy closestGhost = null;
        float bestDistSqr = Mathf.Infinity;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = overlapBuffer[i];
            if (col == null) continue;

            GhostEnemy ghost = col.GetComponentInParent<GhostEnemy>();
            if (ghost == null || ghost.IsGrabbed) continue;

            float distSqr = (ghost.transform.position - anchor.position).sqrMagnitude;
            if (distSqr < bestDistSqr)
            {
                bestDistSqr = distSqr;
                closestGhost = ghost;
            }
        }

        if (closestGhost != null && closestGhost.TryGrab(anchor))
        {
            heldGhost = closestGhost;
        }
    }

    private void ReleaseCurrentGhost()
    {
        if (heldGhost != null)
        {
            heldGhost.Release();
            heldGhost = null;
        }
    }
}