using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// Works out what the player is holding from the selected hotbar slot.
/// Held-item visuals and combat already read this class, so keeping its
/// public members (HasEquipped, Equipped, Changed) means they keep working
/// without edits now that equipping is just selecting a hotbar slot.
public class EquipmentManager : MonoBehaviour
{
    [SerializeField] private GridInventory backpack; // the single inventory (hotbar + backpack)
    [SerializeField] private Hotbar hotbar;

    public event Action Changed;

    public bool HasEquipped { get; private set; }
    public ItemType Equipped { get; private set; }

    public bool IsEquipped(ItemType type) => HasEquipped && Equipped == type;

    private void OnEnable()
    {
        hotbar.SelectionChanged += Refresh;
        backpack.Changed += Refresh; // the held stack can change without the selection moving
        Refresh();
    }

    private void OnDisable()
    {
        hotbar.SelectionChanged -= Refresh;
        backpack.Changed -= Refresh;
    }

    /// Recomputes the held item and only raises Changed when it really changed.
    /// The inventory changes often (every pickup), and the hand model and
    /// feedback should not rebuild every time an unrelated slot is updated.
    private void Refresh()
    {
        ItemStack stack = hotbar.SelectedStack;
        bool has = !stack.IsEmpty && ItemInfo.IsEquippable(stack.type);

        if (has == HasEquipped && (!has || stack.type == Equipped)) return;

        HasEquipped = has;
        if (has) Equipped = stack.type;
        Changed?.Invoke();
    }

    private void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current.f8Key.wasPressedThisFrame)
        {
            GiveFireSword();
        }
    }

    private void GiveFireSword()
    {
        if (IsEquipped(ItemType.FireSword))
            return;

        if (HasEquipped)
            ReturnToBackpack(Equipped);

        Equipped = ItemType.FireSword;
        HasEquipped = true;

        Changed?.Invoke();

        Debug.Log("Fire Sword equipped!");
    }
}