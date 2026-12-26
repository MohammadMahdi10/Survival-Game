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

    private RectTransform rect;
    private bool pulsing;

    private void Awake()
    {
        rect = GetComponent<RectTransform>();
    }

    public void Setup(
        Texture2D texture,
        Color colour,
        string fallback,
        bool isCompleted,
        bool shouldPulse)
    {
        if (border)
            border.color = colour;

        if (background)
            background.color = new Color32(25, 35, 48, 255);

        if (icon)
        {
            icon.texture = texture;
            icon.gameObject.SetActive(texture != null);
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
            completed.gameObject.SetActive(isCompleted);

        pulsing = shouldPulse;

        if (pulse)
        {
            pulse.gameObject.SetActive(pulsing);
            pulse.color = colour;
        }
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

    private void Update()
    {
        if (!pulsing || !pulse)
            return;

        float progress = Mathf.Repeat(
            Time.unscaledTime * .75f,
            1f
        );

        float scale = Mathf.Lerp(
            .85f,
            1.5f,
            progress
        );

        pulse.rectTransform.localScale =
            Vector3.one * scale;

        Color colour = pulse.color;

        colour.a = Mathf.Lerp(
            .35f,
            0f,
            progress
        );

        pulse.color = colour;
    }
}