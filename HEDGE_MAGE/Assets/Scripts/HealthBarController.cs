using UnityEngine;
using UnityEngine.UI; // Required for working with UI elements like Slider

public class HealthBarController : MonoBehaviour
{
    [Header("Health Bar Components")]
    [Tooltip("The UI Slider that represents the health bar.")]
    public Slider healthSlider;

    [Header("Data Source")]
    [Tooltip("The PlayerHealth script to get health data from.")]
    public PlayerHealth playerHealth;

    void Start()
    {
        if (healthSlider == null || playerHealth == null)
        {
            Debug.LogError("HealthBarController is missing references.");
            return;
        }

        healthSlider.maxValue = playerHealth.MaxHealth;
        healthSlider.value = playerHealth.CurrentHealth;

        playerHealth.OnHealthChanged += UpdateSlider;
    }

    private void UpdateSlider(int current, int max)
    {
        healthSlider.value = current;
}


    void Update()
    {
        if (playerHealth == null)
        {
            healthSlider.gameObject.SetActive(false);
            return;
        }

        // --- CORRECTED: Uses the public property with a capital letter ---
        healthSlider.value = playerHealth.CurrentHealth;
        Debug.Log($"Updating Health Slider: {playerHealth.CurrentHealth}/{playerHealth.MaxHealth}");

    }
}