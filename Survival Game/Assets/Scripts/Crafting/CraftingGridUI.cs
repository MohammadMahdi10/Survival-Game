using TMPro;
using UnityEngine;

public class CraftingGridUI : MonoBehaviour
{
    [SerializeField] private CraftingGrid grid;
    [SerializeField] private CursorStack cursorStack;
    [SerializeField] private GridInventory inventory;
    [SerializeField] private WeaponStats weaponStats;
    [SerializeField] private TMP_Text previewText;
    [SerializeField] private float slotSize = 90f;
    [SerializeField] private float spacing = 8f;

    private const float OutputGap = 72f;
    private const float PreviewHeight = 100f;

    private InventorySlotUI[] gridSlots;
    private InventorySlotUI outputSlot;
    private bool quitting;
    public static CraftingGridUI Active { get; private set; }

    private void Awake() => Build();

    private void OnApplicationQuit() => quitting = true;

    private void OnEnable()
    {
        Active = this;
        grid.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (Active == this) Active = null;
        grid.Changed -= Refresh;

        if (quitting) return;

        foreach (var stack in grid.TakeAll())
        {
            if (!inventory.TryAddItem(stack.type, stack.count))
            {
                cursorStack.DropItems(stack.type, stack.count);
            }
        }
    }

    private void Build()
    {
        float step = slotSize + spacing;
        int size = CraftingGrid.Size;

        float gridSize = size * step - spacing;
        float contentW = gridSize + OutputGap + slotSize;

        var card = UITheme.MakePanel(
            transform,
            "CraftingCard",
            contentW + UITheme.Padding * 2f,
            gridSize + PreviewHeight + UITheme.Padding * 2f
        );

        card.SetAsFirstSibling();
        cursorStack.AddSafeArea(card);

        var areaGo = new GameObject(
            "CraftingArea",
            typeof(RectTransform)
        );

        areaGo.transform.SetParent(card, false);

        var area = (RectTransform)areaGo.transform;

        UITheme.Anchor(
            area,
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(UITheme.Padding, -UITheme.Padding),
            new Vector2(contentW, gridSize)
        );

        gridSlots = new InventorySlotUI[size * size];

        for (int i = 0; i < gridSlots.Length; i++)
        {
            int index = i;

            var slot = InventorySlotUI.Create(
                area,
                slotSize,
                index,
                true
            );

            slot.RecipeOwner = this;
            slot.OnClick = (_, right) => CursorClick(slot, right, false);

            ((RectTransform)slot.transform).anchoredPosition =
                new Vector2(
                    (i % size) * step,
                    -(i / size) * step
                );

            gridSlots[i] = slot;
        }

        var arrow = UITheme.MakeImage(
            area,
            "Arrow",
            UITheme.Triangle(),
            UITheme.TextPrimary
        );

        UITheme.Anchor(
            arrow.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(0.5f, 0.5f),
            new Vector2(
                gridSize + OutputGap * 0.5f,
                -gridSize * 0.5f
            ),
            new Vector2(28f, 28f)
        );

        outputSlot = InventorySlotUI.Create(
            area,
            slotSize,
            -2,
            true
        );

        outputSlot.RecipeOwner = this;
        outputSlot.OnClick = (_, right) => CursorClick(outputSlot, right, false);

        ((RectTransform)outputSlot.transform).anchoredPosition =
            new Vector2(
                gridSize + OutputGap,
                -(gridSize - slotSize) * 0.5f
            );

        StylePreview(area, contentW, gridSize);
    }

    private void StylePreview(
        RectTransform area,
        float width,
        float gridSize)
    {
        if (previewText == null) return;

        previewText.rectTransform.SetParent(area, false);

        UITheme.Anchor(
            previewText.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(0f, -gridSize - 24f),
            new Vector2(width, PreviewHeight - 24f)
        );

        previewText.alignment = TextAlignmentOptions.TopLeft;
        previewText.fontStyle = FontStyles.Normal;
        previewText.fontSize = 24f;
        previewText.enableAutoSizing = false;
        previewText.enableWordWrapping = true;
        previewText.richText = true;
    }

