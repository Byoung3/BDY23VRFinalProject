using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class LimenMiner : MonoBehaviour
{
    private static readonly List<LimenMiner> activeLimens = new List<LimenMiner>();
    private static PhysicsMaterial zeroFrictionMaterial;

    [Header("Movement & Rotation")]
    public float walkSpeed = 3.6f;
    public float climbSpeed = 3.4f;
    public float stepHopForce = 4.2f;
    public float cornerLipLiftVelocity = 1.1f;
    public float turnSpeed = 720f;
    public float standOffDistance = 1.55f;
    public float aboveBlockReachBonus = 1.1f;
    [Tooltip("Extra reach allowance when climbing on a wall below/beside a target block.")]
    public float wallClimbMiningReachBonus = 0.65f;
    public float pollInterval = 0.15f;
    public float maxChaseTime = 12f;
    [Tooltip("Max seconds spent continuously climbing before breaking out of climb mode.")]
    public float maxContinuousClimbTime = 1.6f;
    [Tooltip("Max seconds with almost no movement progress before releasing a stuck target.")]
    public float maxStuckTime = 2.0f;
    public float stuckMoveEpsilon = 0.12f;
    [Tooltip("How fast horizontal velocity blends toward target velocity to prevent corner snap/jitter.")]
    public float velocityAccel = 24f;
    [Tooltip("How quickly horizontal drift is damped when idle or not actively moving.")]
    public float idleDamping = 28f;
    [Tooltip("Seconds to hold a chosen corner-steering direction before re-evaluating.")]
    public float cornerLockDuration = 0.25f;
    [Tooltip("Seconds to stay committed to climbing once a climbable wall is engaged.")]
    public float climbCommitDuration = 0.35f;

    [Header("Wall, Corner, Climb & Ground Checks")]
    public float wallCheckDistance = 0.65f;
    public float groundCheckDistance = 0.65f;
    public float hopCooldown = 0.45f;
    public float maxClimbHeightAboveStart = 10f;
    public LayerMask solidCollisionMask = ~0;

    [Header("VR Grab & Joystick Push/Pull")]
    [Tooltip("Optional right-controller joystick (Vector2) action. If unassigned, LimenGrabController can pass input directly.")]
    public InputActionProperty rightJoystickAction;
    public float joystickMoveSpeed = 3.5f;
    [Range(0f, 0.5f)] public float joystickDeadzone = 0.15f;
    [Min(0.2f)] public float minGrabDistance = 0.75f;
    [Min(0.5f)] public float maxGrabDistance = 8.0f;
    [Tooltip("Max distance per step when sweeping to prevent tunneling at high speed.")]
    [Min(0.02f)] public float maxSweepStepDistance = 0.15f;
    [Tooltip("Small clearance kept in front of solid blocks/walls when moved.")]
    [Min(0.005f)] public float collisionSkinWidth = 0.03f;

    [Header("Mining Durations (Seconds)")]
    public float dirtMineTime = 0.5f;
    public float stoneyDirtMineTime = 1f;
    public float stoneMineTime = 1.5f;
    public float lightOreMineTime = 1.2f;
    public float upgradeNodeMineTime = 1.5f;
    public float trophyMineTime = 2f;

    [Header("Animation (Optional)")]
    public Animator animator;
    public string walkingBoolParameter = "IsWalking";
    public string miningBoolParameter = "IsMining";
    public string climbingBoolParameter = "IsClimbing";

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
    public bool IsGrabbed { get; private set; } = false;

    private Rigidbody rb;
    private Collider col;
    private float pollTimer = 0f;
    private float hopTimer = 0f;
    private int walkingBoolHash;
    private bool hasWalkingParam = false;
    private int miningBoolHash;
    private bool hasMiningParam = false;
    private int climbingBoolHash;
    private bool hasClimbingParam = false;

    private float currentLightLife;
    private bool hasActiveTarget = false;
    private VoxelSelectionQueue.SelectedVoxel activeTarget;

    private Vector3 lockedDetourDir = Vector3.zero;
    private float detourLockTimer = 0f;
    private int preferredTurnSign = 1;
    private float climbCommitTimer = 0f;

    private Vector3 queuedHorizVel = Vector3.zero;
    private bool hasQueuedVertVel = false;
    private float queuedVertVel = 0f;
    private bool hasQueuedMoveCommand = false;

    private Transform grabOrigin;
    private float currentGrabDistance;
    private float externalJoystickY = 0f;
    private bool hasExternalJoystickInput = false;

    public float CurrentLightLife => currentLightLife;
    public float MaxLightLife => maxLightLife;
    public float CurrentLightNormalized => maxLightLife > 0f
        ? Mathf.Clamp01(currentLightLife / maxLightLife)
        : 0f;

    // 0 = full/satisfied, 1 = completely hungry (0 light life remaining)
    public float HungerNormalized => 1f - CurrentLightNormalized;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        col.isTrigger = false;

        ApplyZeroFrictionMaterial();

        rb.useGravity = true;
        rb.isKinematic = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.angularVelocity = Vector3.zero;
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

        if (animator != null)
        {
            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.type != AnimatorControllerParameterType.Bool)
                    continue;

                if (!string.IsNullOrEmpty(walkingBoolParameter) && param.name == walkingBoolParameter)
                {
                    walkingBoolHash = Animator.StringToHash(walkingBoolParameter);
                    hasWalkingParam = true;
                }
                else if (!string.IsNullOrEmpty(miningBoolParameter) && param.name == miningBoolParameter)
                {
                    miningBoolHash = Animator.StringToHash(miningBoolParameter);
                    hasMiningParam = true;
                }
                else if (!string.IsNullOrEmpty(climbingBoolParameter) && param.name == climbingBoolParameter)
                {
                    climbingBoolHash = Animator.StringToHash(climbingBoolParameter);
                    hasClimbingParam = true;
                }
            }
        }

        currentLightLife = maxLightLife;
        UpdateLightVisuals();
    }

    private void ApplyZeroFrictionMaterial()
    {
        if (col == null) return;

        if (zeroFrictionMaterial == null)
        {
            zeroFrictionMaterial = new PhysicsMaterial("LimenZeroFriction");
            zeroFrictionMaterial.dynamicFriction = 0f;
            zeroFrictionMaterial.staticFriction = 0f;
            zeroFrictionMaterial.bounciness = 0f;
            zeroFrictionMaterial.frictionCombine = PhysicsMaterialCombine.Minimum;
            zeroFrictionMaterial.bounceCombine = PhysicsMaterialCombine.Minimum;
        }

        col.material = zeroFrictionMaterial;
    }

    void OnEnable()
    {
        if (!activeLimens.Contains(this))
        {
            activeLimens.Add(this);
        }

        if (rightJoystickAction.action != null && !rightJoystickAction.action.enabled)
        {
            rightJoystickAction.action.Enable();
        }

        SyncLimenCollisions();
    }

    void OnDisable()
    {
        activeLimens.Remove(this);
        if (IsGrabbed)
        {
            ReleaseGrab();
        }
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

    public bool TryBeginGrab(Transform originTransform)
    {
        if (IsDead || originTransform == null) return false;
        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded) return false;

        grabOrigin = originTransform;
        float minD = Mathf.Max(0.1f, minGrabDistance);
        float maxD = Mathf.Max(minD, maxGrabDistance);
        currentGrabDistance = Mathf.Clamp(Vector3.Distance(grabOrigin.position, transform.position), minD, maxD);

        IsGrabbed = true;
        isBusy = true;
        StopAllCoroutines();
        ClearMoveCommand();
        ResetDetourLock();
        climbCommitTimer = 0f;
        ForceIdleAnimation();

        if (hasActiveTarget && VoxelSelectionQueue.Instance != null)
        {
            VoxelSelectionQueue.Instance.ReleaseClaim(activeTarget.chunk, activeTarget.coords);
            hasActiveTarget = false;
        }

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.useGravity = false;
            rb.isKinematic = true;
        }

        return true;
    }

    public void SetGrabForwardInput(float forwardBackwardAxis)
    {
        externalJoystickY = forwardBackwardAxis;
        hasExternalJoystickInput = true;
    }

    public void ReleaseGrab()
    {
        if (!IsGrabbed) return;

        IsGrabbed = false;
        grabOrigin = null;
        hasExternalJoystickInput = false;
        externalJoystickY = 0f;
        ForceIdleAnimation();

        if (rb != null && !IsDead)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        if (!IsDead)
        {
            isBusy = false;
            pollTimer = pollInterval;
        }
    }

    private float ReadForwardJoystickAxis()
    {
        if (hasExternalJoystickInput)
        {
            hasExternalJoystickInput = false;
            return externalJoystickY;
        }

        if (rightJoystickAction.action != null)
        {
            return rightJoystickAction.action.ReadValue<Vector2>().y;
        }

        return 0f;
    }

    private void UpdateGrabbedMovement()
    {
        ForceIdleAnimation();

        if (grabOrigin == null)
        {
            ReleaseGrab();
            return;
        }

        float minD = Mathf.Max(0.1f, minGrabDistance);
        float maxD = Mathf.Max(minD, maxGrabDistance);

        float axisY = ReadForwardJoystickAxis();
        if (Mathf.Abs(axisY) > joystickDeadzone)
        {
            currentGrabDistance = Mathf.Clamp(
                currentGrabDistance + axisY * joystickMoveSpeed * Time.unscaledDeltaTime,
                minD,
                maxD
            );
        }

        Vector3 desiredPos = grabOrigin.position + grabOrigin.forward * currentGrabDistance;
        MoveSafelyToward(desiredPos);

        Vector3 lookDir = grabOrigin.position - transform.position;
        lookDir.y = 0f;
        if (lookDir.sqrMagnitude > 0.0001f)
        {
            Quaternion desiredRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredRot, turnSpeed * Time.unscaledDeltaTime);
        }
    }

    private void MoveSafelyToward(Vector3 desiredWorldPos)
    {
        Vector3 totalDelta = desiredWorldPos - transform.position;
        float totalDist = totalDelta.magnitude;
        if (totalDist <= 0.0001f) return;

        Vector3 moveDir = totalDelta / totalDist;
        float remaining = totalDist;
        float stepSize = Mathf.Max(0.01f, maxSweepStepDistance);

        while (remaining > 0.0001f)
        {
            float currentStep = Mathf.Min(stepSize, remaining);
            if (!StepMoveOnce(moveDir, currentStep))
            {
                break;
            }
            remaining -= currentStep;
        }
    }

    private bool StepMoveOnce(Vector3 dir, float dist)
    {
        if (dist <= 0.0001f) return false;

        Vector3 center = col != null ? col.bounds.center : transform.position;
        float radius = col != null
            ? Mathf.Max(0.12f, Mathf.Min(col.bounds.extents.x, col.bounds.extents.z) * 0.85f)
            : 0.25f;

        float allowedDist = dist;
        bool hitObstacle = false;

        RaycastHit[] hits = Physics.SphereCastAll(
            center,
            radius,
            dir,
            dist + collisionSkinWidth,
            solidCollisionMask,
            QueryTriggerInteraction.Ignore
        );

        foreach (RaycastHit hit in hits)
        {
            if (!IsSolidTerrainHit(hit)) continue;

            float safeDist = Mathf.Max(0f, hit.distance - collisionSkinWidth);
            if (safeDist < allowedDist)
            {
                allowedDist = safeDist;
            }
            hitObstacle = true;
        }

        if (allowedDist > 0.0001f)
        {
            Vector3 nextPos = transform.position + dir * allowedDist;
            if (rb != null && rb.isKinematic)
            {
                rb.MovePosition(nextPos);
            }
            transform.position = nextPos;
        }

        return !hitObstacle && allowedDist >= dist - 0.0001f;
    }

    private void QueueMoveVelocity(Vector3 horizVel, bool overrideVertVel, float vertVel)
    {
        queuedHorizVel = new Vector3(horizVel.x, 0f, horizVel.z);
        hasQueuedVertVel = overrideVertVel;
        queuedVertVel = vertVel;
        hasQueuedMoveCommand = true;
    }

    private void ClearMoveCommand()
    {
        queuedHorizVel = Vector3.zero;
        hasQueuedVertVel = false;
        queuedVertVel = 0f;
        hasQueuedMoveCommand = false;
    }

    void FixedUpdate()
    {
        if (rb == null || rb.isKinematic || IsGrabbed) return;

        rb.angularVelocity = Vector3.zero;

        bool gameEnded = LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded;
        bool gameOver = LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameOver;

        if (IsDead || gameEnded || gameOver || !isBusy || !hasQueuedMoveCommand)
        {
            ClearMoveCommand();
            ApplyIdleDriftDamping(Time.fixedDeltaTime);
            return;
        }

        Vector3 currentVel = rb.linearVelocity;
        Vector3 currentHoriz = new Vector3(currentVel.x, 0f, currentVel.z);
        Vector3 nextHoriz = Vector3.MoveTowards(currentHoriz, queuedHorizVel, velocityAccel * Time.fixedDeltaTime);
        float nextVert = hasQueuedVertVel ? queuedVertVel : currentVel.y;

        rb.linearVelocity = new Vector3(nextHoriz.x, nextVert, nextHoriz.z);
        ClearMoveCommand();
    }

    private void ApplyIdleDriftDamping(float deltaTime)
    {
        Vector3 currentVel = rb.linearVelocity;
        Vector3 flatVel = new Vector3(currentVel.x, 0f, currentVel.z);

        float blend = Mathf.Clamp01(idleDamping * deltaTime);
        Vector3 dampedFlat = Vector3.Lerp(flatVel, Vector3.zero, blend);

        if (dampedFlat.sqrMagnitude < 0.0004f)
        {
            dampedFlat = Vector3.zero;
        }

        rb.linearVelocity = new Vector3(dampedFlat.x, currentVel.y, dampedFlat.z);
    }

    void Update()
    {
        if (IsDead) return;
        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded)
        {
            if (IsGrabbed) ReleaseGrab();
            return;
        }

        if (IsGrabbed)
        {
            UpdateGrabbedMovement();
            return;
        }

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

    public void SetHungerNormalized(float hungerNormalized)
    {
        if (IsDead) return;

        float remaining = 1f - Mathf.Clamp01(hungerNormalized);
        currentLightLife = Mathf.Max(0f, remaining * maxLightLife);
        UpdateLightVisuals();

        if (currentLightLife <= 0f)
        {
            Die();
        }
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
        IsGrabbed = false;
        grabOrigin = null;
        isBusy = true;
        StopAllCoroutines();
        ClearMoveCommand();
        ForceIdleAnimation();
        ResetDetourLock();
        climbCommitTimer = 0f;

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            rb.angularVelocity = Vector3.zero;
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

    private float GetMiningDuration(BlockType blockType)
    {
        float baseDuration;
        switch (blockType)
        {
            case BlockType.Dirt:
                baseDuration = dirtMineTime;
                break;
            case BlockType.StoneyDirt:
                baseDuration = stoneyDirtMineTime;
                break;
            case BlockType.Stone:
                baseDuration = stoneMineTime;
                break;
            case BlockType.LightOre:
                baseDuration = lightOreMineTime;
                break;
            case BlockType.UpgradeNode:
                baseDuration = upgradeNodeMineTime;
                break;
            case BlockType.Trophy:
                baseDuration = trophyMineTime;
                break;
            default:
                baseDuration = 1.2f;
                break;
        }

        if (UpgradeManager.Instance != null)
        {
            return UpgradeManager.Instance.GetAdjustedMiningDuration(baseDuration);
        }

        return baseDuration;
    }

    private ChunkUpgradeNode FindMatchingUpgradeNode(ChunkController chunk, Vector3Int coords)
    {
        ChunkUpgradeNode[] allNodes = FindObjectsByType<ChunkUpgradeNode>(FindObjectsSortMode.None);
        for (int i = 0; i < allNodes.Length; i++)
        {
            if (allNodes[i] != null && allNodes[i].chunk == chunk && allNodes[i].coords == coords)
            {
                return allNodes[i];
            }
        }
        return null;
    }

    private bool IsSolidTerrainHit(RaycastHit hit)
    {
        if (hit.collider == col)
        {
            return false;
        }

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

        Vector3 dir = horizontalDir.normalized;
        float radius = col != null ? Mathf.Max(0.16f, Mathf.Min(col.bounds.extents.x, col.bounds.extents.z) * 0.7f) : 0.22f;

        float centerX = col != null ? col.bounds.center.x : transform.position.x;
        float centerZ = col != null ? col.bounds.center.z : transform.position.z;
        float lowY = col != null ? col.bounds.min.y + Mathf.Max(0.24f, col.bounds.size.y * 0.28f) : transform.position.y + 0.28f;
        float midY = col != null ? col.bounds.center.y : transform.position.y + 0.5f;
        float highY = col != null ? col.bounds.max.y - Mathf.Max(0.16f, col.bounds.size.y * 0.16f) : transform.position.y + 0.8f;

        Vector3[] origins =
        {
            new Vector3(centerX, lowY, centerZ),
            new Vector3(centerX, midY, centerZ),
            new Vector3(centerX, highY, centerZ)
        };

        foreach (Vector3 origin in origins)
        {
            RaycastHit[] hits = Physics.SphereCastAll(origin, radius, dir, checkDist, solidCollisionMask, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (IsSolidTerrainHit(hit))
                {
                    return true;
                }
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

    private bool IsWithinMiningRange(Vector3 targetWorldPos, bool isClimbing = false)
    {
        Vector3 toBlock = targetWorldPos - transform.position;
        float horizontalDist = new Vector3(toBlock.x, 0f, toBlock.z).magnitude;
        float verticalDiff = toBlock.y;
        float dist3D = toBlock.magnitude;

        float reachBonus = aboveBlockReachBonus + (isClimbing ? wallClimbMiningReachBonus : 0f);
        float maxVertDiff = isClimbing ? 3.6f : 3.2f;

        if (dist3D <= standOffDistance + reachBonus && Mathf.Abs(verticalDiff) <= maxVertDiff)
        {
            return true;
        }

        return horizontalDist <= standOffDistance + 0.5f + (isClimbing ? wallClimbMiningReachBonus : 0f)
               && Mathf.Abs(verticalDiff) <= (isClimbing ? 3.2f : 2.6f);
    }

    private void ResetDetourLock()
    {
        lockedDetourDir = Vector3.zero;
        detourLockTimer = 0f;
    }

    private Vector3 ChooseWalkDirection(Vector3 targetWorldPos, float deltaTime)
    {
        Vector3 toTargetFlat = targetWorldPos - transform.position;
        toTargetFlat.y = 0f;
        if (toTargetFlat.sqrMagnitude < 0.0001f)
        {
            ResetDetourLock();
            return Vector3.zero;
        }

        Vector3 desiredDir = toTargetFlat.normalized;

        if (detourLockTimer <= 0f && !IsBlockedAhead(desiredDir, wallCheckDistance))
        {
            lockedDetourDir = Vector3.zero;
            return desiredDir;
        }

        if (detourLockTimer > 0f)
        {
            detourLockTimer -= deltaTime;
            if (lockedDetourDir.sqrMagnitude > 0.001f && !IsBlockedAhead(lockedDetourDir, wallCheckDistance * 0.9f))
            {
                return lockedDetourDir;
            }
            detourLockTimer = 0f;
        }

        if (!IsBlockedAhead(desiredDir, wallCheckDistance))
        {
            lockedDetourDir = Vector3.zero;
            return desiredDir;
        }

        float[] angleMagnitudes = { 20f, 40f, 65f, 90f };
        int firstSign = preferredTurnSign;
        int secondSign = -preferredTurnSign;

        foreach (float mag in angleMagnitudes)
        {
            Vector3 firstCandidate = (Quaternion.AngleAxis(mag * firstSign, Vector3.up) * desiredDir).normalized;
            if (!IsBlockedAhead(firstCandidate, wallCheckDistance))
            {
                lockedDetourDir = firstCandidate;
                detourLockTimer = cornerLockDuration;
                return firstCandidate;
            }

            Vector3 secondCandidate = (Quaternion.AngleAxis(mag * secondSign, Vector3.up) * desiredDir).normalized;
            if (!IsBlockedAhead(secondCandidate, wallCheckDistance))
            {
                preferredTurnSign = secondSign;
                lockedDetourDir = secondCandidate;
                detourLockTimer = cornerLockDuration;
                return secondCandidate;
            }
        }

        lockedDetourDir = Vector3.zero;
        return desiredDir;
    }

    private bool IsWallDirectlyAhead(Vector3 targetWorldPos, Vector3 moveDir, out Vector3 climbDir)
    {
        Vector3 toTargetFlat = targetWorldPos - transform.position;
        toTargetFlat.y = 0f;
        Vector3 directDir = toTargetFlat.sqrMagnitude > 0.0001f ? toTargetFlat.normalized : moveDir;

        if (moveDir.sqrMagnitude > 0.0001f && IsBlockedAhead(moveDir.normalized, wallCheckDistance))
        {
            climbDir = moveDir.normalized;
            return true;
        }

        if (directDir.sqrMagnitude > 0.0001f && IsBlockedAhead(directDir, wallCheckDistance))
        {
            climbDir = directDir;
            return true;
        }

        climbDir = directDir;
        return false;
    }

    private void RotateToward(Vector3 facingWorldPos, Vector3 moveDir, float deltaTime)
    {
        Vector3 lookFlat = facingWorldPos - transform.position;
        lookFlat.y = 0f;

        if (moveDir.sqrMagnitude > 0.001f)
        {
            Vector3 targetDir = lookFlat.sqrMagnitude > 0.0001f
                ? Vector3.Slerp(lookFlat.normalized, moveDir.normalized, detourLockTimer > 0f ? 0.45f : 0.25f)
                : moveDir.normalized;
            lookFlat = targetDir;
        }

        if (lookFlat.sqrMagnitude < 0.0001f) return;

        Quaternion desiredRot = Quaternion.LookRotation(lookFlat.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredRot, turnSpeed * deltaTime);
    }

    private void SetWalkingAnimation(bool active)
    {
        if (animator != null && hasWalkingParam)
        {
            animator.SetBool(walkingBoolHash, active && !IsGrabbed && !IsDead);
        }
    }

    private void SetMiningAnimation(bool active)
    {
        if (animator != null && hasMiningParam)
        {
            animator.SetBool(miningBoolHash, active && !IsGrabbed && !IsDead);
        }
    }

    private void SetClimbingAnimation(bool active)
    {
        if (animator != null && hasClimbingParam)
        {
            animator.SetBool(climbingBoolHash, active && !IsGrabbed && !IsDead);
        }
    }

    private void SetLocomotionState(bool walking, bool climbing, bool mining)
    {
        SetWalkingAnimation(walking);
        SetClimbingAnimation(climbing);
        SetMiningAnimation(mining);
    }

    private void ForceIdleAnimation()
    {
        if (animator == null) return;

        if (hasWalkingParam) animator.SetBool(walkingBoolHash, false);
        if (hasClimbingParam) animator.SetBool(climbingBoolHash, false);
        if (hasMiningParam) animator.SetBool(miningBoolHash, false);
    }

    private IEnumerator WalkAndMineRoutine(VoxelSelectionQueue.SelectedVoxel target)
    {
        isBusy = true;
        hasActiveTarget = true;
        activeTarget = target;
        ResetDetourLock();
        climbCommitTimer = 0f;
        SetLocomotionState(true, false, false);

        float startY = transform.position.y;
        float chaseElapsed = 0f;
        float continuousClimbTimer = 0f;
        float stuckTimer = 0f;
        Vector3 lastProgressPos = transform.position;
        bool reachedTarget = false;
        bool isClimbing = false;

        while (chaseElapsed < maxChaseTime)
        {
            yield return new WaitForFixedUpdate();
            chaseElapsed += Time.fixedDeltaTime;

            if (IsDead || IsGrabbed || target.chunk == null || target.chunk.Data == null)
            {
                break;
            }

            BlockType currentType = target.chunk.Data.map[target.coords.x, target.coords.y, target.coords.z];
            if (currentType == BlockType.Air || currentType == BlockType.Bedrock)
            {
                break;
            }

            if (IsWithinMiningRange(target.worldCenter, isClimbing))
            {
                reachedTarget = true;
                break;
            }

            if (Vector3.Distance(transform.position, lastProgressPos) > stuckMoveEpsilon)
            {
                lastProgressPos = transform.position;
                stuckTimer = 0f;
            }
            else
            {
                stuckTimer += Time.fixedDeltaTime;
                if (stuckTimer >= maxStuckTime)
                {
                    break;
                }
            }

            Vector3 moveDir = ChooseWalkDirection(target.worldCenter, Time.fixedDeltaTime);
            bool wallAhead = IsWallDirectlyAhead(target.worldCenter, moveDir, out Vector3 climbDir);

            Vector3 effectiveDir = (isClimbing || wallAhead) ? climbDir : moveDir;
            RotateToward(target.worldCenter, effectiveDir, Time.fixedDeltaTime);

            bool targetNeedsClimb = target.worldCenter.y > transform.position.y + 0.45f;
            bool withinClimbRange = (transform.position.y - startY) < maxClimbHeightAboveStart
                                    && targetNeedsClimb
                                    && continuousClimbTimer < maxContinuousClimbTime;

            if (wallAhead && withinClimbRange && CanClimbUpward())
            {
                climbCommitTimer = climbCommitDuration;
            }
            else if (climbCommitTimer > 0f)
            {
                climbCommitTimer -= Time.fixedDeltaTime;
            }

            bool shouldClimb = climbCommitTimer > 0f
                               && (transform.position.y - startY) < maxClimbHeightAboveStart
                               && continuousClimbTimer < maxContinuousClimbTime
                               && CanClimbUpward();

            if (shouldClimb)
            {
                isClimbing = true;
                continuousClimbTimer += Time.fixedDeltaTime;
                rb.useGravity = false;
                ResetDetourLock();
                SetLocomotionState(false, true, false);

                Vector3 climbHoriz = new Vector3(climbDir.x * walkSpeed * 0.55f, 0f, climbDir.z * walkSpeed * 0.55f);
                QueueMoveVelocity(climbHoriz, true, climbSpeed);
            }
            else
            {
                SetClimbingAnimation(false);
                SetWalkingAnimation(!IsDead);

                if (isClimbing)
                {
                    isClimbing = false;
                    continuousClimbTimer = 0f;
                    rb.useGravity = true;

                    float lipLift = Mathf.Max(cornerLipLiftVelocity, rb.linearVelocity.y);
                    Vector3 exitHoriz = new Vector3(climbDir.x * walkSpeed, 0f, climbDir.z * walkSpeed);
                    QueueMoveVelocity(exitHoriz, true, lipLift);
                    preferredTurnSign = -preferredTurnSign;
                }
                else
                {
                    continuousClimbTimer = Mathf.Max(0f, continuousClimbTimer - Time.fixedDeltaTime * 0.5f);
                    rb.useGravity = true;

                    if (wallAhead)
                    {
                        if (IsGrounded() && hopTimer <= 0f && CanClimbUpward())
                        {
                            Vector3 hopHoriz = new Vector3(climbDir.x * walkSpeed * 0.9f, 0f, climbDir.z * walkSpeed * 0.9f);
                            QueueMoveVelocity(hopHoriz, true, stepHopForce);
                            hopTimer = hopCooldown;
                        }
                        else
                        {
                            Vector3 wallSlideHoriz = new Vector3(moveDir.x * walkSpeed * 0.85f, 0f, moveDir.z * walkSpeed * 0.85f);
                            QueueMoveVelocity(wallSlideHoriz, false, 0f);
                        }
                    }
                    else
                    {
                        Vector3 walkHoriz = new Vector3(moveDir.x * walkSpeed, 0f, moveDir.z * walkSpeed);
                        QueueMoveVelocity(walkHoriz, false, 0f);
                    }
                }
            }
        }

        bool holdWallWhileMining = !IsDead && !IsGrabbed && reachedTarget && isClimbing;

        ClearMoveCommand();
        ResetDetourLock();
        climbCommitTimer = 0f;
        if (!IsGrabbed)
        {
            rb.useGravity = !holdWallWhileMining;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        if (!IsDead && !IsGrabbed && reachedTarget && target.chunk != null && target.chunk.Data != null)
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
                SetLocomotionState(false, false, true);

                float elapsed = 0f;
                float soundTimer = 0f;
                bool canceled = false;

                while (elapsed < mineDuration)
                {
                    if (IsDead || IsGrabbed || (VoxelSelectionQueue.Instance != null && !VoxelSelectionQueue.Instance.IsSelected(target.chunk, target.coords)))
                    {
                        canceled = true;
                        break;
                    }

                    if (holdWallWhileMining && rb != null && !rb.isKinematic)
                    {
                        rb.linearVelocity = Vector3.zero;
                    }

                    soundTimer -= Time.deltaTime;
                    if (soundTimer <= 0f)
                    {
                        if (AudioManager.Instance != null)
                        {
                            AudioManager.Instance.PlayMiningAt(transform.position, 0.8f);
                        }
                        soundTimer = 0.35f;
                    }

                    RotateToward(target.worldCenter, Vector3.zero, Time.deltaTime);
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                SetMiningAnimation(false);

                if (!IsDead && !IsGrabbed && !canceled && elapsed >= mineDuration && target.chunk != null && target.chunk.Data != null)
                {
                    BlockType finalType = target.chunk.Data.map[target.coords.x, target.coords.y, target.coords.z];
                    if (finalType != BlockType.Air && finalType != BlockType.Bedrock)
                    {
                        target.chunk.ModifyBlock(target.coords.x, target.coords.y, target.coords.z, BlockType.Air);

                        if (finalType == BlockType.LightOre && LightOreGameManager.Instance != null)
                        {
                            int oreAmount = UpgradeManager.Instance != null ? UpgradeManager.Instance.LightOreYieldPerMine : 1;
                            LightOreGameManager.Instance.AddLightOre(oreAmount);
                        }
                        else if (finalType == BlockType.UpgradeNode)
                        {
                            ChunkUpgradeNode node = FindMatchingUpgradeNode(target.chunk, target.coords);
                            if (node != null)
                            {
                                node.CollectUpgrade();
                            }
                            else if (UpgradeManager.Instance != null)
                            {
                                UpgradeManager.Instance.GrantRandomUpgrade();
                            }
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

        if (!IsGrabbed)
        {
            rb.useGravity = true;
            hasActiveTarget = false;
            ForceIdleAnimation();
            isBusy = false;
        }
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

    public void ApplyContinuousLightBoost(float maxLightDelta, float currentLightDelta)
    {
        if (IsDead) return;

        if (maxLightDelta > 0f)
        {
            maxLightLife += maxLightDelta;
        }

        if (currentLightDelta > 0f)
        {
            currentLightLife = Mathf.Clamp(currentLightLife + currentLightDelta, 0f, maxLightLife);
        }
        else
        {
            currentLightLife = Mathf.Clamp(currentLightLife, 0f, maxLightLife);
        }

        UpdateLightVisuals();
    }

    public void BoostMaxAndCurrentLight(float amount = 30f)
    {
        ApplyContinuousLightBoost(amount, amount);
    }
}