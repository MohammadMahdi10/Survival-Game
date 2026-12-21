using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Handles the player's stats and survival mechanics.
/// Manages health, stamina, hunger, damage reduction, difficulty scaling, and death.
public class PlayerStats : MonoBehaviour
{
    [Header("Health")]
    public float maxHealth = 100f;
    public float currentHealth = 100f;

    public float healthGain = 1f;

    [Header("UI")]
    public GameObject gameOverUI;

    [Header("Stamina")]
    public float maxStamina = 100f;
    public float currentStamina = 100f;

    public float staminaGain = 10f;
    public float staminaDrain = 10f;

    public bool staminaGaining = false;

    public float staminaCooldownDuration = 5f;
    private float staminaRegenRate = 10f;
    private bool staminaCooldownReady = false;
    private Coroutine staminaCooldownCoroutine;

    [Header("Hunger")]
    public float maxHunger = 100f;
    public float currentHunger = 100f;

    public float hungerGain = 1f;
    public float hungerDrain = 1f;

    private float remainingHungerGain = 0f;
    public bool hungerGaining = false;

    public float hungerCooldownDuration = 10f;
    private bool hungerCooldownReady = true;
    private Coroutine hungerCooldownCoroutine;

    [Header("Combat")]
    public float damageReduction = 1f;

    private bool sprinting;
    private bool blocking;
    private bool isDead = false;

    [Header("Stat Bar Fills")]
    public Image healthFill;
    public Image hungerFill;
    public Image staminaFill;

    [Header("Hardcore Mode")]
    public DayNightManager dayNightManager;
    public GameObject respawnButton;

    [Header("Hardcore Stat Multipliers")]
    public float hardcoreHealthMultiplier = 0.8f;
    public float hardcoreStaminaMultiplier = 0.8f;
    public float hardcoreHungerDrainMultiplier = 1.5f;

    private bool hardcoreStatsApplied = false;

    [Header("World Difficulty")]
    public WorldDifficultyManager worldDifficultyManager;

    public float worldHealthPenalty = 0.4f;
    public float worldStaminaPenalty = 0.4f;

    private float baseMaxHealth;
    private float baseMaxStamina;
    private float baseHungerDrain;

    /// Initialises the player's stats and stores their base values.
    /// Hides the Game Over UI and ensures current stats are within their limits.
    private void Awake()
    {
        currentHealth = Mathf.Clamp(currentHealth, 0f, maxHealth);
        currentStamina = Mathf.Clamp(currentStamina, 0f, maxStamina);
        currentHunger = Mathf.Clamp(currentHunger, 0f, maxHunger);

        if (gameOverUI != null)
            gameOverUI.SetActive(false);

        baseMaxHealth = maxHealth;
        baseMaxStamina = maxStamina;
        baseHungerDrain = hungerDrain;
    }

    // Updates the stats in time and adds a feed button
    private void Update()
    {
        if (dayNightManager != null && dayNightManager.hardcoreMode && !hardcoreStatsApplied) {
            ApplyHardcoreStats();
        }

        UpdateDifficultyStats();
        UpdateStatBars();

        if (Input.GetKeyDown("q")){
            GainHunger(20f);
        }

        if (currentHunger <= 20f)
        {
            staminaRegenRate = 0f;
        }
        else
        {
            staminaRegenRate = staminaGain;
        }
        UpdateStamina();
        UpdateHunger();
    }

