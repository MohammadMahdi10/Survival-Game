using System.Collections.Generic;
using UnityEngine;

public class MinimapMarkers : MonoBehaviour
{
    [Header("References")]
    public ExplorationMap map;
    public MapMarkerUI markerPrefab;
    public RectTransform markerContainer;

    [Header("Landmark Icons")]
    public Texture2D shipIcon;
    public Texture2D kingdomIcon;
    public Texture2D lockedKingdomIcon;
    public Texture2D unknownBossIcon;
    public Texture2D waypointIcon;

    [Header("Marker Settings")]
    public float edgePadding = 24f;
    public float landmarkDetectionRange = 650f;
    public float refreshInterval = .05f;

    [Header("Colours")]
    public Color shipColour =
        new Color32(255, 210, 115, 255);

    public Color iceColour =
        new Color32(125, 220, 255, 255);

    public Color swampColour =
        new Color32(125, 224, 125, 255);

    public Color desertColour =
        new Color32(255, 151, 74, 255);

    public Color plainsColour =
        new Color32(119, 154, 255, 255);

    public Color kingdomColour =
        new Color32(226, 76, 90, 255);

    public Color waypointColour =
        new Color32(255, 221, 143, 255);

    public Color trackingColour =
        new Color32(89, 221, 246, 255);

    public Color completedColour =
        new Color32(255, 215, 115, 255);

    private MapMarkerUI ship;
    private MapMarkerUI kingdom;

    private class BossMarker
    {
        public MapMarkerUI marker;
        public Vector2 position;
        public BiomeType biome;
        public Texture2D portrait;
        public Color colour;

        public bool discovered;

        public int previousState = -1;
    }

    private readonly List<BossMarker> bosses =
        new List<BossMarker>();

    private readonly List<MapMarkerUI> waypointMarkers =
        new List<MapMarkerUI>();

    private bool initialised;
    private float nextRefresh;

    private int previousTracked = -2;
    private int previousCount = -1;
    private int previousKingdomState = -1;

    private void Update()
    {
        if (!map || !map.IsReady ||
            !map.MapPlayer || !map.streamer)
            return;

        if (ExplorationMap.MapOpen ||
            map.streamer.IsInsideCave)
            return;

        if (!initialised)
        {
            Initialise();
            return;
        }

        if (Time.unscaledTime < nextRefresh)
            return;

        nextRefresh = Time.unscaledTime + refreshInterval;

        UpdateShip();
        UpdateBosses();
        UpdateKingdom();
        UpdateWaypoints();
    }

    private void Initialise()
    {
        if (!markerPrefab || !markerContainer)
        {
            Debug.LogError(
                "Minimap marker references are missing.",
                this
            );

            enabled = false;
            return;
        }

        ship = CreateMarker("Ship");

        ship.Setup(
            shipIcon,
            shipColour,
            "S",
            false,
            false
        );

        kingdom = CreateMarker("Central Kingdom");

        ProceduralBiomeGenerator generator = map.generator;

        if (generator.SwampTreePlanned)
        {
            AddBoss(
                "Swamp Guardian",
                ToXZ(generator.SwampTreePosition),
                BiomeType.Swamp,
                map.swampBossPortrait,
                swampColour
            );
        }

        if (generator.VillagePlanned)
        {
            AddBoss(
                "Desert Guardian",
                ToXZ(generator.VillagePosition),
                BiomeType.Desert,
                map.desertBossPortrait,
                desertColour
            );
        }

        if (generator.HasStormShrines)
        {
            AddBoss(
                "Plains Guardian",
                generator.SummitXZ,
                BiomeType.Plains,
                map.plainsBossPortrait,
                plainsColour
            );
        }

        AddBoss(
            "Ice Guardian",
            ToXZ(map.streamer.IceCaveMapPosition),
            BiomeType.Ice,
            map.iceBossPortrait,
            iceColour
        );

        initialised = true;

        UpdateShip();
        UpdateBosses();
        UpdateKingdom();
        UpdateWaypoints();
    }

    private MapMarkerUI CreateMarker(string markerName)
    {
        MapMarkerUI marker = Instantiate(
            markerPrefab,
            markerContainer,
            false
        );

        marker.name = markerName;

        marker.transform.localScale = Vector3.one;

        return marker;
    }

    private void AddBoss(
        string markerName,
        Vector2 position,
        BiomeType biome,
        Texture2D portrait,
        Color colour)
    {
        BossMarker boss = new BossMarker
        {
            marker = CreateMarker(markerName),
            position = position,
            biome = biome,
            portrait = portrait,
            colour = colour
        };

        bosses.Add(boss);
    }

    private Vector2 ToXZ(Vector3 position)
    {
        return new Vector2(position.x, position.z);
    }

    private Vector2 PlayerPosition()
    {
        return ToXZ(map.MapPlayer.position);
    }

