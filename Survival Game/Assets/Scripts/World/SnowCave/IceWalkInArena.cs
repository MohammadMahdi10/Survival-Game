using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;

[DisallowMultipleComponent]
public sealed class IceWalkInArena : MonoBehaviour
{
    [Header("Assign the existing boss in this scene or its prefab")]
    public GameObject iceBoss;
    public Transform bossSpawn;
    [Min(5)] public float radius = 22;
    [Min(1)] public float entryInset = 3;
    [Min(.5f)] public float floorTolerance = 3;
    public Transform playerOverride;
    public UnityEvent onBattleStarted = new UnityEvent();
    public UnityEvent onBattleEnded = new UnityEvent();
    [SerializeField] private Shader stormShader;
    [Header("Ice force field")]
    public Material forceFieldMaterial;
    [Min(.15f)] public float collapseSeconds = 1.6f;
    [Min(0)] public float holdSeconds = .38f;
    [Min(.3f)] public float shatterSeconds = 2.6f;
    [Range(24, 650)] public int shardCount = 300;
    [Header("Boss detection")]
    public bool engageOnEntry = true;
    [Min(0)] public float detectionPadding = 10;
    private Shader Effect;
    private Material runtimeField;
    private Mesh fragments;
    private Transform shell;

    private GameObject live;
    private Transform actor;
    private CharacterController controller;
    private bool fighting, ended, sceneBoss;
    private float retry;
    private float Entry => Mathf.Max(1, radius - Mathf.Clamp(entryInset, 1, radius - 1));
    private void Start()
    {
        bool valid = true;
        if (!iceBoss)
        {
            Debug.LogError("[Ice] Assign Ice Boss on " + name + " to the boss object or prefab.", this);
            valid = false;
        }
        else if (transform == iceBoss.transform || transform.IsChildOf(iceBoss.transform))
        {
            Debug.LogError("[Ice] " + name + " is the boss or a child of it. Put IceWalkInArena on a separate active IceArenaCentre at floor level, outside the boss hierarchy.", this);
            valid = false;
        }
        Effect = stormShader ? stormShader : Resources.Load<Shader>("IceWalkInStorm");
        if (!Effect) Effect = Shader.Find("IceArena/Blizzard");
        if (!Effect)
        {
            Debug.LogError("[Ice] Missing shader. Drag IceWalkInStorm.shader from Project into Storm Shader on " + name + ".", this);
            valid = false;
        }
        else if (Effect.name != "IceArena/Blizzard")
        {
            Debug.LogError("[Ice] Wrong shader on " + name + ". Assign IceWalkInStorm.shader (IceArena/Blizzard).", this);
            valid = false;
        }
        else if (!Effect.isSupported)
        {
            Debug.LogError("[Ice] IceArena/Blizzard is unsupported. Select IceWalkInStorm.shader and check shader compilation errors in the Inspector and Console.", this);
            valid = false;
        }
        if (!forceFieldMaterial) forceFieldMaterial = Resources.Load<Material>("IceForceField");
        if (!forceFieldMaterial || !forceFieldMaterial.shader || !forceFieldMaterial.shader.isSupported ||
            forceFieldMaterial.shader.name != "IceArena/Frozen Veil")
        {
            Debug.LogError("[Ice] Assign IceForceField.mat using the IceArena/Frozen Veil shader.", this);
            valid = false;
        }
        if (!valid) { enabled = false; return; }
        sceneBoss = iceBoss.scene.IsValid();
        if (!sceneBoss && !bossSpawn)
        {
            Debug.LogError("Assign Boss Spawn for a prefab, or drag the cave's existing boss into Ice Boss.", this);
            enabled = false; return;
        }
        Vector3 offset = (sceneBoss ? iceBoss.transform.position : bossSpawn.position) - transform.position;
        offset.y = 0;
        if (offset.magnitude > radius - 1)
        {
            Debug.LogError("Ice Boss is outside the ring. Move it inside the cyan circle.", this);
            enabled = false; return;
        }
        if (sceneBoss) iceBoss.SetActive(false);
    }

