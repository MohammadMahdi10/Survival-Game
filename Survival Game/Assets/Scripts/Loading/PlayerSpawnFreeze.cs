using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Stranded.Loading
{
    /// Put on the root Player object (the one tagged "Player").
    /// Holds the player still until the procedural terrain has a collider under them
    /// and the runtime NavMesh exists there, then releases them and locks the cursor.
    /// Works with a Rigidbody and/or a CharacterController. It also works when the scene is
    /// loaded directly (editor Play, or a restart) with no loading screen.
    public class PlayerSpawnFreeze : MonoBehaviour
    {
        public static bool WorldReady { get; private set; }
        public static float Progress { get; private set; }
        public static string Status { get; private set; } = "";

        [Header("Ground check")]
        [SerializeField] private LayerMask groundMask = ~0;
        [SerializeField] private float rayStartHeight = 5f;
        [SerializeField] private float rayLength = 1000f;

        [Header("NavMesh check")]
        [SerializeField] private bool requireNavMesh = true;
        [SerializeField] private float navMeshSearchRadius = 4f;

        [Header("Safety")]
        [SerializeField] private float timeout = 45f;
        [SerializeField] private bool lockCursorWhenReady = true;

        [Tooltip("Drag your movement / look scripts here so they are off while waiting.")]
        [SerializeField] private Behaviour[] disableWhileWaiting;

        private Rigidbody body;
        private CharacterController controller;
        private bool bodyWasKinematic;
        private bool controllerWasEnabled;
        private bool[] behaviourStates;

        private void Awake()
        {
            WorldReady = false;
            Progress = 0f;
            Status = "Generating terrain";

            body = GetComponent<Rigidbody>();
            controller = GetComponent<CharacterController>();
            Freeze();
            StartCoroutine(WaitForWorld());
        }

        private void Freeze()
        {
            if (body != null)
            {
                bodyWasKinematic = body.isKinematic;
                if (!body.isKinematic)
                {
                    body.velocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.isKinematic = true;
            }

            if (controller != null)
            {
                controllerWasEnabled = controller.enabled;
                controller.enabled = false;
            }

            if (disableWhileWaiting != null)
            {
                behaviourStates = new bool[disableWhileWaiting.Length];
                for (int i = 0; i < disableWhileWaiting.Length; i++)
                {
                    if (disableWhileWaiting[i] == null) continue;
                    behaviourStates[i] = disableWhileWaiting[i].enabled;
                    disableWhileWaiting[i].enabled = false;
                }
            }
        }

        private IEnumerator WaitForWorld()
        {
            float start = Time.unscaledTime;
            yield return null;

            bool groundFound = false;
            Vector3 groundPoint = transform.position;

            while (true)
            {
                if (Time.unscaledTime - start > timeout)
                {
                    Debug.LogWarning("PlayerSpawnFreeze: timed out waiting for terrain/NavMesh. Releasing player anyway.");
                    break;
                }

                if (!groundFound)
                {
                    Status = "Generating terrain";
                    Progress = 0.1f;
                    groundFound = TryFindGround(out groundPoint);
                }

                if (groundFound)
                {
                    Status = "Building navigation";
                    Progress = 0.6f;
                    if (!requireNavMesh ||
                        NavMesh.SamplePosition(groundPoint, out NavMeshHit navHit, navMeshSearchRadius, NavMesh.AllAreas))
                        break;
                }

                yield return new WaitForSecondsRealtime(0.2f);
            }

            Status = "Entering world";
            Progress = 0.95f;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Release();
        }

        private bool TryFindGround(out Vector3 point)
        {
            point = transform.position;
            Vector3 origin = transform.position + Vector3.up * rayStartHeight;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, rayLength, groundMask,
                                                   QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            foreach (RaycastHit h in hits)
            {
                if (h.transform.IsChildOf(transform)) continue;   // ignore our own body
                if (h.distance < best) { best = h.distance; point = h.point; found = true; }
            }
            return found;
        }

        private void Release()
        {
            if (body != null) body.isKinematic = bodyWasKinematic;
            if (controller != null) controller.enabled = controllerWasEnabled;

            if (disableWhileWaiting != null && behaviourStates != null)
                for (int i = 0; i < disableWhileWaiting.Length; i++)
                    if (disableWhileWaiting[i] != null) disableWhileWaiting[i].enabled = behaviourStates[i];

            if (lockCursorWhenReady)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            Status = "Ready";
            Progress = 1f;
            WorldReady = true;
        }
    }
}
