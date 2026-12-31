using UnityEngine;

[DefaultExecutionOrder(190)]
public class DesertAmbience : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ProceduralBiomeGenerator biome;
    [SerializeField] private ProceduralTerrainStreamer streamer;
    [SerializeField] private ParticleSystem sandParticles;

    [Header("Sand Particles")]
    [SerializeField, Min(0f)] private float sandRate = 8f;
    [SerializeField] private float sandHeight = 1.5f;
    [SerializeField, Min(0.01f)] private float transitionSpeed = 0.35f;

    [Header("Atmospheric Lighting")]
    [SerializeField] private Color desertSunColour = new Color(1f, 0.88f, 0.70f);
    [SerializeField, Range(0f, 1f)] private float lightingStrength = 0.45f;

    [Header("Desert Visibility")]
    [SerializeField] private bool focusSand = true;
    [SerializeField] private Color grainColour = new Color(0.64f, 0.38f, 0.16f, 0.83f);
    [SerializeField] private Vector2 grainSize = new Vector2(0.045f, 0.105f);
    [SerializeField, Range(0.4f, 1f)] private float sunBrightness = 0.76f;

    private Camera view;
    private readonly Gradient particleFade = new Gradient();

    private void ConfigureSand()
    {
        ParticleSystem ps = sand.Instance;
        if (!ps)
        {
            Debug.LogWarning("Assign DesertSandParticles to Sand Particles on DesertAmbience.", this);
            return;
        }
        var main = ps.main;
        main.loop = true;
        main.stopAction = ParticleSystemStopAction.None;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.enabled = true;
        if (focusSand)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = Vector3.zero;
            shape.rotation = Vector3.zero;
            shape.scale = new Vector3(8f, 2.8f, 7f);
            main.startSize3D = false;
            main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Max(0.01f, grainSize.x),
                Mathf.Max(0.01f, grainSize.x, grainSize.y));
            main.startColor = grainColour;
            main.startSpeed = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            main.maxParticles = 36;
            main.startDelay = 0f;
            main.gravityModifier = 0f;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.15f, 0.25f);
            velocity.z = new ParticleSystem.MinMaxCurve(0.5f, 1f);
            particleFade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f),
                    new GradientAlphaKey(0.85f, 0.65f), new GradientAlphaKey(0f, 1f) });
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = new ParticleSystem.MinMaxGradient(particleFade);
        }
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        if (!renderer) return;
        renderer.enabled = true;
    }

    private readonly BiomeParticleFollower sand = new BiomeParticleFollower();
    public float DesertBlend { get; private set; }
    public Color DesertSunColour => desertSunColour * sunBrightness;
    public float LightingStrength => lightingStrength;

    private void Awake()
    {
        if (!biome) biome = GetComponent<ProceduralBiomeGenerator>();
        if (!streamer) streamer = GetComponent<ProceduralTerrainStreamer>();
        if (sandParticles && sandParticles.gameObject.scene.IsValid())
            sandParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        sand.Bind(sandParticles, transform, true);
        ConfigureSand();
    }

    private void LateUpdate()
    {
        if (!biome || !streamer || !streamer.WorldReady ||
            !streamer.NavigationPlayer || streamer.IsInsideCave)
        {
            ResetWeather();
            return;
        }

        Vector3 position = streamer.NavigationPlayer.position;
        biome.GetBiomeBlend(position.x, position.z, out _, out _, out float weight, out _);
        float target = BiomeParticleFollower.Target(biome, position, weight);
        DesertBlend = Mathf.MoveTowards(DesertBlend, target, transitionSpeed * Time.deltaTime);
        if (!view || !view.isActiveAndEnabled) view = Camera.main;
        Vector3 centre = position;
        if (view)
        {
            if (focusSand)
            {
                Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
                centre = view.transform.position + forward * 4.6f
                    - new Vector3(2.1f, 0f, 0.7f) - Vector3.up * 1.5f;
            }
        }
        sand.Tick(centre, sandHeight, sandRate * DesertBlend, focusSand ? 4f : 10f, position);
    }

    private void ResetWeather()
    {
        DesertBlend = 0f;
        sand.Clear();
    }

    private void OnDisable()
    {
        ResetWeather();
    }

    private void OnDestroy()
    {
        sand.Release();
    }
}

internal sealed class BiomeParticleFollower
{
    private ParticleSystem effect;
    private bool ownsEffect;
    private Vector3 lastPosition;
    private Vector3 offset;
    private bool tracking;

    internal ParticleSystem Instance => effect;

    internal void Bind(ParticleSystem source, Transform parent, bool copy = false)
    {
        if (!source) return;
        ownsEffect = copy || !source.gameObject.scene.IsValid();
        effect = ownsEffect
            ? Object.Instantiate(source, parent.position, source.transform.rotation, parent)
            : source;
        if (ownsEffect) effect.gameObject.SetActive(true);
        Clear();
    }

    internal static float Target(ProceduralBiomeGenerator biome, Vector3 position, float weight)
    {
        float distance = Vector2.Distance(new Vector2(position.x, position.z), biome.WorldCentre);
        float kingdomFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
            biome.kingdomRadius, biome.kingdomRadius + biome.kingdomBlendWidth, distance));
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.9f, weight)) * kingdomFade;
    }

    internal void Tick(Vector3 position, float height, float rate, float leadLimit = 10f, Vector3? player = null)
    {
        if (!effect) return;
        Vector3 tracked = player ?? position;
        Vector3 movement = tracking ? tracked - lastPosition : Vector3.zero;
        movement.y = 0f;
        lastPosition = tracked;
        tracking = true;
        if (movement.sqrMagnitude > 400f)
        {
            movement = Vector3.zero;
            offset = Vector3.zero;
            effect.Clear(true);
        }

        Vector3 velocity = movement / Mathf.Max(Time.deltaTime, 0.001f);
        Vector3 lead = Vector3.ClampMagnitude(velocity * 1.5f, leadLimit);
        offset = Vector3.Lerp(offset, lead, 1f - Mathf.Exp(-4f * Time.deltaTime));
        effect.transform.position = position + Vector3.up * height + offset;

        var emission = effect.emission;
        emission.rateOverTime = Mathf.Max(0f, rate);
        if (rate > 0.001f)
        {
            if (!effect.isEmitting) effect.Play(true);
        }
        else if (effect.isEmitting)
        {
            effect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    internal void Clear()
    {
        tracking = false;
        offset = Vector3.zero;
        if (effect && (!effect.isStopped || effect.IsAlive(true)))
            effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    internal void Release()
    {
        if (ownsEffect && effect) Object.Destroy(effect.gameObject);
        effect = null;
    }
}
