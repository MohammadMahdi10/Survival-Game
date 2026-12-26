using TMPro;
using UnityEngine;

/// The always-visible hotbar at the bottom of the screen. It only displays the
/// first nine inventory slots and the current selection; the data lives in
/// GridInventory and Hotbar. Positioning is done in code so the scene object
/// only needs this script.
///
/// The selected slot floats up, and the name of the held item fades in above the
/// bar for a moment whenever the selection changes. The bar fades out while the
/// inventory menu is open, because the menu shows the same slots.
public class HotbarUI : MonoBehaviour
{
    [SerializeField] private GridInventory inventory;
    [SerializeField] private Hotbar hotbar;
    [SerializeField] private float slotSize = 80f;
    [SerializeField] private float spacing = 8f;
    [SerializeField] private float bottomMargin = 20f;
    [SerializeField] private float nameShowTime = 1.6f;

    private const float SelectedLift = 10f;

    private InventorySlotUI[] slots;
    private CanvasGroup group;
    private MenuTabs menu;

    private TMP_Text nameLabel;
    private float nameTimer;
    private float nameAlpha;
    private Spring nameOffset = new Spring(0f);

    /// Builds the bar in code: the glass backdrop, nine slots with number labels, and the held-item name.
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

        // Glass backdrop a little larger than the slots.
        const float pad = 11f;
        var card = UITheme.MakeCard(transform, "Backdrop", width, slotSize, null, 22);
        card.anchorMin = Vector2.zero;
        card.anchorMax = Vector2.one;
        card.offsetMin = new Vector2(-pad, -pad);
        card.offsetMax = new Vector2(pad, pad);
        card.SetAsFirstSibling();

        slots = new InventorySlotUI[GridInventory.HotbarSize];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = InventorySlotUI.Create(transform, slotSize, i, false);
            ((RectTransform)slots[i].transform).anchoredPosition = new Vector2(i * step, 0f);
            slots[i].SetHotkey((i + 1).ToString());
        }

        nameLabel = UITheme.MakeText(transform, "HeldName", 28f, UITheme.TextPrimary,
                                     TextAlignmentOptions.Center, FontStyles.Bold);
        nameLabel.outlineWidth = 0.22f;
        nameLabel.outlineColor = new Color32(0, 0, 0, 255);
        UITheme.Anchor(nameLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                       new Vector2(0f, 34f), new Vector2(700f, 40f));
        nameLabel.alpha = 0f;
    }

    /// Finds the menu so the bar can fade out while it is open.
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

    /// Copies the first nine inventory slots onto the bar and lifts the selected one.
    private void Refresh()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            bool isSelected = i == hotbar.SelectedIndex;
            slots[i].SetStack(inventory.GetSlot(i));
            slots[i].SetSelected(isSelected);
            slots[i].SetLift(isSelected ? SelectedLift : 0f);
        }
    }

    /// Names the newly selected item so the player gets feedback on what they
    /// are holding.
    private void OnSelectionChanged()
    {
        Refresh();

        ItemStack held = hotbar.SelectedStack;
        if (held.IsEmpty)
        {
            nameTimer = 0f;
            return;
        }

        nameLabel.text = ItemInfo.GetName(held.type);
        nameLabel.color = Color.Lerp(UITheme.TextPrimary, ItemInfo.GetColor(held.type), 0.35f);
        nameTimer = nameShowTime;
        nameOffset.value = -10f;
        nameOffset.velocity = 0f;
    }

    /// Fades the bar with the menu and animates the held-item name (fade in, hold, fade out).
    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        // Fade the whole bar out while the menu is open.
        bool menuOpen = menu != null && menu.gameObject.activeInHierarchy;
        group.alpha = Mathf.MoveTowards(group.alpha, menuOpen ? 0f : 1f, dt * 8f);

        // Held item name: fade in, hold, fade out.
        if (nameTimer > 0f) nameTimer -= dt;
        nameAlpha = Mathf.MoveTowards(nameAlpha, nameTimer > 0f ? 1f : 0f, dt * (nameTimer > 0f ? 9f : 3.5f));
        nameLabel.alpha = nameAlpha;
        nameOffset.Step(0f, dt, 16f, 0.8f);
        nameLabel.rectTransform.anchoredPosition = new Vector2(0f, 34f + nameOffset.value);
    }
}
