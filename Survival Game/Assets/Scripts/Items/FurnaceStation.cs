using UnityEngine;

[DisallowMultipleComponent]
public sealed class FurnaceStation : MonoBehaviour
{
    [Header("Seconds per stone")]
    [SerializeField, Min(.1f)] float swampSeconds = 5f;
    [SerializeField, Min(.1f)] float plainsSeconds = 15f;
    [SerializeField, Min(.1f)] float desertSeconds = 30f;
    [Header("Processing")]
    [SerializeField, Min(.1f)] float secondsPerItem = 5f;
    [SerializeField] GameObject embers;

    ItemStack fuel;
    ItemStack input, output;
    double elapsed, remaining;
    float capacity;
    ItemType active;
    public int ActiveIndex { get; private set; } = -1;
    bool busy;
    public int Revision { get; private set; }
    public bool HasItems => !input.IsEmpty || !output.IsEmpty || !fuel.IsEmpty;
    public bool SpreadingFuel { get; set; }
    public float Duration => Mathf.Max(.1f, secondsPerItem);
    public float CookLeft => input.IsEmpty ? 0f : Mathf.Max(0, Duration - (float)elapsed);
    public float Progress => Mathf.Clamp01((float)(elapsed / Duration));
    public float BurnLeft => (float)remaining;
    public float FuelFraction => capacity > 0 ? Mathf.Clamp01((float)(remaining / capacity)) : 0f;
    public string ActiveRock => remaining > 0 ? ItemInfo.GetName(active) : "Unlit";
    public float TotalFuel => (float)remaining + (fuel.IsEmpty ? 0f : fuel.count * Seconds(fuel.type));

    public ItemStack Slot(int slot) => slot switch
    {
        0 => output,
        1 => input,
        2 => fuel,
        _ => ItemStack.Empty
    };

    public static bool IsStone(ItemType t) => t == ItemType.PlainsStone || t == ItemType.DesertStone ||
        t == ItemType.IceStone || t == ItemType.SwampStone;

    public float Seconds(ItemType t) => t switch
    {
        ItemType.SwampStone => Mathf.Max(.1f, swampSeconds),
        ItemType.PlainsStone => Mathf.Max(.1f, plainsSeconds),
        ItemType.DesertStone => Mathf.Max(.1f, desertSeconds),
        _ => 0f
    };

    static bool Recipe(ItemType type, out ItemType result)
    {
        switch (type)
        {
            case ItemType.Sand: result = ItemType.GlassBlock; return true;
            case ItemType.Mutton: result = ItemType.CookedMutton; return true;
            default: result = default; return false;
        }
    }

    bool Ready(out ItemType result)
    {
        result = default;
        if (input.IsEmpty || !Recipe(input.type, out result)) return false;
        return output.IsEmpty || (output.type == result && output.count < ItemInfo.MaxStack(result));
    }

    void Awake()
    {
        if (!embers) embers = transform.Find("Embers")?.gameObject;
        if (embers && embers != gameObject) embers.SetActive(false);
    }

    bool Ignite()
    {
        if (fuel.IsEmpty || Seconds(fuel.type) <= 0f) return false;
        active = fuel.type;
        if (--fuel.count == 0) fuel = ItemStack.Empty;
        remaining = capacity = Seconds(active);
        ActiveIndex = 0;
        Revision++;
        return true;
    }

    void Update() => Advance(Time.deltaTime);


    private void Advance(double dt)
    {
        while (dt > 0f && Ready(out var product))
        {
            if (remaining <= 0 && (SpreadingFuel || !Ignite())) break;
            double step = System.Math.Min(dt, System.Math.Min(remaining, Duration - elapsed));
            if (step > 0f)
            {
                dt -= step;
                elapsed += step;
                remaining -= step;
            }
            if (remaining <= 1e-8)
            {
                remaining = 0;
                ActiveIndex = -1;
                Revision++;
            }
            if (elapsed >= Duration - 1e-8)
            {
                elapsed = 0;
                if (--input.count == 0) input = ItemStack.Empty;
                output = new ItemStack(product, output.count + 1);
                Revision++;
            }
            if (step <= 0f) break;
        }
        SyncFire();
    }

    private void SyncFire()
    {
        bool burning = remaining > 0f && Ready(out _);
        if (embers && embers != gameObject && embers.activeSelf != burning) embers.SetActive(burning);
    }


    public bool CanDrag(int slot) => slot >= 0 && slot < 3 && !Slot(slot).IsEmpty;

    void AddToSlot(int slot, ItemType type, int amount)
    {
        if (slot == 1) input = new ItemStack(type, input.count + amount);
        else fuel = new ItemStack(type, fuel.count + amount);
        Revision++;
        SyncFire();
    }

