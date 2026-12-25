using System.Collections.Generic;
using UnityEngine;

/// A shaped recipe: a small pattern of items that must be placed in the crafting
/// grid. Written as text rows so it can be read at a glance, e.g.
///   "S" / "S" / "W"  = two stones stacked above a piece of wood.
/// Position in the grid does not matter, only the shape, and the shape may be
/// mirrored. That is how Minecraft recipes behave and what players expect.
public class CraftingRecipe
{
    public readonly ItemType result;
    public readonly int resultCount;
    public readonly ItemType? unlockedBy;   // null = known from the start

    private readonly ItemType?[,] pattern;  // [row, column]; null = the cell must be empty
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

    /// Does the grid (row-major, size x size) hold exactly this shape?
    public bool Matches(ItemStack[] grid, int size)
    {
        // Find the box around the placed items, so the shape can sit anywhere.
        int minR = size, maxR = -1, minC = size, maxC = -1;
        for (int r = 0; r < size; r++)
            for (int c = 0; c < size; c++)
            {
                if (grid[r * size + c].IsEmpty) continue;
                minR = Mathf.Min(minR, r); maxR = Mathf.Max(maxR, r);
                minC = Mathf.Min(minC, c); maxC = Mathf.Max(maxC, c);
            }

        if (maxR < 0) return false; // empty grid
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
                else if (cell.IsEmpty || cell.type != expected.Value) return false;
            }
        return true;
    }
}