    private void PositionMarker(
        MapMarkerUI marker,
        Vector2 location,
        bool clampToEdge)
    {
        Vector2 delta = location - PlayerPosition();

        float radius = Mathf.Min(
            markerContainer.rect.width,
            markerContainer.rect.height
        ) * .5f;

        float limit = Mathf.Max(
            0f,
            radius - edgePadding
        );

        Vector2 position =
            delta / Mathf.Max(1f, map.minimapRadius)
            * radius;

        if (clampToEdge)
        {
            position = Vector2.ClampMagnitude(
                position,
                limit
            );
        }

        marker.SetPosition(position);
    }

    // =====================================
    // SHIP
    // =====================================

    private void UpdateShip()
    {
        Vector2 position =
            ToXZ(map.streamer.ShipMapPosition);

        float distance = Vector2.Distance(
            PlayerPosition(),
            position
        );

        // Prevent the ship covering the player arrow.
        ship.SetVisible(distance > 12f);

        PositionMarker(ship, position, true);
    }

    // =====================================
    // REGIONAL GUARDIANS
    // =====================================

    private void UpdateBosses()
    {
        Vector2 player = PlayerPosition();

        foreach (BossMarker boss in bosses)
        {
            float distance = Vector2.Distance(
                player,
                boss.position
            );

            bool completed = map.BiomeCleared(
                boss.biome
            );

            if (distance <= map.bossDetectionRange)
                boss.discovered = true;

            bool visible =
                distance <= landmarkDetectionRange ||
                map.IsTrackingLandmark(boss.position);

            boss.marker.SetVisible(visible);

            if (!visible)
                continue;

            int state = completed
                ? 2
                : boss.discovered ? 1 : 0;

            if (state != boss.previousState)
            {
                boss.previousState = state;

                if (completed)
                {
                    boss.marker.Setup(
                        boss.portrait,
                        completedColour,
                        "B",
                        true,
                        false
                    );
                }
                else if (boss.discovered)
                {
                    boss.marker.Setup(
                        boss.portrait,
                        boss.colour,
                        "!",
                        false,
                        true
                    );
                }
                else
                {
                    boss.marker.Setup(
                        unknownBossIcon,
                        Color.white,
                        "?",
                        false,
                        false
                    );
                }
            }

            PositionMarker(
                boss.marker,
                boss.position,
                true
            );
        }
    }

    // =====================================
    // CENTRAL KINGDOM
    // =====================================

    private void UpdateKingdom()
    {
        bool unlocked =
            map.BiomeCleared(BiomeType.Ice) &&
            map.BiomeCleared(BiomeType.Plains) &&
            map.BiomeCleared(BiomeType.Desert) &&
            map.BiomeCleared(BiomeType.Swamp);

        int state = unlocked ? 1 : 0;

        if (previousKingdomState != state)
        {
            previousKingdomState = state;

            kingdom.Setup(
                unlocked
                    ? kingdomIcon
                    : lockedKingdomIcon,
                unlocked
                    ? kingdomColour
                    : Color.gray,
                unlocked ? "K" : "?",
                false,
                unlocked
            );
        }

        float distance = Vector2.Distance(
            PlayerPosition(),
            map.MapCentre
        );

        kingdom.SetVisible(
            unlocked ||
            distance <= landmarkDetectionRange ||
            map.IsTrackingLandmark(map.MapCentre)
        );

        PositionMarker(
            kingdom,
            map.MapCentre,
            true
        );
    }

    // =====================================
    // PLAYER WAYPOINTS
    // =====================================

    private void UpdateWaypoints()
    {
        int count = map.Waypoints.Count;

        while (waypointMarkers.Count < count)
        {
            waypointMarkers.Add(
                CreateMarker("Waypoint")
            );
        }

        bool changed =
            previousCount != count ||
            previousTracked != map.TrackedWaypoint;

        for (int i = 0; i < waypointMarkers.Count; i++)
        {
            MapMarkerUI marker = waypointMarkers[i];

            if (i >= count)
            {
                marker.SetVisible(false);
                continue;
            }

            bool tracking = map.TrackedWaypoint == i;

            if (changed)
            {
                marker.Setup(
                    waypointIcon,
                    tracking
                        ? trackingColour
                        : waypointColour,
                    (i + 1).ToString(),
                    false,
                    tracking
                );
            }

            Vector2 location = map.Waypoints[i];

            float distance = Vector2.Distance(
                PlayerPosition(),
                location
            );

            marker.SetVisible(
                tracking || distance <= map.minimapRadius
            );

            PositionMarker(marker, location, true);
        }

        previousCount = count;
        previousTracked = map.TrackedWaypoint;
    }

    public bool IsDiscovered(BiomeType biome)
    {
        foreach (BossMarker boss in bosses)
        {
            if (boss.biome == biome)
                return boss.discovered;
        }

        return false;
    }
}