using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;

[Serializable]
public struct SaveSlotSummary
{
    public int slotIndex;
    public string fileName;
    public bool exists;
    public string savedAtIso;
    public int worldSizeX;
    public int worldSizeZ;
    public int lightOreCount;
    public int livingLimenCount;
}

public class PauseSaveLoadManager : MonoBehaviour
{
    public enum ControllerPauseButton
    {
        MenuButton,
        SecondaryButton
    }

    public static PauseSaveLoadManager Instance { get; private set; }
    public static GameSaveData PendingLoadData { get; set; }
    public static int ActiveSlotIndex { get; set; } = 1;
    public static bool ForceNewWorldOnNextLoad { get; set; } = false;

    [Header("Controller Pause Input")]
    public bool enableControllerPause = true;
    [Tooltip("Optional Input Action reference/binding chosen in the Inspector. If assigned, this is used instead of the enum fallback.")]
    public InputActionProperty pauseAction;
    public ControllerPauseButton controllerPauseButton = ControllerPauseButton.MenuButton;
    [Tooltip("Prevents accidental double-toggles across frames.")]
    public float controllerInputCooldown = 0.25f;

    [Header("Pause UI & Banners")]
    public GameObject pausePanel;
    public List<TMP_Text> pauseBannerTexts = new List<TMP_Text>();
    public string pausedBannerMessage = "Paused";

    [Header("Save Slot Settings")]
    [Min(1)] public int maxSaveSlots = 3;
    public string saveFilePrefix = "save_slot_";
    public string saveFileExtension = ".json";

    [Header("Scene Names")]
    public string gameplaySceneName = "Gameplay";
    public string menuSceneName = "MainMenu";
    public bool reloadGameplaySceneOnLoad = true;

    public bool IsPaused { get; private set; }

    private bool wasPausePressedLastFrame = false;
    private string lastPauseFallbackReason = string.Empty;
    private float pauseCooldownTimer = 0f;

    public string GetSlotFilePath(int slotIndex)
    {
        int clampedSlot = Mathf.Max(1, slotIndex);
        return Path.Combine(Application.persistentDataPath, $"{saveFilePrefix}{clampedSlot}{saveFileExtension}");
    }

