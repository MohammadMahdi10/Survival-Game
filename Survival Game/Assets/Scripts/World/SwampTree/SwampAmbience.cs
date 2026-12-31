using UnityEngine;

[DefaultExecutionOrder(210)]
[DisallowMultipleComponent]
public sealed class SwampAmbience : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ProceduralBiomeGenerator biome;
    [SerializeField] private ProceduralTerrainStreamer streamer;
    [SerializeField] private Light directionalSun;

    [Header("Swamp Fog")]
    [SerializeField, Range(5f,120f)] private float fogStart = 35f;
    [SerializeField, Range(140f,550f)] private float fogEnd = 275f;
    [SerializeField, Range(0f,.15f)] private float fogVariation = .065f;
    [SerializeField, Min(.01f)] private float transitionSpeed = .38f;

    [Header("Sky and Lighting")]
    [SerializeField] private Color dayHaze = new Color(.49f,.575f,.51f);
    [SerializeField] private Color nightHaze = new Color(.035f,.064f,.073f);
    [SerializeField, Range(0f,.45f)] private float sunDimming = .16f;

    private Light adjustedSun;
    private float savedIntensity;
    public float SwampBlend { get; private set; }

    private void Awake()
    {
        if (!biome) biome = GetComponent<ProceduralBiomeGenerator>();
        if (!streamer) streamer = GetComponent<ProceduralTerrainStreamer>();
    }

    private void LateUpdate()
    {
        if (!biome || !streamer || !streamer.WorldReady || streamer.IsInsideCave ||
            !streamer.NavigationPlayer)
        {
            ResetWeather();
            return;
        }
        Vector3 p = streamer.NavigationPlayer.position;
        biome.GetBiomeBlend(p.x,p.z,out _,out _,out _,out float weight);
        float radius = Vector2.Distance(new Vector2(p.x,p.z),biome.WorldCentre);
        float outside = Mathf.InverseLerp(biome.kingdomRadius,
            biome.kingdomRadius + Mathf.Max(1f,biome.kingdomBlendWidth),radius);
        float target = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.2f,.87f,weight))*outside;
        SwampBlend = Mathf.MoveTowards(SwampBlend,target,transitionSpeed*Time.deltaTime);
    }

    public void BlendFog(ref float start, ref float end, float share)
    {
        float variation = 1f + fogVariation*(Mathf.PerlinNoise(Time.time*.038f,17.4f)*2f-1f);
        start = Mathf.Lerp(start,fogStart*variation,share);
        end = Mathf.Lerp(end,fogEnd*variation,share);
    }

    public Color BeginLighting(float daylight)
    {
        RestoreLighting();
        Light sun = directionalSun ? directionalSun : RenderSettings.sun;
        if (sun)
        {
            float elevation = Mathf.Clamp01(-sun.transform.forward.y * 3f);
            daylight = sun.isActiveAndEnabled
                ? Mathf.Min(daylight,Mathf.SmoothStep(0f,1f,elevation)*Mathf.Clamp01(sun.intensity*1.6f))
                : 0f;
            if (daylight > 0f && SwampBlend > .001f)
            {
                adjustedSun = sun;
                savedIntensity = sun.intensity;
                sun.intensity = savedIntensity*(1f - SwampBlend*daylight*sunDimming);
            }
        }
        return Color.Lerp(nightHaze,dayHaze,daylight);
    }

    public void RestoreLighting()
    {
        if (adjustedSun) adjustedSun.intensity = savedIntensity;
        adjustedSun = null;
    }

    private void ResetWeather()
    {
        RestoreLighting();
        SwampBlend = 0f;
    }

    private void OnDisable()
    {
        ResetWeather();
    }
}
