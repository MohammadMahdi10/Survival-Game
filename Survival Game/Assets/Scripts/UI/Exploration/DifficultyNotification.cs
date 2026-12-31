using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class DifficultyNotification : MonoBehaviour
{
    [Header("References")]
    public WorldDifficultyManager difficultyManager;

    [Header("Notification UI")]
    public RectTransform panel;
    public CanvasGroup canvasGroup;

    public TMP_Text titleText;
    public TMP_Text difficultyText;
    public TMP_Text biomeText;

    public Image leftLine;
    public Image rightLine;
    public Image emblem;

    [Header("Animation")]
    public float entranceDuration = 0.65f;
    public float displayDuration = 3.5f;
    public float exitDuration = 0.75f;

    [Header("Colours")]
    public Color gold =
        new Color(1f, .81f, .4f);

    public Color iceColour =
        new Color(.55f, .9f, 1f);

    public Color plainsColour =
        new Color(.5f, .75f, 1f);

    public Color swampColour =
        new Color(.55f, .9f, .35f);

    public Color desertColour =
        new Color(1f, .65f, .25f);

    private Vector2 restingPosition;

    private readonly Queue<(BiomeType biome, float difficulty)>
        notifications =
        new Queue<(BiomeType, float)>();

    private Coroutine routine;

    private void Awake()
    {
        if (!panel || !canvasGroup ||
            !titleText || !difficultyText || !biomeText)
        {
            Debug.LogError(
                "Difficulty notification needs its UI references.",
                this
            );

            enabled = false;
            return;
        }

        restingPosition = panel.anchoredPosition;

        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
    }

    private void OnEnable()
    {
        if (!difficultyManager)
        {
            difficultyManager =
                FindFirstObjectByType<WorldDifficultyManager>();
        }

        if (difficultyManager)
        {
            difficultyManager.OnDifficultyIncreased +=
                ShowNotification;
        }
    }

    private void OnDisable()
    {
        if (difficultyManager)
        {
            difficultyManager.OnDifficultyIncreased -=
                ShowNotification;
        }

        StopAllCoroutines();

        notifications.Clear();
        routine = null;

        if (canvasGroup)
            canvasGroup.alpha = 0f;
    }

    public void ShowNotification(
        BiomeType biome,
        float difficulty)
    {
        notifications.Enqueue((biome, difficulty));

        if (routine == null)
            routine = StartCoroutine(PlayQueue());
    }

    private IEnumerator PlayQueue()
    {
        while (notifications.Count > 0)
        {
            var entry = notifications.Dequeue();

            yield return AnimateNotification(
                entry.biome,
                entry.difficulty
            );
        }

        routine = null;
    }

    private IEnumerator AnimateNotification(
        BiomeType biome,
        float difficulty)
    {
        Color elementColour = GetBiomeColour(biome);

        titleText.text = "WORLD DIFFICULTY INCREASED";
        titleText.color = gold;

        biomeText.text =
            biome.ToString().ToUpper() + " REGION REVEALED";

        biomeText.color = elementColour;

        difficultyText.color = Color.white;

        if (emblem)
            emblem.color = gold;

        float previousDifficulty = difficulty -
            (difficultyManager
                ? difficultyManager.difficultyIncreasePerBoss
                : .5f);

        float timer = 0f;

        while (timer < entranceDuration)
        {
            timer += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                timer / Mathf.Max(.01f, entranceDuration)
            );

            float smooth = Mathf.SmoothStep(0f, 1f, t);

            canvasGroup.alpha = smooth;

            panel.anchoredPosition = Vector2.Lerp(
                restingPosition + Vector2.up * 65f,
                restingPosition,
                smooth
            );

            float scale = Mathf.Lerp(.78f, 1f, smooth);

            panel.localScale = Vector3.one * scale;

            SetLines(smooth);

            float displayedDifficulty = Mathf.Lerp(
                previousDifficulty,
                difficulty,
                smooth
            );

            difficultyText.text =
                "×" + displayedDifficulty.ToString("0.0");

            if (emblem)
            {
                emblem.rectTransform.localRotation =
                    Quaternion.Euler(
                        0f,
                        0f,
                        Mathf.Lerp(-90f, 0f, smooth)
                    );
            }

            yield return null;
        }

        canvasGroup.alpha = 1f;
        panel.localScale = Vector3.one;
        panel.anchoredPosition = restingPosition;

        difficultyText.text =
            "×" + difficulty.ToString("0.0");

        SetLines(1f);

        yield return new WaitForSecondsRealtime(
            displayDuration
        );

        timer = 0f;

        while (timer < exitDuration)
        {
            timer += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                timer / Mathf.Max(.01f, exitDuration)
            );

            float smooth = Mathf.SmoothStep(0f, 1f, t);

            canvasGroup.alpha = 1f - smooth;

            panel.anchoredPosition =
                restingPosition + Vector2.up * 30f * smooth;

            SetLines(1f - smooth);

            yield return null;
        }

        canvasGroup.alpha = 0f;
        panel.anchoredPosition = restingPosition;
    }

    private void SetLines(float progress)
    {
        if (leftLine)
        {
            leftLine.rectTransform.localScale =
                new Vector3(progress, 1f, 1f);
        }

        if (rightLine)
        {
            rightLine.rectTransform.localScale =
                new Vector3(progress, 1f, 1f);
        }
    }

    private Color GetBiomeColour(BiomeType biome)
    {
        switch (biome)
        {
            case BiomeType.Ice:
                return iceColour;

            case BiomeType.Desert:
                return desertColour;

            case BiomeType.Plains:
                return plainsColour;

            case BiomeType.Swamp:
                return swampColour;

            default:
                return gold;
        }
    }

    [ContextMenu("Test Difficulty Notification")]
    private void TestNotification()
    {
        if (Application.isPlaying)
            ShowNotification(BiomeType.Plains, 1.5f);
    }
}