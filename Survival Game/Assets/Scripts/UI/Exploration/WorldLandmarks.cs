using System.Collections.Generic;
using UnityEngine;

public class WorldLandmarks : MonoBehaviour
{
    [Header("References")]
    public ExplorationMap map;
    public MinimapMarkers minimapMarkers;
    public RectTransform landmarkContainer;
    public MapMarkerUI markerPrefab;

    [Header("Landmark Icons")]
    public Texture2D shipIcon;
    public Texture2D unknownIcon;
    public Texture2D kingdomIcon;
    public Texture2D lockedKingdomIcon;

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

    public Color completedColour =
        new Color32(255, 215, 115, 255);

    public enum LandmarkType
    {
        Ship,
        Guardian,
        Kingdom
    }

    public class Landmark
    {
        public string title;
        public string description;

        public Vector2 position;

        public LandmarkType type;
        public BiomeType biome;

        public Texture2D icon;
        public Color colour;

        public MapMarkerUI marker;

        public bool discovered;
        public bool completed;
        public bool locked;
    }

    private readonly List<Landmark> locations =
        new List<Landmark>();

    private bool generated;

    public IReadOnlyList<Landmark> Locations => locations;

    private Vector2 XZ(Vector3 position)
    {
        return new Vector2(
            position.x,
            position.z
        );
    }

    public void GenerateLandmarks()
    {
        if (generated || !map || !map.IsReady)
            return;

        if (!markerPrefab || !landmarkContainer)
        {
            Debug.LogError(
                "World landmark references are missing.",
                this
            );

            return;
        }

        ProceduralBiomeGenerator generator =
            map.generator;

        CreateLandmark(
            "Crashed Spaceship",
            "Your journey began here. The area surrounding " +
            "your crashed spaceship remains permanently revealed.",
            XZ(map.streamer.ShipMapPosition),
            LandmarkType.Ship,
            BiomeType.Plains,
            shipIcon,
            shipColour
        );

        if (generator.HasStormShrines)
        {
            CreateLandmark(
                "Plains Shrine",
                "A mysterious shrine overlooking the plains. " +
                "Defeat its guardian to reveal this region.",
                generator.SummitXZ,
                LandmarkType.Guardian,
                BiomeType.Plains,
                map.plainsBossPortrait,
                plainsColour
            );
        }

        CreateLandmark(
            "Frozen Cavern",
            "An ancient creature lies within the frozen cavern. " +
            "Defeat its guardian to reveal the ice region.",
            XZ(map.streamer.IceCaveMapPosition),
            LandmarkType.Guardian,
            BiomeType.Ice,
            map.iceBossPortrait,
            iceColour
        );

        if (generator.SwampTreePlanned)
        {
            CreateLandmark(
                "Ancient Willow",
                "A colossal willow rises above the poisoned swamp. " +
                "Defeat its guardian to reveal this region.",
                XZ(generator.SwampTreePosition),
                LandmarkType.Guardian,
                BiomeType.Swamp,
                map.swampBossPortrait,
                swampColour
            );
        }

        if (generator.VillagePlanned)
        {
            CreateLandmark(
                "Desert Village",
                "A forgotten settlement buried beneath the sands. " +
                "Defeat its guardian to reveal this region.",
                XZ(generator.VillagePosition),
                LandmarkType.Guardian,
                BiomeType.Desert,
                map.desertBossPortrait,
                desertColour
            );
        }

        CreateLandmark(
            "Central Kingdom",
            "The final challenge awaits within the kingdom.",
            map.MapCentre,
            LandmarkType.Kingdom,
            BiomeType.Plains,
            kingdomIcon,
            kingdomColour
        );

        generated = true;

        RefreshLandmarks();
    }

    private void CreateLandmark(
        string title,
        string description,
        Vector2 position,
        LandmarkType type,
        BiomeType biome,
        Texture2D icon,
        Color colour)
    {
        MapMarkerUI marker = Instantiate(
            markerPrefab,
            landmarkContainer,
            false
        );

        marker.name = title;

        Landmark location = new Landmark
        {
            title = title,
            description = description,
            position = position,
            type = type,
            biome = biome,
            icon = icon,
            colour = colour,
            marker = marker
        };

        locations.Add(location);
    }

