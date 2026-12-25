using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Stranded.UI
{
    /// A "<  Value  >" row. Wire the label and the two buttons in the Inspector.
    public class OptionStepper : MonoBehaviour
    {
        [SerializeField] private TMP_Text valueLabel;
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private bool wrap = true;

        public event Action<int> Changed;

        private int count;
        private int index;
        private Func<int, string> labelFor;

        private void Awake()
        {
            if (previousButton != null) previousButton.onClick.AddListener(() => Step(-1));
            if (nextButton != null) nextButton.onClick.AddListener(() => Step(1));
        }

        public void Setup(int optionCount, int selectedIndex, Func<int, string> labelFunc)
        {
            count = optionCount;
            labelFor = labelFunc;
            bool usable = count > 1;
            if (previousButton != null) previousButton.interactable = usable;
            if (nextButton != null) nextButton.interactable = usable;
            SetIndex(selectedIndex, false);
        }

        public void SetWithoutNotify(int selectedIndex) { SetIndex(selectedIndex, false); }

        private void Step(int direction)
        {
            if (count <= 1) return;
            int next = index + direction;
            next = wrap ? (next + count) % count : Mathf.Clamp(next, 0, count - 1);
            SetIndex(next, true);
        }

        private void SetIndex(int value, bool notify)
        {
            index = count > 0 ? Mathf.Clamp(value, 0, count - 1) : 0;
            if (valueLabel != null)
                valueLabel.text = (count > 0 && labelFor != null) ? labelFor(index).ToUpperInvariant() : "-";
            if (notify) Changed?.Invoke(index);
        }
    }
}
