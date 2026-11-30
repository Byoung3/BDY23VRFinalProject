using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class LimenMiner : MonoBehaviour
{
    private static readonly List<LimenMiner> activeLimens = new List<LimenMiner>();

    [Header("Movement & Rotation")]
    public float walkSpeed = 3.6f;
    public float climbSpeed = 3.4f;
    public float stepHopForce = 4.2f;
    public float turnSpeed = 720f;
    public float standOffDistance = 1.55f;
    public float aboveBlockReachBonus = 1.1f;
    public float pollInterval = 0.15f;
    public float maxChaseTime = 12f;

    [Header("Wall, Climb & Ground Checks")]
    public float wallCheckDistance = 0.65f;
    public float groundCheckDistance = 0.65f;
    public float hopCooldown = 0.45f;
    public float maxClimbHeightAboveStart = 10f;
    public LayerMask solidCollisionMask = ~0;

    [Header("Mining Durations (Seconds)")]
    public float dirtMineTime = 0.5f;
    public float stoneyDirtMineTime = 1f;
    public float stoneMineTime = 1.5f;
    public float lightOreMineTime = 1.2f;
    public float trophyMineTime = 2f;

    [Header("Mining Animation (Optional)")]
    public Animator animator;
    public string miningBoolParameter = "IsMining";

    [Header("Point Light & Life")]
    public Light limenLight;
    public float maxLightLife = 60f;
    public float lightRestoreAmount = 30f;
    public float maxLightIntensity = 3f;
    public float minDimIntensity = 0.2f;
    public Color healthyLightColor = new Color(1f, 0.92f, 0.72f);
    public Color dyingLightColor = Color.red;
    public bool turnOffLightOnDeath = false;

    [Header("Death Visuals")]
    public float destroyDelayOnDeath = 0f;
    public GameObject deathEffectPrefab;

    [HideInInspector]
    public bool isBusy = false;

    public bool IsDead { get; private set; } = false;

    private Rigidbody rb;
    private Collider col;
    private float pollTimer = 0f;
    private float hopTimer = 0f;
    private int miningBoolHash;
    private bool hasMiningParam = false;

    private float currentLightLife;
    private bool hasActiveTarget = false;
    private VoxelSelectionQueue.SelectedVoxel activeTarget;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        col.isTrigger = false;

        rb.useGravity = true;
        rb.isKinematic = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (limenLight == null)
        {
            limenLight = GetComponentInChildren<Light>();
        }

        if (animator != null && !string.IsNullOrEmpty(miningBoolParameter))
        {
            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.name == miningBoolParameter && param.type == AnimatorControllerParameterType.Bool)
                {
                    miningBoolHash = Animator.StringToHash(miningBoolParameter);
                    hasMiningParam = true;
                    break;
                }
            }
        }

        currentLightLife = maxLightLife;
        UpdateLightVisuals();
    }

    void OnEnable()
    {
        if (!activeLimens.Contains(this))
        {
            activeLimens.Add(this);
        }

        SyncLimenCollisions();
    }

    void OnDisable()
    {
        activeLimens.Remove(this);
    }

    void Start()
    {
        SyncLimenCollisions();

        if (LightOreGameManager.Instance != null)
        {
            LightOreGameManager.Instance.RegisterLimen(this);
        }
    }

    private void SyncLimenCollisions()
    {
        if (col == null) return;

        for (int i = activeLimens.Count - 1; i >= 0; i--)
        {
            LimenMiner other = activeLimens[i];
            if (other == null)
            {
                activeLimens.RemoveAt(i);
                continue;
            }

            if (other != this && other.col != null)
            {
                Physics.IgnoreCollision(col, other.col, true);
                Physics.IgnoreCollision(other.col, col, true);
            }
        }
    }

    void Update()
    {
        if (IsDead) return;
        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded) return;

        hopTimer = Mathf.Max(0f, hopTimer - Time.deltaTime);

        if (transform.position.y < 0.5f)
        {
            rb.useGravity = true;
            rb.linearVelocity = Vector3.zero;
            rb.position = new Vector3(transform.position.x, 2.0f, transform.position.z);
        }

        currentLightLife = Mathf.Max(0f, currentLightLife - Time.deltaTime);
        UpdateLightVisuals();

        if (currentLightLife <= 0f)
        {
            Die();
            return;
        }

        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameOver)
            return;

        if (isBusy || VoxelSelectionQueue.Instance == null) return;

        pollTimer += Time.deltaTime;
        if (pollTimer < pollInterval) return;
        pollTimer = 0f;

        if (VoxelSelectionQueue.Instance.TryClaimClosestVoxel(rb.position, out VoxelSelectionQueue.SelectedVoxel target))
        {
            StartCoroutine(WalkAndMineRoutine(target));
        }
    }

    public bool FeedLightOre()
    {
        if (IsDead) return false;

        currentLightLife = Mathf.Min(maxLightLife, currentLightLife + lightRestoreAmount);
        UpdateLightVisuals();
        return true;
    }

    private void UpdateLightVisuals()
    {
        if (limenLight == null) return;

        float normalizedLife = maxLightLife > 0f ? Mathf.Clamp01(currentLightLife / maxLightLife) : 0f;
        limenLight.intensity = Mathf.Lerp(minDimIntensity, maxLightIntensity, normalizedLife);
        limenLight.color = Color.Lerp(dyingLightColor, healthyLightColor, normalizedLife);
    }

    private void Die()
    {
        if (IsDead) return;

        IsDead = true;
        isBusy = true;
        StopAllCoroutines();
        SetMiningAnimation(false);

        if (rb != null)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            rb.useGravity = true;
        }

        if (hasActiveTarget && VoxelSelectionQueue.Instance != null)
        {
            VoxelSelectionQueue.Instance.ReleaseClaim(activeTarget.chunk, activeTarget.coords);
            hasActiveTarget = false;
        }

        if (limenLight != null)
        {
            limenLight.intensity = minDimIntensity;
            limenLight.color = dyingLightColor;
            if (turnOffLightOnDeath)
            {
                limenLight.enabled = false;
            }
        }

        if (deathEffectPrefab != null)
        {
            Instantiate(deathEffectPrefab, transform.position, Quaternion.identity);
        }

        if (LightOreGameManager.Instance != null)
        {
            LightOreGameManager.Instance.NotifyLimenDied(this);
        }

        if (destroyDelayOnDeath > 0f)
        {
            Destroy(gameObject, destroyDelayOnDeath);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private float GetMiningDuration(BlockType type)
    {
        switch (type)
        {
            case BlockType.Dirt:
                return dirtMineTime;
            case BlockType.StoneyDirt:
                return stoneyDirtMineTime;
            case BlockType.Stone:
                return stoneMineTime;
            case BlockType.LightOre:
                return lightOreMineTime;
            case BlockType.Trophy:
                return trophyMineTime;
            case BlockType.Bedrock:
            case BlockType.Air:
            default:
                return -1f;
        }
    }

    private bool IsSolidTerrainHit(RaycastHit hit)
    {
        if (hit.collider.GetComponentInParent<LimenMiner>() != null)
        {
            return false;
        }
        return true;
    }

    private bool IsGrounded()
    {
        Vector3 origin = col != null ? col.bounds.center : transform.position;
        float halfHeight = col != null ? col.bounds.extents.y : 0.4f;
        RaycastHit[] hits = Physics.SphereCastAll(origin, 0.18f, Vector3.down, halfHeight + groundCheckDistance, solidCollisionMask, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (IsSolidTerrainHit(hit))
            {
                return true;
            }
        }
        return false;
    }

    private bool IsBlockedAhead(Vector3 horizontalDir, float checkDist)
    {
        if (horizontalDir.sqrMagnitude < 0.0001f) return false;
        Vector3 origin = col != null ? col.bounds.center : (transform.position + Vector3.up * 0.4f);
        float radius = col != null ? Mathf.Max(0.15f, Mathf.Min(col.bounds.extents.x, col.bounds.extents.z) * 0.75f) : 0.22f;
        RaycastHit[] hits = Physics.SphereCastAll(origin, radius, horizontalDir.normalized, checkDist, solidCollisionMask, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (IsSolidTerrainHit(hit))
            {
                return true;
            }
        }
        return false;
    }

    private bool CanClimbUpward()
    {
        Vector3 origin = col != null ? new Vector3(col.bounds.center.x, col.bounds.max.y, col.bounds.center.z) : (transform.position + Vector3.up * 0.6f);
        float radius = col != null ? Mathf.Max(0.15f, Mathf.Min(col.bounds.extents.x, col.bounds.extents.z) * 0.7f) : 0.2f;
        RaycastHit[] hits = Physics.SphereCastAll(origin, radius, Vector3.up, 0.35f, solidCollisionMask, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (IsSolidTerrainHit(hit))
            {
                return false;
            }
        }
        return true;
    }

    private bool IsWithinMiningRange(Vector3 targetWorldPos)
    {
        Vector3 toBlock = targetWorldPos - transform.position;
        float horizontalDist = new Vector3(toBlock.x, 0f, toBlock.z).magnitude;
        float verticalDiff = toBlock.y;
        float dist3D = toBlock.magnitude;

        if (dist3D <= standOffDistance + aboveBlockReachBonus && Mathf.Abs(verticalDiff) <= 3.2f)
        {
            return true;
        }

        return horizontalDist <= standOffDistance + 0.5f && Mathf.Abs(verticalDiff) <= 2.6f;
    }

    private Vector3 ChooseWalkDirection(Vector3 targetWorldPos)
    {
        Vector3 toTargetFlat = targetWorldPos - transform.position;
        toTargetFlat.y = 0f;
        if (toTargetFlat.sqrMagnitude < 0.0001f) return Vector3.zero;

        Vector3 desiredDir = toTargetFlat.normalized;
        if (!IsBlockedAhead(desiredDir, wallCheckDistance))
        {
            return desiredDir;
        }

        float[] testAngles = { 45f, -45f, 90f, -90f };
        foreach (float angle in testAngles)
        {
            Vector3 candidate = Quaternion.AngleAxis(angle, Vector3.up) * desiredDir;
            candidate.y = 0f;
            candidate.Normalize();

            if (!IsBlockedAhead(candidate, wallCheckDistance))
            {
                return candidate;
            }
        }

        return desiredDir;
    }

    private void RotateToward(Vector3 targetWorldPos, float deltaTime)
    {
        Vector3 direction = targetWorldPos - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;

        Quaternion desiredRot = Quaternion.LookRotation(direction.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredRot, turnSpeed * deltaTime);
    }

    private void SetMiningAnimation(bool active)
    {
        if (animator != null && hasMiningParam)
        {
            animator.SetBool(miningBoolHash, active);
        }
    }

    private IEnumerator WalkAndMineRoutine(VoxelSelectionQueue.SelectedVoxel target)
    {
        isBusy = true;
        hasActiveTarget = true;
        activeTarget = target;
        SetMiningAnimation(false);

        float startY = transform.position.y;
        float chaseElapsed = 0f;
        bool reachedTarget = false;
        bool isClimbing = false;

        while (chaseElapsed < maxChaseTime)
        {
            yield return new WaitForFixedUpdate();
            chaseElapsed += Time.fixedDeltaTime;

            if (IsDead || target.chunk == null || target.chunk.Data == null)
            {
                break;
            }

            BlockType currentType = target.chunk.Data.map[target.coords.x, target.coords.y, target.coords.z];
            if (currentType == BlockType.Air || currentType == BlockType.Bedrock)
            {
                break;
            }

            if (IsWithinMiningRange(target.worldCenter))
            {
                reachedTarget = true;
                break;
            }

            Vector3 moveDir = ChooseWalkDirection(target.worldCenter);
            RotateToward(target.worldCenter, Time.fixedDeltaTime);

            bool blocked = IsBlockedAhead(moveDir, wallCheckDistance);
            bool canClimbHigher = (transform.position.y - startY) < maxClimbHeightAboveStart
                                  && target.worldCenter.y >= transform.position.y - 1.0f
                                  && CanClimbUpward();

            if (blocked && canClimbHigher)
            {
                isClimbing = true;
                rb.useGravity = false;
                rb.linearVelocity = new Vector3(moveDir.x * walkSpeed * 0.4f, climbSpeed, moveDir.z * walkSpeed * 0.4f);
            }
            else if (blocked)
            {
                isClimbing = false;
                rb.useGravity = true;

                if (IsGrounded() && hopTimer <= 0f && CanClimbUpward())
                {
                    rb.linearVelocity = new Vector3(moveDir.x * walkSpeed * 0.85f, stepHopForce, moveDir.z * walkSpeed * 0.85f);
                    hopTimer = hopCooldown;
                }
                else
                {
                    rb.linearVelocity = new Vector3(moveDir.x * walkSpeed * 0.7f, rb.linearVelocity.y, moveDir.z * walkSpeed * 0.7f);
                }
            }
            else
            {
                if (isClimbing)
                {
                    isClimbing = false;
                    rb.useGravity = true;
                    rb.linearVelocity = new Vector3(moveDir.x * walkSpeed, Mathf.Max(0.5f, rb.linearVelocity.y), moveDir.z * walkSpeed);
                }
                else
                {
                    rb.useGravity = true;
                    rb.linearVelocity = new Vector3(moveDir.x * walkSpeed, rb.linearVelocity.y, moveDir.z * walkSpeed);
                }
            }
        }

        rb.useGravity = true;
        rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);

        if (!IsDead && reachedTarget && target.chunk != null && target.chunk.Data != null)
        {
            Vector3 lookDir = target.worldCenter - transform.position;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            }

            BlockType blockToMine = target.chunk.Data.map[target.coords.x, target.coords.y, target.coords.z];
            float mineDuration = GetMiningDuration(blockToMine);

            if (mineDuration >= 0f && blockToMine != BlockType.Bedrock && blockToMine != BlockType.Air)
            {
                SetMiningAnimation(true);

                float elapsed = 0f;
                float soundTimer = 0f;
                bool canceled = false;

                while (elapsed < mineDuration)
                {
                    if (IsDead || (VoxelSelectionQueue.Instance != null && !VoxelSelectionQueue.Instance.IsSelected(target.chunk, target.coords)))
                    {
                        canceled = true;
                        break;
                    }

                    soundTimer -= Time.deltaTime;
                    if (soundTimer <= 0f)
                    {
                        if (AudioManager.Instance != null)
                        {
                            AudioManager.Instance.PlayMining();
                        }
                        soundTimer = 0.35f;
                    }

                    RotateToward(target.worldCenter, Time.deltaTime);
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                SetMiningAnimation(false);

                if (!IsDead && !canceled && elapsed >= mineDuration && target.chunk != null && target.chunk.Data != null)
                {
                    BlockType finalType = target.chunk.Data.map[target.coords.x, target.coords.y, target.coords.z];
                    if (finalType != BlockType.Air && finalType != BlockType.Bedrock)
                    {
                        target.chunk.ModifyBlock(target.coords.x, target.coords.y, target.coords.z, BlockType.Air);

                        if (finalType == BlockType.LightOre && LightOreGameManager.Instance != null)
                        {
                            LightOreGameManager.Instance.AddLightOre(1);
                        }
                        else if (finalType == BlockType.Trophy)
                        {
                            if (TrophyTarget.Instance != null)
                            {
                                TrophyTarget.Instance.OnMined();
                            }
                            if (LightOreGameManager.Instance != null)
                            {
                                LightOreGameManager.Instance.TriggerWin();
                            }
                        }

                        if (VoxelSelectionQueue.Instance != null)
                        {
                            VoxelSelectionQueue.Instance.RemoveVoxel(target.chunk, target.coords);
                        }
                    }
                }
                else if (VoxelSelectionQueue.Instance != null)
                {
                    VoxelSelectionQueue.Instance.ReleaseClaim(target.chunk, target.coords);
                }
            }
            else if (VoxelSelectionQueue.Instance != null)
            {
                VoxelSelectionQueue.Instance.RemoveVoxel(target.chunk, target.coords);
            }
        }
        else if (VoxelSelectionQueue.Instance != null)
        {
            VoxelSelectionQueue.Instance.ReleaseClaim(target.chunk, target.coords);
        }

        hasActiveTarget = false;
        SetMiningAnimation(false);
        isBusy = false;
    }

    public void DrainLight(float amount)
    {
        if (IsDead || amount <= 0f) return;

        currentLightLife = Mathf.Max(0f, currentLightLife - amount);
        UpdateLightVisuals();

        if (currentLightLife <= 0f)
        {
            Die();
        }
    }
}