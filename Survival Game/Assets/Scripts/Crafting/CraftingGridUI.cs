using TMPro;
using UnityEngine;

/// Draws the crafting grid, result slot and recipe preview.
/// Supports building materials, multiple crafting outputs and weapon statistics.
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

    /// Builds the crafting interface.
    private void Awake() => Build();

    private void OnApplicationQuit() => quitting = true;

    /// Refreshes the crafting interface whenever the grid changes.
    private void OnEnable()
    {
        grid.Changed += Refresh;
        Refresh();
    }

    /// Returns unused crafting ingredients to the inventory.
    private void OnDisable()
    {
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

    /// Creates the crafting panel, ingredient slots, arrow and output slot.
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

            slot.OnClick = (_, right) =>
            {
                if (right && cursorStack.Held.IsEmpty)
                {
                    ItemInspectPopup.Show(
                        grid.GetSlot(index),
                        (RectTransform)slot.transform
                    );

                    return;
                }

                cursorStack.SetHeld(
                    grid.Click(index, cursorStack.Held, right)
                );
            };

            ((RectTransform)slot.transform).anchoredPosition =
                new Vector2(
                    (i % size) * step,
                    -(i / size) * step
                );

            gridSlots[i] = slot;
        }

        // Crafting arrow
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

        // Crafting output
        outputSlot = InventorySlotUI.Create(
            area,
            slotSize,
            -2,
            true
        );

        outputSlot.OnClick = (_, right) =>
        {
            if (right && cursorStack.Held.IsEmpty)
            {
                ItemInspectPopup.Show(
                    grid.Output,
                    (RectTransform)outputSlot.transform
                );

                return;
            }

            cursorStack.SetHeld(
                grid.TakeOutput(cursorStack.Held)
            );
        };

        ((RectTransform)outputSlot.transform).anchoredPosition =
            new Vector2(
                gridSize + OutputGap,
                -(gridSize - slotSize) * 0.5f
            );

        StylePreview(area, contentW, gridSize);
    }

    /// Positions and styles the recipe preview underneath the crafting grid.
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

    /// Redraws the crafting grid and output.
    private void Refresh()
    {
        for (int i = 0; i < gridSlots.Length; i++)
        {
            gridSlots[i].SetStack(grid.GetSlot(i));
        }

        outputSlot.SetStack(grid.Output);

        UpdatePreview();
    }

    /// Displays recipe information, output quantities and relevant statistics.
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

    /// Returns weapon statistics when applicable.
    private string StatsLine(ItemType item)
    {
        if (weaponStats == null) return "";

        WeaponData data = weaponStats.GetStats(item);

        if (data == null) return "";

        return "\nDamage " + data.damageMultiplier +
               ", range " + data.damageRange +
               ", " + data.damageType.ToString().ToLowerInvariant();
    }
}