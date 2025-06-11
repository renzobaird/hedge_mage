using UnityEngine;
using System.Collections.Generic;

public class StraightChaser : BaseCreature
{
    // ... (No changes to fields or other methods like Start, Update, UpdateState, etc.) ...
    
    private void FollowPath()
    {
        if (path == null || currentWaypointIndex >= path.Count)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector3 targetWaypoint = path[currentWaypointIndex];
        Vector2 direction = targetWaypoint - transform.position;
        Vector2 moveVelocity = Vector2.zero;

        // A small tolerance to prevent jittering when the chaser is very close to alignment.
        float alignmentTolerance = 0.05f;

        // Decide whether to move horizontally or vertically.
        // FIX: Now using 'alignmentTolerance' to create a small "dead zone" for stability.
        // This prevents rapid switching between horizontal and vertical movement.
        if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y) + alignmentTolerance)
        {
            // Move horizontally
            moveVelocity = new Vector2(Mathf.Sign(direction.x) * moveSpeed, 0);
        }
        else
        {
            // Move vertically
            moveVelocity = new Vector2(0, Mathf.Sign(direction.y) * moveSpeed);
        }
        
        rb.linearVelocity = moveVelocity;

        // Check if we are close enough to the waypoint to advance to the next one.
        if (Vector2.Distance(transform.position, targetWaypoint) < waypointProximity)
        {
            currentWaypointIndex++;
        }
    }
    
    #region Unchanged Methods
    // The rest of your StraightChaser script remains the same.
    private enum CreatureState { Wandering, Chasing }
    private CreatureState currentState;

    private AStarGridManager gridManager;
    private List<Vector3> path;
    private int currentWaypointIndex;
    private float pathRequestCooldown = 0.5f;
    private float lastPathRequestTime;

    [Header("Pathfinding Settings")]
    public float waypointProximity = 0.2f;
    public float wanderRadius = 8f;

    [Header("Gizmo Settings")]
    public bool showGizmos = true;
    public Color wanderPathColor = Color.cyan;
    public Color chasePathColor = Color.red;
    public float waypointGizmoRadius = 0.1f;

    private Animator animator;
    private PlayerHealth playerHealth;

    protected override void Start()
    {
        base.Start();
        animator = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();

        gridManager = FindFirstObjectByType<AStarGridManager>();
        if (gridManager == null)
        {
            Debug.LogError("AStarGridManager not found! The creature cannot pathfind.");
            this.enabled = false;
            return;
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
            }
        }
        
        UpdateState();
        UpdateAnimator();
    }

    private void FixedUpdate()
    {
        FollowPath();
    }

    private void UpdateState()
    {
        float distanceToPlayer = (player != null) ? Vector2.Distance(transform.position, player.transform.position) : Mathf.Infinity;

        switch (currentState)
        {
            case CreatureState.Wandering:
                if (distanceToPlayer < detectionRange)
                {
                    Debug.Log("Player detected — switching to Chasing.");
                    currentState = CreatureState.Chasing;
                    path = null;
                }
                else if (path == null || currentWaypointIndex >= path.Count)
                {
                    StartWandering();
                }
                break;

            case CreatureState.Chasing:
                if (distanceToPlayer > detectionRange * 1.2f)
                {
                    Debug.Log("Player lost — switching to Wandering.");
                    currentState = CreatureState.Wandering;
                    path = null;
                    return;
                }

                if (Time.time > lastPathRequestTime + pathRequestCooldown)
                {
                    lastPathRequestTime = Time.time;
                    RequestPathTo(player.transform.position);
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

    private void StartWandering()
    {
        Vector2 randomDirection = Random.insideUnitCircle.normalized * wanderRadius;
        Vector3 targetPosition = transform.position + (Vector3)randomDirection;
        RequestPathTo(targetPosition);
    }
    
    private void UpdateAnimator()
    {
        if (animator == null) return;
        
        Vector2 velocity = rb.linearVelocity;
        if (velocity.sqrMagnitude > 0.01f)
        {
            animator.SetFloat("Horizontal", velocity.x);
            animator.SetFloat("Vertical", velocity.y);
        }
        animator.SetFloat("Speed", velocity.sqrMagnitude);
    }
    
    protected override void Wander() { }
    protected override void ApplyMovement() { }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            if (playerHealth != null && !playerHealth.IsDead)
            {
                playerHealth.TakeDamage(damage);
            }
        }
    }

    private void OnDrawGizmos()
    {
        if (!showGizmos || path == null)
        {
            return;
        }

        switch (currentState)
        {
            case CreatureState.Wandering:
                Gizmos.color = wanderPathColor;
                break;
            case CreatureState.Chasing:
                Gizmos.color = chasePathColor;
                break;
        }

        for (int i = 0; i < path.Count; i++)
        {
            Gizmos.DrawSphere(path[i], waypointGizmoRadius);

            if (i < path.Count - 1)
            {
                Gizmos.DrawLine(path[i], path[i+1]);
            }
        }
    }
    #endregion
}






