using UnityEngine;

public class TrophyTarget : MonoBehaviour
{
    public static TrophyTarget Instance { get; private set; }

    [HideInInspector] public ChunkController chunk;
    [HideInInspector] public Vector3Int coords;
    [HideInInspector] public Vector3 worldCenter;

    public void Initialize(ChunkController targetChunk, Vector3Int voxelCoords, Vector3 voxelWorldCenter)
    {
        Instance = this;
        chunk = targetChunk;
        coords = voxelCoords;
        worldCenter = voxelWorldCenter;
    }

    public void OnMined()
    {
        if (Instance == this)
        {
            Instance = null;
        }
        Destroy(gameObject);
    }
}