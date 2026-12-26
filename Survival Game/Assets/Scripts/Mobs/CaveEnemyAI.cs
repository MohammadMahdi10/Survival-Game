using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class CaveEnemyAI : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField] private float detectionRange = 18f;
    [SerializeField] private float chaseRange = 30f;

    [Header("Movement")]
    [SerializeField] private float patrolRadius = 6f;
    [SerializeField] private float patrolSpeed = 1.5f;
    [SerializeField] private float chaseSpeed = 4f;

    [Header("Combat")]
    [SerializeField] private float attackRange = 2.5f;
    [SerializeField] private float attackDamage = 10f;
    [SerializeField] private float attackCooldown = 2f;
    [SerializeField] private float attackHitDelay = 0.5f;

    [Header("Ground Snapping")]
    [SerializeField] private float groundSnapDistance = 15f;

    private NavMeshAgent agent;
    private Animator animator;
    private Transform player;
    private PlayerStats playerStats;
    private WorldDifficultyManager difficultyManager;

    private Vector3 spawnPosition;
    private string currentAnimation;
    private float nextPatrolTime;
    private float nextAttackTime;
    private bool chasing;
    private bool attacking;
    private bool dead;
    private SnowCaveExit caveExit;

    [SerializeField] private LayerMask obstacleLayers;
    [SerializeField] private float eyeHeight = 0.8f;

    private void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();

        if (agent == null || animator == null)
        {
            Debug.LogError(name + " is missing required components.", this);
            enabled = false;
            return;
        }

        caveExit = FindFirstObjectByType<SnowCaveExit>();
        difficultyManager = FindFirstObjectByType<WorldDifficultyManager>();

        agent.enabled = false;

        if (!SnapToGround())
        {
            Debug.LogWarning(name + " could not find walkable ground.", this);
            enabled = false;
            return;
        }

        spawnPosition = transform.position;

        FindPlayer();

        PlayAnimation("IdleNormal");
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
        if (dead || attacking || agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh)
            return;

        if (player == null)
        {
            FindPlayer();
            return;
        }

        float distance = Vector3.Distance(
            transform.position, player.position);

        if (PlayerInBossArena())
        {
            if (chasing)
            {
                chasing = false;
                agent.ResetPath();
                nextPatrolTime = 0f;
            }

            Patrol();
            return;
        }

        bool visible = distance <= chaseRange && CanSeePlayer();

        if (distance <= detectionRange && visible)
            chasing = true;

        if (!visible && chasing)
        {
            chasing = false;
            agent.ResetPath();
            nextPatrolTime = 0f;
        }

        if (!chasing)
        {
            Patrol();
            return;
        }

        if (distance <= attackRange)
        {
            agent.isStopped = true;
            FacePlayer();

            if (Time.time >= nextAttackTime)
                StartCoroutine(Attack());
            else
                PlayAnimation("IdleBattle");
        }
        else
        {
            agent.isStopped = false;
            agent.speed = chaseSpeed;
            agent.stoppingDistance = attackRange * 0.7f;
            agent.SetDestination(player.position);

            PlayAnimation("RunFWD");
        }
    }

    private void Patrol()
    {
        agent.isStopped = false;
        agent.speed = patrolSpeed;
        agent.stoppingDistance = 0.3f;

        if (!agent.pathPending &&
            (!agent.hasPath || agent.remainingDistance <= 0.4f))
        {
            PlayAnimation("IdleNormal");

            if (Time.time >= nextPatrolTime)
            {
                Vector2 offset = Random.insideUnitCircle * patrolRadius;

                Vector3 destination = spawnPosition +
                    new Vector3(offset.x, 0f, offset.y);

                if (NavMesh.SamplePosition(destination,
                    out NavMeshHit hit, 2f, agent.areaMask))
                {
                    agent.SetDestination(hit.position);
                }

                nextPatrolTime = Time.time + Random.Range(3f, 7f);
            }
        }
        else
        {
            PlayAnimation("WalkFWD");
        }
    }

    private IEnumerator Attack()
    {
        attacking = true;
        nextAttackTime = Time.time + attackCooldown;

        string attack = Random.value < 0.5f
            ? "Attack01"
            : "Attack02";

        PlayAnimation(attack);

        yield return new WaitForSeconds(attackHitDelay);

        if (!dead && player != null && playerStats != null)
        {
            float distance = Vector3.Distance(
                transform.position, player.position);

            if (distance <= attackRange + 0.3f &&
                CanSeePlayer() &&
                !PlayerInBossArena())
            {
                float multiplier = difficultyManager != null
                    ? difficultyManager.worldDifficulty
                    : 1f;

                playerStats.TakeDamage(attackDamage * multiplier);
            }
        }

        yield return new WaitForSeconds(0.5f);

        attacking = false;
    }

    private void FacePlayer()
    {
        Vector3 direction = player.position - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f) return;

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            Quaternion.LookRotation(direction),
            Time.deltaTime * 10f);
    }

    private void PlayAnimation(string animationName)
    {
        if (currentAnimation == animationName) return;

        currentAnimation = animationName;

        animator.CrossFadeInFixedTime(animationName, 0.12f, 0, 0f);
    }

    public void PlayHit()
    {
        if (dead || attacking) return;

        StartCoroutine(HitReaction());
    }

    private IEnumerator HitReaction()
    {
        attacking = true;

        if (agent.isOnNavMesh)
            agent.isStopped = true;

        PlayAnimation("GetHit");

        yield return new WaitForSeconds(0.35f);

        attacking = false;
    }

    public void PlayDeath()
    {
        if (dead) return;

        dead = true;
        StopAllCoroutines();

        agent.enabled = false;

        foreach (Collider col in GetComponentsInChildren<Collider>())
            col.enabled = false;

        PlayAnimation("Die");

        Destroy(gameObject, 2.5f);
    }

    private bool CanSeePlayer()
    {
        if (player == null) return false;

        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        Vector3 target = player.position + Vector3.up * 0.8f;

        return !Physics.Linecast(
            origin,
            target,
            obstacleLayers,
            QueryTriggerInteraction.Ignore);
    }

    private bool PlayerInBossArena()
    {
        return caveExit != null &&
               player != null &&
               caveExit.IsInsideBossArena(player.position);
    }

    private bool SnapToGround()
    {
        Vector3 origin = transform.position + Vector3.up * 0.5f;

        if (Physics.Raycast(
            origin,
            Vector3.down,
            out RaycastHit groundHit,
            groundSnapDistance + 0.5f,
            obstacleLayers,
            QueryTriggerInteraction.Ignore))
        {
            NavMeshQueryFilter filter = new NavMeshQueryFilter
            {
                agentTypeID = agent.agentTypeID,
                areaMask = agent.areaMask
            };

            if (NavMesh.SamplePosition(
                groundHit.point,
                out NavMeshHit navHit,
                1.5f,
                filter))
            {
                transform.position = navHit.position;
                agent.enabled = true;

                return agent.isOnNavMesh;
            }
        }

        return false;
    }
}
