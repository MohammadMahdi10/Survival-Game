using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MinimapClock : MonoBehaviour
{
    [Header("References")]
    public DayNightManager dayNightManager;
    public RectTransform celestialMarker;
    public Image sun;
    public Image moon;
    public Image background;
    public TMP_Text timeText;

    [Header("Orbit")]
    public float orbitRadius = 112f;

    [Header("Colours")]
    public Color dayColour =
        new Color32(255, 224, 149, 255);

    public Color nightColour =
        new Color32(174, 211, 255, 255);

    [Header("Testing")]
    public bool previewTime;

    [Range(0f, 24f)]
    public float testTime = 12f;

    private void Awake()
    {
        if (!dayNightManager)
            dayNightManager =
                FindFirstObjectByType<DayNightManager>();
    }

    private void LateUpdate()
    {
        if (!dayNightManager || !celestialMarker)
            return;

        float time = previewTime
            ? testTime
            : dayNightManager.currentTimeOfDay;

        time = Mathf.Repeat(time, 24f);

        // Orbit around the minimap.
        float angle =
            (270f - time * 15f) * Mathf.Deg2Rad;

        celestialMarker.anchoredPosition =
            new Vector2(
                Mathf.Cos(angle),
                Mathf.Sin(angle)
            ) * orbitRadius;

        // Smooth sunrise and sunset.
        float daylight =
            Mathf.SmoothStep(
                0f, 1f,
                Mathf.InverseLerp(5.5f, 6.5f, time)
            ) *
            (1f - Mathf.SmoothStep(
                0f, 1f,
                Mathf.InverseLerp(17.5f, 18.5f, time)
            ));

        if (sun)
            sun.color = new Color(1f, 1f, 1f, daylight);

        if (moon)
            moon.color = new Color(1f, 1f, 1f, 1f - daylight);

        if (background)
        {
            background.color = Color.Lerp(
                new Color32(15, 27, 48, 255),
                new Color32(43, 36, 26, 255),
                daylight
            );
        }

        if (timeText)
        {
            timeText.color = Color.Lerp(
                nightColour,
                dayColour,
                daylight
            );

            if (previewTime)
            {
                int minutes = Mathf.FloorToInt(time * 60f);

                timeText.text =
                    $"{minutes / 60:00}:{minutes % 60:00}";
            }
        }
    }
}