using System.Collections;
using TMPro;
using UnityEngine;

/// Shows short on-screen messages (e.g. what was picked up) that fade out.
/// Uses a static instance so any script can report feedback with one call,
/// without every system needing its own reference to the UI.
/// Show() displays a message instantly; ShowTypewriter() reveals it letter by letter.
public class PromptUI : MonoBehaviour
{
    public static PromptUI Instance { get; private set; }

    [SerializeField] private TMP_Text text;
    [SerializeField] private float showTime = 2f;
    [SerializeField] private float fadeTime = 0.5f;

    [Header("Typewriter")]
    [Tooltip("Seconds between each revealed character (0.03 - 0.05 feels right).")]
    [SerializeField] private float typewriterCharDelay = 0.04f;
    [Tooltip("How long the finished message stays before it fades.")]
    [SerializeField] private float typewriterHoldTime = 2.5f;

    private const int ShowAllCharacters = 99999;

    private float timer;
    private Coroutine typing;
    private string typingMessage;
    private bool typewriterActive;

    private void Awake()
    {
        Instance = this;
        text.alpha = 0f;
    }

    /// Displays a message, replacing any message already showing,
    /// so quick repeated pickups don't stack messages on screen.
    public static void Show(string message)
    {
        // Feedback is optional: if the UI is missing, gameplay should carry on.
        if (Instance == null) return;

        Instance.StopTypewriter();   // a normal message cancels any typewriter message
        Instance.text.maxVisibleCharacters = ShowAllCharacters;
        Instance.text.text = message;
        Instance.timer = Instance.showTime + Instance.fadeTime;
        Instance.text.alpha = 1f;
    }

    /// Types the message out one character at a time, holds it, then fades it.
    /// Calling it again with a different message restarts cleanly (only one
    /// typewriter coroutine ever runs). Calling it again with the SAME message
    /// while it is still being typed does nothing, so spamming the key can't glitch it.
    /// Pass charDelay to override the Inspector value.
    public static void ShowTypewriter(string message, float charDelay = -1f)
    {
        if (Instance == null)
        {
            Debug.LogWarning("PromptUI: no active PromptUI in the scene, so the message was not shown.");
            return;
        }
        Instance.BeginTypewriter(message, charDelay);
    }

    /// Clears a typewriter message straight away (e.g. the player walked away).
    /// Does nothing if a normal Show() message has replaced it, so pickup
    /// messages are never wiped by mistake.
    public static void HideTypewriter()
    {
        if (Instance == null) return;
        Instance.EndTypewriterMessage();
    }

    private void BeginTypewriter(string message, float charDelay)
    {
        if (typing != null && typingMessage == message) return;

        StopTypewriter();   // never run two typewriter coroutines at once
        typingMessage = message;
        typewriterActive = true;
        typing = StartCoroutine(TypewriterRoutine(message, charDelay >= 0f ? charDelay : typewriterCharDelay));
    }

    private IEnumerator TypewriterRoutine(string message, float charDelay)
    {
        timer = 0f;                       // stops Update() fading while we type
        text.text = message;
        text.maxVisibleCharacters = 0;
        text.alpha = 1f;
        text.ForceMeshUpdate();
        int total = text.textInfo.characterCount;   // ignores rich-text tags

        for (int i = 1; i <= total; i++)
        {
            text.maxVisibleCharacters = i;
            // Realtime so it still types while the game is paused.
            yield return new WaitForSecondsRealtime(charDelay);
        }

        text.maxVisibleCharacters = ShowAllCharacters;
        typing = null;
        typingMessage = null;
        timer = typewriterHoldTime + fadeTime;   // hand over to the normal fade-out
    }

    private void StopTypewriter()
    {
        if (typing != null) StopCoroutine(typing);
        typing = null;
        typingMessage = null;
        typewriterActive = false;
    }

    private void EndTypewriterMessage()
    {
        if (!typewriterActive) return;

        StopTypewriter();
        timer = 0f;
        text.alpha = 0f;
        text.text = "";
        text.maxVisibleCharacters = ShowAllCharacters;
    }

    /// Fades the message out over the last part of its display time.
    /// Uses unscaled time so messages still fade while the game is paused.
    private void Update()
    {
        if (timer <= 0f) return;

        timer -= Time.unscaledDeltaTime;
        text.alpha = Mathf.Clamp01(timer / fadeTime);
    }
}