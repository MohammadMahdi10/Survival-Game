using System.Collections.Generic;
using UnityEngine;

public class CraftingRecipe
{
    public readonly ItemType result;
    public readonly int resultCount;
    public readonly ItemType? unlockedBy;

    private readonly ItemType?[,] pattern;
    private readonly ItemType? looseItem;
    private readonly int looseCost;

    public CraftingRecipe(ItemType result, ItemType ingredient, int cost, int resultCount = 1)
    {
        this.result = result;
        this.resultCount = resultCount;
        looseItem = ingredient;
        looseCost = cost;
    }

    public void Consume(ItemStack[] grid)
    {
        int remaining = looseCost;
        for (int i = 0; i < grid.Length; i++)
        {
            if (grid[i].IsEmpty) continue;
            int take = 1;
            if (looseItem.HasValue)
            {
                int occupiedAfter = 0;
                for (int j = i + 1; j < grid.Length; j++)
                    if (!grid[j].IsEmpty) occupiedAfter++;
                take = Mathf.Min(grid[i].count, remaining - occupiedAfter);
                remaining -= take;
            }
            grid[i].count -= take;
            if (grid[i].count == 0) grid[i] = ItemStack.Empty;
        }
    }

    private readonly int rows;
    private readonly int columns;

    public CraftingRecipe(ItemType result, string[] patternRows, Dictionary<char, ItemType> legend,
                          ItemType? unlockedBy = null, int resultCount = 1)
    {
        this.result = result;
        this.resultCount = resultCount;
        this.unlockedBy = unlockedBy;

        rows = patternRows.Length;
        columns = patternRows[0].Length;
        pattern = new ItemType?[rows, columns];

        for (int r = 0; r < rows; r++)
        {
            if (patternRows[r].Length != columns)
                Debug.LogError("Recipe for " + result + " has rows of different lengths");

            for (int c = 0; c < columns; c++)
            {
                char ch = patternRows[r][c];
                pattern[r, c] = ch == ' ' ? null : legend[ch];
            }
        }
    }

    public bool Matches(ItemStack[] grid, int size)
    {
        if (looseItem.HasValue)
        {
            int occupied = 0;
            int total = 0;
            foreach (var slot in grid)
            {
                if (slot.IsEmpty) continue;
                if (slot.type != looseItem.Value || ++occupied > looseCost) return false;
                total += slot.count;
            }
            return total >= looseCost;
        }

        int minR = size, maxR = -1, minC = size, maxC = -1;
        for (int r = 0; r < size; r++)
            for (int c = 0; c < size; c++)
            {
                if (grid[r * size + c].IsEmpty) continue;
                minR = Mathf.Min(minR, r); maxR = Mathf.Max(maxR, r);
                minC = Mathf.Min(minC, c); maxC = Mathf.Max(maxC, c);
            }

        if (maxR < 0) return false;
        if (maxR - minR + 1 != rows || maxC - minC + 1 != columns) return false;

        return Fits(grid, size, minR, minC, false) || Fits(grid, size, minR, minC, true);
    }

    private bool Fits(ItemStack[] grid, int size, int originRow, int originCol, bool mirrored)
    {
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                ItemType? expected = pattern[r, mirrored ? columns - 1 - c : c];
                ItemStack cell = grid[(originRow + r) * size + originCol + c];

                if (expected == null) { if (!cell.IsEmpty) return false; }
                else if (result == ItemType.Furnace)
                {
                    if (cell.IsEmpty || !FurnaceStation.IsStone(cell.type)) return false;
                }
                else if (cell.IsEmpty || cell.type != expected.Value) return false;
            }
        return true;
    }
}
