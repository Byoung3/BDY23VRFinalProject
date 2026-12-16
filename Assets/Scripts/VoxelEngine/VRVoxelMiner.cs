using UnityEngine;
using UnityEngine.InputSystem;

public class VRVoxelMiner : MonoBehaviour
{
    public enum HandMode
    {
        Select,
        Deselect
    }

    [Header("Hand & Input Settings")]
    public HandMode mode = HandMode.Select;
    [Tooltip("Assign the Right Trigger InputActionReference asset used to select/deselect blocks.")]
    [SerializeField] private InputActionReference triggerInputReference;
    [Tooltip("Optional fallback if Trigger Input Reference is left unassigned.")]
    public InputActionProperty triggerAction;
    [Tooltip("Maximum distance the raycast line reaches visually.")]
    public float maxReachDistance = 10f;
    [Tooltip("Maximum distance at which voxels can be selected or deselected.")]
    public float maxSelectDeselectDistance = 5f;

    [Header("Visible Raycast Line")]
    public LineRenderer rayLine;
    public Color validTargetColor = new Color(0.45f, 0.8f, 1f, 1f); // Light blue when hitting a valid target in range
    public Color noTargetColor = Color.white; // White when not hitting or out of selection range
    public float lineStartWidth = 0.01f;
    public float lineEndWidth = 0.005f;

    [Header("Hover Preview Cursor (Optional)")]
    public Transform hoverCursor;
    public float hoverScale = 1.01f;

    private bool hasValidTarget = false;
    private Vector3 rayEndPoint;
    private ChunkController hoveredChunk;
    private Vector3Int hoveredVoxelCoords;
    private Vector3 hoveredVoxelWorldCenter;
    private Quaternion hoveredVoxelRotation;

    private HandLightOreFeeder oreFeeder;
    private LimenGrabController limenGrabController;

    private InputAction TriggerAction =>
        triggerInputReference != null && triggerInputReference.action != null
            ? triggerInputReference.action
            : triggerAction.action;

    void Awake()
    {
        oreFeeder = GetComponent<HandLightOreFeeder>();
        if (oreFeeder == null)
        {
            oreFeeder = GetComponentInParent<HandLightOreFeeder>();
        }

        limenGrabController = GetComponent<LimenGrabController>();
        if (limenGrabController == null)
        {
            limenGrabController = GetComponentInParent<LimenGrabController>();
        }

        if (rayLine == null)
        {
            rayLine = GetComponent<LineRenderer>();
        }

        if (rayLine != null)
        {
            rayLine.positionCount = 2;
            rayLine.useWorldSpace = true;
            rayLine.startWidth = lineStartWidth;
            rayLine.endWidth = lineEndWidth;
        }
    }

    void OnEnable()
    {
        InputAction action = TriggerAction;
        if (action != null && !action.enabled)
        {
            action.Enable();
        }
    }

    void OnDisable()
    {
        ClearHoverState();
    }

    private bool IsPausedOrLocked()
    {
        if (Time.timeScale == 0f)
        {
            return true;
        }

        if (PauseSaveLoadManager.Instance != null && PauseSaveLoadManager.Instance.IsPaused)
        {
            return true;
        }

        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded)
        {
            return true;
        }

        if (oreFeeder != null && oreFeeder.IsHoldingOre)
        {
            return true;
        }

