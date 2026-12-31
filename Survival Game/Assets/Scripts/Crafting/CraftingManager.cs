using System;
using System.Collections.Generic;
using UnityEngine;

public class CraftingManager : MonoBehaviour
{
    [SerializeField] private GridInventory backpack;

    public event Action<CraftingRecipe> RecipeUnlocked;

    private List<CraftingRecipe> recipes;
    private readonly HashSet<ItemType> seen = new();

    private List<CraftingRecipe> Recipes
    {
        get
        {
            if (recipes == null)
            {
                recipes = new List<CraftingRecipe>
                {
                    new CraftingRecipe(ItemType.WoodBlock, ItemType.Wood, 2),
                    new CraftingRecipe(ItemType.WoodWall, new[] { "B" },
                        new() { ['B'] = ItemType.WoodBlock }, resultCount: 4),
                    new CraftingRecipe(ItemType.WoodStairs, new[] { "B ", " B" },
                        new() { ['B'] = ItemType.WoodBlock }, resultCount: 4),
                    new CraftingRecipe(ItemType.WoodStairs, new[] { "B  ", "   ", "  B" },
                        new() { ['B'] = ItemType.WoodBlock }, resultCount: 4),
                    new CraftingRecipe(ItemType.WoodDoor, new[] { "BBB" },
                        new() { ['B'] = ItemType.WoodBlock }),
                    new CraftingRecipe(ItemType.WoodDoor, new[] { "B", "B", "B" },
                        new() { ['B'] = ItemType.WoodBlock }),

                    new CraftingRecipe(ItemType.WoodFoundation, new[] { "PPP", "L L" },
                        new() { ['P'] = ItemType.WoodBlock, ['L'] = ItemType.Wood }, resultCount: 4),
                    new CraftingRecipe(ItemType.Furnace, new[] { "RRR", "R R", "RRR" },
                        new() { ['R'] = ItemType.PlainsStone }),

                    new CraftingRecipe(ItemType.BasicSword, new[] { "S", "S", "W" },
                        new() { ['S'] = ItemType.PlainsStone, ['W'] = ItemType.Wood }),

                    new CraftingRecipe(ItemType.FireSword, new[] { "D", "D", "W" },
                        new() { ['D'] = ItemType.DesertStone, ['W'] = ItemType.Wood }),

                    new CraftingRecipe(ItemType.WaterBucket, new[] { "WSW", " W " },
                        new() { ['W'] = ItemType.Wood, ['S'] = ItemType.PlainsStone },
                        unlockedBy: ItemType.PlainsStone),
                };
            }
            return recipes;
        }
    }

    public CraftingRecipe FindMatch(ItemStack[] grid, int size)
    {
        foreach (var recipe in Recipes)
            if (recipe.Matches(grid, size)) return recipe;
        return null;
    }

    public bool IsUnlocked(CraftingRecipe recipe)
        => recipe.unlockedBy == null || seen.Contains(recipe.unlockedBy.Value);

    private void OnEnable()
    {
        backpack.Changed += RecordSeenItems;
        RecordSeenItems();
    }

    private void OnDisable() => backpack.Changed -= RecordSeenItems;

    private void RecordSeenItems()
    {
        for (int i = 0; i < backpack.SlotCount; i++)
        {
            ItemStack stack = backpack.GetSlot(i);
            if (stack.IsEmpty || !seen.Add(stack.type)) continue;

            foreach (var recipe in Recipes)
            {
                if (recipe.unlockedBy != stack.type) continue;
                PromptUI.Show("Recipe unlocked: " + ItemInfo.GetName(recipe.result));
                RecipeUnlocked?.Invoke(recipe);
            }
        }
    }
}
