using System;
using UnityEngine;

public class GridInventory : MonoBehaviour
{
    public const int HotbarSize = 9;

    [SerializeField] private int backpackSize = 27;

    public event Action Changed;

    private ItemStack[] slots;

    public int BackpackSize => backpackSize;
    public int SlotCount => HotbarSize + backpackSize;

    public bool IsHotbarSlot(int index)
        => index >= 0 && index < HotbarSize;

    private ItemStack[] Slots
    {
        get
        {
            if (slots == null)
                slots = new ItemStack[HotbarSize + backpackSize];

            return slots;
        }
    }

    /// Returns the stack in a slot, or an empty stack
    /// if the index is outside the inventory.
    public ItemStack GetSlot(int index)
        => index >= 0 && index < Slots.Length
            ? Slots[index]
            : ItemStack.Empty;

    /// Checks whether the inventory has enough space
    /// to receive the specified amount of an item.
    public bool HasRoomFor(ItemType type, int amount = 1)
    {
        if (amount <= 0) return true;

        int max = ItemInfo.MaxStack(type);
        int room = 0;

        foreach (var slot in Slots)
        {
            if (slot.IsEmpty)
            {
                room += max;
            }
            else if (slot.type == type)
            {
                room += Mathf.Max(0, max - slot.count);
            }

            if (room >= amount)
                return true;
        }

        return false;
    }

    /// Adds items to existing matching stacks first,
    /// followed by empty hotbar and backpack slots.
    /// Only adds items when the entire amount fits.
    public bool TryAddItem(ItemType type, int amount = 1)
    {
        if (amount <= 0) return true;

        if (!HasRoomFor(type, amount))
            return false;

        int max = ItemInfo.MaxStack(type);
        var s = Slots;

        int left = amount;

        // Fill existing stacks.
        for (int i = 0; i < s.Length && left > 0; i++)
        {
            if (s[i].IsEmpty ||
                s[i].type != type ||
                s[i].count >= max)
                continue;

            int add = Mathf.Min(max - s[i].count, left);

            s[i].count += add;
            left -= add;
        }

        // Fill empty slots.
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

    /// Consumes one item from a specific inventory slot.
    /// Used by building placement and furnace interactions.
    public bool TryConsumeSlot(int index, ItemType expected)
    {
        ItemStack stack = GetSlot(index);

        if (stack.IsEmpty || stack.type != expected)
            return false;

        stack.count--;

        Slots[index] = stack.IsEmpty
            ? ItemStack.Empty
            : stack;

        Changed?.Invoke();

        return true;
    }

    /// Removes one item of the requested type,
    /// searching the backpack before the hotbar.
    public bool RemoveOne(ItemType type)
    {
        var s = Slots;

        for (int i = s.Length - 1; i >= 0; i--)
        {
            if (s[i].IsEmpty || s[i].type != type)
                continue;

            s[i].count--;

            if (s[i].count <= 0)
                s[i] = ItemStack.Empty;

            Changed?.Invoke();

            return true;
        }

        return false;
    }

    /// Returns the total number of items of a given type
    /// across the hotbar and backpack.
    public int Count(ItemType type)
    {
        int total = 0;

        foreach (var slot in Slots)
        {
            if (!slot.IsEmpty && slot.type == type)
                total += slot.count;
        }

        return total;
    }

    /// Handles left-click and right-click inventory interactions.
    public ItemStack Interact(
        int slot,
        ItemStack cursor,
        bool rightClick)
    {
        var s = Slots;

        if (slot < 0 || slot >= s.Length)
            return cursor;

        ItemStack result = ItemStack.Click(
            ref s[slot],
            cursor,
            rightClick
        );

        Changed?.Invoke();

        return result;
    }
}