
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class StraightChaser : BaseCreature
{
    // Track stuck frames for advanced avoidance
    private int stuckFrames = 0;
    private enum CreatureState { Wandering, Chasing, Cooldown }
    private CreatureState currentState;

    private AStarGridManager gridManager;
    private List<Vector3> path;
    private int currentWaypointIndex;
    private float pathRequestCooldown = 0.5f;
    private float lastPathRequestTime;

    [Header("Core Pathfinding")]
    public float waypointProximity = 0.2f;
    public float wanderRadius = 8f;

    [Header("Combat Escalation & Attack")]
    public float attackRange = 2.0f;
    [Tooltip("Speed while wandering (slow, heavy minotaur movement)")]
    public float wanderSpeed = 2.5f;
    [Tooltip("Speed while charging/attacking the player (raging bull)")]
    public float chargeSpeed = 13f;
    [Space(5)]
    public int tilesForTier2Boost = 2;
    public int tilesForTier3Boost = 4;
    [Space(5)]
    public float speedTier1 = 4f; // Used for legacy tier logic only
    public float damageTier1 = 10f;
    [Space(5)]
    public float speedTier2 = 6f;
    public float damageTier2 = 15f;
    [Space(5)]
    public float speedTier3 = 9f;
    public float damageTier3 = 20f;
    [Space(5)]
    public float cooldownAfterHit = 1.5f;

    [Header("Gizmos")]
    public bool showGizmos = true;
    public Color wanderPathColor = Color.cyan;
    public Color chasePathColor = Color.red;
    public Color attackRangeColor = Color.yellow;
    public float waypointGizmoRadius = 0.1f;

    private Animator animator;
    private PlayerHealth playerHealth;
    private float currentSpeed;
    private float currentDamage;
    private Vector2 lastMoveDirection;
    private int consecutiveStraightMoves = 0;
    private float cooldownEndTime;
    
    private bool isChargeLocked = false;
    private Vector2 lockedChargeDirection;

    protected override void Start()
    {
        base.Start();
        animator = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();

        gridManager = FindFirstObjectByType<AStarGridManager>();
        if (gridManager == null)
        {
            Debug.LogError("AStarGridManager not found!");
            enabled = false;
            return;
        }

        if (player == null)
        {
            player = GameObject.FindGameObjectWithTag("Player");
        }
        if (player != null)
        {
            playerHealth = player.GetComponent<PlayerHealth>();
        }

        currentState = CreatureState.Wandering;
        StartWandering();
    }

    protected override void Update()
    {
        if (player == null || (playerHealth != null && playerHealth.IsDead))
        {
            if (currentState != CreatureState.Wandering)
            {
                currentState = CreatureState.Wandering;
                path = null;
                ResetChargeState();
            }
        }

        if (currentState == CreatureState.Cooldown && Time.time >= cooldownEndTime)
        {
            currentState = CreatureState.Wandering;
        }

        UpdateState();
        UpdateSpeedAndDamageTier();
        UpdateAnimator();
    }

    private void FixedUpdate()
    {
        if (currentState == CreatureState.Chasing && Vector2.Distance(transform.position, player.transform.position) < attackRange)
        {
            if (!isChargeLocked)
            {
                StartCharge();
            }
            ExecuteCharge();
        }
        else
        {
            if (isChargeLocked)
            {
                ResetChargeState();
            }
            FollowPath();
        }
        // Reset stuck frame counter if not colliding
        if (rb.linearVelocity.magnitude > 0.1f)
        {
            stuckFrames = 0;
        }
    }
    
    private void UpdateSpeedAndDamageTier()
    {
        if (currentState != CreatureState.Chasing)
        {
            currentSpeed = speedTier1;
            currentDamage = damageTier1;
            return;
        }

        if (consecutiveStraightMoves >= tilesForTier3Boost)
        {
            currentSpeed = speedTier3;
            currentDamage = damageTier3;
        }
        else if (consecutiveStraightMoves >= tilesForTier2Boost)
        {
            currentSpeed = speedTier2;
            currentDamage = damageTier2;
        }
        else
        {
            currentSpeed = speedTier1;
            currentDamage = damageTier1;
        }
    }

    private void StartCharge()
    {
        isChargeLocked = true;
        lockedChargeDirection = lastMoveDirection;
    }

    private void ExecuteCharge()
    {
        rb.linearVelocity = lockedChargeDirection * currentSpeed;
    }

    private void ResetChargeState()
    {
        isChargeLocked = false;
    }

    private void FollowPath()
    {
        if (path == null || currentWaypointIndex >= path.Count)
        {
            rb.linearVelocity = Vector2.zero;
            if (currentState == CreatureState.Wandering || currentState == CreatureState.Cooldown)
            {
                StartWandering();
            }
            return;
        }
        
        Vector3 targetWaypoint = path[currentWaypointIndex];
        Vector2 toWaypoint = (targetWaypoint - transform.position);
        float distance = toWaypoint.magnitude;
        Vector2 desiredDirection = toWaypoint.normalized;
        Vector2 currentVelocity = rb.linearVelocity;

        // Minotaur-like dynamics: slow, heavy wander; raging charge when chasing
        // Use explicit inspector fields for speeds
        float wanderMoveSpeed = wanderSpeed;
        float chargeMoveSpeed = chargeSpeed;
        float smoothing = (currentState == CreatureState.Chasing) ? 0.15f : 0.45f;
        Vector2 smoothDirection = Vector2.Lerp(lastMoveDirection, desiredDirection, smoothing).normalized;

        if (currentState == CreatureState.Chasing)
        {
            // Raging charge: fast, direct, less smoothing
            rb.linearVelocity = smoothDirection * chargeMoveSpeed;
        }
        else
        {
            // Heavy wander: slow, more smoothing
            rb.linearVelocity = smoothDirection * wanderMoveSpeed;
        }

        // Track straight moves for tier logic
        if (Vector2.Dot(desiredDirection, lastMoveDirection) < 0.98f)
        {
            consecutiveStraightMoves = 1;
        }
        lastMoveDirection = smoothDirection;

        // Advance waypoint if close enough
        if (distance < waypointProximity)
        {
            currentWaypointIndex++;
            if (currentState == CreatureState.Chasing)
            {
                consecutiveStraightMoves++;
            }
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        // No longer used for damage logic
        // Damage logic moved to OnCollisionStay2D

    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            if (playerHealth == null)
            {
                playerHealth = collision.gameObject.GetComponent<PlayerHealth>();
            }
            if (playerHealth != null && !playerHealth.IsDead)
            {
                playerHealth.TakeDamage(Mathf.RoundToInt(currentDamage));
            }
        }
        else if (collision.gameObject.CompareTag("Decor") || (collision.gameObject.CompareTag("Enemy") && collision.gameObject != this.gameObject))
        {
            // Advanced avoidance: mark collision node as temporarily unwalkable
            if (gridManager != null)
            {
                gridManager.SetNodeTemporarilyUnwalkable(collision.transform.position, 0.5f); // Shorter block duration
            }
            // Much faster nudge
            Vector2 away = (transform.position - collision.transform.position).normalized;
            rb.AddForce(away * 300f, ForceMode2D.Impulse); // Much stronger nudge

            // Track how many frames stuck
            stuckFrames++;
            if (stuckFrames > 3) // React after fewer frames
            {
                // If stuck for several frames, detour to a random walkable node
                if (gridManager != null)
                {
                    Node detour = gridManager.GetRandomWalkableNode();
                    if (detour != null)
                    {
                        RequestPathTo(detour.worldPosition);
                        stuckFrames = 0;
                    }
                }
            }
            else if (Time.time > lastPathRequestTime + 0.15f) // Much faster path recalc
            {
                lastPathRequestTime = Time.time;
                Vector3 target = (currentState == CreatureState.Chasing && player != null) ? player.transform.position : (path != null && path.Count > 0 ? path[path.Count - 1] : transform.position);
                RequestPathTo(target);
            }
        }
    }
    
    private void EnterCooldownState()
    {
        currentState = CreatureState.Cooldown;
        cooldownEndTime = Time.time + cooldownAfterHit;
        ResetChargeState();
        consecutiveStraightMoves = 0;
        StartWandering();
    }
    
    #region Unchanged Logic
    private void UpdateState()
    {
        if (currentState == CreatureState.Cooldown) return;
        float distanceToPlayer = (player != null) ? Vector2.Distance(transform.position, player.transform.position) : Mathf.Infinity;
        switch (currentState)
        {
            case CreatureState.Wandering:
                if (distanceToPlayer < detectionRange)
                {
                    currentState = CreatureState.Chasing;
                    ResetChargeState();
                    consecutiveStraightMoves = 0;
                    RequestPathTo(player.transform.position);
                }
                break;
            case CreatureState.Chasing:
                if (distanceToPlayer > detectionRange * 1.2f)
                {
                    currentState = CreatureState.Wandering;
                    path = null;
                    ResetChargeState();
                    consecutiveStraightMoves = 0;
                }
                else if (Time.time > lastPathRequestTime + pathRequestCooldown)
                {
                    if (!isChargeLocked)
                    {
                        lastPathRequestTime = Time.time;
                        RequestPathTo(player.transform.position);
                    }
                }
                break;
        }
    }
    private void RequestPathTo(Vector3 targetPosition)
    {
        List<Vector3> newPath = gridManager.FindPath(transform.position, targetPosition);
        if (newPath != null && newPath.Count > 0)
        {
            path = newPath;
            currentWaypointIndex = 0;
        }
        else
        {
            path = null;
        }
    }
    
   // --- REPLACE THE EXISTING StartWandering METHOD IN StraightChaser.cs ---
    private void StartWandering()
    {
        if (gridManager == null) return;

        // Ask the grid manager for a guaranteed valid spot.
        Node randomNode = gridManager.GetRandomWalkableNode();
        
        if (randomNode != null)
        {
            // If we found a valid spot, request a path to it.
            RequestPathTo(randomNode.worldPosition);
        }
        else
        {
            // Fallback in case no walkable nodes exist at all.
            Debug.LogWarning("Could not find a random walkable node to wander to.");
        }
    }
    
    private void UpdateAnimator()
    {
        if (animator == null) return;
        Vector2 velocity = rb.linearVelocity;
        animator.SetFloat("Horizontal", velocity.x);
        animator.SetFloat("Vertical", velocity.y);
        animator.SetFloat("Speed", velocity.sqrMagnitude);
    }
    protected override void Wander() { }
    protected override void ApplyMovement() { }
    private void OnDrawGizmos()
    {
        if (!showGizmos) return;

        Gizmos.color = attackRangeColor;
        Gizmos.DrawWireSphere(transform.position, attackRange);
        if (isChargeLocked)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawRay(transform.position, lockedChargeDirection * attackRange);
        }

        if (path == null) return;

        Gizmos.color = currentState switch
        {
            CreatureState.Wandering => wanderPathColor,
            CreatureState.Chasing => chasePathColor,
            CreatureState.Cooldown => Color.blue,
            _ => Color.gray
        };

        for (int i = 0; i < path.Count; i++)
        {
            Gizmos.DrawSphere(path[i], waypointGizmoRadius);
            if (i < path.Count - 1)
            {
                Gizmos.DrawLine(path[i], path[i + 1]);
            }
        }
    }
    #endregion
}

