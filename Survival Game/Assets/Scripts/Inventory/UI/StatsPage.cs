using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The Stats page of the E menu. Display only: it reads PlayerStats (owned by
/// the stats system) and never changes it. Health, stamina and hunger are drawn
/// as bars that glide to their new value, with the exact numbers beside them.
/// The old text lines assigned in the scene are hidden, since the bars replace them.
public class StatsPage : MonoBehaviour
{
    [SerializeField] private PlayerStats stats;
    [SerializeField] private TMP_Text healthText;
    [SerializeField] private TMP_Text staminaText;
    [SerializeField] private TMP_Text hungerText;
    [SerializeField] private float refreshInterval = 0.25f;

    /// One bar on the page: its fill, number text, colour and the ratio currently drawn.
    private sealed class Row
    {
        public RectTransform fill;
        public Image fillImage;
        public TMP_Text value;
        public Color colour;
        public float shown = -1f;   // the ratio currently drawn
    }

    private Row health, stamina, hunger;
    private RectTransform card;
    private float nextTextRefresh;
    private float openTime;

    /// Hides the old text lines from the scene and builds the bars in code.
    private void Awake()
    {
        if (healthText != null) healthText.gameObject.SetActive(false);
        if (staminaText != null) staminaText.gameObject.SetActive(false);
        if (hungerText != null) hungerText.gameObject.SetActive(false);
        Build();
    }

    /// Resets the bars to empty so they grow to their value each time the page opens.
    private void OnEnable()
    {
        openTime = 0f;
        // Bars grow from empty each time the page opens.
        foreach (var row in new[] { health, stamina, hunger })
            if (row != null) row.shown = 0f;
        nextTextRefresh = 0f;
    }

    /// Creates the glass card with a Health, Stamina and Hunger row.
    private void Build()
    {
        const float width = 660f, rowHeight = 92f, padTop = 70f, padBottom = 30f, padSide = 40f;
        float height = padTop + padBottom + rowHeight * 3f;

        card = UITheme.MakeCard(transform, "StatsCard", width, height, "Survival");
        UITheme.Anchor(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, card.sizeDelta);
        card.SetAsFirstSibling();

        health = MakeRow(card, "Health", UITheme.HealthColour, 0, width, rowHeight, padTop, padSide);
        stamina = MakeRow(card, "Stamina", UITheme.StaminaColour, 1, width, rowHeight, padTop, padSide);
        hunger = MakeRow(card, "Hunger", UITheme.HungerColour, 2, width, rowHeight, padTop, padSide);
    }

    /// Creates one row: a coloured dot, the name, the "current / max" number and the bar.
    private Row MakeRow(RectTransform parent, string label, Color colour, int index,
                        float width, float rowHeight, float padTop, float padSide)
    {
        float top = -(padTop + index * rowHeight);
        float inner = width - padSide * 2f;
        var row = new Row { colour = colour };

        var dot = UITheme.MakeImage(parent, label + "Dot", UITheme.Circle(), colour);
        UITheme.Anchor(dot.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                       new Vector2(padSide, top - 14f), new Vector2(16f, 16f));

        var name = UITheme.MakeText(parent, label + "Label", 26f, UITheme.TextPrimary,
                                    TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        name.text = label;
        UITheme.Anchor(name.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                       new Vector2(padSide + 28f, top - 14f), new Vector2(300f, 34f));

        row.value = UITheme.MakeText(parent, label + "Value", 26f, UITheme.TextMuted,
                                     TextAlignmentOptions.MidlineRight, FontStyles.Normal);
        UITheme.Anchor(row.value.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 0.5f),
                       new Vector2(padSide + inner, top - 14f), new Vector2(240f, 34f));

        var track = UITheme.MakeImage(parent, label + "Track", UITheme.Rounded(11), new Color(0f, 0f, 0f, 0.38f));
        UITheme.Anchor(track.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                       new Vector2(padSide, top - 38f), new Vector2(inner, 24f));

        row.fillImage = UITheme.MakeImage(track.transform, label + "Fill", UITheme.Rounded(11), colour);
        row.fill = row.fillImage.rectTransform;
        row.fill.anchorMin = Vector2.zero;
        row.fill.anchorMax = new Vector2(0f, 1f);
        row.fill.offsetMin = new Vector2(2f, 2f);
        row.fill.offsetMax = new Vector2(-2f, -2f);
        row.fill.pivot = new Vector2(0f, 0.5f);

        // A thin highlight along the top of the fill gives the bar some shine.
        var shine = UITheme.MakeImage(row.fill, "Shine", UITheme.Rounded(5), new Color(1f, 1f, 1f, 0.22f));
        shine.rectTransform.anchorMin = new Vector2(0f, 0.55f);
        shine.rectTransform.anchorMax = new Vector2(1f, 0.9f);
        shine.rectTransform.offsetMin = new Vector2(6f, 0f);
        shine.rectTransform.offsetMax = new Vector2(-6f, 0f);
        return row;
    }

    /// Animates the bars every frame and refreshes the numbers a few times a second.
    private void Update()
    {
        if (stats == null) return;

        float dt = Time.unscaledDeltaTime;
        openTime += dt;

        UpdateRow(health, stats.currentHealth, stats.maxHealth, dt, true);
        UpdateRow(stamina, stats.currentStamina, stats.maxStamina, dt, false);
        UpdateRow(hunger, stats.currentHunger, stats.maxHunger, dt, false);

        // The numbers update a few times a second, which avoids creating text every frame.
        if (Time.unscaledTime >= nextTextRefresh)
        {
            nextTextRefresh = Time.unscaledTime + refreshInterval;
            health.value.text = Line(stats.currentHealth, stats.maxHealth);
            stamina.value.text = Line(stats.currentStamina, stats.maxStamina);
            hunger.value.text = Line(stats.currentHunger, stats.maxHunger);
        }
    }

    /// Glides a bar towards its real value. Health also pulses when it is low.
    private void UpdateRow(Row row, float current, float max, float dt, bool pulseWhenLow)
    {
        float target = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (row.shown < 0f) row.shown = target;

        // Exponential smoothing: fast when far away, gentle as it arrives.
        row.shown = Mathf.Lerp(row.shown, target, 1f - Mathf.Exp(-9f * dt));
        row.fill.anchorMax = new Vector2(Mathf.Max(row.shown, 0.001f), 1f);

        Color c = row.colour;
        if (pulseWhenLow && target < 0.25f)
            c = Color.Lerp(row.colour, Color.white, 0.25f + 0.25f * Mathf.Sin(openTime * 7f));
        row.fillImage.color = c;
    }

    /// Formats a stat as "current / max", rounded up to whole numbers.
    private static string Line(float current, float max)
        => Mathf.CeilToInt(current) + " / " + Mathf.CeilToInt(max);
}
