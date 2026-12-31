using TMPro;
using UnityEngine;

public class CraftingGridUI : MonoBehaviour
{
    [SerializeField] private CraftingGrid grid;
    [SerializeField] private CursorStack cursorStack;
    [SerializeField] private GridInventory inventory;
    [SerializeField] private WeaponStats weaponStats;
    [SerializeField] private TMP_Text previewText;
    [SerializeField] private float slotSize = 90f;
    [SerializeField] private float spacing = 8f;
    [SerializeField] private float outputGap = 120f;
    [Range(0f, 1f)][SerializeField] private float verticalPosition = 0.75f;

    private InventorySlotUI[] gridSlots;
    private InventorySlotUI outputSlot;
    private bool quitting;

    private void Awake() => Build();

    private void OnApplicationQuit() => quitting = true;

    private void OnEnable()
    {
        grid.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        grid.Changed -= Refresh;
        if (quitting) return;

        foreach (var stack in grid.TakeAll())
            if (!inventory.TryAddItem(stack.type, stack.count))
                cursorStack.DropItems(stack.type, stack.count);
    }

    private void Build()
    {
        float step = slotSize + spacing;
        int size = CraftingGrid.Size;

        var root = new GameObject("CraftingArea", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var area = (RectTransform)root.transform;
        area.anchorMin = area.anchorMax = new Vector2(0.5f, verticalPosition);
        area.pivot = new Vector2(0.5f, 0.5f);
        area.anchoredPosition = Vector2.zero;
        area.sizeDelta = new Vector2(size * step - spacing + outputGap + slotSize, size * step - spacing);
        cursorStack.AddSafeArea(area);

        gridSlots = new InventorySlotUI[size * size];
        for (int i = 0; i < gridSlots.Length; i++)
        {
            int index = i;
            var slot = InventorySlotUI.Create(area, slotSize, index, true);
            slot.OnClick = (_, right) =>
            {
                if (right && cursorStack.Held.IsEmpty)
                {
                    ItemInspectPopup.Show(grid.GetSlot(index), (RectTransform)slot.transform);
                    return;
                }
                cursorStack.SetHeld(grid.Click(index, cursorStack.Held, right));
            };
            ((RectTransform)slot.transform).anchoredPosition =
                new Vector2((i % size) * step, -(i / size) * step);
            gridSlots[i] = slot;
        }

        outputSlot = InventorySlotUI.Create(area, slotSize, -2, true);
        outputSlot.OnClick = (_, right) =>
        {
            if (right && cursorStack.Held.IsEmpty)
            {
                ItemInspectPopup.Show(grid.Output, (RectTransform)outputSlot.transform);
                return;
            }
            cursorStack.SetHeld(grid.TakeOutput(cursorStack.Held));
        };
        ((RectTransform)outputSlot.transform).anchoredPosition =
            new Vector2(size * step - spacing + outputGap, -step);
    }

    private void Refresh()
    {
        for (int i = 0; i < gridSlots.Length; i++)
            gridSlots[i].SetStack(grid.GetSlot(i));

        outputSlot.SetStack(grid.Output);
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (previewText == null) return;

        CraftingRecipe match = grid.Match;
        if (grid.IsEmpty)
            previewText.text = "Place items in the grid to craft";
        else if (match == null)
            previewText.text = "No recipe for this combination";
        else if (grid.Output.IsEmpty)
            previewText.text = "Recipe not discovered yet";
        else
            previewText.text = ItemInfo.GetName(match.result) +
                (match.resultCount > 1 ? " × " + match.resultCount : "") +
                (ItemInfo.IsBuildingPiece(match.result) ? "" : StatsLine(match.result));
    }

    private string StatsLine(ItemType item)
    {
        if (weaponStats == null) return "";
        WeaponData data = weaponStats.GetStats(item);
        if (data == null) return "";

        return "\n" + ItemInfo.DescribeWeapon(data, "  •  ");
    }
}
