using TMPro;
using UnityEngine;

/// The Stats page of the E menu. Display only: it reads PlayerStats (owned by
/// the stats system) and never changes it. It refreshes four times a second
/// rather than every frame, which is smooth enough for health and hunger.
public class StatsPage : MonoBehaviour
{
    [SerializeField] private PlayerStats stats;
    [SerializeField] private TMP_Text healthText;
    [SerializeField] private TMP_Text staminaText;
    [SerializeField] private TMP_Text hungerText;
    [SerializeField] private float refreshInterval = 0.25f;

    private float nextRefresh;

    private void OnEnable() => Refresh();

    private void Update()
    {
        // Unscaled time so the page still updates if the game is ever paused.
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + refreshInterval;
        Refresh();
    }

    private void Refresh()
    {
        healthText.text = Line("Health", stats.currentHealth, stats.maxHealth);
        staminaText.text = Line("Stamina", stats.currentStamina, stats.maxStamina);
        hungerText.text = Line("Hunger", stats.currentHunger, stats.maxHunger);
    }

    private static string Line(string label, float current, float max)
        => label + ": " + Mathf.CeilToInt(current) + " / " + Mathf.CeilToInt(max);
}