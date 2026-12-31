using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DistantTerrainGenerator : MonoBehaviour
{

    [Header("References")]
    [SerializeField] private ProceduralBiomeGenerator biomeGenerator;
    [SerializeField] private ProceduralEnvironmentSpawner environmentSpawner;
    [SerializeField] private Material distantTerrainMaterial;

    [Header("Distant Terrain Settings")]
    [SerializeField] private int meshResolution = 256;
    [SerializeField] private int textureResolution = 512;

    [Header("Outer Terrain Variation")]
    [SerializeField] private float variationBlendDistance = 600f;
    [SerializeField] private float largeVariationScale = 0.0005f;
    [SerializeField] private float mediumVariationScale = 0.0015f;
    [SerializeField] private float variationStrength = 60f;

    private float worldMinX;
    private float worldMaxX;
    private float worldMinZ;
    private float worldMaxZ;

    [SerializeField, Min(1f)] private float treeLoadDistance = 1000f;

    private bool streamed;
    private int GridResolution => streamed ? 32 : meshResolution;
    private int ColourResolution => streamed ? 32 : textureResolution;
    public float DetailDistance => Mathf.Max(1f, treeLoadDistance);
    public bool HasMaterial => distantTerrainMaterial != null;

    public void PrepareStreaming(ProceduralBiomeGenerator source, ProceduralEnvironmentSpawner plants)
    {
        biomeGenerator = source;
        environmentSpawner = plants;
        streamed = true;
        Vector2 centre = source.WorldCentre;
        Vector3 extent = source.snowTerrain.terrainData.size;
        worldMinX = centre.x - extent.x;
        worldMaxX = centre.x + extent.x;
        worldMinZ = centre.y - extent.z;
        worldMaxZ = centre.y + extent.z;
        Transform baked = transform.Find("GeneratedDistantTerrain");
        if (baked != null)
        {
            baked.gameObject.SetActive(false);
        }
    }

    public GameObject LoadScenery(Transform parent, Vector2 origin, float width)
    {
        return LoadScenery(parent, origin, width, 0);
    }

    public GameObject LoadScenery(Transform parent, Vector2 origin, float width, int sharedNeighbours)
    {
        return CreateTerrainMesh(parent, origin.x, origin.y, width, width, sharedNeighbours);
    }

    public void PopulateScenery(Transform tile)
    {
        if (!tile || !tile.TryGetComponent<Terrain>(out var terrain)) return;
        environmentSpawner.PlaceSwampTerrain(terrain, tile, tile, true);
    }

    [ContextMenu("Generate Distant Terrain")]
    public void GenerateDistantTerrain()
    {
        if (streamed || biomeGenerator == null || !biomeGenerator.LayersReady ||
            !biomeGenerator.EnvironmentSpawner || distantTerrainMaterial == null || meshResolution < 2)
        {
            return;
        }

        Terrain[] terrains = { biomeGenerator.snowTerrain, biomeGenerator.plainsTerrain, biomeGenerator.desertTerrain, biomeGenerator.swampTerrain };

        float minX = float.PositiveInfinity;
        float minZ = float.PositiveInfinity;

        foreach (Terrain terrain in terrains)
        {
            if (terrain == null || terrain.terrainData == null)
            {
                return;
            }

            minX = Mathf.Min(minX, terrain.transform.position.x);
            minZ = Mathf.Min(minZ, terrain.transform.position.z);
        }

        float innerTileWidth = terrains[0].terrainData.size.x;
        float innerTileLength = terrains[0].terrainData.size.z;

        worldMinX = minX;
        worldMaxX = minX + innerTileWidth * 2f;
        worldMinZ = minZ;
        worldMaxZ = minZ + innerTileLength * 2f;

        Transform previous = transform.Find("GeneratedDistantTerrain");
        var reusable = new Dictionary<string, TerrainData>();
        if (previous != null)
        {
            foreach (Terrain item in previous.GetComponentsInChildren<Terrain>(true))
                if ((item.name.StartsWith("SnowPreview_") || item.name.StartsWith("LayeredPreview_")) &&
                    item.terrainData &&
                    item.terrainData.name == item.name)
                    reusable[item.name] = item.terrainData;
        }

        if (previous != null)
        {
            previous.name = "PreviousDistantTerrain";
            previous.gameObject.SetActive(false);

            if (Application.isPlaying)
            {
                Destroy(previous.gameObject);
            }
            else
            {
                DestroyImmediate(previous.gameObject);
            }
        }

        GameObject container = new GameObject("GeneratedDistantTerrain");
        container.transform.SetParent(transform, false);

        const float outerDepth = 2500f;
        float[] xStarts = { worldMinX - outerDepth, worldMinX, worldMinX + innerTileWidth, worldMaxX };
        float[] zStarts = { worldMinZ - outerDepth, worldMinZ, worldMinZ + innerTileLength, worldMaxZ };
        float[] xWidths = { outerDepth, innerTileWidth, innerTileWidth, outerDepth };
        float[] zLengths = { outerDepth, innerTileLength, innerTileLength, outerDepth };

        bool[,] layered = new bool[4, 4];
        for (int row = 0; row < 4; row++)
            for (int col = 0; col < 4; col++)
                layered[col, row] = (col > 0 && col < 3 && row > 0 && row < 3) ||
                    NeedsLayeredPreview(new Rect(xStarts[col], zStarts[row], xWidths[col], zLengths[row]));

        for (int z = 0; z < 4; z++)
        {
            for (int x = 0; x < 4; x++)
            {
                if (x >= 1 && x <= 2 && z >= 1 && z <= 2)
                {
                    continue;
                }

                Rect area = new Rect(xStarts[x], zStarts[z], xWidths[x], zLengths[z]);
                if (layered[x, z])
                    CreateLayeredPreview(container.transform, area, reusable);
                else
                {
                    int mask = 0;
                    for (int i = 0; i < 9; i++)
                    {
                        int col = x + i % 3 - 1;
                        int row = z + i / 3 - 1;
                        if (col >= 0 && col < 4 && row >= 0 && row < 4 && layered[col, row])
                            mask |= 1 << i;
                    }
                    CreateTerrainMesh(container.transform, area.x, area.y, area.width, area.height, mask);
                }
            }
        }

    }

    private bool NeedsLayeredPreview(Rect area)
    {
        int columns = Mathf.Max(1, Mathf.RoundToInt(area.width / 250f)) * 32;
        int rows = Mathf.Max(1, Mathf.RoundToInt(area.height / 250f)) * 32;
        for (int z = 0; z <= rows; z++)
            for (int x = 0; x <= columns; x++)
                if (biomeGenerator.UsesLayeredGround(
                    area.x + area.width * x / columns,
                    area.y + area.height * z / rows, false)) return true;
        return false;
    }

    private void CreateLayeredPreview(Transform parent, Rect area, Dictionary<string, TerrainData> reusable)
    {
        Terrain source = biomeGenerator.snowTerrain;
        TerrainData template = source.terrainData;
        string key = Mathf.RoundToInt(area.x - worldMinX)
            + "_" + Mathf.RoundToInt(area.y - worldMinZ);
        string tileName = reusable.ContainsKey("SnowPreview_" + key)
            ? "SnowPreview_" + key : "LayeredPreview_" + key;
        if (!reusable.TryGetValue(tileName, out TerrainData data) ||
            data == source.terrainData || data == biomeGenerator.plainsTerrain.terrainData ||
            data == biomeGenerator.desertTerrain.terrainData || data == biomeGenerator.swampTerrain.terrainData)
            data = new TerrainData { name = tileName };
        data.heightmapResolution = template.heightmapResolution;
        data.alphamapResolution = template.alphamapResolution;
        data.size = new Vector3(area.width, template.size.y, area.height);
        GameObject obj = Terrain.CreateTerrainGameObject(data);
        obj.name = tileName;
        obj.tag = "EditorOnly";
        obj.transform.SetParent(parent, true);
        obj.transform.position = new Vector3(area.x, source.transform.position.y, area.y);
        obj.layer = source.gameObject.layer;
        Terrain tile = obj.GetComponent<Terrain>();
        tile.allowAutoConnect = false;
        tile.materialTemplate = source.materialTemplate;
        tile.heightmapPixelError = source.heightmapPixelError;
        tile.basemapDistance = source.basemapDistance;
        biomeGenerator.FillTerrainTile(tile);
        tile.Flush();
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            if (!UnityEditor.AssetDatabase.Contains(data))
            {
                const string folder = "Assets/GeneratedLayeredPreview";
                if (!UnityEditor.AssetDatabase.IsValidFolder(folder))
                    UnityEditor.AssetDatabase.CreateFolder("Assets", "GeneratedLayeredPreview");
                var path = UnityEditor.AssetDatabase.GenerateUniqueAssetPath(folder + "/" + tileName + ".asset");
                UnityEditor.AssetDatabase.CreateAsset(data, path);
            }
            UnityEditor.EditorUtility.SetDirty(data);
        }
#endif
        biomeGenerator.EnvironmentSpawner.SpawnSnowPreview(tile, obj.transform);
        biomeGenerator.EnvironmentSpawner.PlaceDesertTerrain(tile, obj.transform, true);
        biomeGenerator.EnvironmentSpawner.PlaceSwampTerrain(tile, obj.transform, obj.transform, true);
        if (biomeGenerator.Water)
            biomeGenerator.Water.PopulateTile(tile, biomeGenerator.WorldCentre, float.PositiveInfinity);
        foreach (Collider obstacle in obj.GetComponentsInChildren<Collider>(true))
            obstacle.enabled = false;
    }

    private float SampleDistantHeight(float x, float z)
    {
        float originalHeight = biomeGenerator.SampleWorldHeight(x, z);

        float outsideX = Mathf.Max(worldMinX - x, x - worldMaxX, 0f);
        float outsideZ = Mathf.Max(worldMinZ - z, z - worldMaxZ, 0f);
        float outsideDistance = Mathf.Max(outsideX, outsideZ);

        if (streamed && outsideDistance <= 0f)
        {
            return originalHeight;
        }
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, variationBlendDistance, outsideDistance));

        float offsetX = biomeGenerator.seed * 0.137f;
        float offsetZ = biomeGenerator.seed * 0.293f;

        float largeNoise = Mathf.PerlinNoise(x * largeVariationScale + offsetX + 173f, z * largeVariationScale + offsetZ + 291f);
        float mediumNoise = Mathf.PerlinNoise(x * mediumVariationScale + offsetX + 431f, z * mediumVariationScale + offsetZ + 619f);

        float relief = Mathf.Clamp((originalHeight - 50f) * 0.2f, 0f, 80f);
        float variation = ((largeNoise - 0.5f) * 2f + (mediumNoise - 0.5f) * 0.5f) * (variationStrength + relief);

        biomeGenerator.GetBiomeBlend(x, z, out float snow, out float plains, out float desert, out float swamp);
        if (desert > 0f) return originalHeight;
        float height = originalHeight + variation * blend * Mathf.Clamp01(1f - snow - plains);

        if (float.IsNaN(height) || float.IsInfinity(height))
        {
            return 0f;
        }

        return height;
    }

    private static readonly Color[] FallbackColours = {
        new Color(0.88f, 0.9f, 0.94f), new Color(0.44f, 0.54f, 0.31f),
        new Color(0.79f, 0.66f, 0.43f), new Color(0.28f, 0.36f, 0.22f),
        new Color(0.43f, 0.44f, 0.45f), new Color(0.32f, 0.27f, 0.19f)
    };

    private Texture2D GenerateBiomeTexture(float startX, float startZ, float width, float length, Mesh mesh)
    {
        Texture2D texture = new Texture2D(ColourResolution, ColourResolution, TextureFormat.RGBA32, true);
        texture.wrapMode = TextureWrapMode.Clamp;

        TerrainLayer[] layers = { biomeGenerator.snowLayer, biomeGenerator.plainsLayer, biomeGenerator.desertLayer, biomeGenerator.swampLayer, biomeGenerator.rockLayer, biomeGenerator.mudLayer };

        Color[] pixels = new Color[ColourResolution * ColourResolution];

        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;

        int vertexCount = GridResolution + 1;

        for (int z = 0; z < ColourResolution; z++)
        {
            for (int x = 0; x < ColourResolution; x++)
            {
                float u = x / (float)(ColourResolution - 1);
                float v = z / (float)(ColourResolution - 1);

                float worldX = startX + u * width;
                float worldZ = startZ + v * length;

                biomeGenerator.GetBiomeBlend(worldX, worldZ, out float snow, out float plains, out float desert, out float swamp);

                float meshX = u * GridResolution;
                float meshZ = v * GridResolution;

                int ix = Mathf.Min(Mathf.FloorToInt(meshX), GridResolution - 1);
                int iz = Mathf.Min(Mathf.FloorToInt(meshZ), GridResolution - 1);

                float fx = meshX - ix;
                float fz = meshZ - iz;

                int a = iz * vertexCount + ix;
                int b = a + 1;
                int c = a + vertexCount;
                int d = c + 1;

                Vector3 normalBottom = Vector3.Lerp(normals[a], normals[b], fx);
                Vector3 normalTop = Vector3.Lerp(normals[c], normals[d], fx);
                Vector3 normal = Vector3.Lerp(normalBottom, normalTop, fz).normalized;

                float slope = Vector3.Angle(normal, Vector3.up);

                float heightBottom = Mathf.Lerp(vertices[a].y, vertices[b].y, fx);
                float heightTop = Mathf.Lerp(vertices[c].y, vertices[d].y, fx);
                float mountainHeight = Mathf.Lerp(heightBottom, heightTop, fz);

                float mudWeight = swamp * biomeGenerator.GetSwampMudMask(worldX, worldZ, mountainHeight);
                swamp -= mudWeight;

                biomeGenerator.PlainsGroundWeights(worldX, worldZ, slope, plains,
                    out float soil, out float stone, out float dry);
                float[] weights = { snow, plains - soil - stone - dry, desert + dry, swamp, stone, mudWeight + soil };

                Color colour = Color.black;

                for (int i = 0; i < layers.Length; i++)
                {
                    if (layers[i] == null || layers[i].diffuseTexture == null || weights[i] <= 0f)
                    {
                        continue;
                    }

                    Texture2D diffuse = layers[i].diffuseTexture;

                    float bakeTileSizeX = Mathf.Max(layers[i].tileSize.x, width / (ColourResolution - 1f) * 4f);
                    float bakeTileSizeZ = Mathf.Max(layers[i].tileSize.y, length / (ColourResolution - 1f) * 4f);

                    float textureU = Mathf.Repeat((worldX + layers[i].tileOffset.x) / bakeTileSizeX, 1f);
                    float textureV = Mathf.Repeat((worldZ + layers[i].tileOffset.y) / bakeTileSizeZ, 1f);

                    Color sample = Color.gray;
                    if (diffuse.isReadable)
                    {
                        sample = diffuse.GetPixelBilinear(textureU, textureV);
                    }
                    else
                    {
                        sample = FallbackColours[i];
                    }
                    colour += sample * weights[i];
                }

                pixels[z * ColourResolution + x] = colour;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(true, true);

        return texture;
    }

    private static float ReliefWeight(int mask, float u, float v)
    {
        float nearestSquared = 0.25f;
        for (int i = 0; i < 9; i++)
        {
            if ((mask & (1 << i)) == 0) continue;
            int column = i % 3;
            int row = i / 3;
            float dx = column == 0 ? u : column == 2 ? 1f - u : 0f;
            float dz = row == 0 ? v : row == 2 ? 1f - v : 0f;
            nearestSquared = Mathf.Min(nearestSquared, dx * dx + dz * dz);
        }
        return Mathf.SmoothStep(0f, 1f, 2f * Mathf.Sqrt(nearestSquared));
    }

    private GameObject CreateTerrainMesh(Transform parent, float startX, float startZ, float width, float length,
        int sharedNeighbours = 0)
    {
        int vertexCount = GridResolution + 1;

        Vector3[] vertices = new Vector3[vertexCount * vertexCount];
        Vector2[] uvs = new Vector2[vertices.Length];
        int[] triangles = new int[GridResolution * GridResolution * 6];

        for (int z = 0; z < vertexCount; z++)
        {
            for (int x = 0; x < vertexCount; x++)
            {
                float localX = x / (float)GridResolution * width;
                float localZ = z / (float)GridResolution * length;

                float worldX = startX + localX;
                float worldZ = startZ + localZ;
                float height = SampleDistantHeight(worldX, worldZ);
                if (sharedNeighbours != 0)
                {
                    float weight = ReliefWeight(sharedNeighbours, localX / width, localZ / length);
                    if (weight < 1f)
                        height = Mathf.Lerp(biomeGenerator.SampleWorldHeight(worldX, worldZ), height, weight);
                }

                int index = z * vertexCount + x;

                vertices[index] = new Vector3(localX, height, localZ);
                uvs[index] = new Vector2(x / (float)GridResolution, z / (float)GridResolution);
            }
        }

        int triangleIndex = 0;

        for (int z = 0; z < GridResolution; z++)
        {
            for (int x = 0; x < GridResolution; x++)
            {
                int a = z * vertexCount + x;
                int b = a + 1;
                int c = a + vertexCount;
                int d = c + 1;

                triangles[triangleIndex++] = a;
                triangles[triangleIndex++] = c;
                triangles[triangleIndex++] = b;

                triangles[triangleIndex++] = b;
                triangles[triangleIndex++] = c;
                triangles[triangleIndex++] = d;
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "DistantTerrainMesh";
        if (vertices.Length > 65535)
        {
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }

        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GameObject terrainObject = new GameObject("DistantTerrain");
        terrainObject.transform.SetParent(parent);
        terrainObject.transform.position = new Vector3(startX, 0f, startZ);
        terrainObject.transform.rotation = Quaternion.identity;
        terrainObject.transform.localScale = Vector3.one;

        MeshFilter filter = terrainObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        MeshRenderer renderer = terrainObject.AddComponent<MeshRenderer>();

        Material material = new Material(distantTerrainMaterial);
        Texture2D biomeTexture = GenerateBiomeTexture(startX, startZ, width, length, mesh);

        if (material.HasProperty("_MainTex"))
        {
            material.SetTexture("_MainTex", biomeTexture);
        }

        if (material.HasProperty("_BaseMap"))
        {
            material.SetTexture("_BaseMap", biomeTexture);
        }

        renderer.sharedMaterial = material;


        if (streamed)
        {
            StreamedSceneryAssets assets = terrainObject.AddComponent<StreamedSceneryAssets>();
            assets.Track(mesh, material, biomeTexture);
        }
        return terrainObject;
    }
}
