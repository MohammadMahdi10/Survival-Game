using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class SwampCombatZone : MonoBehaviour
{
    [Header("Force Field")]
    [SerializeField] private CircularForceField forceField;

    [Header("Enemy Settings")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private Transform[] spawnPoints;

    [Header("Combat Settings")]
    [SerializeField] private float spawnDelay = 1.5f;
    [SerializeField] private float completionDelay = 1f;

    private List<GameObject> spawnedEnemies = new List<GameObject>();

    private bool combatStarted;
    private bool combatCompleted;
    private bool enemiesSpawned;

    private NavMeshData platformNavMesh;
    private NavMeshDataInstance navMeshInstance;

    private void OnTriggerEnter(Collider other)
    {
        if (combatStarted || combatCompleted)
            return;

        bool isPlayer = other.CompareTag("Player") ||
            other.GetComponentInParent<PlayerStats>() != null;

        if (!isPlayer)
            return;

        if (forceField == null || enemyPrefab == null ||
            spawnPoints == null || spawnPoints.Length == 0)
        {
            return;
        }

        StartCoroutine(StartCombat());
    }

    private IEnumerator StartCombat()
    {
        combatStarted = true;

        if (!BuildPlatformNavMesh())
        {
            Debug.LogError("Platform NavMesh generation failed.", this);

            RemovePlatformNavMesh();

            combatStarted = false;
            yield break;
        }

        forceField.Activate();

        yield return new WaitForSeconds(spawnDelay);

        NavMeshAgent prefabAgent =
            enemyPrefab.GetComponent<NavMeshAgent>();

        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            agentTypeID = prefabAgent.agentTypeID,
            areaMask = prefabAgent.areaMask
        };

        foreach (Transform point in spawnPoints)
        {
            if (point == null)
                continue;

            if (NavMesh.SamplePosition(
                point.position,
                out NavMeshHit hit,
                2f,
                filter))
            {
                GameObject enemy = Instantiate(
                    enemyPrefab,
                    hit.position,
                    Quaternion.identity);

                enemy.transform.SetParent(transform, true);

                NavMeshAgent agent =
                    enemy.GetComponent<NavMeshAgent>();

                agent.enabled = true;

                spawnedEnemies.Add(enemy);
            }
        }

        if (spawnedEnemies.Count == 0)
        {

            forceField.Deactivate();

            RemovePlatformNavMesh();

            combatStarted = false;
            yield break;
        }

        enemiesSpawned = true;
    }

    private void RemovePlatformNavMesh()
    {
        if (navMeshInstance.valid)
            navMeshInstance.Remove();

        if (platformNavMesh != null)
        {
            Destroy(platformNavMesh);
            platformNavMesh = null;
        }
    }

    private void OnDestroy()
    {
        RemovePlatformNavMesh();
    }

    private void Update()
    {
        if (!combatStarted || combatCompleted || !enemiesSpawned)
            return;

        spawnedEnemies.RemoveAll(enemy => enemy == null);

        if (spawnedEnemies.Count == 0)
        {
            StartCoroutine(CompleteCombat());
        }
    }

    private IEnumerator CompleteCombat()
    {
        combatCompleted = true;

        yield return new WaitForSeconds(completionDelay);

        forceField.Deactivate();
        RemovePlatformNavMesh();

        Collider trigger = GetComponent<Collider>();

        if (trigger != null)
            trigger.enabled = false;
    }

    private bool BuildPlatformNavMesh()
    {
        NavMeshAgent enemyAgent =
            enemyPrefab.GetComponent<NavMeshAgent>();

        if (enemyAgent == null)
            return false;

        Vector3 centre = forceField.transform.position;

        float radius = forceField.Radius - 0.5f;

        if (radius <= 1f)
            return false;

        NavMeshBuildSettings settings =
            NavMesh.GetSettingsByID(enemyAgent.agentTypeID);

        List<NavMeshBuildSource> sources =
            new List<NavMeshBuildSource>();

        int slices = 32;
        float step = radius * 2f / slices;

        for (int i = 0; i < slices; i++)
        {
            float z = -radius + (i + 0.5f) * step;

            float edge = Mathf.Abs(z) + step * 0.5f;

            float width = 2f * Mathf.Sqrt(
                Mathf.Max(0f, radius * radius - edge * edge));

            if (width < 0.1f)
                continue;

            sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,

                size = new Vector3(width, 0.4f, step + 0.02f),

                transform = Matrix4x4.Translate(
                    centre + new Vector3(0f, -0.2f, z)),

                area = 0
            });
        }

        Bounds bounds = new Bounds(
            Vector3.zero,
            new Vector3(
                radius * 2f + 2f,
                8f,
                radius * 2f + 2f));

        platformNavMesh = NavMeshBuilder.BuildNavMeshData(
            settings,
            sources,
            bounds,
            centre,
            Quaternion.identity);

        if (platformNavMesh == null)
            return false;

        navMeshInstance =
            NavMesh.AddNavMeshData(platformNavMesh);

        return navMeshInstance.valid;
    }
}
