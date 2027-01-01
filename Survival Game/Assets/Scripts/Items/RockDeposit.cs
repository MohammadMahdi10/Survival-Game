using UnityEngine;

[DisallowMultipleComponent]
public sealed class RockDeposit : MonoBehaviour
{
    public enum Resource { Plains, Desert, Ice, Swamp, Sand }
    [SerializeField] Resource resource;
    [Tooltip("Sand only. Stone yields are determined by rock width.")]
    [SerializeField, Min(1)] int yieldCount = 3;

    public bool IsSand => resource == Resource.Sand;
    public ItemType DropType => resource switch
    {
        Resource.Desert => ItemType.DesertStone,
        Resource.Ice => ItemType.IceStone,
        Resource.Swamp => ItemType.SwampStone,
        Resource.Sand => ItemType.Sand,
        _ => ItemType.PlainsStone
    };

    public static void Attach(GameObject obj, ItemType type)
    {
        if (!obj || !FurnaceStation.IsStone(type) ||
            obj.GetComponentInChildren<RockDeposit>(true) ||
            obj.GetComponentInParent<RockDeposit>() ||
            obj.GetComponent("GatherableResource")) return;
        var node = obj.AddComponent<RockDeposit>();
        node.resource = type switch
        {
            ItemType.DesertStone => Resource.Desert,
            ItemType.IceStone => Resource.Ice,
            ItemType.SwampStone => Resource.Swamp,
            _ => Resource.Plains
        };
    }

    public void Collect(GridInventory inventory)
    {
        int count = Mathf.Max(1, yieldCount);
        if (!inventory || !isActiveAndEnabled) return;
        Vector3 at = transform.position;
        var body = GetComponentInChildren<Collider>();
        if (body) at = body.bounds.center;
        float width = IsSand ? 0f : StoneYield.Measure(gameObject, body);
        gameObject.SetActive(false);
        if (IsSand) WorldPickup.DropStack(DropType, at, count, .55f);
        else StoneYield.Drop(DropType, at, width);
    }
}
