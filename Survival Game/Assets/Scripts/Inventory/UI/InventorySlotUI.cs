using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// One visual inventory slot. The HUD hotbar, the inventory menu, the crafting
/// grid and the carried cursor stack all share this one definition of what a slot
/// looks like: a bordered square with an icon, a stack count and an optional hotkey
/// number. It lightens under the pointer and gets a thick white frame when selected.
public class InventorySlotUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    /// Set by whoever owns the slot. The slot only reports clicks and hovers,
    /// it never edits the inventory itself.
    public Action<int, bool> OnClick;   // (slot index, was it a right click)
    public Action<int> OnHover;         // slot index, or -1 when the pointer leaves

    public int Index { get; private set; }

    private const int SelectedWidth = 5;

    private Image background;
    private Image border;
    private Image icon;
    private Image selectFrame;
    private TMP_Text countText;
    private TMP_Text hotkeyText;

    /// Builds a slot. Non-interactive slots (the HUD hotbar, the cursor stack)
    /// don't block raycasts, so they never steal clicks from the menu beneath.
    public static InventorySlotUI Create(Transform parent, float size, int index, bool interactive)
    {
        var go = new GameObject("Slot " + index, typeof(RectTransform), typeof(Image), typeof(InventorySlotUI));
        go.transform.SetParent(parent, false);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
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

    /// Creates the parts drawn on top of the background: border, icon, count, hotkey and selection frame.
    private void Build(float size)
    {
        border = UITheme.AddBorder(transform, UITheme.SlotBorderWidth, UITheme.SlotBorder);

        icon = UITheme.MakeImage(transform, "Icon", null, Color.white);
        icon.preserveAspect = true;
        UITheme.Stretch(icon.rectTransform, size * 0.08f);

        // The dark outline keeps the number readable on top of light icons.
        countText = UITheme.MakeText(transform, "Count", size * 0.25f, Color.white,
                                     TextAlignmentOptions.BottomRight, FontStyles.Bold);
        UITheme.Stretch(countText.rectTransform, 6f);
        countText.outlineWidth = 0.2f;
        countText.outlineColor = new Color32(0, 0, 0, 255);

        hotkeyText = UITheme.MakeText(transform, "Hotkey", size * 0.2f, UITheme.TextPrimary,
                                      TextAlignmentOptions.TopLeft, FontStyles.Bold);
        UITheme.Stretch(hotkeyText.rectTransform, 7f);

        selectFrame = UITheme.MakeImage(transform, "Selected", UITheme.Frame(SelectedWidth), Color.white);
        UITheme.Stretch(selectFrame.rectTransform);
    }

    /// Shows a stack, or an empty slot.
    public void SetStack(ItemStack stack)
    {
        bool has = !stack.IsEmpty;
        icon.enabled = has;
        if (has) icon.sprite = ItemInfo.GetIcon(stack.type);
        countText.text = has && stack.count > 1 ? stack.count.ToString() : "";
    }

    /// Sets the small number shown in the corner (hotbar slots only).
    public void SetHotkey(string label) => hotkeyText.text = label;

    /// Marks the slot as the held hotbar slot with a thick white frame.
    public void SetSelected(bool value) => selectFrame.enabled = value;

    /// Leaves only the icon and count, for the stack carried on the cursor.
    public void HideBackground()
    {
        background.enabled = false;
        border.enabled = false;
    }

    /// Reports left and right clicks to whoever owns the slot.
    public void OnPointerClick(PointerEventData e)
    {
        bool right = e.button == PointerEventData.InputButton.Right;
        if (e.button == PointerEventData.InputButton.Left || right)
            OnClick?.Invoke(Index, right);
    }

    /// Hover starts: lightens the slot and tells the owner which slot it is.
    public void OnPointerEnter(PointerEventData e)
    {
        background.color = UITheme.SlotHover;
        OnHover?.Invoke(Index);
    }

    /// Hover ends: returns to normal and tells the owner (-1 means no slot).
    public void OnPointerExit(PointerEventData e)
    {
        background.color = UITheme.SlotFill;
        OnHover?.Invoke(-1);
    }

    // A slot hidden while hovered never receives an exit event, so clear it here.
    private void OnDisable()
    {
        if (background == null) return;
        background.color = UITheme.SlotFill;
        OnHover?.Invoke(-1);
    }
}
