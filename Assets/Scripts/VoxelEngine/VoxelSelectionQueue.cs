using System.Collections.Generic;
using UnityEngine;

public class VoxelSelectionQueue : MonoBehaviour
{
    public struct SelectedVoxel
    {
        public ChunkController chunk;
        public Vector3Int coords;
        public Vector3 worldCenter;
        public GameObject highlightInstance;
        public bool isClaimed;

        public SelectedVoxel(ChunkController chunk, Vector3Int coords, Vector3 worldCenter, GameObject highlightInstance)
        {
            this.chunk = chunk;
            this.coords = coords;
            this.worldCenter = worldCenter;
            this.highlightInstance = highlightInstance;
            this.isClaimed = false;
        }
    }

    public static VoxelSelectionQueue Instance { get; private set; }

    [Header("Highlight Visual")]
    public GameObject highlightPrefab; // Cube with collider removed & transparent/emissive material
    public float highlightScale = 1.02f;

    private readonly List<SelectedVoxel> selectedVoxels = new List<SelectedVoxel>();

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private bool IsGamePaused()
    {
        return Time.timeScale == 0f || (PauseSaveLoadManager.Instance != null && PauseSaveLoadManager.Instance.IsPaused);
    }

    private bool IsWithinBounds(Vector3Int coords)
    {
        return coords.x >= 0 && coords.x < ChunkData.Width &&
               coords.y >= 0 && coords.y < ChunkData.Height &&
               coords.z >= 0 && coords.z < ChunkData.Depth;
    }

    public bool IsSelected(ChunkController chunk, Vector3Int coords)
    {
        for (int i = 0; i < selectedVoxels.Count; i++)
        {
            SelectedVoxel item = selectedVoxels[i];
            if (item.chunk == chunk && item.coords == coords)
            {
                return true;
            }
        }
        return false;
    }

    public void SelectVoxel(ChunkController chunk, Vector3Int coords, Vector3 worldCenter)
    {
        if (IsGamePaused()) return;
        if (chunk == null || chunk.Data == null || !IsWithinBounds(coords)) return;

        BlockType type = chunk.Data.map[coords.x, coords.y, coords.z];
        if (type == BlockType.Air || type == BlockType.Bedrock) return;
        if (IsSelected(chunk, coords)) return;

        GameObject highlightObj = null;
        if (highlightPrefab != null)
        {
            highlightObj = Instantiate(highlightPrefab, worldCenter, chunk.transform.rotation, transform);
            Vector3 s = chunk.transform.lossyScale;
            highlightObj.transform.localScale = new Vector3(s.x * highlightScale, s.y * highlightScale, s.z * highlightScale);
        }

        selectedVoxels.Add(new SelectedVoxel(chunk, coords, worldCenter, highlightObj));

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySelect();
        }
    }

    public void DeselectVoxel(ChunkController chunk, Vector3Int coords)
    {
        if (IsGamePaused()) return;

        for (int i = selectedVoxels.Count - 1; i >= 0; i--)
        {
            SelectedVoxel item = selectedVoxels[i];
            if (item.chunk == chunk && item.coords == coords)
            {
                // Don't deselect while a limen is actively claiming/mining it unless desired
                if (item.highlightInstance != null)
                {
                    Destroy(item.highlightInstance);
                }

                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlayDeselect();
                }

                selectedVoxels.RemoveAt(i);
                return;
            }
        }
    }

    public void RemoveVoxel(ChunkController chunk, Vector3Int coords)
    {
        DeselectVoxel(chunk, coords);
    }

    /// <summary>
    /// Finds and claims the closest unclaimed, still-valid selected voxel to 'fromPosition'.
    /// </summary>
    public bool TryClaimClosestVoxel(Vector3 fromPosition, out SelectedVoxel claimed)
    {
        claimed = default;
        int bestIndex = -1;
        float bestDistSqr = Mathf.Infinity;

        for (int i = selectedVoxels.Count - 1; i >= 0; i--)
        {
            SelectedVoxel item = selectedVoxels[i];

            // Clean up stale entries if block became Air/Bedrock, coords went out of bounds, or chunk was destroyed
            if (item.chunk == null || item.chunk.Data == null || !IsWithinBounds(item.coords))
            {
                if (item.highlightInstance != null) Destroy(item.highlightInstance);
                selectedVoxels.RemoveAt(i);
                continue;
            }

            BlockType currentType = item.chunk.Data.map[item.coords.x, item.coords.y, item.coords.z];
            if (currentType == BlockType.Air || currentType == BlockType.Bedrock)
            {
                if (item.highlightInstance != null) Destroy(item.highlightInstance);
                selectedVoxels.RemoveAt(i);
                continue;
            }

            if (item.isClaimed) continue;

            float distSqr = (item.worldCenter - fromPosition).sqrMagnitude;
            if (distSqr < bestDistSqr)
            {
                bestDistSqr = distSqr;
                bestIndex = i;
            }
        }

        if (bestIndex == -1) return false;

        SelectedVoxel chosen = selectedVoxels[bestIndex];
        chosen.isClaimed = true;
        selectedVoxels[bestIndex] = chosen;
        claimed = chosen;
        return true;
    }

    /// <summary>
    /// Releases a claim if a limen aborts before finishing.
    /// </summary>
    public void ReleaseClaim(ChunkController chunk, Vector3Int coords)
    {
        for (int i = 0; i < selectedVoxels.Count; i++)
        {
            SelectedVoxel item = selectedVoxels[i];
            if (item.chunk == chunk && item.coords == coords)
            {
                item.isClaimed = false;
                selectedVoxels[i] = item;
                return;
            }
        }
    }

    public void ClearAllSelections()
    {
        for (int i = selectedVoxels.Count - 1; i >= 0; i--)
        {
            if (selectedVoxels[i].highlightInstance != null)
            {
                Destroy(selectedVoxels[i].highlightInstance);
            }
        }
        selectedVoxels.Clear();
    }
}