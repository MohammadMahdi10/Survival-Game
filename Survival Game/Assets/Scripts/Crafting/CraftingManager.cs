using System;
using System.Collections.Generic;
using UnityEngine;

/// Holds all crafting recipes and decides which ones the player has unlocked.
/// Recipes are data in one list, so a new sword is a single added line and
/// needs no change to the crafting grid or its UI.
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
                    // Blade pieces stacked above a handle, as in Minecraft.
                    // Wood stands in for the handle and stone for the blade until real parts exist.
                    new CraftingRecipe(ItemType.BasicSword, new[] { "S", "S", "W" },
                        new() { ['S'] = ItemType.PlainsStone, ['W'] = ItemType.Wood }),

                    new CraftingRecipe(ItemType.FireSword, new[] { "D", "D", "W" },
                        new() { ['D'] = ItemType.DesertStone, ['W'] = ItemType.Wood }),

                    // Demo of discovery: this recipe only works once Plains Stone has been picked up.
                    // Placeholder condition, change it to whatever should teach the player the recipe.
                    new CraftingRecipe(ItemType.WaterBucket, new[] { "WSW", " W " },
                        new() { ['W'] = ItemType.Wood, ['S'] = ItemType.PlainsStone },
                        unlockedBy: ItemType.PlainsStone),
                };
            }
            return recipes;
        }
    }

    /// Finds the recipe that fits the grid, whether or not it is unlocked, so
    /// the UI can tell "no such recipe" apart from "not discovered yet".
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

    /// Remembers every item type the player has ever held. Once an item is seen,
    /// any recipe waiting on it unlocks, and the player is told.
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