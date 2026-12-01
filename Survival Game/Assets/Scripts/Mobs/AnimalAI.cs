using UnityEngine;

[RequireComponent(typeof(EnemyHealth))]
public class AnimalAI : MonoBehaviour
{
    [Header("Speeds")]
    public float walkSpeed = 1.5f;
    public float fleeSpeed = 5f;
    public float turnSpeed = 6f;

    [Header("Wandering")]
    public float wanderRadius = 10f;
    public float minIdleTime = 2f;
    public float maxIdleTime = 5f;
    public LayerMask groundMask = ~0;

    [Header("Fleeing")]
    public bool skittish = false;
    public float spotDistance = 8f;
    public float fleeTime = 5f;

    [Header("Optional")]
    public Animator animator;

    EnemyHealth health;
    Transform player;
    Vector3 home, target;
    float lastHealth = -1f;
    float stateEnd;
    bool fleeing, wandering;

    void Start()
    {
        health = GetComponent<EnemyHealth>();
        home = transform.position;
        GameObject p = GameObject.FindWithTag("Player");
        if (p != null)
        {
            player = p.transform;
        }
        EnterIdle();
    }

    void Update()
    {
        if (lastHealth < 0f)
        {
            lastHealth = health.CurrentHealth;
        }

        if (health.CurrentHealth < lastHealth - 0.001f)
        {
            EnterFlee();
        }
        lastHealth = health.CurrentHealth;

        if (skittish && !fleeing && player != null &&
            (player.position - transform.position).sqrMagnitude < spotDistance * spotDistance)
        {

            EnterFlee();
        }

        float speed = 0f;
        if (fleeing)
        {
            speed = fleeSpeed;
            if (Time.time >= stateEnd)
            {
                EnterIdle();
            }
            else
            {
                Vector3 away = player != null ? transform.position - player.position : transform.forward;
                away.y = 0f;
                MoveToward(transform.position + away.normalized * 5f, fleeSpeed);
            }
        }
        else if (wandering)
        {
            speed = walkSpeed;
            Vector3 flatDiff = target - transform.position;
            flatDiff.y = 0f;
            if (Time.time >= stateEnd || flatDiff.sqrMagnitude < 0.25f)
            {
                EnterIdle();
            }
            else
            {
                MoveToward(target, walkSpeed);
            }
        }
        else if (Time.time >= stateEnd)
        {
            Vector2 r = Random.insideUnitCircle * wanderRadius;
            target = home + new Vector3(r.x, 0f, r.y);
            wandering = true;
            stateEnd = Time.time + 8f;
        }

        if (animator != null)
        {
            animator.SetFloat("Speed", speed);
        }
        SnapToGround();
    }

    void EnterIdle()
    {
        wandering = false;
        fleeing = false;
        stateEnd = Time.time + Random.Range(minIdleTime, maxIdleTime);
    }

    void EnterFlee()
    {
        fleeing = true;
        wandering = false;
        stateEnd = Time.time + fleeTime;
    }

    void MoveToward(Vector3 point, float speed)
    {
        Vector3 dir = point - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;

        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);
        Vector3 next = transform.position + transform.forward * speed * Time.deltaTime;

        if (Physics.Raycast(next + Vector3.up * 3f, Vector3.down, 8f, groundMask, QueryTriggerInteraction.Ignore))
            transform.position = next;
        else
            EnterIdle();
    }

    void SnapToGround()
    {
        if (Physics.Raycast(transform.position + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, groundMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 p = transform.position;
            p.y = Mathf.Lerp(p.y, hit.point.y, 15f * Time.deltaTime);
            transform.position = p;
        }
    }
}