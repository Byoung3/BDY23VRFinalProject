using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GhostSpawner : MonoBehaviour
{
    [Header("References")]
    public GameObject ghostPrefab;
    public WorldGenerator worldGenerator;

    [Header("Spawn Timing & Wave Size")]
    public float initialDelay = 15f;
    public float minSpawnInterval = 14f;
    public float maxSpawnInterval = 28f;
    [Min(1)] public int minGhostsPerWave = 1;
    [Min(1)] public int maxGhostsPerWave = 3;
    [Min(1)] public int maxActiveGhosts = 8;

    [Header("Spawn Placement")]
    public float verticalSpread = 10f;
    public float groupScatterRadius = 2.5f;

    private readonly List<GhostEnemy> activeGhosts = new List<GhostEnemy>();

    void Start()
    {
        if (worldGenerator == null)
        {
            worldGenerator = WorldGenerator.Instance;
        }

        if (ghostPrefab != null && worldGenerator != null)
        {
            StartCoroutine(SpawnLoop());
        }
    }

    private IEnumerator SpawnLoop()
    {
        if (initialDelay > 0f)
        {
            yield return new WaitForSeconds(initialDelay);
        }

        while (true)
        {
            if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded)
            {
                yield break;
            }

            CleanupDestroyedGhosts();

            int availableSlots = maxActiveGhosts - activeGhosts.Count;
            if (availableSlots > 0)
            {
                int countToSpawn = Mathf.Min(
                    availableSlots,
                    Random.Range(minGhostsPerWave, maxGhostsPerWave + 1)
                );

                for (int i = 0; i < countToSpawn; i++)
                {
                    SpawnSingleGhost();
                }
            }

            float waitTime = Random.Range(minSpawnInterval, maxSpawnInterval);
            yield return new WaitForSeconds(waitTime);
        }
    }

    private void SpawnSingleGhost()
    {
        Vector3 baseEdgePos = worldGenerator.GetRandomEdgeWorldPosition(verticalSpread);
        Vector3 scatter = Random.insideUnitSphere * groupScatterRadius;
        Vector3 spawnPos = baseEdgePos + scatter;

        GameObject ghostObj = Instantiate(ghostPrefab, spawnPos, Quaternion.identity);
        GhostEnemy ghost = ghostObj.GetComponent<GhostEnemy>();
        if (ghost != null)
        {
            activeGhosts.Add(ghost);
        }
    }

    private void CleanupDestroyedGhosts()
    {
        for (int i = activeGhosts.Count - 1; i >= 0; i--)
        {
            if (activeGhosts[i] == null)
            {
                activeGhosts.RemoveAt(i);
            }
        }
    }
}