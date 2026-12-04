using UnityEngine;
using UnityEngine.UI;

public class LimenHungerBarUI : MonoBehaviour
{
    [Header("References")]
    public LimenMiner targetLimen;
    public Image fillImage;
    public Camera targetCamera;

    [Header("Behavior")]
    public bool faceCamera = true;
    public bool hideWhenFull = false;
    [Range(0f, 1f)]
    public float hideThreshold = 0.02f;

    [Header("Fill Colors")]
    public Color satisfiedColor = new Color(0.25f, 0.9f, 0.45f);
    public Color hungryColor = new Color(1f, 0.25f, 0.25f);

    private Canvas parentCanvas;

    void Awake()
    {
        if (targetLimen == null)
        {
            targetLimen = GetComponentInParent<LimenMiner>();
        }

        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        parentCanvas = GetComponentInParent<Canvas>();
    }

    void LateUpdate()
    {
        if (targetLimen == null || targetLimen.IsDead)
        {
            if (parentCanvas != null && parentCanvas.gameObject.activeSelf)
            {
                parentCanvas.gameObject.SetActive(false);
            }
            return;
        }

        float hunger = targetLimen.HungerNormalized;

        if (hideWhenFull && parentCanvas != null)
        {
            bool shouldShow = hunger > hideThreshold;
            if (parentCanvas.gameObject.activeSelf != shouldShow)
            {
                parentCanvas.gameObject.SetActive(shouldShow);
            }
        }

        if (fillImage != null)
        {
            fillImage.fillAmount = hunger;
            fillImage.color = Color.Lerp(satisfiedColor, hungryColor, hunger);
        }

        if (faceCamera)
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }

            if (targetCamera != null)
            {
                Vector3 lookDir = transform.position - targetCamera.transform.position;
                if (lookDir.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                }
            }
        }
    }
}