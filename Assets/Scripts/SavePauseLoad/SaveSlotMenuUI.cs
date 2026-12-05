using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class SaveSlotMenuUI : MonoBehaviour
{
    [System.Serializable]
    public class SlotUIEntry
    {
        [Min(1)] public int slotIndex = 1;
        public Button selectSlotButton;
        public Button loadSlotButton;
        public Button deleteSlotButton;
        public TMP_Text slotLabel;
    }

    [Header("Save Slots")]
    public List<SlotUIEntry> slots = new List<SlotUIEntry>();

    [Header("Optional Shared Load Button (For Selected Slot)")]
    public Button loadSelectedSlotButton;

    [Header("New Game & Quit")]
    public Button newGameButton;
    public Button quitButton;
    [Min(1)] public int defaultNewGameSlot = 1;
    public TMP_Text statusLabel;

    [Header("Delete Confirmation")]
    [Tooltip("If true, clicking a slot's Delete button once arms confirmation and a second click within the timeout window deletes the save.")]
    public bool requireDoubleClickToDelete = false;
    [Tooltip("Seconds allowed between the first delete click and the confirming second click (uses unscaled time).")]
    [Min(0.1f)] public float deleteConfirmTimeout = 3.0f;

    [Header("Debug / Stability")]
    public bool autoCreateManagerIfMissing = true;
    public bool logButtonActions = false;

    private int selectedSlot = 1;
    private bool listenersBound = false;
    private int armedDeleteSlot = -1;
    private float armedDeleteExpireUnscaledTime = -1f;

    void Awake()
    {
        NormalizeSlotIndices();
        selectedSlot = Mathf.Max(
            1,
            PauseSaveLoadManager.ActiveSlotIndex > 0 ? PauseSaveLoadManager.ActiveSlotIndex : defaultNewGameSlot
        );
    }

    void Start()
    {
        NormalizeSlotIndices();

        selectedSlot = Mathf.Max(
            1,
            PauseSaveLoadManager.ActiveSlotIndex > 0 ? PauseSaveLoadManager.ActiveSlotIndex : defaultNewGameSlot
        );

        EnsureManager();
        BindListenersOnce();
        RefreshSlotsUI();
    }

    void OnEnable()
    {
        ClearPendingDeleteConfirmation();
        BindListenersOnce();
        RefreshSlotsUI();
    }

    void Update()
    {
        if (armedDeleteSlot > 0 && Time.unscaledTime >= armedDeleteExpireUnscaledTime)
        {
            ClearPendingDeleteConfirmation();
            RefreshSlotsUI();
        }
    }

    private void BindListenersOnce()
    {
        if (listenersBound) return;
        listenersBound = true;

        for (int i = 0; i < slots.Count; i++)
        {
            SlotUIEntry entry = slots[i];
            if (entry == null) continue;

            int slotNum = Mathf.Max(1, entry.slotIndex);

            if (entry.selectSlotButton != null)
            {
                entry.selectSlotButton.onClick.RemoveAllListeners();
                entry.selectSlotButton.onClick.AddListener(() => OnSelectSlotClicked(slotNum));
            }

            if (entry.loadSlotButton != null)
            {
                entry.loadSlotButton.onClick.RemoveAllListeners();
                entry.loadSlotButton.onClick.AddListener(() => OnLoadSlotClicked(slotNum));
            }

            if (entry.deleteSlotButton != null)
            {
                entry.deleteSlotButton.onClick.RemoveAllListeners();
                entry.deleteSlotButton.onClick.AddListener(() => OnDeleteSlotClicked(slotNum));
            }
        }

        if (loadSelectedSlotButton != null)
        {
            loadSelectedSlotButton.onClick.RemoveAllListeners();
            loadSelectedSlotButton.onClick.AddListener(OnLoadSelectedSlotClicked);
        }

        if (newGameButton != null)
        {
            newGameButton.onClick.RemoveAllListeners();
            newGameButton.onClick.AddListener(OnNewGameClicked);
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveAllListeners();
            quitButton.onClick.AddListener(OnQuitClicked);
        }
    }

    private void NormalizeSlotIndices()
    {
        if (slots == null) return;

        HashSet<int> usedIndices = new HashSet<int>();
        int nextFallback = 1;

        for (int i = 0; i < slots.Count; i++)
        {
            SlotUIEntry entry = slots[i];
            if (entry == null) continue;

            int candidate = Mathf.Max(1, entry.slotIndex);
            if (usedIndices.Contains(candidate))
            {
                while (usedIndices.Contains(nextFallback))
                {
                    nextFallback++;
                }
                candidate = nextFallback;
                entry.slotIndex = candidate;
            }

            usedIndices.Add(candidate);
            if (candidate >= nextFallback)
            {
                nextFallback = candidate + 1;
            }
        }
    }

    private void ClearPendingDeleteConfirmation()
    {
        armedDeleteSlot = -1;
        armedDeleteExpireUnscaledTime = -1f;
    }

    private bool IsDeleteArmedForSlot(int slotIndex)
    {
        if (!requireDoubleClickToDelete) return false;
        if (armedDeleteSlot != slotIndex) return false;

        if (Time.unscaledTime >= armedDeleteExpireUnscaledTime)
        {
            ClearPendingDeleteConfirmation();
            return false;
        }

        return true;
    }

    public void RefreshSlotsUI()
    {
        PauseSaveLoadManager manager = EnsureManager();
        List<SaveSlotSummary> summaries = manager != null
            ? manager.GetAllSlotSummaries()
            : new List<SaveSlotSummary>();

        for (int i = 0; i < slots.Count; i++)
        {
            SlotUIEntry entry = slots[i];
            if (entry == null) continue;

            int slotNum = Mathf.Max(1, entry.slotIndex);
            bool exists = manager != null && manager.HasSaveFile(slotNum);
            bool isSelected = (slotNum == selectedSlot);

            if (!exists && armedDeleteSlot == slotNum)
            {
                ClearPendingDeleteConfirmation();
            }

            if (entry.selectSlotButton != null)
            {
                entry.selectSlotButton.interactable = true;
            }

            if (entry.loadSlotButton != null)
            {
                entry.loadSlotButton.interactable = exists;
            }

            if (entry.deleteSlotButton != null)
            {
                entry.deleteSlotButton.interactable = exists;
                TMP_Text deleteLabel = entry.deleteSlotButton.GetComponentInChildren<TMP_Text>();
                if (deleteLabel != null)
                {
                    deleteLabel.text = exists && IsDeleteArmedForSlot(slotNum)
                        ? "Confirm Delete"
                        : "Delete";
                }
            }

            if (entry.slotLabel != null)
            {
                string activeMarker = isSelected ? " [selected]" : string.Empty;

                if (!exists)
                {
                    entry.slotLabel.text = $"Slot {slotNum}{activeMarker}: Empty";
                }
                else
                {
                    SaveSlotSummary found = summaries.Find(s => s.slotIndex == slotNum);
                    entry.slotLabel.text =
                        $"Slot {slotNum}{activeMarker}: {found.worldSizeX}x{found.worldSizeZ} | Ore {found.lightOreCount} | Limens {found.livingLimenCount}";
                }
            }
        }

        bool selectedHasSave = manager != null && manager.HasSaveFile(selectedSlot);

        if (loadSelectedSlotButton != null)
        {
            loadSelectedSlotButton.interactable = selectedHasSave;
        }

        if (statusLabel != null)
        {
            if (IsDeleteArmedForSlot(selectedSlot))
            {
                string armedPath = manager != null ? manager.GetSlotFilePath(selectedSlot) : string.Empty;
                statusLabel.text = $"Click Delete on Slot {selectedSlot} again within {deleteConfirmTimeout:0.#}s to delete: {armedPath}";
            }
            else if (selectedHasSave)
            {
                statusLabel.text = $"Slot {selectedSlot} selected — click Load to continue or New Game to overwrite.";
            }
            else
            {
                statusLabel.text = $"Slot {selectedSlot} selected (Empty) — click New Game to start.";
            }
        }
    }

    public void OnSelectSlotClicked(int slotIndex)
    {
        selectedSlot = Mathf.Max(1, slotIndex);
        ClearPendingDeleteConfirmation();

        PauseSaveLoadManager manager = EnsureManager();
        if (manager != null)
        {
            manager.SelectActiveSlot(selectedSlot);
        }

        if (logButtonActions)
        {
            Debug.Log($"[SaveSlotMenuUI] Selected slot {selectedSlot}", this);
        }

        // Prevent stale UI navigation focus from re-firing on next input/raycast tick
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        RefreshSlotsUI();
    }

    public void OnLoadSlotClicked(int slotIndex)
    {
        selectedSlot = Mathf.Max(1, slotIndex);
        ClearPendingDeleteConfirmation();

        PauseSaveLoadManager manager = EnsureManager();
        if (manager == null)
        {
            Debug.LogWarning("[SaveSlotMenuUI] No PauseSaveLoadManager found to load slot.", this);
            return;
        }

        manager.SelectActiveSlot(selectedSlot);
        manager.LoadGame(selectedSlot);
    }

    public void OnLoadSelectedSlotClicked()
    {
        OnLoadSlotClicked(selectedSlot);
    }

    public void OnNewGameClicked()
    {
        ClearPendingDeleteConfirmation();

        PauseSaveLoadManager manager = EnsureManager();
        if (manager == null)
        {
            Debug.LogWarning("[SaveSlotMenuUI] No PauseSaveLoadManager found to start new game.", this);
            return;
        }

        manager.StartNewGameInSlot(selectedSlot);
    }

    public void OnDeleteSlotClicked(int slotIndex)
    {
        int targetSlot = slotIndex > 0 ? slotIndex : selectedSlot;
        PauseSaveLoadManager manager = EnsureManager();
        if (manager == null)
        {
            Debug.LogWarning($"[SaveSlotMenuUI] No PauseSaveLoadManager found to delete slot {targetSlot}.", this);
            return;
        }

        string filePath = manager.GetSlotFilePath(targetSlot);

        if (requireDoubleClickToDelete && !IsDeleteArmedForSlot(targetSlot))
        {
            armedDeleteSlot = targetSlot;
            armedDeleteExpireUnscaledTime = Time.unscaledTime + Mathf.Max(0.1f, deleteConfirmTimeout);
            Debug.Log($"[SaveSlotMenuUI] Delete armed for slot {targetSlot}. Click again within {deleteConfirmTimeout:0.#}s to delete file: {filePath}", this);
            RefreshSlotsUI();
            return;
        }

        ClearPendingDeleteConfirmation();
        Debug.Log($"[SaveSlotMenuUI] Deleting save file for slot {targetSlot} at path: {filePath}", this);
        manager.DeleteSaveFile(targetSlot);
        RefreshSlotsUI();
    }

    public void OnQuitClicked()
    {
        ClearPendingDeleteConfirmation();
        Time.timeScale = 1f;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private PauseSaveLoadManager EnsureManager()
    {
        if (PauseSaveLoadManager.Instance != null)
            return PauseSaveLoadManager.Instance;

        PauseSaveLoadManager found = FindFirstObjectByType<PauseSaveLoadManager>();
        if (found != null)
            return found;

        if (!autoCreateManagerIfMissing)
            return null;

        GameObject go = new GameObject("PauseSaveLoadManager");
        return go.AddComponent<PauseSaveLoadManager>();
    }
}