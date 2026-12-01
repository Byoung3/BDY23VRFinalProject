using UnityEngine;

public class GhostLightDrainTrigger : MonoBehaviour
{
    public GhostEnemy ghost;
    public float lightDrainAmount = 20f;
    public bool destroyGhostOnDrain = true;

    private bool triggered = false;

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
        if (triggered) return;
        if (ghost != null && ghost.IsGrabbed) return;

        LimenMiner limen = other.GetComponentInParent<LimenMiner>();
        if (limen == null || limen.IsDead) return;

        triggered = true;
        limen.DrainLight(lightDrainAmount);

        if (destroyGhostOnDrain && ghost != null)
        {
            Destroy(ghost.gameObject);
        }
        else if (destroyGhostOnDrain)
        {
            Destroy(gameObject);
        }
    }
}