// using UnityEngine;
// using System.Collections.Generic;

// public class StraightChaser : BaseCreature
// {
//     private enum CreatureState { Wandering, Chasing, Cooldown }
//     private CreatureState currentState;

//     private AStarGridManager gridManager;
//     private List<Vector3> path;
//     private int currentWaypointIndex;
//     private float pathRequestCooldown = 0.5f;
//     private float lastPathRequestTime;

//     [Header("Core Pathfinding")]
//     public float waypointProximity = 0.2f;
//     public float wanderRadius = 8f;

//     [Header("Combat Escalation & Attack")]
//     public float attackRange = 1.5f;
//     public int tilesForTier2Boost = 2;
//     public int tilesForTier3Boost = 4;
//     [Space(5)]
//     public float speedTier1 = 4f;
//     public float damageTier1 = 10f;
//     [Space(5)]
//     public float speedTier2 = 6f;
//     public float damageTier2 = 15f;
//     [Space(5)]
//     public float speedTier3 = 8f;
//     public float damageTier3 = 20f;
//     [Space(5)]
//     public float cooldownAfterHit = 1.5f;

//     [Header("Gizmos")]
//     public bool showGizmos = true;
//     public Color wanderPathColor = Color.cyan;
//     public Color chasePathColor = Color.red;
//     public Color attackRangeColor = Color.yellow;
//     public float waypointGizmoRadius = 0.1f;

