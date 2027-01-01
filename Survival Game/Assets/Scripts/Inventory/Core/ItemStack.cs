using System;
using UnityEngine;

/// One stack of identical items in a single slot. A count of 0 means the slot is empty,
/// so no separate "empty" flag is needed and a default array is an empty inventory.
[Serializable]
public struct ItemStack
{
    public ItemType type;
    public int count;

    public bool IsEmpty => count <= 0;
    public static ItemStack Empty => default;

    public ItemStack(ItemType type, int count)
    {
        this.type = type;
        this.count = count;
    }

    /// One mouse click on a slot while holding a cursor stack. Returns the new cursor
    /// stack and edits the slot in place. This lives here, not in the inventory, so the
    /// backpack and the crafting grid follow exactly the same Minecraft click rules.
    /// Left click:  pick up / place / merge / swap the whole stack.
    /// Right click takes the larger half or places one.
    public static ItemStack Click(ref ItemStack slot, ItemStack cursor, bool rightClick)
    {
        ItemStack inSlot = slot;

        if (!rightClick)
        {
            if (cursor.IsEmpty)
            {
                slot = Empty;
                cursor = inSlot;
            }
            else if (inSlot.IsEmpty)
            {
                slot = cursor;
                cursor = Empty;
            }
            else if (inSlot.type == cursor.type)
            {
                int move = Mathf.Min(ItemInfo.MaxStack(cursor.type) - inSlot.count, cursor.count);
                inSlot.count += move;
                cursor.count -= move;
                slot = inSlot;
                if (cursor.count <= 0) cursor = Empty;
            }
            else
            {
                slot = cursor;
                cursor = inSlot;
            }
        }
        else
        {
            if (cursor.IsEmpty && inSlot.IsEmpty) return Empty;
            if (cursor.IsEmpty)
            {
                int half = (inSlot.count + 1) / 2;
                cursor = new ItemStack(inSlot.type, half);
                slot = inSlot.count == half ? Empty : new ItemStack(inSlot.type, inSlot.count - half);
            }
            else if (inSlot.IsEmpty ||
                (inSlot.type == cursor.type && inSlot.count < ItemInfo.MaxStack(cursor.type)))
            {
                slot = new ItemStack(cursor.type, inSlot.IsEmpty ? 1 : inSlot.count + 1);
                cursor.count--;
                if (cursor.count <= 0) cursor = Empty;
            }
        }
        return cursor;
    }
}
