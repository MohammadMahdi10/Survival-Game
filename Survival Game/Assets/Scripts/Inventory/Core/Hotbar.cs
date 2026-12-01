using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// Tracks which of the nine hotbar slots is selected. The selected slot is the
/// item in the player's hand. Selection lives here, separate from the inventory
/// data, so the inventory only stores items and has no idea what is "held".
public class Hotbar : MonoBehaviour
{
    [SerializeField] private GridInventory inventory;

    public int SelectedIndex { get; private set; }
    public event Action SelectionChanged;

    public ItemStack SelectedStack => inventory.GetSlot(SelectedIndex);

    private void Update()
    {
        // While the menu is open the cursor is unlocked. Number keys and the
        // scroll wheel must not change the held item behind the menu.
        if (Cursor.lockState != CursorLockMode.Locked) return;

        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            for (int i = 0; i < GridInventory.HotbarSize; i++)
            {
                // Digit1..Digit9 are consecutive keys, so one loop covers all slots.
                if (keyboard[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame)
                {
                    Select(i);
                    return;
                }
            }
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0.1f) Select(SelectedIndex - 1);
            else if (scroll < -0.1f) Select(SelectedIndex + 1);
        }
    }

    /// Selects a slot, wrapping around at both ends so scrolling never gets stuck.
    public void Select(int index)
    {
        index = (index + GridInventory.HotbarSize) % GridInventory.HotbarSize;
        if (index == SelectedIndex) return;

        SelectedIndex = index;
        SelectionChanged?.Invoke();
    }
}