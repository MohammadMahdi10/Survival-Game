using UnityEngine;
using UnityEngine.InputSystem;

/// Handles camera movement and cursor locking.
public class CameraMovement : MonoBehaviour
{
    public Transform playerBody;
    public float mouseSensitivity = 0.1f;

    private float xRotation = 0f;
    private bool wasMapOpen;

    private void Start()
    {
        if (!ExplorationMap.MapOpen)
            LockCursor();
    }

    private void Update()
    {
        if (ExplorationMap.CinematicPlaying)
            return;

        // Prevent camera movement and cursor locking
        // while interacting with the world map.
        if (ExplorationMap.MapOpen)
        {
            wasMapOpen = true;

            if (Cursor.lockState != CursorLockMode.None ||
                !Cursor.visible)
            {
                UnlockCursor();
            }

            return;
        }

        // Ignore input immediately after closing the map.
        // ExplorationMap restores the previous cursor state.
        if (wasMapOpen)
        {
            wasMapOpen = false;
            return;
        }

        // Prevent camera input while paused.
        if (Time.timeScale <= 0f)
            return;

        if (InputManager.instance != null &&
            InputManager.instance.unlockCursorAction != null &&
            InputManager.instance.unlockCursorAction.WasPressedThisFrame())
        {
            UnlockCursor();
            return;
        }

        if (Mouse.current == null)
            return;

        if (Mouse.current.leftButton.wasPressedThisFrame &&
            Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor();
        }

        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        Vector2 mouseDelta =
            Mouse.current.delta.ReadValue();

        float mouseX = mouseDelta.x * mouseSensitivity;
        float mouseY = mouseDelta.y * mouseSensitivity;

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);

        transform.localRotation =
            Quaternion.Euler(xRotation, 0f, 0f);

        if (playerBody != null)
        {
            playerBody.Rotate(Vector3.up * mouseX);
        }
    }

    private void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}