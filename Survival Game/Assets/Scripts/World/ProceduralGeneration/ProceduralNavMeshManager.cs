using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
[RequireComponent(typeof(ProceduralTerrainStreamer))]
public class ProceduralNavMeshManager : MonoBehaviour
{
    private const float Step = 32f;
    private const float CellSize = 0.5f;
    private const float Interval = 0.35f;
    private const int TileVoxels = 64;
    private const int BoundarySides = 96;

    [SerializeField, Range(1, 4)] private int tilesEachSide = 2;
    [SerializeField] private int agentTypeID = 0;
    [SerializeField] private bool showBuildBounds = true;

    private ProceduralTerrainStreamer streamer;
    private NavMeshData data;
    private NavMeshDataInstance instance;
    private NavMeshBuildSettings settings;
    private readonly List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
    private readonly List<Terrain> desired = new List<Terrain>();
    private readonly List<Terrain> previous = new List<Terrain>();
    private readonly List<Collider> obstacles = new List<Collider>();
    private Bounds activeBounds;
    private Vector2 anchor;
    private float nextCheck;
    private float lastMilliseconds;
    private bool built;
    private int builtRadius;
    private ProceduralBiomeGenerator world;
    private int coverage;
    private bool summitMode;
    public bool SummitReady => built && instance.valid && summitMode && !streamer.IsInsideCave;
    public bool DesertBossDefeated { get; set; }
    public int NavigationAgentType => agentTypeID;
    public Transform VillagePlayer => streamer ? streamer.NavigationPlayer : null;
    public bool VillageReady => built && instance.valid && !summitMode && coverage > 0 && !streamer.IsInsideCave;

    private void OnEnable()
    {
        streamer = GetComponent<ProceduralTerrainStreamer>();
        world = GetComponent<ProceduralBiomeGenerator>();
        settings = NavMesh.GetSettingsByID(agentTypeID);
        if (settings.agentTypeID != agentTypeID || settings.agentRadius <= 0f)
        {
            Debug.LogError($"No navigation agent settings for ID {agentTypeID}.", this);
            enabled = false;
            return;
        }
        settings.overrideVoxelSize = true;
        settings.voxelSize = CellSize;
        settings.overrideTileSize = true;
        settings.tileSize = TileVoxels;
        data = new NavMeshData(agentTypeID);
        data.name = "Streamed playable ground";
        nextCheck = Time.unscaledTime + Interval;
    }