        return false;
    }

    private void ClearHoverState()
    {
        hasValidTarget = false;
        hoveredChunk = null;
        hoveredVoxelCoords = Vector3Int.zero;
        hoveredVoxelWorldCenter = Vector3.zero;
        hoveredVoxelRotation = Quaternion.identity;

        SetRayVisible(false);

        if (hoverCursor != null && hoverCursor.gameObject.activeSelf)
        {
            hoverCursor.gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (IsPausedOrLocked())
        {
            ClearHoverState();
            return;
        }

        UpdateHoveredVoxel();
        UpdateRayVisual();
        UpdateHoverCursor();

        bool limenBusy = limenGrabController != null &&
            (limenGrabController.IsGrabbingLimen ||
             limenGrabController.HasHoveredLimen ||
             limenGrabController.ConsumedPressThisFrame);

        InputAction action = TriggerAction;
        if (!limenBusy && action != null && action.WasPressedThisFrame() && hasValidTarget)
        {
            if (VoxelSelectionQueue.Instance == null) return;

            if (mode == HandMode.Select)
            {
                VoxelSelectionQueue.Instance.SelectVoxel(hoveredChunk, hoveredVoxelCoords, hoveredVoxelWorldCenter);
            }
            else if (mode == HandMode.Deselect)
            {
                VoxelSelectionQueue.Instance.DeselectVoxel(hoveredChunk, hoveredVoxelCoords);
            }
        }
    }

    void UpdateHoveredVoxel()
    {
        hasValidTarget = false;
        hoveredChunk = null;

        float effectiveMaxDist = Mathf.Max(0.1f, maxReachDistance);
        float effectiveSelectDist = Mathf.Clamp(maxSelectDeselectDistance, 0.1f, effectiveMaxDist);

        Ray ray = new Ray(transform.position, transform.forward);
        rayEndPoint = ray.origin + ray.direction * effectiveMaxDist;

        if (!Physics.Raycast(ray, out RaycastHit hit, effectiveMaxDist))
        {
            return;
        }

        rayEndPoint = hit.point;

        // Enforce the selection/deselection distance limit
        if (hit.distance > effectiveSelectDist)
        {
            return;
        }

        TrophyTarget trophy = hit.collider.GetComponentInParent<TrophyTarget>();
        if (trophy != null && trophy.chunk != null && trophy.chunk.Data != null)
        {
            if (trophy.chunk.Data.map[trophy.coords.x, trophy.coords.y, trophy.coords.z] == BlockType.Trophy)
            {
                hasValidTarget = true;
                hoveredChunk = trophy.chunk;
                hoveredVoxelCoords = trophy.coords;
                hoveredVoxelWorldCenter = trophy.worldCenter;
                hoveredVoxelRotation = trophy.chunk.transform.rotation;
                return;
            }
        }

        ChunkUpgradeNode upgradeNode = hit.collider.GetComponentInParent<ChunkUpgradeNode>();
        if (upgradeNode != null && upgradeNode.chunk != null && upgradeNode.chunk.Data != null)
        {
            if (upgradeNode.chunk.Data.map[upgradeNode.coords.x, upgradeNode.coords.y, upgradeNode.coords.z] == BlockType.UpgradeNode)
            {
                hasValidTarget = true;
                hoveredChunk = upgradeNode.chunk;
                hoveredVoxelCoords = upgradeNode.coords;
                hoveredVoxelWorldCenter = upgradeNode.worldCenter;
                hoveredVoxelRotation = upgradeNode.chunk.transform.rotation;
                return;
            }
        }

        ChunkController chunk = hit.collider.GetComponent<ChunkController>();
        if (chunk == null || chunk.Data == null)
        {
            return;
        }

        Vector3 hitPointInsideBlock = hit.point - (hit.normal * 0.01f);
        Vector3 localPos = chunk.transform.InverseTransformPoint(hitPointInsideBlock);

        int x = Mathf.FloorToInt(localPos.x);
        int y = Mathf.FloorToInt(localPos.y);
        int z = Mathf.FloorToInt(localPos.z);

        if (x < 0 || x >= ChunkData.Width || y < 0 || y >= ChunkData.Height || z < 0 || z >= ChunkData.Depth)
        {
            return;
        }

        BlockType selectedBlock = chunk.Data.map[x, y, z];
        if (selectedBlock == BlockType.Air || selectedBlock == BlockType.Bedrock)
        {
            return;
        }

        hasValidTarget = true;
        hoveredChunk = chunk;
        hoveredVoxelCoords = new Vector3Int(x, y, z);
        hoveredVoxelWorldCenter = chunk.transform.TransformPoint(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));
        hoveredVoxelRotation = chunk.transform.rotation;
    }

    void UpdateRayVisual()
    {
        if (rayLine == null) return;

        SetRayVisible(true);
        rayLine.SetPosition(0, transform.position);
        rayLine.SetPosition(1, rayEndPoint);

        Color activeColor = hasValidTarget ? validTargetColor : noTargetColor;
        rayLine.startColor = activeColor;
        rayLine.endColor = activeColor;
    }

    void SetRayVisible(bool visible)
    {
        if (rayLine != null && rayLine.enabled != visible)
        {
            rayLine.enabled = visible;
        }
    }

    void UpdateHoverCursor()
    {
        if (hoverCursor == null)
        {
            return;
        }

        if (!hasValidTarget)
        {
            if (hoverCursor.gameObject.activeSelf)
            {
                hoverCursor.gameObject.SetActive(false);
            }
            return;
        }

        if (!hoverCursor.gameObject.activeSelf)
        {
            hoverCursor.gameObject.SetActive(true);
        }

        hoverCursor.position = hoveredVoxelWorldCenter;
        hoverCursor.rotation = hoveredVoxelRotation;

        Vector3 chunkLossyScale = hoveredChunk.transform.lossyScale;
        hoverCursor.localScale = new Vector3(
            chunkLossyScale.x * hoverScale,
            chunkLossyScale.y * hoverScale,
            chunkLossyScale.z * hoverScale
        );
    }
}