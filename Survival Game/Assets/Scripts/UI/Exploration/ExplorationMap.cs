using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ExplorationMap : MonoBehaviour
{
    [Header("World References")]
    public ProceduralTerrainStreamer streamer;
    public ProceduralBiomeGenerator generator;
    public WorldDifficultyManager difficultyManager;

    [Header("Map Settings")]
    [Range(128, 1024)]
    public int resolution = 512;

    public float minimapSize = 270f;
    public float minimapRadius = 180f;

    [Header("Exploration")]
    public float revealRadius = 65f;
    public float fadeDuration = 45f;

    [Header("Boss Detection")]
    public float bossDetectionRange = 350f;

    public Texture2D iceBossPortrait;
    public Texture2D plainsBossPortrait;
    public Texture2D swampBossPortrait;
    public Texture2D desertBossPortrait;

    [Header("Waypoints")]
    public int maximumWaypoints = 10;
    private bool trackingLandmark;
    private Vector2 trackedLandmarkPosition;

    public bool TrackingLandmark => trackingLandmark;

    public Vector2 TrackedLandmarkPosition =>
        trackedLandmarkPosition;

    [Header("Interface")]
    public GameObject inventoryWindow;
    public GameObject crosshair;
    [SerializeField] private WorldMapUI worldMapUI;

    [Header("Colours")]
    public Color fogColour = new Color32(238, 241, 245, 255);
    public Color gold = new Color32(218, 181, 106, 255);
    public Color plainsColour = new Color32(121, 157, 90, 255);
    public Color iceColour = new Color32(195, 224, 235, 255);
    public Color desertColour = new Color32(215, 177, 105, 255);
    public Color swampColour = new Color32(65, 109, 89, 255);

    private const int PreviewSize = 128;
    private const int MiniSize = 192;

    private Texture2D minimapTexture;
    private Texture2D worldTexture;
    private Texture2D circleTexture;
    private Texture2D playerArrow;

    private Color32[] terrain;
    private Color32[] clouds;
    private Color32[] worldPixels;
    private Color32[] miniPixels;

    private BiomeType[] biomes;
    private float[] revealedUntil;
    private byte[] shipVisibility;

    private int mapSize;

    private Transform player;
    private Vector2 centre;
    private float worldRadius;

    private bool ready;
    private bool mapOpen;
    private bool prepared;

    private float nextRefresh;

    private Vector2 lastPosition;
    private bool hasLastPosition;

    private readonly List<Vector2> waypoints =
        new List<Vector2>();

    private int trackedWaypoint = -1;

    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private float previousTimeScale;
    private bool previousCrosshair;

    private GUIStyle smallStyle;

    private readonly Color dark =
        new Color32(23, 33, 47, 245);

    private readonly Color cyan =
        new Color32(89, 221, 246, 255);

    [Header("Minimap UI")]
    [SerializeField] private GameObject minimapRoot;
    [SerializeField] private RawImage terrainImage;
    [SerializeField] private RawImage fogImage;
    [SerializeField] private RectTransform markerContainer;
    [SerializeField] private Image playerArrowImage;

    [Header("Ship Discovery")]
    [SerializeField] private float shipRevealRadius = 180f;
    [SerializeField] private float shipFeatherDistance = 60f;

    private Sprite arrowSprite;

    public static bool MapOpen { get; private set; }

    public bool IsReady => ready;

    public Transform MapPlayer => player;

    public Vector2 MapCentre => centre;

    public IReadOnlyList<Vector2> Waypoints => waypoints;

    public int TrackedWaypoint => trackedWaypoint;

    public Texture2D WorldMapTexture => worldTexture;

    public Sprite PlayerArrowSprite => arrowSprite;

    public float WorldRadius => worldRadius;

    public Vector2 CurrentPlayerPosition => PlayerPosition();

    public Vector2 GetMapUV(Vector2 position)
    {
        return WorldToUV(position);
    }

    public Vector2 GetWorldPosition(Vector2 uv)
    {
        return UVToWorld(uv);
    }

    public int AddWaypoint(Vector2 position)
    {
        if (waypoints.Count >= maximumWaypoints)
            return -1;

        if (Vector2.Distance(position, centre) > worldRadius)
            return -1;

        waypoints.Add(position);

        return waypoints.Count - 1;
    }

    public void TrackWaypoint(int index)
    {
        if (index < 0 || index >= waypoints.Count)
            return;

        trackingLandmark = false;

        trackedWaypoint =
            trackedWaypoint == index ? -1 : index;
    }
    public void RemoveWaypoint(int index)
    {
        if (index < 0 || index >= waypoints.Count)
            return;

        if (trackedWaypoint == index)
            trackedWaypoint = -1;

        else if (trackedWaypoint > index)
            trackedWaypoint--;

        waypoints.RemoveAt(index);
    }

    public void CloseWorldMap()
    {
        CloseMap();
    }

    public bool BiomeCleared(BiomeType biome)
    {
        return Unlocked(biome);
    }

    // =========================================
    // INITIALISATION
    // =========================================

    private IEnumerator Start()
    {
        if (!streamer)
            streamer =
                FindFirstObjectByType<ProceduralTerrainStreamer>();

        if (!generator)
            generator =
                FindFirstObjectByType<ProceduralBiomeGenerator>();

        if (!difficultyManager)
            difficultyManager =
                FindFirstObjectByType<WorldDifficultyManager>();

        if (!streamer || !generator)
        {
            Debug.LogError("Missing exploration map references.");
            yield break;
        }

        while (!streamer.WorldReady)
            yield return null;

        if (!prepared)
            PrepareMap(streamer, generator);

        if (!prepared)
            yield break;

        ready = true;

        StampTrail();
        RefreshMinimap();

        yield return ImproveMapDetail();
    }

    public void PrepareMap(
        ProceduralTerrainStreamer terrainStreamer,
        ProceduralBiomeGenerator biomeGenerator)
    {
        if (prepared)
            return;

        streamer = terrainStreamer;
        generator = biomeGenerator;

        player = streamer.NavigationPlayer;
        centre = streamer.NavigationCentre;
        worldRadius = streamer.NavigationRadius;

        if (!player || worldRadius <= 0f)
            return;

        if (!difficultyManager)
            difficultyManager =
                FindFirstObjectByType<WorldDifficultyManager>();

        resolution = Mathf.Clamp(resolution, 128, 1024);

        mapSize = resolution;

        int count = mapSize * mapSize;

        terrain = new Color32[count];
        clouds = new Color32[count];
        biomes = new BiomeType[count];
        worldPixels = new Color32[count];
        revealedUntil = new float[count];

        miniPixels = new Color32[MiniSize * MiniSize];

        minimapTexture = MakeTexture(MiniSize);
        worldTexture = MakeTexture(mapSize);

        circleTexture = CreateCircle();
        playerArrow = CreateArrow();

        if (terrainImage != null)
        {
            terrainImage.texture = minimapTexture;
            terrainImage.color = Color.white;
        }

        if (fogImage != null)
        {
            fogImage.gameObject.SetActive(false);
        }

        if (playerArrowImage != null)
        {
            arrowSprite = Sprite.Create(
                playerArrow,
                new Rect(
                    0,
                    0,
                    playerArrow.width,
                    playerArrow.height
                ),
                new Vector2(.5f, .5f)
            );

            playerArrowImage.sprite = arrowSprite;
            playerArrowImage.color = Color.white;
            playerArrowImage.preserveAspect = true;
        }

        GeneratePreview();
        CacheShipVisibility();

        prepared = true;
    }

    private Texture2D MakeTexture(int size)
    {
        Texture2D texture = new Texture2D(
            size,
            size,
            TextureFormat.RGBA32,
            false
        );

        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;

        return texture;
    }

    // =========================================
    // FAST MAP PREVIEW
    // =========================================

    private void GeneratePreview()
    {
        for (int y = 0; y < PreviewSize; y++)
        {
            for (int x = 0; x < PreviewSize; x++)
            {
                Vector2 uv = new Vector2(
                    (x + .5f) / PreviewSize,
                    (y + .5f) / PreviewSize
                );

                Vector2 world = UVToWorld(uv);

                SampleTerrain(
                    world,
                    false,
                    out Color32 colour,
                    out BiomeType biome
                );

                Color32 cloud = CloudColour(uv);

                int x0 = x * mapSize / PreviewSize;
                int x1 = (x + 1) * mapSize / PreviewSize;

                int y0 = y * mapSize / PreviewSize;
                int y1 = (y + 1) * mapSize / PreviewSize;

                for (int py = y0; py < y1; py++)
                {
                    for (int px = x0; px < x1; px++)
                    {
                        int index = py * mapSize + px;

                        terrain[index] = colour;
                        biomes[index] = biome;
                        clouds[index] = cloud;
                    }
                }
            }
        }
    }

    private IEnumerator ImproveMapDetail()
    {
        float started = Time.realtimeSinceStartup;

        for (int y = 0; y < mapSize; y++)
        {
            for (int x = 0; x < mapSize; x++)
            {
                int index = y * mapSize + x;

                Vector2 uv = new Vector2(
                    (x + .5f) / mapSize,
                    (y + .5f) / mapSize
                );

                Vector2 world = UVToWorld(uv);

                clouds[index] = CloudColour(uv);

                if ((world - centre).sqrMagnitude
                    <= worldRadius * worldRadius)
                {
                    SampleTerrain(
                        world,
                        true,
                        out terrain[index],
                        out biomes[index]
                    );
                }

                if ((x & 31) == 0 &&
                    Time.realtimeSinceStartup - started > .002f)
                {
                    yield return null;

                    started = Time.realtimeSinceStartup;
                }
            }

            if (mapOpen && y % 64 == 0)
                RefreshWorldMap();
        }

        if (mapOpen)
            RefreshWorldMap();
    }

    private void SampleTerrain(
        Vector2 world,
        bool detailed,
        out Color32 result,
        out BiomeType biome)
    {
        if ((world - centre).sqrMagnitude >
            worldRadius * worldRadius)
        {
            result = fogColour;
            biome = BiomeType.Plains;
            return;
        }

        generator.GetBiomeBlend(
            world.x,
            world.y,
            out float snow,
            out float plains,
            out float desert,
            out float swamp
        );

        biome = BiomeType.Plains;

        float strongest = plains;

        if (snow > strongest)
        {
            strongest = snow;
            biome = BiomeType.Ice;
        }

        if (desert > strongest)
        {
            strongest = desert;
            biome = BiomeType.Desert;
        }

        if (swamp > strongest)
            biome = BiomeType.Swamp;

        Color colour =
            iceColour * snow +
            plainsColour * plains +
            desertColour * desert +
            swampColour * swamp;

        float noise = Mathf.PerlinNoise(
            world.x * .012f + 200f,
            world.y * .012f + 200f
        );

        float brightness = .84f + noise * .25f;

        if (detailed)
        {
            float height = generator.SampleWorldHeight(
                world.x,
                world.y
            );

            if (!float.IsNaN(height) &&
                !float.IsInfinity(height))
            {
                brightness += Mathf.Clamp(
                    height * .001f,
                    -.12f,
                    .16f
                );
            }
        }

        colour *= brightness;
        colour.a = 1f;

        result = colour;
    }

    // =========================================
    // SOFT CLOUDS
    // =========================================

    private Color32 CloudColour(Vector2 uv)
    {
        float large = Mathf.PerlinNoise(
            uv.x * 12f + 13f,
            uv.y * 12f + 23f
        );

        float medium = Mathf.PerlinNoise(
            uv.x * 35f + 80f,
            uv.y * 35f + 60f
        );

        float fine = Mathf.PerlinNoise(
            uv.x * 90f + 110f,
            uv.y * 90f + 70f
        );

        float cloud =
            large * .55f +
            medium * .30f +
            fine * .15f;

        cloud = Mathf.SmoothStep(
            0f,
            1f,
            Mathf.InverseLerp(.23f, .76f, cloud)
        );

        Color shadow = new Color32(
            184, 201, 218, 255
        );

        Color light = Color.Lerp(
            fogColour,
            Color.white,
            .72f
        );

        return Color.Lerp(shadow, light, cloud);
    }

    // =========================================
    // EXPLORATION
    // =========================================

    private Vector2 PlayerPosition()
    {
        return new Vector2(
            player.position.x,
            player.position.z
        );
    }

    private Vector2 WorldToUV(Vector2 world)
    {
        return (world - centre) /
            (worldRadius * 2f) +
            Vector2.one * .5f;
    }

    private Vector2 UVToWorld(Vector2 uv)
    {
        return centre +
            (uv - Vector2.one * .5f) *
            worldRadius * 2f;
    }

    private void StampTrail()
    {
        Vector2 current = PlayerPosition();

        // Ignore vertical movement completely.
        // Connect horizontal positions continuously.

        if (!hasLastPosition ||
            Vector2.Distance(lastPosition, current) >
            Mathf.Max(120f, revealRadius * 3f))
        {
            lastPosition = current;
            hasLastPosition = true;
        }

        Vector2 a = WorldToUV(lastPosition) * mapSize;
        Vector2 b = WorldToUV(current) * mapSize;

        float radius = Mathf.Max(
            2f,
            revealRadius / (worldRadius * 2f) * mapSize
        );

        int minX = Mathf.Max(
            0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - radius)
        );

        int maxX = Mathf.Min(
            mapSize - 1,
            Mathf.CeilToInt(Mathf.Max(a.x, b.x) + radius)
        );

        int minY = Mathf.Max(
            0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - radius)
        );

        int maxY = Mathf.Min(
            mapSize - 1,
            Mathf.CeilToInt(Mathf.Max(a.y, b.y) + radius)
        );

        Vector2 segment = b - a;

        float lengthSquared =
            Mathf.Max(.0001f, segment.sqrMagnitude);

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 point =
                    new Vector2(x + .5f, y + .5f);

                float t = Mathf.Clamp01(
                    Vector2.Dot(point - a, segment) /
                    lengthSquared
                );

                Vector2 nearest = a + segment * t;

                float distance =
                    Vector2.Distance(point, nearest);

                if (distance > radius)
                    continue;

                float strength = 1f - Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.InverseLerp(
                        radius * .45f,
                        radius,
                        distance
                    )
                );

                int index = y * mapSize + x;

                revealedUntil[index] = Mathf.Max(
                    revealedUntil[index],
                    Time.time + fadeDuration * strength
                );
            }
        }

        lastPosition = current;
    }

    private bool Unlocked(BiomeType biome)
    {
        return difficultyManager &&
               difficultyManager.IsBiomeUnlocked(biome);
    }

    private Color32 SamplePixel(int index)
    {
        if (Unlocked(biomes[index]))
            return terrain[index];

        float visibility = Mathf.Clamp01(
            (revealedUntil[index] - Time.time) /
            Mathf.Max(.1f, fadeDuration)
        );

        visibility = Mathf.Max(visibility, shipVisibility[index] / 255f);

        visibility = Mathf.SmoothStep(
            0f, 1f, visibility
        );

        return Color32.Lerp(
            clouds[index],
            terrain[index],
            visibility
        );
    }

    private Color32 SampleMap(Vector2 world)
    {
        Vector2 uv = WorldToUV(world);

        float px = Mathf.Clamp(
            uv.x * mapSize - .5f,
            0f,
            mapSize - 1f
        );

        float py = Mathf.Clamp(
            uv.y * mapSize - .5f,
            0f,
            mapSize - 1f
        );

        int x = (int)px;
        int y = (int)py;

        int x1 = Mathf.Min(x + 1, mapSize - 1);
        int y1 = Mathf.Min(y + 1, mapSize - 1);

        if ((world - centre).sqrMagnitude >
            worldRadius * worldRadius)
            return clouds[y * mapSize + x];

        Color32 bottom = Color32.Lerp(
            SamplePixel(y * mapSize + x),
            SamplePixel(y * mapSize + x1),
            px - x
        );

        Color32 top = Color32.Lerp(
            SamplePixel(y1 * mapSize + x),
            SamplePixel(y1 * mapSize + x1),
            px - x
        );

        return Color32.Lerp(bottom, top, py - y);
    }

    private void RefreshMinimap()
    {
        Vector2 position = PlayerPosition();

        for (int y = 0; y < MiniSize; y++)
        {
            for (int x = 0; x < MiniSize; x++)
            {
                int index = y * MiniSize + x;

                Vector2 offset = new Vector2(
                    (x + .5f) / MiniSize * 2f - 1f,
                    (y + .5f) / MiniSize * 2f - 1f
                );

                if (offset.sqrMagnitude > 1f)
                {
                    miniPixels[index] =
                        new Color32(0, 0, 0, 0);

                    continue;
                }

                miniPixels[index] = SampleMap(
                    position + offset * minimapRadius
                );
            }
        }

        minimapTexture.SetPixels32(miniPixels);
        minimapTexture.Apply(false);
    }

    private void RefreshWorldMap()
    {
        for (int y = 0; y < mapSize; y++)
        {
            for (int x = 0; x < mapSize; x++)
            {
                int index = y * mapSize + x;

                float u =
                    (x + .5f) / mapSize * 2f - 1f;

                float v =
                    (y + .5f) / mapSize * 2f - 1f;

                worldPixels[index] =
                    u * u + v * v > 1f
                    ? clouds[index]
                    : SamplePixel(index);
            }
        }

        worldTexture.SetPixels32(worldPixels);
        worldTexture.Apply(false);
    }

    // =========================================
    // INPUT
    // =========================================

    private void Update()
    {
        if (!ready || !player || !streamer)
            return;

        if (streamer.IsInsideCave)
        {
            hasLastPosition = false;

            if (mapOpen)
                CloseMap();

            return;
        }

        Keyboard keyboard = Keyboard.current;

        if (keyboard != null &&
            keyboard.mKey.wasPressedThisFrame)
        {
            if (mapOpen)
                CloseMap();
            else
                OpenMap();

            return;
        }

        if (mapOpen)
            return;

        if (Time.time >= nextRefresh)
        {
            nextRefresh = Time.time + .12f;

            StampTrail();
            RefreshMinimap();
        }

        if (trackedWaypoint >= 0 &&
            Vector2.Distance(
                PlayerPosition(),
                waypoints[trackedWaypoint]
            ) < 5f)
        {
            trackedWaypoint = -1;
        }

        if (trackingLandmark && Vector2.Distance(PlayerPosition(), trackedLandmarkPosition) < 10f)
        {
            trackingLandmark = false;
        }
    }

    private void OpenMap()
    {
        if (Time.timeScale <= 0f)
            return;

        if (inventoryWindow &&
            inventoryWindow.activeInHierarchy)
            return;

        if (!worldMapUI)
        {
            Debug.LogError("WorldMapUI is not assigned.");
            return;
        }

        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        previousTimeScale = Time.timeScale;

        mapOpen = true;
        MapOpen = true;

        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (crosshair)
        {
            previousCrosshair = crosshair.activeSelf;
            crosshair.SetActive(false);
        }

        StampTrail();
        RefreshWorldMap();

        worldMapUI.ShowMap();
    }

    private void CloseMap()
    {
        if (!mapOpen)
            return;

        mapOpen = false;
        MapOpen = false;

        if (worldMapUI)
            worldMapUI.HideMap();

        Time.timeScale = previousTimeScale;

        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;

        if (crosshair)
            crosshair.SetActive(previousCrosshair);
    }

    // =========================================
    // MAP COORDINATES
    // =========================================

    private Vector2 ScreenMiddle()
    {
        return new Vector2(
            Screen.width * .5f,
            Screen.height * .5f
        );
    }

    private float UIScale()
    {
        return Mathf.Clamp(
            Screen.height / 1080f,
            .65f,
            1.5f
        );
    }

    // =========================================
    // RENDERING
    // =========================================

    private void OnGUI()
    {
        if (!ready || !player || !streamer ||
            streamer.IsInsideCave ||
            mapOpen ||
            Event.current.type != EventType.Repaint)
            return;

        SetupStyles();

        Color previous = GUI.color;
        int previousDepth = GUI.depth;

        GUI.depth = -100;

        DrawNavigation();

        GUI.color = previous;
        GUI.depth = previousDepth;
    }

    private void SetupStyles()
    {
        if (smallStyle == null)
        {
            smallStyle = new GUIStyle(GUI.skin.label);
            smallStyle.alignment = TextAnchor.MiddleCenter;
            smallStyle.fontStyle = FontStyle.Bold;
            smallStyle.normal.textColor = Color.white;
        }

        smallStyle.fontSize = Mathf.RoundToInt(15f * UIScale());
    }

    private void Fill(Rect rect, Color colour)
    {
        GUI.color = colour;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void Text(
        Rect rect,
        string value,
        GUIStyle style,
        Color colour)
    {
        GUI.color = colour;
        GUI.Label(rect, value, style);
        GUI.color = Color.white;
    }


    private void DrawNavigation()
    {
        Vector2 destination;

        if (trackingLandmark)
        {
            destination = trackedLandmarkPosition;
        }
        else if (trackedWaypoint >= 0 &&
                 trackedWaypoint < waypoints.Count)
        {
            destination = waypoints[trackedWaypoint];
        }
        else
        {
            return;
        }

        Camera cam = Camera.main;

        if (!cam)
            return;

        float distance =
            Vector2.Distance(destination, PlayerPosition());

        float height = generator.SampleWorldHeight(
            destination.x,
            destination.y
        );

        if (float.IsNaN(height) ||
            float.IsInfinity(height))
            height = player.position.y;

        Vector3 target = new Vector3(
            destination.x,
            height + 3f,
            destination.y
        );

        Vector3 screen = cam.WorldToScreenPoint(target);

        Vector2 middle = ScreenMiddle();

        Vector2 point = new Vector2(
            screen.x,
            Screen.height - screen.y
        );

        Vector2 offset = point - middle;

        if (screen.z < 0f)
        {
            offset = -offset;

            if (offset.sqrMagnitude < 1f)
                offset = Vector2.up;

            offset = offset.normalized *
                Mathf.Max(Screen.width, Screen.height);
        }

        float limit = Mathf.Max(
            Mathf.Abs(offset.x) /
            (Screen.width * .43f),

            Mathf.Abs(offset.y) /
            (Screen.height * .36f)
        );

        if (limit > 1f)
            offset /= limit;

        point = middle + offset;

        float s = UIScale();

        DrawMarker(point, cyan, 28f * s);

        Rect distanceRect = new Rect(
            point.x - 52f * s,
            point.y + 21f * s,
            104f * s,
            28f * s
        );

        Fill(distanceRect, dark);

        Text(
            distanceRect,
            Mathf.RoundToInt(distance) + " m",
            smallStyle,
            Color.white
        );
    }

    // =========================================
    // ICONS
    // =========================================

    private void DrawMarker(
        Vector2 position,
        Color colour,
        float size)
    {
        Matrix4x4 previous = GUI.matrix;

        GUIUtility.RotateAroundPivot(45f, position);

        Fill(
            new Rect(
                position.x - size * .5f,
                position.y - size * .5f,
                size,
                size
            ),
            dark
        );

        Fill(
            new Rect(
                position.x - size * .36f,
                position.y - size * .36f,
                size * .72f,
                size * .72f
            ),
            colour
        );

        GUI.matrix = previous;

        DrawCircle(position, size * .3f, Color.white);
    }

    private void DrawCircle(
        Vector2 position,
        float size,
        Color colour)
    {
        GUI.color = colour;

        GUI.DrawTexture(
            new Rect(
                position.x - size * .5f,
                position.y - size * .5f,
                size,
                size
            ),
            circleTexture
        );

        GUI.color = Color.white;
    }

    private Texture2D CreateCircle()
    {
        Texture2D texture = MakeTexture(128);

        for (int y = 0; y < 128; y++)
        {
            for (int x = 0; x < 128; x++)
            {
                float distance = Vector2.Distance(
                    new Vector2(x, y),
                    new Vector2(63.5f, 63.5f)
                );

                float alpha = Mathf.Clamp01(
                    63.5f - distance
                );

                texture.SetPixel(
                    x, y,
                    new Color(1f, 1f, 1f, alpha)
                );
            }
        }

        texture.Apply(false);

        return texture;
    }

    private Texture2D CreateArrow()
    {
        Texture2D texture = MakeTexture(64);

        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                float dx = Mathf.Abs(x - 31.5f);

                float width = (63f - y) * .43f;

                bool inside =
                    dx <= width &&
                    y >= 18f - dx * .55f;

                bool border =
                    dx > width - 3f ||
                    y < 21f - dx * .55f;

                Color colour = Color.clear;

                if (inside)
                {
                    colour = border
                        ? new Color32(34, 50, 67, 255)
                        : new Color32(73, 224, 255, 255);
                }

                texture.SetPixel(x, y, colour);
            }
        }

        texture.Apply(false);

        return texture;
    }

    private void OnDisable()
    {
        CloseMap();
    }

    private void OnDestroy()
    {
        if (minimapTexture)
            Destroy(minimapTexture);

        if (worldTexture)
            Destroy(worldTexture);

        if (circleTexture)
            Destroy(circleTexture);

        if (playerArrow)
            Destroy(playerArrow);

        if (arrowSprite)
            Destroy(arrowSprite);
    }

    private void LateUpdate()
    {
        if (!ready || !player || !streamer)
            return;

        bool visible = !mapOpen && !streamer.IsInsideCave;

        if (minimapRoot != null &&
            minimapRoot.activeSelf != visible)
        {
            minimapRoot.SetActive(visible);
        }

        if (!visible || !playerArrowImage)
            return;

        Camera cam = Camera.main;

        float rotation = cam
            ? cam.transform.eulerAngles.y
            : player.eulerAngles.y;

        playerArrowImage.rectTransform.localRotation =
            Quaternion.Euler(0f, 0f, -rotation);
    }

    private void CacheShipVisibility()
    {
        shipVisibility = new byte[mapSize * mapSize];
        Vector3 ship = streamer.ShipMapPosition;

        Vector2 shipXZ = new Vector2(ship.x, ship.z);

        float outerRadius =
            shipRevealRadius + shipFeatherDistance;

        Vector2 pixelCentre = WorldToUV(shipXZ) * mapSize;

        int radiusPixels = Mathf.CeilToInt(
            outerRadius / (worldRadius * 2f) * mapSize
        );

        int minX = Mathf.Max(
            0,
            Mathf.FloorToInt(pixelCentre.x) - radiusPixels
        );

        int maxX = Mathf.Min(
            mapSize - 1,
            Mathf.CeilToInt(pixelCentre.x) + radiusPixels
        );

        int minY = Mathf.Max(
            0,
            Mathf.FloorToInt(pixelCentre.y) - radiusPixels
        );

        int maxY = Mathf.Min(
            mapSize - 1,
            Mathf.CeilToInt(pixelCentre.y) + radiusPixels
        );

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 uv = new Vector2(
                    (x + .5f) / mapSize,
                    (y + .5f) / mapSize
                );

                float distance = Vector2.Distance(
                    UVToWorld(uv),
                    shipXZ
                );

                if (distance > outerRadius)
                    continue;

                float strength = 1f - Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.InverseLerp(
                        shipRevealRadius,
                        outerRadius,
                        distance
                    )
                );

                int index = y * mapSize + x;

                shipVisibility[index] = (byte)Mathf.RoundToInt(255f * strength);
            }
        }
    }

    public void TrackLandmark(Vector2 position)
    {
        if (trackingLandmark &&
            Vector2.Distance(
                trackedLandmarkPosition,
                position
            ) < .1f)
        {
            trackingLandmark = false;
            return;
        }

        trackedWaypoint = -1;

        trackedLandmarkPosition = position;
        trackingLandmark = true;
    }

    public bool IsTrackingLandmark(Vector2 position)
    {
        return trackingLandmark &&
            Vector2.Distance(
                trackedLandmarkPosition,
                position
            ) < .1f;
    }
}
