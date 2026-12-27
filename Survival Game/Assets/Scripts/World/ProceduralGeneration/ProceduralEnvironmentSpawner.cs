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

    [Header("Snow Generation")]
    [SerializeField] private int snowRockCount = 250;
    [SerializeField] private float snowMaximumSlope = 28f;
    [SerializeField] private float snowTreeLineHeight = 550f;
    [SerializeField] private float snowForestNoiseScale = 0.0016f;
    [SerializeField] private float snowForestThreshold = 0.45f;
    [SerializeField] private float snowTreeSpacing = 16f;
    [SerializeField] private float snowRockSpacing = 9f;
    private List<Vector2> snowTreePositions = new List<Vector2>();

    [Header("Desert Environment Prefabs")]
    [SerializeField] private GameObject[] cactusPrefabs;
    [SerializeField] private GameObject[] desertRockPrefabs;

    [Header("Desert Generation")]
    [SerializeField] private int cactusCount = 220;
    [SerializeField] private int desertRockCount = 260;

    [SerializeField] private float desertMaximumSlope = 30f;
    [SerializeField] private float desertNoiseScale = 0.002f;

    [SerializeField] private float cactusSpacing = 14f;
    [SerializeField] private float desertRockSpacing = 10f;

    [Header("Swamp Reeds")]
    [SerializeField] private GameObject[] swampReedPrefabs;
    [SerializeField] private int swampReedCount = 450;
    [SerializeField] private float swampReedSpacing = 4f;
    [SerializeField] private float swampReedMinWaterMask = 0.2f;
    [SerializeField] private float swampReedMaxWaterMask = 0.75f;
    [SerializeField] private float swampReedScaleMin = 8f;
    [SerializeField] private float swampReedScaleMax = 12f;

    [Header("Swamp Trees")]
    [SerializeField] private GameObject[] swampTreePrefabs;
    [SerializeField] private int swampTreeCount = 350;
    [SerializeField] private float swampTreeSpacing = 22f;
    [SerializeField] private float swampTreeScaleMin = 2.5f;
    [SerializeField] private float swampTreeScaleMax = 4.5f;
    [SerializeField] private int swampTreesPerChunk = 4;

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

    private void SpawnPlainsTrees(Terrain[] terrains, Vector2 worldCentre, System.Random random, float minX, float maxX, float minZ, float maxZ)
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

        if (biomeGenerator == null || plainsTreePrefabs == null || plainsTreePrefabs.Length == 0)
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

        PlainsRockScatter.Spawn(
            terrains, worldCentre, random, rockPrefabs,
            Mathf.RoundToInt(rockCount * GetPlayableAreaMultiplier()),
            biomeGenerator, plainsTreePositions, kingdomExclusionRadius, GetVegetationParent
        );

        SpawnSnowEnvironment(container.transform, terrains, worldCentre);
        SpawnDesertEnvironment(container.transform, terrains, worldCentre);

        GenerateSwampReeds(terrains, container.transform, random, worldCentre, minX, maxX, minZ, maxZ);
        GenerateSwampTrees(terrains, container.transform, random, worldCentre, minX, maxX, minZ, maxZ);

        UpdateChunkVisibility();
    }

    private void SpawnSnowEnvironment(Transform parent, Terrain[] terrains, Vector2 worldCentre)
    {
        SpawnSnowTreesByChunk(terrains, worldCentre);

        SpawnSnowRockClusters(terrains, worldCentre);
    }

    private void SpawnSnowRockClusters(Terrain[] terrains, Vector2 worldCentre)
    {
        if (snowRockPrefabs == null || snowRockPrefabs.Length == 0 || snowRockCount <= 0)
        {
            return;
        }

        System.Random random = DetailRandom(9427);

        float minX = float.PositiveInfinity;
        float minZ = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxZ = float.NegativeInfinity;

        foreach (Terrain terrain in terrains)
        {
            Vector3 origin = terrain.transform.position;
            Vector3 candidateSize = terrain.terrainData.size;

            minX = Mathf.Min(minX, origin.x);
            minZ = Mathf.Min(minZ, origin.z);
            maxX = Mathf.Max(maxX, origin.x + candidateSize.x);
            maxZ = Mathf.Max(maxZ, origin.z + candidateSize.z);
        }

        List<Vector2> clusterCentres = new List<Vector2>();
        List<Vector2> rockPositions = new List<Vector2>();

        int spawned = 0;
        int attempts = 0;
        int targetSnowRocks = DetailBudget(snowRockCount, 307);
        int maxAttempts = targetSnowRocks * 40;

        while (spawned < targetSnowRocks && attempts < maxAttempts)
        {
            attempts++;

            float centreX = Mathf.Lerp(minX, maxX, (float)random.NextDouble());
            float centreZ = Mathf.Lerp(minZ, maxZ, (float)random.NextDouble());

            Vector2 clusterCentre = new Vector2(centreX, centreZ);

            float worldDistance = Vector2.Distance(clusterCentre, worldCentre);

            if (worldDistance < kingdomExclusionRadius)
            {
                continue;
            }

            biomeGenerator.GetBiomeBlend(centreX, centreZ, out float snow, out float plains, out float desert, out float swamp);

            if (snow < 0.85f)
            {
                continue;
            }

            bool tooCloseToCluster = false;

            foreach (Vector2 existingCentre in clusterCentres)
            {
                if (Vector2.Distance(clusterCentre, existingCentre) < 65f)
                {
                    tooCloseToCluster = true;
                    break;
                }
            }

            if (tooCloseToCluster)
            {
                continue;
            }

            Terrain centreTerrain = null;

            foreach (Terrain terrain in terrains)
            {
                Vector3 origin = terrain.transform.position;
                Vector3 candidateSize = terrain.terrainData.size;

                if (centreX >= origin.x && centreX <= origin.x + candidateSize.x && centreZ >= origin.z && centreZ <= origin.z + candidateSize.z)
                {
                    centreTerrain = terrain;
                    break;
                }
            }

            if (centreTerrain == null)
            {
                continue;
            }

            Vector3 centreOrigin = centreTerrain.transform.position;
            Vector3 centreTerrainSize = centreTerrain.terrainData.size;

            float centreU = Mathf.Clamp01((centreX - centreOrigin.x) / centreTerrainSize.x);
            float centreV = Mathf.Clamp01((centreZ - centreOrigin.z) / centreTerrainSize.z);
            float centreSlope = centreTerrain.terrainData.GetSteepness(centreU, centreV);

            float clusterChance = Mathf.Lerp(0.12f, 0.9f, Mathf.InverseLerp(3f, 30f, centreSlope));

            if ((float)random.NextDouble() > clusterChance)
            {
                continue;
            }

            int clusterSize = random.Next(2, 9);
            float clusterRadius = Mathf.Lerp(12f, 30f, (float)random.NextDouble());

            clusterCentres.Add(clusterCentre);

            for (int i = 0; i < clusterSize && spawned < targetSnowRocks; i++)
            {
                for (int placementAttempt = 0; placementAttempt < 25; placementAttempt++)
                {
                    float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                    float distance = Mathf.Sqrt((float)random.NextDouble()) * clusterRadius;

                    float x = centreX + Mathf.Cos(angle) * distance;
                    float z = centreZ + Mathf.Sin(angle) * distance;

                    Vector2 point = new Vector2(x, z);

                    if (Vector2.Distance(point, worldCentre) < kingdomExclusionRadius)
                    {
                        continue;
                    }

                    biomeGenerator.GetBiomeBlend(x, z, out float pointSnow, out float pointPlains, out float pointDesert, out float pointSwamp);

                    if (pointSnow < 0.85f)
                    {
                        continue;
                    }

                    bool tooClose = false;

                    foreach (Vector2 rockPosition in rockPositions)
                    {
                        if (Vector2.Distance(point, rockPosition) < snowRockSpacing)
                        {
                            tooClose = true;
                            break;
                        }
                    }

                    if (tooClose)
                    {
                        continue;
                    }

                    foreach (Vector2 treePosition in snowTreePositions)
                    {
                        if (Vector2.Distance(point, treePosition) < 12f)
                        {
                            tooClose = true;
                            break;
                        }
                    }

                    if (tooClose)
                    {
                        continue;
                    }

                    Terrain currentTerrain = null;

                    foreach (Terrain terrain in terrains)
                    {
                        Vector3 origin = terrain.transform.position;
                        Vector3 candidateSize = terrain.terrainData.size;

                        if (x >= origin.x && x <= origin.x + candidateSize.x && z >= origin.z && z <= origin.z + candidateSize.z)
                        {
                            currentTerrain = terrain;
                            break;
                        }
                    }

                    if (currentTerrain == null)
                    {
                        continue;
                    }

                    Vector3 terrainOrigin = currentTerrain.transform.position;
                    Vector3 terrainSize = currentTerrain.terrainData.size;

                    float u = Mathf.Clamp01((x - terrainOrigin.x) / terrainSize.x);
                    float v = Mathf.Clamp01((z - terrainOrigin.z) / terrainSize.z);
                    float slope = currentTerrain.terrainData.GetSteepness(u, v);

                    if (slope > 42f)
                    {
                        continue;
                    }

                    float y = currentTerrain.SampleHeight(new Vector3(x, 0f, z)) + terrainOrigin.y;

                    GameObject prefab = snowRockPrefabs[random.Next(snowRockPrefabs.Length)];

                    if (prefab == null)
                    {
                        continue;
                    }

                    GameObject instance = Instantiate(prefab, new Vector3(x, y, z), Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), GetVegetationParent(x, z, false));

                    float scale = Mathf.Lerp(4f, 7f, (float)random.NextDouble());
                    instance.transform.localScale *= scale;

                    rockPositions.Add(point);
                    spawned++;
                    break;
                }
            }
        }
    }

    private void SpawnSnowTreesByChunk(Terrain[] terrains, Vector2 worldCentre)
    {
        snowTreePositions.Clear();
        if (snowTreePrefabs == null || snowTreePrefabs.Length == 0)
        {
            return;
        }

        float minX = float.PositiveInfinity;
        float minZ = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxZ = float.NegativeInfinity;

        foreach (Terrain terrain in terrains)
        {
            Vector3 origin = terrain.transform.position;
            Vector3 terrainSize = terrain.terrainData.size;

            minX = Mathf.Min(minX, origin.x);
            minZ = Mathf.Min(minZ, origin.z);
            maxX = Mathf.Max(maxX, origin.x + terrainSize.x);
            maxZ = Mathf.Max(maxZ, origin.z + terrainSize.z);
        }

        float size = Mathf.Max(1f, chunkSize);

        int minChunkX = Mathf.FloorToInt(minX / size);
        int maxChunkX = Mathf.CeilToInt(maxX / size);
        int minChunkZ = Mathf.FloorToInt(minZ / size);
        int maxChunkZ = Mathf.CeilToInt(maxZ / size);

        List<Vector2> placedPositions = new List<Vector2>();

        for (int chunkX = minChunkX; chunkX < maxChunkX; chunkX++)
        {
            for (int chunkZ = minChunkZ; chunkZ < maxChunkZ; chunkZ++)
            {
                float startX = Mathf.Max(minX, chunkX * size);
                float endX = Mathf.Min(maxX, (chunkX + 1) * size);
                float startZ = Mathf.Max(minZ, chunkZ * size);
                float endZ = Mathf.Min(maxZ, (chunkZ + 1) * size);

                float centreX = (startX + endX) * 0.5f;
                float centreZ = (startZ + endZ) * 0.5f;

                bool containsSnow = false;

                for (int sample = 0; sample < 5; sample++)
                {
                    float sampleX = sample == 0 ? centreX : sample == 1 || sample == 3 ? Mathf.Lerp(startX, endX, 0.15f) : Mathf.Lerp(startX, endX, 0.85f);
                    float sampleZ = sample == 0 ? centreZ : sample == 1 || sample == 2 ? Mathf.Lerp(startZ, endZ, 0.15f) : Mathf.Lerp(startZ, endZ, 0.85f);

                    biomeGenerator.GetBiomeBlend(sampleX, sampleZ, out float snow, out float plains, out float desert, out float swamp);

                    if (snow >= 0.85f)
                    {
                        containsSnow = true;
                        break;
                    }
                }

                if (!containsSnow)
                {
                    continue;
                }

                float forestNoise = Mathf.PerlinNoise(centreX * snowForestNoiseScale + biomeGenerator.seed * 0.131f + 241f, centreZ * snowForestNoiseScale + biomeGenerator.seed * 0.217f + 617f);

                float forestDensity = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(snowForestThreshold - 0.1f, snowForestThreshold + 0.2f, forestNoise));
                int targetTrees = Mathf.RoundToInt(Mathf.Lerp(2f, 45f, forestDensity));

                System.Random random = new System.Random(unchecked(biomeGenerator.seed + chunkX * 73856093 + chunkZ * 19349663 + 9427));

                int chunkSpawned = 0;
                int attempts = 0;
                int maxAttempts = targetTrees * 60;

                while (chunkSpawned < targetTrees && attempts < maxAttempts)
                {
                    attempts++;

                    float x = Mathf.Lerp(startX, endX, (float)random.NextDouble());
                    float z = Mathf.Lerp(startZ, endZ, (float)random.NextDouble());

                    Vector2 point = new Vector2(x, z);
                    float centreDistance = Vector2.Distance(point, worldCentre);

                    if (centreDistance < kingdomExclusionRadius)
                    {
                        continue;
                    }

                    biomeGenerator.GetBiomeBlend(x, z, out float snow, out float plains, out float desert, out float swamp);

                    if (snow < 0.85f || biomeGenerator.IsInsidePlainsBossArena(x, z))
                    {
                        continue;
                    }

                    Terrain currentTerrain = null;

                    foreach (Terrain terrain in terrains)
                    {
                        Vector3 origin = terrain.transform.position;
                        Vector3 candidateSize = terrain.terrainData.size;

                        if (x >= origin.x && x <= origin.x + candidateSize.x && z >= origin.z && z <= origin.z + candidateSize.z)
                        {
                            currentTerrain = terrain;
                            break;
                        }
                    }

                    if (currentTerrain == null)
                    {
                        continue;
                    }

                    Vector3 terrainOrigin = currentTerrain.transform.position;
                    Vector3 terrainSize = currentTerrain.terrainData.size;

                    float u = Mathf.Clamp01((x - terrainOrigin.x) / terrainSize.x);
                    float v = Mathf.Clamp01((z - terrainOrigin.z) / terrainSize.z);

                    float slope = currentTerrain.terrainData.GetSteepness(u, v);
                    float y = currentTerrain.SampleHeight(new Vector3(x, 0f, z)) + terrainOrigin.y;
                    float elevation = y - terrainOrigin.y;

                    if (slope > snowMaximumSlope || elevation > snowTreeLineHeight)
                    {
                        continue;
                    }

                    bool tooClose = false;

                    foreach (Vector2 placed in placedPositions)
                    {
                        if (Vector2.Distance(point, placed) < snowTreeSpacing)
                        {
                            tooClose = true;
                            break;
                        }
                    }

                    if (tooClose)
                    {
                        continue;
                    }

                    GameObject prefab = snowTreePrefabs[random.Next(snowTreePrefabs.Length)];

                    if (prefab == null)
                    {
                        continue;
                    }

                    GameObject instance = Instantiate(prefab, new Vector3(x, y, z), Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), GetVegetationParent(x, z, true));

                    float scale;
                    float heightMultiplier;

                    if (random.NextDouble() < 0.03)
                    {
                        scale = Mathf.Lerp(5f, 7f, (float)random.NextDouble());
                        heightMultiplier = Mathf.Lerp(1.3f, 1.7f, (float)random.NextDouble());
                    }
                    else
                    {
                        scale = Mathf.Lerp(6f, 20f, (float)random.NextDouble());
                        heightMultiplier = Mathf.Lerp(1f, 1.6f, (float)random.NextDouble());
                    }

                    instance.transform.localScale = Vector3.Scale(instance.transform.localScale, new Vector3(scale, scale * heightMultiplier, scale));

                    placedPositions.Add(point);
                    snowTreePositions.Add(point);
                    chunkSpawned++;
                }
            }
        }
    }

    private void SpawnDesertEnvironment(Transform parent, Terrain[] terrains, Vector2 worldCentre)
    {
        SpawnDesertCactusClusters(terrains, worldCentre);
        SpawnDesertRocks(terrains, worldCentre, desertRockPrefabs,
            DetailBudget(desertRockCount, 503), desertRockSpacing);
    }

    private void SpawnDesertCactusClusters(Terrain[] terrains, Vector2 worldCentre)
    {
        if (cactusPrefabs == null || cactusPrefabs.Length == 0 || cactusCount <= 0)
        {
            return;
        }

        System.Random random = DetailRandom(12037);

        float minX = float.PositiveInfinity;
        float minZ = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxZ = float.NegativeInfinity;

        foreach (Terrain terrain in terrains)
        {
            Vector3 origin = terrain.transform.position;
            Vector3 candidateSize = terrain.terrainData.size;

            minX = Mathf.Min(minX, origin.x);
            minZ = Mathf.Min(minZ, origin.z);
            maxX = Mathf.Max(maxX, origin.x + candidateSize.x);
            maxZ = Mathf.Max(maxZ, origin.z + candidateSize.z);
        }

        float size = Mathf.Max(1f, chunkSize);

        int minChunkX = Mathf.FloorToInt(minX / size);
        int maxChunkX = Mathf.CeilToInt(maxX / size);
        int minChunkZ = Mathf.FloorToInt(minZ / size);
        int maxChunkZ = Mathf.CeilToInt(maxZ / size);

        List<Vector2> cactusPositions = new List<Vector2>();
        int totalSpawned = 0;
        int targetCacti = DetailBudget(cactusCount, 601);

        for (int chunkX = minChunkX; chunkX < maxChunkX; chunkX++)
        {
            for (int chunkZ = minChunkZ; chunkZ < maxChunkZ; chunkZ++)
            {
                float startX = Mathf.Max(minX, chunkX * size);
                float endX = Mathf.Min(maxX, (chunkX + 1) * size);
                float startZ = Mathf.Max(minZ, chunkZ * size);
                float endZ = Mathf.Min(maxZ, (chunkZ + 1) * size);

                if (startX >= endX || startZ >= endZ)
                {
                    continue;
                }

                float centreX = (startX + endX) * 0.5f;
                float centreZ = (startZ + endZ) * 0.5f;

                float noise = Mathf.PerlinNoise(centreX * desertNoiseScale + biomeGenerator.seed * 0.137f + 173f, centreZ * desertNoiseScale + biomeGenerator.seed * 0.293f + 291f);

                float density = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.72f, noise));

                int clusters = random.Next(0, 5);

                if ((float)random.NextDouble() > Mathf.Lerp(0.15f, 0.9f, density))
                {
                    clusters = 0;
                }

                for (int cluster = 0; cluster < clusters && totalSpawned < targetCacti; cluster++)
                {
                    float groupX = Mathf.Lerp(startX, endX, (float)random.NextDouble());
                    float groupZ = Mathf.Lerp(startZ, endZ, (float)random.NextDouble());

                    biomeGenerator.GetBiomeBlend(groupX, groupZ, out float snow, out float plains, out float desert, out float swamp);

                    if (desert < 0.85f)
                    {
                        continue;
                    }

                    int groupSize = random.Next(1, 12);
                    float groupRadius = Mathf.Lerp(8f, 45f, (float)random.NextDouble());

                    for (int i = 0; i < groupSize && totalSpawned < targetCacti; i++)
                    {
                        for (int attempt = 0; attempt < 20; attempt++)
                        {
                            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                            float distance = Mathf.Pow((float)random.NextDouble(), 1.5f) * groupRadius;

                            float x = groupX + Mathf.Cos(angle) * distance;
                            float z = groupZ + Mathf.Sin(angle) * distance;

                            if (x < startX || x >= endX || z < startZ || z >= endZ)
                            {
                                continue;
                            }

                            Vector2 point = new Vector2(x, z);
                            float centreDistance = Vector2.Distance(point, worldCentre);

                            if (centreDistance < kingdomExclusionRadius)
                            {
                                continue;
                            }

                            biomeGenerator.GetBiomeBlend(x, z, out float pointSnow, out float pointPlains, out float pointDesert, out float pointSwamp);

                            if (pointDesert < 0.85f || biomeGenerator.IsInsidePlainsBossArena(x, z))
                            {
                                continue;
                            }

                            bool tooClose = false;

                            foreach (Vector2 placed in cactusPositions)
                            {
                                if (Vector2.Distance(point, placed) < cactusSpacing)
                                {
                                    tooClose = true;
                                    break;
                                }
                            }

                            if (tooClose)
                            {
                                continue;
                            }

                            Terrain currentTerrain = null;

                            foreach (Terrain terrain in terrains)
                            {
                                Vector3 origin = terrain.transform.position;
                                Vector3 candidateSize = terrain.terrainData.size;

                                if (x >= origin.x && x <= origin.x + candidateSize.x && z >= origin.z && z <= origin.z + candidateSize.z)
                                {
                                    currentTerrain = terrain;
                                    break;
                                }
                            }

                            if (currentTerrain == null)
                            {
                                continue;
                            }

                            Vector3 terrainOrigin = currentTerrain.transform.position;
                            Vector3 terrainSize = currentTerrain.terrainData.size;

                            float u = Mathf.Clamp01((x - terrainOrigin.x) / terrainSize.x);
                            float v = Mathf.Clamp01((z - terrainOrigin.z) / terrainSize.z);

                            float slope = currentTerrain.terrainData.GetSteepness(u, v);

                            if (slope > desertMaximumSlope)
                            {
                                continue;
                            }

                            float y = currentTerrain.SampleHeight(new Vector3(x, 0f, z)) + terrainOrigin.y;

                            GameObject prefab = cactusPrefabs[random.Next(cactusPrefabs.Length)];

                            if (prefab == null)
                            {
                                continue;
                            }

                            GameObject instance = Instantiate(prefab, new Vector3(x, y, z), Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), GetVegetationParent(x, z, false));

                            float scale = Mathf.Lerp(2.5f, 4f, (float)random.NextDouble());
                            instance.transform.localScale *= scale;

                            cactusPositions.Add(point);
                            totalSpawned++;
                            break;
                        }
                    }
                }
            }
        }
    }

    private void SpawnDesertRocks(Terrain[] terrains, Vector2 worldCentre,
        GameObject[] prefabs, int targetCount, float minimumSpacing)
    {
        if (prefabs == null || prefabs.Length == 0 || targetCount <= 0)
        {
            return;
        }

        System.Random random = DetailRandom(27875);

        float minX = float.PositiveInfinity;
        float minZ = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxZ = float.NegativeInfinity;

        foreach (Terrain terrain in terrains)
        {
            Vector3 origin = terrain.transform.position;
            Vector3 candidateSize = terrain.terrainData.size;

            minX = Mathf.Min(minX, origin.x);
            minZ = Mathf.Min(minZ, origin.z);
            maxX = Mathf.Max(maxX, origin.x + candidateSize.x);
            maxZ = Mathf.Max(maxZ, origin.z + candidateSize.z);
        }

        List<Vector2> clusterCentres = new List<Vector2>();
        List<Vector2> placedPositions = new List<Vector2>();

        int spawned = 0;
        int attempts = 0;
        int maxAttempts = targetCount * 40;

        while (spawned < targetCount && attempts < maxAttempts)
        {
            attempts++;

            float centreX = Mathf.Lerp(minX, maxX, (float)random.NextDouble());
            float centreZ = Mathf.Lerp(minZ, maxZ, (float)random.NextDouble());

            Vector2 clusterCentre = new Vector2(centreX, centreZ);
            float centreDistance = Vector2.Distance(clusterCentre, worldCentre);

            if (centreDistance < kingdomExclusionRadius)
            {
                continue;
            }

            biomeGenerator.GetBiomeBlend(centreX, centreZ, out float snow, out float plains, out float desert, out float swamp);

            if (desert < 0.85f || biomeGenerator.IsInsidePlainsBossArena(centreX, centreZ))
            {
                continue;
            }

            bool nearCluster = false;

            foreach (Vector2 existingCentre in clusterCentres)
            {
                if (Vector2.Distance(clusterCentre, existingCentre) < 130f)
                {
                    nearCluster = true;
                    break;
                }
            }

            if (nearCluster)
            {
                continue;
            }

            Terrain centreTerrain = null;

            foreach (Terrain terrain in terrains)
            {
                Vector3 origin = terrain.transform.position;
                Vector3 candidateSize = terrain.terrainData.size;

                if (centreX >= origin.x && centreX <= origin.x + candidateSize.x && centreZ >= origin.z && centreZ <= origin.z + candidateSize.z)
                {
                    centreTerrain = terrain;
                    break;
                }
            }

            if (centreTerrain == null)
            {
                continue;
            }

            Vector3 centreOrigin = centreTerrain.transform.position;
            Vector3 centreSize = centreTerrain.terrainData.size;

            float centreU = Mathf.Clamp01((centreX - centreOrigin.x) / centreSize.x);
            float centreV = Mathf.Clamp01((centreZ - centreOrigin.z) / centreSize.z);
            float centreSlope = centreTerrain.terrainData.GetSteepness(centreU, centreV);

            float patchNoise = Mathf.PerlinNoise(centreX * 0.0018f + biomeGenerator.seed * 0.17f, centreZ * 0.0018f + biomeGenerator.seed * 0.23f);

            float clusterChance = Mathf.Lerp(0.08f, 0.85f, Mathf.InverseLerp(2f, 25f, centreSlope));
            clusterChance *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, patchNoise));

            if ((float)random.NextDouble() > clusterChance)
            {
                continue;
            }

            int clusterSize = random.Next(1, 10);
            float clusterRadius = Mathf.Lerp(10f, 55f, (float)random.NextDouble());

            int clusterSpawned = 0;

            for (int i = 0; i < clusterSize && spawned < targetCount; i++)
            {
                for (int placementAttempt = 0; placementAttempt < 25; placementAttempt++)
                {
                    float angle = (float)random.NextDouble() * Mathf.PI * 2f;

                    float distance = Mathf.Pow((float)random.NextDouble(), 1.5f) * clusterRadius;

                    float stretchX = Mathf.Lerp(0.6f, 1.5f, (float)random.NextDouble());
                    float stretchZ = Mathf.Lerp(0.6f, 1.5f, (float)random.NextDouble());

                    float x = centreX + Mathf.Cos(angle) * distance * stretchX;
                    float z = centreZ + Mathf.Sin(angle) * distance * stretchZ;

                    Vector2 point = new Vector2(x, z);
                    float worldDistance = Vector2.Distance(point, worldCentre);

                    if (worldDistance < kingdomExclusionRadius)
                    {
                        continue;
                    }

                    biomeGenerator.GetBiomeBlend(x, z, out float pointSnow, out float pointPlains, out float pointDesert, out float pointSwamp);

                    if (pointDesert < 0.85f || biomeGenerator.IsInsidePlainsBossArena(x, z))
                    {
                        continue;
                    }

                    bool tooClose = false;

                    foreach (Vector2 placed in placedPositions)
                    {
                        if (Vector2.Distance(point, placed) < minimumSpacing)
                        {
                            tooClose = true;
                            break;
                        }
                    }

                    if (tooClose)
                    {
                        continue;
                    }

                    Terrain currentTerrain = null;

                    foreach (Terrain terrain in terrains)
                    {
                        Vector3 origin = terrain.transform.position;
                        Vector3 candidateSize = terrain.terrainData.size;

                        if (x >= origin.x && x <= origin.x + candidateSize.x && z >= origin.z && z <= origin.z + candidateSize.z)
                        {
                            currentTerrain = terrain;
                            break;
                        }
                    }

                    if (currentTerrain == null)
                    {
                        continue;
                    }

                    Vector3 terrainOrigin = currentTerrain.transform.position;
                    Vector3 terrainSize = currentTerrain.terrainData.size;

                    float u = Mathf.Clamp01((x - terrainOrigin.x) / terrainSize.x);
                    float v = Mathf.Clamp01((z - terrainOrigin.z) / terrainSize.z);
                    float slope = currentTerrain.terrainData.GetSteepness(u, v);

                    if (slope > 38f)
                    {
                        continue;
                    }

                    float y = currentTerrain.SampleHeight(new Vector3(x, 0f, z)) + terrainOrigin.y;

                    GameObject prefab = prefabs[random.Next(prefabs.Length)];

                    if (prefab == null)
                    {
                        continue;
                    }

                    GameObject instance = Instantiate(prefab, new Vector3(x, y, z), Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), GetVegetationParent(x, z, false));

                    float scale = Mathf.Lerp(4f, 6f, (float)random.NextDouble());
                    instance.transform.localScale *= scale;

                    placedPositions.Add(point);
                    spawned++;
                    clusterSpawned++;
                    break;
                }
            }

            if (clusterSpawned > 0)
            {
                clusterCentres.Add(clusterCentre);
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
        crashCentre = new Vector2(ship.x, ship.z);
        landing = new Vector2(spawn.x, spawn.z);
        crashClearance = source.CrashSpawn.ShipFootprint + 5f;
        runtimeRadius = radius;
    }

    private bool AllowsPlainsDetail(Vector2 p)
    {
        if (!streaming || (p - biomeGenerator.WorldCentre).sqrMagnitude >
            runtimeRadius * runtimeRadius || (p - biomeGenerator.WorldCentre).sqrMagnitude <
            kingdomExclusionRadius * kingdomExclusionRadius) return false;
        if ((p - crashCentre).sqrMagnitude < crashClearance * crashClearance ||
            (p - landing).sqrMagnitude < 25f || biomeGenerator.IsInsidePlainsBossArena(p.x, p.y)) return false;
        return !(biomeGenerator.SnowCave && biomeGenerator.SnowCave.InApproach(p)) &&
            !biomeGenerator.InShrineClearing(p) && !biomeGenerator.InsideVillageClearing(p)
            && !biomeGenerator.InsideSwampTreeClearing(p);
    }

    private void ClearReservedGround(Transform group)
    {
        foreach (Transform item in group)
        {
            Vector2 p = new Vector2(item.position.x, item.position.z);
            if (Vector2.Distance(p, crashCentre) < crashClearance
                || Vector2.Distance(p, landing) < 5f
                || Vector2.Distance(p, biomeGenerator.WorldCentre) > runtimeRadius
                || biomeGenerator.SnowCave.InApproach(p)
                || biomeGenerator.InShrineClearing(p)
                || (biomeGenerator.HasStormShrines && (p - biomeGenerator.SummitXZ).sqrMagnitude < 130f * 130f)
                || biomeGenerator.InsideVillageClearing(p)
                || biomeGenerator.InsideSwampTreeClearing(p))
            {
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }
        }
    }

    public void BeginEnvironmentStreaming()
    {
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
        Vector3 origin = tile.transform.position;
        Vector3 size = tile.terrainData.size;

        float minX = origin.x;
        float maxX = origin.x + size.x;
        float minZ = origin.z;
        float maxZ = origin.z + size.z;

        int treeSeed = unchecked(
            biomeGenerator.seed
            + key.x * 73856093
            + key.y * 19349663
            + 8421
        );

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
            SpawnPlainsTrees(terrains, worldCentre, random, minX, maxX, minZ, maxZ);

            SpawnSnowTreesByChunk(terrains, worldCentre);

            GenerateSwampTrees(terrains, trees.transform, random, worldCentre, minX, maxX, minZ, maxZ);

            PlainsRockScatter.Spawn(
                terrains, worldCentre, DetailRandom(1009), rockPrefabs,
                DetailBudget(rockCount, 101), biomeGenerator,
                plainsTreePositions, kingdomExclusionRadius, GetVegetationParent
            );
            SpawnSnowRockClusters(terrains, worldCentre);
            SpawnDesertEnvironment(details.transform, terrains, worldCentre);
            GenerateSwampReeds(
                terrains, details.transform, DetailRandom(3011), worldCentre,
                minX, maxX, minZ, maxZ
            );
            ClearReservedGround(trees.transform);
            ClearReservedGround(details.transform);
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

    private void GenerateSwampReeds(Terrain[] terrains, Transform parent, System.Random random, Vector2 worldCentre, float minX, float maxX, float minZ, float maxZ)
    {
        if (swampReedPrefabs == null || swampReedPrefabs.Length == 0)
        {
            return;
        }

        List<Vector2> placed = new List<Vector2>();

        int spawned = 0;
        int attempts = 0;
        int targetReeds = DetailBudget(swampReedCount, 701);
        int maxAttempts = targetReeds * 60;

        while (spawned < targetReeds && attempts < maxAttempts)
        {
            attempts++;

            float x = Mathf.Lerp(minX, maxX, (float)random.NextDouble());
            float z = Mathf.Lerp(minZ, maxZ, (float)random.NextDouble());
            Vector2 point = new Vector2(x, z);

            if (Vector2.Distance(point, worldCentre) < kingdomExclusionRadius)
            {
                continue;
            }

            biomeGenerator.GetBiomeBlend(x, z, out float snow, out float plains, out float desert, out float swamp);

            if (swamp < 0.8f)
            {
                continue;
            }

            float waterMask = biomeGenerator.GetSwampWaterMask(x, z);

            if (waterMask < swampReedMinWaterMask || waterMask > swampReedMaxWaterMask)
            {
                continue;
            }

            bool tooClose = false;

            foreach (Vector2 p in placed)
            {
                if (Vector2.Distance(point, p) < swampReedSpacing)
                {
                    tooClose = true;
                    break;
                }
            }

            if (tooClose)
            {
                continue;
            }

            Terrain currentTerrain = GetTerrainAtPosition(terrains, x, z);

            if (currentTerrain == null)
            {
                continue;
            }

            Vector3 terrainOrigin = currentTerrain.transform.position;
            Vector3 terrainSize = currentTerrain.terrainData.size;

            float u = Mathf.Clamp01((x - terrainOrigin.x) / terrainSize.x);
            float v = Mathf.Clamp01((z - terrainOrigin.z) / terrainSize.z);

            if (currentTerrain.terrainData.GetSteepness(u, v) > maximumSlope)
            {
                continue;
            }

            float y = currentTerrain.SampleHeight(new Vector3(x, 0f, z)) + terrainOrigin.y + 0.3f;

            GameObject prefab = swampReedPrefabs[random.Next(swampReedPrefabs.Length)];

            if (prefab == null)
            {
                continue;
            }

            GameObject reed = Instantiate(prefab, new Vector3(x, y, z), Quaternion.identity, parent);
            reed.transform.Rotate(0f, (float)random.NextDouble() * 360f, 0f);

            float scale = Mathf.Lerp(swampReedScaleMin, swampReedScaleMax, (float)random.NextDouble());
            reed.transform.localScale *= scale;

            placed.Add(point);
            spawned++;
        }
    }

    private void GenerateSwampTrees(Terrain[] terrains, Transform parent, System.Random random, Vector2 worldCentre, float minX, float maxX, float minZ, float maxZ)
    {
        if (swampTreePrefabs == null || swampTreePrefabs.Length == 0 || swampTreesPerChunk <= 0)
        {
            return;
        }

        float size = Mathf.Max(1f, chunkSize);

        int minChunkX = Mathf.FloorToInt(minX / size);
        int maxChunkX = Mathf.CeilToInt(maxX / size);
        int minChunkZ = Mathf.FloorToInt(minZ / size);
        int maxChunkZ = Mathf.CeilToInt(maxZ / size);

        List<Vector2> placedPositions = new List<Vector2>();

        for (int chunkX = minChunkX; chunkX < maxChunkX; chunkX++)
        {
            for (int chunkZ = minChunkZ; chunkZ < maxChunkZ; chunkZ++)
            {
                float startX = Mathf.Max(minX, chunkX * size);
                float endX = Mathf.Min(maxX, (chunkX + 1) * size);
                float startZ = Mathf.Max(minZ, chunkZ * size);
                float endZ = Mathf.Min(maxZ, (chunkZ + 1) * size);

                if (startX >= endX || startZ >= endZ)
                {
                    continue;
                }

                System.Random chunkRandom = new System.Random(unchecked(biomeGenerator.seed + chunkX * 73856093 + chunkZ * 19349663 + 27617));

                float areaFraction = (endX - startX) * (endZ - startZ) / (size * size);
                float expectedCount = swampTreesPerChunk * areaFraction;
                int targetCount = Mathf.FloorToInt(expectedCount);

                if (chunkRandom.NextDouble() < expectedCount - targetCount)
                {
                    targetCount++;
                }

                int spawned = 0;
                int attempts = 0;
                int maxAttempts = targetCount * 250;

                while (spawned < targetCount && attempts < maxAttempts)
                {
                    attempts++;

                    float x = Mathf.Lerp(startX, endX, (float)chunkRandom.NextDouble());
                    float z = Mathf.Lerp(startZ, endZ, (float)chunkRandom.NextDouble());

                    Vector2 point = new Vector2(x, z);

                    if (Vector2.Distance(point, worldCentre) < kingdomExclusionRadius)
                    {
                        continue;
                    }

                    biomeGenerator.GetBiomeBlend(x, z, out float snow, out float plains, out float desert, out float swamp);

                    if (swamp < 0.82f)
                    {
                        continue;
                    }

                    float spawnChance = GetDistantSwampTreeChance(x, z);

                    if ((float)chunkRandom.NextDouble() > spawnChance)
                    {
                        continue;
                    }

                    bool tooClose = false;

                    foreach (Vector2 placed in placedPositions)
                    {
                        if ((point - placed).sqrMagnitude < swampTreeSpacing * swampTreeSpacing)
                        {
                            tooClose = true;
                            break;
                        }
                    }

                    if (tooClose)
                    {
                        continue;
                    }

                    Terrain currentTerrain = GetTerrainAtPosition(terrains, x, z);

                    if (currentTerrain == null)
                    {
                        continue;
                    }

                    Vector3 terrainOrigin = currentTerrain.transform.position;
                    Vector3 terrainSize = currentTerrain.terrainData.size;

                    float u = Mathf.Clamp01((x - terrainOrigin.x) / terrainSize.x);
                    float v = Mathf.Clamp01((z - terrainOrigin.z) / terrainSize.z);

                    if (currentTerrain.terrainData.GetSteepness(u, v) > maximumSlope)
                    {
                        continue;
                    }

                    float y = currentTerrain.SampleHeight(new Vector3(x, 0f, z)) + terrainOrigin.y;

                    if (float.IsNaN(y) || float.IsInfinity(y))
                    {
                        continue;
                    }

                    GameObject prefab = swampTreePrefabs[chunkRandom.Next(swampTreePrefabs.Length)];

                    if (prefab == null)
                    {
                        continue;
                    }

                    GameObject tree = Instantiate(prefab, new Vector3(x, y, z), Quaternion.Euler(0f, (float)chunkRandom.NextDouble() * 360f, 0f), GetVegetationParent(x, z, true));

                    float scale = Mathf.Lerp(swampTreeScaleMin, swampTreeScaleMax, (float)chunkRandom.NextDouble());
                    tree.transform.localScale *= scale;

                    placedPositions.Add(point);
                    spawned++;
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

    // A single deterministic centre for each full world cell, including split tiles.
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
        float noise = Mathf.PerlinNoise(x * snowForestNoiseScale + biomeGenerator.seed * 0.131f + 241f, z * snowForestNoiseScale + biomeGenerator.seed * 0.217f + 617f);

        float density = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(snowForestThreshold - 0.1f, snowForestThreshold + 0.2f, noise));

        return Mathf.RoundToInt(Mathf.Lerp(2f, 45f, density));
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
        float waterMask = biomeGenerator.GetSwampWaterMask(x, z);
        float waterChance = Mathf.Lerp(0.95f, 0.3f, waterMask);

        float clusterNoise = Mathf.PerlinNoise(x * 0.003f + biomeGenerator.seed * 0.19f + 211f, z * 0.003f + biomeGenerator.seed * 0.27f + 509f);
        float clusterDensity = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, clusterNoise));
        float treeChance = Mathf.Lerp(0.2f, 0.85f, clusterDensity);

        return waterChance * treeChance;
    }

    public float GetDistantSwampTreeSpacing()
    {
        return swampTreeSpacing;
    }

    public Vector2 GetDistantSwampTreeScale()
    {
        return new Vector2(swampTreeScaleMin, swampTreeScaleMax);
    }
}

