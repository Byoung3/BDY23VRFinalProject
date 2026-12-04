using System.Collections.Generic;
using TMPro;
using UnityEngine;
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

    private int selectedSlot = 1;

    void Awake()
    {
        NormalizeSlotIndices();
    }

    void Start()
    {
        NormalizeSlotIndices();

        selectedSlot = Mathf.Max(
            1,
            PauseSaveLoadManager.ActiveSlotIndex > 0 ? PauseSaveLoadManager.ActiveSlotIndex : defaultNewGameSlot
        );

        for (int i = 0; i < slots.Count; i++)
        {
            SlotUIEntry entry = slots[i];
            if (entry == null) continue;

            int slotNum = Mathf.Max(1, entry.slotIndex);

            if (entry.selectSlotButton != null)
            {
                entry.selectSlotButton.onClick.AddListener(() => OnSelectSlotClicked(slotNum));
            }

            if (entry.loadSlotButton != null)
            {
                entry.loadSlotButton.onClick.AddListener(() => OnLoadSlotClicked(slotNum));
            }

            if (entry.deleteSlotButton != null)
            {
                entry.deleteSlotButton.onClick.AddListener(() => OnDeleteSlotClicked(slotNum));
            }
        }

        if (loadSelectedSlotButton != null)
        {
            loadSelectedSlotButton.onClick.AddListener(OnLoadSelectedSlotClicked);
        }

        if (newGameButton != null)
        {
            newGameButton.onClick.AddListener(OnNewGameClicked);
        }

        if (quitButton != null)
        {
            quitButton.onClick.AddListener(OnQuitClicked);
        }

        RefreshSlotsUI();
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
            }

            if (entry.slotLabel != null)
            {
                string activeMarker = isSelected ? " [Selected]" : string.Empty;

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
            statusLabel.text = selectedHasSave
                ? $"Slot {selectedSlot} selected — click Load to continue or New Game to overwrite."
                : $"Slot {selectedSlot} selected (Empty) — click New Game to start.";
        }
    }

    public void OnSelectSlotClicked(int slotIndex)
    {
        selectedSlot = Mathf.Max(1, slotIndex);
        PauseSaveLoadManager manager = EnsureManager();
        if (manager != null)
        {
            manager.SelectActiveSlot(selectedSlot);
        }
        RefreshSlotsUI();
    }

    public void OnLoadSlotClicked(int slotIndex)
    {
        selectedSlot = Mathf.Max(1, slotIndex);
        PauseSaveLoadManager manager = EnsureManager();
        if (manager == null) return;

        manager.SelectActiveSlot(selectedSlot);
        manager.LoadGame(selectedSlot);
    }

    public void OnLoadSelectedSlotClicked()
    {
        OnLoadSlotClicked(selectedSlot);
    }

    public void OnNewGameClicked()
    {
        PauseSaveLoadManager manager = EnsureManager();
        if (manager == null) return;

        manager.StartNewGameInSlot(selectedSlot);
    }

    public void OnDeleteSlotClicked(int slotIndex)
    {
        PauseSaveLoadManager manager = EnsureManager();
        if (manager == null) return;

        manager.DeleteSaveFile(slotIndex);
        RefreshSlotsUI();
    }

    public void OnQuitClicked()
    {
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

        return FindFirstObjectByType<PauseSaveLoadManager>();
    }
}