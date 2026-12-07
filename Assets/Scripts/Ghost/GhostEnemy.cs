using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class GhostEnemy : MonoBehaviour
{
    [Header("Movement")]
    public float minFloatSpeed = 0.9f;
    public float maxFloatSpeed = 2.2f;
    public float turnSpeed = 180f;
    public float bobAmplitude = 0.15f;
    public float bobFrequency = 2.2f;

    [Header("Limen Attack")]
    public float minLightDrain = 10f;
    public float maxLightDrain = 20f;
    [Tooltip("Seconds before impact with a Limen to trigger the pre-hit animation.")]
    [Min(0.05f)] public float preHitLeadTime = 1.0f;

    [Header("VR Squeeze Banish")]
    public float squeezeDuration = 1.5f;
    [Tooltip("How tall (Y multiplier) the ghost stretches before disappearing.")]
    public float maxStretchY = 2.4f;
    public float squeezeJitter = 0.015f;

    [Header("Animation (Optional)")]
    public Animator animator;
    public string movingBoolParameter = "IsMovingToLimen";
    public string squeezedBoolParameter = "IsSqueezed";
    public string aboutToHitBoolParameter = "IsAboutToHitLimen";

    public bool IsGrabbed { get; private set; }
    public float CurrentFloatSpeed { get; private set; }

    private VRGhostGrabber grabOwner;
    private Transform grabAnchor;
    private Vector3 initialScale;
    private float baseFloatSpeed;
    private float speedMultiplier = 1f;
    private float squeezeTimer = 0f;
    private float bobPhase;
    private bool consumed = false;

    private int movingBoolHash;
    private bool hasMovingParam = false;
    private int squeezedBoolHash;
    private bool hasSqueezedParam = false;
    private int aboutToHitBoolHash;
    private bool hasAboutToHitParam = false;

    void Awake()
    {
        CharacterController existingCc = GetComponent<CharacterController>();
        if (existingCc != null)
        {
            Destroy(existingCc);
        }

        Collider col = GetComponent<Collider>();
        if (col == null || col is CharacterController)
        {
            col = gameObject.AddComponent<SphereCollider>();
        }
        col.isTrigger = true;

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
        }
        rb.isKinematic = true;
        rb.useGravity = false;

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        CacheAnimatorParameters();

        float minSpeed = Mathf.Min(minFloatSpeed, maxFloatSpeed);
        float maxSpeed = Mathf.Max(minFloatSpeed, maxFloatSpeed);
        baseFloatSpeed = Random.Range(minSpeed, maxSpeed);
        RecalculateFloatSpeed();

        initialScale = transform.localScale;
        bobPhase = Random.Range(0f, Mathf.PI * 2f);
        SetAnimationStates(moving: false, squeezed: false, aboutToHit: false);
    }

    private void CacheAnimatorParameters()
    {
        hasMovingParam = false;
        hasSqueezedParam = false;
        hasAboutToHitParam = false;

        if (animator == null) return;

        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.type != AnimatorControllerParameterType.Bool)
                continue;

            if (!string.IsNullOrEmpty(movingBoolParameter) && param.name == movingBoolParameter)
            {
                movingBoolHash = Animator.StringToHash(movingBoolParameter);
                hasMovingParam = true;
            }
            else if (!string.IsNullOrEmpty(squeezedBoolParameter) && param.name == squeezedBoolParameter)
            {
                squeezedBoolHash = Animator.StringToHash(squeezedBoolParameter);
                hasSqueezedParam = true;
            }
            else if (!string.IsNullOrEmpty(aboutToHitBoolParameter) && param.name == aboutToHitBoolParameter)
            {
                aboutToHitBoolHash = Animator.StringToHash(aboutToHitBoolParameter);
                hasAboutToHitParam = true;
            }
        }
    }

    private void SetAnimationStates(bool moving, bool squeezed, bool aboutToHit)
    {
        if (animator == null) return;

        if (hasMovingParam) animator.SetBool(movingBoolHash, moving);
        if (hasSqueezedParam) animator.SetBool(squeezedBoolHash, squeezed);
        if (hasAboutToHitParam) animator.SetBool(aboutToHitBoolHash, aboutToHit);
    }

    public void SetSpeedMultiplier(float multiplier)
    {
        speedMultiplier = Mathf.Max(0.1f, multiplier);
        RecalculateFloatSpeed();
    }

    private void RecalculateFloatSpeed()
    {
        CurrentFloatSpeed = baseFloatSpeed * speedMultiplier;
    }

    void Update()
    {
        if (consumed)
        {
            SetAnimationStates(moving: false, squeezed: false, aboutToHit: false);
            return;
        }

        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded)
        {
            SetAnimationStates(moving: false, squeezed: false, aboutToHit: false);
            Destroy(gameObject);
            return;
        }

        if (IsGrabbed)
        {
            if (grabOwner == null || grabAnchor == null)
            {
                ForceRelease();
                return;
            }

            SetAnimationStates(moving: false, squeezed: true, aboutToHit: false);

            float progress = Mathf.Clamp01(squeezeTimer / squeezeDuration);

            // Pinches X and Z down to 0 while elongating Y until the ghost vanishes
            float xzMultiplier = Mathf.Lerp(1f, 0f, progress);
            float yMultiplier = Mathf.Lerp(1f, maxStretchY, progress);

            transform.localScale = new Vector3(
                initialScale.x * xzMultiplier,
                initialScale.y * yMultiplier,
                initialScale.z * xzMultiplier
            );

            Vector3 jitterOffset = Random.insideUnitSphere * (squeezeJitter * progress);
            transform.position = grabAnchor.position + jitterOffset;
            return;
        }

        FloatTowardClosestLimen();
    }

    private void FloatTowardClosestLimen()
    {
        if (LightOreGameManager.Instance == null)
        {
            SetAnimationStates(moving: false, squeezed: false, aboutToHit: false);
            return;
        }

        LimenMiner targetLimen = LightOreGameManager.Instance.GetClosestLivingLimen(transform.position);
        if (targetLimen == null)
        {
            SetAnimationStates(moving: false, squeezed: false, aboutToHit: false);
            return;
        }

        Vector3 targetPos = targetLimen.transform.position + Vector3.up * 0.4f;
        Vector3 toTarget = targetPos - transform.position;
        float distance = toTarget.magnitude;

        float effectiveSpeed = Mathf.Max(0.01f, CurrentFloatSpeed);
        float estimatedSecondsToHit = distance / effectiveSpeed;
        bool isAboutToHit = estimatedSecondsToHit <= preHitLeadTime;

        SetAnimationStates(moving: true, squeezed: false, aboutToHit: isAboutToHit);

        if (distance > 0.001f)
        {
            Vector3 moveDir = toTarget / distance;
            float bobOffset = Mathf.Sin((Time.time * bobFrequency) + bobPhase) * bobAmplitude * Time.deltaTime;
            transform.position += (moveDir * CurrentFloatSpeed * Time.deltaTime) + (Vector3.up * bobOffset);

            Vector3 flatDir = new Vector3(moveDir.x, 0f, moveDir.z);
            if (flatDir.sqrMagnitude > 0.001f)
            {
                Quaternion desiredRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredRot, turnSpeed * Time.deltaTime);
            }
        }
    }

    public bool TryGrab(VRGhostGrabber owner, Transform handAnchor)
    {
        if (consumed || IsGrabbed || grabOwner != null || owner == null || handAnchor == null)
        {
            return false;
        }

        IsGrabbed = true;
        grabOwner = owner;
        grabAnchor = handAnchor;
        squeezeTimer = 0f;
        transform.position = grabAnchor.position;
        SetAnimationStates(moving: false, squeezed: true, aboutToHit: false);
        return true;
    }

    public void UpdateSqueeze(VRGhostGrabber owner, float deltaTime)
    {
        if (!IsGrabbed || consumed || owner == null || owner != grabOwner) return;

        squeezeTimer += deltaTime;
        if (squeezeTimer >= squeezeDuration)
        {
            Banish();
        }
    }

    public void Release(VRGhostGrabber owner)
    {
        if (owner == null || owner != grabOwner) return;
        ForceRelease();
    }

    private void ForceRelease()
    {
        IsGrabbed = false;
        grabOwner = null;
        grabAnchor = null;
        squeezeTimer = 0f;
        transform.localScale = initialScale;
        SetAnimationStates(moving: false, squeezed: false, aboutToHit: false);
    }

    private void Banish()
    {
        if (consumed) return;
        consumed = true;
        grabOwner = null;
        grabAnchor = null;
        SetAnimationStates(moving: false, squeezed: false, aboutToHit: false);
        Destroy(gameObject);
    }

    void OnTriggerEnter(Collider other)
    {
        if (consumed || IsGrabbed) return;

        LimenMiner limen = other.GetComponentInParent<LimenMiner>();
        if (limen == null || limen.IsDead) return;

        consumed = true;
        grabOwner = null;
        grabAnchor = null;
        SetAnimationStates(moving: false, squeezed: false, aboutToHit: false);
        float drainAmount = Random.Range(minLightDrain, maxLightDrain);
        limen.DrainLight(drainAmount);
        Destroy(gameObject);
    }
}