using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public enum BiomeType
{
    Plains,
    Ice,
    Swamp,
    Desert
}

public class EnemyHealth : MonoBehaviour
{
    [Header("Biome Type")]
    public BiomeType biomeType = BiomeType.Ice;

    [Header("Health Settings")]
    public float maxHealth = 100f;
    private float currentHealth;

    [Header("Difficulty Scaling")]
    [SerializeField] private bool scaleWithDifficulty;

    private float baseHealth;
    private float lastDifficulty = 1f;
    private float stageHealthMultiplier = 1f;

    [Header("Drop")]
    public bool dropsItem;
    public ItemType dropItem;

    [Header("UI Settings")]
    public Image healthFillImage;
    public float healthBarShowDistance = 20f;

    private Canvas barCanvas;
    private Transform playerTransform;

    [Header("Hit Flash")]
    public bool flashOnHit = true;
    public Color flashColor = new Color(1f, 0.3f, 0.3f, 1f);
    public float flashDuration = 0.3f;

    private Renderer[] meshRenderers;
    private MaterialPropertyBlock flashBlock;
    private Coroutine flashCoroutine;

    [Header("Quest Settings")]
    public bool isMiniBoss;
    public bool isFinalBoss;

    [Header("World Difficulty")]
    public WorldDifficultyManager worldDifficultyManager;

    public ItemType lootType = ItemType.BasicSword;
    public float dropRadius = 1.0f;
    [SerializeField] private QuestManager questManager;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;

    void Start()
    {
        baseHealth = maxHealth;
        currentHealth = maxHealth;

        if (scaleWithDifficulty)
        {
            if (worldDifficultyManager == null)
                worldDifficultyManager = FindFirstObjectByType<WorldDifficultyManager>();

            ApplyDifficultyScaling();
        }

        if (worldDifficultyManager == null)
        {
            worldDifficultyManager = FindFirstObjectByType<WorldDifficultyManager>();
        }

        if (questManager == null && (isMiniBoss || isFinalBoss))
        {
            questManager = FindFirstObjectByType<QuestManager>();
        }

        if (healthFillImage != null)
        {
            barCanvas = healthFillImage.GetComponentInParent<Canvas>();
        }

        GameObject p = GameObject.FindWithTag("Player");
        if (p != null) playerTransform = p.transform;
        else if (Camera.main != null) playerTransform = Camera.main.transform;

        // Cache all mesh/skinned mesh renderers on this enemy (ignores UI canvases)
        meshRenderers = GetComponentsInChildren<Renderer>(true);
        flashBlock = new MaterialPropertyBlock();

        UpdateHealthUI();
    }

    private void ApplyDifficultyScaling()
    {
        if (!scaleWithDifficulty ||
            worldDifficultyManager == null ||
            currentHealth <= 0f)
            return;

        float difficulty = worldDifficultyManager.worldDifficulty;

        if (Mathf.Approximately(lastDifficulty, difficulty))
            return;

        float healthPercentage = currentHealth / maxHealth;

        maxHealth = baseHealth *
            difficulty *
            stageHealthMultiplier;
        currentHealth = maxHealth * healthPercentage;

        lastDifficulty = difficulty;

        UpdateHealthUI();
    }

    void Update()
    {
        ApplyDifficultyScaling();
        if (barCanvas == null) return;

        bool isDamaged = currentHealth < maxHealth;
        bool inRange = playerTransform == null ||
            (playerTransform.position - transform.position).sqrMagnitude <= healthBarShowDistance * healthBarShowDistance;

        barCanvas.enabled = isDamaged && inRange && currentHealth > 0f;
    }

    void UpdateHealthUI()
    {
        if (healthFillImage != null)
        {
            healthFillImage.fillAmount = currentHealth / maxHealth;
        }
    }

