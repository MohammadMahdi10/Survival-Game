using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ProceduralSwampWater : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ProceduralBiomeGenerator biomeGenerator;
    [SerializeField] private Material swampWaterMaterial;

    [Header("Water Generation")]
    [SerializeField] private float meshSpacing = 6f;
    [SerializeField] private float minimumSwampWeight = 0.6f;

    [Header("World Limits")]
    [SerializeField] private float kingdomExclusionRadius = 350f;


    public bool ReadyForStreaming => swampWaterMaterial != null && meshSpacing > 0f;

    public void BeginStreaming(ProceduralBiomeGenerator source)
    {
        biomeGenerator = source;
        Transform baked = transform.Find("GeneratedSwampWater");
        if (baked != null)
        {
            baked.gameObject.SetActive(false);
        }
    }

    public void PopulateTile(Terrain tile, Vector2 centre, float radius)
    {
        if (ReadyForStreaming && biomeGenerator) GenerateWaterTile(tile, tile.transform, centre);
    }

    [ContextMenu("Generate Swamp Water")]
    public void GenerateSwampWater()
    {
        if (biomeGenerator == null || swampWaterMaterial == null || meshSpacing <= 0f)
        {
            return;
        }

        Terrain[] terrains = { biomeGenerator.snowTerrain, biomeGenerator.plainsTerrain, biomeGenerator.desertTerrain, biomeGenerator.swampTerrain };

        foreach (Terrain terrain in terrains)
        {
            if (terrain == null || terrain.terrainData == null)
            {
                return;
            }
        }

        float minX = float.PositiveInfinity;
        float minZ = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxZ = float.NegativeInfinity;

        foreach (Terrain terrain in terrains)
        {
            Vector3 origin = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;

            minX = Mathf.Min(minX, origin.x);
            minZ = Mathf.Min(minZ, origin.z);
            maxX = Mathf.Max(maxX, origin.x + size.x);
            maxZ = Mathf.Max(maxZ, origin.z + size.z);
        }

        Vector2 worldCentre = new Vector2((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f);

        Transform previous = transform.Find("GeneratedSwampWater");

        if (previous != null)
        {
            if (Application.isPlaying)
            {
                Destroy(previous.gameObject);
            }
            else
            {
                DestroyImmediate(previous.gameObject);
            }
        }

        GameObject container = new GameObject("GeneratedSwampWater");
        container.transform.SetParent(transform, false);

        foreach (Terrain terrain in terrains)
        {
            GenerateWaterTile(terrain, container.transform, worldCentre);
        }
    }

    private const float DepthForFullOpacity = 3f;
    private const float GroundClearance = 0.05f;

    public Material SwampWaterMaterial => swampWaterMaterial;
    public float MinimumSwampWeight => minimumSwampWeight;

    public static Color GetWaterVertexColour(float groundY, float level)
    {
        float alpha = Mathf.Clamp01((level - groundY) / DepthForFullOpacity);
        return new Color(1f, 1f, 1f, alpha);
    }

    public static void PrepareAnimatedWater(Mesh mesh, List<Vector3> vertices, float width, float length)
    {
        var edges = new List<Vector2>(vertices.Count);
        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 v = vertices[i];
            float distance = Mathf.Min(Mathf.Min(v.x, width - v.x), Mathf.Min(v.z, length - v.z));
            edges.Add(new Vector2(distance <= 0.01f ? 1f : 0f, 0f));
        }
        mesh.SetUVs(1, edges);
        Bounds bounds = mesh.bounds;
        bounds.Expand(new Vector3(0f, 0.52f, 0f));
        mesh.bounds = bounds;
    }

    private void GenerateWaterTile(Terrain terrain, Transform parent, Vector2 worldCentre)
    {
        Vector3 origin = terrain.transform.position;
        Vector3 terrainSize = terrain.terrainData.size;

        float pitch = 250f / Mathf.Clamp(Mathf.CeilToInt(250f / Mathf.Max(2f, meshSpacing)), 1, 125);
        int cellsX = Mathf.Max(1, Mathf.RoundToInt(terrainSize.x / pitch));
        int cellsZ = Mathf.Max(1, Mathf.RoundToInt(terrainSize.z / pitch));
        float stepX = terrainSize.x / cellsX;
        float stepZ = terrainSize.z / cellsZ;
        float level = biomeGenerator.SwampWaterLevel;
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var colours = new List<Color>();
        var triangles = new List<int>();
        int stride = cellsX + 1;
        var heights = new float[stride * 2];
        var ids = new int[stride * 2];
        int Point(int x, int z)
        {
            int k = (z & 1) * stride + x;
            if (ids[k] > 0) return ids[k] - 1;
            float lx = x == cellsX ? terrainSize.x : x * stepX;
            float lz = z == cellsZ ? terrainSize.z : z * stepZ;
            vertices.Add(new Vector3(lx, level - origin.y, lz));
            uvs.Add(new Vector2(origin.x + lx, origin.z + lz) * 0.1f);
            colours.Add(GetWaterVertexColour(heights[k], level));
            ids[k] = vertices.Count;
            return vertices.Count - 1;
        }
        for (int z = 0; z <= cellsZ; z++)
        {
            int row = (z & 1) * stride;
            int prev = stride - row;
            for (int x = 0; x <= cellsX; x++)
            {
                heights[row + x] = origin.y + terrain.terrainData.GetInterpolatedHeight(
                    (float)x / cellsX, (float)z / cellsZ);
                ids[row + x] = 0;
            }
            if (z == 0) continue;
            for (int x = 0; x < cellsX; x++)
            {
                float low = Mathf.Min(Mathf.Min(heights[row + x], heights[row + x + 1]),
                    Mathf.Min(heights[prev + x], heights[prev + x + 1]));
                if (low >= level - GroundClearance) continue;
                Vector2 centre = new Vector2(origin.x + (x + .5f) * stepX, origin.z + (z - .5f) * stepZ);
                if ((centre - worldCentre).sqrMagnitude < kingdomExclusionRadius * kingdomExclusionRadius) continue;
                biomeGenerator.GetBiomeBlend(centre.x, centre.y, out _, out _, out _, out float swamp);
                if (swamp < minimumSwampWeight) continue;
                int a = Point(x, z - 1), b = Point(x + 1, z - 1), c = Point(x, z), d = Point(x + 1, z);
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
        }

        if (vertices.Count == 0)
        {
            return;
        }

        Mesh mesh = new Mesh();
        mesh.name = "SwampWaterMesh";
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colours);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        PrepareAnimatedWater(mesh, vertices, terrainSize.x, terrainSize.z);

        GameObject waterObject = new GameObject("SwampWater");
        waterObject.transform.SetParent(parent, false);
        waterObject.transform.position = origin;

        waterObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer waterRenderer = waterObject.AddComponent<MeshRenderer>();
        waterRenderer.sharedMaterial = swampWaterMaterial;
        waterRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
