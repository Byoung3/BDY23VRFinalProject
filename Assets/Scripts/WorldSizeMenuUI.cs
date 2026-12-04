using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class WorldSizeMenuUI : MonoBehaviour
{
    [System.Serializable]
    public struct WorldSizeOption
    {
        public string label;
        [Min(1)] public int sizeX;
        [Min(1)] public int sizeZ;
    }

    [Header("Presets")]
    public WorldSizeOption[] presets = new WorldSizeOption[]
    {
        new WorldSizeOption { label = "Small (2x2)", sizeX = 2, sizeZ = 2 },
        new WorldSizeOption { label = "Medium (3x3)", sizeX = 3, sizeZ = 3 },
        new WorldSizeOption { label = "Large (4x4)", sizeX = 4, sizeZ = 4 }
    };

    [Header("Optional UI References")]
    public TMP_Dropdown sizeDropdown;
    public TMP_Text selectedSizeLabel;
    public Button smallButton;
    public Button mediumButton;
    public Button largeButton;

    [Header("Unified Font")]
    public TMP_FontAsset sharedFont;
    public bool applySharedFont = true;

    void Start()
    {
        if (smallButton != null && presets.Length > 0)
            smallButton.onClick.AddListener(() => SelectPresetIndex(0));

        if (mediumButton != null && presets.Length > 1)
            mediumButton.onClick.AddListener(() => SelectPresetIndex(1));

        if (largeButton != null && presets.Length > 2)
            largeButton.onClick.AddListener(() => SelectPresetIndex(2));

        if (sizeDropdown != null)
        {
            sizeDropdown.ClearOptions();
            var options = new System.Collections.Generic.List<string>();
            for (int i = 0; i < presets.Length; i++)
            {
                options.Add(presets[i].label);
            }
            sizeDropdown.AddOptions(options);
            sizeDropdown.onValueChanged.AddListener(SelectPresetIndex);
        }

        if (applySharedFont)
        {
            ApplySharedFont();
        }

        SyncUIFromCurrentSelection();
    }

    public void ApplySharedFont()
    {
        TMP_FontAsset resolvedFont = sharedFont;

        if (resolvedFont == null && sizeDropdown != null && sizeDropdown.captionText != null)
        {
            resolvedFont = sizeDropdown.captionText.font;
        }

        if (resolvedFont == null && selectedSizeLabel != null)
        {
            resolvedFont = selectedSizeLabel.font;
        }

        if (resolvedFont == null) return;

        if (selectedSizeLabel != null)
        {
            selectedSizeLabel.font = resolvedFont;
        }

        if (sizeDropdown != null)
        {
            if (sizeDropdown.captionText != null)
            {
                sizeDropdown.captionText.font = resolvedFont;
            }

            if (sizeDropdown.itemText != null)
            {
                sizeDropdown.itemText.font = resolvedFont;
            }
        }
    }

    public void SelectPresetIndex(int index)
    {
        if (presets == null || index < 0 || index >= presets.Length) return;

        WorldSizeSelection.SetWorldSize(presets[index].sizeX, presets[index].sizeZ);
        UpdateLabel(presets[index].label, presets[index].sizeX, presets[index].sizeZ);

        if (sizeDropdown != null && sizeDropdown.value != index)
        {
            sizeDropdown.SetValueWithoutNotify(index);
        }
    }

    public void SetCustomWorldSize(int sizeX, int sizeZ)
    {
        WorldSizeSelection.SetWorldSize(sizeX, sizeZ);
        UpdateLabel("Custom", sizeX, sizeZ);
    }

    private void SyncUIFromCurrentSelection()
    {
        if (!WorldSizeSelection.HasSelection)
        {
            if (presets != null && presets.Length > 0)
            {
                UpdateLabel(presets[0].label, presets[0].sizeX, presets[0].sizeZ);
            }
            return;
        }

        int targetX = WorldSizeSelection.SelectedSizeX;
        int targetZ = WorldSizeSelection.SelectedSizeZ;

        if (presets != null)
        {
            for (int i = 0; i < presets.Length; i++)
            {
                if (presets[i].sizeX == targetX && presets[i].sizeZ == targetZ)
                {
                    if (sizeDropdown != null)
                        sizeDropdown.SetValueWithoutNotify(i);

                    UpdateLabel(presets[i].label, targetX, targetZ);
                    return;
                }
            }
        }

        UpdateLabel("Custom", targetX, targetZ);
    }

    private void UpdateLabel(string name, int x, int z)
    {
        if (selectedSizeLabel != null)
        {
            selectedSizeLabel.text = $"World Size: {name} ({x}x{z} chunks)";
        }
    }
}