using TMPro;
using UnityEngine;

/// The always-visible hotbar at the bottom of the screen. It only displays the
/// first nine inventory slots and the current selection; the data lives in
/// GridInventory and Hotbar. Positioning is done in code so the scene object
/// only needs this script.
///
/// The name of the held item shows above the bar for a moment whenever the
/// selection changes. The bar hides while the inventory menu is open, because
/// the menu shows the same slots.
public class HotbarUI : MonoBehaviour
{
    [SerializeField] private GridInventory inventory;
    [SerializeField] private Hotbar hotbar;
    [SerializeField] private float slotSize = 80f;
    [SerializeField] private float spacing = 8f;
    [SerializeField] private float bottomMargin = 20f;
    [SerializeField] private float nameShowTime = 1.6f;

    private const float NameFadeTime = 0.25f;

    private InventorySlotUI[] slots;
    private CanvasGroup group;
    private MenuTabs menu;

    private TMP_Text nameLabel;
    private float nameTimer;

    /// Builds the bar in code: nine slots with number labels, and the held-item name.
    private void Awake()
    {
        float step = slotSize + spacing;
        float width = GridInventory.HotbarSize * step - spacing;

        // Anchor to the bottom centre so the bar stays put at any resolution.
        var rt = (RectTransform)transform;
        UITheme.Anchor(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                       new Vector2(0f, bottomMargin), new Vector2(width, slotSize));

        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false; // the HUD must never block clicks or aiming

        slots = new InventorySlotUI[GridInventory.HotbarSize];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = InventorySlotUI.Create(transform, slotSize, i, false);
            ((RectTransform)slots[i].transform).anchoredPosition = new Vector2(i * step, 0f);
            slots[i].SetHotkey((i + 1).ToString());
        }

        // Outlined because it sits directly on top of the game world.
        nameLabel = UITheme.MakeText(transform, "HeldName", 26f, UITheme.TextPrimary,
                                     TextAlignmentOptions.Center, FontStyles.Bold);
        nameLabel.outlineWidth = 0.2f;
        nameLabel.outlineColor = new Color32(0, 0, 0, 255);
        UITheme.Anchor(nameLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                       new Vector2(0f, 8f), new Vector2(700f, 32f));
        nameLabel.alpha = 0f;
    }

    /// Finds the menu so the bar can hide while it is open.
    private void Start()
    {
        menu = FindFirstObjectByType<MenuTabs>(FindObjectsInactive.Include);
    }

    /// Starts listening for inventory and selection changes, then draws the current state.
    private void OnEnable()
    {
        inventory.Changed += Refresh;
        hotbar.SelectionChanged += OnSelectionChanged;
        Refresh();
    }

    /// Stops listening so a disabled bar is not updated.
    private void OnDisable()
    {
        inventory.Changed -= Refresh;
        hotbar.SelectionChanged -= OnSelectionChanged;
    }

    /// Copies the first nine inventory slots onto the bar and frames the selected one.
    private void Refresh()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].SetStack(inventory.GetSlot(i));
            slots[i].SetSelected(i == hotbar.SelectedIndex);
        }
    }

    /// Names the newly selected item so the player gets feedback on what they
    /// are holding.
    private void OnSelectionChanged()
    {
        Refresh();

        ItemStack held = hotbar.SelectedStack;
        nameTimer = held.IsEmpty ? 0f : nameShowTime;
        if (!held.IsEmpty) nameLabel.text = ItemInfo.GetName(held.type);
    }

    /// Hides the bar while the menu is open, and fades the item name out at the end of its time.
    private void Update()
    {
        bool menuOpen = menu != null && menu.gameObject.activeInHierarchy;
        group.alpha = menuOpen ? 0f : 1f;

        nameTimer = Mathf.Max(0f, nameTimer - Time.unscaledDeltaTime);
        nameLabel.alpha = Mathf.Clamp01(nameTimer / NameFadeTime);
    }
}