//     private Animator animator;
//     private PlayerHealth playerHealth;
//     private float currentSpeed;
//     private float currentDamage;
//     private Vector2 lastMoveDirection;
//     private int consecutiveStraightMoves = 0;
//     private float cooldownEndTime;

//     protected override void Start()
//     {
//         base.Start();
//         animator = GetComponent<Animator>();
//         rb = GetComponent<Rigidbody2D>();

//         gridManager = FindFirstObjectByType<AStarGridManager>();
//         if (gridManager == null)
//         {
//             Debug.LogError("AStarGridManager not found!");
//             enabled = false;
//             return;
//         }

//         if (player != null)
//             playerHealth = player.GetComponent<PlayerHealth>();

//         currentState = CreatureState.Wandering;
//         StartWandering(); // Start with a path
//     }

//     protected override void Update()
//     {
//         if (player == null || (playerHealth != null && playerHealth.IsDead))
//         {
//             if (currentState != CreatureState.Wandering)
//             {
//                 currentState = CreatureState.Wandering;
//                 path = null;
//                 consecutiveStraightMoves = 0;
//             }
//         }

//         // --- MODIFIED: When cooldown ends, switch to Wandering. ---
//         // The state machine will then naturally transition to Chasing if needed.
//         if (currentState == CreatureState.Cooldown && Time.time >= cooldownEndTime)
//         {
//             currentState = CreatureState.Wandering;
//         }

