using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LightOreGameManager : MonoBehaviour
{
    public static LightOreGameManager Instance { get; private set; }

    [Header("Light Ore Inventory")]
    public int startingLightOre = 0;
    public TMP_Text lightOreText;
    public HandLightOreFeeder handOreFeeder;

    [Header("Game Over & Ending Scene")]
    public GameObject gameOverPanel;
    public string endingSceneName = "YouLose.unity";
    public float sceneLoadDelay = 2f;

    [Header("Win & Victory Scene")]
    public GameObject winPanel;
    public string winSceneName = "YouWin.unity";

    public int LightOreCount { get; private set; }
    public bool IsGameOver { get; private set; }
    public bool HasWon { get; private set; }
    public bool IsGameEnded => IsGameOver || HasWon;

    private readonly HashSet<LimenMiner> livingLimens = new HashSet<LimenMiner>();

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        LightOreCount = startingLightOre;
        IsGameOver = false;
        HasWon = false;

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }

        if (winPanel != null)
        {
            winPanel.SetActive(false);
        }

        if (handOreFeeder == null)
        {
            handOreFeeder = FindFirstObjectByType<HandLightOreFeeder>();
        }

        UpdateUI();
        SyncHandOreVisual();
    }

    public void RegisterLimen(LimenMiner limen)
    {
        if (limen != null && !limen.IsDead)
        {
            livingLimens.Add(limen);
        }
    }

    public void NotifyLimenDied(LimenMiner limen)
    {
        livingLimens.Remove(limen);

        if (livingLimens.Count == 0 && !IsGameEnded)
        {
            TriggerGameOver();
        }
    }

    public void AddLightOre(int amount = 1)
    {
        if (amount <= 0) return;
        LightOreCount += amount;
        UpdateUI();
        SyncHandOreVisual();
    }

    public bool HasLightOre(int amount = 1)
    {
        return LightOreCount >= amount;
    }

    public bool TryConsumeLightOre(int amount = 1)
    {
        if (LightOreCount < amount) return false;
        LightOreCount -= amount;
        UpdateUI();
        SyncHandOreVisual();
        return true;
    }

    private void SyncHandOreVisual()
    {
        if (handOreFeeder == null)
        {
            handOreFeeder = FindFirstObjectByType<HandLightOreFeeder>();
        }

        if (handOreFeeder != null)
        {
            handOreFeeder.SyncOreVisualWithInventory(LightOreCount);
        }
    }

    public void TriggerWin()
    {
        if (IsGameEnded) return;

        HasWon = true;

        if (VoxelSelectionQueue.Instance != null)
        {
            VoxelSelectionQueue.Instance.ClearAllSelections();
        }

        if (winPanel != null)
        {
            winPanel.SetActive(true);
        }

        if (!string.IsNullOrEmpty(winSceneName))
        {
            StartCoroutine(LoadSceneRoutine(winSceneName));
        }

        Debug.Log("Trophy mined! You win!");
    }

    private void TriggerGameOver()
    {
        IsGameOver = true;

        if (VoxelSelectionQueue.Instance != null)
        {
            VoxelSelectionQueue.Instance.ClearAllSelections();
        }

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
        }

        if (!string.IsNullOrEmpty(endingSceneName))
        {
            StartCoroutine(LoadSceneRoutine(endingSceneName));
        }

        Debug.Log("All Limens have died. Game Over!");
    }

    private IEnumerator LoadSceneRoutine(string sceneName)
    {
        if (sceneLoadDelay > 0f)
        {
            yield return new WaitForSeconds(sceneLoadDelay);
        }

        SceneManager.LoadScene(sceneName);
    }

    private void UpdateUI()
    {
        if (lightOreText != null)
        {
            lightOreText.text = $"Light Ore: {LightOreCount}";
        }
    }

    public LimenMiner GetClosestLivingLimen(Vector3 fromPosition)
    {
        LimenMiner closest = null;
        float bestDistSqr = Mathf.Infinity;

        foreach (LimenMiner limen in livingLimens)
        {
            if (limen == null || limen.IsDead) continue;

            float distSqr = (limen.transform.position - fromPosition).sqrMagnitude;
            if (distSqr < bestDistSqr)
            {
                bestDistSqr = distSqr;
                closest = limen;
            }
        }

        return closest;
    }
    public void BoostAllLivingLimensLight(float amount = 30f)
    {
        if (amount <= 0f) return;

        foreach (LimenMiner limen in livingLimens)
        {
            if (limen != null && !limen.IsDead)
            {
                limen.BoostMaxAndCurrentLight(amount);
            }
        }
    }
}