    private void FindActor()
    {
        actor = playerOverride;
        if (!actor)
        {
            var world = FindFirstObjectByType<ProceduralTerrainStreamer>();
            if (world) actor = world.NavigationPlayer;
        }
        if (!actor)
        {
            var movement = FindFirstObjectByType<PlayerMovement>();
            if (movement) actor = movement.transform;
        }
        if (!actor)
        {
            var go = GameObject.FindWithTag("Player");
            if (go) actor = go.transform;
        }
        if (actor)
        {
            controller = actor.GetComponentInParent<CharacterController>();
            if (!controller) controller = actor.GetComponentInChildren<CharacterController>();
        }
    }
    private void Update()
    {
        if (ended) return;
        if (fighting)
        {
            if (!live || !live.activeInHierarchy) EndBattle();
            return;
        }
        if (Time.timeScale <= 0) return;
        if (!actor || !actor.gameObject.activeInHierarchy)
        {
            if (Time.unscaledTime < retry) return;
            retry = Time.unscaledTime + .25f;
            FindActor();
            if (!actor || !actor.gameObject.activeInHierarchy) return;
        }
        Vector3 feet = actor.position;
        if (controller && controller.enabled && controller.gameObject.activeInHierarchy)
        {
            Bounds b = controller.bounds;
            feet = new Vector3(b.center.x, b.min.y, b.center.z);
        }
        Vector3 d = feet - transform.position;
        if (Mathf.Abs(d.y) > floorTolerance || d.x * d.x + d.z * d.z > Entry * Entry) return;
        StartBattle();
    }
    public void StartBattle()
    {
        if (!isActiveAndEnabled || !Effect || !iceBoss || fighting || ended) return;
        live = sceneBoss ? iceBoss : Instantiate(iceBoss, bossSpawn.position, bossSpawn.rotation);
        if (!sceneBoss) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(live, gameObject.scene);
        fighting = true;
        if (engageOnEntry)
        {
            if (!actor) FindActor();
            var ai = live.GetComponentInChildren<MiniBossAI>(true);
            if (ai && actor)
            {
                ai.playerTarget = actor;
                ai.detectionRange = Mathf.Max(ai.detectionRange, 2f * radius + detectionPadding);
                ai.enabled = true;
            }
            else Debug.LogWarning("[Ice] Could not find MiniBossAI or the player. Check the boss target and detection settings.", this);
        }
        live.SetActive(true);
        Show(transform.position, radius);
        Debug.Log("Ice arena entered. Blizzard active.", this);
        onBattleStarted.Invoke();
    }
    public void EndBattle()
    {
        if (!fighting) return;
        fighting = false;
        ended = true;
        if (isActiveAndEnabled && root && shell) StartCoroutine(FinishField());
        else StopStorm();
        onBattleEnded.Invoke();
    }
    private void OnDisable()
    {
        StopAllCoroutines();
        if (fighting || ended) StopStorm();
        else if (!ended && sceneBoss && iceBoss) iceBoss.SetActive(true);
    }
    private void OnEnable()
    {
        if (fighting && live && !root) Show(transform.position, radius);
        else if (!ended && sceneBoss && iceBoss) iceBoss.SetActive(false);
    }
    private void OnDrawGizmosSelected()
    {
        for (int ring = 0; ring < 2; ring++)
        {
            float r = ring == 0 ? radius : Entry;
            Gizmos.color = ring == 0 ? Color.cyan : Color.green;
            Vector3 last = transform.position + Vector3.right * r;
            for (int i = 1; i <= 96; i++)
            {
                float a = i * Mathf.PI / 48;
                var p = transform.position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                Gizmos.DrawLine(last, p); last = p;
            }
        }
    }
    private GameObject root;
    private readonly List<Material> mats = new List<Material>();

