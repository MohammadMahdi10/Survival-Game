using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// Handles the player's resource gathering mechanic.
/// Clicking while looking at a resource swings the held item and hits it. The hit lands
/// partway through the swing so it feels connected, and resources take several hits.
public class PlayerGathering : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float gatherDistance = 4f;
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private float swingCooldown = 0.45f;
    [SerializeField] private float impactDelay = 0.12f;

    private float nextSwing;

    /// Checks every frame whether the player can gather resources.
    /// Prevents gathering while the cursor is unlocked or the inventory is open.
    private void Update()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;
        if (inventoryPanel != null && inventoryPanel.activeSelf) return;
        if (Time.time < nextSwing) return;

        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame)
        {
            TryGather();
        }
    }

    /// Checks whether the player is looking at a gatherable resource and, if so,
    /// swings and hits it.
    private void TryGather()
    {
        if (FindResource(out GatherableResource resource, out _) == false) return;

        nextSwing = Time.time + swingCooldown;
        SwingEvents.Raise();
        StartCoroutine(HitAfterDelay());
    }

    /// Waits until the swing reaches its impact point, then hits whatever the player is looking at.
    private IEnumerator HitAfterDelay()
    {
        yield return new WaitForSeconds(impactDelay);

        // Look again at the moment of impact, in case the player moved.
        if (FindResource(out GatherableResource resource, out RaycastHit hit))
            resource.Hit(hit.point, transform.position);
    }

    /// Looks along the camera for a gatherable resource that is not already broken.
    private bool FindResource(out GatherableResource resource, out RaycastHit hit)
    {
        resource = null;
        hit = default;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (!Physics.Raycast(ray, out hit, gatherDistance)) return false;

        resource = hit.collider.GetComponentInParent<GatherableResource>();
        return resource != null && !resource.IsBroken;
    }
}
