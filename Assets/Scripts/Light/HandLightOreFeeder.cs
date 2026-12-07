using UnityEngine;
using UnityEngine.InputSystem;

public class HandLightOreFeeder : MonoBehaviour
{
    [Header("VR Input")]
    public InputActionProperty aButtonAction;
    [Tooltip("Bind to Right Controller Thumbstick / Joystick (Vector2) to push/pull held ore.")]
    public InputActionProperty rightJoystickAction;
    public float joystickMoveSpeed = 1.5f;
    [Range(0f, 0.5f)] public float joystickDeadzone = 0.15f;

    [Header("Forward / Backward Limits (From Controller)")]
    [Tooltip("Closest allowed forward distance from the controller (keep >= 0 so it never goes behind/past the controller).")]
    [Min(0f)] public float minDistanceFromController = 0.1f;
    [Tooltip("Farthest allowed forward distance from the controller.")]
    [Min(0.1f)] public float maxDistanceFromController = 25f;

    [Header("Held Ore Setup")]
    public GameObject lightOreHandPrefab;
    public Transform rightCursor;
    public Transform handHoldPoint;
    public Vector3 localOffset = new Vector3(0f, 0f, 0.4f);
    public Vector3 localEulerAngles = Vector3.zero;
    public Vector3 localScale = Vector3.one;

    private GameObject activeHeldOre;
    private float defaultForwardDistance;

    public bool IsHoldingOre => activeHeldOre != null;

    private Transform AnchorTransform =>
        rightCursor != null ? rightCursor : (handHoldPoint != null ? handHoldPoint : transform);

    private void GetClampedDistanceBounds(out float minDist, out float maxDist)
    {
        minDist = Mathf.Max(0f, minDistanceFromController);
        maxDist = Mathf.Max(minDist, maxDistanceFromController);
    }

    private float ClampForwardDistance(float distance)
    {
        GetClampedDistanceBounds(out float minDist, out float maxDist);
        return Mathf.Clamp(distance, minDist, maxDist);
    }

    void Awake()
    {
        defaultForwardDistance = ClampForwardDistance(localOffset.z);
        localOffset.z = defaultForwardDistance;
    }

    void OnEnable()
    {
        if (aButtonAction.action != null && !aButtonAction.action.enabled)
        {
            aButtonAction.action.Enable();
        }

        if (rightJoystickAction.action != null && !rightJoystickAction.action.enabled)
        {
            rightJoystickAction.action.Enable();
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

        if (activeHeldOre != null)
        {
            UpdateHeldOreDistanceFromJoystick();
        }
    }

    void LateUpdate()
    {
        if (activeHeldOre != null)
        {
            FollowAnchor();
        }
    }

    private void UpdateHeldOreDistanceFromJoystick()
    {
        if (rightJoystickAction.action == null) return;

        Vector2 stickInput = rightJoystickAction.action.ReadValue<Vector2>();
        float forwardAxis = stickInput.y;

        if (Mathf.Abs(forwardAxis) <= joystickDeadzone) return;

        localOffset.z = ClampForwardDistance(
            localOffset.z + forwardAxis * joystickMoveSpeed * Time.unscaledDeltaTime
        );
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

        localOffset.z = ClampForwardDistance(localOffset.z);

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

        localOffset.z = ClampForwardDistance(defaultForwardDistance);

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