using UnityEngine;

[RequireComponent(typeof(Collider), typeof(Rigidbody))]
public class HeldLightOre : MonoBehaviour
{
    private HandLightOreFeeder ownerFeeder;
    private bool consumed = false;

    void Awake()
    {
        Collider col = GetComponent<Collider>();
        col.isTrigger = true;

        Rigidbody rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
    }

    public void Initialize(HandLightOreFeeder feeder)
    {
        ownerFeeder = feeder;
        consumed = false;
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
        if (consumed) return;

        LimenMiner limen = other.GetComponentInParent<LimenMiner>();
        if (limen == null || limen.IsDead) return;

        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.TryConsumeLightOre(1))
        {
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
    }
}