//         UpdateState();
//         UpdateSpeedAndDamageTier();
//         UpdateAnimator();
//     }

//     private void FixedUpdate()
//     {
//         // --- MODIFIED: Simplified logic for clarity ---
//         // If we are chasing and in range, lunge.
//         if (currentState == CreatureState.Chasing && Vector2.Distance(transform.position, player.transform.position) < attackRange)
//         {
//             EngageDirectAttack();
//         }
//         else // Otherwise (if Wandering, in Cooldown, or Chasing from afar), just follow the path.
//         {
//             FollowPath();
//         }
//     }

//     private void UpdateSpeedAndDamageTier()
//     {
//         // Tier logic is already correctly tied to the 'consecutiveStraightMoves' counter,
//         // which only increases during the Chasing state. So this is perfect.
//         if (consecutiveStraightMoves >= tilesForTier3Boost)
//         {
//             currentSpeed = speedTier3;
//             currentDamage = damageTier3;
//         }
//         else if (consecutiveStraightMoves >= tilesForTier2Boost)
//         {
//             currentSpeed = speedTier2;
//             currentDamage = damageTier2;
//         }
//         else
//         {
//             currentSpeed = speedTier1;
//             currentDamage = damageTier1;
//         }
//     }

//     private void EngageDirectAttack()
//     {
//         if (player == null) return;
        
//         Vector2 direction = (player.transform.position - transform.position).normalized;
//         rb.linearVelocity = direction * currentSpeed;
//     }

