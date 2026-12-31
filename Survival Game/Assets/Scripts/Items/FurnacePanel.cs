using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class FurnacePanel : MonoBehaviour
{
    [SerializeField] InventoryToggle inventoryToggle;
    [SerializeField] PlayerMovement movement;
    [SerializeField] MonoBehaviour mouseLook;
    [Tooltip("Optional scripts that handle attacking, interaction or independently reading the mouse.")]
    [SerializeField] MonoBehaviour[] suspendWhileOpen;
    readonly List<MonoBehaviour> paused=new();
    FurnaceStation station;
    GridInventory bag;
    GameObject screen;
    RectTransform card;
    InventorySlotUI[] storage, slots;
    TMP_Text status,heat,notice;
    Image meter, coal;
    int shown=-1, second=-1, tenth=-1, reserve=-1;
    TMP_Text countdown, total, activeRock, discardText;
    GameObject discardButton;
    float confirmUntil;
    float noticeUntil;
    CursorLockMode oldLock;
    bool oldVisible;
    int closedFrame=-1;
    public bool IsOpen => screen && screen.activeSelf;
    public bool BlocksBuilding => IsOpen || Time.frameCount==closedFrame;
    static readonly Color32 Brass=new(244,191,107,255);
    static readonly Color32 Ivory=new(247,236,211,255);
    static readonly Color32 Muted=new(191,182,162,255);
    static readonly Color32 Dark=new(30,29,28,255);
    static readonly Color32 Line=new(107,88,61,255);

    void Pause(MonoBehaviour script)
    {
        if (!script || script==this || !script.enabled || script is GridBuilder) return;
        paused.Add(script);
        script.enabled=false;
    }

    public void Open(FurnaceStation target,GridInventory inventory)
    {
        if (BlocksBuilding || !target || !inventory || !isActiveAndEnabled) return;
        if (!movement) movement=GetComponentInParent<PlayerMovement>();
        if (!inventoryToggle) inventoryToggle=FindFirstObjectByType<InventoryToggle>();
        if (!inventoryToggle || !movement || !mouseLook)
        {
            Debug.LogError("Assign Inventory Toggle, Movement and Mouse Look in Furnace Panel.",this);
            return;
        }
        station=target;
        bag=inventory;
        if (!screen || storage.Length!=bag.SlotCount)
        {
            if (screen) Destroy(screen);
            Build();
        }
        oldLock=Cursor.lockState;
        oldVisible=Cursor.visible;
        movement.StopMovement();
        Pause(movement);
        Pause(mouseLook);
        Pause(inventoryToggle);
        if (suspendWhileOpen!=null) foreach (var item in suspendWhileOpen) Pause(item);
        Cursor.lockState=CursorLockMode.None;
        Cursor.visible=true;
        bag.Changed+=RefreshBag;
        noticeUntil=confirmUntil=0;
        second=tenth=reserve=shown=-1;
        screen.SetActive(true);
        RefreshBag();
        Refresh();
    }

    public void Close()
    {
        if (!IsOpen && !bag && paused.Count==0) return;
        closedFrame=Time.frameCount;
        if (screen) screen.SetActive(false);
        if (bag) bag.Changed-=RefreshBag;
        station=null;
        bag=null;
        foreach (var script in paused) if (script) script.enabled=true;
        paused.Clear();
        Cursor.lockState=oldLock;
        Cursor.visible=oldVisible;
    }

    void OnDisable() => Close();
    void OnDestroy() { if (screen) Destroy(screen); }
    void LateUpdate()
    {
        if (!IsOpen) return;
        var keyboard=Keyboard.current;
        if (!station || !station.isActiveAndEnabled || !bag ||
            (keyboard!=null && (keyboard.eKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)))
        {
            Close();
            return;
        }
        Refresh();
    }

    void RefreshBag()
    {
        if (!bag || storage==null) return;
        for (int i=0;i<storage.Length;i++) storage[i].SetStack(bag.GetSlot(i));
    }

    void Feedback(string message)
    {
        notice.text=message;
        noticeUntil=Time.unscaledTime+(string.IsNullOrEmpty(message)?0:1.8f);
        shown=-1;
        RefreshBag();
        Refresh();
    }

    static string Clock(int seconds) => $"{seconds/60:00}:{seconds%60:00}";

    void DiscardFuel()
    {
        if (!station || station.ActiveIndex<0) return;
        if (Time.unscaledTime>=confirmUntil)
        {
            confirmUntil=Time.unscaledTime+2f;
            return;
        }
        station.Discard();
        confirmUntil=0;
        Feedback("Remaining heat discarded.");
    }

    void Refresh()
    {
        if (!station) return;
        meter.rectTransform.sizeDelta=new Vector2(234*station.Progress,8);
        coal.rectTransform.sizeDelta=new Vector2(234*station.FuelFraction,8);
        if (Time.unscaledTime>=noticeUntil)
        {
            notice.text="Click a rock to load one. Left click moves a stack. Right click moves one.";
            notice.color=Muted;
        }
        else notice.color=Brass;
        int time=Mathf.CeilToInt(station.BurnLeft);
        int cook=Mathf.CeilToInt(station.CookLeft*10f);
        int all=Mathf.CeilToInt(station.TotalFuel);
        if (time!=second) { second=time; heat.text=Clock(time); }
        if (cook!=tenth) { tenth=cook; countdown.text=$"{cook/10f:0.0} s"; }
        if (reserve!=all) { reserve=all; total.text="Total fuel    "+Clock(all); }
        if (shown!=station.Revision)
        {
            confirmUntil=0;
            shown=station.Revision;
            for (int i=0;i<5;i++)
            {
                slots[i].SetStack(station.Slot(i));
                slots[i].SetSelected(i>=2 && station.ActiveIndex==i-2);
            }
            status.text=station.Status;
            activeRock.text=station.ActiveRock;
            discardButton.SetActive(station.ActiveIndex>=0);
            discardText.gameObject.SetActive(station.ActiveIndex>=0);
        }
        discardText.text=Time.unscaledTime<confirmUntil ? "Confirm" : "Discard";
    }

    static RectTransform Rect(Transform parent,string label,float x,float y,float width,float height)
    {
        var obj=new GameObject(label,typeof(RectTransform));
        var r=(RectTransform)obj.transform;
        r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
        r.anchoredPosition=new Vector2(x,-y);
        r.sizeDelta=new Vector2(width,height);
        return r;
    }

    Image Block(string name,float x,float y,float w,float h,Color colour)
    {
        var obj=Rect(card,name,x,y,w,h);
        var image=obj.gameObject.AddComponent<Image>();
        image.color=colour;
        image.raycastTarget=false;
        return image;
    }

    TMP_Text Label(string value,float x,float y,float w,float h,float size,Color colour,
        TextAlignmentOptions alignment=TextAlignmentOptions.Left)
    {
        var obj=Rect(card,"Label",x,y,w,h);
        var text=obj.gameObject.AddComponent<TextMeshProUGUI>();
        text.text=value;
        text.fontSize=size;
        text.color=colour;
        text.alignment=alignment;
        text.enableWordWrapping=false;
        text.raycastTarget=false;
        return text;
    }

    Image Gauge(float x,float y,float width,Color colour)
    {
        Block("Track",x,y,width,9,new Color32(70,62,51,255));
        var image=Block("Fill",x,y,width,9,colour);
        image.rectTransform.sizeDelta=new Vector2(0,8);
        return image;
    }

    void Build()
    {
        screen=new GameObject("Furnace interface",typeof(RectTransform),typeof(Canvas),
            typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas=screen.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder=900;
        int rows=Mathf.CeilToInt(bag.BackpackSize/9f);
        float h=620+rows*74;
        var scaler=screen.GetComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1220,Mathf.Max(h+65,780));
        scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        var shade=Rect(screen.transform,"Shade",0,0,0,0);
        shade.anchorMin=Vector2.zero;
        shade.anchorMax=Vector2.one;
        shade.gameObject.AddComponent<Image>().color=new Color(0,0,0,.64f);
        card=Rect(shade,"Furnace",0,0,756,h);
        card.anchorMin=card.anchorMax=card.pivot=Vector2.one*.5f;
        card.gameObject.AddComponent<Image>().color=Dark;
        Block("Trim",0,0,756,4,Brass);
        Label("FURNACE",46,19,390,44,32,Ivory).fontStyle=FontStyles.Bold;
        var close=Block("Close",650,20,70,40,Line);
        close.raycastTarget=true;
        var button=close.gameObject.AddComponent<Button>();
        button.targetGraphic=close;
        button.onClick.AddListener(Close);
        Label("Close",650,20,70,40,16,Ivory,TextAlignmentOptions.Center);
        Block("Divider",46,77,664,1,Line);
        Block("Firebox",46,95,366,352,new Color32(40,37,34,255));
        Block("Separator",429,96,1,350,Line);
        const TextAlignmentOptions middle=TextAlignmentOptions.Center;
        Label("OUTPUT",54,133,119,32,16,Brass,middle);
        Label("INPUT",54,235,119,32,16,Muted,middle);
        Label("FUEL",54,350,119,32,16,Muted,middle);
        slots=new InventorySlotUI[5];
        for (int i=0;i<5;i++)
        {
            int index=i;
            float x=i<2 ? 247 : 167+(i-2)*80;
            float y=i==0?110:i==1?213:330;
            float side=i==0?82:71;
            float px=x+(71-side)*.5f;
            Block("Rim",px-2,y-2,side+4,side+4,i==0?Brass:Line);
            var slot=InventorySlotUI.Create(card,side,i,true);
            ((RectTransform)slot.transform).anchoredPosition=new Vector2(px,-y);
            slot.OnClick=(_,single)=>{if(station && bag) Feedback(station.Withdraw(bag,index,single));};
            slots[i]=slot;
        }
        Label("SMELTING",457,100,150,28,15,Brass);
        countdown=Label("",595,96,96,34,23,Ivory,TextAlignmentOptions.Right);
        status=Label("",457,130,248,34,18,Ivory);
        meter=Gauge(457,172,234,Brass);
        Label("ACTIVE FUEL",457,202,150,28,15,Brass);
        heat=Label("",595,198,96,34,23,Ivory,TextAlignmentOptions.Right);
        activeRock=Label("",457,233,234,29,17,Ivory);
        coal=Gauge(457,271,234,new Color32(219,103,55,255));
        total=Label("",457,296,156,30,16,Muted);
        var discard=Block("Discard",616,295,78,32,Line);
        discard.raycastTarget=true;
        discardButton=discard.gameObject;
        var discardAction=discardButton.AddComponent<Button>();
        discardAction.targetGraphic=discard;
        discardAction.onClick.AddListener(DiscardFuel);
        discardText=Label("Discard",616,295,78,32,14,Ivory,middle);
        Label("Sand to glass",457,352,243,25,16,Muted);
        Label("Raw mutton to cooked mutton",457,378,248,25,16,Muted);
        Label("Ice Rock cannot burn",457,404,243,25,16,Brass);
        Block("Divider",46,457,664,1,Line);
        Label("BACKPACK",46,463,365,30,16,Brass);
        Label("E or Esc to close",470,463,238,30,15,Muted,TextAlignmentOptions.Right);
        storage=new InventorySlotUI[bag.SlotCount];
        for (int i=0;i<storage.Length;i++)
        {
            int index=i;
            bool hot=i<GridInventory.HotbarSize;
            int k=hot?i:i-GridInventory.HotbarSize;
            float y=499+(hot?rows*74+10:k/9*74);
            var slot=InventorySlotUI.Create(card,68,i,true);
            ((RectTransform)slot.transform).anchoredPosition=new Vector2(48+k%9*74,-y);
            if (hot) slot.SetHotkey((i+1).ToString());
            slot.OnClick=(_,single)=>{if(station && bag) Feedback(station.Deposit(bag,index,single));};
            storage[i]=slot;
        }
        notice=Label("",28,h-37,700,26,15,Muted,TextAlignmentOptions.Center);
        screen.SetActive(false);
    }
}
