using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// Draws the crafting grid and output slot, and the preview text. Players
/// have to discover recipes by experimenting, so the preview shows what a
/// combination makes and its stats before they commit to crafting.
///
/// The grid sits on its own glass card (beside the backpack on the Inventory page), with an arrow
/// pointing at a larger output slot. The output slot pulses gold while a valid,
/// discovered recipe is in the grid.
public class CraftingGridUI : MonoBehaviour
{
    [SerializeField] private CraftingGrid grid;
    [SerializeField] private CursorStack cursorStack;
    [SerializeField] private GridInventory inventory;
    [SerializeField] private WeaponStats weaponStats;   // optional: for the stats preview
    [SerializeField] private TMP_Text previewText;
    [SerializeField] private float slotSize = 90f;
    [SerializeField] private float spacing = 8f;
    [SerializeField] private float outputGap = 120f;

    private InventorySlotUI[] gridSlots;
    private InventorySlotUI outputSlot;
    private Image[] arrowParts;
    private bool quitting;

    /// Builds the crafting card and its slots in code, so no scene setup is needed.
    private void Awake() => Build();

    /// Remembers the game is closing, so OnDisable does not try to hand items back mid-shutdown.
    private void OnApplicationQuit() => quitting = true;

    /// Listens for grid changes, redraws, and plays the slot pop-in each time the page opens.
    private void OnEnable()
    {
        grid.Changed += Refresh;
        Refresh();

        for (int i = 0; i < gridSlots.Length; i++)
            gridSlots[i].PlayIntro(0.025f * ((i % CraftingGrid.Size) + (i / CraftingGrid.Size)));
        outputSlot.PlayIntro(0.18f);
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

    /// Creates the card, the slot grid, the arrow and the output slot, and wires up their clicks.
    /// Right-click inspects an item; left-click moves it; clicking the output crafts.
    private void Build()
    {
        float step = slotSize + spacing;
        int size = CraftingGrid.Size;
        float gridSize = size * step - spacing;
        float outputSize = slotSize * 1.25f;
        float contentW = gridSize + outputGap + outputSize;
        float contentH = gridSize;

        const float padSide = 36f, padTop = 64f, padBottom = 76f;
        var card = UITheme.MakeCard(transform, "CraftingCard", contentW + padSide * 2f,
                                    contentH + padTop + padBottom, "Crafting");
        UITheme.Anchor(card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                       new Vector2(0f, -18f), card.sizeDelta);
        card.SetAsFirstSibling();
        cursorStack.AddSafeArea(card);

        var areaGo = new GameObject("CraftingArea", typeof(RectTransform));
        areaGo.transform.SetParent(card, false);
        var area = (RectTransform)areaGo.transform;
        UITheme.Anchor(area, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                       new Vector2(0f, (padBottom - padTop) * 0.5f), new Vector2(contentW, contentH));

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

        BuildArrow(area, gridSize + outputGap * 0.5f, -contentH * 0.5f);

        // The output sits level with the middle row, and is a little larger. Clicking it crafts.
        outputSlot = InventorySlotUI.Create(area, outputSize, -2, true);
        outputSlot.OnClick = (_, right) =>
        {
            if (right && cursorStack.Held.IsEmpty)
            {
                ItemInspectPopup.Show(grid.Output, (RectTransform)outputSlot.transform);
                return;
            }

            ItemStack before = cursorStack.Held;
            ItemStack after = grid.TakeOutput(before);
            cursorStack.SetHeld(after);
            if (after.count != before.count || after.type != before.type) outputSlot.Punch();
        };
        ((RectTransform)outputSlot.transform).anchoredPosition =
            new Vector2(gridSize + outputGap, -(contentH - outputSize) * 0.5f);

        StylePreview(card, contentW, padBottom);
    }

    /// A simple right-pointing arrow made of rounded bars.
    private void BuildArrow(RectTransform parent, float centreX, float centreY)
    {
        Sprite bar = UITheme.Rounded(4);
        Color colour = new Color(UITheme.TextMuted.r, UITheme.TextMuted.g, UITheme.TextMuted.b, 0.55f);

        var shaft = UITheme.MakeImage(parent, "ArrowShaft", bar, colour);
        UITheme.Anchor(shaft.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                       new Vector2(centreX - 6f, centreY), new Vector2(48f, 9f));

        var upper = UITheme.MakeImage(parent, "ArrowUpper", bar, colour);
        UITheme.Anchor(upper.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 0.5f),
                       new Vector2(centreX + 20f, centreY), new Vector2(24f, 9f));
        upper.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -40f);

        var lower = UITheme.MakeImage(parent, "ArrowLower", bar, colour);
        UITheme.Anchor(lower.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 0.5f),
                       new Vector2(centreX + 20f, centreY), new Vector2(24f, 9f));
        lower.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 40f);

        arrowParts = new[] { shaft, upper, lower };
    }

    /// The preview moves into the card's footer.
    private void StylePreview(RectTransform card, float width, float padBottom)
    {
        if (previewText == null) return;

        previewText.rectTransform.SetParent(card, false);
        UITheme.Anchor(previewText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                       new Vector2(0f, padBottom * 0.5f), new Vector2(width + 40f, 48f));
        previewText.alignment = TextAlignmentOptions.Center;
        previewText.fontStyle = FontStyles.Normal;
        previewText.enableAutoSizing = true;
        previewText.fontSizeMin = 16f;
        previewText.fontSizeMax = 26f;
        previewText.enableWordWrapping = false;
        previewText.richText = true;
    }

    /// Redraws every slot, the arrow colour and the preview from the crafting grid.
    private void Refresh()
    {
        for (int i = 0; i < gridSlots.Length; i++)
            gridSlots[i].SetStack(grid.GetSlot(i));

        outputSlot.SetStack(grid.Output);
        bool ready = !grid.Output.IsEmpty;
        outputSlot.SetHighlight(ready);

        if (arrowParts != null)
        {
            Color c = ready ? UITheme.Accent : new Color(UITheme.TextMuted.r, UITheme.TextMuted.g, UITheme.TextMuted.b, 0.55f);
            foreach (var part in arrowParts) part.color = c;
        }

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
            previewText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(UITheme.Accent) + ">" +
                               ItemInfo.GetName(match.result) + "</color>" + StatsLine(match.result);
        }
    }

    /// Weapon stats come from WeaponStats, the single source of truth for combat,
    /// so the preview can never disagree with what the sword actually does.
    private string StatsLine(ItemType item)
    {
        if (weaponStats == null) return "";
        WeaponData data = weaponStats.GetStats(item);
        if (data == null) return "";

        return "   |   Damage " + data.damageMultiplier + "   |   " + data.damageType +
               "   |   Range " + data.damageRange;
    }
}
