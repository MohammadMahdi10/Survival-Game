using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class PlainsMeadow : MonoBehaviour
{
    private struct Plant
    {
        public Transform transform;
        public Quaternion rotation;
        public Vector3 scale;
        public float phase;
        public float strength;
    }

    private readonly List<Plant> plants =
        new List<Plant>();

    private PlainsAmbience.Settings settings;
    private Transform cameraTransform;

    private static readonly float[] grassWeights =
    {
        0.15f,
        0.10f,
        0.45f,
        0.30f
    };

    private static readonly float[] flowerWeights =
    {
        0.35f,
        0.20f,
        0.20f,
        0.15f,
        0.10f
    };

    public static GameObject Build(
        Terrain terrain,
        Vector2 origin,
        int size,
        ProceduralBiomeGenerator biome,
        PlainsAmbience.Settings options,
        System.Func<Vector2, bool> allowed,
        Vector2Int key)
    {
        if (terrain == null || terrain.terrainData == null)
            return null;

        Vector2 patchCentre = origin + Vector2.one * (size * 0.5f);

        bool isSnowPatch =
            biome.GetSnowBiomeWeight(
                patchCentre.x,
                patchCentre.y
            ) > 0.5f;

        if (isSnowPatch)
        {
            ProceduralEnvironmentSpawner spawner =
                biome.EnvironmentSpawner;

            if (spawner == null)
                return null;

            options = spawner.GetSnowGrassSettings(options);
        }

        bool hasGrass = HasAssets(options.grassPrefabs);
        bool hasFlowers = HasAssets(options.flowerPrefabs);

        if (!hasGrass && !hasFlowers)
            return null;

        GameObject root = new GameObject(
            $"Meadow_{key.x}_{key.y}"
        );

        root.transform.SetParent(
            terrain.transform,
            false
        );

        root.transform.position = new Vector3(
            origin.x,
            terrain.transform.position.y,
            origin.y
        );

        PlainsMeadow meadow =
            root.AddComponent<PlainsMeadow>();

        meadow.settings = options;

        TerrainData data = terrain.terrainData;
        Vector3 terrainOrigin = terrain.transform.position;

        System.Random random = new System.Random(
            unchecked(
                biome.seed
                ^ key.x * 73856093
                ^ key.y * 19349663
                ^ 718451
            )
        );

        float Range(float min, float max)
        {
            return Mathf.Lerp(
                min,
                max,
                (float)random.NextDouble()
            );
        }

        Vector2 RandomPoint()
        {
            return origin + new Vector2(
                Range(0f, size),
                Range(0f, size)
            );
        }

        bool GetGround(
            Vector2 point,
            out Vector3 position,
            out float cover,
            out float rockiness)
        {
            position = Vector3.zero;
            cover = 0f;
            rockiness = 0f;

            if (point.x < origin.x ||
                point.y < origin.y ||
                point.x >= origin.x + size ||
                point.y >= origin.y + size)
            {
                return false;
            }

            float u = (point.x - terrainOrigin.x)
                      / data.size.x;

            float v = (point.y - terrainOrigin.z)
                      / data.size.z;

            if (u < 0f || u > 1f ||
                v < 0f || v > 1f)
            {
                return false;
            }

            biome.GetBiomeBlend(
                point.x,
                point.y,
                out float snow,
                out float plains,
                out _,
                out _
            );

            if (isSnowPatch)
            {
                if (snow < 0.88f)
                    return false;

                float elevation =
                    data.GetInterpolatedHeight(u, v);

                if (elevation > 280f)
                    return false;

                if (data.GetSteepness(u, v) > 20f)
                    return false;

                float grassNoise = Mathf.PerlinNoise(
                    point.x * 0.022f + biome.seed * 0.137f,
                    point.y * 0.022f + biome.seed * 0.217f
                );

                if (grassNoise < 0.48f)
                    return false;

                if (data.alphamapLayers >= 8)
                {
                    int ax = Mathf.RoundToInt(
                        u * (data.alphamapWidth - 1)
                    );

                    int az = Mathf.RoundToInt(
                        v * (data.alphamapHeight - 1)
                    );

                    float[,,] weights =
                        data.GetAlphamaps(ax, az, 1, 1);

                    if (weights[0, 0, 6] > 0.2f ||
                        weights[0, 0, 7] > 0.35f)
                    {
                        return false;
                    }
                }
            }
            else if (plains < 0.88f)
            {
                return false;
            }

            if (allowed != null && !allowed(point))
                return false;

            float slope = data.GetSteepness(u, v);

            if (slope > 26f)
                return false;

            if (biome.EnvironmentSpawner != null)
            {
                cover = biome.EnvironmentSpawner.PlainsCover(
                    point.x,
                    point.y,
                    biome.seed
                );
            }

            rockiness = biome.PlainsOutcrop(
                point.x,
                point.y,
                slope
            );

            position = new Vector3(
                point.x,
                data.GetInterpolatedHeight(u, v)
                    + terrainOrigin.y,
                point.y
            );

            return true;
        }

        // Grass patches
        if (hasGrass && options.grassDensity > 0f)
        {
            int attempts = Mathf.RoundToInt(
                85f * options.grassDensity
            );

            float offset = (biome.seed % 1024) * 0.13f;

            for (int i = 0; i < attempts; i++)
            {
                Vector2 centre = RandomPoint();

                float noise = Mathf.PerlinNoise(
                    centre.x * 0.035f + offset,
                    centre.y * 0.035f + 47f
                );

                float patchChance = Mathf.Lerp(
                    0.35f,
                    1f,
                    Mathf.InverseLerp(0.25f, 0.7f, noise)
                );

                if (random.NextDouble() > patchChance)
                    continue;

                int clusterSize = random.Next(1, 4);

                for (int j = 0; j < clusterSize; j++)
                {
                    float angle = Range(0f, Mathf.PI * 2f);
                    float distance = Range(0.2f, 1.8f);

                    Vector2 point = centre + new Vector2(
                        Mathf.Cos(angle),
                        Mathf.Sin(angle)
                    ) * distance;

                    if (!GetGround(
                        point,
                        out Vector3 position,
                        out float cover,
                        out float rockiness))
                    {
                        continue;
                    }

                    float suitability =
                        (1f - rockiness * 0.45f)
                        * (1f - cover * 0.25f);

                    if (random.NextDouble() > suitability)
                        continue;

                    GameObject prefab = PickPrefab(
                        options.grassPrefabs,
                        grassWeights,
                        random
                    );

                    if (prefab == null)
                        continue;

                    float scale = Range(
                        options.grassMinScale,
                        options.grassMaxScale
                    );

                    meadow.SpawnPlant(
                        prefab,
                        position,
                        scale,
                        Range(0f, 360f),
                        Range(0f, 6.28f),
                        Range(2f, 4f)
                    );
                }
            }
        }

        random = new System.Random(
            unchecked(
                biome.seed
                ^ key.x * 83492791
                ^ key.y * 17306117
                ^ 49187
            )
        );

        if (hasFlowers && options.flowerDensity > 0f)
        {
            int clusters = Mathf.FloorToInt(
                2.5f * options.flowerDensity
                + (float)random.NextDouble()
            );

            for (int i = 0; i < clusters; i++)
            {
                Vector2 centre = RandomPoint();

                if (!GetGround(
                    centre,
                    out _,
                    out float cover,
                    out float rockiness))
                {
                    continue;
                }

                float flowerChance =
                    0.85f - rockiness * 0.5f;

                if (random.NextDouble() > flowerChance)
                    continue;

                GameObject prefab = PickPrefab(
                    options.flowerPrefabs,
                    flowerWeights,
                    random,
                    cover,
                    rockiness
                );

                if (prefab == null)
                    continue;

                int count = random.Next(3, 8);
                float radius = Range(1.2f, 3.5f);

                for (int j = 0; j < count; j++)
                {
                    float angle = Range(
                        0f,
                        Mathf.PI * 2f
                    );

                    float distance = Mathf.Sqrt(
                        (float)random.NextDouble()
                    ) * radius;

                    Vector2 point = centre + new Vector2(
                        Mathf.Cos(angle),
                        Mathf.Sin(angle)
                    ) * distance;

                    if (!GetGround(
                        point,
                        out Vector3 position,
                        out _,
                        out _))
                    {
                        continue;
                    }

                    float scale = Range(
                        options.flowerMinScale,
                        options.flowerMaxScale
                    );

                    meadow.SpawnPlant(
                        prefab,
                        position,
                        scale,
                        Range(0f, 360f),
                        Range(0f, 6.28f),
                        Range(0.4f, 1.2f)
                    );
                }
            }
        }

        if (meadow.plants.Count == 0)
        {
            Destroy(root);
            return null;
        }

        return root;
    }

    private static bool HasAssets(GameObject[] prefabs)
    {
        if (prefabs == null)
            return false;

        foreach (GameObject prefab in prefabs)
        {
            if (prefab != null)
                return true;
        }

        return false;
    }

    private static GameObject PickPrefab(
        GameObject[] prefabs,
        float[] weights,
        System.Random random,
        float cover = 0f,
        float rockiness = 0f)
    {
        float Weight(int index)
        {
            float weight = index < weights.Length
                ? weights[index]
                : 0.1f;

            if (weights == flowerWeights)
            {
                switch (index)
                {
                    case 1:
                        weight *= 1f - cover * 0.85f;
                        break;

                    case 2:
                        weight *= 1f
                            + 4f * cover * (1f - cover);
                        break;

                    case 4:
                        weight *= 1f
                            + cover
                            + rockiness;
                        break;
                }
            }

            return weight;
        }

        float total = 0f;

        for (int i = 0; i < prefabs.Length; i++)
        {
            if (prefabs[i] != null)
                total += Weight(i);
        }

        if (total <= 0f)
            return null;

        float choice =
            (float)random.NextDouble() * total;

        GameObject fallback = null;

        for (int i = 0; i < prefabs.Length; i++)
        {
            if (prefabs[i] == null)
                continue;

            fallback = prefabs[i];
            choice -= Weight(i);

            if (choice <= 0f)
                return prefabs[i];
        }

        return fallback;
    }

    private void SpawnPlant(
        GameObject prefab,
        Vector3 position,
        float scale,
        float angle,
        float phase,
        float strength)
    {
        if (prefab == null)
            return;

        int grassIndex = System.Array.IndexOf(
            settings.grassPrefabs ?? new GameObject[0],
            prefab
        );

        int flowerIndex = System.Array.IndexOf(
            settings.flowerPrefabs ?? new GameObject[0],
            prefab
        );

        bool isGrass = grassIndex >= 0;

        int index = isGrass ? grassIndex : flowerIndex;

        Vector3[] rotations = isGrass
            ? settings.grassRotations
            : settings.flowerRotations;

        float[] multipliers = isGrass
            ? settings.grassScaleMultipliers
            : settings.flowerScaleMultipliers;

        Vector3 rotationOffset = Vector3.zero;
        float scaleMultiplier = 1f;

        if (rotations != null &&
            index >= 0 &&
            index < rotations.Length)
        {
            rotationOffset = rotations[index];
        }

        if (multipliers != null &&
            index >= 0 &&
            index < multipliers.Length &&
            multipliers[index] > 0f)
        {
            scaleMultiplier = multipliers[index];
        }

        Quaternion rotation =
            Quaternion.Euler(0f, angle, 0f)
            * Quaternion.Euler(rotationOffset)
            * prefab.transform.localRotation;

        GameObject instance = Instantiate(
            prefab,
            position,
            rotation,
            transform
        );

        instance.SetActive(true);

        instance.name = isGrass
            ? "Grass_" + prefab.name
            : "Flower_" + prefab.name;

        // Remove unnecessary collision
        foreach (Collider col in
            instance.GetComponentsInChildren<Collider>(true))
        {
            col.enabled = false;
        }

        // Find visible mesh renderers
        MeshRenderer[] renderers =
            instance.GetComponentsInChildren<MeshRenderer>(true);

        if (renderers.Length == 0)
        {
            Debug.LogWarning(
                "No mesh renderer found on " + prefab.name
            );

            Destroy(instance);
            return;
        }

        bool foundBounds = false;
        Bounds bounds = new Bounds();

        foreach (MeshRenderer renderer in renderers)
        {
            renderer.shadowCastingMode =
                ShadowCastingMode.Off;

            renderer.receiveShadows = true;

            if (!renderer.gameObject.activeInHierarchy)
                continue;

            renderer.enabled = true;

            if (!foundBounds)
            {
                bounds = renderer.bounds;
                foundBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        if (!foundBounds)
        {
            Destroy(instance);
            return;
        }

        float targetHeight = isGrass
            ? settings.grassHeight
            : settings.flowerHeight;

        float currentHeight = bounds.size.y;

        if (currentHeight > 0.001f)
        {
            float heightMultiplier =
                targetHeight / currentHeight;

            heightMultiplier = Mathf.Clamp(
                heightMultiplier,
                0.01f,
                100f
            );

            instance.transform.localScale *=
                heightMultiplier * scale * scaleMultiplier;
        }

        foundBounds = false;

        foreach (MeshRenderer renderer in renderers)
        {
            if (!renderer.gameObject.activeInHierarchy)
                continue;

            if (!foundBounds)
            {
                bounds = renderer.bounds;
                foundBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        float offset = isGrass
            ? settings.grassGroundOffset
            : settings.flowerGroundOffset;

        float correction =
            position.y - bounds.min.y + offset;

        instance.transform.position +=
            Vector3.up * correction;

        plants.Add(new Plant
        {
            transform = instance.transform,
            rotation = instance.transform.localRotation,
            scale = instance.transform.localScale,
            phase = phase,
            strength = strength
        });
    }

    private void Update()
    {
        if (settings == null)
            return;

        if (cameraTransform == null)
        {
            Camera cam = Camera.main;

            if (cam == null)
                return;

            cameraTransform = cam.transform;
        }

        Vector3 cameraPosition = cameraTransform.position;

        float time = Time.time;

        float renderDistance = settings.detailDistance;

        float windDistance = Mathf.Min(
            settings.vegetationWindDistance,
            renderDistance
        );

        float fadeStart =
            renderDistance * settings.vegetationFadeStart;

        float renderDistanceSqr =
            renderDistance * renderDistance;

        float windDistanceSqr =
            windDistance * windDistance;

        for (int i = 0; i < plants.Count; i++)
        {
            Plant plant = plants[i];

            if (plant.transform == null)
                continue;

            Vector3 position = plant.transform.position;

            float dx = position.x - cameraPosition.x;
            float dz = position.z - cameraPosition.z;

            float distanceSqr = dx * dx + dz * dz;

            bool visible = distanceSqr < renderDistanceSqr;

            if (plant.transform.gameObject.activeSelf != visible)
            {
                plant.transform.gameObject.SetActive(visible);
            }

            if (!visible)
                continue;

            float distance = Mathf.Sqrt(distanceSqr);

            float fade = 1f - Mathf.SmoothStep(
                0f,
                1f,
                Mathf.InverseLerp(
                    fadeStart,
                    renderDistance,
                    distance
                )
            );

            Vector3 targetScale = plant.scale * fade;

            if (plant.transform.localScale != targetScale)
            {
                plant.transform.localScale = targetScale;
            }

            if (distanceSqr >= windDistanceSqr)
            {
                if (plant.transform.localRotation != plant.rotation)
                {
                    plant.transform.localRotation =
                        plant.rotation;
                }

                continue;
            }

            float windFade = 1f - Mathf.SmoothStep(
                0f,
                1f,
                Mathf.InverseLerp(
                    windDistance * 0.7f,
                    windDistance,
                    distance
                )
            );

            float wind =
                Mathf.Sin(
                    time * 1.65f
                    + position.x * 0.31f
                    + position.z * 0.14f
                )
                + Mathf.Sin(
                    time * 2.5f + plant.phase
                ) * 0.25f;

            float sway = wind
                         * settings.wind
                         * plant.strength
                         * windFade;

            plant.transform.localRotation =
                Quaternion.Euler(
                    sway,
                    0f,
                    sway * 0.4f
                ) * plant.rotation;
        }
    }
}