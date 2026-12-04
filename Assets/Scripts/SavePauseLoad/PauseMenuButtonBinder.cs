using UnityEngine;
using UnityEngine.UI;

public class PauseMenuButtonBinder : MonoBehaviour
{
    [Header("Pause Menu Buttons")]
    public Button resumeButton;
    public Button saveAndQuitButton;

    void Awake()
    {
        if (resumeButton != null)
        {
            resumeButton.onClick.AddListener(OnResumeClicked);
        }

        if (saveAndQuitButton != null)
        {
            saveAndQuitButton.onClick.AddListener(OnSaveAndQuitClicked);
        }
    }

    void OnDestroy()
    {
        if (resumeButton != null)
        {
            resumeButton.onClick.RemoveListener(OnResumeClicked);
        }

        if (saveAndQuitButton != null)
        {
            saveAndQuitButton.onClick.RemoveListener(OnSaveAndQuitClicked);
        }
    }

    public void OnResumeClicked()
    {
        PauseSaveLoadManager manager = ResolveManager();
        if (manager != null)
        {
            manager.ResumeGame();
        }
        else
        {
            Time.timeScale = 1f;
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