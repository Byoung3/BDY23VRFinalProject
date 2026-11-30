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
    public InputActionProperty triggerAction;
    public float maxReachDistance = 10f;

    [Header("Hover Preview Cursor (Optional)")]
    public Transform hoverCursor;
    public float hoverScale = 1.01f;

    private bool hasValidTarget = false;
    private ChunkController hoveredChunk;
    private Vector3Int hoveredVoxelCoords;
    private Vector3 hoveredVoxelWorldCenter;
    private Quaternion hoveredVoxelRotation;

    // Add this field to VRVoxelMiner:
    private HandLightOreFeeder oreFeeder;

    void Awake()
    {
        oreFeeder = GetComponent<HandLightOreFeeder>();
    }

    void Update()
    {
        // Stop all mining/selection once all Limens have died
        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded)
        {
            if (hoverCursor != null && hoverCursor.gameObject.activeSelf)
            {
                hoverCursor.gameObject.SetActive(false);
            }
            return;
        }

        // Pause voxel raycasting while holding Light Ore or pressing A to spawn ore
        // Pause voxel raycasting while holding Light Ore
        if (oreFeeder != null && oreFeeder.IsHoldingOre)
        {
            if (hoverCursor != null && hoverCursor.gameObject.activeSelf)
            {
                hoverCursor.gameObject.SetActive(false);
            }
            return;
        }

        UpdateHoveredVoxel();
        UpdateHoverCursor();

        if (triggerAction.action != null && triggerAction.action.WasPressedThisFrame() && hasValidTarget)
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

        Ray ray = new Ray(transform.position, transform.forward);
        if (!Physics.Raycast(ray, out RaycastHit hit, maxReachDistance))
        {
            return;
        }

        // Allow selecting the 3D Trophy prefab inside its 1x1x1 pocket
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

        ChunkController chunk = hit.collider.GetComponent<ChunkController>();
        if (chunk == null || chunk.Data == null)
        {
            return;
        }

        // Step slightly inside the hit block along the inward normal to get the hit voxel rather than its neighbor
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