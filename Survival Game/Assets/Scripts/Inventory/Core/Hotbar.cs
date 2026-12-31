using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class Hotbar : MonoBehaviour
{
    [SerializeField] private GridInventory inventory;

    public GridInventory Inventory => inventory;

    public int SelectedIndex { get; private set; }
    public event Action SelectionChanged;

    public ItemStack SelectedStack => inventory.GetSlot(SelectedIndex);

    private void Update()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;

        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            for (int i = 0; i < GridInventory.HotbarSize; i++)
            {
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
            bool adjustingFoundation =
                Keyboard.current != null &&
                Keyboard.current.shiftKey.isPressed &&
                Inventory != null &&
                !SelectedStack.IsEmpty &&
                SelectedStack.type == ItemType.WoodFoundation;

            if (adjustingFoundation)
                return;

            float scroll = mouse.scroll.ReadValue().y;

            if (scroll > 0.1f)
                Select(SelectedIndex - 1);

            else if (scroll < -0.1f)
                Select(SelectedIndex + 1);
        }
    }

    public void Select(int index)
    {
        index = (index + GridInventory.HotbarSize) % GridInventory.HotbarSize;
        if (index == SelectedIndex) return;

        SelectedIndex = index;
        SelectionChanged?.Invoke();
    }
}
