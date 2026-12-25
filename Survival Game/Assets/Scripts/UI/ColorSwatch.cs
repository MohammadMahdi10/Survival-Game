using System;
using UnityEngine;
using UnityEngine.UI;

namespace Stranded.UI
{
    /// One square colour swatch. Root has Image (frame) + Button; child 'Fill' is an Image.
    public class ColorSwatch : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image frame;
        [SerializeField] private Image fill;
        [SerializeField] private Color selectedFrameColor = new Color(0.85f, 0.68f, 0.35f, 1f);
        [SerializeField] private Color unselectedFrameColor = new Color(0f, 0f, 0f, 0f);

        public void Init(Color color, Action onClick)
        {
            fill.color = color;
            button.onClick.AddListener(() => onClick());
            SetSelected(false);
        }

        public void SetSelected(bool selected)
        {
            frame.color = selected ? selectedFrameColor : unselectedFrameColor;
        }
    }
}
