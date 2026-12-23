using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

[RequireComponent(typeof(ProceduralTerrainStreamer))]
[DisallowMultipleComponent]
public sealed class PlainsGuardian : MonoBehaviour
{
    [SerializeField] private MiniBossAI bossPrefab;
    [SerializeField, Range(25f, 100f)] private float arenaRadius = 60f;
    [SerializeField, Range(3f, 12f)] private float shrineReach = 6f;
    [Header("Electric tornado")]
    [SerializeField, Range(20f, 160f)] private float tornadoHeight = 75f;
    [SerializeField, Range(.2f, 2f)] private float spinSpeed = 1f;
    [SerializeField] private Shader effectsShader;
    private ProceduralTerrainStreamer stream;
    private ProceduralNavMeshManager navigation;
    private Transform player;
    private PlayerMovement movement;
    private CharacterController controller;
    private Vector3 summit, safe;
    private bool planned, nearby, requested;
    private float deadline;
    private GameObject activationCube;
    private GameObject boss, scenery, boundary;
    private PlainsWeather fx;
    private bool battle, defeated, enraged;
    private float retry, victoryTime;
    private string notice;
    private float noticeEnd;
    private GUIStyle style;

    public Vector3[] Plan(Vector2 centre, int seed, float mountainRadius)
    {
        summit = new Vector3(centre.x, 0f, centre.y);
        planned = true;
        return new[] { summit };
    }

