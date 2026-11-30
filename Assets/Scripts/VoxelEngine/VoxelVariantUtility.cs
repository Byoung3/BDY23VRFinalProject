using UnityEngine;

public static class VoxelVariantUtility
{
    public static int GetDeterministicVariant(int worldX, int worldY, int worldZ, int variantCount, int worldSeed = 0)
    {
        if (variantCount <= 1) return 0;

        unchecked
        {
            int hash = worldSeed;
            hash = hash * 374761393 + worldX * 668265263;
            hash = hash * 374761393 + worldY * 2147483647;
            hash = hash * 374761393 + worldZ * 1274126177;
            hash ^= (hash >> 13);
            hash *= 1274126177;
            hash ^= (hash >> 16);
            return (hash & int.MaxValue) % variantCount;
        }
    }
}