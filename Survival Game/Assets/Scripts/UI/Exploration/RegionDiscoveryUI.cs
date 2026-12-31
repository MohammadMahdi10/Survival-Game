using System.Collections;
using UnityEngine;
using TMPro;

public class RegionDiscoveryUI : MonoBehaviour
{
    [Header("References")]
    public ExplorationMap map;
    public WorldMapUI worldMapUI;

    [Header("Map Region Names")]
    public RectTransform regionContainer;

    public TMP_Text plainsLabel;
    public TMP_Text desertLabel;
    public TMP_Text swampLabel;
    public TMP_Text snowLabel;
    public TMP_Text kingdomLabel;

    [Header("Region Announcement")]
    public RectTransform announcement;
    public CanvasGroup announcementGroup;

    public TMP_Text regionName;
    public TMP_Text subtitle;

    public RectTransform leftLine;
    public RectTransform rightLine;

    [Header("Detection")]
    public float checkInterval = .3f;
    public float regionConfirmationTime = 1.5f;

    [Header("Animation")]
    public float fadeInDuration = .8f;
    public float displayDuration = 2.8f;
    public float fadeOutDuration = .9f;

    [Header("Map Label Visibility")]
    public float fadeStartZoom = 2.2f;
    public float fadeEndZoom = 4.5f;

    private enum Region
    {
        None,
        Plains,
        Desert,
        Swamp,
        Snow,
        Kingdom
    }

    private Region currentRegion = Region.None;
    private Region candidateRegion = Region.None;

    private float candidateTime;
    private float nextCheck;

    private Vector2 plainsPosition;
    private Vector2 desertPosition;
    private Vector2 swampPosition;
    private Vector2 snowPosition;

    private Vector2 restingPosition;

    private bool initialised;

    private Coroutine announcementRoutine;

    private void Awake()
    {
        restingPosition = announcement.anchoredPosition;

        announcementGroup.alpha = 0f;
        announcementGroup.interactable = false;
        announcementGroup.blocksRaycasts = false;
    }

    private void Update()
    {
        if (!map || !map.IsReady || !map.MapPlayer)
            return;

        if (!initialised)
        {
            CalculateRegionPositions();
            initialised = true;
        }

        if (ExplorationMap.MapOpen)
            return;

        if (map.streamer.IsInsideCave)
            return;

        if (Time.timeScale <= 0f)
            return;

        if (Time.time < nextCheck)
            return;

        nextCheck = Time.time + checkInterval;

        DetectRegion();
    }

    private void LateUpdate()
    {
        if (!initialised || !ExplorationMap.MapOpen)
            return;

        UpdateMapLabels();
    }

    // =====================================
    // PROCEDURAL REGION POSITIONS
    // =====================================

    private void CalculateRegionPositions()
    {
        Vector2 centre = map.MapCentre;

        float radius = map.WorldRadius;

        Vector2[] sums = new Vector2[6];
        int[] counts = new int[6];

        const int samples = 32;

        for (int y = 0; y < samples; y++)
        {
            for (int x = 0; x < samples; x++)
            {
                Vector2 uv = new Vector2(
                    (x + .5f) / samples,
                    (y + .5f) / samples
                );

                Vector2 world = map.GetWorldPosition(uv);

                if (Vector2.Distance(world, centre) >
                    radius * .85f)
                    continue;

                Region region = GetRegion(world);

                if (region == Region.Kingdom ||
                    region == Region.None)
                    continue;

                int index = (int)region;

                sums[index] += world;
                counts[index]++;
            }
        }

        plainsPosition = AveragePosition(
            Region.Plains, sums, counts
        );

        desertPosition = AveragePosition(
            Region.Desert, sums, counts
        );

        swampPosition = AveragePosition(
            Region.Swamp, sums, counts
        );

        snowPosition = AveragePosition(
            Region.Snow, sums, counts
        );
    }

    private Vector2 AveragePosition(
        Region region,
        Vector2[] sums,
        int[] counts)
    {
        int index = (int)region;

        if (counts[index] <= 0)
            return map.MapCentre;

        return sums[index] / counts[index];
    }

    private Region GetRegion(Vector2 position)
    {
        ProceduralBiomeGenerator generator =
            map.generator;

        if (Vector2.Distance(
                position,
                map.MapCentre
            ) <= generator.kingdomRadius)
        {
            return Region.Kingdom;
        }

        generator.GetBiomeBlend(
            position.x,
            position.y,
            out float snow,
            out float plains,
            out float desert,
            out float swamp
        );

        Region region = Region.Plains;
        float strongest = plains;

        if (snow > strongest)
        {
            strongest = snow;
            region = Region.Snow;
        }

        if (desert > strongest)
        {
            strongest = desert;
            region = Region.Desert;
        }

        if (swamp > strongest)
        {
            region = Region.Swamp;
        }

        return region;
    }

    // =====================================
    // MAP LABELS
    // =====================================

