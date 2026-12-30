using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// One visual inventory slot: background, item colour tile, name, stack count
/// and an optional hotkey number. It is built from hotbar HUD, the
/// inventory menu and the cursor stack all share one definition of what a slot
/// looks like, instead of three hand-made copies which are all the same.
public class InventorySlotUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    private static readonly Color NormalColour = new Color(0.12f, 0.12f, 0.12f, 0.85f);
    private static readonly Color HoverColour = new Color(0.3f, 0.3f, 0.3f, 0.9f);
    private static readonly Color SelectedColour = new Color(0.95f, 0.75f, 0.2f, 0.95f);

    /// Set by whoever owns the slot. The slot only reports clicks and hovers,
    /// it never edits the inventory itself.
    public Action<int, bool> OnClick;   // (slot index, was it a right click)
    public Action<int> OnHover;         // slot index, or -1 when the pointer leaves

    public int Index { get; private set; }

    private Image background;
    private Image itemImage;
    private TMP_Text nameText;
    private TMP_Text countText;
    private TMP_Text hotkeyText;
    private bool hovered;
    private bool selected;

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
        slot.background.raycastTarget = interactive;

        float inset = size * 0.12f;
        slot.itemImage = MakeImage(go.transform, "Item", inset);

        slot.nameText = MakeText(go.transform, "Name", inset, TextAlignmentOptions.Center);
        slot.nameText.enableAutoSizing = true;
        slot.nameText.fontSizeMin = 8;
        slot.nameText.fontSizeMax = size * 0.2f;
        slot.nameText.enableWordWrapping = true;

        slot.countText = MakeText(go.transform, "Count", 4f, TextAlignmentOptions.BottomRight);
        slot.countText.fontSize = size * 0.28f;
        slot.countText.fontStyle = FontStyles.Bold;
        slot.countText.outlineWidth = 0.3f;
        slot.countText.outlineColor = Color.black;

        slot.hotkeyText = MakeText(go.transform, "Hotkey", 4f, TextAlignmentOptions.TopLeft);
        slot.hotkeyText.fontSize = size * 0.35f;

        slot.SetStack(ItemStack.Empty);
        slot.RefreshBackground();
        return slot;
    }

    private static Image MakeImage(Transform parent, string name, float inset)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Stretch((RectTransform)go.transform, inset);
        var image = go.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text MakeText(Transform parent, string name, float inset, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        Stretch((RectTransform)go.transform, inset);
        var text = go.GetComponent<TextMeshProUGUI>();
        text.alignment = align;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    /// Shows a stack, or an empty slot.
    public void SetStack(ItemStack stack)
    {
        bool has = !stack.IsEmpty;
        itemImage.enabled = has;
        nameText.text = has ? ItemInfo.GetName(stack.type) : "";
        countText.text = has && stack.count > 1 ? stack.count.ToString() : "";

        if (!has) return;

        Color c = ItemInfo.GetColor(stack.type);
        itemImage.color = c;

        // Black or white text, whichever contrasts with the item's colour.
        float luminance = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
        nameText.color = luminance > 0.55f ? Color.black : Color.white;
    }

    public void SetHotkey(string label) => hotkeyText.text = label;

    public void SetSelected(bool value)
    {
        selected = value;
        RefreshBackground();
    }

    private void RefreshBackground()
        => background.color = selected ? SelectedColour : hovered ? HoverColour : NormalColour;

    public void OnPointerClick(PointerEventData e)
    {
        bool right = e.button == PointerEventData.InputButton.Right;
        if (e.button == PointerEventData.InputButton.Left || right)
            OnClick?.Invoke(Index, right);
    }

    public void OnPointerEnter(PointerEventData e)
    {
        hovered = true;
        RefreshBackground();
        OnHover?.Invoke(Index);
    }

    public void OnPointerExit(PointerEventData e)
    {
        hovered = false;
        RefreshBackground();
        OnHover?.Invoke(-1);
    }

    // A slot hidden while hovered never receives an exit event, so clear it here.
    private void OnDisable()
    {
        hovered = false;
        RefreshBackground();
    }
}