using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ProceduralBiomeGenerator : MonoBehaviour
{
    [Header("World Generation")]
    [SerializeField] private ProceduralEnvironmentSpawner environmentSpawner;
    [SerializeField] private DistantTerrainGenerator distantTerrainGenerator;
    [SerializeField] private ProceduralSwampWater swampWaterGenerator;
    [SerializeField] private ProceduralSnowCave snowCaveGenerator;
    [SerializeField] private ProceduralCrashSpawn crashSpawn;

    public ProceduralEnvironmentSpawner EnvironmentSpawner => environmentSpawner;
    public ProceduralSwampWater Water => swampWaterGenerator;
    public DistantTerrainGenerator Distant => distantTerrainGenerator;
    public bool RandomSeedOnPlay => randomSeedOnPlay;
    [SerializeField] private bool randomSeedOnPlay = true;

    private Vector3[] stormShrines;
    public Vector2 SummitXZ => plainsCliffCentre;
    public bool HasStormShrines => stormShrines != null;

    public bool InShrineClearing(Vector2 p)
    {
        if (stormShrines == null) return false;
        foreach (Vector3 s in stormShrines)
        {
            float dx = s.x - p.x, dz = s.z - p.y;
            if (dx * dx + dz * dz < 144f) return true;
        }
        return false;
    }

    public bool PreparePlaySeed(int selectedSeed)
    {
        swampTreePlanned = false;
        VillagePlanned = false;
        seed = selectedSeed;
        samplingReady = false;
        stormShrines = null;
        if (!InitialiseWorldSampling()) return false;
        if (TryGetComponent(out PlainsGuardian guardian) && guardian.enabled)
            stormShrines = guardian.Plan(plainsCliffCentre, seed, plainsCliffRadius + plainsCliffEdgeWidth);
        return true;
    }

    public ProceduralCrashSpawn CrashSpawn => crashSpawn;
    public ProceduralSnowCave SnowCave => snowCaveGenerator;
    public Vector2 WorldCentre => worldCentre;

    [Header("Four Terrain Tiles")]
    public Terrain snowTerrain;
    public Terrain plainsTerrain;
    public Terrain desertTerrain;
    public Terrain swampTerrain;

    [Header("World Settings")]
    public int seed = 12345;

    [Header("Kingdom Clearing")]
    public float kingdomRadius = 80f;
    public float kingdomBlendWidth = 100f;
    public float kingdomHeight = 8f;

    [Header("Biome Terrain Layers")]
    public TerrainLayer snowLayer;
    public TerrainLayer plainsLayer;
    public TerrainLayer desertLayer;
    public TerrainLayer swampLayer;
    public TerrainLayer mudLayer;

    [Header("Snow Surface Layers")]
    public TerrainLayer iceLayer;
    public TerrainLayer snowRockLayer;

    [Header("Snow Surface Settings")]

    [Range(0f, 1f)]
    public float iceCoverage = 0.85f;

    public float iceNoiseScale = 0.006f;

    [Range(0f, 60f)]
    public float snowRockStartSlope = 24f;

    [Range(30f, 80f)]
    public float snowRockFullSlope = 48f;

    [Range(0f, 1f)]
    public float snowRockStrength = 0.95f;

    public float snowSummitStart = 420f;
    public float snowSummitEnd = 680f;

    [Header("Plains ground")]
    [Tooltip("Strength of woodland, dry grass and outcrop colours. Zero restores the original grass.")]
    [Range(0f, 1f)] public float plainsGroundBlend = 0.7f;

    [Header("Radial Biome Generation")]
    [Range(1f, 40f)] public float biomeAngleBlend = 12f;
    [Range(0f, 45f)] public float biomeAngleWarp = 25f;
    public float biomeAngleNoiseScale = 0.0018f;
    [Range(0f, 20f)] public float biomeAngleDetail = 8f;
    public float biomeAngleDetailScale = 0.005f;

    [Header("Mountain Terrain Layers")]
    public TerrainLayer rockLayer;

    [Header("Swamp Boss Tree")]
    [SerializeField] private GameObject swampBossTreePrefab;
    [SerializeField] private float swampTreeClearingRadius = 20f;
    [SerializeField] private float swampTreeBlendWidth = 25f;

    private Vector3 swampTreePosition;
    private bool swampTreePlanned;

    public Vector3 SwampTreePosition => swampTreePosition;
    public bool SwampTreePlanned => swampTreePlanned;

    [Header("Desert Village")]
    [SerializeField] private GameObject desertVillagePrefab;
    [SerializeField, Min(0f)] private float villagePadding = 6f;
    [SerializeField, Min(1f)] private float villageBlendWidth = 45f;
    [SerializeField, Min(0f)] private float villageVegetationMargin = 12f;
    [SerializeField] private float villageHeightOffset = 0f;

    private float villageFlatRadius;
    public float VillageFlatRadius => villageFlatRadius;
    private Vector3 villageAnchorOffset;
    private GameObject villageInstance;
    public bool VillagePlanned { get; private set; }
    public Vector3 VillagePosition { get; private set; }

    private bool MeasureVillage(float sampleStep)
    {
        Transform root = desertVillagePrefab.transform;
        Transform anchor = root.Find("DesertBossArena/ArenaCentre");
        if (!anchor)
        {
            Debug.LogError("[Village] Add DesertBossArena/ArenaCentre to the prefab at ground level.", this);
            return false;
        }

        villageAnchorOffset = anchor.position - root.position;
        float maxSquared = 0f;
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (renderer.transform.IsChildOf(anchor.parent)) continue;
            Bounds box = renderer.localBounds;
            Matrix4x4 matrix = renderer.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? box.min.x : box.max.x,
                    (i & 2) == 0 ? box.min.y : box.max.y,
                    (i & 4) == 0 ? box.min.z : box.max.z);
                Vector3 delta = matrix.MultiplyPoint3x4(corner) - anchor.position;
                maxSquared = Mathf.Max(maxSquared, delta.x * delta.x + delta.z * delta.z);
            }
        }
        if (maxSquared <= 0f)
        {
            Debug.LogError("[Village] No building meshes found outside DesertBossArena.", this);
            return false;
        }
        villageFlatRadius = Mathf.Sqrt(maxSquared) + villagePadding + 1.415f * sampleStep;
        return true;
    }

    private bool VillageIsDesert(Vector2 p)
    {
        GetBiomeBlend(p.x, p.y, out _, out _, out float desert, out _);
        return desert >= 0.995f;
    }

    private bool VillageSiteValid(Vector2 p, float outer)
    {
        if (IsNearPlainsBossMountain(p.x, p.y, outer) || !VillageIsDesert(p)) return false;
        if (swampTreePlanned && Vector2.Distance(p, new Vector2(swampTreePosition.x, swampTreePosition.z))
            < outer + swampTreeClearingRadius + swampTreeBlendWidth) return false;
        int rings = Mathf.Max(1, Mathf.CeilToInt(outer / 8f));
        for (int ring = rings; ring > 0; ring--)
        {
            float r = outer * ring / rings;
            int count = Mathf.Max(12, Mathf.CeilToInt(2f * Mathf.PI * r / 8f));
            for (int i = 0; i < count; i++)
            {
                float a = i * 2f * Mathf.PI / count;
                Vector2 sample = p + r * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                if (!VillageIsDesert(sample) || snowCaveGenerator.InApproach(sample)) return false;
            }
        }
        return true;
    }

    public bool PlanDesertVillage(float playable, int chunkSize, int resolution,
        Vector3 ship, Vector3 landingPoint, Vector3 cave, float shipSize)
    {
        VillagePlanned = false;
        if (!desertVillagePrefab)
        {
            Debug.LogWarning("[Village] Assign Desert Village Prefab on Procedural Biome Generator.", this);
            return false;
        }
        if (!MeasureVillage((float)chunkSize / (resolution - 1))) return false;
        float outer = villageFlatRadius + Mathf.Max(villageBlendWidth, villageVegetationMargin);
        var sites = new List<Vector2>();
        int limit = Mathf.CeilToInt(playable / chunkSize);
        for (int z = -limit; z < limit; z++)
            for (int x = -limit; x < limit; x++)
            {
                Vector2 offset = new Vector2(x + .5f, z + .5f) * chunkSize;
                float distance = offset.magnitude;
                if (distance + outer > playable || distance < kingdomRadius + kingdomBlendWidth + outer) continue;
                Vector2 p = worldCentre + offset;
                if (Vector2.Distance(p, new Vector2(ship.x, ship.z)) < outer + Mathf.Max(shipSize, 100f)
                    || Vector2.Distance(p, new Vector2(landingPoint.x, landingPoint.z)) < outer + 50f
                    || Vector2.Distance(p, new Vector2(cave.x, cave.z)) < outer + 250f) continue;
                sites.Add(p);
            }

        var rng = new System.Random(seed ^ 0x1D35E47);
        for (int i = sites.Count - 1; i >= 0; i--)
        {
            int j = rng.Next(i + 1);
            Vector2 p = sites[j];
            sites[j] = sites[i];
            if (!VillageSiteValid(p, outer)) continue;
            float h = SampleWorldHeight(p.x, p.y);
            if (float.IsNaN(h) || float.IsInfinity(h)) continue;
            VillagePosition = new Vector3(p.x, h, p.y);
            VillagePlanned = true;
            Debug.Log($"[Village] Seed {seed}, centre {VillagePosition}, flat radius {villageFlatRadius:F1}.", this);
            return true;
        }
        Debug.LogError($"[Village] No safe desert site for radius {outer:F1}. Check prefab scale, ArenaCentre and stray meshes.", this);
        return false;
    }

    private float FlattenVillage(float x, float z, float original)
    {
        Vector2 offset = new Vector2(x - VillagePosition.x, z - VillagePosition.z);
        float outer = villageFlatRadius + villageBlendWidth;
        if (offset.sqrMagnitude >= outer * outer) return original;
        float t = Mathf.InverseLerp(villageFlatRadius, outer, offset.magnitude);
        return Mathf.Lerp(VillagePosition.y - terrainBaseY, original, Mathf.SmoothStep(0f, 1f, t));
    }

    public bool InsideVillageClearing(Vector2 p)
    {
        if (!VillagePlanned) return false;
        float r = villageFlatRadius + villageVegetationMargin;
        return (p - new Vector2(VillagePosition.x, VillagePosition.z)).sqrMagnitude <= r * r;
    }

    public void SpawnDesertVillage(Terrain tile)
    {
        if (!VillagePlanned || !desertVillagePrefab || !tile) return;
        if (villageInstance && villageInstance.transform.parent == tile.transform) return;
        if (villageInstance)
        {
            villageInstance.SetActive(false);
            Destroy(villageInstance);
        }
        Vector3 ground = VillagePosition;
        ground.y = tile.SampleHeight(ground) + tile.transform.position.y + villageHeightOffset;
        villageInstance = Instantiate(desertVillagePrefab, ground - villageAnchorOffset,
            desertVillagePrefab.transform.localRotation);
        villageInstance.transform.SetParent(tile.transform, true);
        villageInstance.name = "GeneratedDesertVillage";
        villageInstance.SetActive(true);
        Debug.Log($"[Village] Loaded on {tile.name} at {ground}.", villageInstance);
    }

    private enum Biome
    {
        Snow,
        Plains,
        Desert,
        Swamp
    }
    private struct MountainPeak
    {
        public Vector2 position;
        public float radius;
        public float height;

        public MountainPeak(float u, float v, float radius, float height)
        {
            this.position = new Vector2(u, v);
            this.radius = radius;
            this.height = height;
        }
    }

    private static readonly MountainPeak[] MountainPeaks = {
        new MountainPeak(0.55f, 0.45f, 0.20f, 600f),
        new MountainPeak(0.75f, 0.75f, 0.24f, 850f),
        new MountainPeak(0.85f, 0.40f, 0.18f, 700f),
        new MountainPeak(0.50f, 0.85f, 0.15f, 420f),
        new MountainPeak(0.92f, 0.92f, 0.12f, 300f),
        new MountainPeak(0.12f, 1.24f, 0.19f, 560f),
        new MountainPeak(0.29f, 1.48f, 0.23f, 760f),
        new MountainPeak(0.63f, 1.30f, 0.17f, 490f),
        new MountainPeak(0.86f, 1.55f, 0.22f, 700f),
        new MountainPeak(1.17f, 1.23f, 0.18f, 530f),
        new MountainPeak(-0.16f, 1.51f, 0.19f, 610f),
    };

    private const int NoiseOffsetRange = 1000;
    private const float BiomeWarpFrequency = 0.003f;

    private const float SnowLowlandBase = 18f;
    private const float SnowLowlandNoiseHeight = 30f;
    private const float SnowLowlandHillHeight = 12f;
    private const float SnowDetailAmplitude = 45f;
    private const float SnowDetailFullStrengthHeight = 250f;

    private const float PeakBlendSharpness = 40f;
    private const float PeakBodyPower = 1.5f;
    private const float PeakWarpFrequency = 0.0025f;
    private const float PeakWarpStrength = 120f;
    private const float PeakMinRadiusScale = 0.75f;
    private const float PeakMaxRadiusScale = 1.35f;
    private const float PeakAngularNoiseScale = 1.7f;

    private const float RidgeBaseFrequency = 0.004f;
    private const int RidgeOctaves = 4;
    private const float RidgeLacunarity = 2.03f;
    private const float RidgeGain = 0.5f;
    private const float RidgeMinScale = 0.5f;
    private const float RidgeMaxScale = 1.3f;

    private const float MountainBorderFadeWidth = 150f;

    private const float PlainsLargeFrequency = 0.0012f;
    private const float PlainsMediumFrequency = 0.0035f;
    private const float PlainsSmallFrequency = 0.010f;
    private const float PlainsBase = 12f;
    private const float PlainsBaseVariation = 25f;
    private const float PlainsRollingHillHeight = 22f;
    private const float PlainsHillRegionFrequency = 0.0018f;
    private const float PlainsHillRegionStart = 0.52f;
    private const float PlainsHillRegionEnd = 0.75f;
    private const float PlainsLargerHillFrequency = 0.0025f;
    private const float PlainsLargerHillPower = 1.8f;
    private const float PlainsLargerHillHeight = 55f;
    private const float PlainsDetailAmplitude = 5f;
    private const float PlainsWarpStrength = 80f;
    private const float PlainsBorderFadeWidth = 200f;

    private const float DesertLargeFrequency = 0.0007f;
    private const float DesertBase = 15f;
    private const float DesertBaseVariation = 60f;
    private const float DesertMinHeight = 4f;
    private const float DesertFloorSoftness = 8f;
    private const float DesertBorderFadeWidth = 260f;

    private const float DesertHillFrequency = 0.0009f;
    private const int DesertHillOctaves = 3;
    private const float DesertHillGain = 0.5f;
    private const float DesertHillLacunarity = 2.1f;
    private const float DesertHillContrastLow = 0.2f;
    private const float DesertHillContrastHigh = 0.8f;
    private const float DesertHillWarpStrength = 140f;
    private const float DesertHillHeight = 100f;

    private const float DesertBasinFrequency = 0.002f;
    private const float DesertBasinStart = 0.55f;
    private const float DesertBasinEnd = 0.95f;
    private const float DesertBasinDepth = 22f;

    private const float DuneRegionFrequency = 0.0008f;
    private const float DuneRegionStart = 0.28f;
    private const float DuneRegionEnd = 0.62f;
    private const float DuneLargeFrequency = 0.0012f;
    private const float DuneLargeHeight = 120f;
    private const float DuneSmallFrequency = 0.0032f;
    private const float DuneSmallHeight = 22f;
    private const float DuneCrestFloor = 0.3f;
    private const float DuneSharpness = 1.2f;
    private const float DuneStretch = 0.35f;
    private const float DuneWarpStrength = 200f;
    private const float DuneWindAngleDegrees = 35f;

    private static readonly Vector2 DuneWindDirection = new Vector2(Mathf.Cos(DuneWindAngleDegrees * Mathf.Deg2Rad), Mathf.Sin(DuneWindAngleDegrees * Mathf.Deg2Rad));

    [Header("Swamp")]
    [SerializeField] private float swampWaterLevel = 10f;
    public float SwampWaterLevel => swampWaterLevel;

    private const float SwampBase = 13f;
    private const float SwampLargeHeight = 6f;

    private const float SwampMarshFrequency = 0.0025f;
    private const float SwampMarshHeightAboveWater = -0.6f;
    private const float SwampMarshStart = 0.35f;
    private const float SwampMarshEnd = 0.60f;

    private const float SwampMainCreekInnerWidth = 26f;
    private const float SwampMainCreekOuterWidth = 48f;

    private const float MudShoreFalloff = 4f;
    private const float MudShoreStrength = 0.95f;

    private const float SwampLargeFrequency = 0.0015f;
    private const float SwampMediumFrequency = 0.006f;
    private const float SwampDetailFrequency = 0.02f;
    private const float SwampMediumHeight = 3f;
    private const float SwampDepressionFrequency = 0.0035f;
    private const float SwampDepressionStart = 0.42f;
    private const float SwampDepressionEnd = 0.65f;
    private const float SwampDepressionDepth = 7f;
    private const float SwampRaisedGroundFrequency = 0.0045f;
    private const float SwampRaisedGroundStart = 0.58f;
    private const float SwampRaisedGroundEnd = 0.78f;
    private const float SwampRaisedGroundHeight = 8f;
    private const float SwampDetailAmplitude = 2f;
    private const float SwampMinHeight = 2f;
    private const float SwampWarpStrength = 60f;
    private const float SwampCreekFrequency = 0.004f;
    private const float SwampCreekInnerWidth = 0.01f;
    private const float SwampCreekOuterWidth = 0.06f;
    private const float SwampCreekDepth = 12f;
    private Vector2 swampCreekDirection;
    private int cachedCreekSeed = int.MinValue;
    private Vector2 cachedCreekCentre;

    private const float PlainsMountainRegionFrequency = 0.0008f;
    private const float PlainsMountainShapeFrequency = 0.0015f;
    private const float PlainsMountainDetailFrequency = 0.004f;
    private const float PlainsMountainRegionStart = 0.58f;
    private const float PlainsMountainRegionEnd = 0.78f;
    private const float PlainsMountainHeight = 280f;
    private const float PlainsMountainDetailHeight = 35f;

    [Header("Plains Boss Cliff")]
    [SerializeField] private float plainsCliffRadius = 700f;
    [SerializeField] private float plainsCliffEdgeWidth = 55f;
    [SerializeField] private float plainsCliffHeight = 200f;
    [SerializeField] private float plainsCliffTopVariation = 0f;

    private Vector2 plainsCliffCentre;

    private float noiseOffsetX;
    private float noiseOffsetZ;
    private Vector2 worldCentre;
    private Vector2 snowDirection;
    private Vector3 tileExtent;

    private Biome[] sampledBiomes;
    private float terrainBaseY;
    private bool samplingReady;

    private void ResizePlayableWorldTo7500()
    {
#if UNITY_EDITOR
        if (Application.isPlaying)
        {
            return;
        }

        Terrain[] terrains = { snowTerrain, plainsTerrain, desertTerrain, swampTerrain };
        HashSet<TerrainData> uniqueData = new HashSet<TerrainData>();
        float minX = float.PositiveInfinity;
        float minZ = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxZ = float.NegativeInfinity;

        foreach (Terrain terrain in terrains)
        {
            if (terrain == null || terrain.terrainData == null || !uniqueData.Add(terrain.terrainData))
            {
                return;
            }

            Vector3 origin = terrain.transform.position;
            Vector3 extent = terrain.terrainData.size;
            minX = Mathf.Min(minX, origin.x);
            minZ = Mathf.Min(minZ, origin.z);
            maxX = Mathf.Max(maxX, origin.x + extent.x);
            maxZ = Mathf.Max(maxZ, origin.z + extent.z);
        }

        float centreX = (minX + maxX) * 0.5f;
        float centreZ = (minZ + maxZ) * 0.5f;
        const float newTileSize = 3750f;

        foreach (Terrain terrain in terrains)
        {
            Vector3 origin = terrain.transform.position;
            Vector3 extent = terrain.terrainData.size;
            bool east = origin.x + extent.x * 0.5f > centreX;
            bool north = origin.z + extent.z * 0.5f > centreZ;

            UnityEditor.Undo.RecordObject(terrain.transform, "Resize Playable Terrain Position");
            UnityEditor.Undo.RegisterCompleteObjectUndo(terrain.terrainData, "Resize Playable Terrain Data");

            terrain.terrainData.size = new Vector3(newTileSize, extent.y, newTileSize);
            terrain.transform.position = new Vector3(centreX + (east ? 0f : -newTileSize), origin.y, centreZ + (north ? 0f : -newTileSize));

            UnityEditor.EditorUtility.SetDirty(terrain.terrainData);
            UnityEditor.EditorUtility.SetDirty(terrain.transform);
            terrain.Flush();
        }

        samplingReady = false;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    private void Awake()
    {
        if (Stranded.Core.GameSession.HasSeed)
        {
            seed = Stranded.Core.GameSession.Seed;
        }
    }

    [ContextMenu("Generate World")]
    public void GenerateWorld()
    {
        if (Stranded.Core.GameSession.HasSeed)
        {
            seed = Stranded.Core.GameSession.Seed;
        }

        if (Application.isPlaying && TryGetComponent(out ProceduralTerrainStreamer streamer)
            && streamer.isActiveAndEnabled)
        {
            Debug.LogWarning("Generate World is an Edit Mode preview while streaming is enabled.", this);
            return;
        }

        if (!Application.isPlaying)
        {
            Terrain[] playableTerrains = { snowTerrain, plainsTerrain, desertTerrain, swampTerrain };

            bool needsResize = false;

            foreach (Terrain terrain in playableTerrains)
            {
                if (terrain != null && terrain.terrainData != null)
                {
                    Vector3 size = terrain.terrainData.size;

                    if (!Mathf.Approximately(size.x, 3750f) || !Mathf.Approximately(size.z, 3750f))
                    {
                        needsResize = true;
                        break;
                    }
                }
            }

            if (needsResize)
            {
                ResizePlayableWorldTo7500();
            }
        }

        samplingReady = false;
        Terrain[] terrains = { snowTerrain, plainsTerrain, desertTerrain, swampTerrain };

        foreach (Terrain terrain in terrains)
        {
            if (terrain == null || terrain.terrainData == null)
            {
                return;
            }
        }

        for (int i = 0; i < terrains.Length; i++)
        {
            for (int j = i + 1; j < terrains.Length; j++)
            {
                if (terrains[i] == terrains[j] || terrains[i].terrainData == terrains[j].terrainData)
                {
                    return;
                }
            }
        }

        float minX = float.PositiveInfinity;
        float minZ = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxZ = float.NegativeInfinity;

        float baseY = terrains[0].transform.position.y;
        Vector3 tileSize = terrains[0].terrainData.size;
        int heightmapResolution = terrains[0].terrainData.heightmapResolution;

        foreach (Terrain terrain in terrains)
        {
            Vector3 position = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;

            if (Mathf.Abs(position.y - baseY) > 0.01f || Vector3.Distance(size, tileSize) > 0.01f || terrain.terrainData.heightmapResolution != heightmapResolution)
            {
                return;
            }

            minX = Mathf.Min(minX, position.x);
            minZ = Mathf.Min(minZ, position.z);
            maxX = Mathf.Max(maxX, position.x + size.x);
            maxZ = Mathf.Max(maxZ, position.z + size.z);
        }

        float centreX = (minX + maxX) * 0.5f;
        float centreZ = (minZ + maxZ) * 0.5f;

        Biome[] shuffled = { Biome.Snow, Biome.Plains, Biome.Desert, Biome.Swamp };

        System.Random random = new System.Random(seed);

        for (int i = shuffled.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);

            Biome temp = shuffled[i];
            shuffled[i] = shuffled[j];
            shuffled[j] = temp;
        }

        noiseOffsetX = random.Next(0, NoiseOffsetRange);
        noiseOffsetZ = random.Next(0, NoiseOffsetRange);

        Terrain[] quadrantTerrains = new Terrain[4];

        foreach (Terrain terrain in terrains)
        {
            Vector3 p = terrain.transform.position;
            Vector3 s = terrain.terrainData.size;

            bool east = p.x + s.x * 0.5f > centreX;
            bool north = p.z + s.z * 0.5f > centreZ;

            int quadrant = north ? (east ? 1 : 0) : (east ? 3 : 2);

            if (quadrantTerrains[quadrant] != null)
            {
                return;
            }

            quadrantTerrains[quadrant] = terrain;
        }

        foreach (Terrain terrain in quadrantTerrains)
        {
            if (terrain == null)
            {
                return;
            }
        }

        int snowIndex = System.Array.IndexOf(shuffled, Biome.Snow);
        int plainsIndex = System.Array.IndexOf(shuffled, Biome.Plains);

        worldCentre = new Vector2(centreX, centreZ);
        snowDirection = GetSectorDirection(snowIndex);
        tileExtent = tileSize;

        SetPlainsCliffPosition(plainsIndex);

        sampledBiomes = shuffled;
        terrainBaseY = baseY;
        samplingReady = true;

        if (!LayersReady)
        {
            return;
        }

        foreach (Terrain terrain in quadrantTerrains)
        {
            FillTerrainTile(terrain);
        }

        if (environmentSpawner != null)
        {
            environmentSpawner.GenerateVegetation();
        }

        if (distantTerrainGenerator != null)
        {
            distantTerrainGenerator.GenerateDistantTerrain();
        }

        if (swampWaterGenerator != null)
        {
            swampWaterGenerator.GenerateSwampWater();
        }

        if (snowCaveGenerator != null)
        {
            snowCaveGenerator.GenerateSnowCaveEntrance();
        }

        if (crashSpawn != null)
        {
            crashSpawn.PlacePlayerAndSpaceship();
        }
    }


    private bool InitialiseWorldSampling()
    {

        if (Stranded.Core.GameSession.HasSeed)
        {
            seed = Stranded.Core.GameSession.Seed;
        }

        Terrain[] terrains = { snowTerrain, plainsTerrain, desertTerrain, swampTerrain };

        float minX = float.PositiveInfinity;
        float minZ = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxZ = float.NegativeInfinity;

        foreach (Terrain terrain in terrains)
        {
            if (terrain == null || terrain.terrainData == null)
            {
                return false;
            }

            Vector3 position = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;

            minX = Mathf.Min(minX, position.x);
            minZ = Mathf.Min(minZ, position.z);
            maxX = Mathf.Max(maxX, position.x + size.x);
            maxZ = Mathf.Max(maxZ, position.z + size.z);
        }

        worldCentre = new Vector2((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f);
        tileExtent = terrains[0].terrainData.size;
        terrainBaseY = terrains[0].transform.position.y;

        sampledBiomes = new Biome[] { Biome.Snow, Biome.Plains, Biome.Desert, Biome.Swamp };

        System.Random random = new System.Random(seed);

        for (int i = sampledBiomes.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);

            Biome temp = sampledBiomes[i];
            sampledBiomes[i] = sampledBiomes[j];
            sampledBiomes[j] = temp;
        }

        noiseOffsetX = random.Next(0, NoiseOffsetRange);
        noiseOffsetZ = random.Next(0, NoiseOffsetRange);

        int snowIndex = System.Array.IndexOf(sampledBiomes, Biome.Snow);
        snowDirection = GetSectorDirection(snowIndex);

        int plainsIndex = System.Array.IndexOf(sampledBiomes, Biome.Plains);
        SetPlainsCliffPosition(plainsIndex);

        samplingReady = true;
        return true;
    }

    public float SampleWorldHeight(float x, float z)
    {
        if (!samplingReady && !InitialiseWorldSampling())
        {
            return float.NaN;
        }

        return terrainBaseY + SampleLocalHeight(x, z);
    }

    private float SampleLocalHeight(float x, float z)
    {
        GetBiomeWeights(
            x, z, worldCentre.x, worldCentre.y,
            out float nw, out float ne, out float sw, out float se
        );

        float height = 0f;
        if (nw > 0f)
        {
            height += GetBiomeHeight(sampledBiomes[0], x, z) * nw;
        }
        if (ne > 0f)
        {
            height += GetBiomeHeight(sampledBiomes[1], x, z) * ne;
        }
        if (sw > 0f)
        {
            height += GetBiomeHeight(sampledBiomes[2], x, z) * sw;
        }
        if (se > 0f)
        {
            height += GetBiomeHeight(sampledBiomes[3], x, z) * se;
        }

        float distance = Vector2.Distance(new Vector2(x, z), worldCentre);
        float blend = Mathf.InverseLerp(
            kingdomRadius, kingdomRadius + kingdomBlendWidth, distance
        );

        float localHeight = Mathf.Lerp(
            kingdomHeight, height, Mathf.SmoothStep(0f, 1f, blend)
        );

        if (swampTreePlanned)
        {
            float dx = x - swampTreePosition.x;
            float dz = z - swampTreePosition.z;

            float treeDistance = Mathf.Sqrt(dx * dx + dz * dz);

            float outerRadius = swampTreeClearingRadius
                + swampTreeBlendWidth;

            if (treeDistance < outerRadius)
            {
                float blendTree = Mathf.InverseLerp(
                    swampTreeClearingRadius,
                    outerRadius,
                    treeDistance);

                blendTree = Mathf.SmoothStep(0f, 1f, blendTree);

                localHeight = Mathf.Lerp(
                    swampTreePosition.y - terrainBaseY,
                    localHeight,
                    blendTree);
            }
        }

        if (HasStormShrines)
        {
            float dx = x - plainsCliffCentre.x, dz = z - plainsCliffCentre.y;
            float d2 = dx * dx + dz * dz;
            if (d2 < 175f * 175f)
            {
                float blendToSlope = Mathf.InverseLerp(130f, 175f, Mathf.Sqrt(d2));
                localHeight = Mathf.Lerp(plainsCliffHeight, localHeight, Mathf.SmoothStep(0f, 1f, blendToSlope));
            }
        }
        if (VillagePlanned) localHeight = FlattenVillage(x, z, localHeight);
        return Mathf.Clamp(localHeight, 0f, tileExtent.y);
    }

    public float SnowIceFraction(float x, float z, float slope, float elevation)
    {
        if (slope >= 12f || elevation >= 150f || iceCoverage <= 0f) return 0f;
        float noise = SampleNoise(x, z, iceNoiseScale, 853f, 413f);
        float detail = SampleNoise(x, z, 0.022f, 237f, 759f);
        float ice = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(0.60f, 0.74f, noise + (detail - 0.5f) * 0.16f));
        float flat = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 12f, slope));
        float low = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(65f, 150f, elevation));
        return ice * flat * low * Mathf.Clamp01(iceCoverage);
    }

    public bool LayersReady => snowLayer && plainsLayer && desertLayer && swampLayer &&
        rockLayer && mudLayer && iceLayer && snowRockLayer;

    public void FillTerrainTile(Terrain terrain)
    {
        TerrainData data = terrain.terrainData;
        int resolution = data.heightmapResolution;
        RectInt heightRegion = new RectInt(0, 0, resolution, resolution);

        WriteHeightRegion(terrain, heightRegion);

        data.terrainLayers = new TerrainLayer[]
        {
            snowLayer,
            plainsLayer,
            desertLayer,
            swampLayer,
            rockLayer,
            mudLayer,
            iceLayer,
            snowRockLayer
        };

        RectInt textureRegion = new RectInt(
            0, 0, data.alphamapWidth, data.alphamapHeight
        );

        PaintBiomeTextures(terrain, sampledBiomes, worldCentre.x, worldCentre.y, textureRegion);
    }

    private void WriteHeightRegion(Terrain terrain, RectInt region)
    {
        TerrainData data = terrain.terrainData;
        Vector3 origin = terrain.transform.position;
        Vector3 size = data.size;
        float lastSample = data.heightmapResolution - 1;
        float[,] heights = new float[region.height, region.width];

        for (int z = 0; z < region.height; z++)
        {
            float worldZ = origin.z + (region.y + z) / lastSample * size.z;

            for (int x = 0; x < region.width; x++)
            {
                float worldX = origin.x + (region.x + x) / lastSample * size.x;
                heights[z, x] = SampleLocalHeight(worldX, worldZ) / size.y;
            }
        }

        data.SetHeights(region.x, region.y, heights);
    }

    private void OnValidate()
    {
        samplingReady = false;
    }

    private void GetBiomeWeights(float x, float z, float centreX, float centreZ, out float nw, out float ne, out float sw, out float se)
    {
        float dx = x - centreX;
        float dz = z - centreZ;
        float distance = Mathf.Sqrt(dx * dx + dz * dz);
        float angle = Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;

        float warp = (SampleNoise(x, z, biomeAngleNoiseScale, 143f, 287f) - 0.5f) * 2f * biomeAngleWarp;
        float detail = (SampleNoise(x, z, biomeAngleDetailScale, 619f, 911f) - 0.5f) * 2f * biomeAngleDetail;
        float centreFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(kingdomRadius, kingdomRadius + kingdomBlendWidth + 100f, distance));

        angle += (warp + detail) * centreFade;

        nw = GetSectorWeight(angle, 90f);
        ne = GetSectorWeight(angle, 0f);
        sw = GetSectorWeight(angle, 180f);
        se = GetSectorWeight(angle, 270f);

        float total = nw + ne + sw + se;

        nw /= total;
        ne /= total;
        sw /= total;
        se /= total;
    }

    private float GetSectorWeight(float angle, float sectorAngle)
    {
        float angularDistance = Mathf.Abs(Mathf.DeltaAngle(angle, sectorAngle));
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(45f - biomeAngleBlend, 45f + biomeAngleBlend, angularDistance));
    }

    private void PaintBiomeTextures(
        Terrain terrain, Biome[] shuffled,
        float centreX, float centreZ, RectInt region
    )
    {
        TerrainData data = terrain.terrainData;

        int width = region.width;
        int height = region.height;
        float[,,] splatmap = new float[
            height,
            width,
            data.alphamapLayers
        ];

        Vector3 origin = terrain.transform.position;
        Vector3 size = data.size;

        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                float u = (region.x + x) / (float)(data.alphamapWidth - 1);
                float v = (region.y + z) / (float)(data.alphamapHeight - 1);

                float worldX = origin.x + u * size.x;
                float worldZ = origin.z + v * size.z;

                GetBiomeWeights(worldX, worldZ, centreX, centreZ, out float nw, out float ne, out float sw, out float se);

                splatmap[z, x, (int)shuffled[0]] = nw;
                splatmap[z, x, (int)shuffled[1]] = ne;
                splatmap[z, x, (int)shuffled[2]] = sw;
                splatmap[z, x, (int)shuffled[3]] = se;

                float snowWeight = splatmap[z, x, (int)Biome.Snow];

                float slope = data.GetSteepness(u, v);

                float mountainHeight =
                    data.GetInterpolatedHeight(u, v);


                if (snowWeight > 0.001f)
                {

                    float rockNoise = SampleNoise(
                        worldX,
                        worldZ,
                        0.008f,
                        317f,
                        593f
                    );

                    float slopeVariation =
                        (rockNoise - 0.5f) * 16f;

                    float rockMask = Mathf.SmoothStep(
                        0f,
                        1f,
                        Mathf.InverseLerp(
                            snowRockStartSlope,
                            Mathf.Max(
                                snowRockStartSlope + 1f,
                                snowRockFullSlope
                            ),
                            slope + slopeVariation
                        )
                    );


                    float summitSnow = Mathf.SmoothStep(
                        0f,
                        1f,
                        Mathf.InverseLerp(
                            snowSummitStart,
                            Mathf.Max(
                                snowSummitStart + 1f,
                                snowSummitEnd
                            ),
                            mountainHeight
                        )
                    );


                    float warp = (
                        SampleNoise(
                            worldX,
                            worldZ,
                            0.003f,
                            619f,
                            283f
                        ) - 0.5f
                    ) * 80f;

                    float streakNoise = SampleNoise(
                        worldX + warp,
                        worldZ * 0.25f,
                        0.016f,
                        719f,
                        843f
                    );

                    float streaks = Mathf.SmoothStep(
                        0f,
                        1f,
                        Mathf.InverseLerp(
                            0.62f,
                            0.78f,
                            streakNoise
                        )
                    );

                    float snowRestoration = Mathf.Max(
                        summitSnow * 0.92f,
                        streaks * 0.8f
                    );

                    float finalRockMask =
                        rockMask
                        * snowRockStrength
                        * (1f - snowRestoration);

                    float rockWeight =
                        snowWeight * Mathf.Clamp01(finalRockMask);

                    float remainingSnow = snowWeight - rockWeight;

                    float iceWeight = remainingSnow * SnowIceFraction(worldX, worldZ, slope, mountainHeight);

                    splatmap[z, x, (int)Biome.Snow] =
                        remainingSnow - iceWeight;

                    splatmap[z, x, 6] = iceWeight;
                    splatmap[z, x, 7] = rockWeight;
                }

                float finalMudMask = GetSwampMudMask(
                    worldX,
                    worldZ,
                    mountainHeight + origin.y
                );

                float swampWeight =
                    splatmap[z, x, (int)Biome.Swamp];

                float mudWeight = swampWeight * finalMudMask;

                splatmap[z, x, (int)Biome.Swamp] -= mudWeight;
                splatmap[z, x, 5] = mudWeight;

                float grass = splatmap[z, x, (int)Biome.Plains];
                if (grass > 0f && plainsGroundBlend > 0f)
                {
                    PlainsGroundWeights(worldX, worldZ, slope, grass,
                        out float soil, out float stone, out float dry);
                    splatmap[z, x, (int)Biome.Plains] -= soil + stone + dry;
                    splatmap[z, x, 5] += soil;
                    splatmap[z, x, 4] += stone;
                    splatmap[z, x, (int)Biome.Desert] += dry;
                }
            }
        }

        data.SetAlphamaps(region.x, region.y, splatmap);
    }

    public float PlainsOutcrop(float x, float z, float slope)
    {
        float patch = SampleNoise(x, z, 0.008f, 761f, 431f) * .74f
                    + SampleNoise(x, z, 0.023f, 153f, 769f) * .26f;
        float stone = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.54f, .73f, patch));
        return Mathf.Max(stone, Mathf.InverseLerp(9f, 29f, slope));
    }

    public void PlainsGroundWeights(float x, float z, float slope, float grass,
        out float soil, out float stone, out float dry)
    {
        soil = stone = dry = 0f;
        if (grass <= 0f || plainsGroundBlend <= 0f) return;
        float amount = grass * Mathf.Clamp01(plainsGroundBlend);
        float cover = environmentSpawner != null ? environmentSpawner.PlainsCover(x, z, seed) : 0f;
        cover *= 1f - Mathf.InverseLerp(8f, 18f, slope);
        float patch = PlainsOutcrop(x, z, slope);
        float hill = Mathf.InverseLerp(18f, 40f, slope);
        float warmth = Mathf.InverseLerp(.4f, .75f, SampleNoise(x, z, .004f, 357f, 151f));
        if (mudLayer != null) soil = amount * (.23f * cover + .05f * patch);
        if (rockLayer != null) stone = amount * (.14f * patch + .40f * hill);
        if (desertLayer != null) dry = amount * .12f * warmth * (1f - cover);
    }

    public float GetSwampMudMask(float x, float z, float worldHeight)
    {
        if (!samplingReady && !InitialiseWorldSampling())
        {
            return 0f;
        }

        float mudNoise = SampleNoise(x, z, 0.003f, 251f, 673f);
        float mudDetail = SampleNoise(x, z, 0.012f, 419f, 887f);

        float mudPattern = mudNoise * 0.75f + mudDetail * 0.25f;
        float mudMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.72f, mudPattern));

        float localHeight = worldHeight - terrainBaseY;
        float lowlandMask = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(12f, 28f, localHeight));

        float finalMudMask = mudMask * Mathf.Lerp(0.5f, 1f, lowlandMask) * 0.8f;

        return Mathf.Clamp01(Mathf.Max(finalMudMask, GetShoreMudMask(worldHeight)));
    }

    public float GetShoreMudMask(float worldHeight)
    {
        float distanceFromWaterline = Mathf.Abs(worldHeight - swampWaterLevel);
        return (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, MudShoreFalloff, distanceFromWaterline))) * MudShoreStrength;
    }

    private float GetBiomeHeight(Biome biome, float x, float z)
    {
        switch (biome)
        {
            case Biome.Snow:
                return GetSnowHeight(x, z);

            case Biome.Plains:
                return GetPlainsHeight(x, z);

            case Biome.Desert:
                return GetDesertHeight(x, z);

            case Biome.Swamp:
                return GetSwampHeight(x, z);

            default:
                return 0f;
        }
    }

    private float GetPlainsHeight(float x, float z)
    {
        Vector2 p = GetWarpedPosition(x, z, PlainsWarpStrength);

        float largeNoise = SampleNoise(p.x, p.y, PlainsLargeFrequency, 173f, 291f);
        float mediumNoise = SampleNoise(p.x, p.y, PlainsMediumFrequency, 431f, 619f);
        float smallNoise = SampleNoise(p.x, p.y, PlainsSmallFrequency, 157f, 337f);

        float baseTerrain = PlainsBase + largeNoise * PlainsBaseVariation;

        float rollingHills = Mathf.SmoothStep(0f, 1f, mediumNoise) * PlainsRollingHillHeight;

        float hillRegionNoise = SampleNoise(p.x, p.y, PlainsHillRegionFrequency, 761f, 123f);
        float hillMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PlainsHillRegionStart, PlainsHillRegionEnd, hillRegionNoise));

        float borderFade = GetBiomeBorderFade(x, z, PlainsBorderFadeWidth);
        float largerHillNoise = SampleNoise(p.x, p.y, PlainsLargerHillFrequency, 547f, 839f);
        float largerHills = Mathf.Pow(largerHillNoise, PlainsLargerHillPower) * PlainsLargerHillHeight * hillMask * borderFade;

        float gentleDetails = (smallNoise - 0.5f) * PlainsDetailAmplitude;

        float valleys = (1f - hillMask) * rollingHills;

        float mountains = GetPlainsMountainHeight(x, z);
        float height = baseTerrain + valleys + largerHills + gentleDetails + mountains;

        return GetPlainsCliffHeight(x, z, height);
    }

    private float GetPlainsMountainHeight(float x, float z)
    {
        Vector2 p = GetWarpedPosition(x, z, PlainsWarpStrength);

        float regionNoise = SampleNoise(p.x, p.y, PlainsMountainRegionFrequency, 317f, 593f);
        float mountainMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PlainsMountainRegionStart, PlainsMountainRegionEnd, regionNoise));

        float shapeNoise = SampleNoise(p.x, p.y, PlainsMountainShapeFrequency, 719f, 283f);
        float detailNoise = SampleNoise(p.x, p.y, PlainsMountainDetailFrequency, 431f, 877f);

        float mountainShape = Mathf.SmoothStep(0f, 1f, shapeNoise);
        float mountainHeight = mountainShape * PlainsMountainHeight;
        float mountainDetails = (detailNoise - 0.5f) * PlainsMountainDetailHeight;

        float borderFade = GetBiomeBorderFade(x, z, PlainsBorderFadeWidth);

        return Mathf.Max(0f, mountainHeight + mountainDetails) * mountainMask * borderFade;
    }

    private float GetDesertHeight(float x, float z)
    {
        float largeNoise = SampleNoise(x, z, DesertLargeFrequency, 247f, 581f);
        float baseTerrain = DesertBase + largeNoise * DesertBaseVariation;

        float borderFade = GetBiomeBorderFade(x, z, DesertBorderFadeWidth);

        float hills = GetDesertHills(x, z) * DesertHillHeight * borderFade;
        float basins = GetDesertBasins(x, z) * DesertBasinDepth * borderFade;

        float duneRegionNoise = SampleNoise(x, z, DuneRegionFrequency, 379f, 941f);
        float duneMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DuneRegionStart, DuneRegionEnd, duneRegionNoise));

        float dunes = 0f;

        if (duneMask > 0f)
        {
            dunes = GetDuneHeight(x, z) * duneMask * borderFade;
        }

        return SmoothMax(DesertMinHeight, baseTerrain + hills - basins + dunes, DesertFloorSoftness);
    }

    public float GetSwampWaterMask(float x, float z)
    {
        if (!samplingReady && !InitialiseWorldSampling())
        {
            return 0f;
        }

        return GetSwampCreekMask(x, z);
    }

    private Vector2 GetSwampCreekDirection()
    {
        if (cachedCreekSeed == seed && cachedCreekCentre == worldCentre)
        {
            return swampCreekDirection;
        }

        float bestWeight = -1f;
        Vector2 bestDirection = Vector2.up;

        for (int i = 0; i < 16; i++)
        {
            float angle = i * Mathf.PI * 2f / 16f;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            float sampleX = worldCentre.x + direction.x * 1200f;
            float sampleZ = worldCentre.y + direction.y * 1200f;

            GetBiomeBlend(sampleX, sampleZ, out float snow, out float plains, out float desert, out float swamp);

            if (swamp > bestWeight)
            {
                bestWeight = swamp;
                bestDirection = direction;
            }
        }

        swampCreekDirection = bestDirection;
        cachedCreekSeed = seed;
        cachedCreekCentre = worldCentre;

        return swampCreekDirection;
    }

    private void SetPlainsCliffPosition(int plainsIndex)
    {
        Vector2 direction = GetSectorDirection(plainsIndex);
        Vector2 perpendicular = new Vector2(direction.y, -direction.x);

        System.Random random = new System.Random(seed + 4729);

        float distance = Mathf.Lerp(tileExtent.x * 0.6f, tileExtent.x * 0.68f, (float)random.NextDouble());
        float angle = Mathf.Lerp(-35f, 35f, (float)random.NextDouble()) * Mathf.Deg2Rad;

        Vector2 rotatedDirection = direction * Mathf.Cos(angle) + perpendicular * Mathf.Sin(angle);

        plainsCliffCentre = worldCentre + rotatedDirection * distance;
    }

    private float GetPlainsCliffHeight(float x, float z, float originalHeight)
    {
        float distance = Vector2.Distance(new Vector2(x, z), plainsCliffCentre);

        float summitRadius = 150f;
        float mountainRadius = plainsCliffRadius + plainsCliffEdgeWidth;

        if (distance >= mountainRadius)
        {
            return originalHeight;
        }

        if (distance <= summitRadius)
        {
            return plainsCliffHeight;
        }

        float progress = Mathf.InverseLerp(mountainRadius, summitRadius, distance);
        float slopeBlend = Mathf.SmoothStep(0f, 1f, progress);

        return Mathf.Lerp(originalHeight, plainsCliffHeight, slopeBlend);
    }

    private float GetDesertHills(float x, float z)
    {
        Vector2 p = GetWarpedPosition(x, z, DesertHillWarpStrength);

        float sum = 0f;
        float totalAmplitude = 0f;
        float amplitude = 1f;
        float frequency = DesertHillFrequency;

        for (int octave = 0; octave < DesertHillOctaves; octave++)
        {
            sum += SampleNoise(p.x, p.y, frequency, 29f + octave * 173f, 47f + octave * 311f) * amplitude;
            totalAmplitude += amplitude;

            amplitude *= DesertHillGain;
            frequency *= DesertHillLacunarity;
        }

        float hills = Mathf.InverseLerp(DesertHillContrastLow, DesertHillContrastHigh, sum / totalAmplitude);

        return Mathf.SmoothStep(0f, 1f, hills);
    }

    private float GetDesertBasins(float x, float z)
    {
        float basinNoise = SampleNoise(x, z, DesertBasinFrequency, 233f, 877f);

        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DesertBasinStart, DesertBasinEnd, basinNoise));
    }

    private float GetDuneHeight(float x, float z)
    {
        float largeDunes = GetDuneLayer(x, z, DuneLargeFrequency, 613f, 827f) * DuneLargeHeight;
        float smallerDunes = GetDuneLayer(x, z, DuneSmallFrequency, 137f, 419f) * DuneSmallHeight;

        return largeDunes + smallerDunes;
    }

    private float GetDuneLayer(float x, float z, float frequency, float offsetA, float offsetB)
    {
        Vector2 p = GetWarpedPosition(x, z, DuneWarpStrength);

        float acrossWind = p.x * DuneWindDirection.x + p.y * DuneWindDirection.y;
        float alongCrest = -p.x * DuneWindDirection.y + p.y * DuneWindDirection.x;

        float noise = Mathf.PerlinNoise(acrossWind * frequency + noiseOffsetX + offsetA, alongCrest * frequency * DuneStretch + noiseOffsetZ + offsetB);

        float crest = 1f - Mathf.Abs(noise * 2f - 1f);
        crest = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DuneCrestFloor, 1f, crest));

        return Mathf.Pow(crest, DuneSharpness);
    }

    private float GetSwampHeight(float x, float z)
    {
        Vector2 p = GetWarpedPosition(x, z, SwampWarpStrength);

        float largeNoise = SampleNoise(p.x, p.y, SwampLargeFrequency, 193f, 487f);
        float mediumNoise = SampleNoise(p.x, p.y, SwampMediumFrequency, 557f, 821f);
        float detailNoise = SampleNoise(p.x, p.y, SwampDetailFrequency, 311f, 671f);

        float lowlands = SwampBase + largeNoise * SwampLargeHeight + mediumNoise * SwampMediumHeight;

        float depressionNoise = SampleNoise(p.x, p.y, SwampDepressionFrequency, 853f, 149f);
        float depressionMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SwampDepressionStart, SwampDepressionEnd, depressionNoise));
        float depressions = depressionMask * SwampDepressionDepth;

        float raisedGroundNoise = SampleNoise(p.x, p.y, SwampRaisedGroundFrequency, 467f, 739f);
        float raisedGroundMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SwampRaisedGroundStart, SwampRaisedGroundEnd, raisedGroundNoise));
        float raisedGround = raisedGroundMask * SwampRaisedGroundHeight;

        float islandNoise = SampleNoise(p.x, p.y, 0.0018f, 937f, 421f);
        float islandMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.72f, islandNoise));
        float islandDetail = SampleNoise(p.x, p.y, 0.006f, 281f, 763f);

        float creekMask = GetSwampCreekMask(x, z);

        float pondMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 0.73f, depressionNoise));

        float dryGroundMask = 1f - Mathf.Max(creekMask, pondMask);
        float islandHeight = islandMask * (5f + islandDetail * 4f) * dryGroundMask * dryGroundMask;

        raisedGround += islandHeight;

        float smallDetails = (detailNoise - 0.5f) * SwampDetailAmplitude;

        float pondDepth = pondMask * 6f;

        float lowGround = lowlands - depressions - pondDepth + smallDetails;
        lowGround = ApplyMarshFlats(lowGround, p);

        float groundHeight = lowGround + raisedGround;

        float creekBedHeight = Mathf.Min(groundHeight, 7f);
        float finalHeight = Mathf.Lerp(groundHeight, creekBedHeight, creekMask);

        return Mathf.Max(SwampMinHeight, finalHeight);
    }

    private float ApplyMarshFlats(float height, Vector2 p)
    {
        float marshNoise = SampleNoise(p.x, p.y, SwampMarshFrequency, 211f, 577f);
        float marshMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SwampMarshStart, SwampMarshEnd, marshNoise));
        float target = swampWaterLevel + SwampMarshHeightAboveWater;

        if (height <= target)
        {
            return height;
        }

        return Mathf.Lerp(height, target, marshMask);
    }

    private float GetSwampCreekMask(float x, float z)
    {
        Vector2 direction = GetSwampCreekDirection();
        Vector2 offset = new Vector2(x - worldCentre.x, z - worldCentre.y);

        float along = Vector2.Dot(offset, direction);
        float sideways = offset.x * -direction.y + offset.y * direction.x;

        float mainCurve = Mathf.Sin(along * 0.003f + seed * 0.11f) * 110f;
        mainCurve += Mathf.Sin(along * 0.008f + seed * 0.21f) * 35f;

        float mainDistance = Mathf.Abs(sideways - mainCurve);
        float mainCreek = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SwampMainCreekInnerWidth, SwampMainCreekOuterWidth, mainDistance));

        float branchOneOffset = Mathf.Max(0f, along - 750f) * 0.35f;
        float branchOneDistance = Mathf.Abs(sideways - mainCurve - branchOneOffset);
        float branchOne = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 17f, branchOneDistance));
        branchOne *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(650f, 900f, along));

        float branchTwoOffset = Mathf.Max(0f, along - 1050f) * 0.3f;
        float branchTwoDistance = Mathf.Abs(sideways - mainCurve + branchTwoOffset);
        float branchTwo = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 17f, branchTwoDistance));
        branchTwo *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(950f, 1200f, along));

        float startFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(250f, 450f, along));
        float endFade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4200f, 4600f, along));

        float creek = Mathf.Max(mainCreek, Mathf.Max(branchOne, branchTwo));

        return Mathf.Clamp01(creek * startFade * endFade);
    }

    private float GetSnowHeight(float x, float z)
    {
        float lowlandNoise = SampleNoise(
            x, z, 0.0025f, 51f, 73f
        );

        float hillNoise = SampleNoise(
            x, z, 0.006f, 91f, 143f
        );

        float lowlands =
            SnowLowlandBase
            + lowlandNoise * SnowLowlandNoiseHeight
            + hillNoise * SnowLowlandHillHeight;

        float valleyNoise = SampleNoise(
            x, z, 0.0018f, 753f, 329f
        );

        float valley = Mathf.SmoothStep(
            0f,
            1f,
            Mathf.InverseLerp(0.42f, 0.65f, valleyNoise)
        );

        float mountains = GetMountainHeight(x, z);
        float lowlandMask = 1f - Mathf.SmoothStep(
            0f,
            1f,
            Mathf.InverseLerp(25f, 160f, mountains)
        );

        float valleyStrength = valley * lowlandMask;

        float valleyFloor =
            26f + lowlandNoise * 8f
            + hillNoise * 3f;

        lowlands = Mathf.Lerp(
            lowlands,
            valleyFloor,
            valleyStrength * 0.9f
        );
        float snowDrifts = SampleNoise(
            x, z, 0.016f, 843f, 127f
        );

        float driftHeight =
            (snowDrifts - 0.5f) * 2.5f;

        float detailNoise = SampleNoise(
            x, z, 0.012f, 431f, 619f
        );

        float detailStrength = Mathf.Clamp01(
            mountains / SnowDetailFullStrengthHeight
        );

        float mountainDetail =
            (detailNoise - 0.5f)
            * SnowDetailAmplitude
            * detailStrength;

        return lowlands
            + mountains
            + mountainDetail
            + driftHeight * lowlandMask;
    }

    public float GetPlainsBiomeWeight(float x, float z)
    {
        if (!samplingReady && !InitialiseWorldSampling())
        {
            return 0f;
        }

        GetBiomeWeights(x, z, worldCentre.x, worldCentre.y, out float nw, out float ne, out float sw, out float se);

        if (sampledBiomes[0] == Biome.Plains) return nw;
        if (sampledBiomes[1] == Biome.Plains) return ne;
        if (sampledBiomes[2] == Biome.Plains) return sw;
        return sampledBiomes[3] == Biome.Plains ? se : 0f;
    }

    public float GetSnowBiomeWeight(float x, float z)
    {
        if (!samplingReady && !InitialiseWorldSampling())
        {
            return 0f;
        }

        GetBiomeWeights(x, z, worldCentre.x, worldCentre.y, out float nw, out float ne, out float sw, out float se);

        if (sampledBiomes[0] == Biome.Snow) return nw;
        if (sampledBiomes[1] == Biome.Snow) return ne;
        if (sampledBiomes[2] == Biome.Snow) return sw;
        return sampledBiomes[3] == Biome.Snow ? se : 0f;
    }

    public bool UsesLayeredGround(float x, float z, bool includePlains)
    {
        if (!samplingReady && !InitialiseWorldSampling()) return false;
        GetBiomeWeights(x, z, worldCentre.x, worldCentre.y,
            out float a, out float b, out float c, out float d);
        bool Match(Biome type) => type == Biome.Swamp || type == Biome.Snow || type == Biome.Desert ||
            (includePlains && type == Biome.Plains);
        return (a > 0f && Match(sampledBiomes[0])) ||
               (b > 0f && Match(sampledBiomes[1])) ||
               (c > 0f && Match(sampledBiomes[2])) ||
               (d > 0f && Match(sampledBiomes[3]));
    }

    public void GetBiomeBlend(float x, float z, out float snow, out float plains, out float desert, out float swamp)
    {
        snow = 0f;
        plains = 0f;
        desert = 0f;
        swamp = 0f;

        if (!samplingReady && !InitialiseWorldSampling())
        {
            return;
        }

        GetBiomeWeights(x, z, worldCentre.x, worldCentre.y, out float nw, out float ne, out float sw, out float se);

        float[] weights = { nw, ne, sw, se };

        for (int i = 0; i < sampledBiomes.Length; i++)
        {
            switch (sampledBiomes[i])
            {
                case Biome.Snow:
                    {
                        snow = weights[i];
                        break;
                    }
                case Biome.Plains:
                    {
                        plains = weights[i];
                        break;
                    }
                case Biome.Desert:
                    {
                        desert = weights[i];
                        break;
                    }
                case Biome.Swamp:
                    {
                        swamp = weights[i];
                        break;
                    }
            }
        }
    }

    private float GetMountainHeight(float x, float z)
    {
        float ridges = GetRidgedNoise(x, z);

        float mountains = 0f;

        foreach (MountainPeak peak in MountainPeaks)
        {
            if (peak.position.y > 1f)
            {
                Vector2 delta = GetPeakWorldPosition(peak) - new Vector2(x, z);
                float reach = peak.radius * tileExtent.x * PeakMaxRadiusScale + PeakWarpStrength;
                if (delta.sqrMagnitude > reach * reach) continue;
                float extra = GetPeakHeight(x, z, peak, ridges);
                if (extra > 0f) mountains = Mathf.Max(mountains, extra);
                continue;
            }
            mountains = SmoothMax(mountains, GetPeakHeight(x, z, peak, ridges), PeakBlendSharpness);
        }

        return mountains * GetBorderFade(x, z);
    }

    private float GetPeakHeight(float x, float z, MountainPeak peak, float ridges)
    {
        Vector2 centre = GetPeakWorldPosition(peak);
        float radius = peak.radius * tileExtent.x;

        float warpX = (SampleNoise(x, z, PeakWarpFrequency, 117f, 219f) - 0.5f) * PeakWarpStrength;
        float warpZ = (SampleNoise(x, z, PeakWarpFrequency, 337f, 419f) - 0.5f) * PeakWarpStrength;

        float dx = x + warpX - centre.x;
        float dz = z + warpZ - centre.y;

        float angle = Mathf.Atan2(dz, dx);
        float angularNoise = Mathf.PerlinNoise(Mathf.Cos(angle) * PeakAngularNoiseScale + noiseOffsetX + peak.position.x * 10f, Mathf.Sin(angle) * PeakAngularNoiseScale + noiseOffsetZ + peak.position.y * 10f);

        float irregularRadius = radius * Mathf.Lerp(PeakMinRadiusScale, PeakMaxRadiusScale, angularNoise);
        float normalizedDistance = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) / irregularRadius);

        float foundation = 1f - Mathf.SmoothStep(0f, 1f, normalizedDistance);
        float body = Mathf.Pow(foundation, PeakBodyPower);

        return peak.height * body * Mathf.Lerp(RidgeMinScale, RidgeMaxScale, ridges);
    }

    private float GetRidgedNoise(float x, float z)
    {
        float sum = 0f;
        float totalAmplitude = 0f;
        float amplitude = 1f;
        float frequency = RidgeBaseFrequency;

        for (int i = 0; i < RidgeOctaves; i++)
        {
            float n = SampleNoise(x, z, frequency, i * 137f, i * 211f);

            n = 1f - Mathf.Abs(n * 2f - 1f);
            n *= n;

            sum += n * amplitude;
            totalAmplitude += amplitude;

            amplitude *= RidgeGain;
            frequency *= RidgeLacunarity;
        }

        return sum / totalAmplitude;
    }

    private float GetBorderFade(float x, float z)
    {
        return GetBiomeBorderFade(x, z, MountainBorderFadeWidth);
    }

    private Vector2 GetPeakWorldPosition(MountainPeak peak)
    {
        float lateral = (peak.position.x - 0.5f) * tileExtent.x * 1.5f;
        float outward = peak.position.y * tileExtent.z;
        Vector2 perpendicular = new Vector2(snowDirection.y, -snowDirection.x);

        return worldCentre + snowDirection * outward + perpendicular * lateral;
    }

    private float SampleNoise(float x, float z, float frequency, float offsetA, float offsetB)
    {
        return Mathf.PerlinNoise(x * frequency + noiseOffsetX + offsetA, z * frequency + noiseOffsetZ + offsetB);
    }

    private Vector2 GetWarpedPosition(float x, float z, float strength)
    {
        float warpX = (SampleNoise(x, z, BiomeWarpFrequency, 151f, 263f) - 0.5f) * strength;
        float warpZ = (SampleNoise(x, z, BiomeWarpFrequency, 487f, 599f) - 0.5f) * strength;

        return new Vector2(x + warpX, z + warpZ);
    }

    private float GetBiomeBorderFade(float x, float z, float fadeWidth)
    {
        float distance = Vector2.Distance(new Vector2(x, z), worldCentre);
        float fade = Mathf.InverseLerp(kingdomRadius + kingdomBlendWidth, kingdomRadius + kingdomBlendWidth + fadeWidth, distance);

        return Mathf.SmoothStep(0f, 1f, fade);
    }

    private static float SmoothMax(float a, float b, float k)
    {
        float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
        return Mathf.Lerp(a, b, h) + k * h * (1f - h);
    }

    private static Vector2 GetSectorDirection(int sector)
    {
        switch (sector)
        {
            case 0:
                {
                    return Vector2.up;
                }
            case 1:
                {
                    return Vector2.right;
                }
            case 2:
                {
                    return Vector2.left;
                }
            default:
                {
                    return Vector2.down;
                }
        }
    }

    public bool IsInsidePlainsBossArena(float x, float z)
    {
        if (!samplingReady && !InitialiseWorldSampling())
        {
            return false;
        }

        float distance = Vector2.Distance(new Vector2(x, z), plainsCliffCentre);

        return distance < 130f;
    }

    public bool IsNearPlainsBossMountain(float x, float z, float clearance)
    {
        if (!samplingReady && !InitialiseWorldSampling())
        {
            return true;
        }

        float mountainRadius = plainsCliffRadius + plainsCliffEdgeWidth + Mathf.Max(0f, clearance);
        float distance = Vector2.Distance(new Vector2(x, z), plainsCliffCentre);

        return distance < mountainRadius;
    }

    public bool PlanSwampTree(float playableRadius, Vector3 ship)
    {
        swampTreePlanned = false;

        if (swampBossTreePrefab == null)
        {
            Debug.LogError("Swamp Boss Tree prefab is missing.", this);
            return false;
        }

        System.Random random = new System.Random(seed ^ 482713);

        float minDistance = kingdomRadius + kingdomBlendWidth + 400f;
        float maxDistance = playableRadius - 200f;

        if (maxDistance <= minDistance)
            return false;

        for (int i = 0; i < 2000; i++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;

            float distance = Mathf.Lerp(
                minDistance,
                maxDistance,
                (float)random.NextDouble());

            float x = worldCentre.x + Mathf.Cos(angle) * distance;
            float z = worldCentre.y + Mathf.Sin(angle) * distance;

            if (!IsDeepInsideSwamp(x, z))
                continue;

            float height = SampleWorldHeight(x, z);

            if (float.IsNaN(height) || height < SwampWaterLevel + 1.5f)
                continue;

            Vector2 point = new Vector2(x, z);

            float chunkSize = 250f;

            float localX = Mathf.Repeat(x - worldCentre.x, chunkSize);
            float localZ = Mathf.Repeat(z - worldCentre.y, chunkSize);

            if (localX < 15f || localX > chunkSize - 15f ||
                localZ < 15f || localZ > chunkSize - 15f)
                continue;

            if (Vector2.Distance(point, new Vector2(ship.x, ship.z)) < 250f)
                continue;

            bool suitable = true;

            for (int j = 0; j < 12; j++)
            {
                float a = j * Mathf.PI * 2f / 12f;

                float sx = x + Mathf.Cos(a) * swampTreeClearingRadius;
                float sz = z + Mathf.Sin(a) * swampTreeClearingRadius;

                float nearbyHeight = SampleWorldHeight(sx, sz);

                if (float.IsNaN(nearbyHeight) ||
                    nearbyHeight < SwampWaterLevel + 0.5f ||
                    Mathf.Abs(nearbyHeight - height) > 4f)
                {
                    suitable = false;
                    break;
                }
            }

            if (!suitable)
                continue;

            swampTreePosition = new Vector3(x, height, z);
            swampTreePlanned = true;

            return true;
        }

        return false;
    }

    public bool InsideSwampTreeClearing(Vector2 point)
    {
        if (!swampTreePlanned)
            return false;

        Vector2 tree = new Vector2(
            swampTreePosition.x,
            swampTreePosition.z);

        return (point - tree).sqrMagnitude <
            swampTreeClearingRadius * swampTreeClearingRadius;
    }

    public void SpawnSwampTree(Terrain tile)
    {
        if (!swampTreePlanned || swampBossTreePrefab == null)
            return;

        TerrainData data = tile.terrainData;
        Vector3 origin = tile.transform.position;
        Vector3 position = swampTreePosition;

        float highestGround = float.NegativeInfinity;

        for (int x = -8; x <= 8; x++)
        {
            for (int z = -8; z <= 8; z++)
            {
                float u = (position.x + x - origin.x) / data.size.x;
                float v = (position.z + z - origin.z) / data.size.z;

                if (u < 0f || u > 1f || v < 0f || v > 1f)
                    continue;

                float height = data.GetInterpolatedHeight(u, v)
                    + origin.y;

                highestGround = Mathf.Max(highestGround, height);
            }
        }

        if (float.IsNegativeInfinity(highestGround))
        {
            Debug.LogError("Swamp tree is outside its assigned chunk.", tile);
            return;
        }

        position.y = highestGround + 0.1f;

        GameObject tree = Instantiate(
            swampBossTreePrefab,
            position,
            swampBossTreePrefab.transform.localRotation);

        tree.transform.SetParent(tile.transform, true);
        tree.name = "GeneratedSwampBossTree";

        GetBiomeBlend(
            tree.transform.position.x,
            tree.transform.position.z,
            out float snow,
            out float plains,
            out float desert,
            out float swamp);
    }

    private bool IsDeepInsideSwamp(float x, float z)
    {
        for (int dx = -150; dx <= 150; dx += 25)
        {
            for (int dz = -150; dz <= 150; dz += 25)
            {
                if (dx * dx + dz * dz > 150 * 150)
                    continue;

                GetBiomeBlend(
                    x + dx,
                    z + dz,
                    out float snow,
                    out float plains,
                    out float desert,
                    out float swamp);

                if (swamp < 0.98f)
                    return false;
            }
        }

        return true;
    }
}
