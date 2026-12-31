using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// Determines the equipped item from the selected hotbar slot.
public class EquipmentManager : MonoBehaviour
{
    [SerializeField] private GridInventory backpack;
    [SerializeField] private Hotbar hotbar;

    [Header("Debug")]
    [SerializeField] private bool enableDebugItems = true;

    public event Action Changed;

    public bool HasEquipped { get; private set; }
    public ItemType Equipped { get; private set; }

    public bool IsEquipped(ItemType type) =>
        HasEquipped && Equipped == type;

    private void OnEnable()
    {
        hotbar.SelectionChanged += Refresh;
        backpack.Changed += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        hotbar.SelectionChanged -= Refresh;
        backpack.Changed -= Refresh;
    }

    private void Update()
    {
        if (!enableDebugItems || Keyboard.current == null)
            return;

        if (Keyboard.current.f8Key.wasPressedThisFrame)
        {
            GiveFireSword();
        }
    }

    private void Refresh()
    {
        ItemStack stack = hotbar.SelectedStack;

        bool has = !stack.IsEmpty &&
                   ItemInfo.IsEquippable(stack.type);

        if (has == HasEquipped &&
            (!has || stack.type == Equipped))
            return;

        HasEquipped = has;

        if (has)
            Equipped = stack.type;

        Changed?.Invoke();
    }

    private void GiveFireSword()
    {
        if (backpack == null)
        {
            return;
        }

        if (backpack.Count(ItemType.FireSword) > 0)
        {
            return;
        }
    }
}