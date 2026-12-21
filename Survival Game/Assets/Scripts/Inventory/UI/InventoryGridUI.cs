using TMPro;
using UnityEngine;

/// Draws the backpack with the hotbar row underneath and forwards clicks to the
/// inventory. Used by both the Inventory page and the Crafting page (which
/// needs the player's items on screen too). The cursor stack and all click rules
/// live elsewhere, so this script only draws slots and forwards clicks.
///
/// Everything sits on a glass card. On the Inventory page the card is centred
/// and titled; on the Crafting page it docks to the bottom so the crafting card
/// can sit above it.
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
    [Range(0f, 1f)] [SerializeField] private float verticalPosition = 0.5f;

    private InventorySlotUI[] slots;
    private RectTransform card;
    private int rows;
    private int hoveredIndex = -1;

    private void Awake() => Build();

    private void OnEnable()
    {
        inventory.Changed += Refresh;
        if (cursorStack != null) cursorStack.Changed += UpdateHint;
        if (hotbar != null) hotbar.SelectionChanged += Refresh;
        Refresh();
        PlayIntro();
    }

    private void OnDisable()
    {
        inventory.Changed -= Refresh;
        if (cursorStack != null) cursorStack.Changed -= UpdateHint;
        if (hotbar != null) hotbar.SelectionChanged -= Refresh;
    }

    /// Lays out the card, the backpack rows, then the hotbar row below a small gap.
    private void Build()
    {
        rows = Mathf.CeilToInt(inventory.BackpackSize / (float)Columns);
        float step = slotSize + spacing;
        float contentW = Columns * step - spacing;
        float contentH = (rows + 1) * step - spacing + hotbarGap;

        // On the crafting page the backpack docks to the bottom edge and has no title.
        bool docked = GetComponent<CraftingGridUI>() != null;
        float padSide = 34f;
        float padTop = docked ? 24f : 64f;
        float padBottom = hintText != null ? 68f : 28f;

        card = UITheme.MakeCard(transform, "BackpackCard", contentW + padSide * 2f,
                                contentH + padTop + padBottom, docked ? null : "Backpack");
        if (docked)
            UITheme.Anchor(card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                           new Vector2(0f, 20f), card.sizeDelta);
        else
            UITheme.Anchor(card, new Vector2(0.5f, verticalPosition), new Vector2(0.5f, 0.5f),
                           new Vector2(0f, (padTop - padBottom) * 0.5f), card.sizeDelta);
        card.SetAsFirstSibling();
        if (cursorStack != null) cursorStack.AddSafeArea(card);

        var root = new GameObject("Slots", typeof(RectTransform));
        root.transform.SetParent(card, false);
        var slotsRoot = (RectTransform)root.transform;
        UITheme.Anchor(slotsRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                       new Vector2(0f, (padBottom - padTop) * 0.5f), new Vector2(contentW, contentH));

        // A thin divider separates the backpack from the hotbar row.
        float dividerY = rows * step + (hotbarGap - spacing) * 0.5f;
        var line = UITheme.MakeImage(slotsRoot, "Divider", UITheme.White(), new Color(1f, 1f, 1f, 0.08f));
        UITheme.Anchor(line.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                       new Vector2(0f, -dividerY), new Vector2(contentW, 2f));

        slots = new InventorySlotUI[inventory.SlotCount];

        for (int i = 0; i < inventory.BackpackSize; i++)
            PlaceSlot(slotsRoot, GridInventory.HotbarSize + i, i % Columns, i / Columns, 0f, step);

        for (int i = 0; i < GridInventory.HotbarSize; i++)
        {
            PlaceSlot(slotsRoot, i, i, rows, hotbarGap, step);
            slots[i].SetHotkey((i + 1).ToString());
        }

        StyleHint(contentW, padBottom);
    }

    /// The hint moves into the card's footer and gets a quieter style.
    private void StyleHint(float width, float padBottom)
    {
        if (hintText == null) return;

        hintText.rectTransform.SetParent(card, false);
        UITheme.Anchor(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                       new Vector2(0f, padBottom * 0.5f), new Vector2(width, 40f));
        hintText.fontSize = 24f;
        hintText.fontStyle = FontStyles.Normal;
        hintText.alignment = TextAlignmentOptions.Center;
        hintText.color = UITheme.TextMuted;
        hintText.enableAutoSizing = false;
        hintText.enableWordWrapping = false;
        hintText.richText = true;
    }

    private void PlaceSlot(RectTransform parent, int inventoryIndex, int column, int row, float extraY, float step)
    {
        var slot = InventorySlotUI.Create(parent, slotSize, inventoryIndex, true);
        slot.OnClick = OnSlotClicked;
        slot.OnHover = OnSlotHover;
        ((RectTransform)slot.transform).anchoredPosition = new Vector2(column * step, -(row * step + extraY));
        slots[inventoryIndex] = slot;
    }

    /// The slots reveal themselves in a quick diagonal cascade whenever the page opens.
    private void PlayIntro()
    {
        for (int i = 0; i < inventory.BackpackSize; i++)
            slots[GridInventory.HotbarSize + i].PlayIntro(0.025f * (i % Columns) + 0.035f * (i / Columns));

        for (int i = 0; i < GridInventory.HotbarSize; i++)
            slots[i].PlayIntro(0.025f * i + 0.035f * rows + 0.03f);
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
        if (cursorStack == null) return;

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

    private static string Highlight(string text)
        => "<color=#" + ColorUtility.ToHtmlStringRGB(UITheme.Accent) + ">" + text + "</color>";

    private void UpdateHint()
    {
        if (hintText == null || cursorStack == null) return;

        ItemStack held = cursorStack.Held;
        if (!held.IsEmpty)
            hintText.text = "Holding " + Highlight(held.count + "x " + ItemInfo.GetName(held.type)) +
                            "   |   Click: place   |   Right-click: place one   |   Click outside: drop";
        else if (hoveredIndex >= 0 && !inventory.GetSlot(hoveredIndex).IsEmpty)
            hintText.text = Highlight(ItemInfo.GetName(inventory.GetSlot(hoveredIndex).type)) +
                            "   |   Click: pick up   |   Right-click: inspect";
        else
            hintText.text = "Click an item to pick it up";
    }
}