    public bool ReclaimFuel(int slot, ItemType type, int amount)
    {
        if (!SpreadingFuel || busy || slot != 2 || amount <= 0) return false;
        var stack = fuel;
        if (stack.type != type || stack.count < amount) return false;
        stack.count -= amount;
        fuel = stack.IsEmpty ? ItemStack.Empty : stack;
        Revision++;
        return true;
    }

    public bool DepositAt(GridInventory bag, int index, int target, bool single)
    {
        if (!bag || busy) return false;
        var source = bag.GetSlot(index);
        if (source.IsEmpty) return false;
        int amount = Mathf.Min(single ? 1 : source.count, Room(target, source.type));
        if (amount <= 0) return false;
        busy = true;
        try
        {
            if (!bag.TakeAmount(index, source.type, amount)) return false;
            AddToSlot(target, source.type, amount);
            return true;
        }
        finally { busy = false; }
    }

    public void QuickLoad(GridInventory bag, int index)
    {
        if (!bag || busy) return;
        var source = bag.GetSlot(index);
        if (source.IsEmpty) return;
        DepositAt(bag, index, IsStone(source.type) ? 2 : 1, false);
    }

    public bool WithdrawAt(GridInventory bag, int slot, int target, bool single, int limit = int.MaxValue)
    {
        if (!bag || busy || !CanDrag(slot)) return false;
        var stack = Slot(slot);
        int amount = single ? 1 : Mathf.Min(limit, stack.count);
        if (target >= 0)
        {
            var dest = bag.GetSlot(target);
            if (!dest.IsEmpty && dest.type != stack.type) return false;
            amount = Mathf.Min(amount, ItemInfo.MaxStack(stack.type) - dest.count);
        }
        if (amount <= 0) return false;
        busy = true;
        try
        {
            if (!bag.StoreAt(target, new ItemStack(stack.type, amount))) return false;
            stack.count -= amount;
            if (stack.IsEmpty) stack = ItemStack.Empty;
            if (slot == 0) output = stack;
            else if (slot == 1) { input = stack; if (stack.IsEmpty) elapsed = 0; }
            else fuel = stack;
            Revision++;
            return true;
        }
        finally { busy = false; SyncFire(); }
    }


    public string Deposit(GridInventory bag, int index, bool single)
    {
        if (bag) DepositAt(bag, index, IsStone(bag.GetSlot(index).type) ? 2 : 1, single);
        return "";
    }

    public string Withdraw(GridInventory bag, int slot, bool single)
    {
        WithdrawAt(bag, slot, -1, single);
        return "";
    }

    public int Room(int slot, ItemType type)
    {
        if (slot < 1 || slot > 2 || busy) return 0;
        if (slot == 1)
        {
            if (!Recipe(type, out _) || (!input.IsEmpty && input.type != type)) return 0;
            return ItemInfo.MaxStack(type) - input.count;
        }
        if (Seconds(type) <= 0 || (remaining > 0 && active != type)) return 0;
        if (!fuel.IsEmpty && fuel.type != type) return 0;
        return Mathf.Max(0, ItemInfo.MaxStack(type) - fuel.count);
    }

    public void PlaceHeld(int slot, ref ItemStack hand, int count)
    {
        if (hand.IsEmpty) return;
        int n = Mathf.Min(Mathf.Min(hand.count, count), Room(slot, hand.type));
        if (n <= 0) return;
        AddToSlot(slot, hand.type, n);
        hand.count -= n;
        if (hand.IsEmpty) hand = ItemStack.Empty;
    }

    public ItemStack Click(int slot, ItemStack hand, bool right)
    {
        if (busy || slot < 0 || slot > 2) return hand;
        if (hand.IsEmpty || slot == 0)
        {
            if (!CanDrag(slot)) return hand;
            var s = Slot(slot);
            if (!hand.IsEmpty && s.type != hand.type) return hand;
            int n = Mathf.Min(right ? (s.count + 1) / 2 : s.count, ItemInfo.MaxStack(s.type) - hand.count);
            if (n <= 0) return hand;
            hand = new ItemStack(s.type, hand.count + n);
            s.count -= n;
            if (s.IsEmpty) s = ItemStack.Empty;
            if (slot == 0) output = s;
            else if (slot == 1) { input = s; if (s.IsEmpty) elapsed = 0; }
            else fuel = s;
            Revision++;
            SyncFire();
        }
        else if (slot == 1 && !right && !input.IsEmpty && input.type != hand.type && Recipe(hand.type, out _))
        {
            var previous = input;
            input = hand;
            hand = previous;
            elapsed = 0;
            Revision++;
            SyncFire();
        }
        else PlaceHeld(slot, ref hand, right ? 1 : hand.count);
        return hand;
    }
}
