using UnityEngine;

[DisallowMultipleComponent]
public sealed class StorageChest : MonoBehaviour
{
    public const int Size = 27;
    public ChestRecord Record { get; private set; }
    public int Revision { get; private set; }
    private ChestWorld owner;
    private ItemStack[] Slots => Record.items;

    public void Bind(ChestWorld world, ChestRecord record)
    {
        owner = world;
        Record = record;
    }

    public ItemStack Read(int index) => Slots[index];

    private void Changed()
    {
        Revision++;
        owner.MarkDirty();
    }

    public void Save()
    {
        if (owner) owner.Flush();
    }

    public ItemStack Click(int index, ItemStack hand, bool right)
    {
        var result = ItemStack.Click(ref Slots[index], hand, right);
        Changed();
        return result;
    }

    public int Room(int index, ItemType type)
    {
        var dest = Slots[index];
        if (!dest.IsEmpty && dest.type != type) return 0;
        return Mathf.Max(0, ItemInfo.MaxStack(type) - dest.count);
    }

    public void Place(int index, ref ItemStack hand, int amount)
    {
        if (hand.IsEmpty) return;
        int n = Mathf.Min(amount, Mathf.Min(hand.count, Room(index, hand.type)));
        if (n <= 0) return;
        Slots[index] = new ItemStack(hand.type, Slots[index].count + n);
        hand.count -= n;
        if (hand.IsEmpty) hand = ItemStack.Empty;
        Changed();
    }

    public bool Take(int index, ItemType type, int n)
    {
        var stack = Slots[index];
        if (n <= 0 || stack.count < n || stack.type != type) return false;
        stack.count -= n;
        Slots[index] = stack.IsEmpty ? ItemStack.Empty : stack;
        Changed();
        return true;
    }

    public void Deposit(GridInventory bag, int index)
    {
        var stack = bag.GetSlot(index);
        if (stack.IsEmpty) return;
        int room = 0;
        for (int i = 0; i < Size; i++) room += Room(i, stack.type);
        int count = Mathf.Min(room, stack.count);
        if (count <= 0 || !bag.TakeAmount(index, stack.type, count)) return;
        stack.count = count;
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < Size && !stack.IsEmpty; i++)
                if (Slots[i].IsEmpty == (pass == 1)) Place(i, ref stack, stack.count);
    }

    public void Withdraw(GridInventory bag, int index)
    {
        var item = Slots[index];
        if (item.IsEmpty) return;
        int count = item.count;
        while (count > 0 && !bag.HasRoomFor(item.type, count)) count--;
        if (count > 0 && bag.StoreBackpackFirst(new ItemStack(item.type, count)))
            Take(index, item.type, count);
    }
}
