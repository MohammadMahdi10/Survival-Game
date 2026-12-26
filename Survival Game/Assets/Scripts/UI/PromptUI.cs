using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// Shows short on-screen messages (e.g. what was picked up) as small toasts that
/// slide in, stack above each other and fade out.
/// Uses a static instance so any script can report feedback with one call,
/// without every system needing its own reference to the UI.
public class PromptUI : MonoBehaviour
{
    public static PromptUI Instance { get; private set; }

    [SerializeField] private TMP_Text text;        // the old single text; hidden, kept so the scene still loads
    [SerializeField] private float showTime = 2f;
    [SerializeField] private float fadeTime = 0.5f;

    private const int MaxToasts = 4;
    private const float BaseY = 115f;      // above the hotbar
    private const float Spacing = 56f;
    private const float Height = 46f;

    /// One message on screen: its object, timers and the springs that move it.
    private class Toast
    {
        public string message;
        public RectTransform rect;
        public CanvasGroup group;
        public TMP_Text label;
        public float timer;
        public float age;
        public Spring y;
        public Spring punch;
        public bool leaving;
    }

    private readonly List<Toast> toasts = new();   // oldest first
    private RectTransform root;

    /// Registers this as the shared instance and hides the old single text from the scene.
    private void Awake()
    {
        Instance = this;
        if (text != null)
        {
            text.alpha = 0f;
            text.enabled = false;
        }
        root = (RectTransform)transform;
    }

    /// Clears the shared instance if it is this one.
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// Displays a message. Several lines become several toasts, and repeating
    /// a message that is already showing just refreshes it.
    public static void Show(string message)
    {
        // Feedback is optional: if the UI is missing, gameplay should carry on.
        if (Instance == null || string.IsNullOrEmpty(message)) return;
        foreach (string line in message.Split('\n'))
            if (!string.IsNullOrWhiteSpace(line)) Instance.Add(line.Trim());
    }

    /// Adds a toast. A message already showing is refreshed instead, and the oldest toast leaves if there are too many.
    private void Add(string message)
    {
        float life = showTime + fadeTime;

        foreach (var existing in toasts)
        {
            if (existing.message != message || existing.leaving) continue;
            existing.timer = life;
            existing.punch.Kick(5f);
            return;
        }

        var toast = Build(message);
        toast.timer = life;
        toasts.Add(toast);

        // Too many on screen: the oldest leaves early.
        int alive = 0;
        foreach (var t in toasts) if (!t.leaving) alive++;
        for (int i = 0; i < toasts.Count && alive > MaxToasts; i++)
        {
            if (toasts[i].leaving) continue;
            toasts[i].timer = Mathf.Min(toasts[i].timer, fadeTime);
            alive--;
        }
    }

    /// Creates a toast's pill (background, border, dot and text), sized to fit its message.
    private Toast Build(string message)
    {
        var go = new GameObject("Toast", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        go.transform.SetParent(root, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);

        var background = go.GetComponent<Image>();
        background.sprite = UITheme.Rounded(22);
        background.type = Image.Type.Sliced;
        background.color = new Color(0.05f, 0.085f, 0.10f, 0.92f);
        background.raycastTarget = false;

        var border = UITheme.MakeImage(rect, "Border", UITheme.RoundedOutline(22, 2), UITheme.PanelBorder);
        UITheme.Stretch(border.rectTransform);

        var dot = UITheme.MakeImage(rect, "Dot", UITheme.Circle(), UITheme.Accent);
        UITheme.Anchor(dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                       new Vector2(20f, 0f), new Vector2(10f, 10f));

        var label = UITheme.MakeText(rect, "Label", 24f, UITheme.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
        label.text = message;
        UITheme.Stretch(label.rectTransform);

        // Size the pill to the text, so short messages stay small.
        float width = label.GetPreferredValues(message).x + 62f;
        rect.sizeDelta = new Vector2(Mathf.Max(120f, width), Height);
        label.rectTransform.offsetMin = new Vector2(34f, 0f);
        label.rectTransform.offsetMax = new Vector2(-18f, 0f);

        var toast = new Toast
        {
            message = message,
            rect = rect,
            group = go.GetComponent<CanvasGroup>(),
            label = label,
            y = new Spring(BaseY - 30f),   // starts a little low and rises into place
            punch = new Spring(0f)
        };
        toast.group.alpha = 0f;
        toast.group.blocksRaycasts = false;
        return toast;
    }

    /// Slides toasts up as newer ones arrive and fades them out at the end of their time.
    /// Uses unscaled time so messages still animate while the game is paused.
    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        // The newest toast sits lowest; older ones are pushed up.
        int slot = 0;
        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            var t = toasts[i];
            t.age += dt;
            t.timer -= dt;
            if (t.timer <= fadeTime) t.leaving = true;

            float target = BaseY + slot * Spacing;
            t.y.Step(target, dt, 12f, 0.75f);
            t.punch.Step(0f, dt, 16f, 0.5f);

            float fadeIn = Mathf.Clamp01(t.age / 0.15f);
            float fadeOut = Mathf.Clamp01(t.timer / fadeTime);
            t.group.alpha = Mathf.Min(fadeIn, fadeOut);

            // Leaving toasts drift up a little as they fade.
            float drift = (1f - fadeOut) * 14f;
            t.rect.anchoredPosition = new Vector2(0f, t.y.value + drift);
            t.rect.localScale = Vector3.one * (1f + t.punch.value * 0.02f);

            if (!t.leaving) slot++;
        }

        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            if (toasts[i].timer > 0f) continue;
            Destroy(toasts[i].rect.gameObject);
            toasts.RemoveAt(i);
        }
    }
}
