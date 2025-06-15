using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Rendering.Universal;

public class Mirelight : MonoBehaviour
{
    public static List<Mirelight> AllMirelights = new List<Mirelight>();

    private enum State { Idle, Flickering, Armed, Attacking }
    private State currentState = State.Idle;

    [Header("Mirelight Settings")]
    public float attackRange = 4f;
    public float pounceSpeed = 20f;
    public int pounceDamage = 25;

    [Header("Component Links")]
    [Tooltip("Drag the child object that holds the Light 2D component here.")]
    public Transform lightConeTransform;

    private Animator animator;
    private Light2D lampLight; 
    private PlayerHealth playerHealth;
    private Transform playerTransform;
    private Vector3 originalPosition;
    private Quaternion originalLightRotation;

    public bool IsIdle => currentState == State.Idle;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (lightConeTransform != null)
        {
            lampLight = lightConeTransform.GetComponent<Light2D>(); 
        }
        originalPosition = transform.position;
        if (lightConeTransform != null)
        {
            originalLightRotation = lightConeTransform.rotation;
        }
    }

    private void OnEnable() { AllMirelights.Add(this); }
    private void OnDisable() { AllMirelights.Remove(this); }

    private void Start()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerHealth = playerObj.GetComponent<PlayerHealth>();
        }
        if(lampLight) lampLight.enabled = false;
    }

    private void Update()
    {
        if (currentState == State.Armed)
        {
            CheckForPlayerInRange();
        }
    }

    private void CheckForPlayerInRange()
    {
        if (playerTransform == null || currentState == State.Attacking) return;

        if (Vector2.Distance(transform.position, playerTransform.position) < attackRange)
        {
            StartCoroutine(AttackSequence());
        }
    }

    private IEnumerator AttackSequence()
    {
        currentState = State.Attacking;
        if (animator) animator.SetTrigger("Transform");
        
        yield return new WaitForSeconds(0.25f); 

        Vector3 startPosition = transform.position;
        Vector3 targetPosition = playerTransform.position;

        Vector2 directionToPlayer = (targetPosition - startPosition).normalized;
        float angle = Mathf.Atan2(directionToPlayer.y, directionToPlayer.x) * Mathf.Rad2Deg;
        Quaternion attackRotation = Quaternion.Euler(0, 0, angle - 90);
        if (lightConeTransform != null)
        {
            lightConeTransform.rotation = attackRotation;
        }

        float journeyDuration = Vector3.Distance(startPosition, targetPosition) / pounceSpeed;
        float elapsedTime = 0f;

        while (elapsedTime < journeyDuration)
        {
            transform.position = Vector3.Lerp(startPosition, targetPosition, elapsedTime / journeyDuration);
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        transform.position = targetPosition;

        if (playerHealth != null && Vector2.Distance(transform.position, playerTransform.position) < 1.5f)
        {
            playerHealth.TakeDamage(pounceDamage);
        }
        if (animator) animator.SetTrigger("Impact");
        yield return new WaitForSeconds(0.5f);

        if (animator) animator.SetTrigger("DeMorph");

        Vector3 afterAttackPos = transform.position;
        elapsedTime = 0f;
        journeyDuration = Vector3.Distance(afterAttackPos, originalPosition) / (pounceSpeed * 0.5f); 
        
        while (elapsedTime < journeyDuration)
        {
            transform.position = Vector3.Lerp(afterAttackPos, originalPosition, elapsedTime / journeyDuration);
            if (lightConeTransform != null)
            {
                lightConeTransform.rotation = Quaternion.Slerp(attackRotation, originalLightRotation, elapsedTime / journeyDuration);
            }
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        transform.position = originalPosition;
        if (lightConeTransform != null)
        {
            lightConeTransform.rotation = originalLightRotation;
        }
        
        if(animator) animator.SetBool("IsArmed", false);
        currentState = State.Idle;
    }
    
    public void StartFlickering()
    {
        if (currentState == State.Idle)
        {
            currentState = State.Flickering;
            if(lampLight) lampLight.enabled = true;
            if (animator) animator.SetBool("IsFlickering", true);
        }
    }

    public void StopFlickering()
    {
        if (currentState == State.Flickering)
        {
            currentState = State.Idle;
            if (animator) animator.SetBool("IsFlickering", false);
            if(lampLight) lampLight.enabled = false;
        }
    }

    public void Arm()
    {
        currentState = State.Armed;
        if(lampLight) lampLight.enabled = true;
        if (animator) animator.SetBool("IsFlickering", false);
        if (animator) animator.SetBool("IsArmed", true);
    }
    
    // --- GIZMOS ADDED BACK FOR DEBUGGING ---
    private void OnDrawGizmos()
    {
        // Set the Gizmo color based on the current state to help debug
        switch (currentState)
        {
            case State.Idle:
                Gizmos.color = Color.gray;
                break;
            case State.Flickering:
                Gizmos.color = Color.yellow;
                break;
            case State.Armed:
                Gizmos.color = Color.red;
                break;
            case State.Attacking:
                Gizmos.color = Color.magenta;
                break;
        }

        // Draw a wire sphere to show the attack range, colored by its current state
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}