    //Calculates how stamina should be updated per frame as well as use a cooldown for regen
    private void UpdateStamina()
    {
        float drainMultiplier = 0f;

        if (sprinting)
            drainMultiplier += 1f;

        if (blocking)
            drainMultiplier += 1f;

        if (drainMultiplier > 0f)
        {
            staminaGaining = false;
            staminaCooldownReady = false;

            if (staminaCooldownCoroutine != null)
            {
                StopCoroutine(staminaCooldownCoroutine);
                staminaCooldownCoroutine = null;
            }

            ChangeStamina(-staminaDrain * drainMultiplier * Time.deltaTime);

            if (currentStamina <= 0f)
            {
                sprinting = false;
                blocking = false;
                damageReduction = 1f;
            }
        }
        else
        {
            if (staminaCooldownCoroutine == null && !staminaCooldownReady)
            {
                staminaCooldownCoroutine = StartCoroutine(StaminaCooldown());
            }

            if (staminaCooldownReady && currentStamina < maxStamina)
            {
                staminaGaining = true;

                ChangeStamina(staminaRegenRate * Time.deltaTime);
            }
            
            else if (currentStamina >= maxStamina)
            {
                staminaGaining = false;
            }
        }
    }

    //Calculates how hunger should be updated per frame as well as use a cooldown for regen
    private void UpdateHunger()
    {
        if (currentHunger == 0)
        {
            TakeDamage(Time.deltaTime);
        }

        if (hungerCooldownReady && !hungerGaining)
        {
            ChangeHunger(-hungerDrain * Time.deltaTime);
        }
        if (hungerGaining && remainingHungerGain > 0f)
        {
            ChangeHunger(hungerGain * Time.deltaTime);
            remainingHungerGain -= hungerGain * Time.deltaTime;

            if (remainingHungerGain <= 0f || currentHunger >= maxHunger)
            {
                hungerGaining = false;
                remainingHungerGain = 0f;
            }
        }
    }

    /// Updates whether the player is sprinting.
    /// Prevents sprinting when the player has no stamina remaining.
    public void SetSprinting(bool active)
    {
        sprinting = active && currentStamina > 0f;
    }

    /// Updates whether the player is blocking.
    /// Reduces incoming damage while blocking and restores normal damage when blocking stops.
    public void SetBlocking(bool active)
    {
        blocking = active && currentStamina > 0f;
        damageReduction = blocking ? 0.1f : 1f;
    }

    /// Handles the player's death.
    /// Displays the Game Over UI, disables player controls, and freezes the game.
    /// Hides the respawn button when hardcore mode is active.
    private void Die()
    {
        isDead = true;
        Debug.Log("Player has died!");

        // Displays the Game Over overlay.
        if (gameOverUI != null)
            gameOverUI.SetActive(true);

        if (dayNightManager != null && dayNightManager.hardcoreMode) {
            if (respawnButton != null) {
                respawnButton.SetActive(false);
            }
        }

        // Unlocks and displays the cursor for button interaction.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Disables movement, camera, and other scripts on the player and its children.
        MonoBehaviour[] scripts = GetComponentsInChildren<MonoBehaviour>();
        foreach (var script in scripts)
        {
            if (script != this)
            {
                script.enabled = false;
            }
        }

        // Freezes the game when the player dies.
        Time.timeScale = 0f;
    }

