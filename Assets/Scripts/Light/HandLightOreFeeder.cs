using UnityEngine;
using UnityEngine.InputSystem;

public class HandLightOreFeeder : MonoBehaviour
{
    [Header("VR Input")]
    public InputActionProperty aButtonAction;

    [Header("Held Ore Setup")]
    public GameObject lightOreHandPrefab;
    public Transform rightCursor;
    public Transform handHoldPoint;
    public Vector3 localOffset = Vector3.zero;
    public Vector3 localEulerAngles = Vector3.zero;
    public Vector3 localScale = Vector3.one;

    private GameObject activeHeldOre;

    public bool IsHoldingOre => activeHeldOre != null;

    private Transform AnchorTransform =>
        rightCursor != null ? rightCursor : (handHoldPoint != null ? handHoldPoint : transform);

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

        if (activeHeldOre != null && LightOreGameManager.Instance != null && LightOreGameManager.Instance.LightOreCount <= 0)
        {
            ClearHeldOre();
            return;
        }

        if (aButtonAction.action != null && aButtonAction.action.WasPressedThisFrame())
        {
            if (IsHoldingOre)
            {
                ClearHeldOre();
            }
            else
            {
                SpawnOreInHand();
            }
        }
    }

    void LateUpdate()
    {
        if (activeHeldOre != null)
        {
            FollowAnchor();
        }
    }

    public void SyncOreVisualWithInventory(int oreCount)
    {
        if (oreCount <= 0)
        {
            ClearHeldOre();
            return;
        }

        if (activeHeldOre != null)
        {
            FollowAnchor();
        }
    }

    private void FollowAnchor()
    {
        if (activeHeldOre == null) return;

        Transform anchor = AnchorTransform;
        activeHeldOre.SetActive(true);
        activeHeldOre.transform.position = anchor.TransformPoint(localOffset);
        activeHeldOre.transform.rotation = anchor.rotation * Quaternion.Euler(localEulerAngles);
        activeHeldOre.transform.localScale = localScale;
    }

    private void SpawnOreInHand()
    {
        if (lightOreHandPrefab == null || LightOreGameManager.Instance == null) return;
        if (!LightOreGameManager.Instance.HasLightOre(1)) return;
        if (activeHeldOre != null) return;

        // Spawn outside hierarchy so RightCursor disabling never hides or deactivates the ore
        activeHeldOre = Instantiate(lightOreHandPrefab);
        activeHeldOre.transform.SetParent(null, true);
        FollowAnchor();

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