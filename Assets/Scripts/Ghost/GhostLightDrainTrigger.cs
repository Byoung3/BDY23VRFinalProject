// Add this helper or put OnTriggerEnter on a child trigger object forwarding to GhostEnemy:
using UnityEngine;

public class GhostLightDrainTrigger : MonoBehaviour
{
    public GhostEnemy ghost;
    public float lightDrainAmount = 20f;
    public bool destroyGhostOnDrain = true;

    void Awake()
    {
        if (ghost == null)
        {
            ghost = GetComponentInParent<GhostEnemy>();
        }

        Collider col = GetComponent<Collider>();
        if (col != null && !(col is CharacterController))
        {
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        LimenMiner limen = other.GetComponentInParent<LimenMiner>();
        if (limen == null || limen.IsDead) return;

        limen.DrainLight(lightDrainAmount);

        if (destroyGhostOnDrain && ghost != null)
        {
            Destroy(ghost.gameObject);
        }
    }
}