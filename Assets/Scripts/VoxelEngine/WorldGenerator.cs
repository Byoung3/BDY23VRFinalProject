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

    [Header("Trophy & Upgrade Prefabs")]
    public GameObject trophyPrefab;
    public GameObject chunkUpgradePrefab;
    [Min(0)] public int excludedCenterChunkRadius = 1; // 1 excludes center 3x3 on 5x5+ worlds; auto-clamps to center chunk on 3x3 worlds

    [Header("Center Chamber Test Case")]
    [Tooltip("When enabled, spawns one upgrade node and one trophy inside the cleared center area for quick testing.")]
    public bool spawnTestItemsInCenterChamber = false;
    public Vector3Int testUpgradeOffset = new Vector3Int(-2, 0, 1);
    public Vector3Int testTrophyOffset = new Vector3Int(2, 0, 1);

    [Header("World Seed")]
    public bool randomizeSeedOnStart = true;
    public int seed = 12345;

    public int ActiveSeed { get; private set; }
    public Vector3 NoiseOffset { get; private set; }

    private ChunkController[,,] chunks;
    private BlockType[,,][,,] initialGeneratedMaps;
    private GameSaveData activeLoadData;

    public static WorldGenerator Instance { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (PauseSaveLoadManager.PendingLoadData != null)
        {
            activeLoadData = PauseSaveLoadManager.PendingLoadData;
            worldSizeX = Mathf.Max(1, activeLoadData.worldSizeX);
            worldSizeZ = Mathf.Max(1, activeLoadData.worldSizeZ);
            WorldSizeSelection.SetWorldSize(worldSizeX, worldSizeZ);
        }
        else if (WorldSizeSelection.HasSelection)
        {
            worldSizeX = Mathf.Max(1, WorldSizeSelection.SelectedSizeX);
            worldSizeZ = Mathf.Max(1, WorldSizeSelection.SelectedSizeZ);
        }
    }

    void Start()
    {
        if (chunkPrefab == null || worldSizeX <= 0 || worldSizeZ <= 0)
        {
            Debug.LogWarning("WorldGenerator is missing chunkPrefab or has invalid world dimensions.");
            return;
        }

        chunks = new ChunkController[worldSizeX, 1, worldSizeZ];
        initialGeneratedMaps = new BlockType[worldSizeX, 1, worldSizeZ][,,];

        InitializeSeed();
        GenerateWorld();
        SpawnHiddenUpgradePerChunk();
        CarveCenterChamberAndSpawnPrefab();
        SnapshotInitialMaps();
        ApplySavedBlockEdits();
        SpawnCenterChamberTestItems();
        SpawnTrophyInPocket();
        PositionVRPlayer();

        if (activeLoadData != null)
        {
            if (PauseSaveLoadManager.Instance != null)
            {
                PauseSaveLoadManager.Instance.ApplyLoadedDataInCurrentScene(activeLoadData);
            }
            else
            {
                ApplyLoadedLimens(activeLoadData.limens);
            }

            if (PauseSaveLoadManager.PendingLoadData == activeLoadData)
            {
                PauseSaveLoadManager.PendingLoadData = null;
            }
            activeLoadData = null;
        }
    }

    void InitializeSeed()
    {
        if (activeLoadData != null && activeLoadData.hasExplicitSeed)
        {
            ActiveSeed = activeLoadData.seed;
            Random.InitState(ActiveSeed);
            NoiseOffset = activeLoadData.noiseOffset;
            Debug.Log($"Loaded World Seed: {ActiveSeed} | Noise Offset: {NoiseOffset}");
            return;
        }

        bool forceNewMap = PauseSaveLoadManager.ForceNewWorldOnNextLoad;
        PauseSaveLoadManager.ForceNewWorldOnNextLoad = false;

        if (randomizeSeedOnStart || forceNewMap)
        {
            ActiveSeed = System.Guid.NewGuid().GetHashCode();
        }
        else
        {
            ActiveSeed = seed;
        }

        Random.InitState(ActiveSeed);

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
        int totalWorldWidth = worldSizeX * ChunkData.Width;
        int totalWorldDepth = worldSizeZ * ChunkData.Depth;

        for (int x = 0; x < ChunkData.Width; x++)
        {
            int worldX = globalOffsetX + x;
            bool isWorldBorderX = (worldX == 0 || worldX == totalWorldWidth - 1);

            for (int z = 0; z < ChunkData.Depth; z++)
            {
                int worldZ = globalOffsetZ + z;
                bool isWorldBorderZ = (worldZ == 0 || worldZ == totalWorldDepth - 1);

                float sampleX = worldX + NoiseOffset.x;
                float sampleZ = worldZ + NoiseOffset.z;

                for (int y = 0; y < ChunkData.Height; y++)
                {
                    if (y == 0 || y == ChunkData.Height - 1 || isWorldBorderX || isWorldBorderZ)
                    {
                        data.map[x, y, z] = BlockType.Bedrock;
                        continue;
                    }

                    float sampleY = y + NoiseOffset.y;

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

    private void SnapshotInitialMaps()
    {
        if (chunks == null || initialGeneratedMaps == null) return;

        for (int cx = 0; cx < worldSizeX; cx++)
        {
            for (int cz = 0; cz < worldSizeZ; cz++)
            {
                ChunkController chunk = chunks[cx, 0, cz];
                if (chunk == null || chunk.Data == null) continue;

                BlockType[,,] copy = new BlockType[ChunkData.Width, ChunkData.Height, ChunkData.Depth];
                System.Array.Copy(chunk.Data.map, copy, chunk.Data.map.Length);
                initialGeneratedMaps[cx, 0, cz] = copy;
            }
        }
    }

    private void ApplySavedBlockEdits()
    {
        if (activeLoadData == null || activeLoadData.blockEdits == null || chunks == null) return;

        HashSet<ChunkController> dirtyChunks = new HashSet<ChunkController>();

        for (int i = 0; i < activeLoadData.blockEdits.Count; i++)
        {
            BlockEditEntry edit = activeLoadData.blockEdits[i];
            if (edit.chunkX < 0 || edit.chunkX >= worldSizeX ||
                edit.chunkZ < 0 || edit.chunkZ >= worldSizeZ)
                continue;

            if (edit.localX < 0 || edit.localX >= ChunkData.Width ||
                edit.localY < 0 || edit.localY >= ChunkData.Height ||
                edit.localZ < 0 || edit.localZ >= ChunkData.Depth)
                continue;

            ChunkController chunk = chunks[edit.chunkX, 0, edit.chunkZ];
            if (chunk == null || chunk.Data == null) continue;

            chunk.Data.map[edit.localX, edit.localY, edit.localZ] = edit.blockType;
            dirtyChunks.Add(chunk);
        }

        foreach (ChunkController dirty in dirtyChunks)
        {
            dirty.RebuildMesh();
        }
    }

    public void CollectBlockEdits(List<BlockEditEntry> targetList)
    {
        if (targetList == null || chunks == null || initialGeneratedMaps == null) return;
        targetList.Clear();

        for (int cx = 0; cx < worldSizeX; cx++)
        {
            for (int cz = 0; cz < worldSizeZ; cz++)
            {
                ChunkController chunk = chunks[cx, 0, cz];
                BlockType[,,] baseMap = initialGeneratedMaps[cx, 0, cz];
                if (chunk == null || chunk.Data == null || baseMap == null) continue;

                for (int x = 0; x < ChunkData.Width; x++)
                {
                    for (int y = 0; y < ChunkData.Height; y++)
                    {
                        for (int z = 0; z < ChunkData.Depth; z++)
                        {
                            BlockType current = chunk.Data.map[x, y, z];
                            if (current != baseMap[x, y, z])
                            {
                                targetList.Add(new BlockEditEntry
                                {
                                    chunkX = cx,
                                    chunkZ = cz,
                                    localX = x,
                                    localY = y,
                                    localZ = z,
                                    blockType = current
                                });
                            }
                        }
                    }
                }
            }
        }
    }

    public void ApplyLoadedLimens(List<LimenSaveEntry> savedLimens)
    {
        if (savedLimens == null || savedLimens.Count == 0 || centerPrefab == null) return;

        LimenMiner[] existingLimens = FindObjectsByType<LimenMiner>(FindObjectsSortMode.None);
        for (int i = 0; i < existingLimens.Length; i++)
        {
            if (existingLimens[i] != null)
            {
                Destroy(existingLimens[i].gameObject);
            }
        }

        for (int i = 0; i < savedLimens.Count; i++)
        {
            LimenSaveEntry entry = savedLimens[i];
            GameObject spawned = Instantiate(centerPrefab, entry.position, transform.rotation, transform);
            spawned.name = string.IsNullOrEmpty(entry.limenName) ? $"Limen_{i + 1}" : entry.limenName;
            spawned.transform.localScale = Vector3.one;

            Rigidbody rb = spawned.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = entry.position;
                rb.rotation = transform.rotation;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            LimenMiner miner = spawned.GetComponent<LimenMiner>();
            if (miner != null)
            {
                miner.SetHungerNormalized(entry.hungerNormalized);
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

        int totalWorldWidth = worldSizeX * ChunkData.Width;
        int totalWorldDepth = worldSizeZ * ChunkData.Depth;

        Vector3 centerLocal = new Vector3(totalWorldWidth * 0.5f, ChunkData.Height * 0.5f, totalWorldDepth * 0.5f);
        float chunkSpan = Mathf.Min(ChunkData.Width, ChunkData.Depth);
        float minDistance = 2f * chunkSpan;
        float maxDistance = Mathf.Max(minDistance + chunkSpan, Mathf.Min(totalWorldWidth, totalWorldDepth) * 0.42f);

        ChunkController chosenChunk = null;
        Vector3Int chosenCoords = Vector3Int.zero;
        bool foundValidSpot = false;

        for (int attempt = 0; attempt < 300; attempt++)
        {
            float biasedT = Mathf.Pow(Random.value, 1.8f);
            float dist = Mathf.Lerp(minDistance, maxDistance, biasedT);
            float angle = Random.Range(0f, Mathf.PI * 2f);

            int wx = Mathf.RoundToInt(centerLocal.x + Mathf.Cos(angle) * dist);
            int wz = Mathf.RoundToInt(centerLocal.z + Mathf.Sin(angle) * dist);
            int wy = Random.Range(3, ChunkData.Height - 4);

            if (wx < 2 || wx >= totalWorldWidth - 2 || wz < 2 || wz >= totalWorldDepth - 2)
                continue;

            float flatDistFromCenter = Vector2.Distance(
                new Vector2(wx + 0.5f, wz + 0.5f),
                new Vector2(centerLocal.x, centerLocal.z)
            );
            if (flatDistFromCenter < minDistance)
                continue;

            int cX = wx / ChunkData.Width;
            int cZ = wz / ChunkData.Depth;
            int lX = wx % ChunkData.Width;
            int lZ = wz % ChunkData.Depth;

            if (lX < 1 || lX >= ChunkData.Width - 1 || lZ < 1 || lZ >= ChunkData.Depth - 1)
                continue;

            ChunkController candidateChunk = chunks[cX, 0, cZ];
            if (candidateChunk == null || candidateChunk.Data == null) continue;

            BlockType[,,] map = candidateChunk.Data.map;
            if (map[lX, wy, lZ] != BlockType.Air &&
                map[lX + 1, wy, lZ] != BlockType.Air &&
                map[lX - 1, wy, lZ] != BlockType.Air &&
                map[lX, wy + 1, lZ] != BlockType.Air &&
                map[lX, wy - 1, lZ] != BlockType.Air &&
                map[lX, wy, lZ + 1] != BlockType.Air &&
                map[lX, wy, lZ - 1] != BlockType.Air)
            {
                chosenChunk = candidateChunk;
                chosenCoords = new Vector3Int(lX, wy, lZ);
                foundValidSpot = true;
                break;
            }
        }

        if (!foundValidSpot)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            int wx = Mathf.Clamp(
                Mathf.RoundToInt(centerLocal.x + Mathf.Cos(angle) * minDistance),
                2,
                totalWorldWidth - 3
            );
            int wz = Mathf.Clamp(
                Mathf.RoundToInt(centerLocal.z + Mathf.Sin(angle) * minDistance),
                2,
                totalWorldDepth - 3
            );
            int wy = Mathf.Clamp(Mathf.RoundToInt(centerLocal.y), 3, ChunkData.Height - 4);

            int cX = wx / ChunkData.Width;
            int cZ = wz / ChunkData.Depth;
            int lX = Mathf.Clamp(wx % ChunkData.Width, 1, ChunkData.Width - 2);
            int lZ = Mathf.Clamp(wz % ChunkData.Depth, 1, ChunkData.Depth - 2);

            chosenChunk = chunks[cX, 0, cZ];
            chosenCoords = new Vector3Int(lX, wy, lZ);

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
        trophyObj.SetActive(true);

        foreach (Renderer r in trophyObj.GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = true;
        }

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
            case 0:
                x = 1f;
                z = Random.Range(1f, totalDepth - 1f);
                break;
            case 1:
                x = totalWidth - 1f;
                z = Random.Range(1f, totalDepth - 1f);
                break;
            case 2:
                x = Random.Range(1f, totalWidth - 1f);
                z = 1f;
                break;
            default:
                x = Random.Range(1f, totalWidth - 1f);
                z = totalDepth - 1f;
                break;
        }

        return transform.TransformPoint(new Vector3(x, y, z));
    }

    void SpawnCenterChamberTestItems()
    {
        if (!spawnTestItemsInCenterChamber || chunks == null) return;

        int totalWorldWidth = worldSizeX * ChunkData.Width;
        int totalWorldDepth = worldSizeZ * ChunkData.Depth;

        int centerX = totalWorldWidth / 2;
        int centerZ = totalWorldDepth / 2;
        int centerY = ChunkData.Height / 2;

        int halfBound = Mathf.Max(0, Mathf.Max(1, chamberSize) / 2);

        Vector3Int clampedUpgradeOffset = new Vector3Int(
            Mathf.Clamp(testUpgradeOffset.x, -halfBound, halfBound),
            Mathf.Clamp(testUpgradeOffset.y, -halfBound, halfBound),
            Mathf.Clamp(testUpgradeOffset.z, -halfBound, halfBound)
        );

        Vector3Int clampedTrophyOffset = new Vector3Int(
            Mathf.Clamp(testTrophyOffset.x, -halfBound, halfBound),
            Mathf.Clamp(testTrophyOffset.y, -halfBound, halfBound),
            Mathf.Clamp(testTrophyOffset.z, -halfBound, halfBound)
        );

        if (clampedTrophyOffset == clampedUpgradeOffset && halfBound > 0)
        {
            clampedTrophyOffset.x = clampedUpgradeOffset.x < halfBound
                ? clampedUpgradeOffset.x + 1
                : clampedUpgradeOffset.x - 1;
        }

        if (chunkUpgradePrefab != null)
        {
            SpawnSingleTestObject(
                centerX + clampedUpgradeOffset.x,
                centerY + clampedUpgradeOffset.y,
                centerZ + clampedUpgradeOffset.z,
                BlockType.UpgradeNode,
                chunkUpgradePrefab,
                "TestCenterUpgrade",
                isTrophy: false
            );
        }

        if (trophyPrefab != null)
        {
            SpawnSingleTestObject(
                centerX + clampedTrophyOffset.x,
                centerY + clampedTrophyOffset.y,
                centerZ + clampedTrophyOffset.z,
                BlockType.Trophy,
                trophyPrefab,
                "TestCenterTrophy",
                isTrophy: true
            );
        }
    }

    private void SpawnSingleTestObject(
        int wx,
        int wy,
        int wz,
        BlockType blockType,
        GameObject prefab,
        string objectName,
        bool isTrophy)
    {
        if (prefab == null) return;

        int totalWorldWidth = worldSizeX * ChunkData.Width;
        int totalWorldDepth = worldSizeZ * ChunkData.Depth;

        wx = Mathf.Clamp(wx, 0, totalWorldWidth - 1);
        wz = Mathf.Clamp(wz, 0, totalWorldDepth - 1);
        wy = Mathf.Clamp(wy, 1, ChunkData.Height - 2);

        int cX = wx / ChunkData.Width;
        int cZ = wz / ChunkData.Depth;
        int lX = wx % ChunkData.Width;
        int lZ = wz % ChunkData.Depth;

        ChunkController targetChunk = chunks[cX, 0, cZ];
        if (targetChunk == null || targetChunk.Data == null) return;

        targetChunk.Data.map[lX, wy, lZ] = blockType;
        targetChunk.RebuildMesh();

        Vector3 worldCenter = targetChunk.transform.TransformPoint(
            new Vector3(lX + 0.5f, wy + 0.5f, lZ + 0.5f)
        );

        GameObject spawnedObj = Instantiate(prefab, worldCenter, targetChunk.transform.rotation, targetChunk.transform);
        spawnedObj.name = objectName;
        spawnedObj.SetActive(true);

        foreach (Renderer r in spawnedObj.GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = true;
        }

        if (isTrophy)
        {
            TrophyTarget target = spawnedObj.GetComponent<TrophyTarget>();
            if (target == null)
            {
                target = spawnedObj.AddComponent<TrophyTarget>();
            }
            target.Initialize(targetChunk, new Vector3Int(lX, wy, lZ), worldCenter);
        }
        else
        {
            ChunkUpgradeNode node = spawnedObj.GetComponent<ChunkUpgradeNode>();
            if (node == null)
            {
                node = spawnedObj.AddComponent<ChunkUpgradeNode>();
            }
            node.Initialize(targetChunk, new Vector3Int(lX, wy, lZ), worldCenter);
        }
    }

    void SpawnHiddenUpgradePerChunk()
    {
        if (chunkUpgradePrefab == null || chunks == null) return;

        int totalWorldWidth = worldSizeX * ChunkData.Width;
        int totalWorldDepth = worldSizeZ * ChunkData.Depth;
        int centerX = totalWorldWidth / 2;
        int centerZ = totalWorldDepth / 2;
        int centerY = ChunkData.Height / 2;
        int halfHole = Mathf.Max(1, chamberSize) / 2;

        int minX = 1, maxX = ChunkData.Width - 2;
        int minY = 2, maxY = ChunkData.Height - 3;
        int minZ = 1, maxZ = ChunkData.Depth - 2;

        for (int cx = 0; cx < worldSizeX; cx++)
        {
            for (int cz = 0; cz < worldSizeZ; cz++)
            {
                ChunkController chunk = chunks[cx, 0, cz];
                if (chunk == null || chunk.Data == null) continue;

                int upgradeCount = Random.Range(1, 4);
                HashSet<Vector3Int> usedCoords = new HashSet<Vector3Int>();
                bool chunkModified = false;

                for (int u = 0; u < upgradeCount; u++)
                {
                    Vector3Int chosen = Vector3Int.zero;
                    bool foundSpot = false;

                    for (int attempt = 0; attempt < 25; attempt++)
                    {
                        int x = Random.Range(minX, maxX + 1);
                        int y = Random.Range(minY, maxY + 1);
                        int z = Random.Range(minZ, maxZ + 1);

                        // Avoid placing a hidden chunk upgrade inside the center chamber
                        int wx = cx * ChunkData.Width + x;
                        int wz = cz * ChunkData.Depth + z;
                        if (Mathf.Abs(wx - centerX) <= halfHole &&
                            Mathf.Abs(y - centerY) <= halfHole &&
                            Mathf.Abs(wz - centerZ) <= halfHole)
                        {
                            y = Mathf.Clamp(centerY + halfHole + 2, minY, maxY);
                        }

                        Vector3Int candidate = new Vector3Int(x, y, z);
                        if (usedCoords.Contains(candidate)) continue;
                        if (chunk.Data.map[x, y, z] == BlockType.Trophy || chunk.Data.map[x, y, z] == BlockType.UpgradeNode) continue;

                        chosen = candidate;
                        foundSpot = true;
                        break;
                    }

                    if (!foundSpot) continue;

                    usedCoords.Add(chosen);
                    chunk.Data.map[chosen.x, chosen.y, chosen.z] = BlockType.UpgradeNode;
                    chunkModified = true;

                    Vector3 worldCenter = chunk.transform.TransformPoint(
                        new Vector3(chosen.x + 0.5f, chosen.y + 0.5f, chosen.z + 0.5f)
                    );

                    GameObject nodeObj = Instantiate(chunkUpgradePrefab, worldCenter, chunk.transform.rotation, chunk.transform);
                    nodeObj.name = $"HiddenUpgrade_{cx}_{cz}_{u + 1}";
                    nodeObj.SetActive(true);

                    foreach (Renderer r in nodeObj.GetComponentsInChildren<Renderer>(true))
                    {
                        r.enabled = true;
                    }

                    ChunkUpgradeNode node = nodeObj.GetComponent<ChunkUpgradeNode>();
                    if (node == null)
                    {
                        node = nodeObj.AddComponent<ChunkUpgradeNode>();
                    }
                    node.Initialize(chunk, chosen, worldCenter);
                }

                if (chunkModified)
                {
                    chunk.RebuildMesh();
                }
            }
        }
    }

    public bool IsSolidGroundVoxel(int wx, int wy, int wz)
    {
        if (chunks == null) return false;

        int totalWorldWidth = worldSizeX * ChunkData.Width;
        int totalWorldDepth = worldSizeZ * ChunkData.Depth;

        if (wx < 1 || wx >= totalWorldWidth - 1 || wz < 1 || wz >= totalWorldDepth - 1)
            return false;

        if (wy < 1 || wy >= ChunkData.Height - 2)
            return false;

        int cX = wx / ChunkData.Width;
        int cZ = wz / ChunkData.Depth;
        int lX = wx % ChunkData.Width;
        int lZ = wz % ChunkData.Depth;

        ChunkController chunk = chunks[cX, 0, cZ];
        if (chunk == null || chunk.Data == null) return false;

        BlockType block = chunk.Data.map[lX, wy, lZ];
        return block != BlockType.Air && block != BlockType.Trophy && block != BlockType.UpgradeNode;
    }

    public bool TryGetRandomGroundWorldPosition(int maxAttempts, out Vector3 worldPos)
    {
        worldPos = Vector3.zero;
        if (chunks == null) return false;

        int totalWorldWidth = worldSizeX * ChunkData.Width;
        int totalWorldDepth = worldSizeZ * ChunkData.Depth;

        for (int i = 0; i < Mathf.Max(1, maxAttempts); i++)
        {
            int wx = Random.Range(1, totalWorldWidth - 1);
            int wz = Random.Range(1, totalWorldDepth - 1);
            int wy = Random.Range(2, ChunkData.Height - 3);

            if (IsSolidGroundVoxel(wx, wy, wz))
            {
                int cX = wx / ChunkData.Width;
                int cZ = wz / ChunkData.Depth;
                int lX = wx % ChunkData.Width;
                int lZ = wz % ChunkData.Depth;

                ChunkController chunk = chunks[cX, 0, cZ];
                Vector3 localCenter = new Vector3(wx + 0.5f, wy + 0.5f, wz + 0.5f);
                worldPos = chunk != null
                    ? chunk.transform.parent.TransformPoint(localCenter)
                    : transform.TransformPoint(localCenter);
                return true;
            }
        }

        return false;
    }
}