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

    [Header("VR Squeeze Banish")]
    public float squeezeDuration = 1.5f;
    [Tooltip("How tall (Y multiplier) the ghost stretches before disappearing.")]
    public float maxStretchY = 2.4f;
    public float squeezeJitter = 0.015f;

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

        float minSpeed = Mathf.Min(minFloatSpeed, maxFloatSpeed);
        float maxSpeed = Mathf.Max(minFloatSpeed, maxFloatSpeed);
        baseFloatSpeed = Random.Range(minSpeed, maxSpeed);
        RecalculateFloatSpeed();

        initialScale = transform.localScale;
        bobPhase = Random.Range(0f, Mathf.PI * 2f);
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
        if (consumed) return;

        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded)
        {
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
        if (LightOreGameManager.Instance == null) return;

        LimenMiner targetLimen = LightOreGameManager.Instance.GetClosestLivingLimen(transform.position);
        if (targetLimen == null) return;

        Vector3 targetPos = targetLimen.transform.position + Vector3.up * 0.4f;
        Vector3 toTarget = targetPos - transform.position;
        float distance = toTarget.magnitude;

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
    }

    private void Banish()
    {
        if (consumed) return;
        consumed = true;
        grabOwner = null;
        grabAnchor = null;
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
        float drainAmount = Random.Range(minLightDrain, maxLightDrain);
        limen.DrainLight(drainAmount);
        Destroy(gameObject);
    }
}