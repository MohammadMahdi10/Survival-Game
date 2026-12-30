using System.Collections;
using System.Collections.Generic;
using UnityEngine;


public class UseItem : MonoBehaviour
{
    public Hotbar hotbar;
    public WeaponStats weaponStats;
    public FoodManager foodManager;
    public PlayerStats playerStats;
    public MeleeCombat meleeCombat;
    public RangedCombat rangeCombat;
    public GridInventory inventory;

    void Update()
    {
        ItemType currentItem = hotbar.SelectedStack.type;
        WeaponData attackStats = weaponStats.GetStats(currentItem);
        float hungerAmount = foodManager.GetStats(currentItem);

        if (attackStats == null && hungerAmount == 0)
        {
            attackStats = new WeaponData(1, DamageType.Physical, 2f, 120f, 0.2f, false);
        }
        if (hungerAmount != 0)
        {
            if (Input.GetMouseButtonDown(0))
            {
                playerStats.GainHunger(20f);
                inventory.RemoveOne(currentItem);
                return;
            }
        }
        else
        {
            meleeCombat.Attack(attackStats);
            rangeCombat.Attack(attackStats);
        }
    }
}
