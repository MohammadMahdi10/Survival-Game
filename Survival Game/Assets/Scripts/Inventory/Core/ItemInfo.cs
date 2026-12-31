using System.Collections.Generic;
using UnityEngine;

/// Central lookup for item colours, names, stack limits and equippability.
/// Keeping this in one place means inventory, crafting, the hotbar and the world pickups
/// all read the same data instead of duplicating it across scripts.
public static class ItemInfo
{
    // Colour used to draw each item in a slot until real icons are added.
    private static readonly Dictionary<ItemType, Color> colors = new()
    {
        [ItemType.DesertStone] = new Color(0.85f, 0.7f, 0.4f),
        [ItemType.PlainsStone] = new Color(0.6f, 0.6f, 0.6f),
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

    // Names shown to the player.
    private static readonly Dictionary<ItemType, string> names = new()
    {
        [ItemType.DesertStone] = "Desert Stone",
        [ItemType.PlainsStone] = "Plains Stone",
        [ItemType.Wood] = "Wood",
        [ItemType.BasicSword] = "Basic Sword",
        [ItemType.FireSword] = "Fire Sword",
        [ItemType.WaterBucket] = "Water Bucket",
        [ItemType.SpecialItem] = "Special Item",
        [ItemType.RepairComponent] = "Repair Component",
        [ItemType.Mutton] = "Raw Mutton",
        [ItemType.ChickenMeat] = "Raw Chicken",
        [ItemType.DeerMeat] = "Raw Venison",
    };

    /// Whether the item can be held in the player's hand from the hotbar.
    public static bool IsEquippable(ItemType item)
        => item == ItemType.BasicSword ||
           item == ItemType.FireSword ||
           item == ItemType.WaterBucket;

    /// How many of an item fit in one slot. Tools and quest items are single
    /// objects, so they never stack; everything else is a stackable material.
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

    /// Weapon stats as text, shared by the crafting preview and the item popup
    /// so they always show the same numbers. The separator lets one layout be
    /// a single line and the other a list.
    public static string DescribeWeapon(WeaponData data, string separator)
        => "Damage multiplier: " + data.damageMultiplier + separator +
           "Type: " + data.damageType + separator +
           "Range: " + data.damageRange + separator +
           "Arc: " + data.damageArea + "°";
}