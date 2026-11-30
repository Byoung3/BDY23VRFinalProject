using System.Collections.Generic;
using UnityEngine;

public class WorldGenerator : MonoBehaviour
{
    [Header("World Settings")]
    public GameObject chunkPrefab;
    public int worldSizeX = 3;
    public int worldSizeZ = 3;

    [Header("Center Chamber & Prefab")]
    public GameObject centerPrefab;
    public Transform vrPlayerRig;
    [Min(1)] public int chamberSize = 5;

    [Header("True 3D Cave Settings")]
    public float caveNoiseScale = 0.03f;
    [Range(0f, 1f)] public float caveThreshold = 0.52f;
    public float detailNoiseScale = 0.08f;

    [Header("Light Ore Settings")]
public float lightOreNoiseScale = 0.14f;
[Range(0f, 1f)] public float lightOreThreshold = 0.72f;

    private ChunkController[,,] chunks;

    void Start()
    {
        if (chunkPrefab == null || worldSizeX <= 0 || worldSizeZ <= 0)
        {
            Debug.LogWarning("WorldGenerator is missing chunkPrefab or has invalid world dimensions.");
            return;
        }

        chunks = new ChunkController[worldSizeX, 1, worldSizeZ];
        GenerateWorld();
        CarveCenterChamberAndSpawnPrefab();
        PositionVRPlayer();
    }

    void GenerateWorld()
    {
        // Step 1: Instantiate all chunks and populate voxel data first
        for (int x = 0; x < worldSizeX; x++)
        {
            for (int z = 0; z < worldSizeZ; z++)
            {
                GameObject chunkObj = Instantiate(chunkPrefab, transform);
                chunkObj.name = $"Chunk_{x}_{z}";
                chunkObj.transform.localPosition = new Vector3(x * ChunkData.Width, 0f, z * ChunkData.Depth);
                chunkObj.transform.localRotation = Quaternion.identity;
                chunkObj.transform.localScale = Vector3.one;

                ChunkController controller = chunkObj.GetComponent<ChunkController>();
                if (controller == null)
                {
                    controller = chunkObj.AddComponent<ChunkController>();
                }

                ChunkData data = new ChunkData();
                PopulateTrue3DCaves(data, x, z);

                controller.Data = data;
                chunks[x, 0, z] = controller;
            }
        }

        // Step 2: Link all neighbors before building meshes so border faces cull accurately
        for (int x = 0; x < worldSizeX; x++)
        {
            for (int z = 0; z < worldSizeZ; z++)
            {
                ChunkController current = chunks[x, 0, z];

                if (z < worldSizeZ - 1) current.northNeighbor = chunks[x, 0, z + 1];
                if (z > 0) current.southNeighbor = chunks[x, 0, z - 1];
                if (x < worldSizeX - 1) current.eastNeighbor = chunks[x + 1, 0, z];
                if (x > 0) current.westNeighbor = chunks[x - 1, 0, z];
            }
        }

        // Step 3: Initialize and generate meshes once all neighbors are linked
        for (int x = 0; x < worldSizeX; x++)
        {
            for (int z = 0; z < worldSizeZ; z++)
            {
                chunks[x, 0, z].Initialize(chunks[x, 0, z].Data);
            }
        }
    }

    void PopulateTrue3DCaves(ChunkData data, int chunkX, int chunkZ)
    {
        int globalOffsetX = chunkX * ChunkData.Width;
        int globalOffsetZ = chunkZ * ChunkData.Depth;

        for (int x = 0; x < ChunkData.Width; x++)
        {
            for (int z = 0; z < ChunkData.Depth; z++)
            {
                float worldX = x + globalOffsetX;
                float worldZ = z + globalOffsetZ;

                for (int y = 0; y < ChunkData.Height; y++)
                {
                    if (y == 0 || y == ChunkData.Height - 1)
                    {
                        data.map[x, y, z] = BlockType.Bedrock;
                        continue;
                    }

                    float xy = Mathf.PerlinNoise(worldX * caveNoiseScale, y * caveNoiseScale);
                    float yz = Mathf.PerlinNoise(y * caveNoiseScale, worldZ * caveNoiseScale);
                    float xz = Mathf.PerlinNoise(worldX * caveNoiseScale, worldZ * caveNoiseScale);

                    float caveNoise = (xy + yz + xz) / 3f;

                    if (caveNoise > caveThreshold)
                    {
                        data.map[x, y, z] = BlockType.Air;
                    }
                    else
                    {
                        // Offset coordinates so ore pockets don't overlap cave/dirt noise patterns
                        float oreXY = Mathf.PerlinNoise((worldX + 137f) * lightOreNoiseScale, (y + 137f) * lightOreNoiseScale);
                        float oreYZ = Mathf.PerlinNoise((y + 137f) * lightOreNoiseScale, (worldZ + 137f) * lightOreNoiseScale);
                        float oreXZ = Mathf.PerlinNoise((worldX + 137f) * lightOreNoiseScale, (worldZ + 137f) * lightOreNoiseScale);
                        float oreNoise = (oreXY + oreYZ + oreXZ) / 3f;

                        if (oreNoise > lightOreThreshold)
                        {
                            data.map[x, y, z] = BlockType.LightOre;
                        }
                        else
                        {
                            float detailXY = Mathf.PerlinNoise(worldX * detailNoiseScale, y * detailNoiseScale);
                            float detailYZ = Mathf.PerlinNoise(y * detailNoiseScale, worldZ * detailNoiseScale);
                            float detailNoise = detailXY + detailYZ;

                            if (detailNoise > 0.85f)
                            {
                                data.map[x, y, z] = BlockType.Dirt;
                            }
                            else if (detailNoise > 0.55f)
                            {
                                data.map[x, y, z] = BlockType.StoneyDirt;
                            }
                            else
                            {
                                data.map[x, y, z] = BlockType.Stone;
                            }
                        }
                    }
                }
            }
        }
    }

