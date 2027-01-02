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
        => Match != null && (Match == anchorRecipe || Match == furnaceRecipe || System.Array.IndexOf(buildingRecipes, Match) >= 0 || manager.IsUnlocked(Match))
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

    private static readonly CraftingRecipe anchorRecipe = new CraftingRecipe(
        ItemType.RespawnAnchor, new[] { "PSP", "PGP", "SSS" },
        new Dictionary<char, ItemType> { ['P'] = ItemType.WoodBlock, ['G'] = ItemType.GlassBlock, ['S'] = ItemType.PlainsStone });

    private bool MatchesAnchor()
    {
        int mask = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            var item = slots[i];
            if (item.IsEmpty) return false;
            if (i == 4)
            {
                if (item.type != ItemType.GlassBlock) return false;
            }
            else if (i == 1 || i >= 6)
            {
                mask |= item.type switch
                {
                    ItemType.PlainsStone => 1,
                    ItemType.DesertStone => 2,
                    ItemType.SwampStone => 4,
                    ItemType.IceStone => 8,
                    _ => 0
                };
            }
            else if (ItemInfo.Shape(item.type) != ItemType.WoodBlock) return false;
        }
        return mask == 15;
    }

    private static readonly CraftingRecipe furnaceRecipe = new CraftingRecipe(
        ItemType.Furnace, new[] { "SSS", "S S", "SSS" },
        new Dictionary<char, ItemType> { ['S'] = ItemType.PlainsStone });

    private static CraftingRecipe StoneBlock(ItemType stone, ItemType block)
    {
        return new CraftingRecipe(block, new[] { "SSS", "SSS", "SSS" },
            new Dictionary<char, ItemType> { ['S'] = stone }, resultCount: 1);
    }

    private static CraftingRecipe Timber(ItemType result, ItemType plank, ItemType log, int count, params string[] rows)
        => new CraftingRecipe(result, rows, new Dictionary<char, ItemType> { ['P'] = plank, ['L'] = log }, resultCount: count);

    private static readonly CraftingRecipe[] buildingRecipes =
    {
        Timber(ItemType.PlainsStoneWall, ItemType.PlainsStoneBlock, ItemType.PlainsStoneBlock, 4, "P"),
        Timber(ItemType.PlainsStoneStairs, ItemType.PlainsStoneBlock, ItemType.PlainsStoneBlock, 4, "P ", " P"),
        Timber(ItemType.PlainsStoneStairs, ItemType.PlainsStoneBlock, ItemType.PlainsStoneBlock, 4, "P  ", "   ", "  P"),
        Timber(ItemType.DesertStoneWall, ItemType.DesertStoneBlock, ItemType.DesertStoneBlock, 4, "P"),
        Timber(ItemType.DesertStoneStairs, ItemType.DesertStoneBlock, ItemType.DesertStoneBlock, 4, "P ", " P"),
        Timber(ItemType.DesertStoneStairs, ItemType.DesertStoneBlock, ItemType.DesertStoneBlock, 4, "P  ", "   ", "  P"),
        Timber(ItemType.SwampStoneWall, ItemType.SwampStoneBlock, ItemType.SwampStoneBlock, 4, "P"),
        Timber(ItemType.SwampStoneStairs, ItemType.SwampStoneBlock, ItemType.SwampStoneBlock, 4, "P ", " P"),
        Timber(ItemType.SwampStoneStairs, ItemType.SwampStoneBlock, ItemType.SwampStoneBlock, 4, "P  ", "   ", "  P"),
        Timber(ItemType.IceStoneWall, ItemType.IceStoneBlock, ItemType.IceStoneBlock, 4, "P"),
        Timber(ItemType.IceStoneStairs, ItemType.IceStoneBlock, ItemType.IceStoneBlock, 4, "P ", " P"),
        Timber(ItemType.IceStoneStairs, ItemType.IceStoneBlock, ItemType.IceStoneBlock, 4, "P  ", "   ", "  P"),
        Timber(ItemType.Chest, ItemType.WoodBlock, ItemType.WoodBlock, 1, "PPP", "P P", "PPP"),
        Timber(ItemType.Chest, ItemType.SprucePlanks, ItemType.SprucePlanks, 1, "PPP", "P P", "PPP"),
        Timber(ItemType.Chest, ItemType.MangrovePlanks, ItemType.MangrovePlanks, 1, "PPP", "P P", "PPP"),
        new CraftingRecipe(ItemType.SprucePlanks, ItemType.SpruceLog, 2),
        Timber(ItemType.SpruceWall, ItemType.SprucePlanks, ItemType.SpruceLog, 4, "P"),
        Timber(ItemType.SpruceStairs, ItemType.SprucePlanks, ItemType.SpruceLog, 4, "P ", " P"),
        Timber(ItemType.SpruceStairs, ItemType.SprucePlanks, ItemType.SpruceLog, 4, "P  ", "   ", "  P"),
        Timber(ItemType.SpruceDoor, ItemType.SprucePlanks, ItemType.SpruceLog, 1, "PPP"),
        Timber(ItemType.SpruceDoor, ItemType.SprucePlanks, ItemType.SpruceLog, 1, "P", "P", "P"),
        Timber(ItemType.SpruceFoundation, ItemType.SprucePlanks, ItemType.SpruceLog, 4, "PPP", "L L"),
        new CraftingRecipe(ItemType.MangrovePlanks, ItemType.MangroveLog, 2),
        Timber(ItemType.MangroveWall, ItemType.MangrovePlanks, ItemType.MangroveLog, 4, "P"),
        Timber(ItemType.MangroveStairs, ItemType.MangrovePlanks, ItemType.MangroveLog, 4, "P ", " P"),
        Timber(ItemType.MangroveStairs, ItemType.MangrovePlanks, ItemType.MangroveLog, 4, "P  ", "   ", "  P"),
        Timber(ItemType.MangroveDoor, ItemType.MangrovePlanks, ItemType.MangroveLog, 1, "PPP"),
        Timber(ItemType.MangroveDoor, ItemType.MangrovePlanks, ItemType.MangroveLog, 1, "P", "P", "P"),
        Timber(ItemType.MangroveFoundation, ItemType.MangrovePlanks, ItemType.MangroveLog, 4, "PPP", "L L"),
        StoneBlock(ItemType.PlainsStone, ItemType.PlainsStoneBlock),
        StoneBlock(ItemType.DesertStone, ItemType.DesertStoneBlock),
        StoneBlock(ItemType.SwampStone, ItemType.SwampStoneBlock),
        StoneBlock(ItemType.IceStone, ItemType.IceStoneBlock),
    };

    private void Recalculate()
    {
        if (MatchesAnchor())
        {
            Match = anchorRecipe;
            Changed?.Invoke();
            return;
        }
        Match = null;
        foreach (var recipe in buildingRecipes)
        {
            if (!recipe.Matches(slots, Size)) continue;
            Match = recipe;
            break;
        }
        if (Match == null) Match = manager.FindMatch(slots, Size);
        if (Match == null && furnaceRecipe.Matches(slots, Size))
            Match = furnaceRecipe;
        Changed?.Invoke();
    }

    public void ToBag(GridInventory bag, int source, int target, bool single)
    {
        if (source < 0 || source >= slots.Length || slots[source].IsEmpty) return;
        var item = slots[source];
        int n = single ? 1 : item.count;
        if (target >= 0) n = Mathf.Min(n, ItemInfo.MaxStack(item.type) - bag.GetSlot(target).count);
        if (n <= 0 || !bag.StoreAt(target, new ItemStack(item.type, n))) return;
        slots[source].count -= n;
        if (slots[source].IsEmpty) slots[source] = ItemStack.Empty;
        Recalculate();
    }

    public void CraftToBag(GridInventory bag, int target, bool repeat)
    {
        var first = Match;

        int limit = 0;
        foreach (var item in slots) limit += item.count;
        while (limit-- > 0 && Match == first)
        {
            var result = Output;
            if (result.IsEmpty || !bag.StoreAt(target, result)) break;
            first.Consume(slots);
            Recalculate();
            if (!repeat) break;
        }
    }

    public void PlaceHeld(int index, ref ItemStack hand, int n)
    {
        if (index < 0 || index >= slots.Length || hand.IsEmpty) return;
        var dest = slots[index];
        if (!dest.IsEmpty && dest.type != hand.type) return;
        n = Mathf.Min(Mathf.Min(hand.count, n), ItemInfo.MaxStack(hand.type) - dest.count);
        if (n <= 0) return;
        slots[index] = new ItemStack(hand.type, dest.count + n);
        hand.count -= n;
        if (hand.IsEmpty) hand = ItemStack.Empty;
        Recalculate();
    }

    public bool TakePaint(int index, ItemType type, int n)
    {
        if (index < 0 || index >= slots.Length || n <= 0 ||
            slots[index].type != type || slots[index].count < n) return false;
        slots[index].count -= n;
        if (slots[index].IsEmpty) slots[index] = ItemStack.Empty;
        Recalculate();
        return true;
    }
}