//     private void FollowPath()
//     {
//         if (path == null || currentWaypointIndex >= path.Count)
//         {
//             rb.linearVelocity = Vector2.zero;
//             // If we've finished our wander/cooldown path, get a new one.
//             if(currentState == CreatureState.Wandering || currentState == CreatureState.Cooldown)
//             {
//                 StartWandering();
//             }
//             return;
//         }
        
//         Vector3 targetWaypoint = path[currentWaypointIndex];
//         Vector2 direction = targetWaypoint - transform.position;
//         Vector2 moveVelocity;

//         if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y))
//             moveVelocity = new Vector2(Mathf.Sign(direction.x), 0);
//         else
//             moveVelocity = new Vector2(0, Mathf.Sign(direction.y));

//         // This check ensures tiers ONLY build up while chasing.
//         if (currentState == CreatureState.Chasing)
//         {
//             if (moveVelocity != lastMoveDirection)
//             {
//                 consecutiveStraightMoves = 1;
//             }
//             lastMoveDirection = moveVelocity;
//         }

//         rb.linearVelocity = moveVelocity * currentSpeed;

//         if (Vector2.Distance(transform.position, targetWaypoint) < waypointProximity)
//         {
//             currentWaypointIndex++;
//             // This check also ensures tiers ONLY build up while chasing.
//             if(currentState == CreatureState.Chasing)
//             {
//                  consecutiveStraightMoves++;
//             }
//         }
//     }

//     private void UpdateState()
//     {
//         // Don't change state if on cooldown
//         if (currentState == CreatureState.Cooldown) return;

//         float distanceToPlayer = (player != null) ? Vector2.Distance(transform.position, player.transform.position) : Mathf.Infinity;

//         switch (currentState)
//         {
//             case CreatureState.Wandering:
//                 if (distanceToPlayer < detectionRange)
//                 {
//                     currentState = CreatureState.Chasing;
//                     consecutiveStraightMoves = 0; // Reset tiers when starting a new chase
//                     RequestPathTo(player.transform.position);
//                 }
//                 break;

//             case CreatureState.Chasing:
//                 if (distanceToPlayer > detectionRange * 1.2f)
//                 {
//                     currentState = CreatureState.Wandering;
//                     path = null;
//                     consecutiveStraightMoves = 0;
//                 }
//                 else if (Time.time > lastPathRequestTime + pathRequestCooldown)
//                 {
//                     lastPathRequestTime = Time.time;
//                     RequestPathTo(player.transform.position);
//                 }
//                 break;
//         }
//     }

//     private void RequestPathTo(Vector3 targetPosition)
//     {
//         if (currentState == CreatureState.Chasing && player != null && Vector2.Distance(transform.position, player.transform.position) < attackRange)
//         {
//             return;
//         }
        
//         List<Vector3> newPath = gridManager.FindPath(transform.position, targetPosition);
//         if (newPath != null && newPath.Count > 0)
//         {
//             path = newPath;
//             currentWaypointIndex = 0;
//         }
//         else
//         {
//             path = null;
//         }
//     }

//     private void StartWandering()
//     {
//         Vector2 awayFromPlayer = (player != null) ? ((Vector2)transform.position - (Vector2)player.transform.position).normalized : Random.insideUnitCircle.normalized;
//         Vector3 targetPosition = transform.position + (Vector3)(awayFromPlayer * wanderRadius);
//         RequestPathTo(targetPosition);
//     }

//     private void OnCollisionEnter2D(Collision2D collision)
//     {
//         if (currentState == CreatureState.Cooldown) return;

//         if (collision.gameObject.CompareTag("Player") && playerHealth != null && !playerHealth.IsDead)
//         {
//             playerHealth.TakeDamage(Mathf.RoundToInt(currentDamage));
//             EnterCooldownState();
//         }
//     }

//     // --- MODIFIED: Now immediately starts wandering after a hit. ---
//     private void EnterCooldownState()
//     {
//         currentState = CreatureState.Cooldown;
//         cooldownEndTime = Time.time + cooldownAfterHit;
//         consecutiveStraightMoves = 0; // Reset speed tier
//         StartWandering(); // Immediately find a path away from the player
//     }
    
