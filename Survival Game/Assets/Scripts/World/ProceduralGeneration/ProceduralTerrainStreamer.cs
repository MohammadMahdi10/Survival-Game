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

    private void Start()
    {
        generator = GetComponent<ProceduralBiomeGenerator>();
        ProceduralCrashSpawn crash = generator.CrashSpawn;
        if (crash == null || !crash.HasPlacementReferences || generator.SnowCave == null)
        {
            return;
        }

        if (!generator.SnowCave.TryPlanEntrancePosition(out Vector3 cave)
            || !crash.TryPlanCrashSite(cave, out Pose ship, out Vector3 start))
        {
            return;
        }

        centre = generator.WorldCentre;
        player = crash.Player;
        Vector2Int shipKey = Key(ship.position);
        Vector2Int playerKey = Key(start);
        if (!InsideCircle(shipKey) || !InsideCircle(playerKey))
        {
            return;
        }

        chunkRoot = new GameObject("Streamed Terrain").transform;
        chunkRoot.SetParent(transform, true);

        if (treeSpawner != null)
        {
            treeSpawner.HideGeneratedTrees();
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
        Physics.SyncTransforms();
        ready = true;
    }

    private Vector2Int Key(Vector3 point)
    {
        return new Vector2Int(
            Mathf.FloorToInt((point.x - centre.x) / ChunkSize),
            Mathf.FloorToInt((point.z - centre.y) / ChunkSize)
        );
    }

    private bool InsideCircle(Vector2Int key)
    {
        // A patch intersects the playable circle if its nearest point is inside.
        float x = Mathf.Clamp(0f, key.x * ChunkSize, (key.x + 1) * ChunkSize);
        float z = Mathf.Clamp(0f, key.y * ChunkSize, (key.y + 1) * ChunkSize);
        return x * x + z * z <= playableRadius * playableRadius;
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
        obj.name = $"Chunk_{key.x}_{key.y}";
        obj.layer = source.gameObject.layer;
        obj.transform.SetParent(chunkRoot, true);
        obj.transform.position = new Vector3(
            centre.x + key.x * ChunkSize,
            source.transform.position.y,
            centre.y + key.y * ChunkSize);

        Terrain tile = obj.GetComponent<Terrain>();
        tile.allowAutoConnect = false;
        tile.materialTemplate = source.materialTemplate;
        generator.FillTerrainTile(tile);

        if (treeSpawner != null)
        {
            treeSpawner.SpawnTreesForTile(tile, key, centre);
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
        if (!ready || player == null)
        {
            return;
        }

        Vector2Int focus = Key(player.position);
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
                if (chunks.ContainsKey(key) || !InsideCircle(key))
                {
                    continue;
                }

                float dx = centre.x + (key.x + 0.5f) * ChunkSize - player.position.x;
                float dz = centre.y + (key.y + 0.5f) * ChunkSize - player.position.z;
                float distance = dx * dx + dz * dz;
                if (distance < bestDistance)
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

        UpdateStreamingFog(focus);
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
                if (chunks.ContainsKey(key))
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
            Destroy(tile.terrainData);
            Destroy(tile.gameObject);
        }
    }

    private void OnDestroy()
    {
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

