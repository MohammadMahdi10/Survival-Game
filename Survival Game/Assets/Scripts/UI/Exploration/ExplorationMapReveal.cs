using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public partial class ExplorationMap
{
    [Header("Region Reveal Cinematic")]
    [SerializeField] private CanvasGroup revealGroup;
    [SerializeField] private RawImage revealMap;

    [Header("Reveal Announcement")]
    [SerializeField] private CanvasGroup revealAnnouncement;
    [SerializeField] private TMP_Text revealRegionTitle;
    [SerializeField] private TMP_Text revealUnlockedText;

    [SerializeField] private RectTransform revealLeftLine;
    [SerializeField] private RectTransform revealRightLine;

    [Header("Reveal Timing")]
    [SerializeField] private float bossDeathDelay = 2.5f;
    [SerializeField] private float mapFadeDuration = .8f;
    [SerializeField] private float cameraMoveDuration = 1.8f;
    [SerializeField] private float fogRevealDuration = 3.5f;
    [SerializeField] private float announcementDuration = 2.5f;
    [SerializeField] private float exitDuration = 1f;

    [Header("Reveal Settings")]
    [SerializeField] private float regionZoom = 1.65f;

    private readonly HashSet<BiomeType> knownUnlocks =
        new HashSet<BiomeType>();

    private readonly HashSet<BiomeType> pendingReveals =
        new HashSet<BiomeType>();

    private readonly Queue<BiomeType> revealQueue =
        new Queue<BiomeType>();

    private readonly BiomeType[] revealBiomes =
    {
        BiomeType.Plains,
        BiomeType.Ice,
        BiomeType.Swamp,
        BiomeType.Desert
    };

    private bool revealInitialised;
    private bool revealPlaying;
    private bool animatingReveal;

    private float nextUnlockCheck;

    public static bool CinematicPlaying
    {
        get;
        private set;
    }

    private void CheckRegionUnlocks()
    {
        if (!difficultyManager || !revealGroup || !revealMap)
            return;

        if (!revealInitialised)
        {
            revealInitialised = true;

            revealGroup.alpha = 0f;
            revealGroup.blocksRaycasts = false;
            revealGroup.interactable = false;

            if (revealAnnouncement)
                revealAnnouncement.alpha = 0f;

            // Avoid replaying previously completed regions
            // when loading an existing world.
            foreach (BiomeType biome in revealBiomes)
            {
                if (Unlocked(biome))
                    knownUnlocks.Add(biome);
            }

            return;
        }

        if (Time.unscaledTime < nextUnlockCheck)
            return;

        nextUnlockCheck = Time.unscaledTime + .1f;

        foreach (BiomeType biome in revealBiomes)
        {
            if (!Unlocked(biome))
                continue;

            if (!knownUnlocks.Add(biome))
                continue;

            pendingReveals.Add(biome);
            revealQueue.Enqueue(biome);
        }

        if (revealPlaying ||
            revealQueue.Count == 0 ||
            streamer.IsInsideCave ||
            mapOpen ||
            Time.timeScale <= 0f)
            return;

        if (inventoryWindow &&
            inventoryWindow.activeInHierarchy)
            return;

        StartCoroutine(
            PlayRegionReveal(revealQueue.Dequeue())
        );
    }

    private IEnumerator PlayRegionReveal(BiomeType biome)
    {
        revealPlaying = true;

        yield return new WaitForSeconds(bossDeathDelay);

        while (streamer.IsInsideCave ||
               mapOpen ||
               Time.timeScale <= 0f ||
               (inventoryWindow &&
                inventoryWindow.activeInHierarchy))
        {
            yield return null;
        }

        CinematicPlaying = true;

        previousTimeScale = Time.timeScale;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        mapOpen = true;
        MapOpen = true;

        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;

        if (crosshair)
        {
            previousCrosshair = crosshair.activeSelf;
            crosshair.SetActive(false);
        }

        revealGroup.transform.SetAsLastSibling();

        revealGroup.alpha = 0f;
        revealGroup.blocksRaycasts = true;

        if (revealAnnouncement)
            revealAnnouncement.alpha = 0f;

        Canvas.ForceUpdateCanvases();

        RefreshWorldMap();

        revealMap.texture = worldTexture;
        revealMap.color = Color.white;

        Vector2 guardianUV = GetGuardianUV(biome);

        Vector2 regionUV = GetRegionCentreUV(
            biome,
            guardianUV
        );

        RectTransform screen =
            revealGroup.GetComponent<RectTransform>();

        RectTransform content = revealMap.rectTransform;

        float baseSize = Mathf.Max(
            screen.rect.width,
            screen.rect.height
        );

        float finalZoom = Mathf.Max(1f, regionZoom);
        float startZoom = finalZoom * 1.65f;

        float finalSize = baseSize * finalZoom;

        // Calculate a fixed focal point that remains
        // within the map boundaries throughout the zoom.
        float marginX = screen.rect.width / (2f * finalSize);
        float marginY = screen.rect.height / (2f * finalSize);

        Vector2 fixedFocus = new Vector2(
            Mathf.Clamp(regionUV.x, marginX, 1f - marginX),
            Mathf.Clamp(regionUV.y, marginY, 1f - marginY)
        );

        float elapsed = 0f;

        // Initial camera position
        SetRevealCamera(
            content,
            screen,
            fixedFocus,
            baseSize * startZoom
        );

        while (elapsed < cameraMoveDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                elapsed / Mathf.Max(.01f, cameraMoveDuration)
            );

            float smooth =
                t * t * t * (t * (6f * t - 15f) + 10f);

            float zoomValue = Mathf.Lerp(
                startZoom,
                finalZoom,
                smooth
            );

            revealGroup.alpha = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01(
                    elapsed / Mathf.Max(.01f, mapFadeDuration)
                )
            );

            SetRevealCamera(
                content,
                screen,
                fixedFocus,
                baseSize * zoomValue
            );

            yield return null;
        }

        revealGroup.alpha = 1f;

        SetRevealCamera(
            content,
            screen,
            fixedFocus,
            finalSize
        );

        yield return new WaitForSecondsRealtime(.35f);

        // Disperse the region's fog.
        yield return AnimateRegionFog(
            biome,
            guardianUV
        );

        pendingReveals.Remove(biome);

        RefreshWorldMap();
        RefreshMinimap();

        yield return ShowRevealAnnouncement(biome);

        elapsed = 0f;

        while (elapsed < exitDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                elapsed / Mathf.Max(.01f, exitDuration)
            );

            float smooth = Mathf.SmoothStep(0f, 1f, t);

            revealGroup.alpha = 1f - smooth;

            yield return null;
        }

        FinishRegionReveal();
    }

    private void SetRevealCamera(
        RectTransform content,
        RectTransform screen,
        Vector2 focus,
        float size)
    {
        content.sizeDelta = Vector2.one * size;

        Vector2 position =
            -(focus - Vector2.one * .5f) * size;

        float limitX = Mathf.Max(
            0f,
            (size - screen.rect.width) * .5f
        );

        float limitY = Mathf.Max(
            0f,
            (size - screen.rect.height) * .5f
        );

        position.x = Mathf.Clamp(
            position.x,
            -limitX,
            limitX
        );

        position.y = Mathf.Clamp(
            position.y,
            -limitY,
            limitY
        );

        content.anchoredPosition = position;
    }

    private Vector2 GetGuardianUV(BiomeType biome)
    {
        Vector2 position = centre;

        switch (biome)
        {
            case BiomeType.Plains:

                position = generator.SummitXZ;
                break;

            case BiomeType.Swamp:

                Vector3 tree = generator.SwampTreePosition;

                position = new Vector2(
                    tree.x,
                    tree.z
                );

                break;

            case BiomeType.Desert:

                Vector3 village = generator.VillagePosition;

                position = new Vector2(
                    village.x,
                    village.z
                );

                break;

            case BiomeType.Ice:

                Vector3 cave = streamer.IceCaveMapPosition;

                position = new Vector2(
                    cave.x,
                    cave.z
                );

                break;
        }

        return WorldToUV(position);
    }

    private Vector2 GetRegionCentreUV(
        BiomeType biome,
        Vector2 fallback)
    {
        Vector2 sum = Vector2.zero;
        int count = 0;

        for (int y = 0; y < mapSize; y += 8)
        {
            for (int x = 0; x < mapSize; x += 8)
            {
                int index = y * mapSize + x;

                if (biomes[index] != biome)
                    continue;

                Vector2 uv = new Vector2(
                    (x + .5f) / mapSize,
                    (y + .5f) / mapSize
                );

                if ((uv - Vector2.one * .5f)
                    .sqrMagnitude > .25f)
                    continue;

                sum += uv;
                count++;
            }
        }

        return count > 0
            ? sum / count
            : fallback;
    }

    private struct RevealPixel
    {
        public int index;
        public float distance;
        public byte originalAlpha;
    }

    private IEnumerator AnimateRegionFog(
        BiomeType biome,
        Vector2 origin)
    {
        animatingReveal = true;

        List<RevealPixel> pixels =
            new List<RevealPixel>(
                mapSize * mapSize / 4
            );

        float maximumDistance = 0f;

        float startTime = Time.realtimeSinceStartup;

        for (int y = 0; y < mapSize; y++)
        {
            for (int x = 0; x < mapSize; x++)
            {
                int index = y * mapSize + x;

                if (biomes[index] != biome)
                    continue;

                Vector2 uv = new Vector2(
                    (x + .5f) / mapSize,
                    (y + .5f) / mapSize
                );

                if ((uv - Vector2.one * .5f)
                    .sqrMagnitude > .25f)
                    continue;

                float distance =
                    Vector2.Distance(uv, origin);

                // Irregular cloud dispersal.
                float noise = Mathf.PerlinNoise(
                    uv.x * 21f + 20f,
                    uv.y * 21f + 60f
                );

                distance += noise * .055f;

                maximumDistance = Mathf.Max(
                    maximumDistance,
                    distance
                );

                pixels.Add(new RevealPixel
                {
                    index = index,
                    distance = distance,
                    originalAlpha = worldPixels[index].a
                });
            }

            if (Time.realtimeSinceStartup - startTime > .003f)
            {
                yield return null;
                startTime = Time.realtimeSinceStartup;
            }
        }

        float elapsed = 0f;
        float nextUpload = 0f;

        const float feather = .065f;

        while (elapsed < fogRevealDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            // Limit texture uploads for WebGL.
            if (elapsed < nextUpload)
            {
                yield return null;
                continue;
            }

            nextUpload = elapsed + 1f / 24f;

            float progress = Mathf.Clamp01(
                elapsed /
                Mathf.Max(.01f, fogRevealDuration)
            );

            float radius = Mathf.Lerp(
                -feather,
                maximumDistance + feather,
                Mathf.SmoothStep(0f, 1f, progress)
            );

            for (int i = 0; i < pixels.Count; i++)
            {
                RevealPixel pixel = pixels[i];

                float reveal = Mathf.InverseLerp(
                    pixel.distance - feather,
                    pixel.distance + feather,
                    radius
                );

                reveal = Mathf.SmoothStep(
                    0f, 1f, reveal
                );

                Color32 colour = worldPixels[pixel.index];

                colour.a = (byte)Mathf.RoundToInt(
                    Mathf.Lerp(
                        pixel.originalAlpha,
                        255f,
                        reveal
                    )
                );

                worldPixels[pixel.index] = colour;
            }

            worldTexture.SetPixels32(worldPixels);
            worldTexture.Apply(false);

            yield return null;
        }

        animatingReveal = false;
    }

    private IEnumerator ShowRevealAnnouncement(
        BiomeType biome)
    {
        if (!revealAnnouncement ||
            !revealRegionTitle ||
            !revealUnlockedText)
            yield break;

        revealRegionTitle.text =
            biome == BiomeType.Ice
                ? "SNOW"
                : biome.ToString().ToUpperInvariant();

        revealUnlockedText.text = "REGION UNLOCKED";

        float elapsed = 0f;

        while (elapsed < .8f)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / .8f);

            float smooth =
                1f - Mathf.Pow(1f - t, 3f);

            revealAnnouncement.alpha = smooth;

            revealRegionTitle.rectTransform.localScale =
                Vector3.one *
                Mathf.Lerp(.8f, 1f, smooth);

            SetRevealLines(smooth);

            yield return null;
        }

        revealAnnouncement.alpha = 1f;

        yield return new WaitForSecondsRealtime(
            announcementDuration
        );

        elapsed = 0f;

        while (elapsed < .6f)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / .6f);

            revealAnnouncement.alpha = 1f - t;

            SetRevealLines(1f - t);

            yield return null;
        }

        revealAnnouncement.alpha = 0f;
    }

    private void SetRevealLines(float progress)
    {
        Vector3 scale = new Vector3(
            progress,
            1f,
            1f
        );

        if (revealLeftLine)
            revealLeftLine.localScale = scale;

        if (revealRightLine)
            revealRightLine.localScale = scale;
    }

    private void FinishRegionReveal()
    {
        revealPlaying = false;
        animatingReveal = false;
        CinematicPlaying = false;

        revealGroup.alpha = 0f;
        revealGroup.blocksRaycasts = false;

        if (revealAnnouncement)
            revealAnnouncement.alpha = 0f;

        mapOpen = false;
        MapOpen = false;

        Time.timeScale = previousTimeScale;

        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;

        if (crosshair)
            crosshair.SetActive(previousCrosshair);
    }

    [ContextMenu("Debug/Unlock Plains")]
    private void DebugUnlockPlains()
    {
        if (Application.isPlaying &&
            difficultyManager &&
            ready &&
            revealInitialised)
        {
            difficultyManager.MiniBossDefeated(
                BiomeType.Plains
            );
        }
    }

    [ContextMenu("Debug/Unlock Desert")]
    private void DebugUnlockDesert()
    {
        if (Application.isPlaying &&
            difficultyManager &&
            ready &&
            revealInitialised)
        {
            difficultyManager.MiniBossDefeated(
                BiomeType.Desert
            );
        }
    }
}