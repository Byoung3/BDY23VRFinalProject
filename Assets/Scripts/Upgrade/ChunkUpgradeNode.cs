using UnityEngine;

public class ChunkUpgradeNode : MonoBehaviour
{
    [HideInInspector] public ChunkController chunk;
    [HideInInspector] public Vector3Int coords;
    [HideInInspector] public Vector3 worldCenter;

    private bool collected = false;

    public void Initialize(ChunkController targetChunk, Vector3Int voxelCoords)
    {
        Vector3 center = targetChunk != null
            ? targetChunk.transform.TransformPoint(new Vector3(voxelCoords.x + 0.5f, voxelCoords.y + 0.5f, voxelCoords.z + 0.5f))
            : transform.position;
        Initialize(targetChunk, voxelCoords, center);
    }

    public void Initialize(ChunkController targetChunk, Vector3Int voxelCoords, Vector3 voxelWorldCenter)
    {
        chunk = targetChunk;
        coords = voxelCoords;
        worldCenter = voxelWorldCenter;
    }

    // Call this from your mining / interaction / trigger logic when the player or Limen mines the node
    public void CollectUpgrade()
    {
        if (collected) return;
        collected = true;

        if (UpgradeManager.Instance != null)
        {
            UpgradeManager.Instance.GrantRandomUpgrade();
        }

        if (chunk != null && chunk.Data != null)
        {
            if (chunk.Data.map[coords.x, coords.y, coords.z] == BlockType.UpgradeNode)
            {
                chunk.ModifyBlock(coords.x, coords.y, coords.z, BlockType.Air);
            }
        }

        Destroy(gameObject);
    }
}