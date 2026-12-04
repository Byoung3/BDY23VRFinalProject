using UnityEngine;
using UnityEngine.UI;

public class LimenHungerBarUI : MonoBehaviour
{
    [Header("References")]
    public LimenMiner targetLimen;
    public Image fillImage;
    public RectTransform backgroundRect;
    public RectTransform fillRect;
    public Camera targetCamera;

    [Header("Behavior")]
    public bool faceCamera = true;
    public bool hideWhenFull = false;
    [Range(0f, 1f)]
    public float hideThreshold = 0.02f;

    [Header("Fill Colors (Full Light -> Low Light)")]
    public Color fullLightColor = new Color(0.25f, 0.9f, 0.45f);
    public Color lowLightColor = new Color(1f, 0.25f, 0.25f);

    private Canvas parentCanvas;
    private Vector3 baseBackgroundScale;
    private Vector3 baseFillScale;
    private float currentWidthMultiplier = 1f;
    private bool hasBaseScales = false;

    void Awake()
    {
        if (targetLimen == null)
        {
            targetLimen = GetComponentInParent<LimenMiner>();
        }

        if (fillRect == null && fillImage != null)
        {
            fillRect = fillImage.rectTransform;
        }

        if (targetCamera == null)
        {
            targetCamera = Camera.main;
            if (targetCamera == null)
            {
                targetCamera = FindFirstObjectByType<Camera>();
            }
        }

        parentCanvas = GetComponentInParent<Canvas>();
        CacheBaseScales();
        ApplyWidthMultiplier(currentWidthMultiplier);
    }

    private void CacheBaseScales()
    {
        if (hasBaseScales) return;

        if (backgroundRect != null)
        {
            baseBackgroundScale = backgroundRect.localScale;
        }

        if (fillRect != null)
        {
            baseFillScale = fillRect.localScale;
        }

        hasBaseScales = true;
    }

    public void ApplyContinuousWidthBoost(float multiplier)
    {
        CacheBaseScales();
        currentWidthMultiplier *= Mathf.Max(1f, multiplier);
        ApplyWidthMultiplier(currentWidthMultiplier);
    }

    private void ApplyWidthMultiplier(float multiplier)
    {
        if (backgroundRect != null)
        {
            Vector3 scale = baseBackgroundScale;
            scale.x = baseBackgroundScale.x * multiplier;
            backgroundRect.localScale = scale;
        }

        if (fillRect != null)
        {
            Vector3 scale = baseFillScale;
            scale.x = baseFillScale.x * multiplier;
            fillRect.localScale = scale;
        }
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

        float lightRatio = Mathf.Clamp01(targetLimen.CurrentLightNormalized);
        float hunger = 1f - lightRatio;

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
            fillImage.fillAmount = lightRatio;
            fillImage.color = Color.Lerp(lowLightColor, fullLightColor, lightRatio);
        }

        if (faceCamera)
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null)
                {
                    targetCamera = FindFirstObjectByType<Camera>();
                }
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