    private void Refresh()
    {
        for (int i = 0; i < gridSlots.Length; i++)
        {
            gridSlots[i].SetStack(grid.GetSlot(i));
        }

        outputSlot.SetStack(grid.Output);

        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (previewText == null) return;

        CraftingRecipe match = grid.Match;

        previewText.color = UITheme.TextMuted;

        if (grid.IsEmpty)
        {
            previewText.text =
                "Place items in the grid to craft";
        }
        else if (match == null)
        {
            previewText.text =
                "No recipe for this combination";
        }
        else if (grid.Output.IsEmpty)
        {
            previewText.text =
                "Recipe not discovered yet";
        }
        else
        {
            previewText.color = UITheme.TextPrimary;

            string itemName = ItemInfo.GetName(match.result);

            string quantity = match.resultCount > 1
                ? " × " + match.resultCount
                : "";

            string stats = ItemInfo.IsBuildingPiece(match.result)
                ? ""
                : StatsLine(match.result);

            previewText.text =
                "<b>" + itemName + "</b>" +
                quantity +
                stats;
        }
    }

    private string StatsLine(ItemType item)
    {
        if (weaponStats == null) return "";

        WeaponData data = weaponStats.GetStats(item);

        if (data == null) return "";

        return "\nDamage " + data.damageMultiplier +
               ", range " + data.damageRange +
               ", " + data.damageType.ToString().ToLowerInvariant();
    }

    public bool IsRecipeCell(InventorySlotUI cell) =>
        gridSlots != null && System.Array.IndexOf(gridSlots, cell) >= 0;

    public bool Owns(InventorySlotUI cell)
    {
        if (!cell || !isActiveAndEnabled || cell.Furnace) return false;
        if (cell == outputSlot || IsRecipeCell(cell)) return true;
        return cell.BackpackOwner && cell.BackpackOwner.isActiveAndEnabled &&
            cell.BackpackOwner.Uses(inventory, cursorStack) && cell.Index >= 0 && cell.Index < inventory.SlotCount;
    }

    public ItemStack Held => cursorStack.Held;
    public void SetHand(ItemStack hand) => cursorStack.SetHeld(hand);

    public ItemStack Read(InventorySlotUI cell)
    {
        if (cell == outputSlot) return grid.Output;
        if (IsRecipeCell(cell)) return grid.GetSlot(cell.Index);
        return inventory.GetSlot(cell.Index);
    }

    public int Room(InventorySlotUI cell, ItemType type)
    {
        if (!Owns(cell) || cell == outputSlot) return 0;
        var item = Read(cell);
        return !item.IsEmpty && item.type != type ? 0 : ItemInfo.MaxStack(type) - item.count;
    }

    public void Paint(InventorySlotUI cell, ref ItemStack hand, int n)
    {
        if (Room(cell, hand.type) <= 0) return;
        if (IsRecipeCell(cell)) grid.PlaceHeld(cell.Index, ref hand, n);
        else inventory.PlaceHeld(cell.Index, ref hand, n);
    }

    public bool Reclaim(InventorySlotUI cell, ItemType type, int n)
    {
        if (!Owns(cell) || cell == outputSlot) return false;
        return IsRecipeCell(cell) ? grid.TakePaint(cell.Index, type, n) : inventory.TakeAmount(cell.Index, type, n);
    }

    public void CursorClick(InventorySlotUI cell, bool right, bool shift)
    {
        if (!Owns(cell)) return;
        if (shift)
        {
            if (cell == outputSlot) grid.CraftToBag(inventory, -1, true);
            else if (IsRecipeCell(cell)) grid.ToBag(inventory, cell.Index, -1, false);
            else inventory.QuickRow(cell.Index);
            return;
        }
        if (cell == outputSlot) SetHand(grid.TakeOutput(Held));
        else if (IsRecipeCell(cell)) SetHand(grid.Click(cell.Index, Held, right));
        else SetHand(inventory.Interact(cell.Index, Held, right));
    }
}
