using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ProceduralEnvironmentSpawner : MonoBehaviour
{
    [Header("Plains visuals")]
    public PlainsAmbience.Settings plainsVisuals = new PlainsAmbience.Settings();
    private PlainsAmbience ambience;

    [Header("References")]
    [SerializeField] private ProceduralBiomeGenerator biomeGenerator;
    [SerializeField] private GameObject[] plainsTreePrefabs;

    [Header("Chunk Settings")]
    [SerializeField] private float chunkSize = 250f;

    private Dictionary<Vector2Int, Transform> vegetationChunks = new Dictionary<Vector2Int, Transform>();
    private Transform chunkContainer;
    private Transform streamedTreeParent;
    private Transform streamedDetailParent;
    private GameObject hiddenVegetation;
    private bool streaming;
    private int detailSeed;
    private float tileBudgetMultiplier;
    private ProceduralTerrainStreamer terrainStreamer;

    [Header("Chunk Rendering")]
    [SerializeField] private Transform player;
    [SerializeField] private float chunkRenderDistance = 1200f;
    [SerializeField] private float chunkUpdateInterval = 0.5f;
    private List<Vector2> plainsTreePositions = new List<Vector2>();

    [Header("Plains Environment Prefabs")]
    [SerializeField] private GameObject[] rockPrefabs;

    [Header("Environment Object Counts")]
    [SerializeField] private int rockCount = 1800;

    [Header("Plains Trees")]
    [SerializeField] private float maximumSlope = 8f;
    [SerializeField] private float kingdomExclusionRadius = 40f;

    [Header("Forest Generation")]
    [SerializeField] private float forestNoiseScale = 0.0012f;
    [SerializeField] private float forestThreshold = 0.54f;
    [SerializeField] private float forestSpacing = 15f;
    [SerializeField] private float scatteredTreeSpacing = 35f;
    [Tooltip("Chance of a small grove in a meadow. Zero disables them.")]
    [SerializeField, Range(0f, 1f)] private float meadowGroveChance = .24f;

    [Header("Small Woodlands")]
    [SerializeField] private float woodlandNoiseScale = 0.004f;
    [SerializeField] private float woodlandThreshold = 0.65f;
    [SerializeField] private float woodlandDensity = 0.6f;

    [Header("Snow Environment Prefabs")]
    [SerializeField] private GameObject[] snowTreePrefabs;
    [SerializeField] private GameObject[] snowRockPrefabs;

    [Header("Snow Grass Assets")]

    public GameObject[] snowGrassPrefabs = new GameObject[4];

    [Range(0f, 1f)]
    public float snowGrassDensity = 0.15f;

    public float snowGrassHeight = 0.4f;

    public float snowGrassMinScale = 0.7f;
    public float snowGrassMaxScale = 1.3f;

    public float snowGrassGroundOffset = 0.01f;

    public Vector3[] snowGrassRotations = new Vector3[4];

    public float[] snowGrassScaleMultipliers =
    {
    1f, 1f, 1f, 1f
};

    [Header("Snow Generation")]
    [SerializeField] private int snowRockCount = 250;
    [SerializeField] private float snowMaximumSlope = 28f;
    [SerializeField] private float snowTreeLineHeight = 550f;
    [SerializeField] private float snowForestNoiseScale = 0.0016f;
    [SerializeField] private float snowForestThreshold = 0.45f;
    [SerializeField] private float snowTreeSpacing = 16f;
    [SerializeField] private float snowRockSpacing = 9f;
    private List<Vector2> snowTreePositions = new List<Vector2>();

    [Range(0.5f, 4f)]
    [SerializeField] private float snowRockSizeMultiplier = 2f;

    [Header("Snow Forest Distribution")]

    [Range(0, 150)]
    [SerializeField] private int snowMaxTreesPerChunk = 64;

    [Range(0f, 1f)]
    [SerializeField] private float snowClearingStrength = 0.85f;

    [SerializeField] private float snowClearingScale = 0.0025f;

    [Header("Snow Tree Appearance")]

    [SerializeField] private float snowTreeMinHeight = 9f;
    [SerializeField] private float snowTreeMaxHeight = 16f;

    [Range(0f, 1f)]
    [SerializeField] private float lowlandSnowTreeChance = 0.35f;

    [Range(0f, 1f)]
    [SerializeField] private float highlandSnowTreeChance = 0.95f;

    [SerializeField] private float snowTreeSink = 0.2f;



    [Header("Snow Forest Patches")]

    [SerializeField] private float snowPatchScale = 0.009f;

    [Range(0f, 1f)]
    [SerializeField] private float snowPatchThreshold = 0.46f;

    [Header("Desert Environment Prefabs")]
    [SerializeField] private GameObject[] cactusPrefabs;
    [SerializeField] private GameObject[] desertRockPrefabs;

    [SerializeField] private GameObject[] desertGrassPrefabs = new GameObject[2];

    [Header("Desert Generation")]
    [SerializeField, Range(0.25f, 4f)] private float desertRockDensity = 2.1f;
    [SerializeField, Range(0.25f, 3f)] private float desertPlantDensity = 1.45f;
    [SerializeField, Range(0, 100)] private int desertGrassPerCell = 44;
    [SerializeField, Min(10f)] private float desertGrassDistance = 200f;
    [Tooltip("Cacti per 2500 x 2500 metres before patch variation")]
    [SerializeField] private int cactusCount = 700;
    [Tooltip("Rocks per 2500 x 2500 metres including fragments")]
    [SerializeField] private int desertRockCount = 1200;

    [SerializeField] private float desertMaximumSlope = 30f;
    [SerializeField] private float desertNoiseScale = 0.002f;

    [SerializeField] private float cactusSpacing = 4f;
    [Tooltip("Minimum spacing between main outcrops in metres")]
    [SerializeField] private float desertRockSpacing = 28f;

    [Header("Swamp vegetation")]
    [SerializeField] private GameObject[] swampTreePrefabs;
    [SerializeField] private GameObject[] swampDeadTreePrefabs = new GameObject[2];
    [SerializeField] private GameObject[] swampLogPrefabs = new GameObject[2];
    [SerializeField] private GameObject[] swampGrassPrefabs = new GameObject[3];
    [SerializeField] private GameObject[] swampReedPrefabs;
    [SerializeField, Range(.8f, 1.6f)] private float swampLivingSize = 1.15f;
    [SerializeField, Range(.8f, 1.6f)] private float swampDeadSize = 1.1f;
    [SerializeField, Range(0, 160)] private int swampTreeBudget = 72;
    [SerializeField, Range(0, 40)] private int swampLogBudget = 9;
    [SerializeField, Range(0, 80)] private int swampGrassPatches = 28;
    [SerializeField, Range(0, 60)] private int swampReedPatches = 16;
    [SerializeField, Range(0f, 1f)] private float swampDeadFraction = 0.18f;
    [SerializeField, Min(1f)] private float swampTrunkSpacing = 9f;
    [SerializeField, Min(30f)] private float swampDetailDistance = 150f;

    private float GetPlayableAreaMultiplier()
    {
        Terrain terrain = biomeGenerator != null ? biomeGenerator.plainsTerrain : null;
        if (terrain == null || terrain.terrainData == null)
        {
            return 1f;
        }

        Vector3 size = terrain.terrainData.size;
        return Mathf.Max(0.1f, size.x * size.z / (2500f * 2500f));
    }

    private void Start()
    {
        if (streaming)
        {
            return;
        }

        if (biomeGenerator != null)
        {
            terrainStreamer = biomeGenerator.GetComponent<ProceduralTerrainStreamer>();
        }

        chunkContainer = transform.Find("GeneratedVegetation/Chunks");

        if (chunkContainer == null || player == null)
        {
            return;
        }

        vegetationChunks.Clear();

        foreach (Transform chunk in chunkContainer)
        {
            string[] parts = chunk.name.Split('_');

            if (parts.Length != 3)
            {
                continue;
            }

            if (int.TryParse(parts[1], out int x) && int.TryParse(parts[2], out int z))
            {
                vegetationChunks[new Vector2Int(x, z)] = chunk;
            }
        }

        UpdateChunkVisibility();
        InvokeRepeating(nameof(UpdateChunkVisibility), chunkUpdateInterval, chunkUpdateInterval);
    }

    // Keep the snow-specific item when the furnace items have been merged.
    private static readonly ItemType SnowRockDrop = ResolveSnowRockDrop();

    private static ItemType ResolveSnowRockDrop()
    {
        return System.Enum.TryParse<ItemType>("IceStone", out var iceStone)
            ? iceStone : ItemType.PlainsStone;
    }

    private void AttachGathering(GameObject obj, ItemType drop)
    {
        if (!Application.isPlaying || !obj) return;
        Vector3 pos = obj.transform.position;
        if (streaming && runtimeRadius > 0f &&
            (new Vector2(pos.x, pos.z) - biomeGenerator.WorldCentre).sqrMagnitude > runtimeRadius * runtimeRadius)
            return;

        // Already-configured prefabs must not receive two harvesting systems.
        if (obj.GetComponent("GatherableResource") || obj.GetComponent("RockDeposit")) return;
        GatherableResource.Attach(obj, drop);
    }

    // The scatterer creates the rocks itself. Record each parent's initial
    // child count so only the roots added by this call become mineable.
    private void SpawnPlainsRocks(Terrain[] terrains, Vector2 centre, System.Random rng,
        int budget, bool sceneryOnly)
    {
        if (!Application.isPlaying || sceneryOnly)
        {
            PlainsRockScatter.Spawn(terrains, centre, rng, rockPrefabs, budget, biomeGenerator,
                plainsTreePositions, kingdomExclusionRadius, GetVegetationParent);
            return;
        }

        var starts = new Dictionary<Transform, int>();
        Transform ParentForRock(float x, float z, bool isTree)
        {
            Transform parent = GetVegetationParent(x, z, isTree);
            if (!isTree && parent && !starts.ContainsKey(parent))
                starts.Add(parent, parent.childCount);
            return parent;
        }

        PlainsRockScatter.Spawn(terrains, centre, rng, rockPrefabs, budget, biomeGenerator,
            plainsTreePositions, kingdomExclusionRadius, ParentForRock);
        foreach (var pair in starts)
        {
            int end = pair.Key.childCount;
            for (int i = pair.Value; i < end; i++)
                AttachGathering(pair.Key.GetChild(i).gameObject, ItemType.PlainsStone);
        }
    }

    private void SpawnPlainsTrees(Terrain[] terrains, Vector2 worldCentre, System.Random random,
        float minX, float maxX, float minZ, float maxZ, bool sceneryOnly = false)
    {
        plainsTreePositions.Clear();

        if (plainsTreePrefabs == null || plainsTreePrefabs.Length == 0)
        {
            return;
        }

        float size = Mathf.Max(1f, chunkSize);
        int firstX = Mathf.FloorToInt(minX / size);
        int lastX = Mathf.CeilToInt(maxX / size);
        int firstZ = Mathf.FloorToInt(minZ / size);
        int lastZ = Mathf.CeilToInt(maxZ / size);

        for (int chunkX = firstX; chunkX < lastX; chunkX++)
        {
            for (int chunkZ = firstZ; chunkZ < lastZ; chunkZ++)
            {
                float left = Mathf.Max(minX, chunkX * size);
                float right = Mathf.Min(maxX, (chunkX + 1) * size);
                float bottom = Mathf.Max(minZ, chunkZ * size);
                float top = Mathf.Min(maxZ, (chunkZ + 1) * size);

                float centreX = (left + right) * 0.5f;
                float centreZ = (bottom + top) * 0.5f;
                float areaFraction = (right - left) * (top - bottom) / (size * size);

                int budget = GetPlainsChunkTreeBudget(centreX, centreZ);
                int target = Mathf.RoundToInt(budget * areaFraction);
                int groveCount = PlainsGrove(chunkX, chunkZ, out Vector2 grove);
                bool useGrove = target <= 2 && groveCount > 0 && grove.x >= left && grove.x < right
                    && grove.y >= bottom && grove.y < top;
                if (useGrove) target = groveCount;
                int maxAttempts = useGrove ? 40 : target * 100;

                if (Application.isPlaying && terrains.Length == 1)
                {
                    maxAttempts = Mathf.Min(maxAttempts, 300);
                }

                int spawned = 0;

                for (int attempt = 0; attempt < maxAttempts && spawned < target; attempt++)
                {
                    float x = Mathf.Lerp(left, right, (float)random.NextDouble());
                    float z = Mathf.Lerp(bottom, top, (float)random.NextDouble());
                    if (useGrove)
                    {
                        x = Mathf.Lerp(grove.x - 17f, grove.x + 17f, (x - left) / (right - left));
                        z = Mathf.Lerp(grove.y - 17f, grove.y + 17f, (z - bottom) / (top - bottom));
                        if (x < left || x >= right || z < bottom || z >= top) continue;
                    }
                    Vector2 point = new Vector2(x, z);
                    if (Vector2.Distance(point, worldCentre) < kingdomExclusionRadius) continue;

                    biomeGenerator.GetBiomeBlend(x, z, out _, out float plains, out _, out _);

                    if (plains < 0.85f || biomeGenerator.IsInsidePlainsBossArena(x, z))
                    {
                        continue;
                    }

                    if (!useGrove && random.NextDouble() >= GetDistantPlainsTreeChance(x, z))
                    {
                        continue;
                    }

                    float spacing = useGrove ? 13f : GetDistantPlainsTreeSpacing(x, z);
                    bool tooClose = false;

                    foreach (Vector2 existing in plainsTreePositions)
                    {
                        if ((existing - point).sqrMagnitude < spacing * spacing)
                        {
                            tooClose = true;
                            break;
                        }
                    }

                    if (tooClose)
                    {
                        continue;
                    }

                    Terrain terrain = GetTerrainAtPosition(terrains, x, z);

                    if (terrain == null)
                    {
                        continue;
                    }

                    Vector3 origin = terrain.transform.position;
                    Vector3 terrainSize = terrain.terrainData.size;
                    float u = Mathf.Clamp01((x - origin.x) / terrainSize.x);
                    float v = Mathf.Clamp01((z - origin.z) / terrainSize.z);

                    if (terrain.terrainData.GetSteepness(u, v) > maximumSlope)
                    {
                        continue;
                    }

                    GameObject prefab = plainsTreePrefabs[random.Next(plainsTreePrefabs.Length)];

                    if (prefab == null)
                    {
                        continue;
                    }

                    Vector3 position = new Vector3(x, 0f, z);
                    position.y = terrain.SampleHeight(position) + origin.y;

                    float angle = (float)random.NextDouble() * 360f;
                    GameObject tree = Instantiate(
                        prefab,
                        position,
                        Quaternion.Euler(0f, angle, 0f),
                        GetVegetationParent(x, z, true)
                    );

                    float scale = Mathf.Lerp(4f, 8f, (float)random.NextDouble()) * PlainsTreeSize(x, z);
                    float height = Mathf.Lerp(1.1f, 1.65f, (float)random.NextDouble());

                    tree.transform.localScale = Vector3.Scale(
                        tree.transform.localScale,
                        new Vector3(scale, scale * height, scale)
                    );

                    if (!sceneryOnly) AttachGathering(tree, ItemType.Wood);
                    if (streamedTreeParent && ambience)
                        ambience.RegisterTree(tree, terrain, position);
                    plainsTreePositions.Add(point);
                    spawned++;
                }
            }
        }
    }

    [ContextMenu("Generate Vegetation")]
    public void GenerateVegetation()
    {
        if (Application.isPlaying && streaming)
        {
            return;
        }

        if (biomeGenerator == null)
        {
            return;
        }

        Terrain[] terrains = { biomeGenerator.snowTerrain, biomeGenerator.plainsTerrain, biomeGenerator.desertTerrain, biomeGenerator.swampTerrain };

        float minX = float.PositiveInfinity;
        float minZ = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxZ = float.NegativeInfinity;

        foreach (Terrain terrain in terrains)
        {
            if (terrain == null || terrain.terrainData == null)
            {
                return;
            }

            Vector3 position = terrain.transform.position;
            Vector3 terrainSize = terrain.terrainData.size;

            minX = Mathf.Min(minX, position.x);
            minZ = Mathf.Min(minZ, position.z);
            maxX = Mathf.Max(maxX, position.x + terrainSize.x);
            maxZ = Mathf.Max(maxZ, position.z + terrainSize.z);
        }

        Vector2 worldCentre = new Vector2((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f);
        System.Random random = new System.Random(biomeGenerator.seed + 8421);

        Transform previous = transform.Find("GeneratedVegetation");

        if (previous != null)
        {
            if (Application.isPlaying)
            {
                Destroy(previous.gameObject);
            }
            else
            {
                DestroyImmediate(previous.gameObject);
            }
        }

        GameObject container = new GameObject("GeneratedVegetation");
        container.transform.SetParent(transform, false);

        vegetationChunks.Clear();

        GameObject chunks = new GameObject("Chunks");
        chunks.transform.SetParent(container.transform, false);
        chunkContainer = chunks.transform;

        SpawnPlainsTrees(terrains, worldCentre, random, minX, maxX, minZ, maxZ);

        SpawnPlainsRocks(terrains, worldCentre, random,
            Mathf.RoundToInt(rockCount * GetPlayableAreaMultiplier()), false);

        GameObject preview = new GameObject("SnowPreview");
        preview.transform.SetParent(container.transform, false);
        if (!Application.isPlaying && biomeGenerator.TryGetComponent(out ProceduralTerrainStreamer loader) && loader.enabled)
            preview.tag = "EditorOnly";
        foreach (Terrain ground in terrains)
            SpawnSnowPreview(ground, preview.transform);
        GameObject desertPreview = new GameObject("DesertPreview");
        desertPreview.transform.SetParent(container.transform, false);
        desertPreview.tag = preview.tag;
        foreach (Terrain ground in terrains)
            PlaceDesertTerrain(ground, desertPreview.transform, false);

        var marsh = new GameObject("SwampPreview");
        marsh.transform.SetParent(container.transform, false);
        marsh.tag = preview.tag;
        foreach (Terrain tile in terrains)
            PlaceSwampTerrain(tile, marsh.transform, marsh.transform, false);

        UpdateChunkVisibility();
    }

    private int TileSeed(Vector2Int key)
    {
        return unchecked(biomeGenerator.seed + key.x * 73856093 + key.y * 19349663 + 8421);
    }

    public void SpawnSnowPreview(Terrain tile, Transform parent)
    {
        Vector2 centre = biomeGenerator.WorldCentre;
        Vector3 o = tile.transform.position;
        Vector3 size = tile.terrainData.size;
        int x0 = Mathf.RoundToInt((o.x - centre.x) / 250f);
        int z0 = Mathf.RoundToInt((o.z - centre.y) / 250f);
        int nx = Mathf.RoundToInt(size.x / 250f);
        int nz = Mathf.RoundToInt(size.z / 250f);
        Terrain[] ground = { tile };
        try
        {
            streamedTreeParent = parent;
            streamedDetailParent = parent;
            for (int z = z0; z < z0 + nz; z++)
                for (int x = x0; x < x0 + nx; x++)
                {
                    Vector2Int key = new Vector2Int(x, z);
                    Rect cell = new Rect(centre.x + 250f * x, centre.y + 250f * z, 250f, 250f);
                    detailSeed = TileSeed(key);
                    tileBudgetMultiplier = 0.01f;
                    SpawnSnowTreesByChunk(ground, centre, key, streaming);
                    SpawnSnowRockClusters(ground, centre, cell, streaming);
                }
        }
        finally
        {
            detailSeed = 0;
            tileBudgetMultiplier = 1f;
            streamedTreeParent = null;
            streamedDetailParent = null;
        }
    }


    public PlainsAmbience.Settings GetSnowGrassSettings(
    PlainsAmbience.Settings original)
    {
        return new PlainsAmbience.Settings
        {
            grassPrefabs = snowGrassPrefabs,
            grassDensity = snowGrassDensity,
            grassHeight = snowGrassHeight,
            grassMinScale = snowGrassMinScale,
            grassMaxScale = snowGrassMaxScale,
            grassGroundOffset = snowGrassGroundOffset,
            grassRotations = snowGrassRotations,
            grassScaleMultipliers = snowGrassScaleMultipliers,
            flowerDensity = 0f,
            detailDistance = original.detailDistance,
            vegetationWindDistance =
                original.vegetationWindDistance,
            vegetationFadeStart =
                original.vegetationFadeStart
        };
    }

    private void SpawnSnowRockClusters(
        Terrain[] terrains,
        Vector2 worldCentre, Rect? previewCell = null, bool sceneryOnly = false)
    {
        if (snowRockPrefabs == null ||
            snowRockPrefabs.Length == 0 ||
            snowRockCount <= 0)
        {
            return;
        }

        System.Random random = DetailRandom(9427);

        int budget = DetailBudget(snowRockCount, 307);

        List<Vector2> placedRocks = new List<Vector2>();
        List<float> placedRadii = new List<float>();

        float Range(float min, float max)
        {
            return Mathf.Lerp(
                min,
                max,
                (float)random.NextDouble()
            );
        }

        int spawned = 0;
        int attempts = 0;
        int maxAttempts = budget * 12;

        while (spawned < budget && attempts < maxAttempts)
        {
            attempts++;

            Terrain terrain = terrains[
                random.Next(terrains.Length)
            ];

            if (terrain == null || terrain.terrainData == null)
                continue;

            Vector3 origin = terrain.transform.position;
            TerrainData data = terrain.terrainData;
            Vector3 size = data.size;

            Vector2 centre;

            bool nearTree =
                snowTreePositions.Count > 0 &&
                random.NextDouble() < 0.4;

            if (nearTree)
            {
                Vector2 tree = snowTreePositions[
                    random.Next(snowTreePositions.Count)
                ];

                float angle = Range(0f, Mathf.PI * 2f);
                float distance = Range(5f, 14f);

                centre = tree + new Vector2(
                    Mathf.Cos(angle),
                    Mathf.Sin(angle)
                ) * distance;

                terrain = GetTerrainAtPosition(
                    terrains,
                    centre.x,
                    centre.y
                );

                if (terrain == null)
                    continue;

                origin = terrain.transform.position;
                data = terrain.terrainData;
                size = data.size;
            }
            else
            {
                Rect area = previewCell ?? new Rect(origin.x, origin.z, size.x, size.z);
                centre = new Vector2(area.xMin + Range(0f, area.width),
                    area.yMin + Range(0f, area.height));
            }

            if (previewCell.HasValue && !previewCell.Value.Contains(centre)) continue;
            if (biomeGenerator.GetSnowBiomeWeight(
                centre.x,
                centre.y) < 0.85f)
            {
                continue;
            }

            float centreU =
                (centre.x - origin.x) / size.x;

            float centreV =
                (centre.y - origin.z) / size.z;

            float centreSlope =
                data.GetSteepness(centreU, centreV);

            float elevation =
                data.GetInterpolatedHeight(centreU, centreV);

            float rockNoise = Mathf.PerlinNoise(
                centre.x * 0.005f
                    + biomeGenerator.seed * 0.137f + 351f,

                centre.y * 0.005f
                    + biomeGenerator.seed * 0.217f + 817f
            );

            float mountain = Mathf.Max(
                Mathf.InverseLerp(8f, 32f, centreSlope),
                Mathf.InverseLerp(80f, 300f, elevation)
            );

            float outcrop = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.InverseLerp(0.45f, 0.7f, rockNoise)
            );

            float chance = Mathf.Clamp01(
                0.04f
                + mountain * 0.75f
                + outcrop * 0.35f
                + (nearTree ? 0.3f : 0f)
            );

            if (random.NextDouble() > chance)
                continue;

            bool mountainGroup = mountain > 0.35f;

            int groupSize;

            if (mountainGroup)
                groupSize = random.Next(3, 7);
            else if (nearTree)
                groupSize = random.Next(1, 4);
            else
                groupSize = random.Next(1, 3);

            float groupRadius = mountainGroup
                ? Range(7f, 16f)
                : Range(4f, 9f);

            for (int i = 0;
                 i < groupSize && spawned < budget;
                 i++)
            {
                Vector2 point = centre;

                if (i > 0)
                {
                    float angle = Range(0f, Mathf.PI * 2f);
                    float distance = Range(3f, groupRadius);

                    point += new Vector2(
                        Mathf.Cos(angle),
                        Mathf.Sin(angle)
                    ) * distance;
                }

                if ((point - worldCentre).sqrMagnitude <
                    kingdomExclusionRadius * kingdomExclusionRadius)
                {
                    continue;
                }

                if (biomeGenerator.GetSnowBiomeWeight(
                    point.x,
                    point.y) < 0.85f)
                {
                    continue;
                }

                if (biomeGenerator.IsInsidePlainsBossArena(
                    point.x,
                    point.y))
                {
                    continue;
                }

                float u = (point.x - origin.x) / size.x;
                float v = (point.y - origin.z) / size.z;

                if ((previewCell.HasValue && !previewCell.Value.Contains(point)) ||
                    u < 0f || u > 1f || v < 0f || v > 1f)
                {
                    continue;
                }

                float slope = data.GetSteepness(u, v);

                if (slope > 48f)
                    continue;

                float targetWidth;

                if (i == 0)
                {
                    targetWidth = mountainGroup
                        ? Range(5f, 10f)
                        : nearTree
                            ? Range(2f, 4.5f)
                            : Range(2.5f, 6f);
                }
                else
                {
                    targetWidth = mountainGroup
                        ? Range(1.5f, 4.5f)
                        : Range(0.8f, 2.5f);
                }

                if (biomeGenerator.SnowIceFraction(point.x, point.y, slope,
                    data.GetInterpolatedHeight(u, v)) > 0.35f) continue;
                targetWidth *= snowRockSizeMultiplier;

                float radius = targetWidth * 0.5f;

                Rect boundsXZ = previewCell ?? new Rect(origin.x, origin.z, size.x, size.z);
                if (point.x - boundsXZ.xMin < radius || point.y - boundsXZ.yMin < radius ||
                    boundsXZ.xMax - point.x < radius || boundsXZ.yMax - point.y < radius)
                    continue;

                bool blocked = false;

                foreach (Vector2 tree in snowTreePositions)
                {
                    float clearance = radius + 1.2f;

                    if ((point - tree).sqrMagnitude <
                        clearance * clearance)
                    {
                        blocked = true;
                        break;
                    }
                }

                if (blocked)
                    continue;

                for (int r = 0; r < placedRocks.Count; r++)
                {
                    float spacing = radius + placedRadii[r];

                    if (i == 0)
                        spacing = Mathf.Max(spacing, snowRockSpacing);

                    if ((point - placedRocks[r]).sqrMagnitude <
                        spacing * spacing)
                    {
                        blocked = true;
                        break;
                    }
                }

                if (blocked)
                    continue;

                GameObject prefab = snowRockPrefabs[
                    random.Next(snowRockPrefabs.Length)
                ];

                if (prefab == null)
                    continue;

                float groundY =
                    data.GetInterpolatedHeight(u, v) + origin.y;

                Quaternion rotation =
                    Quaternion.Euler(
                        Range(-7f, 7f),
                        Range(0f, 360f),
                        Range(-7f, 7f)
                    ) * prefab.transform.localRotation;

                GameObject rock = Instantiate(
                    prefab,
                    new Vector3(point.x, groundY, point.y),
                    rotation,
                    GetVegetationParent(point.x, point.y, false)
                );

                MeshRenderer[] renderers =
                    rock.GetComponentsInChildren<MeshRenderer>();

                if (renderers.Length == 0)
                {
                    if (Application.isPlaying)
                        Destroy(rock);
                    else
                        DestroyImmediate(rock);

                    continue;
                }

                Bounds bounds = renderers[0].bounds;

                for (int j = 1; j < renderers.Length; j++)
                    bounds.Encapsulate(renderers[j].bounds);

                float width = Mathf.Max(
                    bounds.size.x,
                    bounds.size.z
                );

                if (width > 0.001f)
                {
                    rock.transform.localScale *=
                        targetWidth / width;
                }

                bounds = renderers[0].bounds;

                for (int j = 1; j < renderers.Length; j++)
                    bounds.Encapsulate(renderers[j].bounds);

                float sink = bounds.size.y * Mathf.Lerp(
                    0.12f,
                    0.35f,
                    Mathf.InverseLerp(0f, 45f, slope)
                );

                rock.transform.position += new Vector3(
                    point.x - bounds.center.x,
                    groundY - bounds.min.y - sink,
                    point.y - bounds.center.z
                );

                if (!sceneryOnly) AttachGathering(rock, SnowRockDrop);
                placedRocks.Add(point);
                placedRadii.Add(radius);

                spawned++;
            }
        }
    }

    private GameObject PickSnowTree(
    System.Random random,
    float elevation)
    {
        if (snowTreePrefabs == null ||
            snowTreePrefabs.Length < 5)
        {
            return null;
        }

        float altitude = Mathf.InverseLerp(
            40f,
            Mathf.Max(41f, snowTreeLineHeight),
            elevation
        );

        float snowChance = Mathf.Lerp(
            lowlandSnowTreeChance,
            highlandSnowTreeChance,
            altitude
        );

        bool snowy = random.NextDouble() < snowChance;

        int index = snowy
            ? random.Next(0, 2)
            : random.Next(2, 5);

        return snowTreePrefabs[index];
    }

    private void FitSnowTree(
    GameObject tree,
    float groundY,
    float targetHeight)
    {
        MeshRenderer[] renderers =
            tree.GetComponentsInChildren<MeshRenderer>();

        if (renderers.Length == 0)
            return;

        Bounds bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        if (bounds.size.y < 0.001f)
            return;

        float multiplier = targetHeight / bounds.size.y;

        tree.transform.localScale *= multiplier;

        bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        float correction =
            groundY - bounds.min.y - snowTreeSink;

        tree.transform.position +=
            Vector3.up * correction;
    }

    private void SpawnSnowTreesByChunk(
    Terrain[] terrains,
    Vector2 worldCentre, Vector2Int? previewKey = null, bool sceneryOnly = false)
    {
        snowTreePositions.Clear();

        if (snowTreePrefabs == null ||
            snowTreePrefabs.Length < 5 ||
            snowMaxTreesPerChunk <= 0)
        {
            return;
        }

        const float cellSize = 250f;

        foreach (Terrain terrain in terrains)
        {
            if (terrain == null || terrain.terrainData == null)
                continue;

            TerrainData data = terrain.terrainData;

            Vector3 origin = terrain.transform.position;
            Vector3 size = data.size;

            int firstX = Mathf.FloorToInt(
                (origin.x - worldCentre.x) / cellSize
            );

            int firstZ = Mathf.FloorToInt(
                (origin.z - worldCentre.y) / cellSize
            );

            int lastX = Mathf.CeilToInt(
                (origin.x + size.x - worldCentre.x) / cellSize
            );

            int lastZ = Mathf.CeilToInt(
                (origin.z + size.z - worldCentre.y) / cellSize
            );

            if (previewKey.HasValue)
            {
                firstX = previewKey.Value.x;
                firstZ = previewKey.Value.y;
                lastX = firstX + 1;
                lastZ = firstZ + 1;
            }

            for (int cx = firstX; cx < lastX; cx++)
            {
                for (int cz = firstZ; cz < lastZ; cz++)
                {
                    float startX = worldCentre.x + cx * cellSize;
                    float startZ = worldCentre.y + cz * cellSize;

                    System.Random random = new System.Random(
                        unchecked(
                            biomeGenerator.seed
                            + cx * 73856093
                            + cz * 19349663
                            + 9427
                        )
                    );

                    List<Vector2> localTrees = new List<Vector2>();

                    float offsetX = (float)random.NextDouble();
                    float offsetZ = (float)random.NextDouble();

                    int broadIndex = 0;

                    for (int i = 0; i < snowMaxTreesPerChunk; i++)
                    {
                        float x;
                        float z;

                        bool companion =
                            i % 3 == 2 &&
                            localTrees.Count > 0;

                        if (companion)
                        {
                            Vector2 anchor = localTrees[
                                random.Next(localTrees.Count)
                            ];

                            float angle =
                                (float)random.NextDouble() * Mathf.PI * 2f;

                            float distance = Mathf.Lerp(
                                snowTreeSpacing,
                                snowTreeSpacing + 8f,
                                (float)random.NextDouble()
                            );

                            x = anchor.x + Mathf.Cos(angle) * distance;
                            z = anchor.y + Mathf.Sin(angle) * distance;
                        }
                        else
                        {
                            float px = Mathf.Repeat(
                                offsetX + broadIndex * 0.754877666f,
                                1f
                            );

                            float pz = Mathf.Repeat(
                                offsetZ + broadIndex * 0.569840296f,
                                1f
                            );

                            broadIndex++;

                            x = startX + px * cellSize;
                            z = startZ + pz * cellSize;
                        }

                        if (x < startX || x >= startX + cellSize ||
                            z < startZ || z >= startZ + cellSize)
                        {
                            continue;
                        }

                        Vector2 candidate = new Vector2(x, z);

                        bool tooClose = false;

                        foreach (Vector2 existing in localTrees)
                        {
                            if ((existing - candidate).sqrMagnitude <
                                snowTreeSpacing * snowTreeSpacing)
                            {
                                tooClose = true;
                                break;
                            }
                        }

                        if (tooClose)
                            continue;

                        int treeSeed = random.Next();

                        if (x < origin.x ||
                            x >= origin.x + size.x ||
                            z < origin.z ||
                            z >= origin.z + size.z)
                        {
                            continue;
                        }

                        Vector2 point = new Vector2(x, z);

                        if ((point - worldCentre).sqrMagnitude <
                            kingdomExclusionRadius * kingdomExclusionRadius)
                        {
                            continue;
                        }

                        if (biomeGenerator.GetSnowBiomeWeight(x, z) < 0.85f)
                            continue;

                        if (biomeGenerator.IsInsidePlainsBossArena(x, z))
                            continue;

                        System.Random treeRandom =
                            new System.Random(treeSeed);

                        float density = GetSnowForestDensity(x, z);

                        if (treeRandom.NextDouble() >= density)
                            continue;

                        float u = (x - origin.x) / size.x;
                        float v = (z - origin.z) / size.z;

                        float slope = data.GetSteepness(u, v);

                        if (slope > snowMaximumSlope)
                            continue;

                        float elevation =
                            data.GetInterpolatedHeight(u, v);

                        if (biomeGenerator.SnowIceFraction(x, z, slope, elevation) > 0.2f) continue;
                        if (elevation >= snowTreeLineHeight)
                            continue;

                        float altitude = Mathf.InverseLerp(
                            snowTreeLineHeight * 0.55f,
                            snowTreeLineHeight,
                            elevation
                        );

                        float altitudeDensity =
                            1f - Mathf.SmoothStep(0f, 1f, altitude);

                        if (treeRandom.NextDouble() >= altitudeDensity)
                            continue;

                        GameObject prefab = PickSnowTree(
                            treeRandom,
                            elevation
                        );

                        if (prefab == null)
                            continue;

                        float y = origin.y + elevation;

                        Quaternion rotation =
                            Quaternion.Euler(
                                0f,
                                (float)treeRandom.NextDouble() * 360f,
                                0f
                            ) * prefab.transform.localRotation;

                        GameObject instance = Instantiate(
                            prefab,
                            new Vector3(x, y, z),
                            rotation,
                            GetVegetationParent(x, z, true)
                        );

                        float targetHeight = Mathf.Lerp(
                            snowTreeMinHeight,
                            snowTreeMaxHeight,
                            (float)treeRandom.NextDouble()
                        );

                        if (treeRandom.NextDouble() < 0.08)
                        {
                            targetHeight *= 1.2f;
                        }

                        targetHeight *= Mathf.Lerp(
                            1f,
                            0.7f,
                            altitude
                        );

                        FitSnowTree(
                            instance,
                            y,
                            targetHeight
                        );

                        if (!sceneryOnly) AttachGathering(instance, ItemType.Wood);
                        snowTreePositions.Add(point);
                        localTrees.Add(point);
                    }
                }
            }
        }
    }

    private float GetSnowForestDensity(float x, float z)
    {
        int seed = biomeGenerator.seed;

        float largeForest = Mathf.PerlinNoise(
            x * snowForestNoiseScale + seed * 0.131f + 241f,
            z * snowForestNoiseScale + seed * 0.217f + 617f
        );

        float smallForest = Mathf.PerlinNoise(
            x * snowPatchScale + seed * 0.137f + 473f,
            z * snowPatchScale + seed * 0.217f + 839f
        );

        float clearingNoise = Mathf.PerlinNoise(
            x * snowClearingScale + seed * 0.147f + 583f,
            z * snowClearingScale + seed * 0.193f + 827f
        );

        float mainForest = Mathf.SmoothStep(
            0f,
            1f,
            Mathf.InverseLerp(
                snowForestThreshold - 0.06f,
                snowForestThreshold + 0.06f,
                largeForest
            )
        );

        float secondaryForest = Mathf.SmoothStep(
            0f,
            1f,
            Mathf.InverseLerp(
                0.58f,
                0.70f,
                smallForest
            )
        );

        float clearing = Mathf.SmoothStep(
            0f,
            1f,
            Mathf.InverseLerp(
                0.62f,
                0.74f,
                clearingNoise
            )
        );

        float density = Mathf.Max(
            mainForest,
            secondaryForest * 0.9f
        );

        density *= 1f - clearing * snowClearingStrength;

        if (density < 0.12f)
            return 0f;

        return Mathf.Clamp01(density);
    }

    [Header("Desert Wind")]
    [SerializeField] private ParticleSystem desertWindStreak;
    [SerializeField, Range(0f, 2f)] private float desertWind = 0.85f;
    [SerializeField] private Vector2 desertGustInterval = new Vector2(12f, 23f);

    private DesertAmbience desertAmbience;
    private ParticleSystem gust;
    private Camera desertCamera;
    private System.Random breezeRandom;
    private float nextGust, gustTime, desertBlend;
    private readonly Vector3 windAxis = new Vector3(1f, 0f, 0.38f).normalized;
    private readonly Dictionary<Transform, Quaternion> bending = new Dictionary<Transform, Quaternion>();

    private float BreezeRange(float a, float b)
    {
        return Mathf.Lerp(a, b, (float)breezeRandom.NextDouble());
    }

    private bool DesertFloor(Vector3 p, out float height)
    {
        height = 0f;
        biomeGenerator.GetBiomeBlend(p.x, p.z, out _, out _, out float weight, out _);
        if (weight < 0.6f) return false;
        if (Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out RaycastHit hit,
            35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider is TerrainCollider)
            height = hit.point.y;
        else
            height = biomeGenerator.SampleWorldHeight(p.x, p.z);
        return Mathf.Abs(height - p.y) < 11f;
    }

    private void UpdateDesertWeather()
    {
        if (!desertCamera || !desertCamera.isActiveAndEnabled) desertCamera = Camera.main;
        if (!desertCamera || (terrainStreamer && terrainStreamer.IsInsideCave))
        {
            HideDesertWeather();
            return;
        }
        if (breezeRandom == null) breezeRandom = new System.Random(unchecked(biomeGenerator.seed + 87511));
        Transform view = desertCamera.transform;
        Vector3 eye = view.position;
        desertBlend = desertAmbience && desertAmbience.isActiveAndEnabled
            ? desertAmbience.DesertBlend : 0f;
        if (desertBlend <= 0f || desertWind <= 0f)
        {
            HideDesertWeather();
            return;
        }
        Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        if (nextGust <= 0f) nextGust = Time.time + BreezeRange(3f, 6f);
        if (desertBlend > 0.7f && Time.time >= nextGust)
        {
            float min = Mathf.Max(5f, desertGustInterval.x);
            nextGust = Time.time + BreezeRange(min, Mathf.Max(min, desertGustInterval.y));
            gustTime = Time.time;
            ParticleSystem source = desertWindStreak;
            if (!source && plainsVisuals != null && plainsVisuals.enableWindStreaks)
                source = plainsVisuals.windStreakPrefab;
            Vector3 p = eye + forward * BreezeRange(9f, 16f) + right * BreezeRange(-3f, 3f) - windAxis * 3f;
            if (source && DesertFloor(p, out float floor))
            {
                p.y = floor + BreezeRange(0.45f, 1.15f);
                if (!gust)
                {
                    gust = Instantiate(source, p, Quaternion.LookRotation(windAxis), transform);
                    foreach (var ps in gust.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                        var config = ps.main;
                        config.loop = false;
                        config.stopAction = ParticleSystemStopAction.None;
                    }
                }
                gust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                gust.transform.SetPositionAndRotation(p, Quaternion.LookRotation(windAxis));
                gust.gameObject.SetActive(true);
                gust.Play(true);
            }
        }
        float surge = gustTime > 0f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((Time.time - gustTime) / 3.5f)) : 0f;
        float force = desertWind * desertBlend * (1f + surge * 0.65f);
        Vector3 axis = Vector3.Cross(Vector3.up, windAxis);
        foreach (var pair in bending)
        {
            Transform tuft = pair.Key;
            if (!tuft || !tuft.gameObject.activeInHierarchy) continue;
            float phase = Time.time * 2.6f - Vector3.Dot(tuft.position, windAxis) * 0.7f;
            tuft.rotation = Quaternion.AngleAxis(force * (3f + 2.4f * Mathf.Sin(phase)), axis) * pair.Value;
        }
    }

    private void ResetGrassBend()
    {
        foreach (var pair in bending)
            if (pair.Key) pair.Key.rotation = pair.Value;
        bending.Clear();
    }

    private void HideDesertWeather()
    {
        if (gust && gust.IsAlive(true))
            gust.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear
            );

        ResetGrassBend();

        nextGust = gustTime = desertBlend = 0f;
    }

    private void OnDisable()
    {
        HideDesertWeather();
    }

    private void ReleaseDesertWeather()
    {
        HideDesertWeather();
        if (gust) Destroy(gust.gameObject);
        gust = null;
        breezeRandom = null;
        desertAmbience = null;
    }


    private readonly List<Transform> liveDesertGrass = new List<Transform>();
    private float nextGrassCheck;

    private void LateUpdate()
    {
        if (!streaming) return;
        if (!player || !biomeGenerator)
        {
            HideDesertWeather();
            return;
        }
        if (Time.time < nextGrassCheck)
        {
            UpdateDesertWeather();
            return;
        }
        ResetGrassBend();
        nextGrassCheck = Time.time + 0.35f;
        Vector3 eye = player.position;
        RefreshMarsh(eye);
        for (int i = liveDesertGrass.Count - 1; i >= 0; i--)
        {
            Transform tuft = liveDesertGrass[i];
            if (!tuft)
            {
                int last = liveDesertGrass.Count - 1;
                liveDesertGrass[i] = liveDesertGrass[last];
                liveDesertGrass.RemoveAt(last);
                continue;
            }
            bool shown = tuft.gameObject.activeSelf;
            float distance = desertGrassDistance + (shown ? 10f : 0f);
            bool visible = (tuft.position - eye).sqrMagnitude <= distance * distance;
            if (visible != shown) tuft.gameObject.SetActive(visible);
            if (visible && desertBlend > 0f && (tuft.position - eye).sqrMagnitude < 1600f)
                bending[tuft] = tuft.rotation;
        }
        UpdateDesertWeather();
    }

    public delegate bool DesertSurface(float x, float z, out float height, out float slope);

    private enum DesertKind { Rock, Cactus, Grass }

    private struct DesertSpot
    {
        public Vector2 centre;
        public float radius;
        public DesertKind kind;
    }

    private static bool MeasureDesertPrefab(GameObject prefab, out Bounds box)
    {
        box = default;
        if (!prefab) return false;
        Transform root = prefab.transform;
        Matrix4x4 origin = Matrix4x4.TRS(Vector3.zero, root.localRotation, root.localScale);
        bool found = false;
        foreach (MeshRenderer renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!renderer.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) continue;
            Bounds b = filter.sharedMesh.bounds;
            Matrix4x4 m = Matrix4x4.identity;
            for (Transform t = renderer.transform; t != root; t = t.parent)
                m = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale) * m;
            m = origin * m;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                if (!found) box = new Bounds(corner, Vector3.zero);
                else box.Encapsulate(corner);
                found = true;
            }
        }
        return found && box.size.y > 0.0001f && Mathf.Max(box.size.x, box.size.z) > 0.0001f;
    }

    public void PlaceDesertTerrain(Terrain tile, Transform parent, bool sceneryOnly)
    {
        TerrainData data = tile.terrainData;
        Vector3 o = tile.transform.position;
        Vector3 size = data.size;
        bool Sample(float x, float z, out float y, out float slope)
        {
            float u = (x - o.x) / size.x;
            float v = (z - o.z) / size.z;
            y = o.y + data.GetInterpolatedHeight(u, v);
            slope = data.GetSteepness(u, v);
            return true;
        }
        PlaceDesertArea(new Rect(o.x, o.z, size.x, size.z), parent, Sample, sceneryOnly);
    }

    public void PlaceDesertArea(Rect area, Transform parent, DesertSurface sample, bool sceneryOnly)
    {
        if (!biomeGenerator || !parent) return;
        Vector2 centre = biomeGenerator.WorldCentre;
        const float size = 250f;
        int x0 = Mathf.RoundToInt((area.x - centre.x) / size);
        int z0 = Mathf.RoundToInt((area.y - centre.y) / size);
        int nx = Mathf.RoundToInt(area.width / size);
        int nz = Mathf.RoundToInt(area.height / size);
        var models = new Dictionary<GameObject, Bounds>();
        for (int iz = z0; iz < z0 + nz; iz++)
            for (int ix = x0; ix < x0 + nx; ix++)
            {
                Vector2 origin = centre + new Vector2(ix * size, iz * size);
                var cell = new Rect(origin, Vector2.one * size);
                bool possible = false;
                for (int probe = 0; probe < 9 && !possible; probe++)
                {
                    Vector2 p = origin + new Vector2(probe % 3, probe / 3) * (size * 0.5f);
                    biomeGenerator.GetBiomeBlend(p.x, p.y, out _, out _, out float weight, out _);
                    possible = weight > 0.05f;
                }
                if (possible)
                    PlaceDesertCell(cell, new Vector2Int(ix, iz), parent, sample, sceneryOnly, models);
            }
    }

    private void PlaceDesertCell(Rect cell, Vector2Int key, Transform parent, DesertSurface sample,
        bool sceneryOnly, Dictionary<GameObject, Bounds> models)
    {
        int seed = TileSeed(key);
        var rng = new System.Random(unchecked(seed + 503));
        var occupied = new List<DesertSpot>();
        var outcrops = new List<DesertSpot>();
        var plants = new List<DesertSpot>();
        Vector2 world = biomeGenerator.WorldCentre;
        float frequency = Mathf.Max(0.0001f, desertNoiseScale);
        float Range(float lo, float hi) => Mathf.Lerp(lo, hi, (float)rng.NextDouble());
        bool Chance(float p) => rng.NextDouble() < p;
        int Budget(float amount) => Mathf.FloorToInt(Mathf.Max(0f, amount) + Range(0f, 1f));
        Vector2 Point() => new Vector2(Range(cell.xMin, cell.xMax), Range(cell.yMin, cell.yMax));
        Vector2 Offset(float lo, float hi)
        {
            float angle = Range(0f, Mathf.PI * 2f);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Range(lo, hi);
        }
        float Cover(Vector2 p)
        {
            float n = Mathf.PerlinNoise(p.x * frequency + biomeGenerator.seed * 0.137f + 173f,
                p.y * frequency + biomeGenerator.seed * 0.293f + 291f);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.29f, 0.71f, n));
        }
        float richness = Mathf.Lerp(0.75f, 1.4f, Cover(cell.center));
        float Ridge(Vector2 p)
        {
            float n = Mathf.PerlinNoise(p.x * frequency * 3.8f + 58f + biomeGenerator.seed * 0.021f,
                p.y * frequency * 3.8f + 82f + biomeGenerator.seed * 0.033f);
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.018f, 0.135f, Mathf.Abs(n - 0.5f)));
        }
        Vector2 RidgePoint()
        {
            Vector2 pick = Point();
            float best = -1f;
            for (int k = 0; k < 9; k++)
            {
                Vector2 q = Point();
                float score = Ridge(q) * 0.85f + Cover(q) * 0.15f + Range(0f, 0.15f);
                if (score <= best) continue;
                best = score;
                pick = q;
            }
            return pick;
        }
        GameObject Pick(GameObject[] choices, int preferred)
        {
            int start = preferred >= 0 && preferred < choices.Length ? preferred : rng.Next(choices.Length);
            for (int i = 0; i < choices.Length; i++)
            {
                GameObject choice = choices[(start + i) % choices.Length];
                if (choice) return choice;
            }
            return null;
        }
        bool Place(Vector2 p, GameObject prefab, DesertKind kind, float target, out DesertSpot spot)
        {
            spot = default;
            if (!prefab || !cell.Contains(p)) return false;
            if (!models.TryGetValue(prefab, out Bounds bounds))
            {
                if (!MeasureDesertPrefab(prefab, out bounds)) return false;
                models.Add(prefab, bounds);
            }
            bool rock = kind == DesertKind.Rock;
            bool grass = kind == DesertKind.Grass;
            float width = Mathf.Max(bounds.size.x, bounds.size.z);
            float scale = target / (rock ? width : bounds.size.y);
            float radius = width * scale * (rock ? 0.56f : grass ? 0.36f : 0.48f);
            if (p.x - cell.xMin < radius || cell.xMax - p.x < radius ||
                p.y - cell.yMin < radius || cell.yMax - p.y < radius) return false;
            if (Vector2.Distance(p, world) < kingdomExclusionRadius + radius ||
                biomeGenerator.IsInsidePlainsBossArena(p.x, p.y) ||
                biomeGenerator.InsideVillageClearing(p) || biomeGenerator.InShrineClearing(p) ||
                biomeGenerator.InsideSwampTreeClearing(p)) return false;
            if (streaming && (Vector2.Distance(p, crashCentre) < crashClearance + radius ||
                Vector2.Distance(p, landing) < 5f + radius ||
                (biomeGenerator.SnowCave && biomeGenerator.SnowCave.InApproach(p)))) return false;
            foreach (DesertSpot other in occupied)
            {
                float gap = radius + other.radius + (grass ? 0.08f : 0.35f);
                if (kind == DesertKind.Cactus && other.kind == DesertKind.Cactus)
                    gap = Mathf.Max(gap, cactusSpacing);
                if ((other.centre - p).sqrMagnitude < gap * gap) return false;
            }
            biomeGenerator.GetBiomeBlend(p.x, p.y, out _, out _, out float desert, out _);
            if (desert < 0.85f || !sample(p.x, p.y, out float y, out float slope)) return false;
            if (slope > Mathf.Min(desertMaximumSlope, rock ? 38f : grass ? 24f : 18f)) return false;
            float height = bounds.size.y * scale;
            float sink = rock ? Mathf.Min(height * 0.38f, height * 0.13f +
                Mathf.Tan(slope * Mathf.Deg2Rad) * radius * 0.65f) : Mathf.Min(height * 0.06f, 0.09f);
            Quaternion yaw = Quaternion.Euler(0f, Range(0f, 360f), 0f);
            Vector3 bottom = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            Vector3 position = new Vector3(p.x, y - sink, p.y) - yaw * (bottom * scale);
            GameObject obj = Instantiate(prefab, position, yaw * prefab.transform.localRotation, parent);
            obj.transform.localScale = prefab.transform.localScale * scale;
            if (rock && !sceneryOnly) AttachGathering(obj, ItemType.DesertStone);
            if (grass || sceneryOnly)
                foreach (Collider obstacle in obj.GetComponentsInChildren<Collider>(true)) obstacle.enabled = false;
            if (grass)
            {
                if (streaming && player)
                {
                    liveDesertGrass.Add(obj.transform);
                    if ((position - player.position).sqrMagnitude > desertGrassDistance * desertGrassDistance)
                        obj.SetActive(false);
                }
                foreach (Renderer part in obj.GetComponentsInChildren<Renderer>(true))
                    part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            spot = new DesertSpot { centre = p, radius = radius, kind = kind };
            occupied.Add(spot);
            return true;
        }

        int rocks = Mathf.Clamp(Budget(desertRockCount * 0.01f * richness * desertRockDensity), 0, 64);
        if (desertRockPrefabs != null && desertRockPrefabs.Length > 0)
        {
            for (int tries = 0; rocks > 0 && tries < 50; tries++)
            {
                Vector2 p = RidgePoint();
                if (outcrops.Count > 0 && Chance(0.73f))
                {
                    Vector2 last = outcrops[outcrops.Count - 1].centre;
                    float gap = Mathf.Max(15f, desertRockSpacing);
                    Vector2 best = last + Offset(gap, gap + 22f);
                    for (int k = 0; k < 7; k++)
                    {
                        Vector2 candidate = last + Offset(gap, gap + 22f);
                        if (cell.Contains(candidate) && (!cell.Contains(best) || Ridge(candidate) > Ridge(best)))
                            best = candidate;
                    }
                    if (cell.Contains(best)) p = best;
                }
                bool crowded = false;
                foreach (DesertSpot other in outcrops)
                    if (Vector2.Distance(p, other.centre) < desertRockSpacing) crowded = true;
                if (crowded) continue;
                int main = Chance(0.18f) ? 5 : Chance(0.6f) ? 0 : 4;
                float width = outcrops.Count == 0 || Chance(0.24f) ? Range(10f, 16f) : Range(5.5f, 9f);
                if (!Place(p, Pick(desertRockPrefabs, main), DesertKind.Rock, width, out DesertSpot anchor))
                    continue;
                outcrops.Add(anchor);
                rocks--;
                Vector2 line = Offset(1f, 1f);
                Vector2 across = new Vector2(-line.y, line.x);
                int pieces = Mathf.Min(rocks, rng.Next(4, 8));
                int attempts = pieces * 6;
                int made = 0;
                for (int i = 0; i < attempts && pieces > 0; i++)
                {
                    bool shoulder = made < 2 && i < 14;
                    float w = shoulder ? width * Range(0.38f, 0.67f) : Range(1.1f, 3.6f);
                    float sign = made == 0 || (made > 1 && Chance(0.68f)) ? 1f : -1f;
                    float span = anchor.radius + w * 0.56f + Range(0.4f, shoulder ? 2.2f : 8f);
                    Vector2 q = p + line * (sign * span) + across * Range(-0.45f, 0.45f) * span;
                    int small = shoulder ? (Chance(0.5f) ? 4 : 1) : (Chance(0.55f) ? 3 : 2);
                    if (!Place(q, Pick(desertRockPrefabs, small), DesertKind.Rock, w, out _)) continue;
                    made++;
                    pieces--;
                    rocks--;
                }
            }
        }

        rng = new System.Random(unchecked(seed + 601));
        int cacti = Mathf.Clamp(Budget(cactusCount * 0.01f * richness * desertPlantDensity), 0, 32);
        if (cactusPrefabs != null && cactusPrefabs.Length > 0)
        {
            for (int tries = 0; cacti > 0 && tries < 35; tries++)
            {
                Vector2 p = Point();
                if (outcrops.Count > 0 && (plants.Count < outcrops.Count || Chance(0.87f)))
                {
                    DesertSpot rock = outcrops[tries % outcrops.Count];
                    p = rock.centre + Offset(rock.radius + 1.5f, rock.radius + 7f);
                }
                else if (!Chance(0.28f + Cover(p) * 0.72f)) continue;
                if (!Place(p, Pick(cactusPrefabs, -1), DesertKind.Cactus, Range(2.5f, 4.5f),
                    out DesertSpot leader)) continue;
                plants.Add(leader);
                cacti--;
                int companions = Chance(0.24f) ? 0 : Mathf.Min(cacti, rng.Next(1, 5));
                float spacing = Mathf.Max(2.5f, cactusSpacing);
                for (int i = 0; companions > 0 && i < 14; i++)
                {
                    Vector2 q = p + Offset(spacing, spacing + 6f);
                    if (Place(q, Pick(cactusPrefabs, -1), DesertKind.Cactus, Range(1.2f, 3.1f),
                        out DesertSpot child))
                    {
                        plants.Add(child);
                        companions--;
                        cacti--;
                    }
                }
            }
        }

        if (desertGrassPrefabs == null || desertGrassPrefabs.Length == 0 || desertGrassPerCell <= 0) return;
        rng = new System.Random(unchecked(seed + 809));
        int grassLeft = Mathf.Clamp(Budget(desertGrassPerCell * richness * desertPlantDensity), 0, 100);
        for (int attempt = 0; attempt < 65 && grassLeft > 0; attempt++)
        {
            Vector2 p = Point();
            if (outcrops.Count + plants.Count > 0 && Chance(0.91f))
            {
                var anchors = plants.Count > 0 && (outcrops.Count == 0 || Chance(0.5f)) ? plants : outcrops;
                DesertSpot a = anchors[rng.Next(anchors.Count)];
                p = a.centre + Offset(a.radius + 0.3f, a.radius + 3.5f);
            }
            else if (!Chance(0.15f + 0.85f * Cover(p))) continue;
            int tufts = Mathf.Min(grassLeft, rng.Next(2, 8));
            float size = Range(0.38f, 0.73f);
            for (int j = 0; j < tufts; j++)
            {
                Vector2 q = j == 0 ? p : p + Offset(0.4f, 3.4f);
                if (Place(q, Pick(desertGrassPrefabs, Chance(0.65f) ? 0 : 1),
                    DesertKind.Grass, size * Range(0.72f, 1.24f), out _)) grassLeft--;
            }
        }
    }

    private Transform GetVegetationChunk(float x, float z)
    {
        Vector2Int chunkCoordinate = new Vector2Int(Mathf.FloorToInt(x / chunkSize), Mathf.FloorToInt(z / chunkSize));

        if (vegetationChunks.TryGetValue(chunkCoordinate, out Transform existingChunk))
        {
            return existingChunk;
        }

        GameObject chunk = new GameObject($"Chunk_{chunkCoordinate.x}_{chunkCoordinate.y}");
        chunk.transform.SetParent(chunkContainer, false);

        vegetationChunks.Add(chunkCoordinate, chunk.transform);

        return chunk.transform;
    }

    private Vector2 crashCentre;
    private Vector2 landing;
    private float crashClearance;
    private float runtimeRadius;

    public void ConfigurePlay(ProceduralBiomeGenerator source, Vector3 ship, Vector3 spawn, float radius)
    {
        biomeGenerator = source;
        if (!player) player = source.CrashSpawn.Player;
        crashCentre = new Vector2(ship.x, ship.z);
        landing = new Vector2(spawn.x, spawn.z);
        crashClearance = source.CrashSpawn.ShipFootprint + 5f;
        runtimeRadius = radius;
    }

    private bool AllowsPlainsDetail(Vector2 p)
    {
        if (!streaming || (p - biomeGenerator.WorldCentre).sqrMagnitude <
            kingdomExclusionRadius * kingdomExclusionRadius) return false;
        if ((p - crashCentre).sqrMagnitude < crashClearance * crashClearance ||
            (p - landing).sqrMagnitude < 25f || biomeGenerator.IsInsidePlainsBossArena(p.x, p.y)) return false;
        return !(biomeGenerator.SnowCave && biomeGenerator.SnowCave.InApproach(p)) &&
            !biomeGenerator.InShrineClearing(p) && !biomeGenerator.InsideVillageClearing(p)
            && !biomeGenerator.InsideSwampTreeClearing(p);
    }

    private void ClearReservedGround(Transform group, bool sceneryOnly)
    {
        foreach (Transform item in group)
        {
            Vector2 p = new Vector2(item.position.x, item.position.z);
            bool outside = (p - biomeGenerator.WorldCentre).sqrMagnitude > runtimeRadius * runtimeRadius;
            if ((!sceneryOnly && outside && !biomeGenerator.UsesLayeredGround(p.x, p.y, true))
                || Vector2.Distance(p, crashCentre) < crashClearance
                || Vector2.Distance(p, landing) < 5f
                || biomeGenerator.SnowCave.InApproach(p)
                || biomeGenerator.InShrineClearing(p)
                || (biomeGenerator.HasStormShrines && (p - biomeGenerator.SummitXZ).sqrMagnitude < 130f * 130f)
                || biomeGenerator.InsideVillageClearing(p)
                || biomeGenerator.InsideSwampTreeClearing(p))
            {
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }
            else if (!sceneryOnly && outside)
            {
                foreach (Collider obstacle in item.GetComponentsInChildren<Collider>(true))
                    obstacle.enabled = false;
            }
        }
    }

    public void BeginEnvironmentStreaming()
    {
        terrainStreamer = biomeGenerator.GetComponent<ProceduralTerrainStreamer>();
        desertAmbience = biomeGenerator.GetComponent<DesertAmbience>();
        streaming = true;
        if (!ambience) ambience = gameObject.AddComponent<PlainsAmbience>();
        ambience.Initialise(biomeGenerator, plainsVisuals, AllowsPlainsDetail);
        Transform baked = transform.Find("GeneratedVegetation");
        if (baked != null && baked.gameObject.activeSelf)
        {
            hiddenVegetation = baked.gameObject;
            hiddenVegetation.SetActive(false);
        }
    }

    public void EndEnvironmentStreaming()
    {
        streaming = false;
        ReleaseDesertWeather();
        liveDesertGrass.Clear();
        marshPatches.Clear();
        if (ambience) ambience.StopStreaming();
        if (hiddenVegetation != null)
        {
            hiddenVegetation.SetActive(true);
            hiddenVegetation = null;
        }
    }

    private int DetailBudget(int count, int salt)
    {
        if (streamedDetailParent == null)
        {
            return Mathf.RoundToInt(count * GetPlayableAreaMultiplier());
        }

        float expected = Mathf.Max(0, count) * tileBudgetMultiplier;
        int whole = Mathf.FloorToInt(expected);
        System.Random random = new System.Random(unchecked(detailSeed + salt));
        if (random.NextDouble() < expected - whole)
        {
            whole++;
        }
        return whole;
    }

    private System.Random DetailRandom(int salt)
    {
        int seed = biomeGenerator.seed;
        if (streamedDetailParent != null)
        {
            seed = detailSeed;
        }
        return new System.Random(unchecked(seed + salt));
    }

    public void SpawnEnvironmentForTile(Terrain tile, Vector2Int key, Vector2 worldCentre)
    {
        SpawnEnvironmentForTile(tile, key, worldCentre, false);
    }

    public void SpawnEnvironmentForTile(Terrain tile, Vector2Int key, Vector2 worldCentre, bool sceneryOnly)
    {
        Vector3 origin = tile.transform.position;
        Vector3 size = tile.terrainData.size;

        float minX = origin.x;
        float maxX = origin.x + size.x;
        float minZ = origin.z;
        float maxZ = origin.z + size.z;

        int treeSeed = TileSeed(key);
        System.Random random = new System.Random(treeSeed);
        Terrain[] terrains = { tile };

        GameObject trees = new GameObject("Trees");
        trees.transform.SetParent(tile.transform, false);
        GameObject details = new GameObject("Details");
        details.transform.SetParent(tile.transform, false);
        streamedTreeParent = trees.transform;
        streamedDetailParent = details.transform;
        detailSeed = treeSeed;
        tileBudgetMultiplier = size.x * size.z / (2500f * 2500f);

        try
        {
            SpawnPlainsTrees(terrains, worldCentre, random, minX, maxX, minZ, maxZ, sceneryOnly);

            SpawnSnowTreesByChunk(terrains, worldCentre, null, sceneryOnly);

            SpawnPlainsRocks(terrains, worldCentre, DetailRandom(1009),
                DetailBudget(rockCount, 101), sceneryOnly);
            SpawnSnowRockClusters(terrains, worldCentre, null, sceneryOnly);
            PlaceDesertTerrain(tile, details.transform, sceneryOnly);
            PlaceSwampTerrain(tile, trees.transform, details.transform, sceneryOnly);
            ClearReservedGround(trees.transform, sceneryOnly);
            ClearReservedGround(details.transform, sceneryOnly);
            if (ambience) ambience.Track(tile);
        }
        finally
        {
            streamedTreeParent = null;
            streamedDetailParent = null;
        }
    }

    private Transform GetVegetationParent(float x, float z, bool isTree)
    {
        if (isTree && streamedTreeParent != null)
        {
            return streamedTreeParent;
        }
        if (!isTree && streamedDetailParent != null)
        {
            return streamedDetailParent;
        }

        Transform chunk = GetVegetationChunk(x, z);
        string folderName = isTree ? "Trees" : "Details";

        Transform folder = chunk.Find(folderName);

        if (folder == null)
        {
            GameObject group = new GameObject(folderName);
            group.transform.SetParent(chunk, false);
            folder = group.transform;
        }

        return folder;
    }

    private void UpdateChunkVisibility()
    {
        if (player == null || chunkContainer == null)
        {
            return;
        }

        float viewDistanceSqr = chunkRenderDistance * chunkRenderDistance;

        foreach (KeyValuePair<Vector2Int, Transform> entry in vegetationChunks)
        {
            Vector2Int coordinate = entry.Key;
            Transform chunk = entry.Value;

            if (chunk == null)
            {
                continue;
            }

            float minX = coordinate.x * chunkSize;
            float minZ = coordinate.y * chunkSize;

            float closestX = Mathf.Clamp(player.position.x, minX, minX + chunkSize);
            float closestZ = Mathf.Clamp(player.position.z, minZ, minZ + chunkSize);

            float dx = player.position.x - closestX;
            float dz = player.position.z - closestZ;

            bool shouldBeActive = dx * dx + dz * dz <= viewDistanceSqr;

            if (shouldBeActive && terrainStreamer != null && terrainStreamer.isActiveAndEnabled)
            {
                shouldBeActive = terrainStreamer.HasGroundForArea(minX, minZ, chunkSize);
            }

            if (chunk.gameObject.activeSelf != shouldBeActive)
            {
                chunk.gameObject.SetActive(shouldBeActive);
            }
        }
    }

    private readonly List<Transform> marshPatches = new List<Transform>();

    private void RefreshMarsh(Vector3 eye)
    {
        for (int i = marshPatches.Count - 1; i >= 0; i--)
        {
            var item = marshPatches[i];
            if (!item)
            {
                marshPatches[i] = marshPatches[marshPatches.Count - 1];
                marshPatches.RemoveAt(marshPatches.Count - 1);
                continue;
            }
            float range = swampDetailDistance + (item.gameObject.activeSelf ? 12f : 0f);
            bool show = (item.position - eye).sqrMagnitude <= range * range;
            if (show != item.gameObject.activeSelf) item.gameObject.SetActive(show);
        }
    }

    private enum MarshKind { Living, Dead, Log, Grass, Reed }

    public void PlaceSwampTerrain(Terrain tile, Transform trees, Transform details, bool sceneryOnly)
    {
        if (!tile || !biomeGenerator) return;
        var data = tile.terrainData;
        Vector3 o = tile.transform.position;
        Vector3 size = data.size;
        Vector2 world = biomeGenerator.WorldCentre;
        float level = biomeGenerator.SwampWaterLevel;
        float threshold = biomeGenerator.Water ? biomeGenerator.Water.MinimumSwampWeight : .6f;
        var models = new Dictionary<GameObject, Bounds>();
        int x0 = Mathf.RoundToInt((o.x - world.x) / 250f);
        int z0 = Mathf.RoundToInt((o.z - world.y) / 250f);
        for (int iz = z0; iz < z0 + Mathf.RoundToInt(size.z / 250f); iz++)
            for (int ix = x0; ix < x0 + Mathf.RoundToInt(size.x / 250f); ix++)
            {
                Vector2 start = world + new Vector2(ix, iz) * 250f;
                bool possible = false;
                for (int i = 0; i < 9 && !possible; i++)
                {
                    Vector2 probe = start + new Vector2(i % 3, i / 3) * 125f;
                    biomeGenerator.GetBiomeBlend(probe.x, probe.y, out _, out _, out _, out float weight);
                    possible = weight > .2f;
                }
                if (!possible) continue;
                int seed = TileSeed(new Vector2Int(ix, iz));
                var rng = new System.Random(seed ^ 91583);
                float R(float lo, float hi) => Mathf.Lerp(lo, hi, (float)rng.NextDouble());
                Vector2 Any() => start + new Vector2(R(0, 250), R(0, 250));
                Vector2 Around(Vector2 centre, float lo, float hi)
                {
                    float a = R(0, 6.283185f);
                    return centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R(lo, hi);
                }
                var trunks = new List<Vector2>();
                var blocks = new List<Vector3>();
                var banks = new List<Vector2>();
                GameObject Pick(GameObject[] choices)
                {
                    if (choices == null || choices.Length == 0) return null;
                    int index = rng.Next(choices.Length);
                    for (int k = 0; k < choices.Length; k++)
                    {
                        GameObject item = choices[(index + k) % choices.Length];
                        if (item) return item;
                    }
                    return null;
                }
                bool Place(Vector2 point, MarshKind kind, GameObject prefab, float target)
                {
                    if (!prefab) return false;
                    bool tree = kind == MarshKind.Living || kind == MarshKind.Dead;
                    bool log = kind == MarshKind.Log;
                    bool reed = kind == MarshKind.Reed;
                    bool small = !tree && !log;
                    float radius = tree ? swampTrunkSpacing * .5f : log ? target * .5f : .32f;
                    Vector2 local = point - start;
                    if (local.x < radius || local.y < radius || local.x >= 250 - radius || local.y >= 250 - radius) return false;
                    if ((point - world).magnitude < kingdomExclusionRadius + radius ||
                        biomeGenerator.InsideSwampTreeClearing(point) || biomeGenerator.InsideVillageClearing(point) ||
                        biomeGenerator.InShrineClearing(point) || biomeGenerator.IsInsidePlainsBossArena(point.x, point.y)) return false;
                    if (streaming && !AllowsPlainsDetail(point)) return false;
                    float u = (point.x - o.x) / size.x, v = (point.y - o.z) / size.z;
                    float dy = o.y + data.GetInterpolatedHeight(u, v) - level;
                    if (reed ? dy < -.38f || dy > .19f :
                        dy < (log ? -.16f : kind == MarshKind.Dead ? -.22f : .06f)) return false;
                    biomeGenerator.GetBiomeBlend(point.x, point.y, out _, out _, out _, out float wet);
                    if (wet < Mathf.Max(.68f, threshold)) return false;
                    if (data.GetSteepness(u, v) > (log ? 13f : 28f)) return false;
                    foreach (var spot in blocks)
                    {
                        float gap = radius + (small ? Mathf.Min(spot.z, 1.35f) : spot.z);
                        if ((point - new Vector2(spot.x, spot.y)).sqrMagnitude < gap * gap) return false;
                    }
                    if (!models.TryGetValue(prefab, out Bounds box))
                    {
                        if (!MeasureDesertPrefab(prefab, out box)) return false;
                        models.Add(prefab, box);
                    }
                    float scale = target / (log ? Mathf.Max(box.size.x, box.size.z) : box.size.y);
                    Quaternion rot = Quaternion.Euler(0f, R(0, 360), 0f);
                    if (log) rot = Quaternion.FromToRotation(Vector3.up, data.GetInterpolatedNormal(u, v)) * rot;
                    float sink = tree ? .23f : log ? .1f : .035f;
                    Vector3 foot = new Vector3(box.center.x, box.min.y, box.center.z);
                    Vector3 pos = new Vector3(point.x, level + dy - sink, point.y) - rot * (foot * scale);
                    var obj = Instantiate(prefab, pos, rot * prefab.transform.localRotation, tree ? trees : details);
                    obj.transform.localScale = prefab.transform.localScale * scale;
                    if (tree && !sceneryOnly) AttachGathering(obj, ItemType.Wood);
                    if (small || sceneryOnly)
                        foreach (Collider col in obj.GetComponentsInChildren<Collider>(true)) col.enabled = false;
                    if (small)
                    {
                        foreach (var part in obj.GetComponentsInChildren<Renderer>(true))
                            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        if (streaming)
                        {
                            marshPatches.Add(obj.transform);
                            if (player && (pos - player.position).sqrMagnitude > swampDetailDistance * swampDetailDistance)
                                obj.SetActive(false);
                        }
                    }
                    else blocks.Add(new Vector3(point.x, point.y, radius));
                    if (tree) trunks.Add(point);
                    if (streaming && ambience && kind == MarshKind.Living)
                        ambience.RegisterTree(obj, tile, new Vector3(point.x, level + dy, point.y));
                    return true;
                }
                for (int i = 0; i < swampTreeBudget * 2 && trunks.Count < swampTreeBudget; i++)
                {
                    Vector2 p = trunks.Count > 0 && R(0, 1) < .46f ? Around(trunks[rng.Next(trunks.Count)], swampTrunkSpacing, 32f) : Any();
                    if (R(0, 1) > GetDistantSwampTreeChance(p.x, p.y)) continue;
                    bool dead = R(0, 1) < swampDeadFraction;
                    var model = Pick(dead ? swampDeadTreePrefabs : swampTreePrefabs);
                    if (!model)
                    {
                        dead = !dead;
                        model = Pick(dead ? swampDeadTreePrefabs : swampTreePrefabs);
                    }
                    Place(p, dead ? MarshKind.Dead : MarshKind.Living, model, dead ? R(5, 9) * swampDeadSize : R(8, 14) * swampLivingSize);
                }
                rng = new System.Random(seed ^ 7719);
                int logs = 0;
                for (int i = 0; i < swampLogBudget * 4 && logs < swampLogBudget; i++)
                {
                    Vector2 p = trunks.Count > 0 && R(0, 1) < .68f ? Around(trunks[rng.Next(trunks.Count)], 7f, 16f) : Any();
                    if (Place(p, MarshKind.Log, Pick(swampLogPrefabs), R(2.4f, 5.2f))) logs++;
                }
                for (int mode = 0; mode < 2; mode++)
                {
                    bool reed = mode == 1;
                    rng = new System.Random(seed ^ (reed ? 48463 : 19239));
                    var choices = reed ? swampReedPrefabs : swampGrassPrefabs;
                    if (!Pick(choices)) continue;
                    int target = reed ? swampReedPatches : swampGrassPatches;
                    banks.Clear();
                    for (int i = 0; i < target * (reed ? 30 : 4) && banks.Count < target; i++)
                    {
                        Vector2 p = !reed && trunks.Count > 0 && R(0, 1) < .45f ? Around(trunks[rng.Next(trunks.Count)], 2, 9) : Any();
                        bool crowded = false;
                        foreach (var bank in banks)
                            if ((bank - p).sqrMagnitude < 36f) { crowded = true; break; }
                        if (crowded) continue;
                        float Height() => reed ? R(1.1f, 2.1f) : R(.32f, .8f);
                        if (!Place(p, reed ? MarshKind.Reed : MarshKind.Grass, Pick(choices), Height())) continue;
                        banks.Add(p);
                        int count = rng.Next(3, 7);
                        for (int j = 0; j < count; j++)
                            Place(Around(p, .65f, reed ? 2.8f : 4.5f), reed ? MarshKind.Reed : MarshKind.Grass, Pick(choices), Height());
                    }
                }
            }
    }

    private Terrain GetTerrainAtPosition(Terrain[] terrains, float x, float z)
    {
        foreach (Terrain terrain in terrains)
        {
            Vector3 origin = terrain.transform.position;
            Vector3 terrainSize = terrain.terrainData.size;

            if (x >= origin.x && x <= origin.x + terrainSize.x && z >= origin.z && z <= origin.z + terrainSize.z)
            {
                return terrain;
            }
        }

        return null;
    }

    public int GetDistantPlainsTreeBudget(float x, float z)
    {
        return GetPlainsChunkTreeBudget(x, z);
    }

    public float PlainsCover(float x, float z, int seed)
    {
        float broad = Mathf.PerlinNoise(x * forestNoiseScale + seed * .137f + 173f,
                                        z * forestNoiseScale + seed * .293f + 291f);
        float detail = Mathf.PerlinNoise(x * .007f + 91f, z * .007f + 233f);
        float noise = broad + (detail - .5f) * .12f;
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(forestThreshold - .055f, forestThreshold + .15f, noise));
    }

    public float PlainsTreeSize(float x, float z)
    {
        return Mathf.Lerp(.73f, 1.05f, PlainsCover(x, z, biomeGenerator.seed));
    }

    private int GetPlainsChunkTreeBudget(float x, float z)
    {
        float r = chunkSize * .34f;
        int seed = biomeGenerator.seed;
        float cover = (PlainsCover(x, z, seed) * 2f + PlainsCover(x - r, z - r, seed)
            + PlainsCover(x + r, z - r, seed) + PlainsCover(x - r, z + r, seed)
            + PlainsCover(x + r, z + r, seed)) / 6f;
        return Mathf.RoundToInt(75f * cover);
    }

    public int PlainsGrove(int cx, int cz, out Vector2 point)
    {
        float size = Mathf.Max(1f, chunkSize);
        var roll = new System.Random(unchecked(biomeGenerator.seed ^ cx * 73856093 ^ cz * 19349663 ^ 4093));
        point = new Vector2((cx + .2f + .6f * (float)roll.NextDouble()) * size,
                            (cz + .2f + .6f * (float)roll.NextDouble()) * size);
        if (roll.NextDouble() >= meadowGroveChance || PlainsCover(point.x, point.y, biomeGenerator.seed) > .08f)
            return 0;
        return roll.Next(1, 5);
    }

    public int GetDistantSnowTreeBudget(float x, float z)
    {
        return Mathf.RoundToInt(
            snowMaxTreesPerChunk *
            GetSnowForestDensity(x, z)
        );
    }

    public float GetDistantPlainsTreeChance(float x, float z)
    {
        return .95f * PlainsCover(x, z, biomeGenerator.seed);
    }

    public float GetDistantPlainsTreeSpacing(float x, float z)
    {
        float forestNoise = Mathf.PerlinNoise(x * forestNoiseScale + biomeGenerator.seed * 0.137f + 173f, z * forestNoiseScale + biomeGenerator.seed * 0.293f + 291f);
        float forestDensity = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(forestThreshold, forestThreshold + 0.2f, forestNoise));

        float woodlandNoise = Mathf.PerlinNoise(x * woodlandNoiseScale + biomeGenerator.seed * 0.173f + 391f, z * woodlandNoiseScale + biomeGenerator.seed * 0.227f + 617f);
        float woodlandMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(woodlandThreshold, woodlandThreshold + 0.15f, woodlandNoise));

        float combinedDensity = Mathf.Max(forestDensity, woodlandMask * woodlandDensity);

        return Mathf.Lerp(scatteredTreeSpacing, forestSpacing, combinedDensity);
    }

    public float GetDistantChunkSize()
    {
        return chunkSize;
    }

    public float GetDistantPlainsMaximumSlope()
    {
        return maximumSlope;
    }

    public float GetDistantSnowMaximumSlope()
    {
        return snowMaximumSlope;
    }

    public float GetDistantSnowTreeSpacing()
    {
        return snowTreeSpacing;
    }

    public float GetDistantSnowTreeLineHeight()
    {
        return snowTreeLineHeight;
    }

    public float GetDistantSwampTreeChance(float x, float z)
    {
        float s = (biomeGenerator.seed & 65535) * 0.017f;
        float density = 0.72f * Mathf.PerlinNoise(x * .004f + s, z * .004f + 51f)
            + 0.28f * Mathf.PerlinNoise(x * .019f + 19f, z * .019f + s);
        return Mathf.SmoothStep(0.015f, 0.94f, Mathf.InverseLerp(.32f, .64f, density));
    }

    public float GetDistantSwampTreeSpacing()
    {
        return swampTrunkSpacing;
    }

    public Vector2 GetDistantSwampTreeScale()
    {
        return new Vector2(1f, 1f);
    }
}