    public string SaveFilePath => GetSlotFilePath(ActiveSlotIndex);

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        SetPauseUIActive(false);
    }

    void OnEnable()
    {
        if (pauseAction.action != null)
        {
            pauseAction.action.Enable();
        }
    }

    void OnDisable()
    {
        if (pauseAction.action != null)
        {
            pauseAction.action.Disable();
        }
    }

    void OnDestroy()
    {
        if (Instance == this && Time.timeScale == 0f)
        {
            Time.timeScale = 1f;
        }
    }

    void Update()
    {
        if (pauseCooldownTimer > 0f)
        {
            pauseCooldownTimer = Mathf.Max(0f, pauseCooldownTimer - Time.unscaledDeltaTime);
        }

        if (!enableControllerPause)
        {
            wasPausePressedLastFrame = false;
            return;
        }

        bool isPressedNow = IsControllerPauseButtonPressed();
        if (isPressedNow && !wasPausePressedLastFrame && pauseCooldownTimer <= 0f)
        {
            pauseCooldownTimer = controllerInputCooldown;
            TogglePause();
        }

        wasPausePressedLastFrame = isPressedNow;
    }

    private bool IsControllerPauseButtonPressed()
    {
        InputAction action = pauseAction.action;
        if (action == null)
        {
            LogFallbackReasonOnce("pauseAction.action is null; falling back to XRController search.");
            return CheckFallbackControllerPauseButton();
        }

        if (!action.enabled)
        {
            string mapStatus = action.actionMap != null
                ? $"actionMap '{action.actionMap.name}' enabled={action.actionMap.enabled}"
                : "actionMap is null";
            LogFallbackReasonOnce($"pauseAction '{action.name}' is disabled ({mapStatus}); falling back to XRController search.");
            return CheckFallbackControllerPauseButton();
        }

        lastPauseFallbackReason = string.Empty;
        return action.IsPressed();
    }

    private bool CheckFallbackControllerPauseButton()
    {
        var devices = InputSystem.devices;
        for (int i = 0; i < devices.Count; i++)
        {
            InputDevice device = devices[i];
            if (device == null || !device.enabled || !device.added)
                continue;

            if (device is XRController)
            {
                ButtonControl targetControl = FindPauseControl(device, controllerPauseButton);
                if (targetControl != null && targetControl.isPressed)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void LogFallbackReasonOnce(string reason)
    {
        if (lastPauseFallbackReason == reason) return;
        lastPauseFallbackReason = reason;
        Debug.LogWarning($"[PauseSaveLoadManager] {reason}", this);
    }

    private ButtonControl FindPauseControl(InputDevice device, ControllerPauseButton buttonType)
    {
        string[] candidateNames = buttonType == ControllerPauseButton.SecondaryButton
            ? new[] { "secondaryButton", "secondary", "bButton", "yButton" }
            : new[] { "menu", "menuButton", "start", "startButton" };

        for (int i = 0; i < candidateNames.Length; i++)
        {
            if (device[candidateNames[i]] is ButtonControl namedButton)
            {
                return namedButton;
            }
        }

        InternedString targetUsage = buttonType == ControllerPauseButton.SecondaryButton
            ? new InternedString("SecondaryButton")
            : new InternedString("Menu");

        foreach (InputControl control in device.allControls)
        {
            if (control is ButtonControl buttonControl && control.usages.Contains(targetUsage))
            {
                return buttonControl;
            }
        }

        return null;
    }

    public bool HasSaveFile(int slotIndex = -1)
    {
        int targetSlot = slotIndex > 0 ? slotIndex : ActiveSlotIndex;
        return File.Exists(GetSlotFilePath(targetSlot));
    }

    public void SelectActiveSlot(int slotIndex)
    {
        ActiveSlotIndex = Mathf.Max(1, slotIndex);
    }

    public void TogglePause()
    {
        if (IsPaused)
            ResumeGame();
        else
            PauseGame();
    }

    public void PauseGame()
    {
        if (IsPaused) return;
        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded) return;

        IsPaused = true;
        Time.timeScale = 0f;
        SetPauseUIActive(true);
    }

    public void ResumeGame()
    {
        if (!IsPaused) return;

        IsPaused = false;
        Time.timeScale = 1f;
        SetPauseUIActive(false);
    }

    private void SetPauseUIActive(bool active)
    {
        if (pausePanel != null)
        {
            pausePanel.SetActive(active);
        }

        for (int i = 0; i < pauseBannerTexts.Count; i++)
        {
            TMP_Text label = pauseBannerTexts[i];
            if (label == null) continue;

            label.text = active ? pausedBannerMessage : string.Empty;
            label.gameObject.SetActive(active);
        }
    }

    public void SaveGame(int slotIndex = -1)
    {
        int targetSlot = slotIndex > 0 ? slotIndex : ActiveSlotIndex;
        ActiveSlotIndex = targetSlot;

        GameSaveData data = new GameSaveData
        {
            savedAtIso = DateTime.UtcNow.ToString("o")
        };

        if (WorldGenerator.Instance != null)
        {
            data.worldSizeX = WorldGenerator.Instance.worldSizeX;
            data.worldSizeZ = WorldGenerator.Instance.worldSizeZ;
            data.seed = WorldGenerator.Instance.ActiveSeed;
            data.noiseOffset = WorldGenerator.Instance.NoiseOffset;
            data.hasExplicitSeed = true;
            WorldGenerator.Instance.CollectBlockEdits(data.blockEdits);
        }
        else
        {
            data.worldSizeX = WorldSizeSelection.SelectedSizeX;
            data.worldSizeZ = WorldSizeSelection.SelectedSizeZ;
        }

        if (LightOreGameManager.Instance != null)
        {
            data.lightOreCount = LightOreGameManager.Instance.LightOreCount;
        }

        if (UpgradeManager.Instance != null)
        {
            data.miningSpeedLevel = UpgradeManager.Instance.miningSpeedLevel;
            data.oreYieldLevel = UpgradeManager.Instance.oreYieldLevel;
        }

        LimenMiner[] limens = FindObjectsByType<LimenMiner>(FindObjectsSortMode.None);
        for (int i = 0; i < limens.Length; i++)
        {
            LimenMiner limen = limens[i];
            if (limen == null || limen.IsDead) continue;

            data.limens.Add(new LimenSaveEntry
            {
                limenName = limen.name,
                position = limen.transform.position,
                hungerNormalized = limen.HungerNormalized
            });
        }

        string path = GetSlotFilePath(targetSlot);
        string json = JsonUtility.ToJson(data, true);
        File.WriteAllText(path, json);
        Debug.Log($"Game saved to slot {targetSlot}: {path}");
    }

    public void SaveAndQuit()
    {
        SaveGame(ActiveSlotIndex);
        IsPaused = false;
        SetPauseUIActive(false);
        Time.timeScale = 1f;

        if (!string.IsNullOrWhiteSpace(menuSceneName))
        {
            SceneManager.LoadScene(ResolveSceneName(menuSceneName));
        }
    }

    public void StartNewGame(int slotIndex = -1)
    {
        if (slotIndex > 0)
        {
            ActiveSlotIndex = slotIndex;
        }

        PendingLoadData = null;
        ForceNewWorldOnNextLoad = true;

        if (IsPaused)
        {
            IsPaused = false;
            SetPauseUIActive(false);
        }
        Time.timeScale = 1f;

        string targetScene = string.IsNullOrWhiteSpace(gameplaySceneName)
            ? SceneManager.GetActiveScene().name
            : ResolveSceneName(gameplaySceneName);

        SceneManager.LoadScene(targetScene);
    }

    public void StartNewGameInSlot(int slotIndex)
    {
        StartNewGame(slotIndex);
    }

    public bool LoadGame(int slotIndex = -1)
    {
        int targetSlot = slotIndex > 0 ? slotIndex : ActiveSlotIndex;
        ActiveSlotIndex = targetSlot;

        string path = GetSlotFilePath(targetSlot);
        if (!File.Exists(path))
        {
            Debug.LogWarning($"No save file found in slot {targetSlot} at: {path}");
            return false;
        }

        string json = File.ReadAllText(path);
        GameSaveData data = JsonUtility.FromJson<GameSaveData>(json);
        if (data == null) return false;

        if (IsPaused)
        {
            IsPaused = false;
            SetPauseUIActive(false);
        }
        Time.timeScale = 1f;

        ForceNewWorldOnNextLoad = false;
        PendingLoadData = data;
        WorldSizeSelection.SetWorldSize(Mathf.Max(1, data.worldSizeX), Mathf.Max(1, data.worldSizeZ));

        if (reloadGameplaySceneOnLoad)
        {
            string targetScene = string.IsNullOrWhiteSpace(gameplaySceneName)
                ? SceneManager.GetActiveScene().name
                : ResolveSceneName(gameplaySceneName);
            SceneManager.LoadScene(targetScene);
            return true;
        }

        ApplyLoadedDataInCurrentScene(data);
        PendingLoadData = null;
        return true;
    }

    public List<SaveSlotSummary> GetAllSlotSummaries()
    {
        List<SaveSlotSummary> list = new List<SaveSlotSummary>();
        for (int i = 1; i <= Mathf.Max(1, maxSaveSlots); i++)
        {
            string path = GetSlotFilePath(i);
            SaveSlotSummary summary = new SaveSlotSummary
            {
                slotIndex = i,
                fileName = Path.GetFileName(path),
                exists = File.Exists(path)
            };

            if (summary.exists)
            {
                try
                {
                    string json = File.ReadAllText(path);
                    GameSaveData parsed = JsonUtility.FromJson<GameSaveData>(json);
                    if (parsed != null)
                    {
                        summary.savedAtIso = parsed.savedAtIso;
                        summary.worldSizeX = parsed.worldSizeX;
                        summary.worldSizeZ = parsed.worldSizeZ;
                        summary.lightOreCount = parsed.lightOreCount;
                        summary.livingLimenCount = parsed.limens != null ? parsed.limens.Count : 0;
                    }
                }
                catch
                {
                    summary.exists = false;
                }
            }

            list.Add(summary);
        }
        return list;
    }

    public void ApplyLoadedDataInCurrentScene(GameSaveData data)
    {
        if (data == null) return;

        if (UpgradeManager.Instance != null)
        {
            UpgradeManager.Instance.ApplyLoadedUpgrades(data.miningSpeedLevel, data.oreYieldLevel);
        }

        if (LightOreGameManager.Instance != null)
        {
            LightOreGameManager.Instance.SetLightOreCount(data.lightOreCount);
        }

        if (WorldGenerator.Instance != null)
        {
            WorldGenerator.Instance.ApplyLoadedLimens(data.limens);
        }

        Debug.Log($"Game loaded from slot {ActiveSlotIndex} (Saved: {data.savedAtIso})");
    }

    private string ResolveSceneName(string rawSceneName)
    {
        if (string.IsNullOrWhiteSpace(rawSceneName)) return string.Empty;
        return rawSceneName.EndsWith(".unity")
            ? rawSceneName.Substring(0, rawSceneName.Length - 6)
            : rawSceneName;
    }

    public void DeleteSaveFile(int slotIndex = -1)
    {
        int targetSlot = slotIndex > 0 ? slotIndex : ActiveSlotIndex;
        string path = GetSlotFilePath(targetSlot);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