    /// Restarts the current scene.
    /// Resets the game's time scale before reloading the scene.
    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }


    /// Changes the player's stamina by the specified amount.
    /// Allows stamina to increase or decrease without exceeding its limits.
    public void ChangeStamina(float amount)
    {
        currentStamina = Mathf.Clamp(
            currentStamina + amount, 0f, maxStamina
        );
    }

    // Creates a cooldown timer for stamina
    private IEnumerator StaminaCooldown()
    {
        staminaCooldownReady = false;

        yield return new WaitForSeconds(staminaCooldownDuration);

        staminaCooldownReady = true;
        staminaCooldownCoroutine = null;
    }

    /// Changes the player's hunger by the specified amount.
    /// Allows hunger to increase or decrease without exceeding its limits.
    public void ChangeHunger(float amount)
    {
        currentHunger = Mathf.Clamp(
            currentHunger + amount, 0f, maxHunger
        );
    }

    // Creates a cooldown timer for hunger
    private IEnumerator HungerCooldown(float duration)
    {
        hungerCooldownReady = false;
        yield return new WaitForSeconds(duration);
        hungerCooldownReady = true;
        hungerCooldownCoroutine = null;
    }

    // Adds hunger to the player and heals the player based on the hunger
    public void GainHunger(float amount)
    {
        if (amount <= 0f)
            return;

        float actualGain = Mathf.Min(amount, maxHunger - currentHunger);

        float healthAmount;

        if (Mathf.Ceil(Mathf.Clamp(currentHunger+amount,0,maxHunger)) >= maxHunger)
        {
            healthAmount = (actualGain/2f) + (currentHunger - actualGain);
        }

        else
        {
            healthAmount = actualGain/2f;
        }

        if (actualGain > 0f)
        {
            remainingHungerGain += amount;
            hungerGaining = true;

            if (hungerCooldownCoroutine != null)
            {
                StopCoroutine(hungerCooldownCoroutine);
            }

            hungerCooldownCoroutine = StartCoroutine(
                HungerCooldown(hungerCooldownDuration)
            );
        }

        Heal(healthAmount);
    }

    /// Changes the player's health by the specified amount.
    /// Allows health to increase or decrease without exceeding its limits.
    public void ChangeHealth(float amount)
    {
        currentHealth = Mathf.Clamp(
            currentHealth + amount, 0f, maxHealth
        );
    }

    // Calculates damage and take the damage from the player
    public void TakeDamage(float amount)
    {
        if (isDead) return;

        currentHealth = Mathf.Clamp(
            currentHealth - (damageReduction * amount),
            0f, maxHealth
        );

        if (currentHealth <= 0f)
            Die();
    }

    // Starts the healing with amounts for the player.
    public void Heal(float amount)
    {
        if (amount <= 0f)
            return;

        StartCoroutine(HealthGain(amount));
    }

    // Heals the player gradually.
    private IEnumerator HealthGain(float healthAmount)
    {
        while (healthAmount > 0f && currentHealth < maxHealth)
        {
            float actualGain = Mathf.Min(
                healthGain * Time.deltaTime,
                healthAmount
            );

            ChangeHealth(actualGain);

            healthAmount -= actualGain;

            yield return null;
        }
    }

    /// Updates the health, hunger, and stamina UI bars.
    /// Sets each bar's fill amount based on the player's current stats.
    private void UpdateStatBars()
    {
        if (healthFill != null)
            healthFill.fillAmount = currentHealth / maxHealth;

        if (hungerFill != null)
            hungerFill.fillAmount = currentHunger / maxHunger;

        if (staminaFill != null)
            staminaFill.fillAmount = currentStamina / maxStamina;
    }

    /// Marks hardcore stat adjustments as applied.
    /// Prevents hardcore stats from being applied more than once.
    private void ApplyHardcoreStats() {
        if (hardcoreStatsApplied) {
            return;
        }

        hardcoreStatsApplied = true;
    }

    /// Adjusts the player's maximum health, stamina, and hunger drain.
    /// Applies hardcore mode multipliers and penalties based on world difficulty.
    /// Keeps current health and stamina within their updated maximum values.
    public void UpdateDifficultyStats() {
        float difficulty = worldDifficultyManager != null ? worldDifficultyManager.worldDifficulty : 1f;

        float increase = Mathf.Max(0f, difficulty - 1f);

        float hardcoreHealth = hardcoreStatsApplied ? hardcoreHealthMultiplier : 1f;
        float hardcoreStamina = hardcoreStatsApplied ? hardcoreStaminaMultiplier : 1f;
        float hardcoreHunger = hardcoreStatsApplied ? hardcoreHungerDrainMultiplier : 1f;

        float newMaxHealth = baseMaxHealth * hardcoreHealth * Mathf.Max(0.1f, 1f - increase * worldHealthPenalty);
        float newMaxStamina = baseMaxStamina * hardcoreStamina * Mathf.Max(0.1f, 1f - increase * worldStaminaPenalty);

        maxHealth = newMaxHealth;
        maxStamina = newMaxStamina;

        currentHealth = Mathf.Min(currentHealth, maxHealth);
        currentStamina = Mathf.Min(currentStamina, maxStamina);

        hungerDrain = baseHungerDrain * hardcoreHunger * difficulty;
    }
}
