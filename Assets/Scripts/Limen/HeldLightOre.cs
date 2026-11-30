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

        // Kinematic Rigidbody ensures OnTriggerEnter fires reliably against Limen colliders
        Rigidbody rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    public void Initialize(HandLightOreFeeder feeder)
    {
        ownerFeeder = feeder;
    }

    void OnTriggerEnter(Collider other)
    {
        if (consumed) return;

        LimenMiner limen = other.GetComponentInParent<LimenMiner>();
        if (limen == null || limen.IsDead) return;

        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.TryConsumeLightOre(1))
        {
            consumed = true;
            limen.FeedLightOre();
            ownerFeeder?.NotifyOreConsumed();
            Destroy(gameObject);
        }
    }
}