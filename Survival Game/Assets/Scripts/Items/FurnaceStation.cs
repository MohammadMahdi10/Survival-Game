using UnityEngine;

[DisallowMultipleComponent]
public sealed class FurnaceStation : MonoBehaviour
{
    [Header("Seconds per rock")]
    [SerializeField, Min(.1f)] float swampSeconds=5f;
    [SerializeField, Min(.1f)] float plainsSeconds=15f;
    [SerializeField, Min(.1f)] float desertSeconds=30f;
    [Header("Processing")]
    [SerializeField, Min(.1f)] float secondsPerItem=5f;
    [SerializeField] GameObject embers;

    readonly ItemStack[] rocks = new ItemStack[3];
    ItemStack input, output;
    float elapsed, remaining, capacity;
    ItemType active;
    public int ActiveIndex { get; private set; } = -1;
    bool busy;
    public int Revision { get; private set; }
    public bool HasItems => !input.IsEmpty || !output.IsEmpty ||
        !rocks[0].IsEmpty || !rocks[1].IsEmpty || !rocks[2].IsEmpty;
    public float Duration => Mathf.Max(.1f,secondsPerItem);
    public float CookLeft => input.IsEmpty ? 0f : Mathf.Max(0,Duration-elapsed);
    public float Progress => Mathf.Clamp01(elapsed/Duration);
    public float BurnLeft => remaining;
    public float FuelFraction => capacity>0 ? Mathf.Clamp01(remaining/capacity) : 0f;
    public string ActiveRock => remaining>0 ? ItemInfo.GetName(active) : "Unlit";
    public float TotalFuel
    {
        get
        {
            float total=remaining;
            for (int i=0;i<3;i++) if (i!=ActiveIndex && !rocks[i].IsEmpty) total+=Seconds(rocks[i].type);
            return total;
        }
    }

    public ItemStack Slot(int slot) => slot==0 ? output : slot==1 ? input : rocks[slot-2];

    public static bool IsStone(ItemType t) => t==ItemType.PlainsStone || t==ItemType.DesertStone ||
        t==ItemType.IceStone || t==ItemType.SwampStone;

    public float Seconds(ItemType t) => t switch
    {
        ItemType.SwampStone => Mathf.Max(.1f,swampSeconds),
        ItemType.PlainsStone => Mathf.Max(.1f,plainsSeconds),
        ItemType.DesertStone => Mathf.Max(.1f,desertSeconds),
        _ => 0f
    };

    static bool Recipe(ItemType type,out ItemType result)
    {
        switch (type)
        {
            case ItemType.Sand: result=ItemType.GlassBlock; return true;
            case ItemType.Mutton: result=ItemType.CookedMutton; return true;
            default: result=default; return false;
        }
    }

    bool Ready(out ItemType result)
    {
        result=default;
        if (input.IsEmpty || !Recipe(input.type,out result)) return false;
        return output.IsEmpty || (output.type==result && output.count<ItemInfo.MaxStack(result));
    }

    public string Status
    {
        get
        {
            if (input.IsEmpty) return "Add material";
            if (!Ready(out var product)) return "Collect output";
            if (TotalFuel<=0f) return "Add fuel";
            return "Making "+ItemInfo.GetName(product);
        }
    }

    void Awake()
    {
        if (!embers) embers=transform.Find("Embers")?.gameObject;
        if (embers && embers!=gameObject) embers.SetActive(false);
    }

    bool Ignite()
    {
        for (int i=0;i<rocks.Length;i++)
        {
            if (rocks[i].IsEmpty || Seconds(rocks[i].type)<=0f) continue;
            active=rocks[i].type;
            remaining=capacity=Seconds(active);
            ActiveIndex=i;
            Revision++;
            return true;
        }
        return false;
    }

    void Update()
    {
        float dt=Time.deltaTime;
        while (dt>0f && Ready(out var product))
        {
            if (remaining<=0 && !Ignite()) break;
            float step=Mathf.Min(dt,Mathf.Min(remaining,Duration-elapsed));
            if (step>0f)
            {
                dt-=step;
                elapsed+=step;
                remaining-=step;
            }
            if (remaining<.0001f)
            {
                remaining=0;
                rocks[ActiveIndex]=ItemStack.Empty;
                ActiveIndex=-1;
                Revision++;
            }
            if (elapsed>=Duration-.0001f)
            {
                elapsed=0;
                input.count--;
                output=new ItemStack(product,output.count+1);
                Revision++;
            }
            if (step<=0f) break;
        }
        bool burning=remaining>0f && Ready(out _);
        if (embers && embers!=gameObject && embers.activeSelf!=burning) embers.SetActive(burning);
    }

    public string Deposit(GridInventory bag,int index,bool single)
    {
        if (busy) return "";
        ItemStack source=bag.GetSlot(index);
        if (source.IsEmpty) return "";
        if (source.type==ItemType.IceStone) return "Ice Rock can craft a furnace, but cannot fuel it.";
        bool fuel=Seconds(source.type)>0;
        if (!fuel && !Recipe(source.type,out _)) return "Choose sand, raw mutton or a fuel rock.";
        if (!fuel && !input.IsEmpty && input.type!=source.type) return "Remove the current input first.";
        busy=true;
        try
        {
            if (fuel)
            {
                for (int i=0;i<3;i++)
                {
                    if (!rocks[i].IsEmpty) continue;
                    if (bag.TryConsumeSlot(index,source.type))
                    {
                        rocks[i]=new ItemStack(source.type,1);
                        Revision++;
                    }
                    return "";
                }
                return "All three fuel slots are full.";
            }
            int count=Mathf.Min(single?1:source.count,ItemInfo.MaxStack(source.type)-input.count);
            if (count<=0) return "Input full";
            for (int i=0;i<count;i++)
            {
                if (!bag.TryConsumeSlot(index,source.type)) break;
                input=new ItemStack(source.type,input.count+1);
                Revision++;
            }
            return "";
        }
        finally { busy=false; }
    }

    public void Discard()
    {
        if (ActiveIndex<0) return;
        rocks[ActiveIndex]=ItemStack.Empty;
        remaining=capacity=0;
        ActiveIndex=-1;
        Revision++;
    }

    public string Withdraw(GridInventory bag,int slot,bool single)
    {
        if (busy || slot<0 || slot>4) return "";
        if (slot>=2 && slot-2==ActiveIndex) return "Burning rock locked. Finish smelting or use Discard.";
        ItemStack stack=Slot(slot);
        if (stack.IsEmpty) return "";
        int count=single?1:stack.count;
        busy=true;
        try
        {
            if (!bag.TryAddItem(stack.type,count)) return "Inventory full";
            stack.count-=count;
            if (slot==0) output=stack;
            else if (slot==1)
            {
                input=stack;
                if (input.IsEmpty) elapsed=0;
            }
            else rocks[slot-2]=stack;
            Revision++;
        }
        finally { busy=false; }
        return "";
    }
}
