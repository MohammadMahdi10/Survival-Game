using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// Opens and closes the E menu. Freezes player movement and camera look while
/// it is open and frees the cursor, and locks itself after the player wins so
/// it cannot interfere with the victory screen. Which page is showing is
/// MenuTabs' job, so this script no longer knows about individual panels.
///
/// Opening fades the background in and plays the menu's open animation. Closing
/// hands control back to the player straight away, so the game never feels
/// stuck behind a fading menu, and then hides the menu once its fade-out ends.
public class InventoryToggle : MonoBehaviour
{
    [SerializeField] private GameObject menu;
    [SerializeField] private GameObject darkOverlay;

    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private MonoBehaviour mouseLook;
    private bool gameWon = false;

    private MenuTabs tabs;
    private CanvasGroup overlayGroup;
    private Coroutine overlayFade;

    /// Finds the menu's tabs and makes sure the dark overlay has a CanvasGroup to fade.
    private void Awake()
    {
        if (menu != null) tabs = menu.GetComponent<MenuTabs>();

        if (darkOverlay != null)
        {
            overlayGroup = darkOverlay.GetComponent<CanvasGroup>();
            if (overlayGroup == null) overlayGroup = darkOverlay.AddComponent<CanvasGroup>();
        }
    }

    /// Opens or closes the menu when E is pressed.
    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            Toggle();
    }

    /// Opens the menu if it is closed and closes it if open. Ignored after winning or mid-close.
    public void Toggle()
    {
        if (gameWon) return;
        if (tabs != null && tabs.IsClosing) return; // let the close animation finish

        if (menu.activeSelf) Close();
        else Open();
    }

    /// Shows the menu, fades the overlay in, freezes movement and look, and frees the cursor.
    private void Open()
    {
        menu.SetActive(true);
        darkOverlay.SetActive(true);
        FadeOverlay(1f, 0.2f, false, true);

        playerMovement.StopMovement();
        playerMovement.enabled = false;
        mouseLook.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// Gives control back at once, then plays the close animation and hides the menu when it ends.
    private void Close()
    {
        // The player gets control back immediately.
        playerMovement.enabled = true;
        mouseLook.enabled = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        FadeOverlay(0f, 0.14f, true, false);

        if (tabs != null) tabs.Close(() => menu.SetActive(false));
        else menu.SetActive(false);
    }

    /// Fades the dark overlay to a target alpha, replacing any fade already running.
    private void FadeOverlay(float target, float duration, bool disableAtEnd, bool restart)
    {
        if (overlayGroup == null)
        {
            if (disableAtEnd) darkOverlay.SetActive(false);
            return;
        }

        if (overlayFade != null) StopCoroutine(overlayFade);
        if (restart) overlayGroup.alpha = 0f;
        overlayFade = StartCoroutine(FadeOverlayRoutine(target, duration, disableAtEnd));
    }

    /// Eases the overlay alpha over time and optionally hides the overlay at the end.
    private IEnumerator FadeOverlayRoutine(float target, float duration, bool disableAtEnd)
    {
        float start = overlayGroup.alpha;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            overlayGroup.alpha = Mathf.Lerp(start, target, Ease.OutQuad(t / duration));
            yield return null;
        }

        overlayGroup.alpha = target;
        if (disableAtEnd) darkOverlay.SetActive(false);
        overlayFade = null;
    }

    /// Locks the menu after the player wins so it cannot cover the victory screen.
    public void DisableInventory()
    {
        gameWon = true;
    }
}
