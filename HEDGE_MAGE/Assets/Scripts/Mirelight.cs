using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Rendering.Universal;

public class Mirelight : MonoBehaviour
{
    // Flicker horror variables
    private float flickerSeed;
    private float flickerSpeed;
    private float blackoutTimer = 0f;
    private float blackoutDuration = 0f;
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
    [Tooltip("Optional: Set to the base of the Mirelight for accurate attack checks.")]
    public Transform attackPoint;

    private Animator animator;
    private Light2D lampLight; 
    private PlayerHealth playerHealth;
    private Transform playerTransform;
    private Vector3 originalPosition;
    private Quaternion originalLightRotation;

    // Flicker parameters (private, per-instance)
    private float flickerPhase;
    private float flickerIntensityMin;
    private float flickerIntensityMax;
    private float blackoutChance;
    private float flickerTimeOffset;
    private float flickerFrequency;
    private float flickerTimer;
    private float flickerPauseTimer;
    private float flickerBurstTimer;
    private float flickerPausedValue;

    [Header("Flicker Randomization Ranges")]
    [Range(0.5f, 5f)] public float flickerSpeedMin = 0.5f;
    [Range(0.5f, 5f)] public float flickerSpeedMax = 5.0f;
    [Range(0.05f, 0.5f)] public float flickerIntensityMinMin = 0.05f;
    [Range(0.05f, 0.5f)] public float flickerIntensityMinMax = 0.5f;
    [Range(0.7f, 2.0f)] public float flickerIntensityMaxMin = 0.7f;
    [Range(1.0f, 2.0f)] public float flickerIntensityMaxMax = 2.0f;
    [Range(0.001f, 0.05f)] public float blackoutChanceMin = 0.001f;
    [Range(0.001f, 0.05f)] public float blackoutChanceMax = 0.05f;
    [Range(0.5f, 3.0f)] public float flickerFrequencyMin = 0.5f;
    [Range(0.5f, 3.0f)] public float flickerFrequencyMax = 3.0f;

    [Header("Mirelight Behavior Control")]
    [Tooltip("How long to stay in Armed state before returning to Idle if no attack occurs (seconds)")]
    public float armedTimeout = 60f;
    [Tooltip("Max Mirelights that can attack per cycle (future use)")]
    public int maxAttackersPerCycle = 1;
    [Tooltip("Cooldown before a new attack cycle can start (future use)")]
    public float cycleCooldown = 10f;

    private float armedTimer = 0f;
    private static bool isAnyMirelightAttacking = false;

    public bool IsIdle => currentState == State.Idle;

    private void Awake()
    {
        // Randomize flicker for each Mirelight using Inspector ranges
        flickerSeed = Random.Range(0f, 1000f);
        flickerSpeed = Random.Range(flickerSpeedMin, flickerSpeedMax);
        flickerPhase = Random.Range(0f, Mathf.PI * 2f);
        flickerIntensityMin = Random.Range(flickerIntensityMinMin, flickerIntensityMinMax);
        flickerIntensityMax = Random.Range(flickerIntensityMaxMin, flickerIntensityMaxMax);
        blackoutChance = Random.Range(blackoutChanceMin, blackoutChanceMax);
        flickerTimeOffset = Random.Range(0f, 1000f);
        flickerFrequency = Random.Range(flickerFrequencyMin, flickerFrequencyMax);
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
        flickerTimer = Random.Range(0f, 1000f); // start at a random offset
        flickerPauseTimer = 0f;
        flickerBurstTimer = 0f;
        flickerPausedValue = 0f;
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
        if(lampLight) lampLight.enabled = true;
    }

    private void Update()
    {
        // Advance per-instance flicker timer
        flickerTimer += Time.deltaTime * flickerSpeed * flickerFrequency;
        if (currentState == State.Flickering)
        {
            HandleFlicker();
        }
        else if (lampLight && lampLight.intensity != 1f)
        {
            lampLight.intensity = 1f;
        }
        if (currentState == State.Armed)
        {
            armedTimer += Time.deltaTime;
            if (lampLight) lampLight.enabled = false;
            // Only allow one attacker at a time
            if (!isAnyMirelightAttacking)
            {
                CheckForPlayerInRange();
            }
            if (armedTimer >= armedTimeout)
            {
                currentState = State.Idle;
                if (lampLight) lampLight.enabled = true;
                if (animator) animator.SetBool("IsArmed", false);
            }
        }
        if (currentState == State.Armed || currentState == State.Attacking)
        {
            if (lampLight) lampLight.enabled = false;
        }
    }

