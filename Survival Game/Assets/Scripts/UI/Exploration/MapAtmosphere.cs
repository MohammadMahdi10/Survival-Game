using UnityEngine;

public class MapAtmosphere : MonoBehaviour
{
    [Header("References")]
    public ExplorationMap map;

    [Header("Noise Settings")]
    [Range(64, 512)]
    public int noiseResolution = 256;

    private Texture2D noiseTexture;

    private static readonly int NoiseID =
        Shader.PropertyToID("_ExplorationNoise");

    private static readonly int TimeID =
        Shader.PropertyToID("_ExplorationTime");

    private static readonly int MiniUVID =
        Shader.PropertyToID("_ExplorationMiniUV");

    private void Awake()
    {
        GenerateNoise();
    }

    private void GenerateNoise()
    {
        int size = noiseResolution;

        noiseTexture = new Texture2D(
            size,
            size,
            TextureFormat.RGBA32,
            true,
            true
        );

        noiseTexture.name = "Exploration Cloud Noise";

        noiseTexture.wrapMode = TextureWrapMode.Repeat;
        noiseTexture.filterMode = FilterMode.Trilinear;

        Color32[] pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float v = y / (float)size;

                float red = SeamlessNoise(
                    u, v, 32f, 13f
                );

                float green = SeamlessNoise(
                    u, v, 32f, 87f
                );

                float blue = SeamlessNoise(
                    u, v, 32f, 154f
                );

                pixels[y * size + x] = new Color32(
                    (byte)(Mathf.Clamp01(red) * 255f),
                    (byte)(Mathf.Clamp01(green) * 255f),
                    (byte)(Mathf.Clamp01(blue) * 255f),
                    255
                );
            }
        }

        noiseTexture.SetPixels32(pixels);
        noiseTexture.Apply(true, true);

        Shader.SetGlobalTexture(
            NoiseID,
            noiseTexture
        );
    }

    private float SeamlessNoise(
        float u,
        float v,
        float scale,
        float offset)
    {
        float x = u * scale;
        float y = v * scale;

        float a = Mathf.PerlinNoise(
            x + offset,
            y + offset
        );

        float b = Mathf.PerlinNoise(
            x - scale + offset,
            y + offset
        );

        float c = Mathf.PerlinNoise(
            x + offset,
            y - scale + offset
        );

        float d = Mathf.PerlinNoise(
            x - scale + offset,
            y - scale + offset
        );

        float horizontalA = Mathf.Lerp(a, b, u);
        float horizontalB = Mathf.Lerp(c, d, u);

        return Mathf.Lerp(
            horizontalA,
            horizontalB,
            v
        );
    }

    private void Update()
    {
        Shader.SetGlobalFloat(
            TimeID,
            Time.unscaledTime
        );

        if (!map || !map.IsReady || !map.MapPlayer)
            return;

        Vector2 uv = map.GetMapUV(
            map.CurrentPlayerPosition
        );

        float scale =
            map.minimapRadius /
            Mathf.Max(1f, map.WorldRadius);

        Shader.SetGlobalVector(
            MiniUVID,
            new Vector4(
                uv.x,
                uv.y,
                scale,
                scale
            )
        );
    }

    private void OnDestroy()
    {
        if (noiseTexture)
            Destroy(noiseTexture);
    }
}