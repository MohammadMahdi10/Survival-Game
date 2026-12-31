using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum ItemType
{
    // Scenes and prefabs store items by number. These two are numbered by hand so they
    // don't clash with the building pieces on main, which use 9 to 13.
    ChickenMeat = 14,
    DeerMeat = 15,

    Wood = 0,
    PlainsStone,
    DesertStone,
    BasicSword,
    FireSword,
    WaterBucket,
    SpecialItem,
    RepairComponent,
    Mutton,
    WoodBlock,
    WoodWall,
    WoodStairs,
    WoodDoor,
    GlassBlock,
    WoodFoundation,
    IceStone,
    SwampStone,
    Furnace,
    Sand,
    CookedMutton
}