    private void UpdateMapLabels()
    {
        float zoom = worldMapUI.CurrentZoom;

        float visibility = 1f - Mathf.SmoothStep(
            0f,
            1f,
            Mathf.InverseLerp(
                fadeStartZoom,
                fadeEndZoom,
                zoom
            )
        );

        SetLabel(
            plainsLabel,
            plainsPosition,
            visibility
        );

        SetLabel(
            desertLabel,
            desertPosition,
            visibility
        );

        SetLabel(
            swampLabel,
            swampPosition,
            visibility
        );

        SetLabel(
            snowLabel,
            snowPosition,
            visibility
        );

        SetLabel(
            kingdomLabel,
            map.MapCentre,
            visibility,
            -55f
        );
    }

    private void SetLabel(
        TMP_Text label,
        Vector2 world,
        float visibility,
        float offset = 0f)
    {
        if (!label)
            return;

        Vector2 uv = map.GetMapUV(world);

        Vector2 position = Vector2.Scale(
            uv - Vector2.one * .5f,
            regionContainer.rect.size
        );

        label.rectTransform.anchoredPosition =
            position + Vector2.up * offset;

        Color colour = label.color;

        colour.a = visibility;

        label.color = colour;
    }

    private void DetectRegion()
    {
        Region detected = GetRegion(
            map.CurrentPlayerPosition
        );

        if (detected == currentRegion)
        {
            candidateRegion = Region.None;
            return;
        }

        if (detected != candidateRegion)
        {
            candidateRegion = detected;
            candidateTime = Time.time;
            return;
        }

        if (Time.time - candidateTime <
            regionConfirmationTime)
            return;

        currentRegion = detected;
        candidateRegion = Region.None;

        ShowRegion(currentRegion);
    }

    // =====================================
    // REGION TITLES
    // =====================================

    private void ShowRegion(Region region)
    {
        string title;
        string description;

        switch (region)
        {
            case Region.Plains:

                title = "PLAINS";
                description = "Windswept Grasslands";
                break;

            case Region.Desert:

                title = "DESERT";
                description = "The Golden Expanse";
                break;

            case Region.Swamp:

                title = "SWAMP";
                description = "The Sunken Wilds";
                break;

            case Region.Snow:

                title = "SNOW";
                description = "Frostbound Wilderness";
                break;

            case Region.Kingdom:

                title = "CENTRAL KINGDOM";
                description = "The Fallen Crown";
                break;

            default:
                return;
        }

        if (announcementRoutine != null)
            StopCoroutine(announcementRoutine);

        announcementRoutine = StartCoroutine(
            AnimateAnnouncement(title, description)
        );
    }

    // =====================================
    // ANIMATION
    // =====================================

    private IEnumerator AnimateAnnouncement(
        string title,
        string description)
    {
        regionName.text = title;
        subtitle.text = description;

        announcementGroup.alpha = 0f;

        float elapsed = 0f;

        Vector2 startPosition =
            restingPosition + Vector2.up * 30f;

        while (elapsed < fadeInDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(
                elapsed / Mathf.Max(.01f, fadeInDuration)
            );

            float smooth = 1f - Mathf.Pow(1f - t, 3f);

            announcementGroup.alpha = smooth;

            announcement.anchoredPosition =
                Vector2.Lerp(
                    startPosition,
                    restingPosition,
                    smooth
                );

            regionName.rectTransform.localScale =
                Vector3.one * Mathf.Lerp(
                    .88f,
                    1f,
                    smooth
                );

            SetLineScale(smooth);

            yield return null;
        }

        announcementGroup.alpha = 1f;

        announcement.anchoredPosition =
            restingPosition;

        regionName.rectTransform.localScale =
            Vector3.one;

        SetLineScale(1f);

        yield return new WaitForSeconds(displayDuration);

        elapsed = 0f;

        while (elapsed < fadeOutDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(
                elapsed / Mathf.Max(.01f, fadeOutDuration)
            );

            float smooth = Mathf.SmoothStep(0f, 1f, t);

            announcementGroup.alpha = 1f - smooth;

            announcement.anchoredPosition =
                restingPosition + Vector2.up * smooth * 15f;

            SetLineScale(1f - smooth);

            yield return null;
        }

        announcementGroup.alpha = 0f;

        announcement.anchoredPosition =
            restingPosition;

        announcementRoutine = null;
    }

    private void SetLineScale(float amount)
    {
        Vector3 scale = new Vector3(
            amount,
            1f,
            1f
        );

        if (leftLine)
            leftLine.localScale = scale;

        if (rightLine)
            rightLine.localScale = scale;
    }

    [ContextMenu("Test Plains Announcement")]
    private void TestPlains()
    {
        if (Application.isPlaying)
            ShowRegion(Region.Plains);
    }

    [ContextMenu("Test Kingdom Announcement")]
    private void TestKingdom()
    {
        if (Application.isPlaying)
            ShowRegion(Region.Kingdom);
    }

    private void OnDisable()
    {
        if (announcementRoutine != null)
            StopCoroutine(announcementRoutine);

        if (announcementGroup)
            announcementGroup.alpha = 0f;

        announcementRoutine = null;
    }
}