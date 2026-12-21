using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

[DisallowMultipleComponent]
public sealed class DesertBossEncounter : MonoBehaviour
{
    [SerializeField] private MiniBossAI bossPrefab;
    [SerializeField] private Transform bossSpawnPoint;
    [SerializeField] private DesertAltar altar;
    [SerializeField, Min(1f)] private float searchRadius = 10f;
    [SerializeField] private UnityEvent onBattleStarted = new UnityEvent();
    [SerializeField] private UnityEvent onBossDefeated = new UnityEvent();

    private ProceduralNavMeshManager navigation;
    private ProceduralBiomeGenerator world;
    private DesertSandstorm storm;
    private GameObject boss;

    public void CheckStormHealth(float current, float maximum)
    {
        if (fighting && storm && maximum > 0f && current > 0f && current <= maximum * .5f)
            storm.Enrage();
    }
    private bool waiting, fighting;

    private void Reset() => FindMarkers();

    private void FindMarkers()
    {
        if (!altar) altar = GetComponentInChildren<DesertAltar>(true);
        if (!bossSpawnPoint) bossSpawnPoint = transform.Find("BossSpawnPoint");
    }

    private void Start()
    {
        FindMarkers();
        storm = GetComponent<DesertSandstorm>();
        if (!storm) storm = gameObject.AddComponent<DesertSandstorm>();
        navigation = FindFirstObjectByType<ProceduralNavMeshManager>();
        if (navigation) world = navigation.GetComponent<ProceduralBiomeGenerator>();
        if (navigation && navigation.DesertBossDefeated && altar) altar.enabled = false;
    }

    public void Awaken()
    {
        if (!isActiveAndEnabled || waiting || fighting || boss) return;
        if (navigation && navigation.DesertBossDefeated) return;
        if (!navigation || !world || !world.VillagePlanned || !bossPrefab || !altar || !bossSpawnPoint)
        {
            Fail("Check Boss Prefab, Boss Spawn Point, Altar and the streamed world.");
            return;
        }
        NavMeshAgent agent = bossPrefab.GetComponent<NavMeshAgent>();
        if (!agent || !bossPrefab.GetComponent<EnemyHealth>() || agent.agentTypeID != navigation.NavigationAgentType)
        {
            Fail("Boss root needs EnemyHealth and a NavMeshAgent matching the world's agent type.");
            return;
        }
        StartCoroutine(Spawn(agent));
    }

    private IEnumerator Spawn(NavMeshAgent template)
    {
        waiting = true;
        float deadline = Time.realtimeSinceStartup + 6f;
        var filter = new NavMeshQueryFilter { agentTypeID = template.agentTypeID, areaMask = template.areaMask };
        var path = new NavMeshPath();
        while (Time.realtimeSinceStartup < deadline)
        {
            Transform player = navigation.VillagePlayer;
            if (player && Vector2.Distance(new Vector2(player.position.x, player.position.z),
                new Vector2(world.VillagePosition.x, world.VillagePosition.z)) > world.VillageFlatRadius - 3f)
            {
                Fail("Return to the altar to start combat.");
                yield break;
            }
            if (navigation.VillageReady && player &&
                NavMesh.SamplePosition(player.position, out NavMeshHit target, 5f, filter) &&
                FindSpawn(target.position, filter, path, out Vector3 position))
            {
                Vector3 facing = player.position - position;
                facing.y = 0f;
                Quaternion rotation = facing.sqrMagnitude > .001f ? Quaternion.LookRotation(facing) : Quaternion.identity;
                MiniBossAI ai = Instantiate(bossPrefab, position, rotation);
                ai.transform.SetParent(transform, true);
                ai.ConfigureDesertFight(player, transform.parent, 2f * world.VillageFlatRadius + 10f);
                ai.enabled = true;
                var agent = ai.GetComponent<NavMeshAgent>();
                ai.gameObject.SetActive(true);
                agent.enabled = true;
                if (!agent.isOnNavMesh)
                {
                    ai.gameObject.SetActive(false);
                    Destroy(ai.gameObject);
                    Fail("Agent could not join the village NavMesh.");
                    yield break;
                }
                boss = ai.gameObject;
                waiting = false;
                fighting = true;
                Debug.Log($"[Desert] Guardian spawned at {position}. Complete route to player.", boss);
                storm.Begin(world.VillagePosition, world.VillageFlatRadius, player);
                onBattleStarted.Invoke();
                yield break;
            }
            yield return new WaitForSecondsRealtime(.4f);
        }
        Fail("No complete path to the player. Place BossSpawnPoint in a clear street and check building colliders.");
    }

    private bool FindSpawn(Vector3 target, NavMeshQueryFilter filter, NavMeshPath path, out Vector3 position)
    {
        Vector3 start = bossSpawnPoint.position;
        start.y = world.VillagePosition.y;
        for (int i = 0; i <= 36; i++)
        {
            float angle = i * 2.399963f;
            float distance = searchRadius * Mathf.Sqrt(i / 36f);
            Vector3 probe = start + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
            if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, 1.5f, filter)) continue;
            if (Mathf.Abs(hit.position.y - start.y) > 1f ||
                Vector3.Distance(hit.position, target) < 4f ||
                Vector3.Distance(hit.position, world.VillagePosition) > world.VillageFlatRadius - 2f) continue;
            if (!NavMesh.CalculatePath(hit.position, target, filter, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            position = hit.position;
            return true;
        }
        position = default;
        return false;
    }

    private void Fail(string message)
    {
        waiting = false;
        if (altar) altar.Rearm();
        Debug.LogWarning("[Desert] " + message, this);
    }

    private void Update()
    {
        if (!fighting) return;
        if (!boss)
        {
            fighting = false;
            if (navigation) navigation.DesertBossDefeated = true;
            if (storm) storm.Disperse();
            onBossDefeated.Invoke();
            Debug.Log("[Desert] Guardian defeated.", this);
            return;
        }
        if (!navigation || !navigation.VillagePlayer || !world) return;
        Vector3 delta = navigation.VillagePlayer.position - world.VillagePosition;
        delta.y = 0f;
        if ((storm && storm.IsSealed) || delta.magnitude <= world.VillageFlatRadius + 22f) return;
        fighting = false;
        if (storm) storm.ResetStorm();
        boss.SetActive(false);
        Destroy(boss);
        if (altar) altar.Rearm();
        Debug.Log("[Desert] Player left the village. Altar reset.", this);
    }

    private void OnEnable()
    {
        if (fighting && boss && storm && world && navigation && navigation.VillagePlayer)
            storm.Begin(world.VillagePosition, world.VillageFlatRadius, navigation.VillagePlayer);
    }

    private void OnDisable()
    {
        if (storm) storm.ResetStorm();
        if (!waiting) return;
        StopAllCoroutines();
        waiting = false;
        if (altar) altar.Rearm();
    }
}
