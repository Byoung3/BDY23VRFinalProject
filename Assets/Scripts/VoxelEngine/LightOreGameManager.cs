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

    [Header("Game Over & Ending Scene")]
    public GameObject gameOverPanel;
    public string endingSceneName = "EndingScene";
    public float sceneLoadDelay = 2f;

    public int LightOreCount { get; private set; }
    public bool IsGameOver { get; private set; }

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

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }

        UpdateUI();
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

        if (livingLimens.Count == 0 && !IsGameOver)
        {
            TriggerGameOver();
        }
    }

    public void AddLightOre(int amount = 1)
    {
        if (amount <= 0) return;
        LightOreCount += amount;
        UpdateUI();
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
        return true;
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
            StartCoroutine(LoadEndingSceneRoutine());
        }
    }

    private IEnumerator LoadEndingSceneRoutine()
    {
        if (sceneLoadDelay > 0f)
        {
            yield return new WaitForSeconds(sceneLoadDelay);
        }

        SceneManager.LoadScene(endingSceneName);
    }

    private void UpdateUI()
    {
        if (lightOreText != null)
        {
            lightOreText.text = $"Light Ore: {LightOreCount}";
        }
    }
}