    private static Vector3 Direction(float degrees)
    {
        float t = degrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t));
    }

    private void Start()
    {
        stream = GetComponent<ProceduralTerrainStreamer>();
        if (!stream.WorldReady || !planned || !bossPrefab ||
            !bossPrefab.GetComponent<EnemyHealth>() || !bossPrefab.GetComponent<NavMeshAgent>())
        {
            Debug.LogError("[Plains] Check the streamed world and assign a PlainsBoss prefab with MiniBossAI, EnemyHealth and NavMeshAgent.", this);
            enabled = false;
            return;
        }
        navigation = GetComponent<ProceduralNavMeshManager>();
        if (!navigation || bossPrefab.GetComponent<NavMeshAgent>().agentTypeID != navigation.NavigationAgentType)
        {
            Debug.LogError("[Plains] Match the boss agent type to the navigation manager.", this);
            enabled = false;
            return;
        }
        player = stream.NavigationPlayer;
        movement = player.GetComponentInChildren<PlayerMovement>();
        controller = player.GetComponent<CharacterController>();
        if (!effectsShader) effectsShader = Resources.Load<Shader>("PlainsStorm");
        if (!effectsShader || !effectsShader.isSupported)
        {
            Debug.LogError("[Plains] Check Resources/PlainsStorm.shader.", this);
            enabled = false;
            return;
        }
        fx = new PlainsWeather(effectsShader);
        Debug.Log($"[Plains] Activation cube planned at {summit}.", this);
    }

    private bool Ground(ref Vector3 point)
    {
        Vector2 c = stream.NavigationCentre;
        int step = stream.TerrainChunkSize;
        var key = new Vector2Int(Mathf.FloorToInt((point.x - c.x) / step), Mathf.FloorToInt((point.z - c.y) / step));
        if (!stream.TryGetPlayableChunk(key, out Terrain tile) || !tile) return false;
        point.y = tile.transform.position.y + tile.SampleHeight(point);
        return true;
    }

    private Transform NewGroup(string label, Vector3 pos)
    {
        Transform obj = new GameObject(label).transform;
        obj.SetParent(scenery.transform, false);
        obj.position = pos;
        return obj;
    }

    private void EnsureScenery()
    {
        if (scenery) return;
        scenery = new GameObject("Plains summit encounter");
        activationCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        activationCube.name = "Plains Activation Cube";
        activationCube.transform.SetParent(scenery.transform, false);
        activationCube.transform.localScale = Vector3.one * 2f;
        activationCube.transform.position = summit + Vector3.up;
    }

    private void UpdateEncounter()
    {
        if (fx == null || !player) return;
        nearby = false;
        if (stream.IsInsideCave || !stream.WorldReady)
        {
            Suspend();
            return;
        }
        float distance = Vector3.ProjectOnPlane(player.position - summit, Vector3.up).magnitude;
        if (defeated)
        {
            float t = Mathf.Clamp01((Time.time - victoryTime) / 4f);
            fx.Tick(summit, arenaRadius, tornadoHeight, spinSpeed, 1 - t, enraged, false);
            if (t >= 1f) { Suspend(); enabled = false; }
            return;
        }
        if (!battle && distance > 585f) { Suspend(); return; }
        if (scenery && !scenery.activeSelf) scenery.SetActive(true);
        if (!battle && !Ground(ref summit))
        {
            requested = false;
            if (scenery) scenery.SetActive(false);
            fx.Tick(summit, arenaRadius, tornadoHeight, spinSpeed, Approach(distance), false, false);
            return;
        }
        EnsureScenery();
        float time = Time.time;
        if (!battle)
        {
            bool canAct = (!movement || movement.isActiveAndEnabled) && Time.timeScale > 0f;
            nearby = canAct && distance <= shrineReach && Mathf.Abs(player.position.y - summit.y) < 4f;
            var keys = Keyboard.current;
            if (!nearby) requested = false;
            else if (!requested && keys != null && keys.fKey.wasPressedThisFrame && !keys.eKey.wasPressedThisFrame)
            {
                requested = true;
                deadline = time + 6f;
                retry = time;
            }

            if (requested && time >= deadline)
            {
                requested = false;
                Debug.LogWarning("[Plains] No reachable spawn. Check summit navigation and press F again.", this);
            }
            if (requested && time >= retry) Spawn();
        }
        if (battle && !boss)
        {
            defeated = true;
            victoryTime = time;
            battle = false;
            if (boundary) boundary.SetActive(false);
        }
        float intensity = (battle || defeated) ? 1f : Approach(distance);
        fx.Tick(summit, arenaRadius, tornadoHeight, spinSpeed, intensity, enraged, battle);
    }

    private float Approach(float distance)
    {
        return Mathf.SmoothStep(0f, .88f, Mathf.InverseLerp(300f, shrineReach, distance));
    }

    private void Spawn()
    {
        retry = Time.time + 1f;
        if (!navigation.SummitReady) return;
        var template = bossPrefab.GetComponent<NavMeshAgent>();
        var filter = new NavMeshQueryFilter { agentTypeID = template.agentTypeID, areaMask = template.areaMask };
        var path = new NavMeshPath();
        if (!NavMesh.SamplePosition(player.position, out NavMeshHit target, 5f, filter)) return;
        for (int i = 1; i <= 16; i++)
        {
            Vector3 probe = summit + Direction(i * 137.5f) * arenaRadius * .45f;
            if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, 3f, filter) ||
                Vector3.Distance(hit.position, target.position) < 8f ||
                !NavMesh.CalculatePath(hit.position, target.position, filter, path) ||
                path.status != NavMeshPathStatus.PathComplete) continue;
            Vector3 look = target.position - hit.position;
            look.y = 0;
            var ai = Instantiate(bossPrefab, hit.position, Quaternion.LookRotation(look));
            ai.transform.SetParent(scenery.transform, true);
            ai.playerTarget = player;
            ai.detectionRange = ai.healthBarRange = arenaRadius * 2 + 10;
            ai.enabled = true;
            var agent = ai.GetComponent<NavMeshAgent>();
            ai.gameObject.SetActive(true);
            agent.enabled = true;
            if (!agent.isOnNavMesh) { ai.gameObject.SetActive(false); Destroy(ai.gameObject); continue; }
            boss = ai.gameObject;
            ai.gameObject.AddComponent<PlainsPhaseLink>().owner = this;
            requested = nearby = false;
            activationCube.SetActive(false);
            battle = true;
            safe = player.position;
            MakeRing();
            return;
        }
    }

    public void Enrage()
    {
        if (!battle || enraged || !boss) return;
        enraged = true;
        boss.GetComponent<NavMeshAgent>().speed *= 1.25f;
        boss.GetComponent<MiniBossAI>().attackCooldown *= .8f;
    }

    private void MakeRing()
    {
        boundary = NewGroup("Summit boundary", summit).gameObject;
        for (int i = 0; i < 80; i++)
        {
            Transform wall = NewGroup("Boundary", summit + Direction(i * 4.5f) * arenaRadius);
            wall.SetParent(boundary.transform, true);
            wall.rotation = Quaternion.Euler(0, 90 - i * 4.5f, 0);
            var box = wall.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(2 * (arenaRadius + 1) * Mathf.Tan(Mathf.PI / 80) + .12f, 30, 1);
            box.center = Vector3.up * 11;
        }
    }

    private void LateUpdate()
    {
        UpdateEncounter();
        if (!battle || !player || stream.IsInsideCave) return;
        Vector3 d = player.position - summit;
        d.y = 0;
        if (d.magnitude < arenaRadius - .5f) safe = player.position;
        if (d.magnitude <= arenaRadius) return;
        bool restore = controller && controller.enabled;
        if (restore) controller.enabled = false;
        player.position = safe;
        if (restore) controller.enabled = true;
    }

    public bool TryDestination(out Vector3 destination)
    {
        destination = summit + Vector3.forward * Mathf.Min(3.8f, shrineReach * .85f);
        return planned && !battle && !defeated && isActiveAndEnabled;
    }

    private void Message(string text) { notice = text; noticeEnd = Time.time + 3.5f; }

    private void OnGUI()
    {
        if (!player || !scenery || !scenery.activeSelf) return;
        string label = null;
        if (nearby) label = requested ? "Awakening..." : "[ F ]   Awaken the Plains Guardian";
        else if (Time.time < noticeEnd) label = notice;
        if (label == null) return;
        if (style == null) { style = new GUIStyle(GUI.skin.box); style.alignment = TextAnchor.MiddleCenter; style.normal.textColor = Color.white; }
        style.fontSize = Mathf.Clamp(Screen.height / 49, 14, 24);
        GUI.Box(new Rect(Screen.width * .5f - 200, Screen.height * .79f, 400, 42), label, style);
    }

    private void Suspend()
    {
        requested = nearby = false;
        if (scenery && scenery.activeSelf) scenery.SetActive(false);
        fx?.Restore();
    }

    private void OnDisable() => Suspend();

    private void OnDestroy()
    {
        fx?.Dispose();
        if (scenery) Destroy(scenery);
    }
}
