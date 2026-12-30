using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
[RequireComponent(typeof(ProceduralBiomeGenerator))]
public class ProceduralTerrainStreamer : MonoBehaviour
{
    private const int ChunkSize = 250;
    private const int ViewRadius = 4;
    private const int HeightResolution = 33;
    private const int TextureResolution = 32;

    [SerializeField, Min(1f)] private float playableRadius = 3700f;
    [SerializeField] private ProceduralEnvironmentSpawner treeSpawner;

    [SerializeField, Min(1f)] private float maximumFogDistance = 900f;
    private float currentFogDistance;

    private readonly Dictionary<Vector2Int, Terrain> chunks = new Dictionary<Vector2Int, Terrain>();
    private readonly List<Vector2Int> expired = new List<Vector2Int>();
    private readonly List<Terrain> originalTiles = new List<Terrain>();
    private readonly List<TerrainCollider> originalColliders = new List<TerrainCollider>();
    private ProceduralBiomeGenerator generator;
    private Transform player;
    private Vector2 centre;
    private Transform chunkRoot;
    private bool ready;

    [Header("Cave Optimisation")]
    [SerializeField] private GameObject[] outdoorObjects;

    private readonly List<GameObject> suspendedObjects = new List<GameObject>();
    public bool IsInsideCave { get; private set; }
    public bool WorldReady => ready;
    public Transform NavigationPlayer => player;
    public Vector2 NavigationCentre => centre;
    public float NavigationRadius => playableRadius;
    public int TerrainChunkSize => ChunkSize;

    public bool TryGetPlayableChunk(Vector2Int key, out Terrain tile)
    {
        if (!InsideCircle(key))
        {
            tile = null;
            return false;
        }
        return chunks.TryGetValue(key, out tile);
    }

    private readonly Dictionary<Vector2Int, GameObject> scenery = new Dictionary<Vector2Int, GameObject>();
    private readonly HashSet<Vector2Int> decorated = new HashSet<Vector2Int>();
    private Vector2Int caveKey;
    public Vector3 IceCaveMapPosition { get; private set; }
    public Vector3 ShipMapPosition { get; private set; }
    private Vector2Int swampTreeKey;
    private Vector2Int villageKey;
    private CharacterController controller;
    private Rigidbody playerBody;
    private float oldFogStart;
    private float oldFogEnd;
    private bool configured;

