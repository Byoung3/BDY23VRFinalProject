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

    [Header("Limen Spawning")]
    [Min(1)] public int startingLimenCount = 3;
    public float limenSpawnRadius = 1.2f;

    [Header("Trophy Settings")]
    public GameObject trophyPrefab;
    [Min(0)] public int excludedCenterChunkRadius = 1; // 1 excludes center 3x3 on 5x5+ worlds; auto-clamps to center chunk on 3x3 worlds

    [Header("World Seed")]
    public bool randomizeSeedOnStart = true;
    public int seed = 12345;

    public int ActiveSeed { get; private set; }
    public Vector3 NoiseOffset { get; private set; }
    private ChunkController[,,] chunks;

    public static WorldGenerator Instance { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void Start()
    {
        if (chunkPrefab == null || worldSizeX <= 0 || worldSizeZ <= 0)
        {
            Debug.LogWarning("WorldGenerator is missing chunkPrefab or has invalid world dimensions.");
            return;
        }

        chunks = new ChunkController[worldSizeX, 1, worldSizeZ];

        InitializeSeed();
        GenerateWorld();
        CarveCenterChamberAndSpawnPrefab();
        SpawnTrophyInPocket();
        PositionVRPlayer();
    }

    void InitializeSeed()
    {
        if (randomizeSeedOnStart)
        {
            // Guid hash guarantees a unique seed even on rapid restarts
            ActiveSeed = System.Guid.NewGuid().GetHashCode();
        }
        else
        {
            ActiveSeed = seed;
        }

        // Seeds UnityEngine.Random for ore placement, trophy location, etc.
        Random.InitState(ActiveSeed);

        // Keep offsets within [-10000, 10000] to avoid float precision artifacts in Mathf.PerlinNoise
        System.Random prng = new System.Random(ActiveSeed);
        NoiseOffset = new Vector3(
            prng.Next(-10000, 10000),
            prng.Next(-10000, 10000),
            prng.Next(-10000, 10000)
        );

        Debug.Log($"World Seed: {ActiveSeed} | Noise Offset: {NoiseOffset}");
    }

    void GenerateWorld()
    {
        if (chunks == null)
        {
            chunks = new ChunkController[worldSizeX, 1, worldSizeZ];
        }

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
                float sampleX = x + globalOffsetX + NoiseOffset.x;
                float sampleZ = z + globalOffsetZ + NoiseOffset.z;

                for (int y = 0; y < ChunkData.Height; y++)
                {
                    if (y == 0 || y == ChunkData.Height - 1)
                    {
                        data.map[x, y, z] = BlockType.Bedrock;
                        continue;
                    }

                    float sampleY = y + NoiseOffset.y;

                    // 1. Cave carving noise
                    float xy = Mathf.PerlinNoise(sampleX * caveNoiseScale, sampleY * caveNoiseScale);
                    float yz = Mathf.PerlinNoise(sampleY * caveNoiseScale, sampleZ * caveNoiseScale);
                    float xz = Mathf.PerlinNoise(sampleX * caveNoiseScale, sampleZ * caveNoiseScale);
                    float caveNoise = (xy + yz + xz) / 3f;

                    if (caveNoise > caveThreshold)
                    {
                        data.map[x, y, z] = BlockType.Air;
                    }
                    else
                    {
                        // 2. Light Ore vein noise (offset by 137 so pockets don't mirror cave shapes)
                        float oreXY = Mathf.PerlinNoise((sampleX + 137f) * lightOreNoiseScale, (sampleY + 137f) * lightOreNoiseScale);
                        float oreYZ = Mathf.PerlinNoise((sampleY + 137f) * lightOreNoiseScale, (sampleZ + 137f) * lightOreNoiseScale);
                        float oreXZ = Mathf.PerlinNoise((sampleX + 137f) * lightOreNoiseScale, (sampleZ + 137f) * lightOreNoiseScale);
                        float oreNoise = (oreXY + oreYZ + oreXZ) / 3f;

                        if (oreNoise > lightOreThreshold)
                        {
                            data.map[x, y, z] = BlockType.LightOre;
                        }
                        else
                        {
                            // 3. Dirt & StoneyDirt detail noise
                            float detailXY = Mathf.PerlinNoise(sampleX * detailNoiseScale, sampleY * detailNoiseScale);
                            float detailYZ = Mathf.PerlinNoise(sampleY * detailNoiseScale, sampleZ * detailNoiseScale);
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
            Vector3 chamberCenterLocal = new Vector3(centerX + 0.5f, centerY + 0.5f, centerZ + 0.5f);

            for (int i = 0; i < startingLimenCount; i++)
            {
                float angle = (i / (float)startingLimenCount) * Mathf.PI * 2f;
                Vector3 localOffset = (startingLimenCount == 1)
                    ? Vector3.zero
                    : new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * limenSpawnRadius;

                Vector3 spawnWorldPos = transform.TransformPoint(chamberCenterLocal + localOffset);
                GameObject spawnedLimen = Instantiate(centerPrefab, spawnWorldPos, transform.rotation, transform);
                spawnedLimen.name = $"Limen_{i + 1}";
                spawnedLimen.transform.localScale = Vector3.one;

                Rigidbody rb = spawnedLimen.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.position = spawnWorldPos;
                    rb.rotation = transform.rotation;
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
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

    void SpawnTrophyInPocket()
    {
        if (trophyPrefab == null)
        {
            Debug.LogWarning("WorldGenerator is missing trophyPrefab.");
            return;
        }

        int centerChunkX = worldSizeX / 2;
        int centerChunkZ = worldSizeZ / 2;

        // Auto-clamp so a 3x3 world excludes the center chunk (1,1), while 5x5+ worlds exclude the center 3x3+ chunks
        int maxValidRadius = Mathf.Max(0, Mathf.Min(worldSizeX, worldSizeZ) / 2 - 1);
        int safeExcludedRadius = Mathf.Clamp(excludedCenterChunkRadius, 0, maxValidRadius);

        List<Vector2Int> outerChunks = new List<Vector2Int>();
        for (int cx = 0; cx < worldSizeX; cx++)
        {
            for (int cz = 0; cz < worldSizeZ; cz++)
            {
                bool isCenterChunk = Mathf.Abs(cx - centerChunkX) <= safeExcludedRadius
                                  && Mathf.Abs(cz - centerChunkZ) <= safeExcludedRadius;
                if (!isCenterChunk)
                {
                    outerChunks.Add(new Vector2Int(cx, cz));
                }
            }
        }

        if (outerChunks.Count == 0)
        {
            outerChunks.Add(new Vector2Int(0, 0));
        }

        ChunkController chosenChunk = null;
        Vector3Int chosenCoords = Vector3Int.zero;
        bool foundSolidPocket = false;

        // Keep 1-block interior margin so all 6 pocket walls stay inside the same chunk and off bedrock
        int minX = 1, maxX = ChunkData.Width - 2;
        int minY = 2, maxY = ChunkData.Height - 3;
        int minZ = 1, maxZ = ChunkData.Depth - 2;

        // Try to find a fully enclosed solid spot so carving 1 voxel forms a natural 1x1x1 pocket
        for (int attempt = 0; attempt < 250; attempt++)
        {
            Vector2Int chunkIdx = outerChunks[Random.Range(0, outerChunks.Count)];
            ChunkController candidateChunk = chunks[chunkIdx.x, 0, chunkIdx.y];
            if (candidateChunk == null || candidateChunk.Data == null) continue;

            int x = Random.Range(minX, maxX + 1);
            int y = Random.Range(minY, maxY + 1);
            int z = Random.Range(minZ, maxZ + 1);

            BlockType[,,] map = candidateChunk.Data.map;
            if (map[x, y, z] != BlockType.Air &&
                map[x + 1, y, z] != BlockType.Air &&
                map[x - 1, y, z] != BlockType.Air &&
                map[x, y + 1, z] != BlockType.Air &&
                map[x, y - 1, z] != BlockType.Air &&
                map[x, y, z + 1] != BlockType.Air &&
                map[x, y, z - 1] != BlockType.Air)
            {
                chosenChunk = candidateChunk;
                chosenCoords = new Vector3Int(x, y, z);
                foundSolidPocket = true;
                break;
            }
        }

        // Fallback: pick a random outer chunk position and seal any open sides with Stone to form a 1x1x1 pocket
        if (!foundSolidPocket)
        {
            Vector2Int chunkIdx = outerChunks[Random.Range(0, outerChunks.Count)];
            chosenChunk = chunks[chunkIdx.x, 0, chunkIdx.y];
            chosenCoords = new Vector3Int(
                Random.Range(minX, maxX + 1),
                Random.Range(minY, maxY + 1),
                Random.Range(minZ, maxZ + 1)
            );

            Vector3Int[] neighbors =
            {
                Vector3Int.right, Vector3Int.left,
                Vector3Int.up, Vector3Int.down,
                Vector3Int.forward, Vector3Int.back
            };

            foreach (Vector3Int dir in neighbors)
            {
                Vector3Int n = chosenCoords + dir;
                if (chosenChunk.Data.map[n.x, n.y, n.z] == BlockType.Air)
                {
                    chosenChunk.Data.map[n.x, n.y, n.z] = BlockType.Stone;
                }
            }
        }

        chosenChunk.Data.map[chosenCoords.x, chosenCoords.y, chosenCoords.z] = BlockType.Trophy;
        chosenChunk.RebuildMesh();

        Vector3 trophyWorldCenter = chosenChunk.transform.TransformPoint(
            new Vector3(chosenCoords.x + 0.5f, chosenCoords.y + 0.5f, chosenCoords.z + 0.5f)
        );

        GameObject trophyObj = Instantiate(trophyPrefab, trophyWorldCenter, chosenChunk.transform.rotation, chosenChunk.transform);
        trophyObj.name = "HiddenTrophy";

        TrophyTarget target = trophyObj.GetComponent<TrophyTarget>();
        if (target == null)
        {
            target = trophyObj.AddComponent<TrophyTarget>();
        }
        target.Initialize(chosenChunk, chosenCoords, trophyWorldCenter);
    }

    public Vector3 GetRandomEdgeWorldPosition(float verticalSpread = 10f)
    {
        float totalWidth = worldSizeX * ChunkData.Width;
        float totalDepth = worldSizeZ * ChunkData.Depth;
        float centerY = ChunkData.Height * 0.5f;

        // Keep 1 block clear of bedrock floor/ceiling
        float y = Mathf.Clamp(
            centerY + Random.Range(-verticalSpread, verticalSpread),
            2f,
            ChunkData.Height - 3f
        );

        float x;
        float z;
        int edge = Random.Range(0, 4);

        switch (edge)
        {
            case 0: // West edge
                x = 1f;
                z = Random.Range(1f, totalDepth - 1f);
                break;
            case 1: // East edge
                x = totalWidth - 1f;
                z = Random.Range(1f, totalDepth - 1f);
                break;
            case 2: // South edge
                x = Random.Range(1f, totalWidth - 1f);
                z = 1f;
                break;
            default: // North edge
                x = Random.Range(1f, totalWidth - 1f);
                z = totalDepth - 1f;
                break;
        }

        return transform.TransformPoint(new Vector3(x, y, z));
    }
}