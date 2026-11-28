using UnityEngine;

/// The always-visible hotbar at the bottom of the screen. It only displays the
/// first nine inventory slots and the current selection; the data lives in
/// GridInventory and Hotbar. Positioning is done in code so the scene object
/// only needs this script.
public class HotbarUI : MonoBehaviour
{
    [SerializeField] private GridInventory inventory;
    [SerializeField] private Hotbar hotbar;
    [SerializeField] private float slotSize = 80f;
    [SerializeField] private float spacing = 8f;
    [SerializeField] private float bottomMargin = 20f;

    private InventorySlotUI[] slots;

    private void Awake()
    {
        float step = slotSize + spacing;

        // Anchor to the bottom centre so the bar stays put at any resolution.
        var rt = (RectTransform)transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, bottomMargin);
        rt.sizeDelta = new Vector2(GridInventory.HotbarSize * step - spacing, slotSize);

        slots = new InventorySlotUI[GridInventory.HotbarSize];
        for (int i = 0; i < slots.Length; i++)
        {
            // Not interactive: the HUD must never block clicks or aiming.
            slots[i] = InventorySlotUI.Create(transform, slotSize, i, false);
            ((RectTransform)slots[i].transform).anchoredPosition = new Vector2(i * step, 0f);
            slots[i].SetHotkey((i + 1).ToString());
        }
    }

    private void OnEnable()
    {
        inventory.Changed += Refresh;
        hotbar.SelectionChanged += OnSelectionChanged;
        Refresh();
    }

    private void OnDisable()
    {
        inventory.Changed -= Refresh;
        hotbar.SelectionChanged -= OnSelectionChanged;
    }

    private void Refresh()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].SetStack(inventory.GetSlot(i));
            slots[i].SetSelected(i == hotbar.SelectedIndex);
        }
    }

    /// Names the newly selected item so the player gets feedback on what they
    /// are holding, replacing the old "Equipped X" message.
    private void OnSelectionChanged()
    {
        Refresh();
        ItemStack held = hotbar.SelectedStack;
        if (!held.IsEmpty) PromptUI.Show(ItemInfo.GetName(held.type));
    }
}