    private void Start()
    {
        generator = GetComponent<ProceduralBiomeGenerator>();
        ProceduralCrashSpawn crash = generator.CrashSpawn;
        if (treeSpawner == null)
        {
            treeSpawner = generator.EnvironmentSpawner;
        }

        if (crash == null || !crash.HasPlacementReferences || generator.SnowCave == null
            || treeSpawner == null || generator.Water == null || generator.Distant == null)
        {
            Debug.LogError("World startup: assign the player, ship, environment, crash, cave, swamp water and distant generator references.", this);
            return;
        }

        if (!generator.SnowCave.MaterialsReady || !generator.Water.ReadyForStreaming
            || !generator.Distant.HasMaterial)
        {
            Debug.LogError("World startup: check the cave materials, water material and spacing, and distant terrain material.", this);
            return;
        }

        if (!generator.LayersReady)
        {
            Debug.LogError("Assign all eight terrain layers before starting the world.", this);
            return;
        }

        crash.UseWorld(generator);
        generator.SnowCave.UseWorld(generator);
        int configuredSeed = generator.seed;
        System.Random selection = new System.Random(System.Guid.NewGuid().GetHashCode());
        int attempts = generator.RandomSeedOnPlay ? 8 : 1;
        bool found = false;
        Vector3 cave = default;
        Pose ship = default;
        Vector3 start = default;
        for (int i = 0; i < attempts; i++)
        {
            int chosen = generator.RandomSeedOnPlay ? selection.Next(1, 65536) : configuredSeed;
            if (!generator.PreparePlaySeed(chosen))
            {
                return;
            }

            centre = generator.WorldCentre;
            if (generator.SnowCave.PlanForPlay(playableRadius, out cave)
                && crash.TryPlanCrashSite(cave, out ship, out start)
                && InPlayableCircle(ship.position, crash.ShipFootprint)
                && InPlayableCircle(start, 3f))
            {
                found = true;
                break;
            }
        }

        if (!found)
        {
            Debug.LogError($"World startup: no suitable cave and landing site after {attempts} seed attempt(s). Last seed {generator.seed}. Check the cave and crash placement settings.", this);
            return;
        }

        player = crash.Player;
        controller = player.GetComponent<CharacterController>();
        playerBody = player.GetComponent<Rigidbody>();
        Vector2Int shipKey = Key(ship.position);
        Vector2Int playerKey = Key(start);
        caveKey = Key(cave);
        IceCaveMapPosition = cave;

        if (generator.PlanSwampTree(playableRadius, ship.position))
        {
            swampTreeKey = Key(generator.SwampTreePosition);
        }

        if (generator.PlanDesertVillage(playableRadius, ChunkSize, HeightResolution,
            ship.position, start, cave, crash.ShipFootprint))
        {
            villageKey = Key(generator.VillagePosition);
        }

        oldFogStart = RenderSettings.fogStartDistance;
        oldFogEnd = RenderSettings.fogEndDistance;
        configured = true;
        generator.SnowCave.HideOldEntrance();
        generator.Water.BeginStreaming(generator);
        generator.Distant.PrepareStreaming(generator, treeSpawner);
        treeSpawner.ConfigurePlay(generator, ship.position, start, playableRadius);
        chunkRoot = new GameObject("Streamed Terrain").transform;
        chunkRoot.SetParent(transform, true);

        if (treeSpawner != null)
        {
            treeSpawner.BeginEnvironmentStreaming();
        }

        Terrain shipTile = Load(shipKey);
        Terrain playerTile = Load(playerKey);
        Vector3 shipPosition = ship.position;
        shipPosition.y = shipTile.SampleHeight(shipPosition) + shipTile.transform.position.y;
        start.y = playerTile.SampleHeight(start) + playerTile.transform.position.y;
        ship.position = shipPosition;

        foreach (Terrain tile in new Terrain[] {
            generator.snowTerrain, generator.plainsTerrain,
            generator.desertTerrain, generator.swampTerrain
        })
        {
            if (tile.enabled)
            {
                originalTiles.Add(tile);
                tile.enabled = false;
            }

            TerrainCollider collider = tile.GetComponent<TerrainCollider>();
            if (collider != null && collider.enabled)
            {
                originalColliders.Add(collider);
                collider.enabled = false;
            }
        }

        crash.ApplyPlacement(ship, start);
        ShipMapPosition = ship.position;
        Physics.SyncTransforms();

        ExplorationMap explorationMap =
            FindFirstObjectByType<ExplorationMap>();

        if (explorationMap != null)
        {
            explorationMap.PrepareMap(this, generator);
        }

        ready = true;
        if (!TryGetComponent(out ProceduralNavMeshManager navigation))
        {
            gameObject.AddComponent<ProceduralNavMeshManager>();
        }
        Debug.Log(
            $"World ready | Seed {generator.seed} | Kingdom {centre} | Ship {ship.position} | Snow cave {cave}",
            this
        );
    }

    private bool InPlayableCircle(Vector3 position, float margin)
    {
        Vector2 offset = new Vector2(position.x, position.z) - centre;
        return offset.magnitude + margin <= playableRadius;
    }

