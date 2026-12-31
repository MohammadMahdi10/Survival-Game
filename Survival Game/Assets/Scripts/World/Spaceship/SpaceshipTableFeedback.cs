using System;
using System.Collections.Generic;
using UnityEngine;

/// Gently highlights the repair table in white while the player is in interaction range,
/// and fades it back to normal when they walk away. Also clears the "missing component"
/// typewriter message when the player leaves.
///
/// The highlight uses CLONED material instances (created in Awake, destroyed in OnDestroy),
/// so the shared .mat assets are never modified.
/// Add this next to SpaceshipInteraction on SpaceshipTrigger.
[DisallowMultipleComponent]
[RequireComponent(typeof(SpaceshipInteraction))]
public class SpaceshipTableFeedback : MonoBehaviour
{
    [Header("Table")]
    [Tooltip("The Table object. Every mesh renderer under it is highlighted.")]
    [SerializeField] private Transform tableRoot;
    [Tooltip("Materials whose name contains any of these are left alone, e.g. screen, monitor.")]
    [SerializeField] private string[] skipMaterialNames;

    [Header("Highlight")]
    [SerializeField] private Color highlightColor = Color.white;
    [SerializeField, Min(0f)] private float emissionIntensity = 0.4f;
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.35f;
    [Tooltip("Emission property of your shader: _EmissionColor (Standard / URP), _EmissiveColor (HDRP).")]
    [SerializeField] private string emissionProperty = "_EmissionColor";
    [Tooltip("For materials with no emission property: how far the base colour is pushed towards white.")]
    [SerializeField, Range(0f, 1f)] private float tintFallback = 0.25f;

    private class MatState
    {
        public Material material;
        public bool hasEmission;
        public bool keywordWasOn;
        public Color baseEmission;
        public string tintProperty;
        public Color baseTint;
    }

    private readonly List<MatState> states = new List<MatState>();
    private readonly List<Material> instances = new List<Material>();

    private SpaceshipInteraction interaction;
    private float amount;        // 0 = normal, 1 = fully highlighted
    private bool wasInRange;

    private void Awake()
    {
        interaction = GetComponent<SpaceshipInteraction>();

        if (tableRoot == null)
        {
            Debug.LogWarning("SpaceshipTableFeedback: 'Table Root' is not assigned, so nothing will highlight.", this);
            return;
        }

        int unsupported = 0;

        foreach (Renderer r in tableRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;

            Material[] clones = r.materials;   // creates per-renderer copies; shared assets stay untouched
            foreach (Material m in clones)
            {
                if (m == null) continue;
                instances.Add(m);
                if (ShouldSkip(m.name)) continue;

                var s = new MatState { material = m };

                if (m.HasProperty(emissionProperty))
                {
                    s.hasEmission = true;
                    s.keywordWasOn = m.IsKeywordEnabled("_EMISSION");
                    s.baseEmission = m.GetColor(emissionProperty);
                }
                else if (m.HasProperty("_BaseColor"))
                {
                    s.tintProperty = "_BaseColor";
                    s.baseTint = m.GetColor("_BaseColor");
                }
                else if (m.HasProperty("_Color"))
                {
                    s.tintProperty = "_Color";
                    s.baseTint = m.GetColor("_Color");
                }
                else
                {
                    unsupported++;
                    continue;
                }

                states.Add(s);
            }
        }

        if (unsupported > 0)
            Debug.LogWarning("SpaceshipTableFeedback: " + unsupported +
                             " table material(s) have no emission or colour property and cannot be highlighted.", this);
    }

    private void Update()
    {
        bool inRange = interaction != null && !interaction.IsRepaired && interaction.IsPlayerInRange;

        // Walked away: clear the "missing component" message cleanly.
        if (wasInRange && !inRange) PromptUI.HideTypewriter();
        wasInRange = inRange;

        float target = inRange ? 1f : 0f;
        if (Mathf.Approximately(amount, target)) return;

        // Unscaled so it still fades if the game is paused.
        amount = Mathf.MoveTowards(amount, target, Time.unscaledDeltaTime / fadeDuration);
        Apply(amount);
    }

    private void Apply(float t)
    {
        foreach (MatState s in states)
        {
            if (s.material == null) continue;

            if (s.hasEmission)
            {
                if (t > 0.001f)
                {
                    s.material.EnableKeyword("_EMISSION");
                    s.material.SetColor(emissionProperty, s.baseEmission + highlightColor * (emissionIntensity * t));
                }
                else
                {
                    // Back to exactly how the material started.
                    s.material.SetColor(emissionProperty, s.baseEmission);
                    if (!s.keywordWasOn) s.material.DisableKeyword("_EMISSION");
                }
            }
            else
            {
                s.material.SetColor(s.tintProperty, Color.Lerp(s.baseTint, highlightColor, tintFallback * t));
            }
        }
    }

    private bool ShouldSkip(string materialName)
    {
        if (skipMaterialNames == null) return false;
        foreach (string skip in skipMaterialNames)
        {
            if (string.IsNullOrEmpty(skip)) continue;
            if (materialName.IndexOf(skip, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }

    private void OnDisable()
    {
        amount = 0f;
        Apply(0f);
    }

    private void OnDestroy()
    {
        // Free the cloned materials so they don't leak.
        foreach (Material m in instances)
            if (m != null) Destroy(m);
    }
}
