using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Stranded.UI
{
    /// Put on a transparent, full-size UI Image over the 3D viewport (Raycast Target ON).
    /// Dragging left/right spins 'target' around Y, with a little inertia.
    [RequireComponent(typeof(Image))]
    public class DragToTurn : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Transform target;
        public float sensitivity = 0.4f;
        [Tooltip("Higher = stops sooner after you let go.")]
        public float damping = 4f;
        [Tooltip("Slow spin when idle (0 = off).")]
        public float idleSpinSpeed = 6f;

        private float velocity;   // degrees per second
        private bool dragging;

        public void OnBeginDrag(PointerEventData e) { dragging = true; velocity = 0f; }

        public void OnDrag(PointerEventData e)
        {
            if (target == null) return;
            float degrees = -e.delta.x * sensitivity;
            target.Rotate(0f, degrees, 0f, Space.World);
            velocity = Mathf.Lerp(velocity, degrees / Mathf.Max(Time.unscaledDeltaTime, 0.0001f), 0.5f);
        }

        public void OnEndDrag(PointerEventData e) { dragging = false; }

        private void Update()
        {
            if (target == null || dragging) return;
            float dt = Time.unscaledDeltaTime;
            velocity *= Mathf.Exp(-damping * dt);
            float spin = velocity + (Mathf.Abs(velocity) < 5f ? idleSpinSpeed : 0f);
            target.Rotate(0f, spin * dt, 0f, Space.World);
        }
    }
}
