using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public partial class ExplorationMap
{
    [Header("Cave Map References")]
    [SerializeField] private GameObject caveMapRoot;
    [SerializeField] private RawImage caveTerrain;
    [SerializeField] private Image cavePlayerIcon;
    [SerializeField] private Button caveCloseButton;
    [SerializeField] private CanvasGroup caveMapGroup;
    [SerializeField] private Material caveMapMaterial;

    [Header("Cave Exploration")]
    [SerializeField] private LayerMask caveObstacleMask;

    [SerializeField] private float caveMapRadius = 55f;
    [SerializeField] private float caveVisibility = 18f;
    [SerializeField] private float caveRayHeight = 1.2f;

    [Range(32, 180)]
    [SerializeField] private int caveRayCount = 96;

    [Range(64, 256)]
    [SerializeField] private int caveResolution = 128;

    [SerializeField] private float caveRefreshInterval = .15f;

    [Header("Cave Colours")]
    [SerializeField]
    private Color caveFloorColour =
        new Color32(106, 155, 186, 255);

    [SerializeField]
    private Color caveWallColour =
        new Color32(31, 65, 97, 255);

    [Header("Cave Map Animation")]
    [SerializeField] private float caveFadeSpeed = 8f;

    private Texture2D caveTexture;
    private Color32[] cavePixels;

    private float[] caveDistances;

    private Material originalMinimapMaterial;

    private bool caveInitialised;
    private bool inCaveMode;
    private bool caveMapOpen;

    private float nextCaveRefresh;
    private float caveFade;

    private int caveSize;
    private int caveRays;

    private Vector2 lastCavePosition;

    [Header("Cave Appearance")]
    [SerializeField] private UnityEngine.UI.Image goldRing;
    [SerializeField] private UnityEngine.UI.Image dayBadgeBorder;
    [SerializeField] private UnityEngine.UI.Image minimapBorder;
    [SerializeField] private TMPro.TMP_Text caveDayText;

    [SerializeField]
    private Color frostColour =
        new Color32(157, 220, 255, 255);

    [SerializeField]
    private Color frostBorderColour =
        new Color32(13, 36, 59, 255);

    private Color originalRingColour;
    private Color originalDayBorderColour;
    private Color originalBorderColour;
    private Color originalDayTextColour;

    [Header("Outdoor Clock UI")]
    [SerializeField] private GameObject dayBadge;
    [SerializeField] private GameObject timeBadge;
    [SerializeField] private GameObject celestialMarker;

    private void InitialiseCaveMap()
    {
        if (caveInitialised)
            return;

        caveSize = Mathf.Clamp(
            caveResolution,
            64,
            256
        );

        caveRays = Mathf.Clamp(
            caveRayCount,
            32,
            180
        );

        caveTexture = new Texture2D(
            caveSize,
            caveSize,
            TextureFormat.RGBA32,
            false
        );

        caveTexture.name = "Frozen Cavern Map";

        caveTexture.filterMode = FilterMode.Bilinear;
        caveTexture.wrapMode = TextureWrapMode.Clamp;

        cavePixels = new Color32[caveSize * caveSize];
        caveDistances = new float[caveRays];

        if (terrainImage)
            originalMinimapMaterial = terrainImage.material;

        if (caveCloseButton)
        {
            caveCloseButton.onClick.AddListener(
                CloseCaveMap
            );
        }

        if (caveMapRoot)
            caveMapRoot.SetActive(false);

        if (caveMapGroup)
            caveMapGroup.alpha = 0f;

        caveInitialised = true;
    }

    private void EnterCaveMapMode()
    {
        if (inCaveMode)
            return;

        InitialiseCaveMap();

        if (mapOpen)
            CloseMap();

        inCaveMode = true;

        if (dayBadge)
            dayBadge.SetActive(true);

        if (timeBadge)
            timeBadge.SetActive(false);

        if (celestialMarker)
            celestialMarker.SetActive(false);

        if (goldRing)
        {
            originalRingColour = goldRing.color;
            goldRing.color = frostColour;
        }

        if (dayBadgeBorder)
        {
            originalDayBorderColour = dayBadgeBorder.color;
            dayBadgeBorder.color = frostColour;
        }

        if (minimapBorder)
        {
            originalBorderColour = minimapBorder.color;
            minimapBorder.color = frostBorderColour;
        }

        if (caveDayText)
        {
            originalDayTextColour = caveDayText.color;
            caveDayText.color = frostColour;
        }

        hasLastPosition = false;

        if (markerContainer)
            markerContainer.gameObject.SetActive(false);

        if (terrainImage)
        {
            terrainImage.texture = caveTexture;
            terrainImage.material = caveMapMaterial;
            terrainImage.color = Color.white;
        }

        if (caveTerrain)
        {
            caveTerrain.texture = caveTexture;
            caveTerrain.material = caveMapMaterial;
            caveTerrain.color = Color.white;
        }

        if (cavePlayerIcon)
        {
            cavePlayerIcon.sprite = arrowSprite;
            cavePlayerIcon.color = Color.white;
        }

        RefreshCaveTexture();

        nextCaveRefresh =
            Time.unscaledTime + caveRefreshInterval;
    }

    private void ExitCaveMapMode()
    {
        if (!inCaveMode)
            return;

        if (caveMapOpen)
            CloseCaveMap();

        inCaveMode = false;

        if (dayBadge)
            dayBadge.SetActive(true);

        if (timeBadge)
            timeBadge.SetActive(true);

        if (celestialMarker)
            celestialMarker.SetActive(true);

        if (goldRing)
            goldRing.color = originalRingColour;

        if (dayBadgeBorder)
            dayBadgeBorder.color = originalDayBorderColour;

        if (minimapBorder)
            minimapBorder.color = originalBorderColour;

        if (caveDayText)
            caveDayText.color = originalDayTextColour;

        hasLastPosition = false;

        if (markerContainer)
            markerContainer.gameObject.SetActive(true);

        if (terrainImage)
        {
            terrainImage.texture = minimapTexture;
            terrainImage.material = originalMinimapMaterial;
            terrainImage.color = Color.white;
        }

        if (caveMapRoot)
            caveMapRoot.SetActive(false);

        RefreshMinimap();
    }


    private void UpdateCaveMap()
    {
        if (!inCaveMode)
            EnterCaveMapMode();

        Keyboard keyboard = Keyboard.current;

        if (keyboard != null)
        {
            if (keyboard.mKey.wasPressedThisFrame)
            {
                if (caveMapOpen)
                    CloseCaveMap();
                else
                    OpenCaveMap();

                return;
            }

            if (caveMapOpen &&
                keyboard.escapeKey.wasPressedThisFrame)
            {
                CloseCaveMap();
                return;
            }
        }

        if (caveMapOpen)
        {
            AnimateCaveMap();
            return;
        }

        if (Time.unscaledTime >= nextCaveRefresh)
        {
            nextCaveRefresh =
                Time.unscaledTime + caveRefreshInterval;

            Vector2 currentPosition = PlayerPosition();

            if ((currentPosition - lastCavePosition)
                .sqrMagnitude > .04f)
            {
                RefreshCaveTexture();
            }
        }
    }

    private void OpenCaveMap()
    {
        if (!caveMapRoot ||
            !caveTerrain ||
            !caveMapMaterial)
        {
            Debug.LogWarning(
                "Cave map references are missing.",
                this
            );

            return;
        }

        if (Time.timeScale <= 0f)
            return;

        if (inventoryWindow &&
            inventoryWindow.activeInHierarchy)
            return;

        previousTimeScale = Time.timeScale;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        caveMapOpen = true;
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

        RefreshCaveTexture();

        caveMapRoot.SetActive(true);

        Canvas.ForceUpdateCanvases();

        UpdateCaveAspect();

        caveFade = 0f;

        if (caveMapGroup)
        {
            caveMapGroup.alpha = 0f;
            caveMapGroup.interactable = true;
            caveMapGroup.blocksRaycasts = true;
        }
    }

    private void CloseCaveMap()
    {
        if (!caveMapOpen)
            return;

        caveMapOpen = false;
        mapOpen = false;
        MapOpen = false;

        Time.timeScale = previousTimeScale;

        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;

        if (crosshair)
            crosshair.SetActive(previousCrosshair);

        if (caveMapRoot)
            caveMapRoot.SetActive(false);

        if (caveMapGroup)
        {
            caveMapGroup.alpha = 0f;
            caveMapGroup.interactable = false;
            caveMapGroup.blocksRaycasts = false;
        }
    }

    private void AnimateCaveMap()
    {
        caveFade = Mathf.MoveTowards(
            caveFade,
            1f,
            Time.unscaledDeltaTime * caveFadeSpeed
        );

        if (caveMapGroup)
        {
            caveMapGroup.alpha = Mathf.SmoothStep(
                0f,
                1f,
                caveFade
            );
        }

        if (cavePlayerIcon)
        {
            Camera cam = Camera.main;

            float rotation = cam
                ? cam.transform.eulerAngles.y
                : player.eulerAngles.y;

            cavePlayerIcon.rectTransform.localRotation =
                Quaternion.Euler(0f, 0f, -rotation);
        }
    }

    private void UpdateCaveAspect()
    {
        Rect rect = caveTerrain.rectTransform.rect;

        if (rect.height <= 0f)
            return;

        float aspect = rect.width / rect.height;

        if (aspect >= 1f)
        {
            float height = 1f / aspect;

            caveTerrain.uvRect = new Rect(
                0f,
                (1f - height) * .5f,
                1f,
                height
            );
        }
        else
        {
            caveTerrain.uvRect = new Rect(
                (1f - aspect) * .5f,
                0f,
                aspect,
                1f
            );
        }
    }

    private void RefreshCaveTexture()
    {
        if (!player || !caveTexture)
            return;

        Vector2 playerXZ = PlayerPosition();

        lastCavePosition = playerXZ;

        Vector3 origin =
            player.position +
            Vector3.up * caveRayHeight;

        float visibilityRadius = Mathf.Max(
            1f,
            caveVisibility
        );

        // Detect nearby cave walls.
        for (int i = 0; i < caveRays; i++)
        {
            float angle =
                i * Mathf.PI * 2f / caveRays;

            Vector3 direction = new Vector3(
                Mathf.Cos(angle),
                0f,
                Mathf.Sin(angle)
            );

            if (Physics.Raycast(
                origin,
                direction,
                out RaycastHit hit,
                visibilityRadius,
                caveObstacleMask,
                QueryTriggerInteraction.Ignore))
            {
                caveDistances[i] = hit.distance;
            }
            else
            {
                caveDistances[i] = visibilityRadius;
            }
        }

        for (int y = 0; y < caveSize; y++)
        {
            for (int x = 0; x < caveSize; x++)
            {
                int index = y * caveSize + x;

                Vector2 local = new Vector2(
                    (x + .5f) / caveSize * 2f - 1f,
                    (y + .5f) / caveSize * 2f - 1f
                );

                local *= caveMapRadius;

                float distance = local.magnitude;

                if (distance > visibilityRadius)
                {
                    cavePixels[index] =
                        new Color32(0, 0, 0, 0);

                    continue;
                }

                float angle = Mathf.Atan2(
                    local.y,
                    local.x
                );

                float rayIndex =
                    Mathf.Repeat(
                        angle / (Mathf.PI * 2f),
                        1f
                    ) * caveRays;

                int rayA = Mathf.FloorToInt(rayIndex)
                    % caveRays;

                int rayB = (rayA + 1) % caveRays;

                float wallDistance = Mathf.Lerp(
                    caveDistances[rayA],
                    caveDistances[rayB],
                    rayIndex - Mathf.Floor(rayIndex)
                );

                if (distance > wallDistance)
                {
                    cavePixels[index] =
                        new Color32(0, 0, 0, 0);

                    continue;
                }

                Vector2 world = playerXZ + local;

                float noise = Mathf.PerlinNoise(
                    world.x * .13f + 86f,
                    world.y * .13f + 210f
                );

                float visibility = 1f - Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.InverseLerp(
                        visibilityRadius * .3f,
                        visibilityRadius,
                        distance
                    )
                );

                visibility *= .78f;

                float wall = 0f;

                if (wallDistance < visibilityRadius - .1f)
                {
                    wall = Mathf.SmoothStep(
                        0f,
                        1f,
                        Mathf.InverseLerp(
                            wallDistance - 2f,
                            wallDistance,
                            distance
                        )
                    );
                }

                Color colour = Color.Lerp(
                    caveFloorColour,
                    caveWallColour,
                    wall
                );

                colour *= .86f + noise * .22f;

                colour.a = visibility;

                cavePixels[index] = colour;
            }
        }

        caveTexture.SetPixels32(cavePixels);
        caveTexture.Apply(false);
    }

    private void DisposeCaveMap()
    {
        if (caveCloseButton)
        {
            caveCloseButton.onClick.RemoveListener(
                CloseCaveMap
            );
        }

        if (caveTexture)
            Destroy(caveTexture);
    }
}