    private void LateUpdate()
    {
        if (streamer == null || streamer.IsInsideCave)
            return;

        if (!streamer.WorldReady || streamer.NavigationPlayer == null || Time.unscaledTime < nextCheck)
        {
            return;
        }
        nextCheck = Time.unscaledTime + Interval;
        Vector3 position = streamer.NavigationPlayer.position;
        Vector2 point = new Vector2(position.x, position.z);
        Vector2 next = anchor;

        int villageTiles = 0;
        if (world && world.VillagePlanned)
        {
            Vector2 village = new Vector2(world.VillagePosition.x, world.VillagePosition.z);
            if (Vector2.Distance(point, village) <= world.VillageFlatRadius + Step)
            {
                next = village;
                villageTiles = Mathf.CeilToInt(world.VillageFlatRadius / Step) + 2;
            }
        }
        bool summit = villageTiles == 0 && world && world.HasStormShrines &&
            (world.SummitXZ - point).sqrMagnitude < 135f * 135f;
        if (summit)
        {
            next = world.SummitXZ;
            villageTiles = 5;
        }
        if (villageTiles == 0 && (coverage > 0 || !built ||
            Mathf.Abs(point.x - anchor.x) > Step || Mathf.Abs(point.y - anchor.y) > Step))
        {
            next = new Vector2(Mathf.Round(point.x / Step) * Step, Mathf.Round(point.y / Step) * Step);
        }

        int radiusTiles = Mathf.Max(tilesEachSide, villageTiles);
        var fight = CrownBoss.ActiveFight;
        if (fight)
        {
            summit = false;
            villageTiles = 0;
            next = fight.ArenaXZ;
            radiusTiles = Mathf.Max(tilesEachSide, Mathf.CeilToInt(fight.ArenaRange / Step));
        }
        else if (KingdomGate.Preparing && KingdomGate.Preparing.arenaCentre)
        {
            var gate = KingdomGate.Preparing;
            Vector3 centre = gate.arenaCentre.position;
            next = new Vector2(centre.x, centre.z);
            summit = false;
            villageTiles = 0;
            radiusTiles = Mathf.Max(tilesEachSide, Mathf.CeilToInt((gate.arenaRadius + 16f) / Step));
        }
        float half = radiusTiles * Step;
        float margin = settings.agentRadius + CellSize * 4f;
        Vector2 padded = Vector2.one * (half + margin);
        Vector2 first = (next - padded - streamer.NavigationCentre) / streamer.TerrainChunkSize;
        Vector2 last = (next + padded - streamer.NavigationCentre) / streamer.TerrainChunkSize;
        desired.Clear();
        for (int z = Mathf.FloorToInt(first.y); z <= Mathf.FloorToInt(last.y); z++)
        {
            for (int x = Mathf.FloorToInt(first.x); x <= Mathf.FloorToInt(last.x); x++)
            {
                if (streamer.TryGetPlayableChunk(new Vector2Int(x, z), out Terrain tile))
                {
                    desired.Add(tile);
                }
            }
        }

        if (desired.Count == 0)
        {
            if (instance.valid)
            {
                instance.Remove();
            }
            built = false;
            previous.Clear();
            return;
        }

        if (built && next == anchor && coverage == villageTiles && builtRadius == radiusTiles && SameSources())
        {
            return;
        }

        var timer = System.Diagnostics.Stopwatch.StartNew();
        Terrain firstTile = desired[0];
        float baseY = firstTile.GetPosition().y;
        float height = firstTile.terrainData.size.y;
        float paddingY = settings.agentHeight + 2f;
        Bounds bounds = new Bounds(
            new Vector3(next.x, baseY + height * 0.5f, next.y),
            new Vector3(half * 2f, height + 2f * paddingY, half * 2f)
        );
        Bounds paddedBounds = bounds;
        paddedBounds.Expand(new Vector3(margin * 2f, 0f, margin * 2f));
        sources.Clear();
        foreach (Terrain tile in desired)
        {
            AddTile(tile, paddedBounds);
        }
        AddBoundary(bounds, paddedBounds);
        if (!NavMeshBuilder.UpdateNavMeshData(data, settings, sources, bounds))
        {
            Debug.LogError("Local NavMesh update failed. Check the navigation agent settings.", this);
            enabled = false;
            return;
        }
        if (!instance.valid)
        {
            instance = NavMesh.AddNavMeshData(data);
            if (!instance.valid)
            {
                Debug.LogError("Unity could not register the local NavMesh.", this);
                enabled = false;
                return;
            }
        }
        lastMilliseconds = (float)timer.Elapsed.TotalMilliseconds;
        previous.Clear();
        previous.AddRange(desired);
        activeBounds = bounds;
        anchor = next;
        summitMode = summit;
        coverage = villageTiles;
        builtRadius = radiusTiles;
        if (!built)
        {
            Debug.Log($"Local NavMesh ready | {desired.Count} terrain chunk(s) | first update {lastMilliseconds:F1} ms", this);
        }
        built = true;
    }

    private bool SameSources()
    {
        if (previous.Count != desired.Count)
        {
            return false;
        }
        for (int i = 0; i < desired.Count; i++)
        {
            if (previous[i] != desired[i])
            {
                return false;
            }
        }
        return true;
    }

    private void AddTile(Terrain tile, Bounds bounds)
    {
        sources.Add(new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.Terrain,
            sourceObject = tile.terrainData,
            transform = Matrix4x4.TRS(tile.GetPosition(), Quaternion.identity, Vector3.one),
            area = 0
        });

