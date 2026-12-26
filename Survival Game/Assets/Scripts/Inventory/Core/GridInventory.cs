using System;
using UnityEngine;

/// Minecraft-style slot inventory. Slots 0-8 are the hotbar and the slots after
/// them are the backpack. Everything lives in one array so counting, removing
/// and quest checks see the whole inventory without caring where an item sits.
public class GridInventory : MonoBehaviour
{
    public const int HotbarSize = 9;
    [SerializeField] private int backpackSize = 27;

    /// Raised after any change so the UI, quests and crafting can refresh themselves.
    public event Action Changed;

    private ItemStack[] slots;

    public int BackpackSize => backpackSize;
    public int SlotCount => HotbarSize + backpackSize;
    public bool IsHotbarSlot(int index) => index >= 0 && index < HotbarSize;

    /// Created on first use so the inventory works even before its UI is enabled.
    private ItemStack[] Slots
    {
        get
        {
            if (slots == null) slots = new ItemStack[HotbarSize + backpackSize];
            return slots;
        }
    }

    /// Returns the stack in a slot, or an empty stack if the index is out of range.
    public ItemStack GetSlot(int index)
        => index >= 0 && index < Slots.Length ? Slots[index] : ItemStack.Empty;

    /// Whether the given amount would fit, without changing anything. Used so item
    /// drops only fly towards the player when they can actually be picked up.
    public bool HasRoomFor(ItemType type, int amount = 1)
    {
        int max = ItemInfo.MaxStack(type);
        int room = 0;
        foreach (var slot in Slots)
            room += slot.IsEmpty ? max : (slot.type == type ? max - slot.count : 0);
        return room >= amount;
    }

    /// Adds items using Minecraft's order: top up matching stacks first so stacks
    /// stay tidy, then fill empty slots from the hotbar (lowest index) onwards
    /// into the backpack. All-or-nothing: if the full amount does not fit,
    /// nothing is added, so a pickup is never half collected.
    public bool TryAddItem(ItemType type, int amount = 1)
    {
        if (amount <= 0) return true;
        int max = ItemInfo.MaxStack(type);
        var s = Slots;

        // Check there is room before touching anything.
        int room = 0;
        foreach (var slot in s)
            room += slot.IsEmpty ? max : (slot.type == type ? max - slot.count : 0);
        if (room < amount) return false;

        int left = amount;

        // firstly top up existing stacks of the same item.
        for (int i = 0; i < s.Length && left > 0; i++)
        {
            if (s[i].IsEmpty || s[i].type != type || s[i].count >= max) continue;
            int add = Mathf.Min(max - s[i].count, left);
            s[i].count += add;
            left -= add;
        }

        // then fill empty slots in order, hotbar first.
        for (int i = 0; i < s.Length && left > 0; i++)
        {
            if (!s[i].IsEmpty) continue;
            int add = Mathf.Min(max, left);
            s[i] = new ItemStack(type, add);
            left -= add;
        }

        Changed?.Invoke();
        return true;
    }

    /// Removes one item, taking from the backpack end first so whatever the
    /// player has put on the hotbar is the last thing crafting or quests use up.
    public bool RemoveOne(ItemType type)
    {
        var s = Slots;
        for (int i = s.Length - 1; i >= 0; i--)
        {
            if (s[i].IsEmpty || s[i].type != type) continue;
            s[i].count--;
            if (s[i].count <= 0) s[i] = ItemStack.Empty;
            Changed?.Invoke();
            return true;
        }
        return false;
    }

    /// Total of one item across hotbar and backpack.
    public int Count(ItemType type)
    {
        int total = 0;
        foreach (var slot in Slots)
            if (!slot.IsEmpty && slot.type == type) total += slot.count;
        return total;
    }

    /// One mouse click on a slot. The click rules live in ItemStack.Click so the
    /// crafting grid can share them; this just applies them and announces the change.
    public ItemStack Interact(int slot, ItemStack cursor, bool rightClick)
    {
        var s = Slots;
        if (slot < 0 || slot >= s.Length) return cursor;

        ItemStack result = ItemStack.Click(ref s[slot], cursor, rightClick);
        Changed?.Invoke();
        return result;
    }
}