// using UnityEngine;

// public class StraightChaser : BaseCreature
// {
//     private Vector2 lastValidDirection;
//     private float damageCooldown = 1.5f;
//     private float lastDamageTime = -Mathf.Infinity;
//     private Animator animator;

//     // Add a variable to cache the PlayerHealth component
//     private PlayerHealth playerHealth;

//     protected override void Start()
//     {
//         base.Start();
//         animator = GetComponent<Animator>();
//         if (rb == null) rb = GetComponent<Rigidbody2D>();
//         if (rb == null) Debug.LogError("StraightChaser: Rigidbody2D not found!");

//         movement = GetRandomDirection();
//         lastValidDirection = movement;
//         lastDamageTime = -damageCooldown;

//         // Attempt to get the PlayerHealth component at the start if player exists
//         if (player != null)
//         {
//             playerHealth = player.GetComponent<PlayerHealth>();
//             if (playerHealth == null)
//             {
//                 Debug.LogWarning($"StraightChaser: Player GameObject found, but it doesn't have a PlayerHealth component.");
//             }
//         }
//     }

//     protected override void Update()
//     {
//         // --- Modification Starts Here ---

//         // 1. Ensure we have the player and PlayerHealth references
//         // (Could also re-find player if null, depending on game design)
//         if (player == null)
//         {
//             Wander(); // No player in scene, just wander
//             return;
//         }
//         // If we didn't get playerHealth in Start, try again (optional, good if player spawns later)
//         if (playerHealth == null)
//         {
//              playerHealth = player.GetComponent<PlayerHealth>();
//              if (playerHealth == null) {
//                   Wander(); // Player exists but no health component? Wander.
//                   return;
//              }
//         }

//         // 2. Check if the player is dead
//         if (playerHealth.IsDead)
//         {
//             Wander(); // Player is dead, revert to wandering behavior
//         }
//         else // Player exists, has health component, and is NOT dead
//         {
//             // Original chase/wander logic based on distance
//             float distance = Vector2.Distance(transform.position, player.transform.position);
//             if (distance < detectionRange)
//             {
//                 // Chase alive player
//                 movement = (player.transform.position - transform.position).normalized;
//                 lastValidDirection = movement;
//             }
//             else
//             {
//                 // Player is alive but too far away
//                 Wander();
//             }
//         }
//         // --- Modification Ends Here ---

//         // Note: ApplyMovement() call moved to FixedUpdate in the previous step

//         if (Mathf.Abs(movement.x) > Mathf.Abs(movement.y))
//         {
//             movement.y = 0;
//         }
//         else
//         {
//             movement.x = 0;
//         }

//         if (animator != null)
//         {
//             animator.SetFloat("Horizontal", movement.x);
//             animator.SetFloat("Vertical", movement.y);
//         }
//     }

//     // FixedUpdate remains the same - applies the 'movement' vector calculated in Update
//     protected virtual void FixedUpdate()
//     {
//         ApplyMovement();
//     }

