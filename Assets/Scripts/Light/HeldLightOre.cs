using UnityEngine;

[RequireComponent(typeof(Collider), typeof(Rigidbody))]
public class HeldLightOre : MonoBehaviour
{
    [Header("Feeding Settings")]
    [Min(1)] public int oreCost = 1;
    [Tooltip("If true, prevents feeding a Limen that is currently grabbed by a controller.")]
    public bool ignoreGrabbedLimens = false;

    private HandLightOreFeeder ownerFeeder;
    private Collider cachedCollider;
    private Rigidbody cachedRigidbody;
    private bool consumed = false;

    void Awake()
    {
        cachedCollider = GetComponent<Collider>();
        cachedRigidbody = GetComponent<Rigidbody>();

        ConfigurePhysics();
    }

    void OnEnable()
    {
        consumed = false;
        ConfigurePhysics();
    }

    private void ConfigurePhysics()
    {
        if (cachedCollider != null)
        {
            cachedCollider.isTrigger = true;
        }

        Collider[] childColliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < childColliders.Length; i++)
        {
            if (childColliders[i] != null)
            {
                childColliders[i].isTrigger = true;
            }
        }

        if (cachedRigidbody != null)
        {
            cachedRigidbody.isKinematic = true;
            cachedRigidbody.useGravity = false;
            cachedRigidbody.linearVelocity = Vector3.zero;
            cachedRigidbody.angularVelocity = Vector3.zero;
            cachedRigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
        }
    }

    public void Initialize(HandLightOreFeeder feeder)
    {
        ownerFeeder = feeder;
        consumed = false;
        ConfigurePhysics();
    }

    void OnTriggerEnter(Collider other)
    {
        TryFeedLimen(other);
    }

    void OnTriggerStay(Collider other)
    {
        TryFeedLimen(other);
    }

    private void TryFeedLimen(Collider other)
    {
        if (consumed || other == null) return;

        if (LightOreGameManager.Instance == null || LightOreGameManager.Instance.IsGameEnded)
            return;

        LimenMiner limen = other.GetComponentInParent<LimenMiner>();
        if (limen == null || limen.IsDead) return;

        if (ignoreGrabbedLimens && limen.IsGrabbed) return;

        int cost = Mathf.Max(1, oreCost);
        if (!LightOreGameManager.Instance.TryConsumeLightOre(cost)) return;

        consumed = true;
        limen.FeedLightOre();

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayFeedOre();
        }

        if (ownerFeeder != null)
        {
            ownerFeeder.NotifyOreConsumed();
        }

        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (!consumed && ownerFeeder != null)
        {
            ownerFeeder.NotifyOreConsumed();
        }
        ownerFeeder = null;
    }
}