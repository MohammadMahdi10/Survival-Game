using TMPro;
using UnityEngine;

/// Draws the crafting grid and output slot, and the preview text. Players
/// have to discover recipes by experimenting, so the preview shows what a
/// combination makes and its stats before they commit to crafting.
///
/// MenuTabs places this panel beside the backpack on the Inventory page. The result
/// slot stays empty until a valid, discovered recipe is in the grid.
public class CraftingGridUI : MonoBehaviour
{
    [SerializeField] private CraftingGrid grid;
    [SerializeField] private CursorStack cursorStack;
    [SerializeField] private GridInventory inventory;
    [SerializeField] private WeaponStats weaponStats;   // optional: for the stats preview
    [SerializeField] private TMP_Text previewText;
    [SerializeField] private float slotSize = 90f;
    [SerializeField] private float spacing = 8f;

    private const float OutputGap = 72f;   // room for the arrow between the grid and the result
    private const float PreviewHeight = 100f;

    private InventorySlotUI[] gridSlots;
    private InventorySlotUI outputSlot;
    private bool quitting;

    /// Builds the crafting panel and its slots in code, so no scene setup is needed.
    private void Awake() => Build();

    /// Remembers the game is closing, so OnDisable does not try to hand items back mid-shutdown.
    private void OnApplicationQuit() => quitting = true;

    /// Listens for grid changes and redraws each time the page opens.
    private void OnEnable()
    {
        grid.Changed += Refresh;
        Refresh();
    }

    /// Items left in the grid when the page closes go back to the inventory,
    /// or onto the ground if it is full, so nothing is lost by switching tabs.
    private void OnDisable()
    {
        grid.Changed -= Refresh;
        if (quitting) return;

        foreach (var stack in grid.TakeAll())
            if (!inventory.TryAddItem(stack.type, stack.count))
                cursorStack.DropItems(stack.type, stack.count);
    }

    /// Creates the panel, the slot grid, the arrow and the output slot, and wires up their clicks.
    /// Right-click inspects an item; left-click moves it; clicking the output crafts.
    private void Build()
    {
        float step = slotSize + spacing;
        int size = CraftingGrid.Size;
        float gridSize = size * step - spacing;
        float contentW = gridSize + OutputGap + slotSize;

        // MenuTabs stretches this panel to the backpack's height, so everything is placed from the top.
        var card = UITheme.MakePanel(transform, "CraftingCard", contentW + UITheme.Padding * 2f,
                                     gridSize + PreviewHeight + UITheme.Padding * 2f);
        card.SetAsFirstSibling();
        cursorStack.AddSafeArea(card);

        var areaGo = new GameObject("CraftingArea", typeof(RectTransform));
        areaGo.transform.SetParent(card, false);
        var area = (RectTransform)areaGo.transform;
        UITheme.Anchor(area, new Vector2(0f, 1f), new Vector2(0f, 1f),
                       new Vector2(UITheme.Padding, -UITheme.Padding), new Vector2(contentW, gridSize));

        gridSlots = new InventorySlotUI[size * size];
        for (int i = 0; i < gridSlots.Length; i++)
        {
            int index = i;
            var slot = InventorySlotUI.Create(area, slotSize, index, true);
            slot.OnClick = (_, right) =>
            {
                if (right && cursorStack.Held.IsEmpty)
                {
                    ItemInspectPopup.Show(grid.GetSlot(index), (RectTransform)slot.transform);
                    return;
                }
                cursorStack.SetHeld(grid.Click(index, cursorStack.Held, right));
            };
            ((RectTransform)slot.transform).anchoredPosition =
                new Vector2((i % size) * step, -(i / size) * step);
            gridSlots[i] = slot;
        }

        var arrow = UITheme.MakeImage(area, "Arrow", UITheme.Triangle(), UITheme.TextPrimary);
        UITheme.Anchor(arrow.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                       new Vector2(gridSize + OutputGap * 0.5f, -gridSize * 0.5f), new Vector2(28f, 28f));

        // The output sits level with the middle row. Clicking it crafts.
        outputSlot = InventorySlotUI.Create(area, slotSize, -2, true);
        outputSlot.OnClick = (_, right) =>
        {
            if (right && cursorStack.Held.IsEmpty)
            {
                ItemInspectPopup.Show(grid.Output, (RectTransform)outputSlot.transform);
                return;
            }

            cursorStack.SetHeld(grid.TakeOutput(cursorStack.Held));
        };
        ((RectTransform)outputSlot.transform).anchoredPosition =
            new Vector2(gridSize + OutputGap, -(gridSize - slotSize) * 0.5f);

        StylePreview(area, contentW, gridSize);
    }

    /// Moves the preview under the grid, in line with its left edge.
    private void StylePreview(RectTransform area, float width, float gridSize)
    {
        if (previewText == null) return;

        previewText.rectTransform.SetParent(area, false);
        UITheme.Anchor(previewText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                       new Vector2(0f, -gridSize - 24f), new Vector2(width, PreviewHeight - 24f));
        previewText.alignment = TextAlignmentOptions.TopLeft;
        previewText.fontStyle = FontStyles.Normal;
        previewText.fontSize = 24f;
        previewText.enableAutoSizing = false;
        previewText.enableWordWrapping = true;
        previewText.richText = true;
    }

    /// Redraws every slot and the preview from the crafting grid.
    private void Refresh()
    {
        for (int i = 0; i < gridSlots.Length; i++)
            gridSlots[i].SetStack(grid.GetSlot(i));

        outputSlot.SetStack(grid.Output);
        UpdatePreview();
    }

    /// Writes the hint under the grid: what the combination makes, or why it makes nothing.
    private void UpdatePreview()
    {
        if (previewText == null) return;

        CraftingRecipe match = grid.Match;
        previewText.color = UITheme.TextMuted;

        if (grid.IsEmpty)
            previewText.text = "Place items in the grid to craft";
        else if (match == null)
            previewText.text = "No recipe for this combination";
        else if (grid.Output.IsEmpty)
            previewText.text = "Recipe not discovered yet";
        else
        {
            previewText.color = UITheme.TextPrimary;
            previewText.text = "<b>" + ItemInfo.GetName(match.result) + "</b>" + StatsLine(match.result);
        }
    }

    /// Weapon stats come from WeaponStats, the single source of truth for combat,
    /// so the preview can never disagree with what the sword actually does.
    private string StatsLine(ItemType item)
    {
        if (weaponStats == null) return "";
        WeaponData data = weaponStats.GetStats(item);
        if (data == null) return "";

        return "\nDamage " + data.damageMultiplier + ", range " + data.damageRange +
               ", " + data.damageType.ToString().ToLowerInvariant();
    }
}
