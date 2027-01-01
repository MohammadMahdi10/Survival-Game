using UnityEngine;

public class FurnaceFire : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Light fireLight;

    [Header("Fire Settings")]
    [SerializeField] private float flickerSpeed = 8f;
    [SerializeField] private float minimumIntensity = 1.1f;
    [SerializeField] private float maximumIntensity = 1.8f;
    [SerializeField] private float flameVariation = 0.25f;

    private Transform[] flames;
    private Vector3[] originalScales;
    private Vector3[] originalPositions;

    private float seed;

    private void Awake()
    {
        seed = Random.Range(0f, 1000f);

        flames = new Transform[5];
        originalScales = new Vector3[5];
        originalPositions = new Vector3[5];

        for (int i = 0; i < flames.Length; i++)
        {
            flames[i] = transform.Find("Flame" + (i + 1));

            if (flames[i] == null)
                continue;

            originalScales[i] = flames[i].localScale;
            originalPositions[i] = flames[i].localPosition;
        }

        if (fireLight == null)
            fireLight = GetComponentInChildren<Light>();
    }

    private void Update()
    {
        float time = Time.time * flickerSpeed;

        float lightNoise = Mathf.PerlinNoise(seed, time);

        if (fireLight != null)
        {
            fireLight.intensity = Mathf.Lerp(
                minimumIntensity,
                maximumIntensity,
                lightNoise
            );
        }

        for (int i = 0; i < flames.Length; i++)
        {
            if (flames[i] == null)
                continue;

            float noise = Mathf.PerlinNoise(
                seed + i * 13.7f,
                time
            );

            float multiplier = Mathf.Lerp(
                1f - flameVariation,
                1f + flameVariation,
                noise
            );

            Vector3 scale = originalScales[i];
            scale.y *= multiplier;

            flames[i].localScale = scale;

            Vector3 position = originalPositions[i];

            position.y +=
                (scale.y - originalScales[i].y) * 0.5f;

            flames[i].localPosition = position;
        }
    }
}