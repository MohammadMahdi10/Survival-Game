using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent), typeof(EnemyHealth))]
public sealed class NightmareCombat : MonoBehaviour
{
    [System.Serializable]
    public class Swing
    {
        public string state;
        [Min(0)] public float damage;
        [Range(.05f, .95f)] public float contact;
        [Range(10, 360)] public float arc;
        [Min(.1f)] public float reach;
        public Swing(string name, float hit, float frame, float degrees, float range)
        { state = name; damage = hit; contact = frame; arc = degrees; reach = range; }
    }
    public Animator model;
    public Transform target;
    public float detectionRange = 90, runSpeed = 5.5f, turnSpeed = 195, recovery = .85f;
    public bool roarOnSight = true;
    public Swing bite = new Swing("Basic Attack", 16, .46f, 85, 4.8f);
    public Swing claw = new Swing("Claw Attack", 22, .5f, 155, 5.4f);
    public Swing horn = new Swing("Horn Attack", 30, .59f, 65, 6.2f);
    public LayerMask obstructionLayers = Physics.DefaultRaycastLayers;
    private NavMeshAgent agent;
    private PlayerStats stats;
    private WorldDifficultyManager difficulty;
    private Transform bound;
    private Swing swing;
    private string playing;
    private float nextSearch, nextPath, readyAt, timeout;
    private bool awakeBoss, hit, roaring;
    private int previous = -1;
    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        difficulty = FindFirstObjectByType<WorldDifficultyManager>();
        if (!model) model = GetComponentInChildren<Animator>();
        if (!model || !model.runtimeAnimatorController)
        { Debug.LogError("Nightmare needs the generated controller.", this); enabled = false; return; }
        model.applyRootMotion = false;
        model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        agent.autoRepath = true;
        agent.updateRotation = false;
        agent.speed = runSpeed;
        agent.stoppingDistance = Mathf.Max(.1f, Mathf.Min(bite.reach, claw.reach, horn.reach) * .72f);
    }
    private void Play(string state, bool restart = false)
    {
        if (!restart && playing == state) return;
        playing = state;
        model.CrossFadeInFixedTime("Base Layer." + state, .09f, 0, 0f);
    }
    private void StopMoving()
    {
        if (agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = true;
    }
    private bool Clear(Vector3 aim)
    {
        Vector3 origin = transform.position + Vector3.up * 1.3f;
        Vector3 delta = aim - origin;
        if (!Physics.Raycast(origin, delta.normalized, out RaycastHit info, delta.magnitude, obstructionLayers, QueryTriggerInteraction.Ignore)) return true;
        return info.transform.IsChildOf(target) || info.transform.IsChildOf(transform)
            || (stats && info.transform.GetComponentInParent<PlayerStats>() == stats);
    }
    private void Update()
    {
        if (Time.timeScale <= 0) return;
        if (!target || !target.gameObject.activeInHierarchy)
        {
            StopMoving(); swing = null; roaring = false; Play("Idle");
            if (Time.time < nextSearch) return;
            nextSearch = Time.time + .5f;
            var go = GameObject.FindWithTag("Player");
            if (go) target = go.transform;
            return;
        }
        if (bound != target || !stats)
        {
            bound = target;
            stats = target.GetComponentInParent<PlayerStats>();
            if (!stats) stats = target.GetComponentInChildren<PlayerStats>();
        }
        Vector3 delta = target.position - transform.position;
        float elevation = Mathf.Abs(delta.y);
        delta.y = 0;
        float distance = delta.magnitude;
        Vector3 aim = target.position + Vector3.up * .65f;
        if (swing != null || roaring)
        {
            StopMoving();
            var state = model.GetCurrentAnimatorStateInfo(0);
            if (state.IsName("Base Layer." + playing) && !model.IsInTransition(0))
            {
                if (swing != null && !hit && state.normalizedTime >= swing.contact)
                {
                    hit = true;
                    if (stats && elevation < 3.8f && distance <= swing.reach &&
                       Vector3.Angle(transform.forward, delta) <= swing.arc * .5f && Clear(aim))
                        stats.TakeDamage(swing.damage * (difficulty ? difficulty.worldDifficulty : 1f));
                }
                if (state.normalizedTime < .97f && Time.time < timeout) return;
            }
            else if (Time.time < timeout) return;
            readyAt = Time.time + (roaring ? .22f : recovery);
            swing = null; roaring = false; Play("Idle"); return;
        }
        if (!awakeBoss && distance > detectionRange) { StopMoving(); Play("Idle"); return; }
        if (!awakeBoss)
        {
            awakeBoss = true;
            if (roarOnSight) { StopMoving(); roaring = true; timeout = Time.time + 8; Play("Scream", true); return; }
        }
        float close = Mathf.Min(bite.reach, claw.reach, horn.reach) * .93f;
        if (distance > close || elevation >= 3.8f || !Clear(aim))
        {
            Chase(delta);
            return;
        }
        StopMoving();
        Turn(delta);
        if (Time.time < readyAt || Vector3.Angle(transform.forward, delta) > 18f) { Play("Idle"); return; }
        previous = previous < 0 ? Random.Range(0, 3) : (previous + Random.Range(1, 3)) % 3;
        swing = previous == 0 ? bite : previous == 1 ? claw : horn;
        hit = false; timeout = Time.time + 8; Play(swing.state, true);
    }
    private NavMeshPath route;
    private float nextWarning;
    private void Chase(Vector3 delta)
    {
        if (!agent.isActiveAndEnabled) return;
        if (Time.time >= nextPath)
        {
            nextPath = Time.time + .25f;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!agent.isOnNavMesh &&
                NavMesh.SamplePosition(transform.position, out var nearby, 1.5f, filter) &&
                Mathf.Abs(nearby.position.y - transform.position.y) < 1f)
                agent.Warp(nearby.position);

            if (agent.isOnNavMesh)
            {
                agent.isStopped = false;
                // Close to a wall, move right up to the last reachable point.
                agent.stoppingDistance = delta.sqrMagnitude < 36f ? .15f :
                    Mathf.Max(.1f, Mathf.Min(bite.reach, claw.reach, horn.reach) * .72f);
                if (route == null) route = new NavMeshPath();
                bool found = false;
                for (int i = 0; i < 5; i++)
                {
                    Vector3 probe = target.position;
                    if (i > 0) probe += Quaternion.AngleAxis(90f * (i - 1), Vector3.up) * Vector3.forward * 2f;
                    if (!NavMesh.SamplePosition(probe, out var dest, 4f, filter)) continue;
                    if (!agent.CalculatePath(dest.position, route) || route.status != NavMeshPathStatus.PathComplete) continue;
                    if (agent.SetPath(route)) { found = true; break; }
                }
                if (!found)
                {
                    if (NavMesh.SamplePosition(target.position, out var edge, 5f, filter))
                        agent.SetDestination(edge.position);
                    Warn("No complete path to the player");
                }
            }
            else Warn("Dragon outside the loaded NavMesh");
        }
        bool onMesh = agent.isOnNavMesh;
        Vector3 heading = onMesh ? agent.desiredVelocity : delta;
        heading.y = 0;
        Turn(heading.sqrMagnitude > .04f ? heading : delta);
        Play(onMesh && agent.velocity.sqrMagnitude > .04f ? "Run" : "Idle");
    }
    private void Warn(string reason)
    {
        if (Time.time < nextWarning) return;
        nextWarning = Time.time + 5;
        Debug.LogWarning("[Kingdom] " + reason + " at " + transform.position + ". Retrying.", this);
    }
    private void Turn(Vector3 d)
    {
        if (d.sqrMagnitude > .001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), turnSpeed * Time.deltaTime);
    }
    private void OnDisable() { StopMoving(); swing = null; roaring = false; playing = null; }
}
