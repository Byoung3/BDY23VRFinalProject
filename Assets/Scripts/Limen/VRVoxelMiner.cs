using UnityEngine;
using UnityEngine.InputSystem;

public class VRVoxelMiner : MonoBehaviour
{
    [Header("VR Input Action")]
    public InputActionProperty triggerAction;

    [Header("Mining Settings")]
    public float maxReachDistance = 5f;
    public string limenTag = "Limen";

    [Header("Highlight Cursor")]
    public Transform highlightCursor; // Assign a cube/wireframe slightly larger than 1 unit (e.g., 1.02, 1.02, 1.02)
    public float highlightScale = 1.02f;

    private bool hasValidTarget = false;
    private ChunkController hoveredChunk;
    private Vector3Int hoveredVoxelCoords;
    private Vector3 hoveredVoxelWorldCenter;
    private Quaternion hoveredVoxelRotation;

    void Update()
    {
        UpdateHoveredVoxel();
        UpdateHighlightVisual();

        float triggerValue = triggerAction.action != null
            ? triggerAction.action.ReadValue<float>()
            : (Input.GetAxis("Trigger") > 0.1f ? 1f : 0f);

        if (triggerValue > 0.5f && hasValidTarget)
        {
            TryDispatchClosestLimen();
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

        ChunkController chunk = hit.collider.GetComponent<ChunkController>();
        if (chunk == null)
        {
            return;
        }

        // Step slightly inside the hit voxel along the inward normal so we sample the hit block, not its neighbor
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

    void UpdateHighlightVisual()
    {
        if (highlightCursor == null)
        {
            return;
        }

        if (!hasValidTarget)
        {
            if (highlightCursor.gameObject.activeSelf)
            {
                highlightCursor.gameObject.SetActive(false);
            }
            return;
        }

        if (!highlightCursor.gameObject.activeSelf)
        {
            highlightCursor.gameObject.SetActive(true);
        }

        highlightCursor.position = hoveredVoxelWorldCenter;
        highlightCursor.rotation = hoveredVoxelRotation;

        // Match chunk scale multiplied by highlightScale so it wraps cleanly around the voxel
        Vector3 chunkLossyScale = hoveredChunk.transform.lossyScale;
        highlightCursor.localScale = new Vector3(
            chunkLossyScale.x * highlightScale,
            chunkLossyScale.y * highlightScale,
            chunkLossyScale.z * highlightScale
        );
    }

    void TryDispatchClosestLimen()
    {
        LimenMiner availableLimen = FindClosestAvailableLimen(hoveredVoxelWorldCenter);
        if (availableLimen != null)
        {
            availableLimen.DispatchTo(
                hoveredVoxelWorldCenter,
                hoveredChunk,
                hoveredVoxelCoords.x,
                hoveredVoxelCoords.y,
                hoveredVoxelCoords.z
            );
        }
    }

    LimenMiner FindClosestAvailableLimen(Vector3 targetPos)
    {
        GameObject[] limenObjects = GameObject.FindGameObjectsWithTag(limenTag);
        LimenMiner closestLimen = null;
        float minDistanceSqr = Mathf.Infinity;

        foreach (GameObject obj in limenObjects)
        {
            LimenMiner miner = obj.GetComponent<LimenMiner>();
            if (miner != null && !miner.isBusy)
            {
                float distSqr = (obj.transform.position - targetPos).sqrMagnitude;
                if (distSqr < minDistanceSqr)
                {
                    minDistanceSqr = distSqr;
                    closestLimen = miner;
                }
            }
        }

        return closestLimen;
    }
}