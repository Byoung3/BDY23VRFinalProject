using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(LineRenderer))]
public class TrophyLineGuide : MonoBehaviour
{
    [Header("Trigger Input")]
    [Tooltip("Button action determined on this component that activates the trophy line.")]
    public InputActionProperty activateAction;

    [Header("Cost & Duration")]
    public int oreCost = 25;
    public float durationSeconds = 5f;

    [Header("Anchors & Target")]
    [Tooltip("Start point of the line (e.g., active hand/cursor/grab anchor). Falls back to this transform.")]
    public Transform lineOrigin;
    [Tooltip("Target trophy transform. If null at runtime, attempts to find a TrophyTarget or Trophy object.")]
    public Transform trophyTarget;
    public Vector3 targetOffset = Vector3.zero;

    [Header("Debug")]
    public bool logDebug = true;

    private LineRenderer lineRenderer;
    private float remainingTime = 0f;
    private bool isActive = false;

    void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.positionCount = 2;
        lineRenderer.enabled = false;

        if (lineOrigin == null)
        {
            lineOrigin = transform;
        }
    }

    void OnEnable()
    {
        if (activateAction.action != null)
        {
            activateAction.action.Enable();
        }
    }

    void OnDisable()
    {
        if (activateAction.action != null)
        {
            activateAction.action.Disable();
        }

        if (isActive)
        {
            StopLine();
        }
    }

    void Start()
    {
        ResolveTrophyTarget();
    }

    private void ResolveTrophyTarget()
    {
        if (trophyTarget != null) return;

        if (TrophyTarget.Instance != null)
        {
            trophyTarget = TrophyTarget.Instance.transform;
            return;
        }

        GameObject trophyObj = GameObject.FindWithTag("Trophy");
        if (trophyObj != null)
        {
            trophyTarget = trophyObj.transform;
        }
    }

    void Update()
    {
        if (activateAction.action != null && activateAction.action.WasPressedThisFrame())
        {
            TryActivateFromButton();
        }

        if (!isActive) return;

        if (trophyTarget == null)
        {
            StopLine();
            return;
        }

        remainingTime -= Time.deltaTime;
        if (remainingTime <= 0f)
        {
            StopLine();
            return;
        }

        UpdateLinePositions();
    }

    public bool TryActivateFromButton()
    {
        if (isActive)
        {
            if (logDebug) Debug.Log("[TrophyLineGuide] Trophy line is already active.", this);
            return false;
        }

        ResolveTrophyTarget();
        if (trophyTarget == null)
        {
            if (logDebug) Debug.LogWarning("[TrophyLineGuide] No Trophy Target assigned or found.", this);
            return false;
        }

        LightOreGameManager manager = LightOreGameManager.Instance;
        if (manager == null)
        {
            if (logDebug) Debug.LogWarning("[TrophyLineGuide] LightOreGameManager.Instance is null.", this);
            return false;
        }

        if (!manager.TryConsumeLightOre(oreCost))
        {
            if (logDebug) Debug.Log($"[TrophyLineGuide] Need at least {oreCost} ore to activate TrophyLine (have {manager.LightOreCount}).", this);
            return false;
        }

        remainingTime = durationSeconds;
        isActive = true;
        lineRenderer.enabled = true;
        UpdateLinePositions();

        if (logDebug)
        {
            Debug.Log($"[TrophyLineGuide] Spent {oreCost} ore. TrophyLine active for {durationSeconds}s.", this);
        }
        return true;
    }

    public void StopLine()
    {
        isActive = false;
        remainingTime = 0f;
        if (lineRenderer != null)
        {
            lineRenderer.enabled = false;
        }
    }

    private void UpdateLinePositions()
    {
        if (lineRenderer == null || trophyTarget == null) return;

        Vector3 startPos = lineOrigin != null ? lineOrigin.position : transform.position;
        Vector3 endPos = trophyTarget.position + targetOffset;

        lineRenderer.SetPosition(0, startPos);
        lineRenderer.SetPosition(1, endPos);
    }
}