using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Stranded.Character;

namespace Stranded.UI
{
    /// Drives the left-hand creator card: tabs, steppers, swatches, sliders, RANDOMISE and BEGIN.
    /// Every control is optional: leave a field empty and that row is simply skipped.
    public class CharacterCreatorUI : MonoBehaviour
    {
        [Header("Preview model (on the turntable)")]
        [SerializeField] private CharacterAppearanceController preview;

        [Header("Tabs")]
        [SerializeField] private Button identityTabButton;
        [SerializeField] private Button appearanceTabButton;
        [SerializeField] private GameObject identityPanel;
        [SerializeField] private GameObject appearancePanel;
        [SerializeField] private Color tabActiveColor = new Color(0.28f, 0.21f, 0.13f, 1f);
        [SerializeField] private Color tabInactiveColor = new Color(0.11f, 0.10f, 0.10f, 1f);

        [Header("Identity tab")]
        [SerializeField] private TMP_InputField nameInput;
        [SerializeField] private Slider heightSlider;
        [SerializeField] private Slider buildSlider;

        [Header("Appearance tab: swatches")]
        [SerializeField] private SwatchGrid skinTintGrid;
        [SerializeField] private SwatchGrid eyeColorGrid;
        [SerializeField] private SwatchGrid hairColorGrid;
        [SerializeField] private SwatchGrid outfitColorGrid;

        [Header("Appearance tab: steppers")]
        [SerializeField] private OptionStepper hairStyleStepper;
        [SerializeField] private OptionStepper beardStepper;
        [SerializeField] private OptionStepper topStepper;
        [SerializeField] private OptionStepper legsStepper;
        [SerializeField] private OptionStepper bootsStepper;
        [SerializeField] private OptionStepper hoodStepper;
        [SerializeField] private OptionStepper shoulderPadStepper;

        [Header("Bottom buttons")]
        [SerializeField] private Button randomiseButton;
        [SerializeField] private Button beginButton;

        /// Raised after the appearance has been saved and the player pressed BEGIN.
        public event Action BeginRequested;

        private PlayerAppearanceData data = new PlayerAppearanceData();
        private bool wired;

        private void Awake() { Wire(); }

        private void Wire()
        {
            if (wired) return;
            wired = true;

            if (identityTabButton != null) identityTabButton.onClick.AddListener(() => ShowTab(true));
            if (appearanceTabButton != null) appearanceTabButton.onClick.AddListener(() => ShowTab(false));

            Bind(hairStyleStepper, i => data.hairStyleIndex = i);
            Bind(beardStepper, i => data.beardIndex = i);
            Bind(topStepper, i => data.topIndex = i);
            Bind(legsStepper, i => data.legsIndex = i);
            Bind(bootsStepper, i => data.bootsIndex = i);
            Bind(hoodStepper, i => data.hoodUp = i == 1);
            Bind(shoulderPadStepper, i => data.shoulderPads = i == 1);

            Bind(skinTintGrid, i => data.skinTintIndex = i);
            Bind(eyeColorGrid, i => data.eyeColorIndex = i);
            Bind(hairColorGrid, i => data.hairColorIndex = i);
            Bind(outfitColorGrid, i => data.outfitColorIndex = i);

            if (heightSlider != null) heightSlider.onValueChanged.AddListener(v => { data.height = v; Push(); });
            if (buildSlider != null) buildSlider.onValueChanged.AddListener(v => { data.build = v; Push(); });
            if (nameInput != null)
            {
                nameInput.characterLimit = 16;
                nameInput.onValueChanged.AddListener(v => data.characterName = v);
            }

            if (randomiseButton != null) randomiseButton.onClick.AddListener(Randomise);
            if (beginButton != null) beginButton.onClick.AddListener(Begin);
        }

        /// Call when the creator is shown. Pass a fresh PlayerAppearanceData for NEW GAME.
        public void Open(PlayerAppearanceData start)
        {
            Wire();
            data = (start ?? new PlayerAppearanceData()).Clone();
            SetupControls();
            SyncControls();
            ShowTab(true);
            Push();
        }

