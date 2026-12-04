using System.Collections.Generic;
using UnityEngine;

public class ChunkMeshBuilder
{
    private static readonly Vector3[] cubeVertices = new Vector3[] {
        new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(0, 1, 0),
        new Vector3(0, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1)
    };

    private static readonly int[][] faceTriangles = new int[][] {
        new int[] {0, 3, 1, 2}, // Back
        new int[] {5, 6, 4, 7}, // Front
        new int[] {3, 7, 2, 6}, // Top
        new int[] {1, 5, 0, 4}, // Bottom
        new int[] {4, 7, 0, 3}, // Left
        new int[] {1, 2, 5, 6}  // Right
    };

    private static readonly Vector3Int[] faceDirections = new Vector3Int[] {
        new Vector3Int(0, 0, -1), new Vector3Int(0, 0, 1), new Vector3Int(0, 1, 0),
        new Vector3Int(0, -1, 0), new Vector3Int(-1, 0, 0), new Vector3Int(1, 0, 0)
    };

    private const int variantsPerBlock = 2;
    private const int worldSeed = 1337;

    public Mesh GenerateMesh(ChunkData chunk, ChunkController north, ChunkController south, ChunkController east, ChunkController west, Vector3 chunkWorldPos)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();

        // 8 submeshes: 0-1 Stone, 2-3 Dirt, 4-5 StoneyDirt, 6 Bedrock, 7 LightOre
        List<int>[] submeshTriangles = new List<int>[8];
        for (int i = 0; i < 8; i++) submeshTriangles[i] = new List<int>();

        int globalVertexIndex = 0;

        for (int x = 0; x < ChunkData.Width; x++)
        {
            for (int y = 0; y < ChunkData.Height; y++)
            {
                for (int z = 0; z < ChunkData.Depth; z++)
                {
                    BlockType blockType = chunk.map[x, y, z];
                    if (IsOpenSpace(blockType)) continue;

                    Vector3 blockLocalPos = new Vector3(x, y, z);

                    int maxVariants = (blockType == BlockType.Bedrock || blockType == BlockType.LightOre) ? 1 : variantsPerBlock;

                    // Deterministic per-voxel variant based on world position so breaking blocks never shifts variants
                    int variantIndex = GetBlockVariant(chunkWorldPos, x, y, z, maxVariants);
                    int baseSubmeshIndex = GetBaseSubmeshIndex(blockType);
                    int targetSubmesh = baseSubmeshIndex + variantIndex;

                    for (int i = 0; i < 6; i++)
                    {
                        if (CheckFaceVisible(chunk, x, y, z, faceDirections[i], north, south, east, west))
                        {
                            AddFace(vertices, uvs, submeshTriangles[targetSubmesh], blockLocalPos, i, ref globalVertexIndex);
                        }
                    }
                }
            }
        }

        Mesh mesh = new Mesh();
        mesh.vertices = vertices.ToArray();
        mesh.uv = uvs.ToArray();

        mesh.subMeshCount = 8;
        for (int i = 0; i < 8; i++)
        {
            mesh.SetTriangles(submeshTriangles[i].ToArray(), i);
        }

        mesh.RecalculateNormals();
        return mesh;
    }

    private int GetBaseSubmeshIndex(BlockType blockType)
    {
        switch (blockType)
        {
            case BlockType.Stone: return 0;
            case BlockType.Dirt: return 2;
            case BlockType.StoneyDirt: return 4;
            case BlockType.Bedrock: return 6;
            case BlockType.LightOre: return 7;
            default: return 0;
        }
    }

    private int GetBlockVariant(Vector3 chunkWorldPos, int localX, int localY, int localZ, int maxVariants)
    {
        if (maxVariants <= 1) return 0;

        int worldX = Mathf.RoundToInt(chunkWorldPos.x) + localX;
        int worldY = Mathf.RoundToInt(chunkWorldPos.y) + localY;
        int worldZ = Mathf.RoundToInt(chunkWorldPos.z) + localZ;

        unchecked
        {
            int hash = worldSeed;
            hash = hash * 374761393 + worldX * 668265263;
            hash = hash * 374761393 + worldY * 2147483647;
            hash = hash * 374761393 + worldZ * 1274126177;
            hash ^= (hash >> 13);
            hash *= 1274126177;
            hash ^= (hash >> 16);
            return (hash & int.MaxValue) % maxVariants;
        }
    }

    private void AddFace(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, Vector3 blockPos, int faceIndex, ref int vertexIndex)
    {
        vertices.Add(blockPos + cubeVertices[faceTriangles[faceIndex][0]]);
        vertices.Add(blockPos + cubeVertices[faceTriangles[faceIndex][1]]);
        vertices.Add(blockPos + cubeVertices[faceTriangles[faceIndex][2]]);
        vertices.Add(blockPos + cubeVertices[faceTriangles[faceIndex][3]]);

        uvs.Add(new Vector2(0, 0));
        uvs.Add(new Vector2(1, 0));
        uvs.Add(new Vector2(0, 1));
        uvs.Add(new Vector2(1, 1));

        triangles.Add(vertexIndex);
        triangles.Add(vertexIndex + 1);
        triangles.Add(vertexIndex + 2);
        triangles.Add(vertexIndex + 2);
        triangles.Add(vertexIndex + 1);
        triangles.Add(vertexIndex + 3);

        vertexIndex += 4;
    }

    private bool CheckFaceVisible(ChunkData chunk, int x, int y, int z, Vector3Int direction, ChunkController north, ChunkController south, ChunkController east, ChunkController west)
    {
        int nx = x + direction.x;
        int ny = y + direction.y;
        int nz = z + direction.z;

        if (nx >= 0 && nx < ChunkData.Width && ny >= 0 && ny < ChunkData.Height && nz >= 0 && nz < ChunkData.Depth)
        {
            return IsOpenSpace(chunk.map[nx, ny, nz]);
        }

        // Keep outer world side faces when there is no neighboring chunk
        if (nz >= ChunkData.Depth)
            return north == null || IsOpenSpace(north.Data.map[nx, ny, 0]);

        if (nz < 0)
            return south == null || IsOpenSpace(south.Data.map[nx, ny, ChunkData.Depth - 1]);

        if (nx >= ChunkData.Width)
            return east == null || IsOpenSpace(east.Data.map[0, ny, nz]);

        if (nx < 0)
            return west == null || IsOpenSpace(west.Data.map[ChunkData.Width - 1, ny, nz]);

        return true;
    }

    private bool IsOpenSpace(BlockType type)
    {
        return type == BlockType.Air || type == BlockType.Trophy || type == BlockType.UpgradeNode;
    }
}