        Transform village = tile.transform.Find("GeneratedDesertVillage");
        Transform paths = village ? village.Find("Path") : null;
        tile.GetComponentsInChildren(false, obstacles);
        foreach (Collider obstacle in obstacles)
        {
            if (!obstacle.enabled || obstacle.isTrigger || obstacle is TerrainCollider)
            {
                continue;
            }
            Bounds box = obstacle.bounds;
            if (bounds.Intersects(box))
            {
                if (world && village && obstacle.transform.IsChildOf(village))
                {
                    if (obstacle.GetComponentInParent<NavMeshAgent>()) continue;
                    float ground = world.VillagePosition.y;
                    if (paths && obstacle.transform.IsChildOf(paths) &&
                        box.max.y <= ground + Mathf.Max(.2f, settings.agentClimb)) continue;
                    if (box.min.y > ground + settings.agentHeight || box.max.y < ground - .2f) continue;
                    Vector3 size = box.size;
                    size.x += settings.agentRadius * 2f;
                    size.z += settings.agentRadius * 2f;
                    size.y = settings.agentHeight + 2f;
                    AddExclusion(new Vector3(box.center.x, ground, box.center.z), size, Quaternion.identity);
                }
                else AddExclusion(box.center, box.size, Quaternion.identity);
            }
        }

        Transform water = tile.transform.Find("SwampWater");
        if (water != null && water.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
        {
            sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Mesh,
                sourceObject = filter.sharedMesh,
                transform = water.localToWorldMatrix,
                area = 1
            });
        }
    }

    private void AddExclusion(Vector3 centre, Vector3 size, Quaternion rotation)
    {
        sources.Add(new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.ModifierBox,
            size = size,
            transform = Matrix4x4.TRS(centre, rotation, Vector3.one),
            area = 1
        });
    }

    private void AddBoundary(Bounds bounds, Bounds padded)
    {
        Vector2 centre = streamer.NavigationCentre;
        float radius = streamer.NavigationRadius;
        Vector2 offset = new Vector2(bounds.center.x - centre.x, bounds.center.z - centre.y);
        float reach = new Vector2(padded.extents.x, padded.extents.z).magnitude;
        float edge = radius * Mathf.Cos(Mathf.PI / BoundarySides);
        if (offset.magnitude + reach < edge)
        {
            return;
        }
        float depth = 2f * (reach + Step);
        for (int i = 0; i < BoundarySides; i++)
        {
            float angle = 2f * Mathf.PI * i / BoundarySides;
            Vector2 normal = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            if (Vector2.Dot(normal, offset) + reach < edge)
            {
                continue;
            }
            Vector2 tangent = new Vector2(normal.y, -normal.x);
            Vector2 mid = centre + normal * (edge + depth * 0.5f) + tangent * Vector2.Dot(offset, tangent);
            AddExclusion(
                new Vector3(mid.x, bounds.center.y, mid.y),
                new Vector3(2f * reach + Step, bounds.size.y, depth),
                Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f)
            );
        }
    }

    [ContextMenu("Check Nearby NavMesh")]
    private void CheckNearbyNavMesh()
    {
        if (!built)
        {
            Debug.Log("Local NavMesh has not finished its first update.", this);
            return;
        }
        var filter = new NavMeshQueryFilter { agentTypeID = agentTypeID, areaMask = 1 };
        bool found = NavMesh.SamplePosition(streamer.NavigationPlayer.position, out NavMeshHit hit, 8f, filter);
        Debug.Log($"Local NavMesh | walkable ground near player: {found} | {previous.Count} source chunk(s) | last update {lastMilliseconds:F1} ms", this);
    }

    private void OnDrawGizmosSelected()
    {
        if (showBuildBounds && built && streamer.NavigationPlayer != null)
        {
            Gizmos.color = Color.cyan;
            Vector3 centre = streamer.NavigationPlayer.position;
            centre.x = activeBounds.center.x;
            centre.z = activeBounds.center.z;
            Gizmos.DrawWireCube(centre, new Vector3(activeBounds.size.x, 1f, activeBounds.size.z));
        }
    }

    private void OnDisable()
    {
        if (instance.valid)
        {
            instance.Remove();
        }
        if (data != null)
        {
            Destroy(data);
        }
        built = false;
        previous.Clear();
    }
}
