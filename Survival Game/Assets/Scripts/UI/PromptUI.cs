using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// Displays stacked notifications and animated typewriter messages.
/// Supports pickups, building feedback and interactive dialogue.
public class PromptUI : MonoBehaviour
{
    public static PromptUI Instance { get; private set; }

    [Header("General Settings")]
    [SerializeField] private TMP_Text text;
    [SerializeField] private float showTime = 2f;
    [SerializeField] private float fadeTime = 0.5f;

    [Header("Typewriter")]
    [Tooltip("Seconds between each revealed character.")]
    [SerializeField] private float typewriterCharDelay = 0.04f;

    [Tooltip("How long the completed message remains visible.")]
    [SerializeField] private float typewriterHoldTime = 2.5f;

    private const int MaxToasts = 4;
    private const float BaseY = 160f;
    private const float Height = 42f;
    private const float Spacing = 48f;
    private const int ShowAllCharacters = 99999;

    private Coroutine typing;
    private string typingMessage;
    private bool typewriterActive;
    private float typewriterTimer;

    private Toast typewriterToast;

    private class Toast
    {
        public string message;
        public RectTransform rect;
        public CanvasGroup group;
        public TMP_Text label;
        public float timer;
    }

    private readonly List<Toast> toasts = new();

    private RectTransform root;

    /// Registers the shared prompt system.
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

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnDisable()
    {
        EndTypewriterMessage();

        for (int i = toasts.Count - 1; i >= 0; i--)
            Remove(i);
    }

    /// Displays ordinary notifications.
    /// Multiple lines are displayed as individual notifications.
    public static void Show(string message)
    {
        if (Instance == null ||
            !Instance.isActiveAndEnabled ||
            string.IsNullOrWhiteSpace(message))
            return;

        foreach (string line in message.Split('\n'))
        {
            if (!string.IsNullOrWhiteSpace(line))
                Instance.Add(line.Trim());
        }
    }

    /// Displays an animated typewriter message.
    public static void ShowTypewriter(
        string message,
        float charDelay = -1f)
    {
        if (Instance == null ||
            !Instance.isActiveAndEnabled ||
            string.IsNullOrWhiteSpace(message))
            return;

        Instance.BeginTypewriter(message, charDelay);
    }

    /// Immediately removes the active typewriter message.
    /// Ordinary notifications remain unaffected.
    public static void HideTypewriter()
    {
        if (Instance == null) return;

        Instance.EndTypewriterMessage();
    }

    /// Adds a notification or refreshes an existing one.
    private void Add(string message)
    {
        float life = showTime + fadeTime;

        foreach (var existing in toasts)
        {
            if (existing.message != message)
                continue;

            existing.timer = life;
            existing.group.alpha = 1f;

            return;
        }

        if (toasts.Count >= MaxToasts)
            Remove(0);

        Toast toast = Build(message);

        toast.timer = life;

        toasts.Add(toast);

        UpdatePositions();
    }

    /// Removes an expired notification.
    private void Remove(int index)
    {
        if (index < 0 || index >= toasts.Count)
            return;

        if (toasts[index].rect != null)
        {
            toasts[index].rect.gameObject.SetActive(false);
            Destroy(toasts[index].rect.gameObject);
        }

        toasts.RemoveAt(index);
    }

    /// Creates a themed notification panel.
    private Toast Build(string message)
    {
        var rect = UITheme.MakeImage(
            root,
            "Toast",
            null,
            UITheme.PanelFill
        ).rectTransform;

        var group = rect.gameObject.AddComponent<CanvasGroup>();

        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 1f;

        UITheme.AddBorder(
            rect,
            UITheme.SlotBorderWidth,
            UITheme.PanelBorder
        );

        var label = UITheme.MakeText(
            rect,
            "Label",
            24f,
            UITheme.TextPrimary,
            TextAlignmentOptions.Center
        );

        label.text = message;
        label.richText = true;
        label.raycastTarget = false;

        UITheme.Stretch(label.rectTransform);

        float width =
            label.GetPreferredValues(message).x + 32f;

        float height = Mathf.Max(
            Height,
            label.GetPreferredValues(message).y + 12f
        );

        UITheme.Anchor(
            rect,
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0f, BaseY),
            new Vector2(width, height)
        );