    private Mesh surface;
    private Material Make(int mode, Color c)
    {
        var m = new Material(Effect);
        m.SetFloat("_Mode", mode); m.SetColor("_Color", c); mats.Add(m);
        return m;
    }
    private GameObject Part(string label, Mesh shape, Material mat)
    {
        var obj = new GameObject(label);
        obj.transform.SetParent(root.transform, false);
        obj.AddComponent<MeshFilter>().sharedMesh = shape;
        var r = obj.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return obj;
    }
    private void Show(Vector3 centre, float radius)
    {
        StopStorm();
        root = new GameObject("Ice arena blizzard");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, gameObject.scene);
        root.transform.position = centre;
        const int sides = 128, rows = 64;
        var vertices = new List<Vector3> { Vector3.down * radius };
        var indices = new List<int>();
        for (int j = 1; j < rows; j++)
        {
            float angle = Mathf.PI * (j / (float)rows - .5f);
            float y = radius * Mathf.Sin(angle), r = radius * Mathf.Cos(angle);
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2 * Mathf.PI / sides;
                vertices.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
            }
        }
        int top = vertices.Count;
        vertices.Add(Vector3.up * radius);
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            indices.Add(0); indices.Add(1 + i); indices.Add(1 + next);
            for (int j = 0; j < rows - 2; j++)
            {
                int a = 1 + j * sides + i, b = 1 + j * sides + next;
                indices.Add(a); indices.Add(a + sides); indices.Add(b);
                indices.Add(b); indices.Add(a + sides); indices.Add(b + sides);
            }
            indices.Add(top); indices.Add(top - sides + next); indices.Add(top - sides + i);
            float yaw = i * 2 * Mathf.PI / sides;
            Vector3 dir = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
            var wall = new GameObject("Ice boundary");
            wall.transform.SetParent(root.transform, false);
            wall.transform.localPosition = dir * radius + Vector3.up * 6;
            wall.transform.rotation = Quaternion.LookRotation(dir);
            wall.AddComponent<BoxCollider>().size = new Vector3(2 * radius * Mathf.Tan(Mathf.PI / sides) + .23f, 18, 1);
        }
        surface = new Mesh { name = "Frost sphere" };
        surface.SetVertices(vertices); surface.SetTriangles(indices, 0);
        runtimeField = new Material(forceFieldMaterial);
        mats.Add(runtimeField);
        runtimeField.SetFloat("_Born", Time.time);
        runtimeField.SetFloat("_Radius", radius);
        shell = Part("Ice force field", surface, runtimeField).transform;
        Snow(radius);
    }
    private void Snow(float radius)
    {
        var flakes = new GameObject("Crosswind snow");
        flakes.transform.SetParent(root.transform, false);
        flakes.transform.localPosition = new Vector3(-radius * .52f, 10, 0);
        var ps = flakes.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.startLifetime = 2.5f; main.startSpeed = 0; main.startSize = new ParticleSystem.MinMaxCurve(.035f, .145f);
        main.maxParticles = 2800; main.loop = true; main.prewarm = true;
        var emission = ps.emission; emission.rateOverTime = 1000;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(radius * 2, 3, radius * 2);
        var vel = ps.velocityOverLifetime; vel.enabled = true;
        vel.x = radius * .42f; vel.y = -5; vel.z = 1.1f;
        var noise = ps.noise; noise.enabled = true; noise.strength = .65f; noise.frequency = .36f;
        flakes.GetComponent<ParticleSystemRenderer>().sharedMaterial = Make(6, Color.white);
        ps.Play();
    }
    private IEnumerator FinishField()
    {
        foreach (var wall in root.GetComponentsInChildren<BoxCollider>()) wall.enabled = false;
        var snow = root.GetComponentInChildren<ParticleSystem>();
        if (snow) snow.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        float elapsed = 0, duration = Mathf.Max(.15f, collapseSeconds);
        float core = Mathf.Clamp(1.1f / radius, .003f, .12f);
        while (elapsed < duration && shell)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / duration));
            shell.localScale = Vector3.one * Mathf.Lerp(1, core, t);
            shell.localPosition = Vector3.up * (1.45f * t);
            runtimeField.SetFloat("_Fracture", t);
            yield return null;
        }
        if (holdSeconds > 0) yield return new WaitForSeconds(holdSeconds);
        if (shell) shell.gameObject.SetActive(false);
        if (!root) yield break;

        // A single mesh of tumbling, double-sided crystalline splinters.
        int count = Mathf.Clamp(shardCount, 24, 650);
        fragments = new Mesh { name = "Ice splinters" };
        fragments.MarkDynamic();
        var v = new Vector3[count * 4];
        var colours = new Color[v.Length];
        var faces = new int[count * 6];
        var launch = new Vector3[count];
        var axes = new Vector3[count];
        var random = new System.Random(271);
        float reach = Mathf.Clamp(radius * .91f, 8, 165);
        float span = Mathf.Clamp(radius * .009f, .16f, 1.15f);
        var burst = new Material(runtimeField);
        mats.Add(burst);
        burst.SetFloat("_Shard", 1);
        Part("Breaking frost", fragments, burst);
        for (int i = 0; i < count; i++)
        {
            int k = i * 4, j = i * 6;
            faces[j] = k; faces[j + 1] = k + 1; faces[j + 2] = k + 2;
            faces[j + 3] = k; faces[j + 4] = k + 2; faces[j + 5] = k + 3;
            float a = 2.399963f * i;
            Vector3 outwards = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            launch[i] = outwards * reach * (.24f + .88f * (float)random.NextDouble());
            axes[i] = new Vector3(-outwards.z, .3f + (float)random.NextDouble(), outwards.x).normalized;
            colours[k] = Color.white;
            colours[k + 1] = new Color(.38f, .77f, 1);
            colours[k + 2] = new Color(.18f, .52f, .96f);
            colours[k + 3] = new Color(.67f, .94f, 1);
        }
        fragments.vertices = v; fragments.colors = colours; fragments.triangles = faces;
        fragments.bounds = new Bounds(Vector3.zero, Vector3.one * (reach * 3f + 60));
        duration = Mathf.Max(.3f, shatterSeconds);
        elapsed = 0;
        while (elapsed < duration && root)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float u = 1 - (1 - t) * (1 - t) * (1 - t);
            for (int i = 0; i < count; i++)
            {
                float loft = 2 + Mathf.Repeat(i * .618034f, 1) * Mathf.Min(14, reach * .32f);
                Vector3 p = launch[i] * u + Vector3.up * (1.45f + 4 * t * (1 - t) * loft - 3 * t * t);
                float size = span * (.42f + Mathf.Repeat(i * .377f, 1)) * (1 - .66f * t);
                Quaternion rot = Quaternion.AngleAxis(i * 137 + t * (360 + i % 7 * 80), axes[i]);
                Vector3 longEdge = rot * Vector3.up * size;
                Vector3 shortEdge = rot * Vector3.right * size * .32f;
                int k = i * 4;
                v[k] = p + longEdge; v[k + 1] = p + shortEdge;
                v[k + 2] = p - longEdge * .62f; v[k + 3] = p - shortEdge * .72f;
            }
            fragments.vertices = v;
            burst.SetFloat("_Fade", 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.38f, 1, t)));
            elapsed += Time.deltaTime;
            yield return null;
        }
        StopStorm();
    }
    public void StopStorm()
    {
        if (root) { root.SetActive(false); Destroy(root); root = null; }
        if (surface) Destroy(surface);
        if (fragments) Destroy(fragments);
        fragments = null; shell = null; runtimeField = null;
        surface = null;
        foreach (var m in mats) if (m) Destroy(m);
        mats.Clear();
    }
    private void OnDestroy() => StopStorm();

    public void ShowFinalBossEffects(
        Vector3 centre,
        float arenaRadius,
        Material fieldMaterial,
        Shader assignedStormShader)
    {
        Effect = assignedStormShader;

        if (!Effect)
            Effect = Resources.Load<Shader>("IceWalkInStorm");

        if (!Effect)
            Effect = Shader.Find("IceArena/Blizzard");

        forceFieldMaterial = fieldMaterial;

        if (!forceFieldMaterial)
            forceFieldMaterial =
                Resources.Load<Material>("IceForceField");

        if (!Effect || !Effect.isSupported)
        {
            Debug.LogError(
                "[Final Boss] Missing or unsupported IceWalkInStorm.shader",
                this
            );

            return;
        }

        if (!forceFieldMaterial)
        {
            Debug.LogError(
                "[Final Boss] Missing IceForceField.mat",
                this
            );

            return;
        }

        if (!forceFieldMaterial.shader ||
            !forceFieldMaterial.shader.isSupported ||
            forceFieldMaterial.shader.name != "IceArena/Frozen Veil")
        {
            Debug.LogError(
                "[Final Boss] IceForceField must use IceArena/Frozen Veil.",
                this
            );

            return;
        }

        radius = arenaRadius;

        Show(centre, radius);
    }
}
