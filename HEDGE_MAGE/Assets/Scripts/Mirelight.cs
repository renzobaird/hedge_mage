using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class Mirelight : MonoBehaviour
{
    // A static list so the CreatureManager can easily find and command all Mirelights
    public static List<Mirelight> AllMirelights = new List<Mirelight>();

    private enum State { Idle, Flickering, Armed, Attacking }
    private State currentState = State.Idle;

    [Header("Mirelight Settings")]
    [Tooltip("The radius within which the player will trigger the pounce attack.")]
    public float attackRange = 4f;
    [Tooltip("How fast the Mirelight lunges at the player.")]
    public float pounceSpeed = 20f;
    [Tooltip("The damage dealt on a successful pounce.")]
    public int pounceDamage = 25;

    private Animator animator;
    private PlayerHealth playerHealth;
    private Transform playerTransform;
    private Vector3 originalPosition;
    private Quaternion originalRotation;

    // Public property to allow the manager to check if this Mirelight is available to be armed
    public bool IsIdle => currentState == State.Idle;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        originalPosition = transform.position;
        originalRotation = transform.rotation;
    }

    private void OnEnable()
    {
        AllMirelights.Add(this);
    }

    private void OnDisable()
    {
        AllMirelights.Remove(this);
    }

    private void Start()
    {
        // Find the player once at the start
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerHealth = playerObj.GetComponent<PlayerHealth>();
        }
    }

    private void Update()
    {
        // The only thing a Mirelight "thinks" about on its own is whether to attack when armed.
        if (currentState == State.Armed)
        {
            CheckForPlayerInRange();
        }
    }

    private void CheckForPlayerInRange()
    {
        if (playerTransform == null) return;

        if (Vector2.Distance(transform.position, playerTransform.position) < attackRange)
        {
            // Player is in range! Spring the trap.
            StartCoroutine(AttackSequence());
        }
    }

    // This is the main attack logic
    private IEnumerator AttackSequence()
    {
        // 1. Enter the Attacking state to prevent this from being called again
        currentState = State.Attacking;

        // 2. Trigger the transform animation
        if (animator) animator.SetTrigger("Transform");
        
        // Wait for the transform animation to have a moment to play
        yield return new WaitForSeconds(0.5f);

        // 3. Pounce at the player's position at the moment the attack began
        Vector3 startPosition = transform.position;
        Vector3 targetPosition = playerTransform.position;
        float journeyDuration = Vector3.Distance(startPosition, targetPosition) / pounceSpeed;
        float elapsedTime = 0f;

        while (elapsedTime < journeyDuration)
        {
            transform.position = Vector3.Lerp(startPosition, targetPosition, elapsedTime / journeyDuration);
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        transform.position = targetPosition; // Ensure it reaches the exact spot

        // 4. Deal damage and play an impact effect
        if (playerHealth != null)
        {
             // A simple distance check to confirm the hit
            if (Vector2.Distance(transform.position, playerTransform.position) < 1.0f)
            {
                playerHealth.TakeDamage(pounceDamage);
            }
        }
        if (animator) animator.SetTrigger("Impact");
        yield return new WaitForSeconds(0.5f); // Brief pause after impact

        // 5. De-morph and return to its original position
        Vector3 afterAttackPos = transform.position;
        elapsedTime = 0f;
        journeyDuration = Vector3.Distance(afterAttackPos, originalPosition) / pounceSpeed;
        
        if (animator) animator.SetTrigger("DeMorph"); // Start de-morphing while returning
        
        while (elapsedTime < journeyDuration)
        {
            transform.position = Vector3.Lerp(afterAttackPos, originalPosition, elapsedTime / journeyDuration);
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        // 6. Reset to its original state, ready for the next cycle
        transform.position = originalPosition;
        transform.rotation = originalRotation;
        currentState = State.Idle;
    }


    // --- Public methods for the CreatureManager to call ---
    public void StartFlickering()
    {
        if (currentState == State.Idle)
        {
            currentState = State.Flickering;
            if (animator) animator.SetBool("IsFlickering", true);
        }
    }

    public void StopFlickering()
    {
        if (currentState == State.Flickering)
        {
            currentState = State.Idle;
            if (animator) animator.SetBool("IsFlickering", false);
        }
    }

    public void Arm()
    {
        currentState = State.Armed;
        // When armed, it stops flickering and might have a subtle "tell" animation, like a steady, intense glow.
        if (animator) animator.SetBool("IsFlickering", false);
        if (animator) animator.SetBool("IsArmed", true);
    }
}