    void CarveCenterChamberAndSpawnPrefab()
    {
        int totalWorldWidth = worldSizeX * ChunkData.Width;
        int totalWorldDepth = worldSizeZ * ChunkData.Depth;

        int centerX = totalWorldWidth / 2;
        int centerZ = totalWorldDepth / 2;
        int centerY = ChunkData.Height / 2;

        int safeSize = Mathf.Max(1, chamberSize);
        int halfHole = safeSize / 2;

        HashSet<ChunkController> dirtyChunks = new HashSet<ChunkController>();

        for (int xOffset = -halfHole; xOffset <= halfHole; xOffset++)
        {
            for (int yOffset = -halfHole; yOffset <= halfHole; yOffset++)
            {
                for (int zOffset = -halfHole; zOffset <= halfHole; zOffset++)
                {
                    int wx = centerX + xOffset;
                    int wy = centerY + yOffset;
                    int wz = centerZ + zOffset;

                    if (wx < 0 || wx >= totalWorldWidth || wz < 0 || wz >= totalWorldDepth)
                        continue;

                    if (wy <= 0 || wy >= ChunkData.Height - 1)
                        continue;

                    int cX = wx / ChunkData.Width;
                    int cZ = wz / ChunkData.Depth;
                    int lX = wx % ChunkData.Width;
                    int lZ = wz % ChunkData.Depth;

                    ChunkController targetChunk = chunks[cX, 0, cZ];
                    if (targetChunk != null && targetChunk.Data != null)
                    {
                        targetChunk.Data.map[lX, wy, lZ] = BlockType.Air;
                        dirtyChunks.Add(targetChunk);
                    }
                }
            }
        }

        foreach (ChunkController dirtyChunk in dirtyChunks)
        {
            dirtyChunk.RebuildMesh();
        }

        if (centerPrefab != null)
        {
            // Center of the carved voxel chamber in WorldGenerator local space
            Vector3 chamberCenterLocal = new Vector3(centerX + 0.5f, centerY + 0.5f, centerZ + 0.5f);
            GameObject spawnedPrefab = Instantiate(centerPrefab, transform);
            spawnedPrefab.name = "CenterLimen";
            spawnedPrefab.transform.localPosition = chamberCenterLocal;
            spawnedPrefab.transform.localRotation = Quaternion.identity;
            spawnedPrefab.transform.localScale = Vector3.one;

            Rigidbody rb = spawnedPrefab.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = spawnedPrefab.transform.position;
                rb.rotation = spawnedPrefab.transform.rotation;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
    }

    void PositionVRPlayer()
    {
        if (vrPlayerRig == null) return;

        int totalWorldWidth = worldSizeX * ChunkData.Width;
        int totalWorldDepth = worldSizeZ * ChunkData.Depth;

        Vector3 centerLocal = new Vector3(totalWorldWidth * 0.5f, ChunkData.Height * 0.5f, totalWorldDepth * 0.5f);
        Vector3 centerGlobal = transform.TransformPoint(centerLocal);

        Vector3 localOffset = new Vector3(0f, 0f, -10f);
        Vector3 spawnGlobal = transform.TransformPoint(centerLocal + localOffset);

        vrPlayerRig.position = spawnGlobal;
        vrPlayerRig.LookAt(centerGlobal);
    }
}