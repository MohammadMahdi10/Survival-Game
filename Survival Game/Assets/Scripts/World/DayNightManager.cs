
using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

public class DayNightManager : MonoBehaviour
{
    [Header("Time Settings")]
    public float dayDurationInSeconds = 1200f;

    [Range(0f, 24f)]
    public float currentTimeOfDay = 8f;
    public int currentDay = 1;

    [Header("Game Failure Settings")]
    public float dayOfFail = 10f;
    public bool gameFailed = false;

    [Header("Sun Light Reference")]
    public Light directionalSun;

    [Header("UI References")]
    public TextMeshProUGUI dayText;
    public TextMeshProUGUI timeText;

    [Header("Sky Color Settings (No Assets)")]
    public Color daySkyColor = new Color(0.4f, 0.7f, 1f);
    public Color nightSkyColor = new Color(0.05f, 0.05f, 0.15f);
    public Color dayEquatorColor = new Color(0.7f, 0.8f, 0.9f);
    public Color nightEquatorColor = new Color(0.1f, 0.1f, 0.2f);

    [Header("Night Visibility")]
    [SerializeField, Range(0f, 1.6f)]
    private float nightBrightness = 1f;

    [SerializeField]
    private Color moonlitSky = new Color(0.16f, 0.23f, 0.36f);

    [SerializeField]
    private Color moonlitTerrain = new Color(0.44f, 0.52f, 0.66f);

    [SerializeField]
    private Color moonlitObjects = new Color(0.37f, 0.44f, 0.56f);

    [SerializeField]
    private Color moonlitUndersides = new Color(0.22f, 0.26f, 0.34f);

    [Header("Cave Settings")]
    [SerializeField]
    private ProceduralTerrainStreamer streamer;

    [Header("Snow Atmosphere")]
    [SerializeField]
    private SnowAmbience snowAmbience;

    [SerializeField]
    private Color snowDaySky = new Color(0.62f, 0.74f, 0.84f);

    [SerializeField]
    private Color snowNightSky = new Color(0.035f, 0.055f, 0.105f);

    [SerializeField]
    private Color snowDayEquator = new Color(0.58f, 0.66f, 0.75f);

    [SerializeField]
    private Color snowNightEquator = new Color(0.065f, 0.085f, 0.14f);

    [Range(0f, 1f)]
    [SerializeField]
    private float snowSunIntensity = 0.78f;

    private Color originalGround;
    private bool lifted;

    private void Start()
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        originalGround = RenderSettings.ambientGroundColor;

        if (!streamer)
        {
            streamer = FindFirstObjectByType<ProceduralTerrainStreamer>();
        }
    }

    private void Update()
    {
        bool bossCave =
            SceneManager.GetActiveScene().name == "IceBossCave";

        bool insideCave =
            bossCave || (streamer && streamer.IsInsideCave);

        // Advance time only when outside caves.
        if (!insideCave)
        {
            currentTimeOfDay +=
                (24f / Mathf.Max(0.01f, dayDurationInSeconds))
                * Time.deltaTime;

            if (currentTimeOfDay >= 24f)
            {
                currentTimeOfDay -= 24f;
                currentDay++;
            }
        }

        // Friend's game failure logic.
        if (currentDay >= dayOfFail)
        {
            gameFailed = true;
        }

        // Preserve cave-aware lighting.
        UpdateLightingAndSky(insideCave, bossCave);

        UpdateUI();
    }

    private static Color Lift(
        Color source,
        Color minimum,
        float strength,
        float blend)
    {
        Color target = new Color(
            Mathf.Max(source.r, minimum.r * strength),
            Mathf.Max(source.g, minimum.g * strength),
            Mathf.Max(source.b, minimum.b * strength),
            source.a
        );

        return Color.Lerp(source, target, blend);
    }

    private void UpdateLightingAndSky(
        bool insideCave,
        bool bossCave)
    {
        Camera view = Camera.main;

        if (bossCave)
        {
            if (directionalSun)
            {
                directionalSun.intensity = 0f;
            }

            if (view)
            {
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor =
                    new Color(0.015f, 0.035f, 0.065f);
            }

            return;
        }

        float timePercent = currentTimeOfDay / 24f;

        float snowBlend =
            snowAmbience ? snowAmbience.SnowBlend : 0f;

        float daylight =
            Mathf.Clamp01(Mathf.Sin(timePercent * Mathf.PI));

        if (directionalSun)
        {
            directionalSun.transform.rotation =
                Quaternion.Euler(
                    timePercent * 360f - 90f,
                    170f,
                    0f
                );

            directionalSun.intensity =
                daylight * Mathf.Lerp(
                    1.2f,
                    snowSunIntensity,
                    snowBlend
                );
        }

        Color baseSky = Color.Lerp(
            Color.Lerp(nightSkyColor, daySkyColor, daylight),
            Color.Lerp(snowNightSky, snowDaySky, daylight),
            snowBlend
        );

        Color baseEquator = Color.Lerp(
            Color.Lerp(
                nightEquatorColor,
                dayEquatorColor,
                daylight
            ),
            Color.Lerp(
                snowNightEquator,
                snowDayEquator,
                daylight
            ),
            snowBlend
        );

        float hoursFromNoon =
            Mathf.Abs(currentTimeOfDay - 12f);

        float night = insideCave
            ? 0f
            : Mathf.SmoothStep(
                0f,
                1f,
                Mathf.InverseLerp(
                    6f,
                    8.5f,
                    hoursFromNoon
                )
            );

        RenderSettings.ambientSkyColor = Lift(
            baseSky,
            moonlitTerrain,
            nightBrightness,
            night
        );

        RenderSettings.ambientEquatorColor = Lift(
            baseEquator,
            moonlitObjects,
            nightBrightness,
            night
        );

        if (night > 0f || lifted)
        {
            RenderSettings.ambientGroundColor = Lift(
                originalGround,
                moonlitUndersides,
                nightBrightness,
                night
            );
        }

        lifted = night > 0f && nightBrightness > 0f;

        if (view)
        {
            view.clearFlags = CameraClearFlags.SolidColor;

            view.backgroundColor = Lift(
                baseSky,
                moonlitSky,
                Mathf.Min(1f, nightBrightness),
                night
            );
        }
    }

    private void UpdateUI()
    {
        if (dayText)
        {
            dayText.text = "DAY " + currentDay;
        }

        if (timeText)
        {
            int totalMinutes =
                Mathf.FloorToInt(currentTimeOfDay * 60f);

            int hours = (totalMinutes / 60) % 24;
            int minutes = totalMinutes % 60;

            timeText.text = $"{hours:00}:{minutes:00}";
        }
    }
}
