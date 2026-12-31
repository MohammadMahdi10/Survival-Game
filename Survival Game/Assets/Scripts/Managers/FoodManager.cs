using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FoodManager : MonoBehaviour
{
    private Dictionary<ItemType, float> FoodStats;

    private Dictionary<ItemType, float> Stats
    {
        get
        {
            if (FoodStats == null)
            {
                FoodStats = new Dictionary<ItemType, float>
                {
                    [ItemType.Mutton] = 10f
                };
            }
            return FoodStats;
        }
    }

    public float GetStats(ItemType item)
    {
        return Stats.TryGetValue(item, out var data)
            ? data
            : 0;
    }
}
