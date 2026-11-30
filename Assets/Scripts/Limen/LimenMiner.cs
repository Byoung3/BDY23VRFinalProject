using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class LimenMiner : MonoBehaviour
{
    [Header("Movement & Rotation")]
    public float moveSpeed = 3;
    public float jumpHeight = 1.5f;
    public float turnSpeed = 720f;
    public float standOffDistance = 1.15f;
    public float pollInterval = 0.1f;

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
    public float maxLightLife = 60f;          // Seconds from full brightness to death
    public float lightRestoreAmount = 30f;    // Life restored per Light Ore fed
    public float maxLightIntensity = 3f;
    public float minDimIntensity = 0.2f;      // Dim light level at the moment of death
    public Color healthyLightColor = new Color(1f, 0.92f, 0.72f);
    public Color dyingLightColor = Color.red;
    public bool turnOffLightOnDeath = false;

    [HideInInspector]
    public bool isBusy = false;

    public bool IsDead { get; private set; } = false;

    private Rigidbody rb;
    private Collider col;
    private float pollTimer = 0f;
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

    void Start()
    {
        if (LightOreGameManager.Instance != null)
        {
            LightOreGameManager.Instance.RegisterLimen(this);
        }
    }

    void Update()
    {
        if (IsDead) return;
        if (LightOreGameManager.Instance != null && LightOreGameManager.Instance.IsGameEnded) return;

        // Drain light life over time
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
            StartCoroutine(MoveAndMineRoutine(target));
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

        rb.useGravity = true;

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

        if (LightOreGameManager.Instance != null)
        {
            LightOreGameManager.Instance.NotifyLimenDied(this);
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

    private Vector3 CalculateStandOffPosition(Vector3 currentPos, Vector3 blockCenter)
    {
        Vector3 toLimen = currentPos - blockCenter;
        if (toLimen.sqrMagnitude < 0.0001f)
        {
            toLimen = -transform.forward;
        }

        Vector3 dirFromBlock = toLimen.normalized;
        Vector3 standPos = blockCenter + dirFromBlock * standOffDistance;
        standPos.y = Mathf.Max(standPos.y, blockCenter.y - 0.25f);
        return standPos;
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

    private IEnumerator MoveAndMineRoutine(VoxelSelectionQueue.SelectedVoxel target)
    {
        isBusy = true;
        hasActiveTarget = true;
        activeTarget = target;
        SetMiningAnimation(false);

        Vector3 startPos = rb.position;
        Vector3 standPos = CalculateStandOffPosition(startPos, target.worldCenter);
        float journeyProgress = 0f;
        bool reachedTarget = false;

        bool previousGravity = rb.useGravity;
        rb.useGravity = false;

        while (journeyProgress < 1f)
        {
            yield return new WaitForFixedUpdate();

            if (IsDead || target.chunk == null || target.chunk.Data == null)
            {
                break;
            }

            BlockType currentType = target.chunk.Data.map[target.coords.x, target.coords.y, target.coords.z];
            if (currentType == BlockType.Air || currentType == BlockType.Bedrock)
            {
                break;
            }

            journeyProgress = Mathf.Min(1f, journeyProgress + Time.fixedDeltaTime * moveSpeed);
            float heightOffset = Mathf.Sin(journeyProgress * Mathf.PI) * jumpHeight;

            Vector3 nextPos = Vector3.Lerp(startPos, standPos, journeyProgress);
            nextPos.y += heightOffset;

            rb.MovePosition(nextPos);
            RotateToward(target.worldCenter, Time.fixedDeltaTime);

            if (journeyProgress >= 1f)
            {
                reachedTarget = true;
            }
        }

        rb.useGravity = previousGravity;

        if (!IsDead && reachedTarget && target.chunk != null && target.chunk.Data != null)
        {
            rb.MovePosition(standPos);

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
                bool canceled = false;

                while (elapsed < mineDuration)
                {
                    if (IsDead || (VoxelSelectionQueue.Instance != null && !VoxelSelectionQueue.Instance.IsSelected(target.chunk, target.coords)))
                    {
                        canceled = true;
                        break;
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