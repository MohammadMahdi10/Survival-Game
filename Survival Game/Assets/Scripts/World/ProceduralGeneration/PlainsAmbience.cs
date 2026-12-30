using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class PlainsAmbience : MonoBehaviour
{
    [System.Serializable]
    public sealed class Settings
    {
        [Header("Grass Assets")]
        public GameObject[] grassPrefabs = new GameObject[4];

        [Range(0f, 3f)]
        public float grassDensity = 1f;

        [Min(0.01f)]
        public float grassMinScale = 0.8f;

        [Min(0.01f)]
        public float grassMaxScale = 1.4f;

        [Header("Flower Assets")]
        public GameObject[] flowerPrefabs = new GameObject[5];

        [Range(0f, 3f)]
        public float flowerDensity = 1f;

        [Min(0.01f)]
        public float flowerMinScale = 0.7f;

        [Min(0.01f)]
        public float flowerMaxScale = 1.1f;

        [Header("Vegetation Rendering")]

        [Range(30f, 250f)]
        public float detailDistance = 120f;

        [Range(10f, 80f)]
        public float vegetationWindDistance = 35f;

        [Range(0.5f, 0.98f)]
        public float vegetationFadeStart = 0.88f;

        [Header("Wind")]
        [Range(0f, 2f)]
        public float wind = 0.85f;

        public bool canopyWind = true;

        [Header("Tree Shadows")]
        [Range(0f, 0.75f)]
        public float rootShadow = 0.38f;

        public bool castTreeShadows = true;

        [Header("Atmosphere")]
        public bool distanceFog = true;

        [Range(30f, 250f)]
        public float hazeStart = 100f;

        [Range(275f, 950f)]
        public float hazeEnd = 580f;

        [Header("Desert Sky and Fog")]
        public Color desertDayHaze = new Color(0.92f, 0.715f, 0.55f);
        public Color desertNightHaze = new Color(0.115f, 0.085f, 0.085f);

        [Range(30f, 250f)]
        public float desertFogStart = 100f;

        [Range(275f, 950f)]
        public float desertFogEnd = 580f;



        [Header("Vegetation Appearance")]

        [Range(0.1f, 2f)]
        public float grassHeight = 0.55f;

        [Range(0.1f, 2f)]
        public float flowerHeight = 0.65f;

        [Header("Individual Grass Rotations")]
        public Vector3[] grassRotations = new Vector3[4];

        [Header("Individual Flower Rotations")]
        public Vector3[] flowerRotations = new Vector3[5];

        [Header("Individual Grass Scales")]
        public float[] grassScaleMultipliers =
        { 1f, 1f, 1f, 1f };

        [Header("Individual Flower Scales")]
        public float[] flowerScaleMultipliers =
        { 1f, 1f, 1f, 1f, 1f };

        [Header("Ground Alignment")]
        [Range(-0.3f, 0.3f)]
        public float grassGroundOffset = 0.02f;

        [Range(-0.3f, 0.3f)]
        public float flowerGroundOffset = 0f;

        [Header("Wind Streaks")]

        public ParticleSystem windStreakPrefab;

        public bool enableWindStreaks = true;

        [Range(2f, 30f)]
        public float minimumWindInterval = 8f;

        [Range(5f, 60f)]
        public float maximumWindInterval = 20f;

        [Range(5f, 50f)]
        public float windSpawnDistance = 18f;
    }

    Settings settings;
    ProceduralBiomeGenerator biome;
    System.Func<Vector2, bool> allowed;
    Material contact;
    Shader canopy;
    readonly Dictionary<Material, Material> windMaterials = new Dictionary<Material, Material>();
    readonly List<Terrain> tiles = new List<Terrain>();
    readonly List<TreeRoot> roots = new List<TreeRoot>();
    readonly Dictionary<Vector2Int, Patch> patches = new Dictionary<Vector2Int, Patch>();
    readonly List<Vector2Int> expired = new List<Vector2Int>();
    private MaterialPropertyBlock props;

    private float nextWindStreak;
    private ParticleSystem activeWindStreak;
    private Vector3 windDirection =
        new Vector3(1f, 0f, 0.38f).normalized;

    Camera main, modified;
    bool running;
    float blend, lastWind = -1;
    private float snowBlend;
    private SwampAmbience swampAmbience;
    private SnowAmbience snowAmbience;
    private DesertAmbience desertAmbience;
    float nextCheck;
    Vector2 lastEye;
    float builtGrass, builtFlowers;
    const int Cell = 25;
    struct Patch
    {
        public Terrain tile;
        public GameObject obj;
    }
    struct TreeRoot { public Transform tree; public Vector3 position; public Mesh mesh; public Terrain terrain; public float radius; }
    bool prevFog;
    FogMode prevMode;
    Color prevColour;
    Color savedBackground;
    CameraClearFlags savedClearFlags;
    bool appliedBiomeSky;
    float prevStart, prevEnd;

    private void Awake()
    {
        props = new MaterialPropertyBlock();
    }

    public void Initialise(
        ProceduralBiomeGenerator source,
        Settings values,
        System.Func<Vector2, bool> accept)
    {
        StopStreaming();

        biome = source;
        swampAmbience = source.GetComponent<SwampAmbience>();
        snowAmbience = source.GetComponent<SnowAmbience>();
        desertAmbience = source.GetComponent<DesertAmbience>();
        settings = values ?? new Settings();
        allowed = accept;

        if (props == null)
            props = new MaterialPropertyBlock();

        Shader rootShader =
            Resources.Load<Shader>("PlainsLiving/Contact");

        canopy =
            Resources.Load<Shader>("PlainsLiving/Canopy");

        if (rootShader != null && rootShader.isSupported)
            contact = new Material(rootShader);

        if (contact == null || canopy == null || !canopy.isSupported)
        {
            Debug.LogWarning(
                "Check the Contact and Canopy shaders.",
                this
            );
        }

        running = true;
        enabled = true;
    }

    public void Track(Terrain tile) { if (running && tile && !tiles.Contains(tile)) { tiles.Add(tile); nextCheck = 0; } }

    public void RegisterTree(GameObject tree, Terrain tile, Vector3 foot)
    {
        if (!running) return;
        var renderers = tree.GetComponentsInChildren<MeshRenderer>(true);
        float height = 1f;
        foreach (var r in renderers)
            height = Mathf.Max(height, r.bounds.max.y - foot.y);
        roots.Add(new TreeRoot
        {
            tree = tree.transform,
            terrain = tile,
            position = foot,
            radius = Mathf.Clamp(height * .18f, 1.4f, 3.2f)
        });
        foreach (var r in renderers)
        {
            if (settings.castTreeShadows)
            {
                if (r.shadowCastingMode == ShadowCastingMode.Off) r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            if (!settings.canopyWind || !canopy || !canopy.isSupported) continue;
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                if (!src || !src.shader) continue;
                string shader = src.shader.name;
                if (shader != "Standard" && shader != "Standard (Specular setup)" &&
                    shader != "Plains/BluBlu Built-in Preview" && shader != "Legacy Shaders/Diffuse") continue;
                if (src.HasProperty("_Mode") && src.GetFloat("_Mode") > 1f) continue;
                if (!windMaterials.TryGetValue(src, out var m))
                {
                    m = new Material(canopy);
                    m.mainTexture = src.mainTexture;
                    m.mainTextureScale = src.mainTextureScale;
                    m.mainTextureOffset = src.mainTextureOffset;
                    if (src.HasProperty("_Color")) m.color = src.color;
                    if (src.HasProperty("_UseVertex")) m.SetFloat("_UseVertex", src.GetFloat("_UseVertex"));
                    if (src.HasProperty("_Cutoff") && (src.IsKeywordEnabled("_ALPHATEST_ON") || shader.StartsWith("Plains/")))
                        m.SetFloat("_Cutoff", src.GetFloat("_Cutoff"));
                    m.SetFloat("_Breeze", settings.wind);
                    windMaterials.Add(src, m);
                }
                mats[i] = m;
                changed = true;
            }
            if (!changed) continue;
            r.sharedMaterials = mats;
            r.GetPropertyBlock(props);
            props.SetVector("_BaseHeight", new Vector4(foot.y, height, foot.x, foot.z));
            r.SetPropertyBlock(props);
            var b = r.localBounds;
            b.Expand(1.6f / Mathf.Max(.01f, Mathf.Min(Mathf.Abs(r.transform.lossyScale.x), Mathf.Abs(r.transform.lossyScale.z))));
            r.localBounds = b;
        }
    }

    void OnEnable() { Camera.onPreCull += Before; Camera.onPostRender += After; }
    void OnDisable() { Camera.onPreCull -= Before; Camera.onPostRender -= After; Restore(); }
    void OnDestroy() { StopStreaming(); }
    void After(Camera cam) { if (cam == modified) Restore(); }
    void Restore()
    {
        if (ReferenceEquals(modified, null)) return;
        if (swampAmbience) swampAmbience.RestoreLighting();
        RenderSettings.fog = prevFog;
        RenderSettings.fogMode = prevMode;
        RenderSettings.fogColor = prevColour;
        RenderSettings.fogStartDistance = prevStart;
        RenderSettings.fogEndDistance = prevEnd;
        if (appliedBiomeSky && modified)
        {
            modified.backgroundColor = savedBackground;
            modified.clearFlags = savedClearFlags;
        }
        appliedBiomeSky = false;
        modified = null;
    }
    void Before(Camera cam)
    {
        float desertBlend = desertAmbience && desertAmbience.isActiveAndEnabled
            ? desertAmbience.DesertBlend : 0f;
        float swampBlend = swampAmbience && swampAmbience.isActiveAndEnabled
            ? swampAmbience.SwampBlend : 0f;
        float weatherBlend = Mathf.Max(snowBlend, desertBlend);
        float totalBlend = Mathf.Max(swampBlend, Mathf.Max(blend, weatherBlend));

        if (!running ||
            !cam ||
            cam != main ||
            (!settings.distanceFog && swampBlend < .001f) ||
            totalBlend < 0.001f ||
            modified ||
            SceneManager.GetActiveScene() != gameObject.scene)
        {
            return;
        }

        prevFog = RenderSettings.fog;
        prevMode = RenderSettings.fogMode;

        if (prevFog && prevMode != FogMode.Linear && swampBlend < .001f)
            return;

        prevStart = RenderSettings.fogStartDistance;
        prevEnd = RenderSettings.fogEndDistance;
        prevColour = RenderSettings.fogColor;

        modified = cam;

        float limit = prevEnd > 0f
            ? Mathf.Min(prevEnd, cam.farClipPlane)
            : cam.farClipPlane;

        float desertShare = desertBlend / Mathf.Max(0.00001f, snowBlend + desertBlend);
        float desiredEnd = Mathf.Lerp(
            settings.hazeEnd,
            Mathf.Lerp(350f, settings.desertFogEnd, desertShare),
            weatherBlend
        );

        float desiredStart = Mathf.Lerp(
            settings.hazeStart,
            Mathf.Lerp(65f, settings.desertFogStart, desertShare),
            weatherBlend
        );

        float marshMix = swampBlend / Mathf.Max(.001f, totalBlend);
        if (swampBlend > 0f)
            swampAmbience.BlendFog(ref desiredStart, ref desiredEnd, marshMix);
        float end = Mathf.Min(limit, desiredEnd);

        float fromEnd = prevFog
            ? limit
            : cam.farClipPlane;

        float fromStart = prevFog
            ? Mathf.Min(prevStart, limit * 0.95f)
            : cam.farClipPlane * 0.98f;

        float start = Mathf.Min(
            desiredStart,
            end * 0.55f
        );

        if (prevFog)
            start = Mathf.Min(start, fromStart);

        Color sky = cam.clearFlags == CameraClearFlags.SolidColor
            ? cam.backgroundColor
            : RenderSettings.ambientSkyColor;

        Color plainsHaze = Color.Lerp(
            sky,
            Color.white,
            Mathf.Clamp01(sky.maxColorComponent) * 0.22f
        );

        float daylight = Mathf.Clamp01(
            sky.maxColorComponent
        );

        Color snowHaze = Color.Lerp(
            new Color(0.055f, 0.085f, 0.15f),
            new Color(0.72f, 0.82f, 0.92f),
            daylight
        );

        Color desertHaze = Color.Lerp(
            settings.desertNightHaze,
            settings.desertDayHaze,
            daylight
        );

        Color weatherHaze = Color.Lerp(snowHaze, desertHaze, desertShare);
        Color haze = Color.Lerp(plainsHaze, weatherHaze, weatherBlend);

        Color marshHaze = swampBlend > 0f ? swampAmbience.BeginLighting(daylight) : haze;
        haze = Color.Lerp(haze, marshHaze, marshMix);

        RenderSettings.fogColor = prevFog
            ? Color.Lerp(prevColour, haze, totalBlend)
            : haze;

        if ((desertBlend > 0.001f || swampBlend > 0.001f) &&
            (cam.clearFlags == CameraClearFlags.SolidColor || cam.clearFlags == CameraClearFlags.Skybox))
        {
            savedBackground = cam.backgroundColor;
            savedClearFlags = cam.clearFlags;
            appliedBiomeSky = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            Color tint = Color.Lerp(sky, desertHaze, desertBlend);
            tint = Color.Lerp(tint, marshHaze, swampBlend);
            tint.a = savedBackground.a;
            cam.backgroundColor = tint;
        }

        RenderSettings.fogMode = FogMode.Linear;

        RenderSettings.fogStartDistance = Mathf.Lerp(
            fromStart,
            start,
            totalBlend
        );

        RenderSettings.fogEndDistance = Mathf.Lerp(
            fromEnd,
            end,
            totalBlend
        );

        RenderSettings.fog = true;
    }

    private void UpdateWindStreaks()
    {
        if (!settings.enableWindStreaks ||
            settings.windStreakPrefab == null ||
            main == null ||
            blend < 0.75f ||
            settings.wind <= 0.01f)
        {
            return;
        }

        if (Time.time < nextWindStreak)
            return;

        if (activeWindStreak != null &&
            activeWindStreak.IsAlive(true))
            return;

        float minInterval = settings.minimumWindInterval;

        float maxInterval = Mathf.Max(
            minInterval,
            settings.maximumWindInterval
        );

        nextWindStreak = Time.time +
            Random.Range(minInterval, maxInterval);

        Vector3 forward = Vector3.ProjectOnPlane(
            main.transform.forward,
            Vector3.up
        ).normalized;

        if (forward.sqrMagnitude < 0.01f)
            return;

        Vector3 position =
            main.transform.position
            + forward * Random.Range(
                8f,
                Mathf.Max(8f, settings.windSpawnDistance)
            )
            + main.transform.right * Random.Range(-7f, 7f);

        position -= windDirection * 5f;

        foreach (Terrain terrain in tiles)
        {
            if (terrain == null)
                continue;

            Vector3 origin = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;

            if (position.x < origin.x ||
                position.x >= origin.x + size.x ||
                position.z < origin.z ||
                position.z >= origin.z + size.z)
                continue;

            position.y = terrain.SampleHeight(position)
                         + origin.y
                         + Random.Range(0.7f, 2.2f);

            biome.GetBiomeBlend(
                position.x,
                position.z,
                out _,
                out float plains,
                out _,
                out _
            );

            if (plains < 0.85f)
                return;

            if (activeWindStreak == null)
            {
                activeWindStreak = Instantiate(
                    settings.windStreakPrefab,
                    position,
                    Quaternion.LookRotation(windDirection)
                );
            }

            activeWindStreak.transform.SetPositionAndRotation(
                position,
                Quaternion.LookRotation(windDirection)
            );

            activeWindStreak.Play(true);

            break;
        }
    }

    void LateUpdate()
    {
        if (!running || !biome) return;
        main = Camera.main;
        bool visible = main && SceneManager.GetActiveScene() == gameObject.scene;
        if (!visible) { blend = 0; return; }
        var eye = main.transform.position;

        snowBlend = snowAmbience != null ? snowAmbience.SnowBlend : 0f;

        biome.GetBiomeBlend(eye.x, eye.z, out _, out float plains, out _, out _);
        float target = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.18f, .92f, plains));
        blend = Mathf.MoveTowards(blend, target, Time.deltaTime * .65f);
        if (lastWind != settings.wind)
        {
            lastWind = settings.wind;
            foreach (var m in windMaterials.Values) m.SetFloat("_Breeze", lastWind);
        }
        for (int i = tiles.Count - 1; i >= 0; i--) if (!tiles[i]) tiles.RemoveAt(i);

        Stream(new Vector2(eye.x, eye.z));
        UpdateWindStreaks();

        if (contact) contact.SetFloat("_Strength", settings.rootShadow);
        for (int i = roots.Count - 1; i >= 0; i--)
        {
            TreeRoot root = roots[i];
            if (!root.tree || !root.terrain)
            {
                if (root.mesh) Destroy(root.mesh);
                roots.RemoveAt(i);
                continue;
            }
            if (!contact || !root.tree.gameObject.activeInHierarchy || settings.rootShadow <= 0 ||
                (root.position - eye).sqrMagnitude > 10000f ||
                (root.position - root.tree.position).sqrMagnitude > 1f) continue;
            if (!root.mesh) { root.mesh = RootMesh(root); roots[i] = root; }
            Graphics.DrawMesh(root.mesh, Matrix4x4.Translate(root.position), contact, root.tree.gameObject.layer,
                main, 0, null, ShadowCastingMode.Off, false);
        }
    }

    Mesh RootMesh(TreeRoot root)
    {
        const int segments = 12;
        var v = new List<Vector3>(); var c = new List<Color32>(); var ids = new List<int>();
        var tile = root.terrain;
        for (int ring = 0; ring <= 3; ring++)
        {
            for (int i = 0; i < (ring == 0 ? 1 : segments); i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                Vector3 p = root.position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * root.radius * (ring / 3f);
                p.y = tile.SampleHeight(p) + tile.transform.position.y + .035f;
                int k = v.Count;
                v.Add(p - root.position);
                c.Add(new Color32(0, 0, 0, (byte)(ring == 0 ? 255 : ring == 1 ? 182 : ring == 2 ? 61 : 0)));
                if (ring == 0) continue;
                int next = i == segments - 1 ? k + 1 - segments : k + 1;
                int inner = ring == 1 ? 0 : k - segments;
                ids.Add(inner); ids.Add(k); ids.Add(next);
                if (ring > 1) { ids.Add(inner); ids.Add(next); ids.Add(next - segments); }
            }
        }
        var mesh = new Mesh { name = "Plains root shade" };
        mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(ids, 0); mesh.UploadMeshData(true);
        return mesh;
    }

    void Stream(Vector2 eye)
    {
        if (builtGrass != settings.grassDensity || builtFlowers != settings.flowerDensity)
        {
            foreach (var patchToRelease in patches.Values) Release(patchToRelease);
            patches.Clear();
            builtGrass = settings.grassDensity;
            builtFlowers = settings.flowerDensity;
            nextCheck = 0;
        }
        if (Time.unscaledTime < nextCheck && (eye - lastEye).sqrMagnitude < 4f) return;
        lastEye = eye;
        float draw = settings.detailDistance;
        expired.Clear();
        foreach (var pair in patches)
        {
            var mid = biome.WorldCentre + new Vector2((pair.Key.x + .5f) * Cell, (pair.Key.y + .5f) * Cell);
            if (!pair.Value.tile || (mid - eye).sqrMagnitude > (draw + 44f) * (draw + 44f)) expired.Add(pair.Key);
        }
        foreach (var k in expired) { Release(patches[k]); patches.Remove(k); }
        float range = draw + 19f;
        int cx, cz;
        int r = Mathf.CeilToInt(range / Cell);
        Vector2 zero = biome.WorldCentre;
        cx = Mathf.FloorToInt((eye.x - zero.x) / Cell);
        cz = Mathf.FloorToInt((eye.y - zero.y) / Cell);
        for (int pass = 0; pass < 2; pass++)
        {
            float best = range * range;
            Vector2Int chosen = default;
            Terrain terrain = null;
            for (int x = cx - r; x <= cx + r; x++)
                for (int z = cz - r; z <= cz + r; z++)
                {
                    var key = new Vector2Int(x, z);
                    if (patches.ContainsKey(key)) continue;
                    var mid = zero + new Vector2((x + .5f) * Cell, (z + .5f) * Cell);
                    float sq = (mid - eye).sqrMagnitude;
                    if (sq >= best) continue;
                    foreach (var t in tiles)
                    {
                        var o = t.transform.position;
                        var size = t.terrainData.size;
                        if (mid.x < o.x || mid.x >= o.x + size.x || mid.y < o.z || mid.y >= o.z + size.z) continue;
                        best = sq; chosen = key; terrain = t; break;
                    }
                }
            if (!terrain) { nextCheck = Time.unscaledTime + .18f; break; }

            Vector2 origin = zero + new Vector2(chosen.x * Cell, chosen.y * Cell);

            GameObject vegetation = PlainsMeadow.Build(
                terrain,
                origin,
                Cell,
                biome,
                settings,
                allowed,
                chosen
            );

            Patch patch = new Patch
            {
                tile = terrain,
                obj = vegetation
            };

            patches.Add(chosen, patch);
        }
    }
    void Release(Patch patch)
    {
        if (patch.obj != null)
            Destroy(patch.obj);
    }

    public void StopStreaming()
    {
        if (activeWindStreak != null)
        {
            Destroy(activeWindStreak.gameObject);
            activeWindStreak = null;
        }

        Restore();

        running = false;
        blend = 0f;
        lastWind = -1f;
        nextCheck = 0f;

        foreach (var patch in patches.Values)
        {
            Release(patch);
        }

        patches.Clear();
        tiles.Clear();
        expired.Clear();

        foreach (var root in roots)
        {
            if (root.mesh != null)
                Destroy(root.mesh);
        }

        roots.Clear();

        foreach (var material in windMaterials.Values)
        {
            if (material != null)
                Destroy(material);
        }

        windMaterials.Clear();

        if (contact != null)
            Destroy(contact);

        contact = null;
    }
}
