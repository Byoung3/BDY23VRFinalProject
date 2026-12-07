using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager Instance { get; private set; }

    [Header("Upgrade Progression (1 - 5 Max Each)")]
    [Range(0, 5)] public int miningSpeedLevel = 0;
    [Range(0, 5)] public int oreYieldLevel = 0;
    public int maxUpgradeLevel = 5;
    public float miningSpeedBonusPerLevel = 0.15f;
    public int extraOrePerLevel = 1;
    [Min(0)] public int maxedUpgradeOreBonus = 30;

    [Header("Movement Speed Scaling")]
    public float baseMovementSpeed = 3.6f;
    public float movementSpeedBonusPerLevel = 0.1f;

    [Header("Upgrade UI")]
    public TMP_Text miningSpeedUpgradeText;
    public TMP_Text oreYieldUpgradeText;

    [Header("Wrist UI (Assign Left & Right Wrist TMP_Text)")]
    public List<TMP_Text> wristMiningLevelTexts = new List<TMP_Text>();
    public List<TMP_Text> wristMiningSpeedLevelTexts = new List<TMP_Text>();
    public List<TMP_Text> wristMoveSpeedLevelTexts = new List<TMP_Text>();

    [Header("Ghost Spawner & Scaling")]
    public GameObject ghostPrefab;
    public WorldGenerator worldGenerator;
    public int baseGhostCount = 1;
    public int ghostsAddedPerUpgrade = 1;
    public int maxActiveGhosts = 12;

    [Header("Wave Settings")]
    public float initialWaveDelay = 15f;
    public float minWaveInterval = 14f;
    public float maxWaveInterval = 28f;
    [Min(1)] public int minGhostsPerWave = 1;
    [Min(1)] public int maxGhostsPerWave = 3;
    public int extraGhostsPerWavePerUpgrade = 1;

    [Header("Spawn Placement & Speed")]
    public float verticalSpread = 10f;
    public float groupScatterRadius = 2.5f;
    public float ghostSpeedMultiplierPerLevel = 0.1f;

    private readonly List<GhostEnemy> activeGhosts = new List<GhostEnemy>();
    private float waveTimer;
    private float nextWaveDelay;
    private bool initialDelayCompleted = false;

    public int TotalUpgradeLevel => miningSpeedLevel + oreYieldLevel;
    public int OreMiningLevel => 1 + oreYieldLevel;
    public int MiningSpeedDisplayLevel => 1 + miningSpeedLevel;
    public int MoveSpeedDisplayLevel => 1 + TotalUpgradeLevel;
    public int LightOreYieldPerMine => 1 + (oreYieldLevel * extraOrePerLevel);
    public float CurrentMiningSpeedMultiplier => 1f + (miningSpeedLevel * miningSpeedBonusPerLevel);
    public float CurrentMovementSpeed => baseMovementSpeed * (1f + (TotalUpgradeLevel * movementSpeedBonusPerLevel));
    public float CurrentGhostSpeedMultiplier => 1f + (TotalUpgradeLevel * ghostSpeedMultiplierPerLevel);

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        ClampUpgradeLevels();
        RefreshUI();
    }

    void Start()
    {
        if (worldGenerator == null)
        {
            worldGenerator = WorldGenerator.Instance;
        }

        nextWaveDelay = Mathf.Max(0.1f, Random.Range(minWaveInterval, maxWaveInterval));
        SpawnGhostsUpToTarget(baseGhostCount);
        ApplyGhostScaling();
    }

    void Update()
    {
        if (PauseSaveLoadManager.Instance != null && PauseSaveLoadManager.Instance.IsPaused) return;
        if (ghostPrefab == null) return;
        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded) return;

        CleanupNullGhosts();

        waveTimer += Time.deltaTime;

        if (!initialDelayCompleted)
        {
            if (waveTimer < initialWaveDelay) return;
            initialDelayCompleted = true;
            waveTimer = 0f;
            SpawnWave();
            nextWaveDelay = Mathf.Max(0.1f, Random.Range(minWaveInterval, maxWaveInterval));
            return;
        }

        if (waveTimer >= nextWaveDelay)
        {
            waveTimer = 0f;
            SpawnWave();
            nextWaveDelay = Mathf.Max(0.1f, Random.Range(minWaveInterval, maxWaveInterval));
        }
    }

    private void ClampUpgradeLevels()
    {
        int cap = Mathf.Max(1, maxUpgradeLevel);
        miningSpeedLevel = Mathf.Clamp(miningSpeedLevel, 0, cap);
        oreYieldLevel = Mathf.Clamp(oreYieldLevel, 0, cap);
    }

    public void GrantRandomUpgrade()
    {
        int cap = Mathf.Max(1, maxUpgradeLevel);
        ClampUpgradeLevels();

        bool canUpgradeSpeed = miningSpeedLevel < cap;
        bool canUpgradeOre = oreYieldLevel < cap;

        // If all upgrade categories are maxed, grant bonus Light Ore and update the UI
        if (!canUpgradeSpeed && !canUpgradeOre)
        {
            if (maxedUpgradeOreBonus > 0 && LightOreGameManager.Instance != null)
            {
                LightOreGameManager.Instance.AddLightOre(maxedUpgradeOreBonus);
            }

            AudioManager.Instance?.PlayUpgrade();
            RefreshUI();
            return;
        }

        bool chooseSpeed;
        if (canUpgradeSpeed && canUpgradeOre)
        {
            // 50 / 50 chance between Mining Speed and Light Ore Yield when both have room
            chooseSpeed = Random.value < 0.5f;
        }
        else
        {
            // Automatically upgrade whichever category is not yet maxed
            chooseSpeed = canUpgradeSpeed;
        }

        if (chooseSpeed)
        {
            miningSpeedLevel++;
        }
        else
        {
            oreYieldLevel++;
        }

        AudioManager.Instance?.PlayUpgrade();
        RefreshUI();

        int targetGhostCount = Mathf.Min(maxActiveGhosts, baseGhostCount + (TotalUpgradeLevel * ghostsAddedPerUpgrade));
        SpawnGhostsUpToTarget(targetGhostCount);
        ApplyGhostScaling();
    }

    private void SpawnWave()
    {
        CleanupNullGhosts();

        int availableSlots = maxActiveGhosts - activeGhosts.Count;
        if (availableSlots <= 0) return;

        int waveBonus = TotalUpgradeLevel * extraGhostsPerWavePerUpgrade;
        int waveMin = minGhostsPerWave + waveBonus;
        int waveMax = Mathf.Max(waveMin, maxGhostsPerWave + waveBonus);
        int countToSpawn = Mathf.Min(availableSlots, Random.Range(waveMin, waveMax + 1));

        if (countToSpawn <= 0) return;

        WorldGenerator generator = worldGenerator != null ? worldGenerator : WorldGenerator.Instance;
        Vector3 waveOrigin = generator != null
            ? generator.GetRandomEdgeWorldPosition(verticalSpread)
            : transform.position;

        for (int i = 0; i < countToSpawn; i++)
        {
            SpawnSingleGhost(waveOrigin);
        }

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayGhostSpawnAt(waveOrigin);
        }

        ApplyGhostScaling();
    }

    private void SpawnGhostsUpToTarget(int targetCount)
    {
        if (ghostPrefab == null) return;

        CleanupNullGhosts();

        int clampedTarget = Mathf.Min(targetCount, maxActiveGhosts);
        while (activeGhosts.Count < clampedTarget)
        {
            WorldGenerator generator = worldGenerator != null ? worldGenerator : WorldGenerator.Instance;
            Vector3 spawnCenter = generator != null
                ? generator.GetRandomEdgeWorldPosition(verticalSpread)
                : transform.position;
            SpawnSingleGhost(spawnCenter);
        }
    }

    private void SpawnSingleGhost(Vector3 centerPos)
    {
        if (ghostPrefab == null || activeGhosts.Count >= maxActiveGhosts) return;

        Vector3 scatter = Random.insideUnitSphere * groupScatterRadius;
        Vector3 spawnPos = centerPos + scatter;

        GameObject ghostObj = Instantiate(ghostPrefab, spawnPos, Quaternion.identity);
        GhostEnemy ghost = ghostObj.GetComponent<GhostEnemy>();
        if (ghost != null)
        {
            ghost.SetSpeedMultiplier(CurrentGhostSpeedMultiplier);
            activeGhosts.Add(ghost);
        }
    }

    private void ApplyGhostScaling()
    {
        float speedMult = CurrentGhostSpeedMultiplier;
        for (int i = 0; i < activeGhosts.Count; i++)
        {
            if (activeGhosts[i] == null) continue;
            activeGhosts[i].SetSpeedMultiplier(speedMult);
        }
    }

    private void CleanupNullGhosts()
    {
        for (int i = activeGhosts.Count - 1; i >= 0; i--)
        {
            if (activeGhosts[i] == null)
            {
                activeGhosts.RemoveAt(i);
            }
        }
    }

    private string FormatUpgradeLabel(string prefix, int level, int cap)
    {
        if (level <= 0)
        {
            return $"{prefix}: 0/{cap}";
        }

        if (level >= cap)
        {
            return $"{prefix}: Max ({cap})";
        }

        return $"{prefix}: {level}/{cap}";
    }

    private void RefreshUI()
    {
        int cap = Mathf.Max(1, maxUpgradeLevel);

        if (miningSpeedUpgradeText != null)
        {
            miningSpeedUpgradeText.text = FormatUpgradeLabel("Mine Speed", miningSpeedLevel, cap);
        }

        if (oreYieldUpgradeText != null)
        {
            oreYieldUpgradeText.text = FormatUpgradeLabel("Ore Yield", oreYieldLevel, cap);
        }

        SetAllTexts(wristMiningLevelTexts, $"Ore Mining Lvl: {OreMiningLevel}");
        SetAllTexts(wristMiningSpeedLevelTexts, $"Mining Speed Lvl: {MiningSpeedDisplayLevel}");
        SetAllTexts(wristMoveSpeedLevelTexts, $"Move Speed Lvl: {MoveSpeedDisplayLevel}");
    }

    private void SetAllTexts(List<TMP_Text> targets, string value)
    {
        if (targets == null) return;
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] != null)
            {
                targets[i].text = value;
            }
        }
    }

    public float GetAdjustedMiningDuration(float baseDuration)
    {
        if (baseDuration <= 0f) return baseDuration;
        float multiplier = Mathf.Max(0.1f, CurrentMiningSpeedMultiplier);
        return baseDuration / multiplier;
    }

    public void ApplyLoadedUpgrades(int speedLvl, int yieldLvl)
    {
        miningSpeedLevel = speedLvl;
        oreYieldLevel = yieldLvl;
        ClampUpgradeLevels();
        RefreshUI();
        ApplyGhostScaling();
    }
}