//     //inserted 5/2
//     private void OnCollisionEnter2D(Collision2D collision)
//     {
//         if (collision.gameObject.CompareTag("Player"))
//         {
//             if (playerHealth != null && Time.time >= lastDamageTime + damageCooldown)
//             {
//                 playerHealth.TakeDamage(damage);
//                 lastDamageTime = Time.time;
//                 Debug.Log($"{gameObject.name} hit player. Attempting {damage} damage.");
//             }
//         }
//         else
//         {
//             // Try up to 4 directions, pick one that gets us closer to player
//             Vector2 bestDir = Vector2.zero;
//             float shortestDist = float.MaxValue;
//             Vector2[] directions = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };

//             foreach (Vector2 dir in directions)
//             {
//                 if (dir == -movement) continue; // Don't go backward

//                 Vector2 testPos = (Vector2)transform.position + dir;
//                 float testDist = Vector2.Distance(testPos, player.transform.position);

//                 if (testDist < shortestDist)
//                 {
//                     shortestDist = testDist;
//                     bestDir = dir;
//                 }
//             }

//             if (bestDir != Vector2.zero)
//             {
//                 movement = bestDir;
//                 lastValidDirection = bestDir;
//             }
//         }
//     }


//     // private void OnCollisionEnter2D(Collision2D collision)
//     // {
//     //     if (collision.gameObject.CompareTag("Player"))
//     //     {
//     //         // No changes needed here. If the player is dead, playerHealth.TakeDamage
//     //         // will likely do nothing anyway due to its internal checks.
//     //         // The chaser's own cooldown prevents spamming damage attempts.
//     //         if (playerHealth != null && Time.time >= lastDamageTime + damageCooldown)
//     //         {
//     //             playerHealth.TakeDamage(damage);
//     //             lastDamageTime = Time.time;
//     //             Debug.Log($"{gameObject.name} hit player. Attempting {damage} damage.");
//     //         }
//     //     }
//     //     //INSERTED 5/2
//     //     else
//     //     {
//     //         // Try up to 5 new directions that aren't the current or reverse direction
//     //         for (int i = 0; i < 5; i++)
//     //         {
//     //             Vector2 newDir = GetRandomDirection();
//     //             if (newDir != movement && newDir != -movement)
//     //             {
//     //                 movement = newDir;
//     //                 lastValidDirection = newDir;
//     //                 break;
//     //             }
//     //         }
//     //     }

//     //     // else
//     //     // {
//     //     //     movement = GetRandomDirection();
//     //     //     lastValidDirection = movement;
//     //     // }
//     // }

//     // INSERTED 5/2
//     protected override void Wander()
//     {
//         // Increase chance of changing direction from 1% to 10%
//         if (Random.Range(0f, 100f) < 10f)
//         {
//             Vector2 newDirection = GetRandomDirection();

//             // Ensure it doesn't pick the opposite of its last direction
//             if (newDirection != -lastValidDirection)
//             {
//                 movement = newDirection;
//                 lastValidDirection = newDirection;
//             }
//         }
//         else
//         {
//             movement = lastValidDirection;
//         }
//     }


//     // protected override void Wander()
//     // {
//     //     // Keep wandering logic simple for now
//     //     if (Random.Range(0f, 100f) < 1f)
//     //     {
//     //         movement = GetRandomDirection();
//     //         lastValidDirection = movement;
//     //     }
//     //     else
//     //     {
//     //          movement = lastValidDirection;
//     //     }
//     //     // IMPORTANT: Ensure wander doesn't accidentally use player position
//     //     // This implementation seems safe as it uses random/last direction.
//     // }

//     private Vector2 GetRandomDirection()
//     {
//         Vector2[] directions = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
//         return directions[Random.Range(0, directions.Length)];
//     }
//     // inserted 5/2
    



//     protected override void ApplyMovement()
//     {
//         if (rb != null)
//         {
            
//              // Check if player is dead AND movement is non-zero (still wandering)
//              if (playerHealth != null && playerHealth.IsDead && movement != Vector2.zero) {
                 
//              }

//              rb.linearVelocity = movement.normalized * moveSpeed;
//         }
//     }
// }