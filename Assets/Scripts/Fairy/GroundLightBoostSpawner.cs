using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GroundLightBoostSpawner : MonoBehaviour
{
    [Header("Pickup Prefab & World")]
    public GameObject boostPickupPrefab;
    public WorldGenerator worldGenerator;

    [Header("Spawn Timing & Cap")]
    public int maxActivePickups = 2;
    public float minSpawnDelay = 8f;
    public float maxSpawnDelay = 20f;
    public int groundSampleAttempts = 30;

    private readonly List<GroundLightBoostPickup> activePickups = new List<GroundLightBoostPickup>();

    void Start()
    {
        if (worldGenerator == null)
        {
            worldGenerator = WorldGenerator.Instance;
        }

        if (boostPickupPrefab != null)
        {
            StartCoroutine(RandomSpawnRoutine());
        }
    }

    private IEnumerator RandomSpawnRoutine()
    {
        while (true)
        {
            float waitTime = Mathf.Max(0.2f, Random.Range(minSpawnDelay, maxSpawnDelay));
            yield return new WaitForSeconds(waitTime);

            if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded)
            {
                yield break;
            }

            CleanupDestroyedPickups();

            int cap = Mathf.Clamp(maxActivePickups, 1, 2);
            if (activePickups.Count < cap)
            {
                SpawnOnePickup();
            }
        }
    }

    private void SpawnOnePickup()
    {
        WorldGenerator gen = worldGenerator != null ? worldGenerator : WorldGenerator.Instance;
        Vector3 spawnPos;

        if (gen != null && gen.TryGetRandomGroundWorldPosition(groundSampleAttempts, out Vector3 groundPos))
        {
            spawnPos = groundPos;
        }
        else
        {
            spawnPos = transform.position;
        }

        GameObject obj = Instantiate(boostPickupPrefab, spawnPos, Quaternion.identity);
        GroundLightBoostPickup pickup = obj.GetComponent<GroundLightBoostPickup>();
        if (pickup == null)
        {
            pickup = obj.AddComponent<GroundLightBoostPickup>();
        }

        activePickups.Add(pickup);
    }

    private void CleanupDestroyedPickups()
    {
        for (int i = activePickups.Count - 1; i >= 0; i--)
        {
            if (activePickups[i] == null)
            {
                activePickups.RemoveAt(i);
            }
        }
    }
}