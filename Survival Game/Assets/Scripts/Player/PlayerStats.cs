using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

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
    private bool isDead;
    private bool hasSpawn;
    private Vector3 firstSpawn;
    private ProceduralTerrainStreamer terrain;
    private readonly List<MonoBehaviour> suspended = new();
    private float protectedUntil;
    private Button respawnControl;

    private void Start()
    {
        terrain = FindFirstObjectByType<ProceduralTerrainStreamer>();
        RememberSpawn();
        if (!dayNightManager) dayNightManager = FindFirstObjectByType<DayNightManager>();
        if (!respawnButton && gameOverUI)
        {
            foreach (var control in gameOverUI.GetComponentsInChildren<Button>(true))
                if (control.name.Replace(" ", "") == "RespawnButton")
                {
                    respawnButton = control.gameObject;
                    break;
                }
        }
        if (respawnButton)
        {
            respawnControl = respawnButton.GetComponent<Button>();
            if (respawnControl && respawnControl.onClick.GetPersistentEventCount() == 0)
                respawnControl.onClick.AddListener(RestartGame);
        }
    }

    private void RememberSpawn()
    {
        if (hasSpawn || (terrain && !terrain.WorldReady)) return;
        firstSpawn = transform.position;
        hasSpawn = true;
    }

    private void OnDestroy()
    {
        if (respawnControl) respawnControl.onClick.RemoveListener(RestartGame);
    }

    [Header("Stat Bar Fills")]
    public Image healthFill;
    public Image hungerFill;
    public Image staminaFill;

    [Header("Clock and respawn")]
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

    private void Update()
    {
        if (isDead)
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) RestartGame();
            return;
        }
        RememberSpawn();
        if (currentHealth <= 0f)
        {
            Die();
            return;
        }
        UpdateStatBars();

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

    private void UpdateHunger()
    {
        if (currentHunger == 0)
        {
            TakeDamage(Time.deltaTime);
            if (isDead) return;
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

    public void SetSprinting(bool active)
    {
        sprinting = active && currentStamina > 0f;
    }

    public void SetBlocking(bool active)
    {
        blocking = active && currentStamina > 0f;
        damageReduction = blocking ? 0.1f : 1f;
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;
        currentHealth = 0f;
        UpdateStatBars();
        StopAllCoroutines();
        staminaCooldownCoroutine = null;
        hungerCooldownCoroutine = null;
        var panel = GetComponentInChildren<FurnacePanel>(true);
        if (panel && panel.IsOpen) panel.Close();
        var movement = GetComponent<PlayerMovement>();
        if (movement) movement.StopMovement();
        suspended.Clear();
        foreach (var script in GetComponentsInChildren<MonoBehaviour>())
        {
            if (script == this || !script.enabled) continue;
            suspended.Add(script);
            script.enabled = false;
        }
        if (gameOverUI) gameOverUI.SetActive(true);
        if (respawnButton) respawnButton.SetActive(true);
        if (respawnControl) respawnControl.interactable = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;
    }

    public void Respawn() => RestartGame();

    public void RestartGame()
    {
        if (!isDead) return;
        if (terrain && terrain.IsInsideCave) terrain.ResumeOutdoorWorld();
        if (!RespawnAnchor.TryDestination(transform, out var position))
            position = hasSpawn ? firstSpawn : transform.position;
        var controller = GetComponent<CharacterController>();
        bool resume = controller && controller.enabled;
        if (resume) controller.enabled = false;
        transform.position = position;
        if (TryGetComponent<Rigidbody>(out var body))
        {
            body.position = position;
            if (!body.isKinematic)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }
        Physics.SyncTransforms();
        if (resume) controller.enabled = true;
        currentHealth = maxHealth;
        currentStamina = maxStamina;
        currentHunger = maxHunger;
        remainingHungerGain = 0f;
        staminaCooldownReady = hungerCooldownReady = true;
        staminaGaining = hungerGaining = false;
        blocking = sprinting = false;
        damageReduction = 1f;
        protectedUntil = Time.time + 1.5f;
        if (gameOverUI) gameOverUI.SetActive(false);
        if (respawnButton && (!gameOverUI || !respawnButton.transform.IsChildOf(gameOverUI.transform)))
            respawnButton.SetActive(false);
        isDead = false;
        foreach (var script in suspended) if (script) script.enabled = true;
        suspended.Clear();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Time.timeScale = 1f;
        UpdateStatBars();
    }

    public void ChangeStamina(float amount)
    {
        currentStamina = Mathf.Clamp(
            currentStamina + amount, 0f, maxStamina
        );
    }

    private IEnumerator StaminaCooldown()
    {
        staminaCooldownReady = false;

        yield return new WaitForSeconds(staminaCooldownDuration);

        staminaCooldownReady = true;
        staminaCooldownCoroutine = null;
    }

    public void ChangeHunger(float amount)
    {
        currentHunger = Mathf.Clamp(
            currentHunger + amount, 0f, maxHunger
        );
    }

    private IEnumerator HungerCooldown(float duration)
    {
        hungerCooldownReady = false;
        yield return new WaitForSeconds(duration);
        hungerCooldownReady = true;
        hungerCooldownCoroutine = null;
    }

    public void GainHunger(float amount)
    {
        if (amount <= 0f)
            return;

        float actualGain = Mathf.Min(amount, maxHunger - currentHunger);

        float healthAmount;

        if (Mathf.Ceil(Mathf.Clamp(currentHunger + amount, 0, maxHunger)) >= maxHunger)
        {
            healthAmount = (actualGain / 2f) + (currentHunger - actualGain);
        }

        else
        {
            healthAmount = actualGain / 2f;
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

    public void ChangeHealth(float amount)
    {
        if (isDead || (amount < 0f && Time.time < protectedUntil)) return;
        currentHealth = Mathf.Clamp(currentHealth + amount, 0f, maxHealth);
        if (currentHealth <= 0f) Die();
    }

    public void TakeDamage(float amount)
    {
        if (isDead || Time.time < protectedUntil) return;
        ChangeHealth(-damageReduction * amount);
    }

    public void Heal(float amount)
    {
        if (isDead || amount <= 0f)
            return;

        StartCoroutine(HealthGain(amount));
    }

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

    private void UpdateStatBars()
    {
        if (healthFill != null)
            healthFill.fillAmount = currentHealth / maxHealth;

        if (hungerFill != null)
            hungerFill.fillAmount = currentHunger / maxHunger;

        if (staminaFill != null)
            staminaFill.fillAmount = currentStamina / maxStamina;
    }
}
