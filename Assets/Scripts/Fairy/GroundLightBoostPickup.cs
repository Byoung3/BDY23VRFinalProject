using UnityEngine;

[RequireComponent(typeof(Collider), typeof(Rigidbody))]
public class GroundLightBoostPickup : MonoBehaviour
{
    [Header("Light Boost")]
    public float lightBoostAmount = 30f;

    [Header("Ground Flight Movement")]
    public float moveSpeed = 3.5f;
    public float turnSpeed = 6f;
    public float waypointArriveDistance = 0.6f;
    public float pickTargetInterval = 2.5f;
    public int maxSampleAttempts = 25;

    [Header("Follow Particles")]
    [Tooltip("Optional particle system on or near the pickup that follows it in world space.")]
    public ParticleSystem followParticles;
    public Vector3 particleLocalOffset = Vector3.zero;
    [Tooltip("When grabbed, detach particles and let active ones fade out instead of popping off abruptly.")]
    public bool detachParticlesOnGrab = true;
    public float detachedParticleDestroyDelay = 3f;

    [Header("Optional Direct Grab Tag")]
    [Tooltip("If non-empty, touching a collider with this tag also grabs the pickup.")]
    public string grabHandTag = "Hand";

    private Vector3 currentTargetPos;
    private float retargetTimer;
    private bool collected = false;

    void Awake()
    {
        Collider col = GetComponent<Collider>();
        col.isTrigger = true;

        Rigidbody rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        if (followParticles == null)
        {
            followParticles = GetComponentInChildren<ParticleSystem>();
        }
    }

    void Start()
    {
        currentTargetPos = FindRandomGroundTarget();
        SyncParticlesToPickup();
    }

    void Update()
    {
        if (collected) return;

        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded)
        {
            CleanupAndDestroy();
            return;
        }

        retargetTimer += Time.deltaTime;
        float dist = Vector3.Distance(transform.position, currentTargetPos);

        if (dist <= waypointArriveDistance || retargetTimer >= pickTargetInterval)
        {
            retargetTimer = 0f;
            currentTargetPos = FindRandomGroundTarget();
        }

        Vector3 desiredWorldPos = KeepPositionInGround(currentTargetPos);
        Vector3 toTarget = desiredWorldPos - transform.position;
        if (toTarget.sqrMagnitude > 0.0001f)
        {
            Vector3 moveDir = toTarget.normalized;
            transform.position += moveDir * (moveSpeed * Time.deltaTime);

            Quaternion lookRot = Quaternion.LookRotation(moveDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, turnSpeed * Time.deltaTime);
        }

        transform.position = KeepPositionInGround(transform.position);
        SyncParticlesToPickup();
    }

    private void SyncParticlesToPickup()
    {
        if (followParticles == null) return;

        // If the ParticleSystem is not parented under the pickup, keep its position synced each frame
        if (followParticles.transform.parent != transform)
        {
            followParticles.transform.position = transform.TransformPoint(particleLocalOffset);
            followParticles.transform.rotation = transform.rotation;
        }

        if (!followParticles.isPlaying)
        {
            followParticles.Play();
        }
    }

    private void CleanupAndDestroy()
    {
        if (followParticles != null)
        {
            if (detachParticlesOnGrab)
            {
                followParticles.transform.SetParent(null, true);
                followParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(followParticles.gameObject, detachedParticleDestroyDelay);
            }
            else
            {
                Destroy(followParticles.gameObject);
            }
        }

        Destroy(gameObject);
    }

    public bool TryGrab()
    {
        if (collected) return false;
        collected = true;

        if (LightOreGameManager.Instance != null)
        {
            LightOreGameManager.Instance.BoostAllLivingLimensLight(lightBoostAmount);
        }

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance?.PlaySfxAtPosition(AudioManager.Instance.fairyBoostClip, transform.position);
        }

        CleanupAndDestroy();
        return true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (collected || string.IsNullOrEmpty(grabHandTag)) return;

        if (other.CompareTag(grabHandTag))
        {
            TryGrab();
        }
    }

    private Vector3 KeepPositionInGround(Vector3 candidatePos)
    {
        WorldGenerator gen = WorldGenerator.Instance;
        if (gen == null) return candidatePos;

        Vector3 localPos = gen.transform.InverseTransformPoint(candidatePos);
        int maxX = gen.worldSizeX * ChunkData.Width - 2;
        int maxZ = gen.worldSizeZ * ChunkData.Depth - 2;

        localPos.x = Mathf.Clamp(localPos.x, 1.5f, Mathf.Max(2f, maxX));
        localPos.z = Mathf.Clamp(localPos.z, 1.5f, Mathf.Max(2f, maxZ));
        localPos.y = Mathf.Clamp(localPos.y, 1.5f, ChunkData.Height - 3f);

        int wx = Mathf.FloorToInt(localPos.x);
        int wy = Mathf.FloorToInt(localPos.y);
        int wz = Mathf.FloorToInt(localPos.z);

        // If outside solid ground, drop down toward solid ground below
        if (!gen.IsSolidGroundVoxel(wx, wy, wz))
        {
            for (int y = wy; y >= 1; y--)
            {
                if (gen.IsSolidGroundVoxel(wx, y, wz))
                {
                    localPos.y = y + 0.5f;
                    break;
                }
            }
        }

        return gen.transform.TransformPoint(localPos);
    }

    public Vector3 FindRandomGroundTarget()
    {
        WorldGenerator gen = WorldGenerator.Instance;
        if (gen == null)
        {
            return transform.position + Random.insideUnitSphere * 3f;
        }

        if (gen.TryGetRandomGroundWorldPosition(maxSampleAttempts, out Vector3 groundPos))
        {
            return groundPos;
        }

        return KeepPositionInGround(transform.position);
    }
}