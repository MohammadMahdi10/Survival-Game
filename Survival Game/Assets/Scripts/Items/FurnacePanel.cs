using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class FurnacePanel : MonoBehaviour
{
    [SerializeField] InventoryToggle inventoryToggle;
    [SerializeField] PlayerMovement movement;
    [SerializeField] MonoBehaviour mouseLook;
    [Tooltip("Optional scripts that handle attacking, interaction or independently reading the mouse.")]
    [SerializeField] MonoBehaviour[] suspendWhileOpen;
    readonly List<MonoBehaviour> paused = new();
    FurnaceStation station;
    StorageChest chest;
    bool chestLayout;
    GridInventory bag;
    GameObject screen;
    RectTransform card;
    InventorySlotUI[] storage, slots;
    ItemStack hand;
    InventorySlotUI carried;
    TMP_Text timer;
    Image progress, fuel;
    int shown = -1, tenth = -1;
    CursorLockMode oldLock;
    bool oldVisible;
    int closedFrame = -1;
    public event System.Action InteractionMotion;
    public bool IsOpen => screen && screen.activeSelf;
    public bool CanPaint => IsOpen && bag && (station || chest);
    public bool BlocksBuilding => IsOpen || Time.frameCount == closedFrame;
    static Color Gold => new Color32(255, 187, 93, 255);
    static Color Quiet => new Color32(193, 200, 208, 255);
    static Color Surface => new Color32(38, 43, 49, 255);
    static Color Track => new Color32(22, 26, 30, 255);

    void Pause(MonoBehaviour script)
    {
        if (!script || script == this || !script.enabled || script is GridBuilder) return;
        paused.Add(script);
        script.enabled = false;
    }

    public void Open(FurnaceStation target, GridInventory inventory)
    {
        OpenPanel(target, null, inventory);
    }

    public void OpenChest(StorageChest target, GridInventory inventory)
    {
        OpenPanel(null, target, inventory);
    }

    void OpenPanel(FurnaceStation target, StorageChest container, GridInventory inventory)
    {
        if (BlocksBuilding || (!target && !container) || !inventory || !isActiveAndEnabled) return;
        if (!movement) movement = GetComponentInParent<PlayerMovement>();
        if (!inventoryToggle) inventoryToggle = FindFirstObjectByType<InventoryToggle>();
        if (!inventoryToggle || !movement || !mouseLook)
        {
            Debug.LogError("Assign Inventory Toggle, Movement and Mouse Look in Furnace Panel.", this);
            return;
        }
        station = target;
        chest = container;
        bag = inventory;
        if (!screen || chestLayout != (chest != null) || storage == null || storage.Length != bag.SlotCount)
        {
            if (screen) Destroy(screen);
            chestLayout = chest != null;
            Build();
        }
        oldLock = Cursor.lockState;
        oldVisible = Cursor.visible;
        movement.StopMovement();
        Pause(movement);
        Pause(mouseLook);
        Pause(inventoryToggle);
        if (suspendWhileOpen != null) foreach (var item in suspendWhileOpen) Pause(item);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        bag.Changed += RefreshBag;
        tenth = -2; shown = -1;
        screen.SetActive(true);
        RefreshBag();
        Refresh();
        InteractionMotion?.Invoke();
    }

    public void Close()
    {
        if (!IsOpen && !bag && paused.Count == 0) return;
        bool animate = IsOpen && isActiveAndEnabled;
        SetFuelSweep(false);
        closedFrame = Time.frameCount;
        if (!hand.IsEmpty && bag)
        {
            if (!bag.StoreBackpackFirst(hand))
                for (int i = 0; i < hand.count; i++)
                    WorldPickup.DropNear(hand.type, transform.position, .45f, .5f);
            SetHand(ItemStack.Empty);
        }
        if (screen) screen.SetActive(false);
        if (bag) bag.Changed -= RefreshBag;
        if (chest) chest.Save();
        chest = null;
        station = null;
        bag = null;
        foreach (var script in paused) if (script) script.enabled = true;
        paused.Clear();
        Cursor.lockState = oldLock;
        Cursor.visible = oldVisible;
        if (animate) InteractionMotion?.Invoke();
    }

    void OnDisable() => Close();
    void OnDestroy() { if (screen) Destroy(screen); }
    void LateUpdate()
    {
        if (!IsOpen) return;
        if (!hand.IsEmpty && Mouse.current != null)
            carried.transform.position = Mouse.current.position.ReadValue();
        var keyboard = Keyboard.current;
        if ((chestLayout ? !chest || !chest.isActiveAndEnabled : !station || !station.isActiveAndEnabled) || !bag ||
            (keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)))
        {
            Close();
            return;
        }
        Refresh();
    }

    void RefreshBag()
    {
        if (!bag || storage == null) return;
        for (int i = 0; i < storage.Length; i++) storage[i].SetStack(bag.GetSlot(i));
    }

    public ItemStack Held => hand;
    public void SetHand(ItemStack stack)
    {
        hand = stack;
        if (!carried) return;
        carried.SetStack(hand);
        carried.gameObject.SetActive(!hand.IsEmpty);
        if (Mouse.current != null) carried.transform.position = Mouse.current.position.ReadValue();
    }

    public ItemStack Read(InventorySlotUI slot) => slot.IsStorage ? bag.GetSlot(slot.Index) : chest ? chest.Read(slot.Index) : station.Slot(slot.Index);

    public int Room(InventorySlotUI slot, ItemType type)
    {
        if (!CanPaint || slot.Furnace != this) return 0;
        if (!slot.IsStorage) return chest ? chest.Room(slot.Index, type) : station.Room(slot.Index, type);
        var s = bag.GetSlot(slot.Index);
        return !s.IsEmpty && s.type != type ? 0 : ItemInfo.MaxStack(type) - s.count;
    }

    public void Paint(InventorySlotUI slot, ref ItemStack held, int n)
    {
        if (Room(slot, held.type) <= 0) return;
        if (slot.IsStorage) bag.PlaceHeld(slot.Index, ref held, n);
        else if (chest) chest.Place(slot.Index, ref held, n);
        else station.PlaceHeld(slot.Index, ref held, n);
    }

    public void CursorClick(InventorySlotUI slot, bool right, bool shift)
    {
        if (!CanPaint || slot.Furnace != this) return;
        if (chest)
        {
            if (shift)
            {
                if (slot.IsStorage) chest.Deposit(bag, slot.Index);
                else chest.Withdraw(bag, slot.Index);
            }
            else SetHand(slot.IsStorage ? bag.Interact(slot.Index, hand, right) : chest.Click(slot.Index, hand, right));
            Refresh();
            return;
        }
        if (shift)
        {
            if (slot.IsStorage)
            {
                var before = bag.GetSlot(slot.Index);
                station.QuickLoad(bag, slot.Index);
                if (before.count == bag.GetSlot(slot.Index).count &&
                    !FurnaceStation.IsStone(before.type) && before.type != ItemType.Sand && before.type != ItemType.Mutton)
                    bag.QuickRow(slot.Index);
            }
            else station.WithdrawAt(bag, slot.Index, -1, false);
        }
        else SetHand(slot.IsStorage ? bag.Interact(slot.Index, hand, right) : station.Click(slot.Index, hand, right));
        Refresh();
    }

    void Refresh()
    {
        if (chest)
        {
            if (shown == chest.Revision) return;
            shown = chest.Revision;
            for (int i = 0; i < slots.Length; i++) slots[i].SetStack(chest.Read(i));
            return;
        }
        if (!station) return;
        progress.rectTransform.sizeDelta = new Vector2(157 * station.Progress, 6);
        fuel.rectTransform.sizeDelta = new Vector2(157 * station.FuelFraction, 6);
        int next = station.Slot(1).IsEmpty ? -1 : Mathf.CeilToInt(station.CookLeft * 10);
        if (next != tenth)
        {
            tenth = next;
            timer.text = next < 0 ? "" : $"{next / 10f:0.0}s";
        }
        if (shown == station.Revision) return;
        shown = station.Revision;
        for (int i = 0; i < slots.Length; i++) slots[i].SetStack(station.Slot(i));
    }

    static RectTransform Rect(Transform parent, string label, float x, float y, float width, float height)
    {
        var obj = new GameObject(label, typeof(RectTransform));
        var r = (RectTransform)obj.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(width, height);
        return r;
    }

    Image Block(string name, float x, float y, float w, float h, Color colour)
    {
        var obj = Rect(card, name, x, y, w, h);
        var image = obj.gameObject.AddComponent<Image>();
        image.color = colour;
        image.raycastTarget = false;
        return image;
    }

    TMP_Text Label(string value, float x, float y, float w, float h, float size, Color colour,
        TextAlignmentOptions alignment = TextAlignmentOptions.Left)
    {
        var obj = Rect(card, "Label", x, y, w, h);
        var text = obj.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.color = colour;
        text.alignment = alignment;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        return text;
    }

    Image Bar(float y, Color color)
    {
        Block("Track", 548, y, 157, 6, Track);
        return Block("Level", 548, y, 0, 6, color);
    }

    InventorySlotUI Cell(bool backpack, int i, float size, float x, float y)
    {
        var slot = InventorySlotUI.Create(card, size, i, true);
        slot.ConfigureFurnace(this, backpack);
        ((RectTransform)slot.transform).anchoredPosition = new Vector2(x, -y);
        return slot;
    }

    void Build()
    {
        screen = new GameObject(chestLayout ? "Chest" : "Furnace", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = screen.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        int rows = Mathf.CeilToInt(bag.BackpackSize / 9f);
        float h = 519 + rows * 80;
        var scaler = screen.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1230, Mathf.Max(h + 120, 850));
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var shade = Rect(screen.transform, "Shade", 0, 0, 0, 0);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        shade.gameObject.AddComponent<Image>().color = new Color(0.02f, .03f, .045f, .76f);
        card = Rect(shade, chestLayout ? "Chest" : "Furnace", 0, 0, 792, h);
        card.anchorMin = card.anchorMax = card.pivot = Vector2.one * .5f;
        card.gameObject.AddComponent<Image>().color = Surface;

        if (chestLayout)
        {
            Label("Chest", 40, 19, 320, 45, 32, Color.white).fontStyle = FontStyles.Bold;
            slots = new InventorySlotUI[StorageChest.Size];
            for (int i = 0; i < slots.Length; i++)
                slots[i] = Cell(false, i, 72, 40 + i % 9 * 80, 83 + i / 9 * 80);
        }
        else
        {
            const TextAlignmentOptions right = TextAlignmentOptions.Right;
            Label("Furnace", 40, 19, 320, 45, 32, Color.white).fontStyle = FontStyles.Bold;
            Label("Output", 56, 97, 192, 32, 21, Quiet, right);
            Label("Input", 56, 189, 192, 32, 21, Quiet, right);
            Label("Fuel", 56, 281, 192, 32, 21, Quiet, right);
            slots = new InventorySlotUI[3];
            slots[0] = Cell(false, 0, 84, 354, 71);
            slots[1] = Cell(false, 1, 74, 359, 168);
            slots[2] = Cell(false, 2, 74, 359, 260);
            timer = Label("", 548, 158, 157, 44, 29, Color.white);
            timer.fontStyle = FontStyles.Bold;
            progress = Bar(210, Gold);
            fuel = Bar(294, new Color32(248, 119, 68, 255));
        }
        Block("Divider", 40, 356, 712, 1, new Color32(78, 85, 91, 255));
        Label("Inventory", 40, 367, 380, 32, 22, Color.white).fontStyle = FontStyles.Bold;
        storage = new InventorySlotUI[bag.SlotCount];
        for (int i = 0; i < storage.Length; i++)
        {
            bool hot = i < GridInventory.HotbarSize;
            int index = hot ? i : i - GridInventory.HotbarSize;
            float y = 408 + (hot ? rows * 80 + 9 : index / 9 * 80);
            storage[i] = Cell(true, i, 72, 40 + index % 9 * 80, y);
            if (hot) storage[i].SetHotkey((i + 1).ToString());
        }
        carried = InventorySlotUI.Create(screen.transform, 70, -99, false);
        carried.HideBackground();
        ((RectTransform)carried.transform).pivot = Vector2.one * .5f;
        carried.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
        carried.gameObject.SetActive(false);
        screen.SetActive(false);
    }

    public bool Reclaim(InventorySlotUI cell, ItemType type, int n)
    {
        if (!cell || cell.Furnace != this || !CanPaint) return false;
        return cell.IsStorage ? bag.TakeAmount(cell.Index, type, n) : chest ? chest.Take(cell.Index, type, n) : station.ReclaimFuel(cell.Index, type, n);
    }

    public void SetFuelSweep(bool active)
    {
        if (station) station.SpreadingFuel = active;
    }
}
