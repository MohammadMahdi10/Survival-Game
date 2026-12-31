using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class WorldDifficultyManager : MonoBehaviour
{
    [Header("Difficulty Settings")]
    public float worldDifficulty = 1f;
    public float difficultyIncreasePerBoss = 0.5f;

    [Header("UI")]
    public TMP_Text difficultyText;

    private readonly HashSet<BiomeType> defeatedBossTypes =
        new HashSet<BiomeType>();

    // Used by the notification and minimap systems.
    public event Action<BiomeType, float> OnDifficultyIncreased;

    private void Start()
    {
        UpdateUI();
    }

    public void MiniBossDefeated(BiomeType biome)
    {
        if (!defeatedBossTypes.Add(biome))
            return;

        worldDifficulty += difficultyIncreasePerBoss;

        UpdateUI();

        OnDifficultyIncreased?.Invoke(
            biome,
            worldDifficulty
        );
    }

    public bool IsBiomeUnlocked(BiomeType biome)
    {
        return defeatedBossTypes.Contains(biome);
    }

    private void UpdateUI()
    {
        if (difficultyText != null)
        {
            difficultyText.text =
                "x" + worldDifficulty.ToString("0.0");
        }
    }
}