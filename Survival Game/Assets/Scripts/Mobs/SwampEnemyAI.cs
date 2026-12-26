using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class SwampEnemyAI : MonoBehaviour
{
    [Header("Combat Settings")]
    [SerializeField] private float attackRange = 2.5f;
    [SerializeField] private float attackDamage = 12f;
    [SerializeField] private float attackCooldown = 1.5f;
    [SerializeField] private float rotationSpeed = 8f;

    [Header("Animation Settings")]
    [SerializeField] private float attack01Delay = 0.45f;
    [SerializeField] private float attack02Delay = 0.65f;
    [SerializeField] private float hitDuration = 0.35f;
    [SerializeField] private float deathDuration = 3f;

    private NavMeshAgent agent;
    private Animator animator;
    private Transform player;
    private PlayerStats playerStats;
    private WorldDifficultyManager difficultyManager;

    private bool attacking;
    private bool takingHit;
    private bool dead;

    private float nextAttackTime;
    private string currentAnimation;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();

        difficultyManager =
            FindFirstObjectByType<WorldDifficultyManager>();
    }

    private void Start()
    {
        FindPlayer();

        PlayAnimation("Idle");
    }

    private void FindPlayer()
    {
        GameObject target = GameObject.FindWithTag("Player");

        if (target == null) return;

        player = target.transform;

        playerStats = player.GetComponentInParent<PlayerStats>();

        if (playerStats == null)
            playerStats = player.GetComponentInChildren<PlayerStats>();
    }

    private void Update()
    {
        if (dead || attacking || takingHit)
            return;

        if (agent == null || !agent.isActiveAndEnabled ||
            !agent.isOnNavMesh)
            return;

        if (player == null)
        {
            FindPlayer();
            return;
        }

        float distance = Vector3.Distance(
            transform.position,
            player.position);

        if (distance > attackRange)
        {
            agent.isStopped = false;
            agent.SetDestination(player.position);

            PlayAnimation("Run");
        }
        else
        {
            agent.isStopped = true;

            FacePlayer();

            if (Time.time >= nextAttackTime)
            {
                StartCoroutine(Attack());
            }
            else
            {
                PlayAnimation("Idle");
            }
        }
    }

    private IEnumerator Attack()
    {
        attacking = true;

        nextAttackTime = Time.time + attackCooldown;

        bool firstAttack = Random.value < 0.5f;

        string animationName = firstAttack
            ? "Attack01"
            : "Attack02";

        float damageDelay = firstAttack
            ? attack01Delay
            : attack02Delay;

        PlayAnimation(animationName);

        yield return new WaitForSeconds(damageDelay);

        if (!dead && player != null && playerStats != null)
        {
            float distance = Vector3.Distance(
                transform.position,
                player.position);

            if (distance <= attackRange + 0.3f)
            {
                float multiplier = difficultyManager != null
                    ? difficultyManager.worldDifficulty
                    : 1f;

                playerStats.TakeDamage(attackDamage * multiplier);
            }
        }

        yield return new WaitForSeconds(0.5f);

        attacking = false;

        if (!dead)
            PlayAnimation("Idle");
    }

    private void FacePlayer()
    {
        Vector3 direction = player.position - transform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return;

        Quaternion targetRotation =
            Quaternion.LookRotation(direction);

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            Time.deltaTime * rotationSpeed);
    }

    private void PlayAnimation(string animationName)
    {
        if (animator == null ||
            currentAnimation == animationName)
            return;

        currentAnimation = animationName;

        animator.CrossFadeInFixedTime(
            animationName, 0.12f, 0, 0f);
    }

    public void PlayHit()
    {
        if (dead || takingHit || attacking)
            return;

        StartCoroutine(HitReaction());
    }

    private IEnumerator HitReaction()
    {
        takingHit = true;

        if (agent != null && agent.isActiveAndEnabled &&
            agent.isOnNavMesh)
        {
            agent.isStopped = true;
        }

        PlayAnimation("Hit");

        yield return new WaitForSeconds(hitDuration);

        takingHit = false;
    }

    public void PlayDeath()
    {
        if (dead) return;

        dead = true;

        StopAllCoroutines();

        if (agent != null)
            agent.enabled = false;

        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            col.enabled = false;
        }

        PlayAnimation("Death");

        Destroy(gameObject, deathDuration);
    }
}
