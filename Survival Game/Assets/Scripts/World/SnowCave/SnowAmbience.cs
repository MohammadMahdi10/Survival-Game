using UnityEngine;

[DefaultExecutionOrder(200)]
public class SnowAmbience : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ProceduralBiomeGenerator biome;
    [SerializeField] private ProceduralTerrainStreamer streamer;
    [SerializeField] private ParticleSystem snowfall;
    [SerializeField] private Light directionalSun;
    private DesertAmbience desertAmbience;
    private Vector3 previousPlayerPosition;
    private Vector3 snowOffset;
    private bool hasPreviousPosition;

    [Header("Snowfall")]
    [SerializeField] private float snowfallRate = 75f;
    [SerializeField] private float snowfallHeight = 9f;
    [SerializeField] private float transitionSpeed = 0.35f;

    [Header("Atmospheric Lighting")]
    [SerializeField]
    private Color snowSunColour =
        new Color(0.82f, 0.9f, 1f);

    [Range(0f, 1f)]
    [SerializeField] private float lightingStrength = 0.65f;

    private Color originalSunColour;
    private float snowBlend;
    private bool initialised;

    public float SnowBlend => snowBlend;

    private void Awake()
    {
        desertAmbience = GetComponent<DesertAmbience>();
        if (biome == null)
            biome = GetComponent<ProceduralBiomeGenerator>();

        if (streamer == null)
            streamer = GetComponent<ProceduralTerrainStreamer>();

        if (directionalSun != null)
            originalSunColour = directionalSun.color;

        if (snowfall != null)
        {
            snowfall.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear
            );
        }

        initialised = true;
    }

    private void LateUpdate()
    {
        if (biome == null ||
            streamer == null ||
            !streamer.WorldReady ||
            streamer.NavigationPlayer == null ||
            streamer.IsInsideCave)
        {
            ResetWeather();
            return;
        }

        Vector3 position =
            streamer.NavigationPlayer.position;

        float weight = biome.GetSnowBiomeWeight(
            position.x,
            position.z
        );

        float distance = Vector2.Distance(
            new Vector2(position.x, position.z),
            biome.WorldCentre
        );

        float kingdomFade = Mathf.SmoothStep(
            0f,
            1f,
            Mathf.InverseLerp(
                biome.kingdomRadius,
                biome.kingdomRadius +
                biome.kingdomBlendWidth,
                distance
            )
        );

        float target = Mathf.SmoothStep(
            0f,
            1f,
            Mathf.InverseLerp(0.25f, 0.9f, weight)
        ) * kingdomFade;

        snowBlend = Mathf.MoveTowards(
            snowBlend,
            target,
            transitionSpeed * Time.deltaTime
        );

        UpdateSnowfall(position);
        UpdateLighting();
    }

    private void UpdateSnowfall(Vector3 position)
    {
        if (snowfall == null)
            return;

        if (!hasPreviousPosition)
        {
            previousPlayerPosition = position;
            hasPreviousPosition = true;
        }

        Vector3 movement = position - previousPlayerPosition;

        previousPlayerPosition = position;

        movement.y = 0f;

        Vector3 velocity = movement /
            Mathf.Max(Time.deltaTime, 0.001f);

        Vector3 targetOffset = Vector3.ClampMagnitude(
            velocity * 1.5f,
            10f
        );

        snowOffset = Vector3.Lerp(
            snowOffset,
            targetOffset,
            1f - Mathf.Exp(-4f * Time.deltaTime)
        );

        snowfall.transform.position =
            position
            + Vector3.up * snowfallHeight
            + snowOffset;

        ParticleSystem.EmissionModule emission =
            snowfall.emission;

        emission.rateOverTime =
            snowfallRate * snowBlend;

        if (snowBlend > 0.001f)
        {
            if (!snowfall.isEmitting)
                snowfall.Play(true);
        }
        else if (snowfall.isEmitting)
        {
            snowfall.Stop(
                true,
                ParticleSystemStopBehavior.StopEmitting
            );
        }
    }

    private void UpdateLighting()
    {
        if (directionalSun == null)
            return;

        Color targetColour = originalSunColour;

        if (desertAmbience != null)
        {
            targetColour = Color.Lerp(
                targetColour,
                desertAmbience.DesertSunColour,
                desertAmbience.DesertBlend *
                desertAmbience.LightingStrength
            );
        }

        targetColour = Color.Lerp(
            targetColour,
            snowSunColour,
            snowBlend * lightingStrength
        );

        directionalSun.color = targetColour;
    }

    private void ResetWeather()
    {
        snowBlend = 0f;

        if (snowfall != null && snowfall.IsAlive(true))
        {
            snowfall.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear
            );
        }

        if (directionalSun != null && initialised)
            directionalSun.color = originalSunColour;
    }

    private void OnDisable()
    {
        ResetWeather();
    }
}