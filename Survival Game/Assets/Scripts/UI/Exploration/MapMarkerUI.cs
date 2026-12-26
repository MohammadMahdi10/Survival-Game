using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MapMarkerUI : MonoBehaviour
{
    [Header("References")]
    public Image border;
    public Image background;
    public RawImage icon;
    public TMP_Text completed;
    public Image pulse;
    public TMP_Text fallbackText;

    [Header("Animation")]
    public float appearanceDuration = .35f;
    public float pulseDuration = 2.2f;
    public float breathingAmount = .045f;
    public float breathingSpeed = 2.5f;

    private RectTransform rect;

    private bool pulsing;
    private bool isCompleted;
    private bool configured;

    private float appearance;
    private float completionProgress;
    private float timeOffset;

    private Color markerColour;

    private void Awake()
    {
        rect = GetComponent<RectTransform>();

        timeOffset = Random.Range(0f, 6.28f);
    }

    private void OnEnable()
    {
        appearance = 0f;

        transform.localScale =
            Vector3.one * .15f;
    }

    public void Setup(
        Texture2D texture,
        Color colour,
        string fallback,
        bool completedState,
        bool shouldPulse)
    {
        bool changed =
            !configured ||
            markerColour != colour ||
            isCompleted != completedState ||
            pulsing != shouldPulse ||
            (icon && icon.texture != texture);

        if (changed)
            appearance = 0f;

        if (completedState && !isCompleted)
            completionProgress = 0f;

        configured = true;

        markerColour = colour;
        pulsing = shouldPulse;
        isCompleted = completedState;

        if (border)
            border.color = colour;

        if (background)
        {
            background.color =
                new Color32(22, 33, 48, 240);
        }

        if (icon)
        {
            icon.texture = texture;
            icon.color = Color.white;

            icon.gameObject.SetActive(
                texture != null
            );
        }

        if (fallbackText)
        {
            fallbackText.text = fallback;
            fallbackText.color = colour;

            fallbackText.gameObject.SetActive(
                texture == null
            );
        }

        if (completed)
        {
            completed.gameObject.SetActive(
                completedState
            );
        }

        if (pulse)
        {
            pulse.gameObject.SetActive(
                shouldPulse
            );
        }
    }

    private void Update()
    {
        if (!configured)
            return;

        float dt = Time.unscaledDeltaTime;

        appearance = Mathf.MoveTowards(
            appearance,
            1f,
            dt / Mathf.Max(.01f, appearanceDuration)
        );

        float scale = Mathf.LerpUnclamped(
            .15f,
            1f,
            EaseOutBack(appearance)
        );

        transform.localScale =
            Vector3.one * scale;

        float time =
            Time.unscaledTime + timeOffset;

        if (icon)
        {
            float breathing = pulsing
                ? 1f + Mathf.Sin(
                    time * breathingSpeed
                ) * breathingAmount
                : 1f;

            icon.rectTransform.localScale =
                Vector3.one * breathing;
        }

        if (pulsing && pulse)
        {
            float progress = Mathf.Repeat(
                time / Mathf.Max(.1f, pulseDuration),
                1f
            );

            float eased =
                Mathf.SmoothStep(0f, 1f, progress);

            float pulseScale =
                Mathf.Lerp(.8f, 1.65f, eased);

            pulse.rectTransform.localScale =
                Vector3.one * pulseScale;

            Color colour = markerColour;

            colour.a =
                Mathf.Sin(progress * Mathf.PI) * .26f;

            pulse.color = colour;
        }

        if (isCompleted && completed)
        {
            completionProgress = Mathf.MoveTowards(
                completionProgress,
                1f,
                dt * 3f
            );

            completed.rectTransform.localScale =
                Vector3.one *
                EaseOutBack(completionProgress);
        }
    }

    private float EaseOutBack(float t)
    {
        const float strength = 1.4f;

        float x = t - 1f;

        return 1f +
            (strength + 1f) * x * x * x +
            strength * x * x;
    }

    public void SetPosition(Vector2 position)
    {
        if (!rect)
            rect = GetComponent<RectTransform>();

        rect.anchoredPosition = position;
    }

    public void SetVisible(bool visible)
    {
        if (gameObject.activeSelf != visible)
            gameObject.SetActive(visible);
    }
}