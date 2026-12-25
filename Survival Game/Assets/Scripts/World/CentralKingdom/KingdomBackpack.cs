using UnityEngine;

// Scene inventory reference for a kingdom instantiated from a prefab.
[DisallowMultipleComponent]
public sealed class KingdomBackpack : MonoBehaviour
{
    public GridInventory backpack;
    private void Reset() => backpack=GetComponentInChildren<GridInventory>(true);
}
