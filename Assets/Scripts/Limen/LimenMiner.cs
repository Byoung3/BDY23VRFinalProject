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
    public float dirtMineTime = 0.4f;
    public float stoneyDirtMineTime = 0.8f;
    public float stoneMineTime = 1.5f;

    [Header("Mining Animation (Optional)")]
    public Animator animator;
    public string miningBoolParameter = "IsMining";

    [HideInInspector]
    public bool isBusy = false;

    private Rigidbody rb;
    private Collider col;
    private float pollTimer = 0f;
    private int miningBoolHash;
    private bool hasMiningParam = false;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        col.isTrigger = false;

        // Enable gravity so the limen falls naturally when idle or unassisted
        rb.useGravity = true;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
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
    }

    void Update()
    {
        if (isBusy || VoxelSelectionQueue.Instance == null) return;

        pollTimer += Time.deltaTime;
        if (pollTimer < pollInterval) return;
        pollTimer = 0f;

        if (VoxelSelectionQueue.Instance.TryClaimClosestVoxel(rb.position, out VoxelSelectionQueue.SelectedVoxel target))
        {
            StartCoroutine(MoveAndMineRoutine(target));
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

        // Keep stand position slightly above the block's bottom plane so it doesn't clip straight into the floor
        standPos.y = Mathf.Max(standPos.y, blockCenter.y - 0.25f);
        return standPos;
    }

    private void RotateToward(Vector3 targetWorldPos, float deltaTime)
    {
        Vector3 direction = targetWorldPos - transform.position;
        direction.y = 0f; // Rotate horizontally toward the block so the limen doesn't tilt upside down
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
        SetMiningAnimation(false);

        Vector3 startPos = rb.position;
        Vector3 standPos = CalculateStandOffPosition(startPos, target.worldCenter);
        float journeyProgress = 0f;
        bool reachedTarget = false;

        // Temporarily pause gravity during the controlled arc jump to the mining spot
        bool previousGravity = rb.useGravity;
        rb.useGravity = false;

        while (journeyProgress < 1f)
        {
            yield return new WaitForFixedUpdate();

            if (target.chunk == null || target.chunk.Data == null)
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

        // Restore gravity once the move phase ends
        rb.useGravity = previousGravity;

        if (reachedTarget && target.chunk != null && target.chunk.Data != null)
        {
            rb.MovePosition(standPos);

            // Snap/orient cleanly toward the block before starting the mining animation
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
                    if (VoxelSelectionQueue.Instance != null && !VoxelSelectionQueue.Instance.IsSelected(target.chunk, target.coords))
                    {
                        canceled = true;
                        break;
                    }

                    RotateToward(target.worldCenter, Time.deltaTime);
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                // Always stop the mining animation as soon as mining finishes or is canceled
                SetMiningAnimation(false);

                if (!canceled && elapsed >= mineDuration && target.chunk != null && target.chunk.Data != null)
                {
                    BlockType finalType = target.chunk.Data.map[target.coords.x, target.coords.y, target.coords.z];
                    if (finalType != BlockType.Air && finalType != BlockType.Bedrock)
                    {
                        target.chunk.ModifyBlock(target.coords.x, target.coords.y, target.coords.z, BlockType.Air);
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
            else
            {
                if (VoxelSelectionQueue.Instance != null)
                {
                    VoxelSelectionQueue.Instance.RemoveVoxel(target.chunk, target.coords);
                }
            }
        }
        else
        {
            if (VoxelSelectionQueue.Instance != null)
            {
                VoxelSelectionQueue.Instance.ReleaseClaim(target.chunk, target.coords);
            }
        }

        SetMiningAnimation(false);
        isBusy = false;
    }
}