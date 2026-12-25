using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Stranded.UI
{
    /// Antique-gold hover effect for menu buttons: label brightens, thin underline grows in.
    /// Put on the Button object. Set the Button's Transition to None.
    [RequireComponent(typeof(Selectable))]
    public class GoldButtonHover : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private Image underline;
        [SerializeField] private Color normal = new Color(0.78f, 0.65f, 0.38f, 1f);
        [SerializeField] private Color hover = new Color(1f, 0.88f, 0.55f, 1f);
        [SerializeField] private Color disabled = new Color(0.4f, 0.37f, 0.3f, 1f);
        [SerializeField] private float speed = 10f;

        private Selectable selectable;
        private float t;
        private float goal;

        private void Awake() { selectable = GetComponent<Selectable>(); }

        public void OnPointerEnter(PointerEventData e) { goal = 1f; }
        public void OnPointerExit(PointerEventData e) { goal = 0f; }
        public void OnSelect(BaseEventData e) { goal = 1f; }
        public void OnDeselect(BaseEventData e) { goal = 0f; }

        private void OnDisable() { t = goal = 0f; }

        private void Update()
        {
            t = Mathf.MoveTowards(t, goal, speed * Time.unscaledDeltaTime);

            if (label != null)
                label.color = selectable.interactable ? Color.Lerp(normal, hover, t) : disabled;

            if (underline != null)
            {
                Color c = underline.color;
                c.a = selectable.interactable ? t : 0f;
                underline.color = c;
                underline.rectTransform.localScale = new Vector3(Mathf.Lerp(0.3f, 1f, t), 1f, 1f);
            }
        }
    }
}
