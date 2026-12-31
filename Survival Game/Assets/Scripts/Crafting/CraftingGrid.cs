using System;
using System.Collections.Generic;
using UnityEngine;

public class CraftingGrid : MonoBehaviour
{
    public const int Size = 3;

    [SerializeField] private CraftingManager manager;

    public event Action Changed;

    private readonly ItemStack[] slots = new ItemStack[Size * Size];

    public CraftingRecipe Match { get; private set; }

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

    private void OnRecipeUnlocked(CraftingRecipe recipe) => Recalculate();

    public ItemStack GetSlot(int index) => slots[index];

    public ItemStack Click(int index, ItemStack cursor, bool rightClick)
    {
        ItemStack result = ItemStack.Click(ref slots[index], cursor, rightClick);
        Recalculate();
        return result;
    }

    public ItemStack TakeOutput(ItemStack cursor)
    {
        ItemStack output = Output;
        if (output.IsEmpty) return cursor;

        bool canMerge = cursor.IsEmpty ||
            (cursor.type == output.type &&
             cursor.count + output.count <= ItemInfo.MaxStack(output.type));
        if (!canMerge) return cursor;

        Match.Consume(slots);

        cursor = cursor.IsEmpty ? output : new ItemStack(cursor.type, cursor.count + output.count);
        Recalculate();
        return cursor;
    }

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
