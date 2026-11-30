using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Collider), typeof(Rigidbody))]
public class SceneTouchCube : MonoBehaviour
{
    public enum CubeAction
    {
        LoadScene,
        QuitGame
    }

    [Header("Action")]
    public CubeAction action = CubeAction.LoadScene;
    public string targetSceneName;

    [Header("Touch Filter")]
    [Tooltip("Tag on your VR hand colliders. Leave empty to allow any collider to trigger this cube.")]
    public string requiredTag = "Hand";

    [Tooltip("Prevents accidental triggers during the first fraction of a second after the scene loads.")]
    public float activationDelay = 0.75f;

    private bool hasTriggered = false;

    void Awake()
    {
        Collider col = GetComponent<Collider>();
        col.isTrigger = true;

        Rigidbody rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    void OnTriggerEnter(Collider other)
    {
        Debug.Log($"[SceneTouchCube] OnTriggerEnter with '{other.name}' (tag='{other.tag}', layer='{LayerMask.LayerToName(other.gameObject.layer)}')");
        TryTrigger(other);
    }

    void OnTriggerStay(Collider other)
    {
        TryTrigger(other);
    }

    void OnCollisionEnter(Collision collision)
    {
        Debug.Log($"[SceneTouchCube] OnCollisionEnter with '{collision.collider.name}' — check if a collider is not set as trigger.");
    }
    private void TryTrigger(Collider other)
    {
        if (hasTriggered || Time.timeSinceLevelLoad < activationDelay)
            return;

        if (!string.IsNullOrEmpty(requiredTag) && !other.CompareTag(requiredTag))
            return;

        if (action == CubeAction.QuitGame)
        {
            hasTriggered = true;
            QuitApplication();
            return;
        }

        if (string.IsNullOrEmpty(targetSceneName))
        {
            Debug.LogWarning($"SceneTouchCube on '{gameObject.name}' has no targetSceneName assigned.");
            return;
        }

        hasTriggered = true;
        Debug.Log($"SceneTouchCube '{gameObject.name}' hit by '{other.name}' -> loading '{targetSceneName}'");
        SceneManager.LoadScene(targetSceneName);
    }
    private void QuitApplication()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}