//     // --- Unchanged Methods ---
//     private void UpdateAnimator()
//     {
//         if (animator == null) return;
//         Vector2 velocity = rb.linearVelocity;
//         animator.SetFloat("Horizontal", velocity.x);
//         animator.SetFloat("Vertical", velocity.y);
//         animator.SetFloat("Speed", velocity.sqrMagnitude);
//     }
//     protected override void Wander() { }
//     protected override void ApplyMovement() { }
//     private void OnDrawGizmos()
//     {
//         if (!showGizmos) return;

//         Gizmos.color = attackRangeColor;
//         Gizmos.DrawWireSphere(transform.position, attackRange);

//         if (path == null) return;

//         Gizmos.color = currentState switch
//         {
//             CreatureState.Wandering => wanderPathColor,
//             CreatureState.Chasing => chasePathColor,
//             CreatureState.Cooldown => Color.blue, // Cooldown path is now visible
//             _ => Color.gray
//         };

//         for (int i = 0; i < path.Count; i++)
//         {
//             Gizmos.DrawSphere(path[i], waypointGizmoRadius);
//             if (i < path.Count - 1)
//             {
//                 Gizmos.DrawLine(path[i], path[i + 1]);
//             }
//         }
//     }
// }



//works as of 6.14.25
// using UnityEngine;
// using System.Collections.Generic;

// public class StraightChaser : BaseCreature
// {
//     // ... (No changes to fields or other methods like Start, Update, UpdateState, etc.) ...
    
//     private void FollowPath()
//     {
//         if (path == null || currentWaypointIndex >= path.Count)
//         {
//             rb.linearVelocity = Vector2.zero;
//             return;
//         }

//         Vector3 targetWaypoint = path[currentWaypointIndex];
//         Vector2 direction = targetWaypoint - transform.position;
//         Vector2 moveVelocity = Vector2.zero;

//         // A small tolerance to prevent jittering when the chaser is very close to alignment.
//         float alignmentTolerance = 0.05f;

//         // Decide whether to move horizontally or vertically.
//         // FIX: Now using 'alignmentTolerance' to create a small "dead zone" for stability.
//         // This prevents rapid switching between horizontal and vertical movement.
//         if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y) + alignmentTolerance)
//         {
//             // Move horizontally
//             moveVelocity = new Vector2(Mathf.Sign(direction.x) * moveSpeed, 0);
//         }
//         else
//         {
//             // Move vertically
//             moveVelocity = new Vector2(0, Mathf.Sign(direction.y) * moveSpeed);
//         }
        
//         rb.linearVelocity = moveVelocity;

//         // Check if we are close enough to the waypoint to advance to the next one.
//         if (Vector2.Distance(transform.position, targetWaypoint) < waypointProximity)
//         {
//             currentWaypointIndex++;
//         }
//     }
    
//     #region Unchanged Methods
//     // The rest of your StraightChaser script remains the same.
//     private enum CreatureState { Wandering, Chasing }
//     private CreatureState currentState;

//     private AStarGridManager gridManager;
//     private List<Vector3> path;
//     private int currentWaypointIndex;
//     private float pathRequestCooldown = 0.5f;
//     private float lastPathRequestTime;

//     [Header("Pathfinding Settings")]
//     public float waypointProximity = 0.2f;
//     public float wanderRadius = 8f;

//     [Header("Gizmo Settings")]
//     public bool showGizmos = true;
//     public Color wanderPathColor = Color.cyan;
//     public Color chasePathColor = Color.red;
//     public float waypointGizmoRadius = 0.1f;

//     private Animator animator;
//     private PlayerHealth playerHealth;

//     protected override void Start()
//     {
//         base.Start();
//         animator = GetComponent<Animator>();
//         rb = GetComponent<Rigidbody2D>();

