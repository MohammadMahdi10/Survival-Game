using UnityEngine;
using UnityEngine.AI;
using System.Collections;

public class FinalDragonFlight : MonoBehaviour
{
    [Header("Dragon")]
    public Animator dragon;
    public Transform mouth;

    [Header("Flight")]
    public float flightHeight = 12f;
    public float takeOffDuration = 1.6f;
    public float landingDuration = 1.3f;
    public float flightInterval = 14f;

    [Header("Fire Breath")]
    public ParticleSystem fireBreath;

    public float breathRange = 32f;
    public float breathDamage = 8f;
    public float breathDuration = 3.5f;
    public float damageInterval = .4f;
    public float breathAngle = 24f;

    public LayerMask obstructionLayers =
        Physics.DefaultRaycastLayers;

    [Header("Landing")]
    public float landingDamage = 25f;
    public float landingRadius = 7f;

    private Transform player;
    private PlayerStats stats;

    private NightmareCombat combat;
    private NavMeshAgent agent;

    private bool activeBattle;
    private bool flying;

    private float nextFlight;
    private float nextBreath;

    public float HeightOffset { get; private set; }

    public bool Flying => flying;

    public void BeginFinalStage(
        Transform target,
        Animator finalModel)
    {
        dragon = finalModel;
        player = target;

        combat = GetComponent<NightmareCombat>();
        agent = GetComponent<NavMeshAgent>();

        stats = player.GetComponentInParent<PlayerStats>();

        if (!stats)
            stats = player.GetComponentInChildren<PlayerStats>();

        activeBattle = true;

        nextFlight = Time.time + 6f;
        nextBreath = Time.time + 3f;
    }

    private void Update()
    {
        if (!activeBattle || flying ||
            !player || !dragon || Time.timeScale <= 0f)
            return;

        float distance = Vector3.Distance(
            player.position,
            transform.position
        );

        if (Time.time >= nextFlight &&
            distance < 40f)
        {
            StartCoroutine(FlightAttack());
            return;
        }

        if (Time.time >= nextBreath &&
            distance > 6f &&
            distance < breathRange)
        {
            StartCoroutine(GroundBreath());
        }
    }

    private void StopMovement()
    {
        if (combat)
            combat.enabled = false;

        if (agent && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }

    private void ResumeMovement()
    {
        if (!activeBattle)
            return;

        if (combat)
            combat.enabled = true;

        if (agent && agent.enabled && agent.isOnNavMesh)
            agent.isStopped = false;

        flying = false;
    }

    private void Play(string animationName)
    {
        int hash = Animator.StringToHash(
            "Base Layer." + animationName
        );

        if (dragon && dragon.HasState(0, hash))
        {
            dragon.CrossFadeInFixedTime(
                hash,
                .15f,
                0,
                0f
            );
        }
    }

    private void FacePlayer(float speed)
    {
        if (!player)
            return;

        Vector3 direction =
            player.position - transform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude < .01f)
            return;

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            Quaternion.LookRotation(direction),
            speed * Time.deltaTime
        );
    }

    private IEnumerator GroundBreath()
    {
        flying = true;

        StopMovement();

        Play("Flame Attack");

        float timer = 0f;

        while (timer < .9f)
        {
            timer += Time.deltaTime;

            FacePlayer(160f);

            yield return null;
        }

        yield return Breath(2.1f);

        Play("Idle");

        yield return new WaitForSeconds(.8f);

        nextBreath = Time.time + 9f;

        ResumeMovement();
    }

    private IEnumerator FlightAttack()
    {
        flying = true;

        StopMovement();

        Play("Take Off");

        float timer = 0f;

        while (timer < takeOffDuration)
        {
            timer += Time.deltaTime;

            HeightOffset = Mathf.SmoothStep(
                0f,
                flightHeight,
                timer / Mathf.Max(.1f, takeOffDuration)
            );

            FacePlayer(120f);

            yield return null;
        }

        HeightOffset = flightHeight;

        Play("Fly Float");

        timer = 0f;

        while (timer < 1.2f)
        {
            timer += Time.deltaTime;

            FacePlayer(140f);

            yield return null;
        }

        Play("Fly Flame Attack");

        yield return Breath(breathDuration);

        Play("Fly Glide");

        yield return new WaitForSeconds(.7f);

        Play("Land");

        timer = 0f;

        while (timer < landingDuration)
        {
            timer += Time.deltaTime;

            HeightOffset = Mathf.SmoothStep(
                flightHeight,
                0f,
                timer / Mathf.Max(.1f, landingDuration)
            );

            yield return null;
        }

        HeightOffset = 0f;

        if (stats && player &&
            Vector3.Distance(
                transform.position,
                player.position
            ) <= landingRadius &&
            HasClearPath(
                transform.position + Vector3.up * 1.5f,
                player.position + Vector3.up
            ))
        {
            stats.TakeDamage(landingDamage);
        }

        yield return new WaitForSeconds(.8f);

        Play("Idle");

        nextFlight = Time.time + flightInterval;
        nextBreath = Time.time + 5f;

        ResumeMovement();
    }

    private IEnumerator Breath(float duration)
    {
        if (!mouth || !fireBreath || !player)
        {
            Debug.LogWarning(
                "Assign Mouth and Fire Breath on FinalDragonFlight."
            );

            yield break;
        }

        float timer = 0f;
        float damageTimer = .4f;

        Vector3 direction = (
            player.position + Vector3.up - mouth.position
        ).normalized;

        fireBreath.transform.SetPositionAndRotation(
            mouth.position,
            Quaternion.LookRotation(direction)
        );

        fireBreath.Play();

        while (timer < duration && player)
        {
            timer += Time.deltaTime;
            damageTimer -= Time.deltaTime;

            FacePlayer(45f);

            Vector3 targetPoint =
                player.position + Vector3.up;

            Vector3 delta =
                targetPoint - mouth.position;

            direction = Vector3.RotateTowards(
                direction,
                delta.normalized,
                28f * Mathf.Deg2Rad * Time.deltaTime,
                0f
            );

            fireBreath.transform.SetPositionAndRotation(
                mouth.position,
                Quaternion.LookRotation(direction)
            );

            if (damageTimer <= 0f)
            {
                damageTimer = damageInterval;

                if (stats &&
                    delta.magnitude <= breathRange &&
                    Vector3.Angle(direction, delta)
                        <= breathAngle * .5f &&
                    HasClearPath(mouth.position, targetPoint))
                {
                    stats.TakeDamage(breathDamage);
                }
            }

            yield return null;
        }

        if (fireBreath)
            fireBreath.Stop();
    }

    private bool HasClearPath(
        Vector3 origin,
        Vector3 destination)
    {
        Vector3 delta = destination - origin;

        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            delta.normalized,
            delta.magnitude,
            obstructionLayers,
            QueryTriggerInteraction.Ignore
        );

        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(transform))
                continue;

            if (hit.transform.IsChildOf(player))
                continue;

            if (stats &&
                hit.transform.GetComponentInParent<PlayerStats>()
                == stats)
                continue;

            return false;
        }

        return true;
    }

    public void EndFlight()
    {
        activeBattle = false;

        StopAllCoroutines();

        if (fireBreath)
        {
            fireBreath.Stop(
                true,
                ParticleSystemStopBehavior
                    .StopEmittingAndClear
            );
        }

        flying = false;
        HeightOffset = 0f;
    }

    private void OnDisable()
    {
        EndFlight();
    }
}