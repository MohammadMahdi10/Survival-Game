using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stranded.UI
{
    /// A row/grid of colour swatches built from a Color[]. Put it on an object with a Grid Layout Group.
    public class SwatchGrid : MonoBehaviour
    {
        [SerializeField] private ColorSwatch swatchPrefab;
        [Tooltip("Where swatches are created. Defaults to this object.")]
        [SerializeField] private Transform container;

        public event Action<int> Changed;

        private readonly List<ColorSwatch> swatches = new List<ColorSwatch>();
        private int selected = -1;

        public void Setup(Color[] colors, int selectedIndex)
        {
            if (container == null) container = transform;

            foreach (var s in swatches) if (s != null) Destroy(s.gameObject);
            swatches.Clear();

            if (colors != null)
            {
                for (int i = 0; i < colors.Length; i++)
                {
                    int captured = i;
                    ColorSwatch swatch = Instantiate(swatchPrefab, container);
                    swatch.Init(colors[i], () => Select(captured, true));
                    swatches.Add(swatch);
                }
            }
            Select(selectedIndex, false);
        }

        public void Select(int index, bool notify)
        {
            if (swatches.Count == 0) return;
            selected = Mathf.Clamp(index, 0, swatches.Count - 1);
            for (int i = 0; i < swatches.Count; i++) swatches[i].SetSelected(i == selected);
            if (notify) Changed?.Invoke(selected);
        }
    }
}