    // Horror flicker logic
    private void HandleFlicker()
    {
        if (lampLight == null) return;

        // Random blackout: occasionally go completely dark for a split second
        if (blackoutTimer > 0f)
        {
            blackoutTimer -= Time.deltaTime;
            lampLight.intensity = 0f;
            return;
        }
        else if (Random.value < blackoutChance * Time.deltaTime * 60f)
        {
            blackoutDuration = Random.Range(0.05f, 0.18f);
            blackoutTimer = blackoutDuration;
            lampLight.intensity = 0f;
            return;
        }

        // Random burst event: spike to max intensity
        if (flickerBurstTimer > 0f)
        {
            flickerBurstTimer -= Time.deltaTime;
            lampLight.intensity = flickerIntensityMax;
            return;
        }
        else if (Random.value < 0.01f * Time.deltaTime * 60f) // 1% chance per frame
        {
            flickerBurstTimer = Random.Range(0.05f, 0.15f);
            lampLight.intensity = flickerIntensityMax;
            return;
        }

        // Random pause event: freeze intensity
        if (flickerPauseTimer > 0f)
        {
            flickerPauseTimer -= Time.deltaTime;
            lampLight.intensity = flickerPausedValue;
            return;
        }
        else if (Random.value < 0.02f * Time.deltaTime * 60f) // 2% chance per frame
        {
            flickerPauseTimer = Random.Range(0.08f, 0.25f);
            flickerPausedValue = Random.Range(flickerIntensityMin, flickerIntensityMax);
            lampLight.intensity = flickerPausedValue;
            return;
        }

        // Fully random strobe flicker
        float intensity = Random.Range(flickerIntensityMin, flickerIntensityMax);
        lampLight.intensity = intensity;
    }

    private void CheckForPlayerInRange()
    {
        if (playerTransform == null || currentState == State.Attacking) return;
        if (Vector2.Distance(transform.position, playerTransform.position) < attackRange && !isAnyMirelightAttacking)
        {
            StartCoroutine(AttackSequence());
        }
    }

    private IEnumerator AttackSequence()
    {
        currentState = State.Attacking;
        isAnyMirelightAttacking = true;
        if (lampLight) lampLight.enabled = false;
        if (animator) animator.SetTrigger("Transform");
        yield return new WaitForSeconds(0.25f); 

        Vector3 startPosition = transform.position;
        Vector3 retreatPosition = startPosition;

        // Track and home in on the player during the lunge
        float travelTime = Vector2.Distance(startPosition, playerTransform.position) / pounceSpeed;
        float elapsedTime = 0f;
        while (elapsedTime < travelTime)
        {
            elapsedTime += Time.deltaTime;
            float t = elapsedTime / travelTime;
            t = t * t * (3f - 2f * t); // Smooth step
            Vector3 currentTarget = playerTransform.position;
            transform.position = Vector3.Lerp(startPosition, currentTarget, t);
            yield return null;
        }
        transform.position = playerTransform.position;

        // Debug: log attack parameters
        Vector2 attackOrigin = attackPoint ? (Vector2)attackPoint.position : (Vector2)transform.position;
        Debug.Log($"Mirelight attack: origin={attackOrigin}, range={attackRange}, playerPos={playerTransform.position}, playerLayer={playerTransform.gameObject.layer}, playerName={playerTransform.gameObject.name}");
        Collider2D[] hits = Physics2D.OverlapCircleAll(attackOrigin, attackRange);
        foreach (var c in hits)
        {
            Debug.Log($"Mirelight attack found collider: {c.gameObject.name} (layer {c.gameObject.layer})");
        }
        Collider2D hit = Physics2D.OverlapCircle(attackOrigin, attackRange, LayerMask.GetMask("Player"));
        if (hit != null)
        {
            PlayerHealth ph = hit.GetComponentInParent<PlayerHealth>();
            if (ph != null)
            {
                ph.TakeDamage(pounceDamage);
                Debug.Log($"Mirelight inflicted {pounceDamage} damage to player (collider hit).");
            }
            else
            {
                Debug.Log("Mirelight hit player collider but no PlayerHealth found (even in parent).");
            }
        }
        else
        {
            Debug.Log("Mirelight attack missed: no player collider in range.");
        }

        yield return new WaitForSeconds(0.3f); // Brief pause after attack

        // Retreat to original position
        float retreatTime = Vector3.Distance(transform.position, retreatPosition) / (pounceSpeed * 0.7f);
        elapsedTime = 0f;
        while (elapsedTime < retreatTime)
        {
            elapsedTime += Time.deltaTime;
            float t = elapsedTime / retreatTime;
            t = t * t * (3f - 2f * t);
            transform.position = Vector3.Lerp(playerTransform.position, retreatPosition, t);
            yield return null;
        }
        transform.position = retreatPosition;

        // Reset Mirelight state
        yield return new WaitForSeconds(0.2f);
        currentState = State.Idle;
        armedTimer = 0f;
        isAnyMirelightAttacking = false;
        if (lampLight) lampLight.enabled = true;
        if (animator) animator.SetBool("IsArmed", false);
    }

    public void StartFlickering()
    {
        if (currentState == State.Idle)
        {
            currentState = State.Flickering;
            if (lampLight) lampLight.enabled = true;
            if (animator) animator.SetBool("IsFlickering", true);
        }
    }

    public void StopFlickering()
    {
        if (currentState == State.Flickering)
        {
            currentState = State.Idle;
            if (animator) animator.SetBool("IsFlickering", false);
            if (lampLight) lampLight.enabled = true;
        }
    }

    public void Arm()
    {
        currentState = State.Armed;
        armedTimer = 0f;
        if (lampLight) lampLight.enabled = false;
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