    public bool KingdomUnlocked()
    {
        return
            map.BiomeCleared(BiomeType.Plains) &&
            map.BiomeCleared(BiomeType.Ice) &&
            map.BiomeCleared(BiomeType.Desert) &&
            map.BiomeCleared(BiomeType.Swamp);
    }

    public int GuardiansDefeated()
    {
        int count = 0;

        if (map.BiomeCleared(BiomeType.Plains))
            count++;

        if (map.BiomeCleared(BiomeType.Ice))
            count++;

        if (map.BiomeCleared(BiomeType.Desert))
            count++;

        if (map.BiomeCleared(BiomeType.Swamp))
            count++;

        return count;
    }

    public void RefreshLandmarks()
    {
        foreach (Landmark location in locations)
        {
            switch (location.type)
            {
                case LandmarkType.Ship:

                    location.discovered = true;

                    location.marker.Setup(
                        location.icon,
                        shipColour,
                        "S",
                        false,
                        false
                    );

                    break;

                case LandmarkType.Guardian:

                    location.completed =
                        map.BiomeCleared(location.biome);

                    location.discovered =
                        location.completed ||
                        (minimapMarkers &&
                         minimapMarkers.IsDiscovered(
                             location.biome
                         ));

                    if (location.completed)
                    {
                        location.marker.Setup(
                            location.icon,
                            completedColour,
                            "B",
                            true,
                            false
                        );
                    }
                    else if (location.discovered)
                    {
                        location.marker.Setup(
                            location.icon,
                            location.colour,
                            "!",
                            false,
                            true
                        );
                    }
                    else
                    {
                        location.marker.Setup(
                            unknownIcon,
                            Color.white,
                            "?",
                            false,
                            false
                        );
                    }

                    break;

                case LandmarkType.Kingdom:

                    location.locked = !KingdomUnlocked();

                    location.marker.Setup(
                        location.locked
                            ? lockedKingdomIcon
                            : kingdomIcon,
                        location.locked
                            ? Color.gray
                            : kingdomColour,
                        location.locked ? "?" : "K",
                        false,
                        !location.locked
                    );

                    break;
            }
        }

        UpdatePositions();
    }

    public void UpdatePositions()
    {
        foreach (Landmark location in locations)
        {
            Vector2 uv = map.GetMapUV(
                location.position
            );

            Vector2 position = Vector2.Scale(
                uv - Vector2.one * .5f,
                landmarkContainer.rect.size
            );

            location.marker.SetPosition(position);
        }
    }

    public Landmark FindLandmark(Vector2 localPosition)
    {
        Landmark closest = null;
        float nearest = 30f;

        foreach (Landmark location in locations)
        {
            Vector2 uv = map.GetMapUV(
                location.position
            );

            Vector2 position = Vector2.Scale(
                uv - Vector2.one * .5f,
                landmarkContainer.rect.size
            );

            float distance = Vector2.Distance(
                position,
                localPosition
            );

            if (distance < nearest)
            {
                nearest = distance;
                closest = location;
            }
        }

        return closest;
    }

    public string GetDescription(Landmark location)
    {
        if (location.type == LandmarkType.Kingdom &&
            location.locked)
        {
            return
                "Defeat all four regional guardians. " +
                "Progress: " +
                GuardiansDefeated() +
                " / 4";
        }

        if (location.type == LandmarkType.Guardian)
        {
            if (location.completed)
                return "Guardian defeated. Region permanently revealed.";

            if (!location.discovered)
                return "An unknown guardian awaits. " +
                       "Approach this location to discover it.";
        }

        return location.description;
    }

    public Texture2D GetIcon(Landmark location)
    {
        if (location.type == LandmarkType.Kingdom &&
            location.locked)
            return lockedKingdomIcon;

        if (location.type == LandmarkType.Guardian &&
            !location.discovered)
            return unknownIcon;

        return location.icon;
    }
}