    private void KeepPlayerInside()
    {
        Vector3 position = player.position;
        Vector2 offset = new Vector2(position.x, position.z) - centre;
        if (offset.sqrMagnitude <= playableRadius * playableRadius)
        {
            return;
        }

        Vector2 limit = centre + offset.normalized * Mathf.Max(0f, playableRadius - 0.25f);
        position.x = limit.x;
        position.z = limit.y;
        bool resume = controller != null && controller.enabled;
        if (resume)
        {
            controller.enabled = false;
        }
        player.position = position;
        if (playerBody != null)
        {
            playerBody.position = position;
        }
        if (resume)
        {
            controller.enabled = true;
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Visit Next Plains Shrine (Play Mode)")]
    private void VisitShrine()
    {
        if (!Application.isPlaying || !ready || !player || IsInsideCave ||
            !TryGetComponent(out PlainsGuardian guardian) || !guardian.TryDestination(out Vector3 destination))
        {
            Debug.LogWarning("[Plains] Use outdoors after startup, before the boss fight.", this);
            return;
        }
        Terrain ground = Load(Key(destination));
        float feet = controller && controller.enabled ? player.position.y - controller.bounds.min.y : 1f;
        destination.y = ground.SampleHeight(destination) + ground.transform.position.y + Mathf.Max(0, feet) + .3f;
        bool resume = controller && controller.enabled;
        if (resume) controller.enabled = false;
        player.position = destination;
        if (playerBody) playerBody.position = destination;
        if (resume) controller.enabled = true;
    }

    [ContextMenu("Visit Desert Village (Play Mode)")]
    private void VisitDesertVillage()
    {
        if (!Application.isPlaying || !ready || !player || IsInsideCave || !generator.VillagePlanned)
        {
            Debug.LogWarning("[Village] Wait for world startup and use this outdoors with a planned village.", this);
            return;
        }
        Vector3 destination = generator.VillagePosition;
        Vector3 direction = new Vector3(centre.x - destination.x, 0f, centre.y - destination.z).normalized;
        destination += direction * (generator.VillageFlatRadius - 4f);
        Load(villageKey);
        Terrain ground = Load(Key(destination));
        float feet = controller && controller.enabled ? player.position.y - controller.bounds.min.y : 1f;
        destination.y = ground.SampleHeight(destination) + ground.transform.position.y + Mathf.Max(0f, feet) + .3f;
        bool resume = controller && controller.enabled;
        if (resume) controller.enabled = false;
        player.position = destination;
        if (playerBody) playerBody.position = destination;
        if (resume) controller.enabled = true;
    }
#endif

    private Vector2Int Key(Vector3 point)
    {
        return new Vector2Int(
            Mathf.FloorToInt((point.x - centre.x) / ChunkSize),
            Mathf.FloorToInt((point.z - centre.y) / ChunkSize)
        );
    }

    private bool InsideCircle(Vector2Int key)
    {

        float x = Mathf.Clamp(0f, key.x * ChunkSize, (key.x + 1) * ChunkSize);
        float z = Mathf.Clamp(0f, key.y * ChunkSize, (key.y + 1) * ChunkSize);
        return x * x + z * z <= playableRadius * playableRadius;
    }

    private readonly Dictionary<Vector2Int, bool> sharedOuterTiles = new Dictionary<Vector2Int, bool>();

    private bool UsesSharedTerrain(Vector2Int key)
    {
        if (InsideCircle(key)) return true;
        if (sharedOuterTiles.TryGetValue(key, out bool shared)) return shared;
        Vector2 origin = centre + new Vector2(key.x, key.y) * ChunkSize;
        shared = ContainsLayeredBiome(origin, HeightResolution) || ContainsLayeredBiome(origin, TextureResolution);
        sharedOuterTiles.Add(key, shared);
        return shared;
    }

    private bool ContainsLayeredBiome(Vector2 origin, int resolution)
    {
        float last = resolution - 1;
        for (int z = 0; z < resolution; z++)
        {
            float wz = origin.y + z / last * ChunkSize;
            for (int x = 0; x < resolution; x++)
            {
                float wx = origin.x + x / last * ChunkSize;

                if (generator.UsesLayeredGround(wx, wz, true))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private int SharedNeighbours(Vector2Int key)
    {
        int mask = 0;
        for (int i = 0; i < 9; i++)
        {
            if (i != 4 && UsesSharedTerrain(key + new Vector2Int(i % 3 - 1, i / 3 - 1)))
                mask |= 1 << i;
        }
        return mask;
    }

    public bool HasGroundForArea(float x, float z, float size)
    {
        float farX = x + size - 0.01f;
        float farZ = z + size - 0.01f;

        Vector2Int first = Key(new Vector3(x, 0f, z));
        Vector2Int last = Key(new Vector3(farX, 0f, farZ));

        for (int row = first.y; row <= last.y; row++)
        {
            for (int column = first.x; column <= last.x; column++)
            {
                if (!chunks.ContainsKey(new Vector2Int(column, row)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private Terrain Load(Vector2Int key)
    {
        if (chunks.TryGetValue(key, out Terrain existing))
        {
            return existing;
        }

        Terrain source = generator.snowTerrain;
        TerrainData data = new TerrainData();
        data.heightmapResolution = HeightResolution;
        data.alphamapResolution = TextureResolution;
        data.size = new Vector3(ChunkSize, source.terrainData.size.y, ChunkSize);

        GameObject obj = Terrain.CreateTerrainGameObject(data);
        bool sceneryOnly = !InsideCircle(key);
        obj.name = sceneryOnly ? $"OuterTerrain_{key.x}_{key.y}" : $"Chunk_{key.x}_{key.y}";
        if (sceneryOnly && obj.TryGetComponent<TerrainCollider>(out var groundCollider))
            groundCollider.enabled = false;
        obj.layer = source.gameObject.layer;
        obj.transform.SetParent(chunkRoot, true);
        obj.transform.position = new Vector3(
            centre.x + key.x * ChunkSize,
            source.transform.position.y,
            centre.y + key.y * ChunkSize);

        Terrain tile = obj.GetComponent<Terrain>();
        tile.allowAutoConnect = false;
        tile.materialTemplate = source.materialTemplate;
        tile.basemapDistance = Mathf.Max(tile.basemapDistance, maximumFogDistance);
        generator.FillTerrainTile(tile);

        if (!sceneryOnly && generator.SwampTreePlanned && key == swampTreeKey)
        {
            tile.Flush();
            generator.SpawnSwampTree(tile);
        }

        if (!sceneryOnly && generator.VillagePlanned && key == villageKey)
        {
            tile.Flush();
            generator.SpawnDesertVillage(tile);
        }

        generator.Water.PopulateTile(tile, centre, sceneryOnly ? float.PositiveInfinity : playableRadius);

        if (!sceneryOnly && key == caveKey)
        {
            generator.SnowCave.ShowStreamedEntrance(tile);
        }

        if (treeSpawner != null)
        {
            treeSpawner.SpawnEnvironmentForTile(tile, key, centre, sceneryOnly);
        }

        if (sceneryOnly)
        {
            foreach (Collider obstacle in obj.GetComponentsInChildren<Collider>(true))
                obstacle.enabled = false;
        }
        chunks.Add(key, tile);
        RefreshNeighbours(key);
        return tile;
    }

    private void RefreshNeighbours(Vector2Int key)
    {
        Connect(key);
        Connect(key + Vector2Int.left);
        Connect(key + Vector2Int.up);
        Connect(key + Vector2Int.right);
        Connect(key + Vector2Int.down);
    }

    private void Connect(Vector2Int key)
    {
        if (!chunks.TryGetValue(key, out Terrain tile))
        {
            return;
        }

        chunks.TryGetValue(key + Vector2Int.left, out Terrain left);
        chunks.TryGetValue(key + Vector2Int.up, out Terrain top);
        chunks.TryGetValue(key + Vector2Int.right, out Terrain right);
        chunks.TryGetValue(key + Vector2Int.down, out Terrain bottom);
        tile.SetNeighbors(left, top, right, bottom);
    }

    private void Update()
    {
        if (!ready || player == null || IsInsideCave)
        {
            return;
        }

        KeepPlayerInside();
        Vector2Int focus = Key(player.position);
        Load(focus);
        expired.Clear();
        foreach (Vector2Int key in chunks.Keys)
        {
            if (Mathf.Abs(key.x - focus.x) > ViewRadius
                || Mathf.Abs(key.y - focus.y) > ViewRadius)
            {
                expired.Add(key);
            }
        }

        foreach (Vector2Int key in expired)
        {
            Terrain tile = chunks[key];
            chunks.Remove(key);
            if (key == caveKey)
            {
                generator.SnowCave.HideStreamedEntrance();
            }
            Release(tile);
            RefreshNeighbours(key);
        }

        float bestDistance = float.PositiveInfinity;
        Vector2Int next = default;
        for (int z = -ViewRadius; z <= ViewRadius; z++)
        {
            for (int x = -ViewRadius; x <= ViewRadius; x++)
            {
                Vector2Int key = focus + new Vector2Int(x, z);
                if (chunks.ContainsKey(key) || scenery.ContainsKey(key))
                {
                    continue;
                }

                float dx = centre.x + (key.x + 0.5f) * ChunkSize - player.position.x;
                float dz = centre.y + (key.y + 0.5f) * ChunkSize - player.position.z;
                float distance = dx * dx + dz * dz;
                if (distance < bestDistance && UsesSharedTerrain(key))
                {
                    bestDistance = distance;
                    next = key;
                }
            }
        }

        if (bestDistance < float.PositiveInfinity)
        {
            Load(next);
        }

        bool builtTerrain = bestDistance < float.PositiveInfinity;
        UpdateScenery(focus, !builtTerrain);
        UpdateStreamingFog(focus);
    }

    private void UpdateScenery(Vector2Int focus, bool allowBuild)
    {
        expired.Clear();
        foreach (Vector2Int key in scenery.Keys)
        {
            if (Mathf.Abs(key.x - focus.x) > ViewRadius || Mathf.Abs(key.y - focus.y) > ViewRadius)
            {
                expired.Add(key);
            }
        }
        foreach (Vector2Int key in expired)
        {
            GameObject patch = scenery[key];
            patch.SetActive(false);
            Destroy(patch);
            scenery.Remove(key);
            decorated.Remove(key);
        }
        if (!allowBuild)
        {
            return;
        }

        float best = float.PositiveInfinity;
        Vector2Int nearest = default;
        Vector2 eye = new Vector2(player.position.x, player.position.z);
        for (int z = -ViewRadius; z <= ViewRadius; z++)
        {
            for (int x = -ViewRadius; x <= ViewRadius; x++)
            {
                Vector2Int key = focus + new Vector2Int(x, z);
                if (InsideCircle(key) || chunks.ContainsKey(key) || decorated.Contains(key))
                {
                    continue;
                }
                Vector2 origin = centre + new Vector2(key.x, key.y) * ChunkSize;
                float dx = eye.x - Mathf.Clamp(eye.x, origin.x, origin.x + ChunkSize);
                float dz = eye.y - Mathf.Clamp(eye.y, origin.y, origin.y + ChunkSize);
                float distance = dx * dx + dz * dz;
                if (scenery.ContainsKey(key) && distance > generator.Distant.DetailDistance * generator.Distant.DetailDistance)
                {
                    continue;
                }
                if (distance < best)
                {
                    best = distance;
                    nearest = key;
                }
            }
        }
        if (float.IsPositiveInfinity(best))
        {
            return;
        }
        if (!scenery.TryGetValue(nearest, out GameObject existing))
        {
            Vector2 origin = centre + new Vector2(nearest.x, nearest.y) * ChunkSize;
            existing = generator.Distant.LoadScenery(chunkRoot, origin, ChunkSize, SharedNeighbours(nearest));
            existing.name = $"Scenery_{nearest.x}_{nearest.y}";
            scenery.Add(nearest, existing);
        }
        else
        {
            generator.Distant.PopulateScenery(existing.transform);
            decorated.Add(nearest);
        }
    }

    private void UpdateStreamingFog(Vector2Int focus)
    {
        Camera view = Camera.main;
        if (view == null)
        {
            return;
        }

        Vector3 eye = view.transform.position;
        float nearestSquared = float.PositiveInfinity;

        for (int z = -ViewRadius - 1; z <= ViewRadius + 1; z++)
        {
            for (int x = -ViewRadius - 1; x <= ViewRadius + 1; x++)
            {
                Vector2Int key = focus + new Vector2Int(x, z);
                if (chunks.ContainsKey(key) || scenery.ContainsKey(key))
                {
                    continue;
                }

                float left = centre.x + key.x * ChunkSize;
                float bottom = centre.y + key.y * ChunkSize;

                float dx = eye.x - Mathf.Clamp(eye.x, left, left + ChunkSize);
                float dz = eye.z - Mathf.Clamp(eye.z, bottom, bottom + ChunkSize);

                nearestSquared = Mathf.Min(nearestSquared, dx * dx + dz * dz);
            }
        }

        float halfHeight = Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * 0.5f);
        float halfWidth = halfHeight * view.aspect;
        float cornerFactor = Mathf.Sqrt(1f + halfHeight * halfHeight + halfWidth * halfWidth);

        float edgeDistance = Mathf.Sqrt(nearestSquared);
        float target = Mathf.Clamp((edgeDistance - 2f) / cornerFactor, 1f, maximumFogDistance);

        if (currentFogDistance <= 0f || target < currentFogDistance)
        {
            currentFogDistance = target;
        }
        else
        {
            currentFogDistance = Mathf.MoveTowards(
                currentFogDistance,
                target,
                180f * Time.deltaTime
            );
        }

        RenderSettings.fogStartDistance = currentFogDistance * 0.65f;
        RenderSettings.fogEndDistance = currentFogDistance;
    }

    private void Release(Terrain tile)
    {
        if (tile != null)
        {
            tile.gameObject.SetActive(false);
            Transform water = tile.transform.Find("SwampWater");
            if (water != null)
            {
                Destroy(water.GetComponent<MeshFilter>().sharedMesh);
            }
            Destroy(tile.terrainData);
            Destroy(tile.gameObject);
        }
    }

    public void SuspendOutdoorWorld()
    {
        if (IsInsideCave)
            return;

        IsInsideCave = true;

        if (outdoorObjects != null)
        {
            foreach (GameObject obj in outdoorObjects)
            {
                if (obj != null && obj.activeSelf)
                {
                    suspendedObjects.Add(obj);
                    obj.SetActive(false);
                }
            }
        }

        if (chunkRoot != null)
            chunkRoot.gameObject.SetActive(false);
    }

    public void ResumeOutdoorWorld()
    {
        if (!IsInsideCave)
            return;

        if (chunkRoot != null)
            chunkRoot.gameObject.SetActive(true);

        foreach (GameObject obj in suspendedObjects)
        {
            if (obj != null)
                obj.SetActive(true);
        }

        suspendedObjects.Clear();
        IsInsideCave = false;

        Physics.SyncTransforms();
    }

    private void OnDestroy()
    {
        ready = false;
        if (TryGetComponent(out ProceduralNavMeshManager navigation))
        {
            navigation.enabled = false;
        }
        if (configured)
        {
            RenderSettings.fogStartDistance = oldFogStart;
            RenderSettings.fogEndDistance = oldFogEnd;
        }
        if (configured && treeSpawner != null)
        {
            treeSpawner.EndEnvironmentStreaming();
        }

        foreach (Terrain original in originalTiles)
        {
            if (original != null)
            {
                original.enabled = true;
            }
        }

        foreach (TerrainCollider collider in originalColliders)
        {
            if (collider != null)
            {
                collider.enabled = true;
            }
        }

        foreach (Terrain tile in chunks.Values)
        {
            Release(tile);
        }

        if (chunkRoot != null)
        {
            Destroy(chunkRoot.gameObject);
        }
    }
}

