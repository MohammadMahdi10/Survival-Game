using TMPro;
using UnityEngine;

/// Draws the backpack with the hotbar row underneath and forwards clicks to the
/// inventory. The cursor stack and all click rules live elsewhere, so this script
/// only draws slots and forwards clicks.
///
/// MenuTabs places this panel beside the crafting panel on the Inventory page.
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

    private InventorySlotUI[] slots;
    private RectTransform card;
    private int rows;
    private int hoveredIndex = -1;

    /// Builds the backpack panel. The crafting page used to have its own copy, which now stays unused.
    private void Awake()
    {
        // The crafting page used to carry its own copy of the backpack. Crafting now
        // shares the Inventory page's backpack, so that copy does nothing.
        if (GetComponent<CraftingGridUI>() != null)
        {
            enabled = false;
            return;
        }
        Build();
    }

    /// Starts listening for changes and redraws each time the page opens.
    private void OnEnable()
    {
        inventory.Changed += Refresh;
        if (cursorStack != null) cursorStack.Changed += UpdateHint;
        if (hotbar != null) hotbar.SelectionChanged += Refresh;
        Refresh();
    }

    /// Stops listening for changes.
    private void OnDisable()
    {
        inventory.Changed -= Refresh;
        if (cursorStack != null) cursorStack.Changed -= UpdateHint;
        if (hotbar != null) hotbar.SelectionChanged -= Refresh;
    }

    /// Lays out the panel: the backpack rows, the hotbar row below a small gap, then the hint.
    private void Build()
    {
        rows = Mathf.CeilToInt(inventory.BackpackSize / (float)Columns);
        float step = slotSize + spacing;
        float contentW = Columns * step - spacing;
        float contentH = (rows + 1) * step - spacing + hotbarGap;
        float hintHeight = hintText != null ? 36f : 0f;

        card = UITheme.MakePanel(transform, "BackpackCard", contentW + UITheme.Padding * 2f,
                                 contentH + hintHeight + UITheme.Padding * 2f);
        card.SetAsFirstSibling();
        if (cursorStack != null) cursorStack.AddSafeArea(card);

        // Measured from the top left, so the rows line up with the crafting grid beside it.
        var root = new GameObject("Slots", typeof(RectTransform));
        root.transform.SetParent(card, false);
        var slotsRoot = (RectTransform)root.transform;
        UITheme.Anchor(slotsRoot, new Vector2(0f, 1f), new Vector2(0f, 1f),
                       new Vector2(UITheme.Padding, -UITheme.Padding), new Vector2(contentW, contentH));

        slots = new InventorySlotUI[inventory.SlotCount];

        for (int i = 0; i < inventory.BackpackSize; i++)
            PlaceSlot(slotsRoot, GridInventory.HotbarSize + i, i % Columns, i / Columns, 0f, step);

        for (int i = 0; i < GridInventory.HotbarSize; i++)
        {
            PlaceSlot(slotsRoot, i, i, rows, hotbarGap, step);
            slots[i].SetHotkey((i + 1).ToString());
        }

        StyleHint(contentW);
    }

    /// Moves the hint to the bottom of the panel, in line with the slots.
    private void StyleHint(float width)
    {
        if (hintText == null) return;

        hintText.rectTransform.SetParent(card, false);
        UITheme.Anchor(hintText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                       new Vector2(UITheme.Padding, UITheme.Padding - 6f), new Vector2(width, 28f));
        hintText.fontSize = 24f;
        hintText.fontStyle = FontStyles.Normal;
        hintText.alignment = TextAlignmentOptions.MidlineLeft;
        hintText.color = UITheme.TextMuted;
        hintText.enableAutoSizing = false;
        hintText.enableWordWrapping = false;
    }

    /// Creates one slot at a grid position and hooks up its click and hover.
    private void PlaceSlot(RectTransform parent, int inventoryIndex, int column, int row, float extraY, float step)
    {
        var slot = InventorySlotUI.Create(parent, slotSize, inventoryIndex, true);
        slot.OnClick = OnSlotClicked;
        slot.OnHover = OnSlotHover;
        ((RectTransform)slot.transform).anchoredPosition = new Vector2(column * step, -(row * step + extraY));
        slots[inventoryIndex] = slot;
    }

    /// Copies every inventory slot onto its drawn slot and marks the selected hotbar slot.
    private void Refresh()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].SetStack(inventory.GetSlot(i));
            slots[i].SetSelected(hotbar != null && i == hotbar.SelectedIndex);
        }
        UpdateHint();
    }

    /// Left-click moves items through the cursor stack. Right-click inspects when nothing is held.
    private void OnSlotClicked(int index, bool rightClick)
    {
        if (cursorStack == null) return;

        // With nothing held, right-click inspects the item instead of moving it.
        if (rightClick && cursorStack.Held.IsEmpty)
        {
            ItemInspectPopup.Show(inventory.GetSlot(index), (RectTransform)slots[index].transform);
            return;
        }
        cursorStack.SetHeld(inventory.Interact(index, cursorStack.Held, rightClick));
    }

    /// Remembers which slot the mouse is over so the hint can name its item.
    private void OnSlotHover(int index)
    {
        hoveredIndex = index;
        UpdateHint();
    }

    /// Says what a click will do to the item being held or hovered over.
    private void UpdateHint()
    {
        if (hintText == null || cursorStack == null) return;

        ItemStack held = cursorStack.Held;
        if (!held.IsEmpty)
            hintText.text = "Click to place, right-click to place one, click outside to drop";
        else if (hoveredIndex >= 0 && !inventory.GetSlot(hoveredIndex).IsEmpty)
            hintText.text = ItemInfo.GetName(inventory.GetSlot(hoveredIndex).type) +
                            ": click to pick up, right-click for details";
        else
            hintText.text = "";
    }
}
