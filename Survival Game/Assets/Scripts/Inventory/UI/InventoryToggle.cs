using UnityEngine;
using UnityEngine.InputSystem;

/// Opens and closes the E menu. Freezes player movement and camera look while
/// it is open and frees the cursor, and locks itself after the player wins so
/// it cannot interfere with the victory screen. Which page is showing is
/// MenuTabs' job, so this script no longer knows about individual panels.
public class InventoryToggle : MonoBehaviour
{
    [SerializeField] private GameObject menu;
    [SerializeField] private GameObject darkOverlay;

    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private MonoBehaviour mouseLook;
    private bool gameWon = false;

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            Toggle();
    }

    public void Toggle()
    {
        if (gameWon) return;

        bool isOpen = !menu.activeSelf;

        menu.SetActive(isOpen);
        darkOverlay.SetActive(isOpen);

        if (isOpen) playerMovement.StopMovement();

        playerMovement.enabled = !isOpen;
        mouseLook.enabled = !isOpen;

        Cursor.lockState = isOpen ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = isOpen;
    }

    public void DisableInventory()
    {
        gameWon = true;
    }
}