        private void SetupControls()
        {
            var p = preview.palette;

            SetupOptions(hairStyleStepper, preview.hairStyles, data.hairStyleIndex);
            SetupOptions(beardStepper, preview.beards, data.beardIndex);
            SetupOptions(topStepper, preview.tops, data.topIndex);
            SetupOptions(legsStepper, preview.legs, data.legsIndex);
            SetupOptions(bootsStepper, preview.boots, data.bootsIndex);
            if (hoodStepper != null) hoodStepper.Setup(2, data.hoodUp ? 1 : 0, i => i == 1 ? "Up" : "Down");
            if (shoulderPadStepper != null) shoulderPadStepper.Setup(2, data.shoulderPads ? 1 : 0, i => i == 1 ? "On" : "Off");

            if (p != null)
            {
                if (skinTintGrid != null) skinTintGrid.Setup(p.skinTints, data.skinTintIndex);
                if (eyeColorGrid != null) eyeColorGrid.Setup(p.eyeColors, data.eyeColorIndex);
                if (hairColorGrid != null) hairColorGrid.Setup(p.hairColors, data.hairColorIndex);
                if (outfitColorGrid != null) outfitColorGrid.Setup(p.outfitColors, data.outfitColorIndex);
            }

            if (heightSlider != null) { heightSlider.minValue = 0.9f; heightSlider.maxValue = 1.1f; }
            if (buildSlider != null) { buildSlider.minValue = 0.9f; buildSlider.maxValue = 1.1f; }
        }

        /// Pushes 'data' into the controls without firing their change events.
        private void SyncControls()
        {
            if (hairStyleStepper != null) hairStyleStepper.SetWithoutNotify(data.hairStyleIndex);
            if (beardStepper != null) beardStepper.SetWithoutNotify(data.beardIndex);
            if (topStepper != null) topStepper.SetWithoutNotify(data.topIndex);
            if (legsStepper != null) legsStepper.SetWithoutNotify(data.legsIndex);
            if (bootsStepper != null) bootsStepper.SetWithoutNotify(data.bootsIndex);
            if (hoodStepper != null) hoodStepper.SetWithoutNotify(data.hoodUp ? 1 : 0);
            if (shoulderPadStepper != null) shoulderPadStepper.SetWithoutNotify(data.shoulderPads ? 1 : 0);

            if (skinTintGrid != null) skinTintGrid.Select(data.skinTintIndex, false);
            if (eyeColorGrid != null) eyeColorGrid.Select(data.eyeColorIndex, false);
            if (hairColorGrid != null) hairColorGrid.Select(data.hairColorIndex, false);
            if (outfitColorGrid != null) outfitColorGrid.Select(data.outfitColorIndex, false);

            if (heightSlider != null) heightSlider.SetValueWithoutNotify(data.height);
            if (buildSlider != null) buildSlider.SetValueWithoutNotify(data.build);
            if (nameInput != null) nameInput.SetTextWithoutNotify(data.characterName);
        }

        private void Randomise()
        {
            data = preview.CreateRandom(data.characterName);
            SyncControls();
            Push();
        }

        private void Begin()
        {
            if (string.IsNullOrWhiteSpace(data.characterName)) data.characterName = "Survivor";
            data.characterName = data.characterName.Trim();
            PlayerAppearanceStore.Save(data);
            BeginRequested?.Invoke();
        }

        private void ShowTab(bool identity)
        {
            if (identityPanel != null) identityPanel.SetActive(identity);
            if (appearancePanel != null) appearancePanel.SetActive(!identity);
            if (identityTabButton != null && identityTabButton.image != null)
                identityTabButton.image.color = identity ? tabActiveColor : tabInactiveColor;
            if (appearanceTabButton != null && appearanceTabButton.image != null)
                appearanceTabButton.image.color = identity ? tabInactiveColor : tabActiveColor;
        }

        private void Push() { if (preview != null) preview.Apply(data); }

        private void Bind(OptionStepper stepper, Action<int> set)
        {
            if (stepper != null) stepper.Changed += i => { set(i); Push(); };
        }

        private void Bind(SwatchGrid grid, Action<int> set)
        {
            if (grid != null) grid.Changed += i => { set(i); Push(); };
        }

        private static void SetupOptions(OptionStepper stepper, AppearanceOption[] options, int index)
        {
            if (stepper == null) return;
            stepper.Setup(options != null ? options.Length : 0, index,
                          i => CharacterAppearanceController.LabelOf(options, i));
        }
    }
}
