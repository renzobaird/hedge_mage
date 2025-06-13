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