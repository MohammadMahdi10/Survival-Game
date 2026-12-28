using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// Shows short on-screen messages (e.g. what was picked up) above the hotbar. The
/// newest is at the bottom, older ones move up, and each fades out after a moment.
/// Uses a static instance so any script can report feedback with one call,
/// without every system needing its own reference to the UI.
public class PromptUI : MonoBehaviour
{
    public static PromptUI Instance { get; private set; }

    [SerializeField] private TMP_Text text;        // the old single text; hidden, kept so the scene still loads
    [SerializeField] private float showTime = 2f;
    [SerializeField] private float fadeTime = 0.5f;

    private const int MaxToasts = 4;
    private const float BaseY = 160f;      // clear of the hotbar and the held-item name
    private const float Height = 42f;
    private const float Spacing = 48f;

    /// One message on screen and how long it has left.
    private class Toast
    {
        public string message;
        public RectTransform rect;
        public CanvasGroup group;
        public float timer;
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

    /// Adds a toast. A message already showing just gets its time back, and the oldest
    /// is removed if there are too many.
    private void Add(string message)
    {
        float life = showTime + fadeTime;

        foreach (var existing in toasts)
        {
            if (existing.message != message) continue;
            existing.timer = life;
            return;
        }

        if (toasts.Count >= MaxToasts) Remove(0);

        var toast = Build(message);
        toast.timer = life;
        toasts.Add(toast);
    }

    /// Deletes one toast.
    private void Remove(int index)
    {
        Destroy(toasts[index].rect.gameObject);
        toasts.RemoveAt(index);
    }

    /// Creates a toast: text on a flat strip, sized to fit its message.
    private Toast Build(string message)
    {
        var rect = UITheme.MakeImage(root, "Toast", null, UITheme.PanelFill).rectTransform;
        var group = rect.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;

        UITheme.AddBorder(rect, UITheme.SlotBorderWidth, UITheme.PanelBorder);
        var label = UITheme.MakeText(rect, "Label", 24f, UITheme.TextPrimary, TextAlignmentOptions.Center);
        label.text = message;
        UITheme.Stretch(label.rectTransform);

        UITheme.Anchor(rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, BaseY),
                       new Vector2(label.GetPreferredValues(message).x + 32f, Height));

        return new Toast { message = message, rect = rect, group = group };
    }

    /// Stacks the toasts and fades each one out at the end of its time.
    /// Uses unscaled time so messages still disappear while the game is paused.
    private void Update()
    {
        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            toasts[i].timer -= Time.unscaledDeltaTime;
            if (toasts[i].timer <= 0f) Remove(i);
        }

        for (int i = 0; i < toasts.Count; i++)
        {
            int fromBottom = toasts.Count - 1 - i;
            toasts[i].rect.anchoredPosition = new Vector2(0f, BaseY + fromBottom * Spacing);
            toasts[i].group.alpha = Mathf.Clamp01(toasts[i].timer / fadeTime);
        }
    }
}
