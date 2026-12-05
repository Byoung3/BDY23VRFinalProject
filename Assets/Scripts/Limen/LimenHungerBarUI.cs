using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public class LimenHungerBarUI : MonoBehaviour
{
    [Header("Target & Camera")]
    public LimenMiner targetLimen;
    [Tooltip("Optional explicit camera override. If left empty on a prefab, Camera.main is found automatically at runtime.")]
    public Camera targetCamera;
    public bool billboardToCamera = true;
    public Vector3 worldOffset = new Vector3(0f, 1.4f, 0f);

    [Header("Bar Rects & Fill")]
    public RectTransform backgroundBar;
    public RectTransform fillBar;
    public Image fillImage;
    [Tooltip("If true, 100% fill matches the boosted backgroundBar width; if false, it uses fillBar's own initial width * scale.")]
    public bool matchBackgroundWidthWhenFull = true;
    [Tooltip("If true and fillBar has pivot.x == 0, keeps its left edge aligned with backgroundBar's left edge.")]
    public bool alignLeftPivotToBackground = true;
    public float widthBoostMultiplier = 1.7f;
    public float smoothSpeed = 12f;

    private Canvas barCanvas;
    private float baseBackgroundWidth = 100f;
    private float baseFillWidth = 100f;
    private float currentWidthScale = 1f;
    private float displayedFillNormalized = 1f;
    private bool widthsInitialized = false;

    void Awake()
    {
        barCanvas = GetComponent<Canvas>();
        if (barCanvas != null && barCanvas.renderMode != RenderMode.WorldSpace)
        {
            barCanvas.renderMode = RenderMode.WorldSpace;
        }

        if (targetLimen == null)
        {
            targetLimen = GetComponentInParent<LimenMiner>();
        }

        CaptureBaseWidths();
        AssignRuntimeCamera();
    }

    void OnEnable()
    {
        CaptureBaseWidths();
        AssignRuntimeCamera();
        RefreshVisuals(immediate: true);
    }

    void Start()
    {
        AssignRuntimeCamera();
        RefreshVisuals(immediate: true);
    }

    void LateUpdate()
    {
        if (barCanvas != null && barCanvas.worldCamera == null)
        {
            AssignRuntimeCamera();
        }

        RefreshVisuals(immediate: false);
    }

    public void ApplyContinuousWidthBoost(float multiplier = -1f)
    {
        CaptureBaseWidths();
        float factor = multiplier > 0f ? multiplier : widthBoostMultiplier;
        currentWidthScale *= Mathf.Max(0.01f, factor);
        RefreshVisuals(immediate: true);
    }

    private void CaptureBaseWidths()
    {
        if (widthsInitialized) return;

        if (backgroundBar != null && backgroundBar.sizeDelta.x > 0f)
        {
            baseBackgroundWidth = backgroundBar.sizeDelta.x;
        }

        if (fillBar != null && fillBar.sizeDelta.x > 0f)
        {
            baseFillWidth = fillBar.sizeDelta.x;
        }
        else if (backgroundBar != null)
        {
            baseFillWidth = baseBackgroundWidth;
        }

        widthsInitialized = baseBackgroundWidth > 0f;
    }

    private void AssignRuntimeCamera()
    {
        Camera resolvedCam = ResolveActiveCamera();
        if (resolvedCam == null) return;

        if (barCanvas != null && barCanvas.worldCamera != resolvedCam)
        {
            barCanvas.worldCamera = resolvedCam;
        }
    }

    private Camera ResolveActiveCamera()
    {
        if (targetCamera != null && targetCamera.isActiveAndEnabled)
        {
            return targetCamera;
        }

        if (Camera.main != null && Camera.main.isActiveAndEnabled)
        {
            return Camera.main;
        }

        Camera[] cams = FindObjectsByType<Camera>(FindObjectsSortMode.None);
        for (int i = 0; i < cams.Length; i++)
        {
            if (cams[i] != null && cams[i].isActiveAndEnabled)
            {
                return cams[i];
            }
        }

        return null;
    }

    private void RefreshVisuals(bool immediate)
    {
        if (targetLimen == null)
        {
            targetLimen = GetComponentInParent<LimenMiner>();
        }

        if (targetLimen != null && targetLimen.IsDead)
        {
            gameObject.SetActive(false);
            return;
        }

        CaptureBaseWidths();

        float targetFill = targetLimen != null ? targetLimen.CurrentLightNormalized : 1f;
        if (immediate)
        {
            displayedFillNormalized = targetFill;
        }
        else
        {
            float t = 1f - Mathf.Exp(-smoothSpeed * Time.unscaledDeltaTime);
            displayedFillNormalized = Mathf.Lerp(displayedFillNormalized, targetFill, t);
        }

        float clampedFill = Mathf.Clamp01(displayedFillNormalized);
        float boostedBackgroundWidth = baseBackgroundWidth * currentWidthScale;

        if (backgroundBar != null)
        {
            Vector2 bgSize = backgroundBar.sizeDelta;
            bgSize.x = boostedBackgroundWidth;
            backgroundBar.sizeDelta = bgSize;
        }

        if (fillBar != null)
        {
            float maxBoostedFillWidth = matchBackgroundWidthWhenFull
                ? boostedBackgroundWidth
                : baseFillWidth * currentWidthScale;

            Vector2 fgSize = fillBar.sizeDelta;
            fgSize.x = maxBoostedFillWidth * clampedFill;
            fillBar.sizeDelta = fgSize;

            if (alignLeftPivotToBackground && Mathf.Approximately(fillBar.pivot.x, 0f))
            {
                float leftEdgeX = -boostedBackgroundWidth * 0.5f;
                Vector2 pos = fillBar.anchoredPosition;
                pos.x = leftEdgeX;
                fillBar.anchoredPosition = pos;
            }
        }

        if (fillImage != null && fillImage.type == Image.Type.Filled)
        {
            fillImage.fillAmount = clampedFill;
        }

        Camera cam = barCanvas != null && barCanvas.worldCamera != null
            ? barCanvas.worldCamera
            : ResolveActiveCamera();

        if (billboardToCamera && cam != null)
        {
            Vector3 lookDir = transform.position - cam.transform.position;
            if (lookDir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(lookDir.normalized, cam.transform.up);
            }
        }
    }
}