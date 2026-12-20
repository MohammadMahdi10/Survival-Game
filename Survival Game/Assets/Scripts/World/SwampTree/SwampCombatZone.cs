using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class SwampCombatZone : MonoBehaviour
{
    [Header("Force Field")]
    [SerializeField] private CircularForceField forceField;
    [SerializeField] private Collider platformCollider;
    [SerializeField, Min(0f)] private float entryMargin = 1.5f;
    [SerializeField, Min(0f)] private float landingTime = 0.12f;
    [SerializeField, Min(0.1f)] private float floorSearchDistance = 3f;

    [Header("Invisible Border")]
    [SerializeField, Min(0.1f)] private float edgeInset = 0.45f;
    [SerializeField, Min(0f)] private float maxBorderRadius = 0f;
    [SerializeField, Min(2f)] private float wallHeight = 9f;
    [Tooltip("Use only on a verified flat disk. Fit the green ring inside the leaves first.")]
    [SerializeField] private bool useManualRadius;
    [SerializeField] private bool groundOrcDeath = true;
    private float retryAfter;
    private const int Segments = 48;
    private float arenaRadius;
    private GameObject border;

    [Header("Enemy Settings")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private Transform[] spawnPoints;

    [Header("Combat Settings")]
    [SerializeField] private float spawnDelay = 1.5f;
    [SerializeField] private float completionDelay = 1f;

    private readonly List<GameObject> spawnedEnemies = new List<GameObject>();
    private NavMeshData platformNavMesh;
    private NavMeshDataInstance navMeshInstance;
    private NavMeshQueryFilter filter;
    private Vector3 centre;
    private bool combatStarted, combatCompleted, enemiesSpawned;
    private float groundedTime;
    private float lastStay = float.NegativeInfinity;
    private CharacterController candidate;

    private void Start()
    {
        if (!forceField || !platformCollider || platformCollider.isTrigger ||
            !enemyPrefab || !enemyPrefab.TryGetComponent(out NavMeshAgent agent) ||
            spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogError("Assign the field, solid platform collider, enemy prefab with an agent and spawn points.", this);
            enabled = false;
            return;
        }

        filter = new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask
        };
    }

    private bool FloorAt(Vector3 position, float range, out RaycastHit hit)
    {
        Ray ray = new Ray(position + Vector3.up * range, Vector3.down);
        return platformCollider.Raycast(ray, out hit, 2f * range)
            && hit.normal.y > 0.9f;
    }

    private float MeasureRadius(Vector3 floor)
    {
        float limit = forceField.Radius;
        if (maxBorderRadius > 0f) limit = Mathf.Min(limit, maxBorderRadius);
        if (useManualRadius) return limit - edgeInset;
        int steps = Mathf.Max(1, Mathf.CeilToInt(limit / 0.25f));
        float lastSolid = 0f;
        for (int step = 1; step <= steps; step++)
        {
            float distance = limit * step / steps;
            for (int i = 0; i < Segments; i++)
            {
                float a = i * 2f * Mathf.PI / Segments;
                Vector3 p = floor + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * distance;
                if (!FloorAt(p, 0.2f, out _))
                    return lastSolid - edgeInset;
            }
            lastSolid = distance;
        }
        return lastSolid - edgeInset;
    }

    private void OnDrawGizmosSelected()
    {
        if (!forceField) return;
        Vector3 origin = forceField.transform.position;
        if (platformCollider && FloorAt(origin, floorSearchDistance, out RaycastHit hit))
            origin = hit.point;
        origin.y += 0.08f;
        float limit = forceField.Radius;
        if (maxBorderRadius > 0f) limit = Mathf.Min(limit, maxBorderRadius);
        float radius = Application.isPlaying && arenaRadius > 0f ? arenaRadius : limit - edgeInset;
        DrawRing(origin, forceField.Radius, Color.cyan);
        DrawRing(origin, radius, Color.green);
        DrawRing(origin, radius - entryMargin - 0.5f, Color.yellow);
    }

    private static void DrawRing(Vector3 origin, float radius, Color color)
    {
        if (radius <= 0f) return;
        Gizmos.color = color;
        Vector3 previous = origin + Vector3.forward * radius;
        for (int i = 1; i <= 96; i++)
        {
            float a = i * Mathf.PI / 48f;
            Vector3 p = origin + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
            Gizmos.DrawLine(previous, p);
            previous = p;
        }
    }

    private void CreateBorder()
    {
        border = new GameObject("Invisible Combat Border");
        border.transform.position = centre;
        border.transform.SetParent(transform, true);
        const float thickness = 0.5f;
        const float below = 2f;
        float width = 2f * (arenaRadius + thickness) * Mathf.Tan(Mathf.PI / Segments) + 0.05f;
        for (int i = 0; i < Segments; i++)
        {
            Quaternion rotation = Quaternion.Euler(0f, 360f * i / Segments, 0f);
            GameObject segment = new GameObject("Border " + i);
            segment.layer = platformCollider.gameObject.layer;
            segment.transform.SetParent(border.transform, false);
            segment.transform.localRotation = rotation;
            segment.transform.localPosition = rotation * Vector3.forward * (arenaRadius + thickness * 0.5f)
                + Vector3.up * ((wallHeight - below) * 0.5f);
            BoxCollider wall = segment.AddComponent<BoxCollider>();
            wall.size = new Vector3(width, wallHeight + below, thickness);
            wall.isTrigger = false;
        }
    }

    private void OpenArena()
    {
        if (TryGetComponent(out SwampBossPhase phase))
            phase.EndArena(combatCompleted);
        if (border)
        {
            border.SetActive(false);
            Destroy(border);
            border = null;
        }
        if (forceField) forceField.Deactivate();
    }

    private bool SafeLanding(CharacterController player, out Vector3 floor)
    {
        floor = default;
        if (!player || !player.enabled || !player.gameObject.activeInHierarchy || !player.isGrounded ||
            player.velocity.y > 0.1f) return false;

        Bounds body = player.bounds;
        Vector3 feet = body.center;
        feet.y = body.min.y;
        Vector3 pivot = forceField.transform.position;
        if (!FloorAt(pivot, floorSearchDistance, out RaycastHit middle)) return false;
        if (arenaRadius <= 0f)
        {
            arenaRadius = MeasureRadius(middle.point);
            if (arenaRadius <= Mathf.Max(1.5f, entryMargin + Mathf.Max(body.extents.x, body.extents.z)))
            {
                Debug.LogError("Too little flat floor for combat. Centre the field on the platform and check the floor collider and border settings.", this);
                retryAfter = Time.time + 3f;
                arenaRadius = 0f;
                return false;
            }
        }
        float safeRadius = arenaRadius - entryMargin -
            Mathf.Max(body.extents.x, body.extents.z);
        Vector3 offset = feet - pivot;
        offset.y = 0f;
        if (safeRadius <= 0f || offset.sqrMagnitude > safeRadius * safeRadius)
            return false;

        if (!FloorAt(feet, 0.25f, out RaycastHit landing) ||
            Mathf.Abs(landing.point.y - middle.point.y) > 0.2f)
            return false;

        floor = middle.point;
        return true;
    }

    private void OnTriggerEnter(Collider other)
    {
        OnTriggerStay(other);
    }

    private void OnTriggerStay(Collider other)
    {
        if (!isActiveAndEnabled || Time.time < retryAfter || combatStarted || combatCompleted) return;
        CharacterController player = other.GetComponentInParent<CharacterController>();
        if (!player || (!other.CompareTag("Player") && !player.CompareTag("Player") &&
            !player.GetComponentInParent<PlayerStats>())) return;

        if (candidate != player || Time.fixedTime - lastStay > 1.5f * Time.fixedDeltaTime)
            groundedTime = 0f;
        else if (lastStay == Time.fixedTime) return;

        candidate = player;
        lastStay = Time.fixedTime;
        if (!SafeLanding(player, out centre))
        {
            groundedTime = 0f;
            return;
        }

        groundedTime += Time.fixedDeltaTime;
        if (groundedTime >= landingTime)
            StartCoroutine(StartCombat());
    }

    private bool ValidSpawn(Vector3 position, out Vector3 result)
    {
        result = default;
        position.y = centre.y;
        if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 1f, filter) ||
            Vector3.Distance(hit.position, centre) > arenaRadius - 0.45f ||
            Mathf.Abs(hit.position.y - centre.y) > 0.15f ||
            !FloorAt(hit.position, 0.2f, out _)) return false;

        Vector3 flat = hit.position;
        if (candidate)
        {
            flat.y = candidate.bounds.center.y;
            if (Vector3.Distance(flat, candidate.bounds.center) < Mathf.Min(2f, arenaRadius * 0.45f))
                return false;
        }
        foreach (var enemy in spawnedEnemies)
            if (enemy && Vector3.Distance(hit.position, enemy.transform.position) < 1.2f) return false;
        result = hit.position;
        return true;
    }

    private bool FindSpawn(Transform point, out Vector3 result)
    {
        if (point && ValidSpawn(point.position, out result)) return true;
        Vector3 away = candidate ? centre - candidate.transform.position : Vector3.forward;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
        away.Normalize();
        for (int ring = 3; ring >= 1; ring--)
        {
            for (int i = 0; i < 16; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * away;
                if (ValidSpawn(centre + dir * (ring * 0.2f * arenaRadius), out result))
                    return true;
            }
        }
        return ValidSpawn(centre, out result);
    }

    private void RetryLater()
    {
        RemovePlatformNavMesh();
        combatStarted = false;
        groundedTime = 0f;
        arenaRadius = 0f;
        retryAfter = Time.time + 3f;
    }

    private IEnumerator StartCombat()
    {
        combatStarted = true;
        if (!BuildPlatformNavMesh())
        {
            Debug.LogError("Could not build a walkable arena. Check the agent type, area mask and field radius.", this);
            RetryLater();
            yield break;
        }

        CreateBorder();
        forceField.Activate();
        bool hasPhase = TryGetComponent(out SwampBossPhase bossPhase);
        Debug.Log($"[Canopy FX] Field {forceField.name} activated on {transform.parent}. Boss phase enabled: {hasPhase && bossPhase.isActiveAndEnabled}", this);
        if (hasPhase) bossPhase.BeginArena(forceField);
        yield return new WaitForSeconds(spawnDelay);

        foreach (Transform point in spawnPoints)
        {
            if (!FindSpawn(point, out Vector3 spawn)) continue;
            GameObject enemy = Instantiate(enemyPrefab, spawn, Quaternion.identity);
            enemy.transform.SetParent(transform, true);
            NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
            agent.enabled = true;
            if (!agent.isOnNavMesh)
            {
                Debug.LogWarning("Enemy could not join the platform NavMesh.", point);
                enemy.SetActive(false);
                Destroy(enemy);
                continue;
            }
            if (groundOrcDeath && enemy.TryGetComponent<SwampEnemyAI>(out _))
            {
                var grounding = enemy.AddComponent<SwampDeathGrounding>();
                grounding.Configure(platformCollider, centre.y);
            }
            spawnedEnemies.Add(enemy);
        }

        if (spawnedEnemies.Count == 0)
        {
            Debug.LogError("No walkable spawn. Reopening the field and retrying in 3 seconds.", this);
            OpenArena();
            RetryLater();
            yield break;
        }
        enemiesSpawned = true;
    }

    private bool BuildPlatformNavMesh()
    {
        float radius = arenaRadius - 0.5f;
        if (radius <= 1f) return false;
        NavMeshBuildSettings settings = NavMesh.GetSettingsByID(filter.agentTypeID);
        var sources = new List<NavMeshBuildSource>();
        int slices = Mathf.Clamp(Mathf.CeilToInt(radius * 3f), 32, 256);
        float step = radius * 2f / slices;

        for (int i = 0; i < slices; i++)
        {
            float z = -radius + (i + 0.5f) * step;
            float edge = Mathf.Abs(z) + step * 0.5f;
            float width = 2f * Mathf.Sqrt(Mathf.Max(0f, radius * radius - edge * edge));
            if (width < 0.1f) continue;
            sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                size = new Vector3(width, 0.4f, step + 0.02f),
                transform = Matrix4x4.Translate(centre + new Vector3(0f, -0.2f, z)),
                area = 0
            });
        }

        var bounds = new Bounds(Vector3.zero, new Vector3(radius * 2f + 2f, 8f, radius * 2f + 2f));
        platformNavMesh = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, centre, Quaternion.identity);
        if (!platformNavMesh) return false;
        navMeshInstance = NavMesh.AddNavMeshData(platformNavMesh);
        if (!navMeshInstance.valid || !NavMesh.SamplePosition(centre, out NavMeshHit surface, 0.5f, filter))
            return false;

        float correction = centre.y - surface.position.y;
        if (Mathf.Abs(correction) > 0.001f)
        {
            navMeshInstance.Remove();
            navMeshInstance = NavMesh.AddNavMeshData(platformNavMesh,
                centre + Vector3.up * correction, Quaternion.identity);
        }
        return navMeshInstance.valid;
    }

    private void Update()
    {
        if (!enemiesSpawned || combatCompleted) return;
        spawnedEnemies.RemoveAll(enemy => enemy == null);
        if (spawnedEnemies.Count == 0) StartCoroutine(CompleteCombat());
    }

    private IEnumerator CompleteCombat()
    {
        combatCompleted = true;
        yield return new WaitForSeconds(completionDelay);
        if (TryGetComponent(out SwampBossPhase phase) && phase.isActiveAndEnabled)
            yield return phase.PlayVictory();
        OpenArena();
        RemovePlatformNavMesh();
        if (TryGetComponent(out Collider trigger) && trigger.isTrigger)
            trigger.enabled = false;
    }

    private void RemovePlatformNavMesh()
    {
        if (navMeshInstance.valid) navMeshInstance.Remove();
        if (platformNavMesh) Destroy(platformNavMesh);
        platformNavMesh = null;
    }

    private void OnDisable()
    {
        if (TryGetComponent(out SwampBossPhase phase))
            phase.EndArena(false);
    }

    private void OnDestroy()
    {
        if (border) Destroy(border);
        RemovePlatformNavMesh();
    }
}
