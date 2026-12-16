using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LightOreGameManager : MonoBehaviour
{
    public static LightOreGameManager Instance { get; private set; }

    [Header("Light Ore Inventory")]
    public int startingLightOre = 0;
    public TMP_Text lightOreText;
    public List<TMP_Text> wristLightOreTexts = new List<TMP_Text>();
    public HandLightOreFeeder handOreFeeder;

    [Header("Trophy Line Affordability Popup")]
    [Tooltip("Required Light Ore to buy a line to the trophy.")]
    [Min(1)] public int trophyLineOreCost = 5;
    [Tooltip("Empty parent GameObjects / popup containers toggled when LightOreCount >= trophyLineOreCost.")]
    public List<GameObject> trophyLineAffordablePopups = new List<GameObject>();
    [Tooltip("All TMP_Text boxes across both hand UI canvases shown when you have enough Light Ore.")]
    public List<TMP_Text> trophyLineAffordableTexts = new List<TMP_Text>();
    public string trophyLineAffordableMessage = "Trophy Line Available!";

    [Header("Wrist Outcome Images (Hidden Until Win/Lose)")]
    public List<Image> wristEndOutcomeImages = new List<Image>();
    public List<Image> wristWinImages = new List<Image>();
    public List<Image> wristLoseImages = new List<Image>();
    public bool tintWristOutcomeImages = true;

    [Header("Canvas Status Banner (Wrists + Front Canvas)")]
    public TMP_Text statusBannerText;
    public List<TMP_Text> extraBannerTexts = new List<TMP_Text>();
    public float bannerDisplayDuration = 2f;
    public string winBannerMessage = "You Win!";
    public string gameOverBannerMessage = "Game Over!";
    public Color winBannerColor = new Color(1f, 0.92f, 0.35f);
    public Color gameOverBannerColor = new Color(1f, 0.3f, 0.3f);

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
    public bool CanAffordTrophyLine => !IsGameEnded && LightOreCount >= Mathf.Max(1, trophyLineOreCost);

    private readonly HashSet<LimenMiner> livingLimens = new HashSet<LimenMiner>();
    private Coroutine statusBannerCoroutine;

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

        SetEndPanelsActive(showWin: false, showGameOver: false);
        SetWristOutcomeImages(showWin: false, showGameOver: false);
        ClearStatusBanner();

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

    public void SetTrophyLineOreCost(int newCost)
    {
        trophyLineOreCost = Mathf.Max(1, newCost);
        UpdateUI();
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
        IsGameOver = false;

        if (VoxelSelectionQueue.Instance != null)
        {
            VoxelSelectionQueue.Instance.ClearAllSelections();
        }

        UpdateTrophyLineAffordabilityUI();
        SetEndPanelsActive(showWin: true, showGameOver: false);
        SetWristOutcomeImages(showWin: true, showGameOver: false);
        ShowStatusBanner(winBannerMessage, winBannerColor);

        if (!string.IsNullOrEmpty(winSceneName))
        {
            StartCoroutine(LoadSceneRoutine(ResolveSceneName(winSceneName)));
        }

        Debug.Log("Trophy mined! You win!");
    }

    private void TriggerGameOver()
    {
        if (IsGameEnded) return;

        IsGameOver = true;
        HasWon = false;

        if (VoxelSelectionQueue.Instance != null)
        {
            VoxelSelectionQueue.Instance.ClearAllSelections();
        }

        UpdateTrophyLineAffordabilityUI();
        SetEndPanelsActive(showWin: false, showGameOver: true);
        SetWristOutcomeImages(showWin: false, showGameOver: true);
        ShowStatusBanner(gameOverBannerMessage, gameOverBannerColor);

        if (!string.IsNullOrEmpty(endingSceneName))
        {
            StartCoroutine(LoadSceneRoutine(ResolveSceneName(endingSceneName)));
        }

        Debug.Log("All Limens have died. Game Over!");
    }

    private void SetEndPanelsActive(bool showWin, bool showGameOver)
    {
        if (winPanel != null)
        {
            winPanel.SetActive(showWin);
        }

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(showGameOver);
        }
    }

    private void SetWristOutcomeImages(bool showWin, bool showGameOver)
    {
        bool anyOutcome = showWin || showGameOver;
        Color outcomeColor = showWin ? winBannerColor : gameOverBannerColor;

        SetImageListState(wristEndOutcomeImages, anyOutcome, tintWristOutcomeImages, outcomeColor);
        SetImageListState(wristWinImages, showWin, false, Color.white);
        SetImageListState(wristLoseImages, showGameOver, false, Color.white);
    }

    private void SetImageListState(List<Image> images, bool active, bool applyTint, Color tintColor)
    {
        if (images == null) return;

        for (int i = 0; i < images.Count; i++)
        {
            Image img = images[i];
            if (img == null) continue;

            if (active && applyTint)
            {
                img.color = tintColor;
            }

            img.gameObject.SetActive(active);
        }
    }

    private void ShowStatusBanner(string message, Color color)
    {
        if (!HasAnyBannerText()) return;

        if (statusBannerCoroutine != null)
        {
            StopCoroutine(statusBannerCoroutine);
        }

        statusBannerCoroutine = StartCoroutine(StatusBannerRoutine(message, color));
    }

    private IEnumerator StatusBannerRoutine(string message, Color color)
    {
        SetBannerState(true, message, color);

        if (bannerDisplayDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(bannerDisplayDuration);
        }

        ClearStatusBanner();
        statusBannerCoroutine = null;
    }

    private void ClearStatusBanner()
    {
        SetBannerState(false, string.Empty, Color.white);
    }

    private bool HasAnyBannerText()
    {
        if (statusBannerText != null) return true;
        for (int i = 0; i < extraBannerTexts.Count; i++)
        {
            if (extraBannerTexts[i] != null) return true;
        }
        return false;
    }

    private void SetBannerState(bool active, string message, Color color)
    {
        if (statusBannerText != null)
        {
            statusBannerText.text = message;
            statusBannerText.color = color;
            statusBannerText.gameObject.SetActive(active);
        }

        for (int i = 0; i < extraBannerTexts.Count; i++)
        {
            TMP_Text label = extraBannerTexts[i];
            if (label == null) continue;
            label.text = message;
            label.color = color;
            label.gameObject.SetActive(active);
        }
    }

    private string ResolveSceneName(string rawSceneName)
    {
        if (string.IsNullOrWhiteSpace(rawSceneName)) return string.Empty;
        return rawSceneName.EndsWith(".unity")
            ? rawSceneName.Substring(0, rawSceneName.Length - 6)
            : rawSceneName;
    }

    private IEnumerator LoadSceneRoutine(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) yield break;

        if (sceneLoadDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(sceneLoadDelay);
        }

        SceneManager.LoadScene(sceneName);
    }

    private void UpdateUI()
    {
        string formatted = $"Light Ore: {LightOreCount}";

        if (lightOreText != null)
        {
            lightOreText.text = formatted;
        }

        for (int i = 0; i < wristLightOreTexts.Count; i++)
        {
            if (wristLightOreTexts[i] != null)
            {
                wristLightOreTexts[i].text = formatted;
            }
        }

        UpdateTrophyLineAffordabilityUI();
    }

    private void UpdateTrophyLineAffordabilityUI()
    {
        int requiredOre = Mathf.Max(1, trophyLineOreCost);
        bool showPopup = CanAffordTrophyLine;

        for (int i = 0; i < trophyLineAffordablePopups.Count; i++)
        {
            GameObject popupObj = trophyLineAffordablePopups[i];
            if (popupObj != null && popupObj.activeSelf != showPopup)
            {
                popupObj.SetActive(showPopup);
            }
        }

        string formattedMessage = trophyLineAffordableMessage.Replace("{cost}", requiredOre.ToString());

        for (int i = 0; i < trophyLineAffordableTexts.Count; i++)
        {
            TMP_Text label = trophyLineAffordableTexts[i];
            if (label == null) continue;

            if (showPopup)
            {
                label.text = formattedMessage;
            }

            if (label.gameObject.activeSelf != showPopup)
            {
                label.gameObject.SetActive(showPopup);
            }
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

    public void SetLightOreCount(int newAmount)
    {
        LightOreCount = Mathf.Max(0, newAmount);
        UpdateUI();
        SyncHandOreVisual();
    }
}