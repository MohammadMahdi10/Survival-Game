using UnityEngine;

/// Makes a menu page fade in and rise a few pixels each time it is shown.
/// MenuTabs adds this to every page, so the pages themselves need no setup.
[RequireComponent(typeof(RectTransform))]
public class MenuPageFx : MonoBehaviour
{
    private const float Duration = 0.24f;
    private const float RiseDistance = 22f;

    private RectTransform rect;
    private CanvasGroup group;
    private Vector2 basePosition;
    private bool captured;
    private float time;
    private bool playing;

    /// Remembers the page's normal position and adds a CanvasGroup the first time it is needed.
    private void Capture()
    {
        if (captured) return;
        rect = (RectTransform)transform;
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        basePosition = rect.anchoredPosition;
        captured = true;
    }

    /// Starts the fade and rise from the hidden state each time the page is shown.
    private void OnEnable()
    {
        Capture();
        time = 0f;
        playing = true;
        Apply(0f);
    }

    /// Resets the page to its normal look so it is ready for next time.
    private void OnDisable()
    {
        if (!captured) return;
        playing = false;
        Apply(1f); // leave the page in its normal state for next time
    }

    /// Sets the page to a point in the animation (0 = hidden and low, 1 = shown and in place).
    private void Apply(float k)
    {
        group.alpha = k;
        rect.anchoredPosition = basePosition + new Vector2(0f, -RiseDistance * (1f - k));
    }

    /// Plays the fade and rise over its duration, then stops.
    private void Update()
    {
        if (!playing) return;
        time += Time.unscaledDeltaTime;
        float t = time / Duration;
        Apply(Ease.OutCubic(t));
        if (t >= 1f)
        {
            playing = false;
            Apply(1f);
        }
    }
}
