using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Defines the different types of damage a weapon can deal.
public enum DamageType
{
    Physical,
    Fire,
    Water,
    Ice,
}

/// Stores a weapon's damage values and damage type.
[System.Serializable]
public class WeaponData
{
    public float baseDamage;
    public float damageMultiplier;
    public DamageType damageType;
    public float damageRange;
    public float damageArea;
    public float attackCooldown;
    public bool isRanged;

    public WeaponData(float damageMultiplier, DamageType damageType, float damageRange, float damageArea, float attackCooldown, bool isRanged)
    {
        this.damageMultiplier = damageMultiplier;
        this.damageType = damageType;
        this.damageRange = damageRange;
        this.damageArea = damageArea;
        this.attackCooldown = attackCooldown;
        this.isRanged = isRanged;
    }

    /// Calculates the weapon's total damage using its base damage and multiplier.
    public float TotalDamage => baseDamage * damageMultiplier;
}

/// Stores weapon statistics and provides methods to retrieve weapon data
/// and calculate damage based on the current game mode.
public class WeaponStats : MonoBehaviour
{
    private Dictionary<ItemType, WeaponData> weaponStats;

    [Header("Hardcore Mode")]
    [SerializeField] private DayNightManager dayNightManager;
    [SerializeField] private float hardcoreDamageMultiplier = 0.75f;



    /// Creates weapon statistics only when first accessed.
    /// Keeping weapon data in one dictionary makes it easier
    /// to add new weapons without duplicating their statistics.

    private Dictionary<ItemType, WeaponData> Stats
    {
        get
        {
            if (weaponStats == null)
            {
                weaponStats = new Dictionary<ItemType, WeaponData>
                {
                    [ItemType.BasicSword] = new WeaponData(
                        10f, DamageType.Ice, 2.5f, 120f, 1f, false
                    ),

                    [ItemType.FireSword] = new WeaponData(
                        20f, DamageType.Fire , 20f, 120f, 1f, true
                    ),

                    // [ItemType.Sword] = new WeaponData(
                    //     12f, DamageType.Physical ,2.5f, 90f, 1f
                    // ),

                    // [ItemType.Dagger] = new WeaponData(
                    //     3f, DamageType.Physical ,2f, 30f, 0.25f
                    // ),

                    // [ItemType.Katatna] = new WeaponData(
                    //     6f, DamageType.Physical ,3f, 120f, 0.5f
                    // ),

                    // [ItemType.Scythe] = new WeaponData(
                    //     6f, DamageType.Physical ,3.5f, 180f, 1.5f
                    // ),

                    // [ItemType.Cleaver] = new WeaponData(
                    //     18f, DamageType.Physical ,3f, 150f, 3f
                    // ),

                    // [ItemType.BattleAxe] = new WeaponData(
                    //     6f, DamageType.Physical ,4f, 90f, 1.5f
                    // )
                };
            }

            return weaponStats;
        }
    }


    /// Retrieves the statistics for a specific weapon.
    /// Returns null if the weapon has no stored statistics.
    public WeaponData GetStats(ItemType item)
    {
        return Stats.TryGetValue(item, out var data)
            ? data
            : null;
    }



    /// Calculates a weapon's total damage and reduces it in hardcore mode.
    /// This allows the same weapon statistics to be reused across
    /// difficulty modes without changing the original weapon values.
    /// Returns zero if the item has no weapon statistics.

    public float GetDamage(ItemType item) {
        WeaponData data = GetStats(item);

        if (data == null) {
            return 0f;
        }

        float damage = data.TotalDamage;

        if (dayNightManager != null && dayNightManager.hardcoreMode) {
            damage *= hardcoreDamageMultiplier;
        }

        return damage;
    }

    public float TypeMultiplier(DamageType attackType, BiomeType defendType)
    {    
        if (attackType == DamageType.Fire && defendType == BiomeType.Ice)
        {
            return 2f;
        }

        else if (attackType == DamageType.Fire && defendType == BiomeType.Swamp)
        {
            return 0.5f;
        }

        else if (attackType == DamageType.Ice && defendType == BiomeType.Desert)
        {
            return 0.5f;
        }

        else if (attackType == DamageType.Ice && defendType == BiomeType.Swamp)
        {
            return 2f;
        }

        else if (attackType == DamageType.Water && defendType == BiomeType.Desert)
        {
            return 2f;
        }

        else if (attackType == DamageType.Water && defendType == BiomeType.Ice)
        {
            return 0.5f;
        }

        else
        {
            return 1f;
        }
    }
}