        return new Toast
        {
            message = message,
            rect = rect,
            group = group,
            label = label
        };
    }

    /// Starts a new typewriter message.
    private void BeginTypewriter(
        string message,
        float charDelay)
    {
        if (typing != null && typingMessage == message)
            return;

        EndTypewriterMessage();

        typingMessage = message;
        typewriterActive = true;
        typewriterTimer = 0f;

        typewriterToast = Build(message);

        typewriterToast.rect.gameObject.name =
            "TypewriterToast";

        typewriterToast.label.maxVisibleCharacters = 0;

        UpdatePositions();

        float delay = charDelay >= 0f
            ? charDelay
            : typewriterCharDelay;

        typing = StartCoroutine(
            TypewriterRoutine(delay)
        );
    }

    /// Reveals characters individually using unscaled time.
    private IEnumerator TypewriterRoutine(float charDelay)
    {
        TMP_Text label = typewriterToast.label;

        label.maxVisibleCharacters = 0;
        label.ForceMeshUpdate();

        int total = label.textInfo.characterCount;

        // Ensure the coroutine reference is assigned before completion.
        yield return null;

        for (int i = 1; i <= total; i++)
        {
            if (label == null)
                yield break;

            label.maxVisibleCharacters = i;

            if (charDelay > 0f && i < total)
            {
                yield return new WaitForSecondsRealtime(
                    charDelay
                );
            }
        }

        label.maxVisibleCharacters = ShowAllCharacters;

        typing = null;
        typingMessage = null;

        typewriterTimer =
            typewriterHoldTime + fadeTime;
    }

    /// Stops the current typing animation.
    private void StopTypewriter()
    {
        if (typing != null)
            StopCoroutine(typing);

        typing = null;
        typingMessage = null;
        typewriterActive = false;
        typewriterTimer = 0f;
    }

    /// Removes the typewriter panel.
    private void EndTypewriterMessage()
    {
        StopTypewriter();

        if (typewriterToast != null)
        {
            if (typewriterToast.rect != null)
            {
                typewriterToast.rect.gameObject.SetActive(false);

                Destroy(
                    typewriterToast.rect.gameObject
                );
            }

            typewriterToast = null;
        }
    }

    /// Positions notifications above the hotbar.
    /// Typewriter dialogue appears above ordinary notifications.
    private void UpdatePositions()
    {
        float currentY = BaseY;

        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            Toast toast = toasts[i];

            if (toast.rect == null)
                continue;

            toast.rect.anchoredPosition =
                new Vector2(0f, currentY);

            currentY += Mathf.Max(
                Spacing,
                toast.rect.sizeDelta.y + 6f
            );
        }

        if (typewriterToast != null &&
            typewriterToast.rect != null)
        {
            typewriterToast.rect.anchoredPosition =
                new Vector2(0f, currentY);
        }
    }

    /// Returns the appropriate fade opacity.
    private float GetFadeAlpha(float remaining)
    {
        if (fadeTime <= 0f)
            return remaining > 0f ? 1f : 0f;

        return Mathf.Clamp01(
            remaining / fadeTime
        );
    }

    /// Handles notification lifetime, fading and positioning.
    private void Update()
    {
        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            Toast toast = toasts[i];

            toast.timer -= Time.unscaledDeltaTime;

            if (toast.timer <= 0f)
            {
                Remove(i);
                continue;
            }

            toast.group.alpha =
                GetFadeAlpha(toast.timer);
        }

        if (typewriterActive &&
            typewriterToast != null &&
            typing == null)
        {
            typewriterTimer -= Time.unscaledDeltaTime;

            if (typewriterTimer <= 0f)
            {
                EndTypewriterMessage();
            }
            else
            {
                typewriterToast.group.alpha =
                    GetFadeAlpha(typewriterTimer);
            }
        }

        UpdatePositions();
    }
}