using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using TMPro;

public class WorldMapUI : MonoBehaviour,
    IPointerClickHandler,
    IBeginDragHandler,
    IDragHandler,
    IScrollHandler
{
    [Header("Main References")]
    public ExplorationMap map;
    public GameObject worldMapRoot;
    public RectTransform viewport;
    public RectTransform mapContent;

    [Header("Map Layers")]
    public RawImage terrain;
    public RawImage fog;
    public RectTransform landmarks;
    public RectTransform waypoints;
    public Image playerIcon;

    [Header("Marker")]
    public MapMarkerUI markerPrefab;
    public Texture2D waypointIcon;

    [Header("Header")]
    public TMP_Text regionsRevealed;
    public Button closeButton;

    [Header("Zoom Controls")]
    public Button zoomIn;
    public Button zoomOut;
    public Button centrePlayer;

    [Header("Waypoint Panel")]
    public RectTransform waypointPanel;
    public CanvasGroup panelGroup;

    public RawImage panelIcon;
    public TMP_Text panelTitle;
    public TMP_Text panelDescription;
    public TMP_Text panelDistance;

    public Button trackButton;
    public Button deleteButton;

    [Header("Zoom Settings")]
    public float startingZoom = 2.5f;
    public float minimumZoom = 1f;
    public float maximumZoom = 12f;
    public float zoomSpeed = 1.25f;
    public float zoomSmoothness = 14f;

    [Header("Panel Animation")]
    public float panelSpeed = 12f;

    [Header("Colours")]
    public Color normalColour =
        new Color32(228, 197, 138, 255);

    public Color trackedColour =
        new Color32(101, 229, 255, 255);

    private readonly List<MapMarkerUI> markers =
        new List<MapMarkerUI>();

    private float currentZoom;
    private float targetZoom;

    private int selected = -1;

    private Vector2 zoomFocus;
    private Vector2 zoomFocusUV;

    private Vector2 panelOpenPosition;
    private Vector2 panelClosedPosition;

    private TMP_Text trackText;

    private bool initialised;
    private bool dragging;

    [Header("World Landmarks")]
    public WorldLandmarks worldLandmarks;

    private WorldLandmarks.Landmark selectedLandmark;

    private void Initialise()
    {
        if (initialised)
            return;

        closeButton.onClick.AddListener(
            map.CloseWorldMap
        );

        zoomIn.onClick.AddListener(
            () => ChangeZoom(zoomSpeed, Vector2.zero)
        );

        zoomOut.onClick.AddListener(
            () => ChangeZoom(1f / zoomSpeed, Vector2.zero)
        );

        centrePlayer.onClick.AddListener(
            CentreOnPlayer
        );

        trackButton.onClick.AddListener(
            ToggleTracking
        );

        deleteButton.onClick.AddListener(
            DeleteWaypoint
        );

        trackText =
            trackButton.GetComponentInChildren<TMP_Text>(true);

        panelOpenPosition =
            waypointPanel.anchoredPosition;

        panelClosedPosition =
            panelOpenPosition +
            Vector2.right * (waypointPanel.rect.width + 80f);

        terrain.raycastTarget = false;
        fog.raycastTarget = false;
        playerIcon.raycastTarget = false;

        initialised = true;
    }

    // =====================================
    // OPEN AND CLOSE
    // =====================================

    public void ShowMap()
    {
        worldMapRoot.SetActive(true);

        Canvas.ForceUpdateCanvases();

        Initialise();

        selected = -1;

        terrain.texture = map.WorldMapTexture;
        terrain.color = Color.white;

        // Existing texture already contains fog.
        fog.gameObject.SetActive(false);

        playerIcon.sprite = map.PlayerArrowSprite;
        playerIcon.color = Color.white;

        currentZoom = Mathf.Clamp(
            startingZoom,
            minimumZoom,
            maximumZoom
        );

        targetZoom = currentZoom;

        ResizeMap();
        CentreOnPlayer();

        waypointPanel.anchoredPosition =
            panelClosedPosition;

        panelGroup.alpha = 0f;
        panelGroup.interactable = false;
        panelGroup.blocksRaycasts = false;

        RefreshHeader();
        RefreshWaypoints();
        UpdatePlayerIcon();

        selectedLandmark = null;

        if (worldLandmarks)
        {
            worldLandmarks.GenerateLandmarks();
            worldLandmarks.RefreshLandmarks();
        }
    }

    public void HideMap()
    {
        selected = -1;
        dragging = false;

        worldMapRoot.SetActive(false);
    }

    private void Update()
    {
        if (!initialised || !ExplorationMap.MapOpen)
            return;

        Keyboard keyboard = Keyboard.current;

        if (keyboard != null)
        {
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (selected >= 0 ||
                    selectedLandmark != null)
                {
                    ClosePanel();
                }
                else
                {
                    map.CloseWorldMap();
                }

                return;
            }

            if (keyboard.spaceKey.wasPressedThisFrame)
                CentreOnPlayer();

            if (keyboard.vKey.wasPressedThisFrame)
                ToggleTracking();
        }

        AnimateZoom();
        AnimatePanel();
        UpdatePlayerIcon();
    }

    // =====================================
    // MAP SIZE AND COORDINATES
    // =====================================

    private void ResizeMap()
    {
        float baseSize = Mathf.Max(
            viewport.rect.width,
            viewport.rect.height
        );

        float size = baseSize * currentZoom;

        mapContent.sizeDelta =
            new Vector2(size, size);
    }

    private Vector2 MapPosition(Vector2 world)
    {
        Vector2 uv = map.GetMapUV(world);

        return Vector2.Scale(
            uv - Vector2.one * .5f,
            mapContent.rect.size
        );
    }

    private void ClampMap()
    {
        Vector2 limit = (
            mapContent.rect.size -
            viewport.rect.size
        ) * .5f;

        limit.x = Mathf.Max(0f, limit.x);
        limit.y = Mathf.Max(0f, limit.y);

        Vector2 position = mapContent.anchoredPosition;

        position.x = Mathf.Clamp(
            position.x,
            -limit.x,
            limit.x
        );

        position.y = Mathf.Clamp(
            position.y,
            -limit.y,
            limit.y
        );

        mapContent.anchoredPosition = position;
    }

    private void CentreOnPlayer()
    {
        targetZoom = currentZoom;

        mapContent.anchoredPosition =
            -MapPosition(map.CurrentPlayerPosition);

        ClampMap();
    }

    // =====================================
    // SMOOTH ZOOM
    // =====================================

    public void OnScroll(PointerEventData eventData)
    {
        if (!initialised)
            return;

        if (Mathf.Abs(eventData.scrollDelta.y) < .01f)
            return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            viewport,
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 pointer
        );

        float multiplier =
            eventData.scrollDelta.y > 0f
                ? zoomSpeed
                : 1f / zoomSpeed;

        ChangeZoom(multiplier, pointer);
    }

    private void ChangeZoom(
        float multiplier,
        Vector2 focus)
    {
        targetZoom = Mathf.Clamp(
            targetZoom * multiplier,
            minimumZoom,
            maximumZoom
        );

        zoomFocus = focus;

        Vector2 local =
            focus - mapContent.anchoredPosition;

        zoomFocusUV = new Vector2(
            local.x / mapContent.rect.width,
            local.y / mapContent.rect.height
        );
    }

    private void AnimateZoom()
    {
        if (Mathf.Abs(currentZoom - targetZoom) < .001f)
            return;

        currentZoom = Mathf.Lerp(
            currentZoom,
            targetZoom,
            1f - Mathf.Exp(
                -zoomSmoothness * Time.unscaledDeltaTime
            )
        );

        if (Mathf.Abs(currentZoom - targetZoom) < .001f)
            currentZoom = targetZoom;

        ResizeMap();

        mapContent.anchoredPosition =
            zoomFocus -
            Vector2.Scale(
                zoomFocusUV,
                mapContent.rect.size
            );

        ClampMap();

        PositionWaypoints();

        if (worldLandmarks)
            worldLandmarks.UpdatePositions();
    }

    // =====================================
    // DRAGGING
    // =====================================

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button !=
            PointerEventData.InputButton.Left)
            return;

        dragging = true;

        targetZoom = currentZoom;

        eventData.eligibleForClick = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.button !=
            PointerEventData.InputButton.Left)
            return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            viewport,
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 current
        );

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            viewport,
            eventData.position - eventData.delta,
            eventData.pressEventCamera,
            out Vector2 previous
        );

        mapContent.anchoredPosition +=
            current - previous;

        ClampMap();
    }

    // =====================================
    // MAP CLICKING
    // =====================================

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!initialised ||
            eventData.button !=
            PointerEventData.InputButton.Left)
            return;

        dragging = false;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            mapContent,
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 local
        );

        if (worldLandmarks)
        {
            WorldLandmarks.Landmark landmark =
                worldLandmarks.FindLandmark(local);

            if (landmark != null)
            {
                SelectLandmark(landmark);
                return;
            }
        }

        int closest = -1;
        float nearest = 28f;

        for (int i = 0; i < map.Waypoints.Count; i++)
        {
            float distance = Vector2.Distance(
                local,
                MapPosition(map.Waypoints[i])
            );

            if (distance < nearest)
            {
                closest = i;
                nearest = distance;
            }
        }

        if (closest >= 0)
        {
            SelectWaypoint(closest);
            return;
        }

        if (selected >= 0 || selectedLandmark != null)
        {
            ClosePanel();
            return;
        }

        Vector2 uv = new Vector2(
            local.x / mapContent.rect.width + .5f,
            local.y / mapContent.rect.height + .5f
        );

        Vector2 world = map.GetWorldPosition(uv);

        int index = map.AddWaypoint(world);

        if (index < 0)
            return;

        RefreshWaypoints();
        SelectWaypoint(index);
    }

    // =====================================
    // WAYPOINT MARKERS
    // =====================================

    private void RefreshWaypoints()
    {
        while (markers.Count < map.Waypoints.Count)
        {
            MapMarkerUI marker = Instantiate(
                markerPrefab,
                waypoints,
                false
            );

            markers.Add(marker);
        }

        for (int i = 0; i < markers.Count; i++)
        {
            bool exists = i < map.Waypoints.Count;

            markers[i].SetVisible(exists);

            if (!exists)
                continue;

            bool tracking = i == map.TrackedWaypoint;

            markers[i].Setup(
                waypointIcon,
                tracking
                    ? trackedColour
                    : normalColour,
                (i + 1).ToString(),
                false,
                tracking
            );
        }

        PositionWaypoints();
    }

    private void PositionWaypoints()
    {
        for (int i = 0; i < map.Waypoints.Count; i++)
        {
            markers[i].SetPosition(
                MapPosition(map.Waypoints[i])
            );
        }
    }

    private void SelectWaypoint(int index)
    {
        selectedLandmark = null;
        selected = index;

        panelTitle.text = "Waypoint " + (index + 1);

        panelDescription.text =
            "A personal marker placed on your map.";

        float distance = Vector2.Distance(
            map.CurrentPlayerPosition,
            map.Waypoints[index]
        );

        panelDistance.text =
            Mathf.RoundToInt(distance).ToString("N0") + " m";

        panelIcon.texture = waypointIcon;

        panelIcon.gameObject.SetActive(
            waypointIcon != null
        );

        deleteButton.gameObject.SetActive(true);

        UpdateTrackButton();
    }

    private void ToggleTracking()
    {
        if (selectedLandmark != null)
        {
            map.TrackLandmark(
                selectedLandmark.position
            );
        }
        else if (selected >= 0)
        {
            map.TrackWaypoint(selected);
        }
        else
        {
            return;
        }

        RefreshWaypoints();
        UpdateTrackButton();
    }

    private void UpdateTrackButton()
    {
        bool tracking;

        if (selectedLandmark != null)
        {
            tracking = map.IsTrackingLandmark(
                selectedLandmark.position
            );
        }
        else
        {
            tracking =
                selected >= 0 &&
                selected == map.TrackedWaypoint;
        }

        trackText.text = tracking
            ? "Stop Tracking  [ V ]"
            : "Track  [ V ]";

        trackButton.image.color = tracking
            ? trackedColour
            : normalColour;
    }

    private void DeleteWaypoint()
    {
        if (selected < 0)
            return;

        map.RemoveWaypoint(selected);

        RefreshWaypoints();
        ClosePanel();
    }

    // =====================================
    // PANEL ANIMATION
    // =====================================

    private void ClosePanel()
    {
        selected = -1;
        selectedLandmark = null;
    }

    private void AnimatePanel()
    {
        bool open = selected >= 0 || selectedLandmark != null;

        float speed = 1f - Mathf.Exp(
            -panelSpeed * Time.unscaledDeltaTime
        );

        waypointPanel.anchoredPosition =
            Vector2.Lerp(
                waypointPanel.anchoredPosition,
                open
                    ? panelOpenPosition
                    : panelClosedPosition,
                speed
            );

        panelGroup.alpha = Mathf.Lerp(
            panelGroup.alpha,
            open ? 1f : 0f,
            speed
        );

        panelGroup.interactable = open;
        panelGroup.blocksRaycasts = open;
    }

    // =====================================
    // PLAYER AND HEADER
    // =====================================

    private void UpdatePlayerIcon()
    {
        playerIcon.rectTransform.anchoredPosition =
            MapPosition(map.CurrentPlayerPosition);

        Camera cam = Camera.main;

        float rotation = cam
            ? cam.transform.eulerAngles.y
            : map.MapPlayer.eulerAngles.y;

        playerIcon.rectTransform.localRotation =
            Quaternion.Euler(0f, 0f, -rotation);
    }

    private void RefreshHeader()
    {
        int count = 0;

        if (map.BiomeCleared(BiomeType.Plains)) count++;
        if (map.BiomeCleared(BiomeType.Ice)) count++;
        if (map.BiomeCleared(BiomeType.Desert)) count++;
        if (map.BiomeCleared(BiomeType.Swamp)) count++;

        regionsRevealed.text =
            count + " / 4 Regions Revealed";
    }

    private void SelectLandmark(
    WorldLandmarks.Landmark landmark)
    {
        selected = -1;
        selectedLandmark = landmark;

        panelTitle.text = landmark.title;

        panelDescription.text =
            worldLandmarks.GetDescription(landmark);

        float distance = Vector2.Distance(
            map.CurrentPlayerPosition,
            landmark.position
        );

        panelDistance.text =
            Mathf.RoundToInt(distance).ToString("N0") +
            " m";

        Texture2D icon =
            worldLandmarks.GetIcon(landmark);

        panelIcon.texture = icon;
        panelIcon.gameObject.SetActive(icon != null);

        deleteButton.gameObject.SetActive(false);

        UpdateTrackButton();
    }
}