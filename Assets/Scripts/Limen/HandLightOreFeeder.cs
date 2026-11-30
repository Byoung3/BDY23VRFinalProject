using UnityEngine;
using UnityEngine.InputSystem;

public class HandLightOreFeeder : MonoBehaviour
{
    [Header("VR Input")]
    public InputActionProperty aButtonAction;

    [Header("Held Ore Setup")]
    public GameObject lightOreHandPrefab;
    public Transform handHoldPoint;
    public Vector3 localOffset = Vector3.zero;
    public Vector3 localEulerAngles = Vector3.zero;

    private GameObject activeHeldOre;

    public bool IsHoldingOre => activeHeldOre != null;

    void OnEnable()
    {
        if (aButtonAction.action != null && !aButtonAction.action.enabled)
        {
            aButtonAction.action.Enable();
        }
    }

    void Update()
    {
        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded)
        {
            ClearHeldOre();
            return;
        }

        if (aButtonAction.action != null && aButtonAction.action.WasPressedThisFrame())
        {
            if (IsHoldingOre)
            {
                // Put ore back without consuming if not yet given to a limen
                ClearHeldOre();
            }
            else
            {
                SpawnOreInHand();
            }
        }
    }

    private void SpawnOreInHand()
    {
        if (lightOreHandPrefab == null)
        {
            Debug.LogWarning("HandLightOreFeeder is missing lightOreHandPrefab.");
            return;
        }

        if (LightOreGameManager.Instance == null || !LightOreGameManager.Instance.HasLightOre(1))
        {
            return;
        }

        Transform anchor = handHoldPoint != null ? handHoldPoint : transform;
        activeHeldOre = Instantiate(lightOreHandPrefab, anchor);
        activeHeldOre.transform.localPosition = localOffset;
        activeHeldOre.transform.localRotation = Quaternion.Euler(localEulerAngles);

        // Strip or disable any non-trigger physics colliders so the held ore never blocks or collides physically
        Collider[] allColliders = activeHeldOre.GetComponentsInChildren<Collider>(true);
        foreach (Collider c in allColliders)
        {
            c.isTrigger = true;
        }

        Rigidbody[] allBodies = activeHeldOre.GetComponentsInChildren<Rigidbody>(true);
        foreach (Rigidbody r in allBodies)
        {
            r.isKinematic = true;
            r.useGravity = false;
        }

        HeldLightOre heldComponent = activeHeldOre.GetComponent<HeldLightOre>();
        if (heldComponent == null)
        {
            heldComponent = activeHeldOre.AddComponent<HeldLightOre>();
        }
        heldComponent.Initialize(this);
    }

    public void NotifyOreConsumed()
    {
        activeHeldOre = null;
    }

    public void ClearHeldOre()
    {
        if (activeHeldOre != null)
        {
            Destroy(activeHeldOre);
            activeHeldOre = null;
        }
    }
}