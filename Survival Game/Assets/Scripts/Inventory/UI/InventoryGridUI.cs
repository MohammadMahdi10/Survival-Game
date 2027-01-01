using TMPro;
using UnityEngine;

public class InventoryGridUI : MonoBehaviour
{
    private const int Columns = 9;

    [SerializeField] private GridInventory inventory;
    [SerializeField] private CursorStack cursorStack;
    [SerializeField] private Hotbar hotbar;
    [SerializeField] private TMP_Text hintText;
    [SerializeField] private float slotSize = 90f;
    [SerializeField] private float spacing = 8f;
    [SerializeField] private float hotbarGap = 30f;

    private InventorySlotUI[] slots;
    private RectTransform card;
    private int rows;
    public bool Uses(GridInventory bag, CursorStack cursor) => inventory == bag && cursorStack == cursor;

    private void Awake()
    {

        if (GetComponent<CraftingGridUI>() != null)
        {
            enabled = false;
            return;
        }
        Build();
    }

    private void OnEnable()
    {
        inventory.Changed += Refresh;
        if (hotbar != null) hotbar.SelectionChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        inventory.Changed -= Refresh;
        if (hotbar != null) hotbar.SelectionChanged -= Refresh;
    }

    private void Build()
    {
        rows = Mathf.CeilToInt(inventory.BackpackSize / (float)Columns);
        float step = slotSize + spacing;
        float contentW = Columns * step - spacing;
        float contentH = (rows + 1) * step - spacing + hotbarGap;
        float hintHeight = 0f;

        card = UITheme.MakePanel(transform, "BackpackCard", contentW + UITheme.Padding * 2f,
                                 contentH + hintHeight + UITheme.Padding * 2f);
        card.SetAsFirstSibling();
        if (cursorStack != null) cursorStack.AddSafeArea(card);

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

        if (hintText) hintText.enabled = false;
    }

    private void PlaceSlot(RectTransform parent, int inventoryIndex, int column, int row, float extraY, float step)
    {
        var slot = InventorySlotUI.Create(parent, slotSize, inventoryIndex, true);
        slot.BackpackOwner = this;
        slot.OnClick = OnSlotClicked;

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

    }

    private void OnSlotClicked(int index, bool rightClick)
    {
        if (!cursorStack) return;
        cursorStack.SetHeld(inventory.Interact(index, cursorStack.Held, rightClick));
    }
}
