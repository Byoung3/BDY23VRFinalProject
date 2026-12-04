using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class LimenSaveEntry
{
    public string limenName;
    public Vector3 position;
    public float hungerNormalized;
}

[Serializable]
public class BlockEditEntry
{
    public int chunkX;
    public int chunkZ;
    public int localX;
    public int localY;
    public int localZ;
    public BlockType blockType;
}

[Serializable]
public class GameSaveData
{
    public string savedAtIso;

    // World & Seed
    public int worldSizeX;
    public int worldSizeZ;
    public int seed;
    public Vector3 noiseOffset;
    public bool hasExplicitSeed;

    // Player / Resource State
    public int lightOreCount;

    // Upgrade State
    public int miningSpeedLevel;
    public int oreYieldLevel;

    // World State
    public List<BlockEditEntry> blockEdits = new List<BlockEditEntry>();
    public List<LimenSaveEntry> limens = new List<LimenSaveEntry>();
}