    public void TakeDamage(float damage, ItemType weaponType = ItemType.BasicSword)
    {
        if (currentHealth <= 0f) return;

        float finalDamage = damage;

        if (biomeType == BiomeType.Ice && weaponType == ItemType.FireSword)
        {
            finalDamage *= 2.0f;
            Debug.Log("<color=red>SUPER EFFECTIVE! Fire Sword hit Ice Mini-Boss!</color>");
        }

        currentHealth -= finalDamage;
        TriggerHitFlash();

        if (TryGetComponent<CrownBoss>(out var crown) &&
           crown.AfterDamage(
               ref currentHealth,
               maxHealth,
               hp =>
               {
                   currentHealth = hp;
                   UpdateHealthUI();
               },
               Die))
        {
            return;
        }

        GetComponentInParent<SwampBossPhase>()?.CheckHealth(currentHealth, maxHealth);
        GetComponentInParent<DesertBossEncounter>()?.CheckStormHealth(currentHealth, maxHealth);
        GetComponentInParent<PlainsPhaseLink>()?.CheckHealth(currentHealth, maxHealth);

        Debug.Log(gameObject.name + " took " + finalDamage +
                  " damage. Health remaining: " + currentHealth);
        UpdateHealthUI();

        if (currentHealth <= 0f)
        {
            Die();
        }
        else if (TryGetComponent(out CaveEnemyAI caveEnemy))
        {
            caveEnemy.PlayHit();
        }
        else if (TryGetComponent(out SwampEnemyAI swampEnemy))
        {
            swampEnemy.PlayHit();
        }
    }

    private void TriggerHitFlash()
    {
        if (!flashOnHit || meshRenderers == null || meshRenderers.Length == 0 || !gameObject.activeInHierarchy)
            return;

        if (flashCoroutine != null)
            StopCoroutine(flashCoroutine);

        flashCoroutine = StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        SetFlashColor(true);
        yield return new WaitForSeconds(flashDuration);
        SetFlashColor(false);
        flashCoroutine = null;
    }

    private void SetFlashColor(bool active)
    {
        if (meshRenderers == null) return;

        for (int i = 0; i < meshRenderers.Length; i++)
        {
            Renderer r = meshRenderers[i];
            if (r == null) continue;

            if (active)
            {
                flashBlock.Clear();
                flashBlock.SetColor("_Color", flashColor);
                flashBlock.SetColor("_BaseColor", flashColor); // Safe fallback if a mob ever uses URP
                r.SetPropertyBlock(flashBlock);
            }
            else
            {
                r.SetPropertyBlock(null);
            }
        }
    }

    void OnDisable()
    {
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }
        SetFlashColor(false);
    }

    void Die()
    {
        Debug.Log("Enemy has died!");
        if (isMiniBoss)
        {
            if (questManager != null)
            {
                questManager.BossDefeated();
            }

            if (worldDifficultyManager != null)
            {
                worldDifficultyManager.MiniBossDefeated(biomeType);
            }
        }

        if (isFinalBoss)
        {
            if (questManager != null)
            {
                questManager.FinalBossDefeated();
            }
        }

        if (dropsItem)
        {
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }

            WorldPickup.DropNear(dropItem, transform.position, 0.5f);
        }

        if (TryGetComponent(out CaveEnemyAI caveEnemy))
        {
            caveEnemy.PlayDeath();
        }
        else if (TryGetComponent(out SwampEnemyAI swampEnemy))
        {
            swampEnemy.PlayDeath();
        }
        else if (TryGetComponent(out AnimalAI animal))
        {
            animal.PlayDeath();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public float SetStageHealthMultiplier(float multiplier)
    {
        stageHealthMultiplier = Mathf.Max(0.01f, multiplier);

        float difficulty = 1f;

        if (scaleWithDifficulty && worldDifficultyManager != null)
        {
            difficulty = worldDifficultyManager.worldDifficulty;
        }

        lastDifficulty = difficulty;

        maxHealth = baseHealth *
                    difficulty *
                    stageHealthMultiplier;

        UpdateHealthUI();

        return maxHealth;
    }
}