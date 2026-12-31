using TMPro;
using UnityEngine;

/// The Stats page of the E menu. Display only: it reads PlayerStats (owned by
/// the stats system) and never changes it. Each stat is one line: its name, a
/// bar in the same colour as the HUD, and the exact number.
/// The old text lines assigned in the scene are hidden, since the bars replace them.
public class StatsPage : MonoBehaviour
{
    [SerializeField] private PlayerStats stats;
    [SerializeField] private TMP_Text healthText;
    [SerializeField] private TMP_Text staminaText;
    [SerializeField] private TMP_Text hungerText;
    [SerializeField] private float refreshInterval = 0.25f;

    private const float LabelWidth = 120f;
    private const float BarWidth = 320f;
    private const float ValueWidth = 150f;
    private const float RowHeight = 50f;

    /// One stat on the page: the coloured part of its bar and its number.
    private sealed class Row
    {
        public RectTransform fill;
        public TMP_Text value;
    }

    private Row health, stamina, hunger;
    private float nextTextRefresh;

    /// Hides the old text lines from the scene and builds the rows in code.
    private void Awake()
    {
        if (healthText != null) healthText.gameObject.SetActive(false);
        if (staminaText != null) staminaText.gameObject.SetActive(false);
        if (hungerText != null) hungerText.gameObject.SetActive(false);

        const float width = LabelWidth + BarWidth + ValueWidth;
        var panel = UITheme.MakePanel(transform, "StatsCard", width + UITheme.Padding * 2f,
                                      RowHeight * 3f + UITheme.Padding * 2f);
        health = MakeRow(panel, "Health", UITheme.HealthColour, 0);
        stamina = MakeRow(panel, "Stamina", UITheme.StaminaColour, 1);
        hunger = MakeRow(panel, "Hunger", UITheme.HungerColour, 2);
    }

    /// Shows the right numbers straight away each time the page opens.
    private void OnEnable() => nextTextRefresh = 0f;

    /// Creates one row, placed from the panel's top left corner.
    private static Row MakeRow(RectTransform panel, string label, Color colour, int index)
    {
        float x = UITheme.Padding;
        float y = -UITheme.Padding - RowHeight * (index + 0.5f);
        var topLeft = new Vector2(0f, 1f);
        var middleLeft = new Vector2(0f, 0.5f);

        var name = UITheme.MakeText(panel, label + "Label", 26f, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
        name.text = label;
        UITheme.Anchor(name.rectTransform, topLeft, middleLeft, new Vector2(x, y), new Vector2(LabelWidth, RowHeight));

        var track = UITheme.MakeImage(panel, label + "Bar", null, UITheme.DarkFill);
        UITheme.Anchor(track.rectTransform, topLeft, middleLeft,
                       new Vector2(x + LabelWidth, y), new Vector2(BarWidth, 24f));

        // The fill is stretched across the track by its right-hand anchor, from 0 to 1.
        var fill = UITheme.MakeImage(track.transform, "Fill", null, colour).rectTransform;
        UITheme.Stretch(fill);
        UITheme.AddBorder(track.transform, UITheme.SlotBorderWidth, UITheme.PanelBorder);

        var value = UITheme.MakeText(panel, label + "Value", 26f, UITheme.TextPrimary, TextAlignmentOptions.MidlineRight);
        UITheme.Anchor(value.rectTransform, topLeft, middleLeft,
                       new Vector2(x + LabelWidth + BarWidth, y), new Vector2(ValueWidth, RowHeight));

        return new Row { fill = fill, value = value };
    }

    /// Keeps the bars up to date every frame and the numbers a few times a second.
    private void Update()
    {
        if (stats == null) return;

        SetBar(health, stats.currentHealth, stats.maxHealth);
        SetBar(stamina, stats.currentStamina, stats.maxStamina);
        SetBar(hunger, stats.currentHunger, stats.maxHunger);

        // Changing text creates garbage, so the numbers are not rewritten every frame.
        if (Time.unscaledTime < nextTextRefresh) return;
        nextTextRefresh = Time.unscaledTime + refreshInterval;
        health.value.text = Line(stats.currentHealth, stats.maxHealth);
        stamina.value.text = Line(stats.currentStamina, stats.maxStamina);
        hunger.value.text = Line(stats.currentHunger, stats.maxHunger);
    }

    /// Fills a bar to match its stat.
    private static void SetBar(Row row, float current, float max)
        => row.fill.anchorMax = new Vector2(max > 0f ? Mathf.Clamp01(current / max) : 0f, 1f);

    /// Formats a stat as "current / max", rounded up to whole numbers.
    private static string Line(float current, float max)
        => Mathf.CeilToInt(current) + " / " + Mathf.CeilToInt(max);
}
