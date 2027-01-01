using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InventorySlotUI : MonoBehaviour,
    IPointerClickHandler,
    IPointerEnterHandler,
    IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public Action<int, bool> OnClick;
    public Action<int> OnHover;

    public FurnacePanel Furnace { get; private set; }
    public bool IsStorage { get; private set; }
    public CraftingGridUI RecipeOwner { get; internal set; }
    public InventoryGridUI BackpackOwner { get; internal set; }
    private CraftingGridUI CraftPanel => RecipeOwner ? RecipeOwner : CraftingGridUI.Active;
    private readonly System.Collections.Generic.List<int> added = new();
    private readonly System.Collections.Generic.List<int> initial = new();
    private ItemStack expectedHand;
    private int endedFrame = -1;
    private PointerEventData.InputButton button;
    private ItemStack startStack;
    private readonly System.Collections.Generic.List<InventorySlotUI> path = new();
    private bool painting, one;
    private CraftingGridUI craft;
    private static InventorySlotUI owner;
    private bool flat;
    private Color normal, hover;
    private int pointer;
    private Vector2 previous;
    private readonly System.Collections.Generic.List<RaycastResult> hits = new();
    private static bool Shift => UnityEngine.InputSystem.Keyboard.current?.shiftKey.isPressed == true;

    public void ConfigureFurnace(FurnacePanel panel, bool storage)
    {
        Furnace = panel;
        IsStorage = storage;
        flat = true;
        border.enabled = selectFrame.enabled = false;
        normal = storage ? new Color32(58, 63, 69, 255) : new Color32(25, 29, 33, 255);
        hover = new Color32(83, 88, 94, 255);
        background.color = normal;
        fallbackText.fontSizeMax = 15;
        fallbackText.rectTransform.offsetMin = new Vector2(3, 15);
        fallbackText.rectTransform.offsetMax = new Vector2(-3, -14);
        hotkeyText.fontSize = 12;
        hotkeyText.color = new Color32(198, 203, 208, 255);
        countText.fontSize = 16;
        countText.outlineWidth = 0;
    }

    public int Index { get; private set; }

    private const int SelectedWidth = 5;

    private Image background;
    private Image border;
    private Image icon;
    private Image selectFrame;

    private TMP_Text countText;
    private TMP_Text hotkeyText;
    private TMP_Text fallbackText;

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

    private void Build(float size)
    {
        border = UITheme.AddBorder(
            transform,
            UITheme.SlotBorderWidth,
            UITheme.SlotBorder
        );

        border.raycastTarget = false;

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

        selectFrame = UITheme.MakeImage(
            transform,
            "Selected",
            UITheme.Frame(SelectedWidth),
            Color.white
        );

        UITheme.Stretch(selectFrame.rectTransform);

        selectFrame.raycastTarget = false;
    }

    public void SetStack(ItemStack stack)
    {

        bool hasItem = !stack.IsEmpty;
        Sprite itemIcon = hasItem ? ItemInfo.GetIcon(stack.type) : null;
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

    public void SetHotkey(string label)
    {
        hotkeyText.text = label;
    }

    public void SetSelected(bool value)
    {
        selectFrame.enabled = !flat && value;
    }

    public void HideBackground()
    {
        background.enabled = false;
        border.enabled = false;
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (owner || endedFrame == Time.frameCount || e.dragging || e.button == PointerEventData.InputButton.Middle) return;
        bool right = e.button == PointerEventData.InputButton.Right;
        if (Furnace) Furnace.CursorClick(this, right, Shift && !right);
        else if (CraftPanel && CraftPanel.Owns(this))
            CraftPanel.CursorClick(this, right, Shift && !right);
        else OnClick?.Invoke(Index, right);
    }

    public void OnPointerEnter(PointerEventData e)
    {
        background.color = flat ? hover : UITheme.SlotHover;

        OnHover?.Invoke(Index);
    }

    public void OnPointerExit(PointerEventData e)
    {
        background.color = flat ? normal : UITheme.SlotFill;

        OnHover?.Invoke(-1);
    }

    private void OnDisable()
    {
        CancelPaint();
        if (background == null) return;

        background.color = flat ? normal : UITheme.SlotFill;

        OnHover?.Invoke(-1);
    }

    private bool Live => Furnace ? Furnace.CanPaint : craft && craft.isActiveAndEnabled;
    private ItemStack Hand => Furnace ? Furnace.Held : craft.Held;
    private ItemStack ReadCell(InventorySlotUI cell) => Furnace ? Furnace.Read(cell) : craft.Read(cell);
    private int Capacity(InventorySlotUI cell) => Furnace ? Furnace.Room(cell, startStack.type) : craft.Room(cell, startStack.type);

    public void OnBeginDrag(PointerEventData e)
    {
        if (owner || e.button == PointerEventData.InputButton.Middle) return;
        craft = CraftPanel;
        if (!Live || (!Furnace && !craft.Owns(this)) || Hand.IsEmpty) return;
        e.eligibleForClick = false;
        previous = e.pressPosition;
        pointer = e.pointerId;
        owner = this;
        button = e.button;
        one = button == PointerEventData.InputButton.Right;
        startStack = expectedHand = Hand;
        if (Furnace && !IsStorage && FurnaceStation.IsStone(startStack.type))
            Furnace.SetFuelSweep(true);
        painting = true;
        Visit(this);
        Apply();
    }

    void Visit(InventorySlotUI cell)
    {
        if (!cell || !cell.isActiveAndEnabled || cell.Furnace != Furnace ||
            path.Count >= startStack.count || path.Contains(cell)) return;

        if (Furnace && cell.IsStorage != IsStorage) return;
        if (!Furnace && (cell.RecipeOwner != RecipeOwner || cell.BackpackOwner != BackpackOwner)) return;
        if (Capacity(cell) <= 0) return;
        path.Add(cell);
        initial.Add(ReadCell(cell).count);
        added.Add(0);
    }

    void Sweep(PointerEventData e)
    {
        var es = EventSystem.current;
        int steps = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(previous, e.position) / 6f), 1, 256);
        if (es && steps > 1 && path.Count < startStack.count)
        {
            var probe = new PointerEventData(es);
            for (int i = 1; i < steps && path.Count < startStack.count; i++)
            {
                probe.position = Vector2.Lerp(previous, e.position, i / (float)steps);
                es.RaycastAll(probe, hits);
                if (hits.Count > 0 && hits[0].gameObject)
                    Visit(hits[0].gameObject.GetComponentInParent<InventorySlotUI>());
            }
            hits.Clear();
        }
        previous = e.position;
        var hit = e.pointerCurrentRaycast.gameObject;
        if (hit) Visit(hit.GetComponentInParent<InventorySlotUI>());
    }

    void Apply()
    {
        if (!painting || path.Count == 0) return;
        if (!Live || !Same(Hand, expectedHand)) { CancelPaint(); return; }
        int share = one ? 1 : startStack.count / path.Count;
        var hand = Hand;
        for (int i = 0; i < path.Count; i++)
        {
            var cell = path[i];
            if (!cell || !cell.isActiveAndEnabled) { CancelPaint(); return; }
            var actual = ReadCell(cell);
            if (actual.count != initial[i] + added[i] || (!actual.IsEmpty && actual.type != startStack.type))
            { CancelPaint(); return; }
        }
        for (int i = 0; i < path.Count; i++)
        {
            int n = added[i] - share;
            if (n <= 0) continue;
            bool ok = Furnace ? Furnace.Reclaim(path[i], startStack.type, n) :
                craft.Reclaim(path[i], startStack.type, n);
            if (!ok) continue;
            added[i] -= n;
            hand = new ItemStack(startStack.type, hand.count + n);
        }
        for (int i = 0; i < path.Count && !hand.IsEmpty; i++)
        {
            int n = Mathf.Min(share - added[i], Capacity(path[i]));
            if (n <= 0) continue;
            int before = hand.count;
            if (Furnace) Furnace.Paint(path[i], ref hand, n);
            else craft.Paint(path[i], ref hand, n);
            added[i] += before - hand.count;
        }
        expectedHand = hand;
        if (!Same(Hand, hand))
        {
            if (Furnace) Furnace.SetHand(hand);
            else craft.SetHand(hand);
        }
    }

    static bool Same(ItemStack a, ItemStack b) =>
        a.count == b.count && (a.IsEmpty || a.type == b.type);

    public void OnDrag(PointerEventData e)
    {
        if (!painting || e.pointerId != pointer || e.button != button) return;
        if (!Live || !Same(Hand, expectedHand)) { CancelPaint(); return; }
        int before = path.Count;
        Sweep(e);
        if (before != path.Count) Apply();
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!painting || e.pointerId != pointer || e.button != button) return;
        OnDrag(e);
        CancelPaint();
    }

    private void CancelPaint()
    {
        if (!painting) return;
        endedFrame = Time.frameCount;
        if (Furnace && !IsStorage) Furnace.SetFuelSweep(false);
        painting = false;
        if (owner == this) owner = null;
        path.Clear();
        added.Clear();
        initial.Clear();
        hits.Clear();
    }

    void OnApplicationFocus(bool focus)
    {
        if (!focus) CancelPaint();
    }
}
