using UnityEngine;

[DisallowMultipleComponent]
public sealed class RockDeposit : MonoBehaviour
{
    public enum Resource { Plains, Desert, Ice, Swamp, Sand }
    [SerializeField] Resource resource;
    [SerializeField,Min(1)] int yieldCount=3;

    public void Collect(GridInventory inventory)
    {
        ItemType type=resource switch
        {
            Resource.Desert=>ItemType.DesertStone,
            Resource.Ice=>ItemType.IceStone,
            Resource.Swamp=>ItemType.SwampStone,
            Resource.Sand=>ItemType.Sand,
            _=>ItemType.PlainsStone
        };
        int count=Mathf.Max(1,yieldCount);
        if (!gameObject.activeInHierarchy) return;
        if (!inventory.TryAddItem(type,count)) { PromptUI.Show("Inventory full"); return; }
        PromptUI.Show("+"+count+" "+ItemInfo.GetName(type));
        gameObject.SetActive(false);
    }
}
