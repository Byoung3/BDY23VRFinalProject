using UnityEngine;

[RequireComponent(typeof(Collider), typeof(Rigidbody))]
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

    private Vector3 initialScale;
    private float squeezeTimer = 0f;
    private float bobPhase;
    private bool consumed = false;

    void Awake()
    {
        Collider col = GetComponent<Collider>();
        col.isTrigger = true;

        Rigidbody rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        float minSpeed = Mathf.Min(minFloatSpeed, maxFloatSpeed);
        float maxSpeed = Mathf.Max(minFloatSpeed, maxFloatSpeed);
        CurrentFloatSpeed = Random.Range(minSpeed, maxSpeed);

        initialScale = transform.localScale;
        bobPhase = Random.Range(0f, Mathf.PI * 2f);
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
            float progress = Mathf.Clamp01(squeezeTimer / squeezeDuration);

            // Pinches X and Z down to 0 while elongating Y until the ghost vanishes
            float xzMultiplier = Mathf.Lerp(1f, 0f, progress);
            float yMultiplier = Mathf.Lerp(1f, maxStretchY, progress);

            transform.localScale = new Vector3(
                initialScale.x * xzMultiplier,
                initialScale.y * yMultiplier,
                initialScale.z * xzMultiplier
            );

            transform.localPosition = Random.insideUnitSphere * (squeezeJitter * progress);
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

    public bool TryGrab(Transform handAnchor)
    {
        if (consumed || IsGrabbed) return false;

        IsGrabbed = true;
        squeezeTimer = 0f;
        transform.SetParent(handAnchor);
        transform.localPosition = Vector3.zero;
        return true;
    }

    public void UpdateSqueeze(float deltaTime)
    {
        if (!IsGrabbed || consumed) return;

        squeezeTimer += deltaTime;
        if (squeezeTimer >= squeezeDuration)
        {
            Banish();
        }
    }

    public void Release()
    {
        if (!IsGrabbed || consumed) return;

        IsGrabbed = false;
        squeezeTimer = 0f;
        transform.SetParent(null);
        transform.localScale = initialScale;
    }

    private void Banish()
    {
        if (consumed) return;
        consumed = true;
        Destroy(gameObject);
    }

    void OnTriggerEnter(Collider other)
    {
        if (consumed || IsGrabbed) return;

        LimenMiner limen = other.GetComponentInParent<LimenMiner>();
        if (limen == null || limen.IsDead) return;

        consumed = true;
        float drainAmount = Random.Range(minLightDrain, maxLightDrain);
        limen.DrainLight(drainAmount);
        Destroy(gameObject);
    }
}