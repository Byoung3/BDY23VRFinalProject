using UnityEngine;

public static class WorldSizeSelection
{
    private const string PrefKeyX = "SelectedWorldSizeX";
    private const string PrefKeyZ = "SelectedWorldSizeZ";
    private const string PrefKeyHasSelection = "HasSelectedWorldSize";

    public static bool HasSelection { get; private set; }
    public static int SelectedSizeX { get; private set; }
    public static int SelectedSizeZ { get; private set; }

    static WorldSizeSelection()
    {
        if (PlayerPrefs.GetInt(PrefKeyHasSelection, 0) == 1)
        {
            HasSelection = true;
            SelectedSizeX = Mathf.Max(1, PlayerPrefs.GetInt(PrefKeyX, 2));
            SelectedSizeZ = Mathf.Max(1, PlayerPrefs.GetInt(PrefKeyZ, 2));
        }
    }

    public static void SetWorldSize(int sizeX, int sizeZ)
    {
        SelectedSizeX = Mathf.Max(1, sizeX);
        SelectedSizeZ = Mathf.Max(1, sizeZ);
        HasSelection = true;

        PlayerPrefs.SetInt(PrefKeyX, SelectedSizeX);
        PlayerPrefs.SetInt(PrefKeyZ, SelectedSizeZ);
        PlayerPrefs.SetInt(PrefKeyHasSelection, 1);
        PlayerPrefs.Save();
    }

    public static void ClearSelection()
    {
        HasSelection = false;
        PlayerPrefs.DeleteKey(PrefKeyHasSelection);
    }
}