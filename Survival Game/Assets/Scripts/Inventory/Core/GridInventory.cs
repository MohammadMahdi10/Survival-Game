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
    public ItemStack GetSlot(int index)
        => index >= 0 && index < Slots.Length
            ? Slots[index]
            : ItemStack.Empty;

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

    public bool TryAddItem(ItemType type, int amount = 1)
    {
        if (amount <= 0) return true;

        if (!HasRoomFor(type, amount))
            return false;

        int max = ItemInfo.MaxStack(type);
        var s = Slots;

        int left = amount;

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

    public bool StoreAt(int target, ItemStack stack)
    {
        if (stack.IsEmpty) return false;
        if (target == -1) return StoreBackpackFirst(stack);
        if (target < 0 || target >= SlotCount) return false;
        ItemStack dest = Slots[target];
        if (!dest.IsEmpty && dest.type != stack.type) return false;
        if (dest.count + stack.count > ItemInfo.MaxStack(stack.type)) return false;
        Slots[target] = new ItemStack(stack.type, dest.count + stack.count);
        Changed?.Invoke();
        return true;
    }

    public bool TakeAmount(int index, ItemType expected, int count)
    {
        var s = GetSlot(index);
        if (count < 1 || s.type != expected || s.count < count) return false;
        s.count -= count;
        Slots[index] = s.IsEmpty ? ItemStack.Empty : s;
        Changed?.Invoke();
        return true;
    }


    public bool StoreBackpackFirst(ItemStack stack)
    {
        if (stack.IsEmpty || !HasRoomFor(stack.type, stack.count)) return false;
        FillRange(ref stack, HotbarSize, SlotCount);
        FillRange(ref stack, 0, HotbarSize);
        Changed?.Invoke();
        return true;
    }

    void FillRange(ref ItemStack stack, int start, int end)
    {
        int max = ItemInfo.MaxStack(stack.type);
        for (int pass = 0; pass < 2; pass++)
            for (int i = start; i < end && !stack.IsEmpty; i++)
            {
                var dest = Slots[i];
                if (pass == 0 ? dest.IsEmpty || dest.type != stack.type : !dest.IsEmpty) continue;
                int n = Mathf.Min(stack.count, max - dest.count);
                if (n <= 0) continue;
                Slots[i] = new ItemStack(stack.type, dest.count + n);
                stack.count -= n;
            }
    }

    public void QuickRow(int index)
    {
        var original = GetSlot(index);
        if (original.IsEmpty) return;
        var rest = original;
        if (IsHotbarSlot(index)) FillRange(ref rest, HotbarSize, SlotCount);
        else FillRange(ref rest, 0, HotbarSize);
        if (original.count == rest.count) return;
        Slots[index] = rest.IsEmpty ? ItemStack.Empty : rest;
        Changed?.Invoke();
    }

    public void PlaceHeld(int index, ref ItemStack hand, int n)
    {
        if (index < 0 || index >= SlotCount || hand.IsEmpty) return;
        var s = Slots[index];
        if (!s.IsEmpty && s.type != hand.type) return;
        n = Mathf.Min(Mathf.Min(hand.count, n), ItemInfo.MaxStack(hand.type) - s.count);
        if (n <= 0) return;
        Slots[index] = new ItemStack(hand.type, s.count + n);
        hand.count -= n;
        if (hand.IsEmpty) hand = ItemStack.Empty;
        Changed?.Invoke();
    }
}
