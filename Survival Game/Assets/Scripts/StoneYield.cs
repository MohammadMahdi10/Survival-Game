using UnityEngine;

public static class StoneYield
{
    public static float Width(Bounds bounds) => Mathf.Max(bounds.size.x, bounds.size.z);

    public static float Measure(GameObject root, Collider fallback)
    {
        Bounds bounds = default;
        bool found = false;
        foreach (var part in root.GetComponentsInChildren<Renderer>())
        {
            if (!(part is MeshRenderer || part is SkinnedMeshRenderer)) continue;
            if (found) bounds.Encapsulate(part.bounds);
            else bounds = part.bounds;
            found = true;
        }
        if (found && Width(bounds) > 0f) return Width(bounds);
        return fallback ? Width(fallback.bounds) : 0f;
    }

    public static void Drop(ItemType stone, Vector3 point, float width)
    {
        ItemType block;
        switch (stone)
        {
            case ItemType.PlainsStone: block = ItemType.PlainsStoneBlock; break;
            case ItemType.DesertStone: block = ItemType.DesertStoneBlock; break;
            case ItemType.SwampStone: block = ItemType.SwampStoneBlock; break;
            case ItemType.IceStone: block = ItemType.IceStoneBlock; break;
            default: return;
        }

        int count;
        int chancePerThousand;
        if (width < 1.5f)
        {
            count = Random.Range(1, 3);
            chancePerThousand = 1;
        }
        else if (width < 3f)
        {
            count = Random.Range(2, 5);
            chancePerThousand = 5;
        }
        else if (width < 6f)
        {
            count = Random.Range(4, 7);
            chancePerThousand = 20;
        }
        else
        {
            count = Random.Range(6, 9);
            chancePerThousand = 50;
        }

        for (int i = 0; i < count; i++)
            WorldPickup.DropNear(stone, point, 1.8f, 0.4f);

        if (Random.Range(0, 1000) < chancePerThousand)
            WorldPickup.DropStack(block, point, 1, .65f);
    }
}
