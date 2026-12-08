using System;
using System.Collections.Generic;
using UnityEngine;

/// The 3x3 crafting grid and its output. Pure data and rules (no drawing), so the
/// UI can change without touching how crafting works.
public class CraftingGrid : MonoBehaviour
{
    public const int Size = 3;

    [SerializeField] private CraftingManager manager;

    public event Action Changed;

    private readonly ItemStack[] slots = new ItemStack[Size * Size];

    /// The recipe the grid currently matches, even if the player hasn't unlocked it.
    public CraftingRecipe Match { get; private set; }

    /// What taking the output would give. Empty if there is no match or it is locked.
    public ItemStack Output
        => Match != null && manager.IsUnlocked(Match)
            ? new ItemStack(Match.result, Match.resultCount)
            : ItemStack.Empty;

    public bool IsEmpty
    {
        get
        {
            foreach (var s in slots) if (!s.IsEmpty) return false;
            return true;
        }
    }

    private void OnEnable()
    {
        manager.RecipeUnlocked += OnRecipeUnlocked;
        Recalculate();
    }

    private void OnDisable() => manager.RecipeUnlocked -= OnRecipeUnlocked;

    // A recipe may have just become craftable with items already in the grid.
    private void OnRecipeUnlocked(CraftingRecipe recipe) => Recalculate();

    public ItemStack GetSlot(int index) => slots[index];

    /// Clicking a grid slot uses the same rules as an inventory slot.
    public ItemStack Click(int index, ItemStack cursor, bool rightClick)
    {
        ItemStack result = ItemStack.Click(ref slots[index], cursor, rightClick);
        Recalculate();
        return result;
    }

    /// Takes one crafted result onto the cursor, using up one item from every
    /// occupied grid cell. Refuses if the cursor already holds something else
    /// or has no room, so a click never loses items.
    public ItemStack TakeOutput(ItemStack cursor)
    {
        ItemStack output = Output;
        if (output.IsEmpty) return cursor;

        bool canMerge = cursor.IsEmpty ||
            (cursor.type == output.type &&
             cursor.count + output.count <= ItemInfo.MaxStack(output.type));
        if (!canMerge) return cursor;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].IsEmpty) continue;
            slots[i].count--;
            if (slots[i].count <= 0) slots[i] = ItemStack.Empty;
        }

        cursor = cursor.IsEmpty ? output : new ItemStack(cursor.type, cursor.count + output.count);
        Recalculate();
        return cursor;
    }

    /// Empties the grid and returns what was in it (used when the page closes).
    public List<ItemStack> TakeAll()
    {
        var items = new List<ItemStack>();
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].IsEmpty) continue;
            items.Add(slots[i]);
            slots[i] = ItemStack.Empty;
        }
        Recalculate();
        return items;
    }

    private void Recalculate()
    {
        Match = manager.FindMatch(slots, Size);
        Changed?.Invoke();
    }
}