//         gridManager = FindFirstObjectByType<AStarGridManager>();
//         if (gridManager == null)
//         {
//             Debug.LogError("AStarGridManager not found! The creature cannot pathfind.");
//             this.enabled = false;
//             return;
//         }

//         if (player != null)
//         {
//             playerHealth = player.GetComponent<PlayerHealth>();
//         }

//         currentState = CreatureState.Wandering;
//         StartWandering();
//     }

//     protected override void Update()
//     {
//         if (player == null || (playerHealth != null && playerHealth.IsDead))
//         {
//             if (currentState != CreatureState.Wandering)
//             {
//                  currentState = CreatureState.Wandering;
//                  path = null;
//             }
//         }
        
//         UpdateState();
//         UpdateAnimator();
//     }

//     private void FixedUpdate()
//     {
//         FollowPath();
//     }

//     private void UpdateState()
//     {
//         float distanceToPlayer = (player != null) ? Vector2.Distance(transform.position, player.transform.position) : Mathf.Infinity;

//         switch (currentState)
//         {
//             case CreatureState.Wandering:
//                 if (distanceToPlayer < detectionRange)
//                 {
//                     Debug.Log("Player detected — switching to Chasing.");
//                     currentState = CreatureState.Chasing;
//                     path = null;
//                 }
//                 else if (path == null || currentWaypointIndex >= path.Count)
//                 {
//                     StartWandering();
//                 }
//                 break;

//             case CreatureState.Chasing:
//                 if (distanceToPlayer > detectionRange * 1.2f)
//                 {
//                     Debug.Log("Player lost — switching to Wandering.");
//                     currentState = CreatureState.Wandering;
//                     path = null;
//                     return;
//                 }

//                 if (Time.time > lastPathRequestTime + pathRequestCooldown)
//                 {
//                     lastPathRequestTime = Time.time;
//                     RequestPathTo(player.transform.position);
//                 }
//                 break;
//         }
//     }
    
//     private void RequestPathTo(Vector3 targetPosition)
//     {
//         List<Vector3> newPath = gridManager.FindPath(transform.position, targetPosition);
//         if (newPath != null && newPath.Count > 0)
//         {
//             path = newPath;
//             currentWaypointIndex = 0;
//         }
//         else
//         {
//             path = null;
//         }
//     }

//     private void StartWandering()
//     {
//         Vector2 randomDirection = Random.insideUnitCircle.normalized * wanderRadius;
//         Vector3 targetPosition = transform.position + (Vector3)randomDirection;
//         RequestPathTo(targetPosition);
//     }
    
//     private void UpdateAnimator()
//     {
//         if (animator == null) return;
        
//         Vector2 velocity = rb.linearVelocity;
//         if (velocity.sqrMagnitude > 0.01f)
//         {
//             animator.SetFloat("Horizontal", velocity.x);
//             animator.SetFloat("Vertical", velocity.y);
//         }
//         animator.SetFloat("Speed", velocity.sqrMagnitude);
//     }
    
//     protected override void Wander() { }
//     protected override void ApplyMovement() { }

//     private void OnCollisionEnter2D(Collision2D collision)
//     {
//         if (collision.gameObject.CompareTag("Player"))
//         {
//             if (playerHealth != null && !playerHealth.IsDead)
//             {
//                 playerHealth.TakeDamage(damage);
//             }
//         }
//     }

//     private void OnDrawGizmos()
//     {
//         if (!showGizmos || path == null)
//         {
//             return;
//         }

//         switch (currentState)
//         {
//             case CreatureState.Wandering:
//                 Gizmos.color = wanderPathColor;
//                 break;
//             case CreatureState.Chasing:
//                 Gizmos.color = chasePathColor;
//                 break;
//         }

//         for (int i = 0; i < path.Count; i++)
//         {
//             Gizmos.DrawSphere(path[i], waypointGizmoRadius);

//             if (i < path.Count - 1)
//             {
//                 Gizmos.DrawLine(path[i], path[i+1]);
//             }
//         }
//     }
//     #endregion
// }