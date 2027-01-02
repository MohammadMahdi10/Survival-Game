using System.Collections.Generic;
using UnityEngine;

public static class ItemInfo
{
    private static readonly Dictionary<ItemType, Color> colors = new()
    {
        [ItemType.DesertStone] = new Color(0.85f, 0.7f, 0.4f),
        [ItemType.PlainsStoneBlock] = new Color(.50f, .51f, .49f),
        [ItemType.PlainsStoneWall] = new Color(.50f, .51f, .49f),
        [ItemType.PlainsStoneStairs] = new Color(.50f, .51f, .49f),
        [ItemType.DesertStoneBlock] = new Color(.74f, .54f, .31f),
        [ItemType.DesertStoneWall] = new Color(.74f, .54f, .31f),
        [ItemType.DesertStoneStairs] = new Color(.74f, .54f, .31f),
        [ItemType.SwampStoneBlock] = new Color(.32f, .38f, .27f),
        [ItemType.SwampStoneWall] = new Color(.32f, .38f, .27f),
        [ItemType.SwampStoneStairs] = new Color(.32f, .38f, .27f),
        [ItemType.IceStoneBlock] = new Color(.51f, .74f, .84f),
        [ItemType.IceStoneWall] = new Color(.51f, .74f, .84f),
        [ItemType.IceStoneStairs] = new Color(.51f, .74f, .84f),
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
        [ItemType.RespawnAnchor] = new Color(.30f, .89f, .86f),
        [ItemType.Chest] = new Color(.60f, .36f, .16f),
        [ItemType.Dirt] = new Color(.47f, .31f, .21f),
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
        [ItemType.DesertStone] = "Desert Stone",
        [ItemType.PlainsStone] = "Plains Stone",
        [ItemType.PlainsStoneBlock] = "Plains Stone Block",
        [ItemType.DesertStoneBlock] = "Desert Stone Block",
        [ItemType.SwampStoneBlock] = "Swamp Stone Block",
        [ItemType.IceStoneBlock] = "Ice Stone Block",
        [ItemType.WoodFoundation] = "Wooden Foundation",
        [ItemType.IceStone] = "Ice Stone",
        [ItemType.SwampStone] = "Swamp Stone",
        [ItemType.Furnace] = "Furnace",
        [ItemType.Sand] = "Sand",
        [ItemType.PlainsStoneWall] = "Plains Stone Wall",
        [ItemType.PlainsStoneStairs] = "Plains Stone Stairs",
        [ItemType.DesertStoneWall] = "Desert Stone Wall",
        [ItemType.DesertStoneStairs] = "Desert Stone Stairs",
        [ItemType.SwampStoneWall] = "Swamp Stone Wall",
        [ItemType.SwampStoneStairs] = "Swamp Stone Stairs",
        [ItemType.IceStoneWall] = "Ice Stone Wall",
        [ItemType.IceStoneStairs] = "Ice Stone Stairs",
        [ItemType.Dirt] = "Dirt",
        [ItemType.Chest] = "Chest",
        [ItemType.RespawnAnchor] = "Respawn Anchor",

        [ItemType.CookedMutton] = "Cooked Mutton",
        [ItemType.Wood] = "Log",
        [ItemType.SpruceLog] = "Spruce Log",
        [ItemType.SprucePlanks] = "Spruce Planks",
        [ItemType.SpruceWall] = "Spruce Wall",
        [ItemType.SpruceStairs] = "Spruce Stairs",
        [ItemType.SpruceDoor] = "Spruce Door",
        [ItemType.SpruceFoundation] = "Spruce Foundation",
        [ItemType.MangroveLog] = "Mangrove Log",
        [ItemType.MangrovePlanks] = "Mangrove Planks",
        [ItemType.MangroveWall] = "Mangrove Wall",
        [ItemType.MangroveStairs] = "Mangrove Stairs",
        [ItemType.MangroveDoor] = "Mangrove Door",
        [ItemType.MangroveFoundation] = "Mangrove Foundation",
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

    public static ItemType Shape(ItemType type) => type switch
    {
        ItemType.SpruceLog or ItemType.MangroveLog => ItemType.Wood,
        ItemType.SprucePlanks or ItemType.MangrovePlanks => ItemType.WoodBlock,
        ItemType.SpruceWall or ItemType.MangroveWall => ItemType.WoodWall,
        ItemType.SpruceStairs or ItemType.MangroveStairs => ItemType.WoodStairs,
        ItemType.SpruceDoor or ItemType.MangroveDoor => ItemType.WoodDoor,
        ItemType.SpruceFoundation or ItemType.MangroveFoundation => ItemType.WoodFoundation,
        ItemType.PlainsStoneWall or ItemType.DesertStoneWall or ItemType.SwampStoneWall or ItemType.IceStoneWall => ItemType.WoodWall,
        ItemType.PlainsStoneStairs or ItemType.DesertStoneStairs or ItemType.SwampStoneStairs or ItemType.IceStoneStairs => ItemType.WoodStairs,
        _ => type
    };

    public static ItemType LogAt(ProceduralBiomeGenerator biome, Vector3 position)
    {
        if (!biome) return ItemType.Wood;
        biome.GetBiomeBlend(position.x, position.z, out float snow, out float plains, out float desert, out float swamp);
        if (snow > 0f && snow >= Mathf.Max(plains, desert, swamp)) return ItemType.SpruceLog;
        if (swamp > 0f && swamp >= Mathf.Max(plains, desert, snow)) return ItemType.MangroveLog;
        return ItemType.Wood;
    }

    public static bool IsBuildingPiece(ItemType item)
        => item == ItemType.RespawnAnchor || item == ItemType.Chest || item == ItemType.Dirt || item == ItemType.Sand || Shape(item) != item || FurnaceStation.IsStone(item) || item == ItemType.Furnace || item == ItemType.WoodFoundation ||
           item == ItemType.Wood ||
           item == ItemType.PlainsStoneBlock ||
           item == ItemType.DesertStoneBlock ||
           item == ItemType.SwampStoneBlock ||
           item == ItemType.IceStoneBlock ||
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

    public static string GetCategory(ItemType item)
    {
        if (Shape(item) != item) return Shape(item) == ItemType.Wood ? "Material" : "Building block";
        switch (item)
        {
            case ItemType.BasicSword:
            case ItemType.FireSword: return "Weapon";
            case ItemType.WaterBucket: return "Tool";
            case ItemType.PlainsStoneBlock:
            case ItemType.DesertStoneBlock:
            case ItemType.SwampStoneBlock:
            case ItemType.IceStoneBlock: return "Building block";
            case ItemType.Sand:
            case ItemType.Dirt: return "Building block";
            case ItemType.Chest: return "Storage";
            case ItemType.RespawnAnchor:
            case ItemType.Furnace: return "Station";
            case ItemType.SpecialItem:
            case ItemType.RepairComponent: return "Quest item";
            case ItemType.CookedMutton:
            case ItemType.Mutton:
            case ItemType.ChickenMeat:
            case ItemType.DeerMeat: return "Food";
            default: return "Material";
        }
    }

    public static Sprite GetIcon(ItemType item) => ItemIcons.Get(item);

    public static string GetName(ItemType item)
        => names.TryGetValue(item, out var n) ? n : item.ToString();

    public static Color GetColor(ItemType item)
        => colors.TryGetValue(item, out var c) ? c : Shape(item) == item ? Color.white :
            item.ToString().StartsWith("Spruce") ? new Color32(107, 78, 55, 255) : new Color32(155, 64, 50, 255);

    public static string DescribeWeapon(WeaponData data, string separator)
        => "Damage multiplier: " + data.damageMultiplier + separator +
           "Type: " + data.damageType + separator +
           "Range: " + data.damageRange + separator +
           "Arc: " + data.damageArea + "°";
}
