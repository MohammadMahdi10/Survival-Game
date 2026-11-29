using TMPro;
using UnityEngine;

/// Draws the backpack with the hotbar row underneath and forwards clicks to the
/// inventory. Used by both the Inventory page and the Crafting page (which
/// needs the player's items on screen too). The cursor stack and all click rules
/// live elsewhere, so this script only draws slots and forwards clicks.
public class InventoryGridUI : MonoBehaviour
{
    private const int Columns = 9;

    [SerializeField] private GridInventory inventory;
    [SerializeField] private CursorStack cursorStack;
    [SerializeField] private Hotbar hotbar;          // optional: highlights the held slot
    [SerializeField] private TMP_Text hintText;      // optional: guidance for new players
    [SerializeField] private float slotSize = 90f;
    [SerializeField] private float spacing = 8f;
    [SerializeField] private float hotbarGap = 30f;
    [Range(0f, 1f)] [SerializeField] private float verticalPosition = 0.5f; // lower on the Crafting page

    private InventorySlotUI[] slots;
    private int hoveredIndex = -1;

    private void Awake() => Build();

    private void OnEnable()
    {
        inventory.Changed += Refresh;
        cursorStack.Changed += UpdateHint;
        if (hotbar != null) hotbar.SelectionChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        inventory.Changed -= Refresh;
        cursorStack.Changed -= UpdateHint;
        if (hotbar != null) hotbar.SelectionChanged -= Refresh;
    }

    /// Lays out the backpack rows, then the hotbar row below a small gap.
    private void Build()
    {
        int backpackRows = Mathf.CeilToInt(inventory.BackpackSize / (float)Columns);
        float step = slotSize + spacing;

        var root = new GameObject("Slots", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var slotsRoot = (RectTransform)root.transform;
        slotsRoot.anchorMin = slotsRoot.anchorMax = new Vector2(0.5f, verticalPosition);
        slotsRoot.pivot = new Vector2(0.5f, 0.5f);
        slotsRoot.anchoredPosition = Vector2.zero;
        slotsRoot.sizeDelta = new Vector2(Columns * step - spacing,
                                          (backpackRows + 1) * step - spacing + hotbarGap);
        cursorStack.AddSafeArea(slotsRoot);

        slots = new InventorySlotUI[inventory.SlotCount];

        for (int i = 0; i < inventory.BackpackSize; i++)
            PlaceSlot(slotsRoot, GridInventory.HotbarSize + i, i % Columns, i / Columns, 0f, step);

        for (int i = 0; i < GridInventory.HotbarSize; i++)
        {
            PlaceSlot(slotsRoot, i, i, backpackRows, hotbarGap, step);
            slots[i].SetHotkey((i + 1).ToString());
        }
    }

    private void PlaceSlot(RectTransform parent, int inventoryIndex, int column, int row, float extraY, float step)
    {
        var slot = InventorySlotUI.Create(parent, slotSize, inventoryIndex, true);
        slot.OnClick = OnSlotClicked;
        slot.OnHover = OnSlotHover;
        ((RectTransform)slot.transform).anchoredPosition = new Vector2(column * step, -(row * step + extraY));
        slots[inventoryIndex] = slot;
    }

    private void Refresh()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].SetStack(inventory.GetSlot(i));
            slots[i].SetSelected(hotbar != null && i == hotbar.SelectedIndex);
        }
        UpdateHint();
    }

    private void OnSlotClicked(int index, bool rightClick)
    {
        // With nothing held, right-click inspects the item instead of moving it.
        if (rightClick && cursorStack.Held.IsEmpty)
        {
            ItemInspectPopup.Show(inventory.GetSlot(index), (RectTransform)slots[index].transform);
            return;
        }
        cursorStack.SetHeld(inventory.Interact(index, cursorStack.Held, rightClick));
    }
    private void OnSlotHover(int index)
    {
        hoveredIndex = index;
        UpdateHint();
    }

    private void UpdateHint()
    {
        if (hintText == null) return;

        ItemStack held = cursorStack.Held;
        if (!held.IsEmpty)
            hintText.text = "Holding " + held.count + "x " + ItemInfo.GetName(held.type) +
                            "  •  Click: place or swap  •  Right-click: place one  •  Click outside: drop";
        else if (hoveredIndex >= 0 && !inventory.GetSlot(hoveredIndex).IsEmpty)
            hintText.text = ItemInfo.GetName(inventory.GetSlot(hoveredIndex).type) +
                            "  •  Click: pick up  •  Right-click: inspect item";
        else
            hintText.text = "Click an item to pick it up";
    }
}