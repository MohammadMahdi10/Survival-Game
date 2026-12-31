using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Shared inventory slot used by the hotbar, inventory,
/// crafting grid, furnace and cursor stack.
public class InventorySlotUI : MonoBehaviour,
    IPointerClickHandler,
    IPointerEnterHandler,
    IPointerExitHandler
{
    public Action<int, bool> OnClick;
    public Action<int> OnHover;

    public int Index { get; private set; }

    private const int SelectedWidth = 5;

    private Image background;
    private Image border;
    private Image icon;
    private Image selectFrame;

    private TMP_Text countText;
    private TMP_Text hotkeyText;
    private TMP_Text fallbackText;

    /// Creates an inventory slot and its visual components.
    public static InventorySlotUI Create(
        Transform parent,
        float size,
        int index,
        bool interactive)
    {
        var go = new GameObject(
            "Slot " + index,
            typeof(RectTransform),
            typeof(Image),
            typeof(InventorySlotUI)
        );

        go.transform.SetParent(parent, false);

        var rt = (RectTransform)go.transform;

        rt.anchorMin = rt.anchorMax = rt.pivot =
            new Vector2(0f, 1f);

        rt.sizeDelta = new Vector2(size, size);

        var slot = go.GetComponent<InventorySlotUI>();

        slot.Index = index;

        slot.background = go.GetComponent<Image>();
        slot.background.color = UITheme.SlotFill;
        slot.background.raycastTarget = interactive;

        slot.Build(size);
        slot.SetStack(ItemStack.Empty);
        slot.SetSelected(false);

        return slot;
    }

    /// Creates the border, item icon, fallback name,
    /// stack count, hotkey and selection frame.
    private void Build(float size)
    {
        border = UITheme.AddBorder(
            transform,
            UITheme.SlotBorderWidth,
            UITheme.SlotBorder
        );

        border.raycastTarget = false;

        // Item icon
        icon = UITheme.MakeImage(
            transform,
            "Icon",
            null,
            Color.white
        );

        icon.preserveAspect = true;
        icon.raycastTarget = false;

        UITheme.Stretch(
            icon.rectTransform,
            size * 0.08f
        );

        // Fallback for items without assigned icons.
        fallbackText = UITheme.MakeText(
            transform,
            "FallbackName",
            size * 0.18f,
            UITheme.TextPrimary,
            TextAlignmentOptions.Center,
            FontStyles.Bold
        );

        fallbackText.enableAutoSizing = true;
        fallbackText.fontSizeMin = 8f;
        fallbackText.fontSizeMax = size * 0.18f;
        fallbackText.enableWordWrapping = true;
        fallbackText.raycastTarget = false;

        UITheme.Stretch(
            fallbackText.rectTransform,
            size * 0.12f
        );

        // Stack count
        countText = UITheme.MakeText(
            transform,
            "Count",
            size * 0.25f,
            Color.white,
            TextAlignmentOptions.BottomRight,
            FontStyles.Bold
        );

        UITheme.Stretch(
            countText.rectTransform,
            6f
        );

        countText.outlineWidth = 0.2f;
        countText.outlineColor = new Color32(0, 0, 0, 255);
        countText.raycastTarget = false;

        // Hotbar number
        hotkeyText = UITheme.MakeText(
            transform,
            "Hotkey",
            size * 0.2f,
            UITheme.TextPrimary,
            TextAlignmentOptions.TopLeft,
            FontStyles.Bold
        );

        UITheme.Stretch(
            hotkeyText.rectTransform,
            7f
        );

        hotkeyText.raycastTarget = false;

        // Selected slot frame
        selectFrame = UITheme.MakeImage(
            transform,
            "Selected",
            UITheme.Frame(SelectedWidth),
            Color.white
        );

        UITheme.Stretch(selectFrame.rectTransform);

        selectFrame.raycastTarget = false;
    }

    /// Displays an item stack and its quantity.
    /// Items without icons display their names instead.
    public void SetStack(ItemStack stack)
    {
        bool hasItem = !stack.IsEmpty;

        Sprite itemIcon = hasItem
            ? ItemInfo.GetIcon(stack.type)
            : null;

        bool hasIcon = itemIcon != null;

        icon.sprite = itemIcon;
        icon.enabled = hasItem && hasIcon;

        fallbackText.enabled = hasItem && !hasIcon;

        fallbackText.text = hasItem && !hasIcon
            ? ItemInfo.GetName(stack.type)
            : "";

        countText.text =
            hasItem && stack.count > 1
                ? stack.count.ToString()
                : "";
    }

    /// Sets the hotbar number.
    public void SetHotkey(string label)
    {
        hotkeyText.text = label;
    }

    /// Displays the selected hotbar slot frame.
    public void SetSelected(bool value)
    {
        selectFrame.enabled = value;
    }

    /// Hides the background when displaying
    /// an item carried by the cursor.
    public void HideBackground()
    {
        background.enabled = false;
        border.enabled = false;
    }

    /// Handles left-click and right-click interactions.
    public void OnPointerClick(PointerEventData e)
    {
        bool right =
            e.button == PointerEventData.InputButton.Right;

        if (e.button == PointerEventData.InputButton.Left || right)
        {
            OnClick?.Invoke(Index, right);
        }
    }

    /// Highlights the slot when hovered.
    public void OnPointerEnter(PointerEventData e)
    {
        background.color = UITheme.SlotHover;

        OnHover?.Invoke(Index);
    }

    /// Restores the normal slot appearance.
    public void OnPointerExit(PointerEventData e)
    {
        background.color = UITheme.SlotFill;

        OnHover?.Invoke(-1);
    }

    /// Clears hover state when the slot is hidden.
    private void OnDisable()
    {
        if (background == null) return;

        background.color = UITheme.SlotFill;

        OnHover?.Invoke(-1);
    }
}