using UnityEngine;
using UnityEngine.UI;

public class PauseMenuButtonBinder : MonoBehaviour
{
    [Header("Pause Menu Buttons")]
    public Button saveAndQuitButton;

    void Awake()
    {
        if (saveAndQuitButton != null)
        {
            saveAndQuitButton.onClick.RemoveAllListeners();
            saveAndQuitButton.onClick.AddListener(OnSaveAndQuitClicked);
        }
    }

    void OnDestroy()
    {
        if (saveAndQuitButton != null)
        {
            saveAndQuitButton.onClick.RemoveListener(OnSaveAndQuitClicked);
        }
    }

    public void OnSaveAndQuitClicked()
    {
        PauseSaveLoadManager manager = ResolveManager();
        if (manager != null)
        {
            manager.SaveAndQuit();
        }
    }

    private PauseSaveLoadManager ResolveManager()
    {
        if (PauseSaveLoadManager.Instance != null)
        {
            return PauseSaveLoadManager.Instance;
        }

        return FindFirstObjectByType<PauseSaveLoadManager>();
    }
}