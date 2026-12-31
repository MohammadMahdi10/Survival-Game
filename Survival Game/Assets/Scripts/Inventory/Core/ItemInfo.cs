using System.Collections.Generic;
using UnityEngine;

public static class ItemInfo
{
    private static readonly Dictionary<ItemType, Color> colors = new()
    {
        [ItemType.DesertStone] = new Color(0.85f, 0.7f, 0.4f),
        [ItemType.PlainsStone] = new Color(0.6f, 0.6f, 0.6f),
        [ItemType.WoodBlock] = new Color(.69f, .45f, .26f),
        [ItemType.WoodWall] = new Color(.79f, .56f, .35f),
        [ItemType.WoodStairs] = new Color(.87f, .69f, .45f),
        [ItemType.WoodDoor] = new Color(.44f, .28f, .19f),
        [ItemType.GlassBlock] = new Color(.67f, .9f, .97f),
        [ItemType.WoodFoundation] = new Color(.59f, .38f, .22f),
        [ItemType.IceStone] = new Color(.62f, .82f, .94f),
        [ItemType.SwampStone] = new Color(.31f, .39f, .23f),
        [ItemType.Furnace] = new Color(.34f, .30f, .27f),
        [ItemType.Sand] = new Color(.91f, .78f, .49f),
        [ItemType.CookedMutton] = new Color(.52f, .23f, .13f),
        [ItemType.Wood] = new Color(0.55f, 0.35f, 0.2f),
        [ItemType.BasicSword] = new Color(0.75f, 0.8f, 0.85f),
        [ItemType.FireSword] = new Color(0.9f, 0.4f, 0.2f),
        [ItemType.WaterBucket] = new Color(0.3f, 0.6f, 0.9f),
        [ItemType.SpecialItem] = new Color(0.7f, 0.3f, 0.9f),
        [ItemType.RepairComponent] = new Color(0.2f, 0.85f, 0.9f),
        [ItemType.Mutton] = new Color(0.7f, 0.35f, 0.25f),
        [ItemType.ChickenMeat] = new Color(0.95f, 0.72f, 0.62f),
        [ItemType.DeerMeat] = new Color(0.55f, 0.15f, 0.17f),
    };

    private static readonly Dictionary<ItemType, string> names = new()
    {
        [ItemType.DesertStone] = "Desert Rock",
        [ItemType.PlainsStone] = "Plains Rock",
        [ItemType.WoodFoundation] = "Wooden Foundation",
        [ItemType.IceStone] = "Ice Rock",
        [ItemType.SwampStone] = "Swamp Rock",
        [ItemType.Furnace] = "Furnace",
        [ItemType.Sand] = "Sand",
        [ItemType.CookedMutton] = "Cooked Mutton",
        [ItemType.Wood] = "Log",
        [ItemType.WoodBlock] = "Wood Planks",
        [ItemType.WoodWall] = "Wood Wall",
        [ItemType.WoodStairs] = "Wood Stairs",
        [ItemType.WoodDoor] = "Wood Door",
        [ItemType.GlassBlock] = "Glass Block",
        [ItemType.BasicSword] = "Basic Sword",
        [ItemType.FireSword] = "Fire Sword",
        [ItemType.WaterBucket] = "Water Bucket",
        [ItemType.SpecialItem] = "Special Item",
        [ItemType.RepairComponent] = "Repair Component",
        [ItemType.Mutton] = "Raw Mutton",
        [ItemType.ChickenMeat] = "Raw Chicken",
        [ItemType.DeerMeat] = "Raw Venison",
    };

    public static bool IsBuildingPiece(ItemType item)
        => item == ItemType.Furnace || item == ItemType.WoodFoundation ||
           item == ItemType.Wood ||
           item == ItemType.WoodBlock ||
           item == ItemType.WoodStairs ||
           item == ItemType.WoodWall ||
           item == ItemType.WoodDoor ||
           item == ItemType.GlassBlock;

    public static bool IsEquippable(ItemType item)
        => item == ItemType.BasicSword ||
           item == ItemType.FireSword ||
           item == ItemType.WaterBucket;

    public static int MaxStack(ItemType item)
        => IsEquippable(item) ||
           item == ItemType.SpecialItem ||
           item == ItemType.RepairComponent
            ? 1
            : 64;

    /// Short category label for the inspect popup.
    public static string GetCategory(ItemType item)
    {
        switch (item)
        {
            case ItemType.BasicSword:
            case ItemType.FireSword: return "Weapon";
            case ItemType.WaterBucket: return "Tool";
            case ItemType.SpecialItem:
            case ItemType.RepairComponent: return "Quest item";
            case ItemType.Mutton:
            case ItemType.ChickenMeat:
            case ItemType.DeerMeat: return "Food";
            default: return "Material";
        }
    }

    /// The icon drawn for the item in every slot and on the ground.
    public static Sprite GetIcon(ItemType item) => ItemIcons.Get(item);

    /// The name shown to the player, falling back to the enum name if none is set.
    public static string GetName(ItemType item)
        => names.TryGetValue(item, out var n) ? n : item.ToString();

    /// The item's accent colour (used for glows and highlights), white if none is set.
    public static Color GetColor(ItemType item)
        => colors.TryGetValue(item, out var c) ? c : Color.white;

    public static string DescribeWeapon(WeaponData data, string separator)
        => "Damage multiplier: " + data.damageMultiplier + separator +
           "Type: " + data.damageType + separator +
           "Range: " + data.damageRange + separator +
           "Arc: " + data.damageArea + "°";
}
