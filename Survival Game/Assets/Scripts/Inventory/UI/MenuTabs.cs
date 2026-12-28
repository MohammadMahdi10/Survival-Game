using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The tab bar at the top of the E menu. Each tab shows one page (Inventory,
/// Crafting, Stats) and hides the others. The menu always opens on the first
/// tab so the player always starts somewhere predictable.
///
/// This script also fades the menu in and out, and styles the tabs as
/// buttons: the open one is white with dark text, the others match the panels.
public class MenuTabs : MonoBehaviour
{
    /// One tab: its button and the page it shows.
    [Serializable]
    public class Tab
    {
        public Button button;
        public GameObject page;
    }

    [SerializeField] private Tab[] tabs;

    private const float FadeTime = 0.1f;

    private CanvasGroup group;
    private Image[] backgrounds;
    private TMP_Text[] labels;
    private int inventoryTab = -1;   // the tab that shows the backpack
    private int craftingTab = -1;    // its page is shown beside the backpack, with no tab of its own
    private Action closeDone;

    /// True while the menu is fading out, so a second key press can't restart it.
    public bool IsClosing { get; private set; }

    /// Styles the tab buttons, finds the Inventory and Crafting tabs, and hides the Crafting button.
    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        labels = new TMP_Text[tabs.Length];
        backgrounds = new Image[tabs.Length];
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i; // copy, so each button keeps its own index
            var button = tabs[i].button;
            button.onClick.AddListener(() => Show(index));
            button.transition = Selectable.Transition.None;

            if (button.targetGraphic is Image image)
            {
                image.sprite = null;
                image.raycastTarget = true;
                backgrounds[i] = image;
                UITheme.AddBorder(button.transform, UITheme.PanelBorderWidth, UITheme.PanelBorder)
                       .transform.SetAsFirstSibling(); // behind the label
            }

            if (tabs[i].page.GetComponent<CraftingGridUI>() != null) craftingTab = i;
            else if (inventoryTab < 0 && tabs[i].page.GetComponentInChildren<InventoryGridUI>(true) != null) inventoryTab = i;

            labels[i] = button.GetComponentInChildren<TMP_Text>();
            if (labels[i] != null)
            {
                labels[i].fontSize = 30f;
                labels[i].fontStyle = FontStyles.Bold;
                labels[i].alignment = TextAlignmentOptions.Center;
                labels[i].raycastTarget = false;
                labels[i].enableWordWrapping = false;
            }
        }

        // Crafting now shares the Inventory tab, so its own tab button goes away.
        if (craftingTab >= 0 && inventoryTab >= 0)
            tabs[craftingTab].button.gameObject.SetActive(false);
        else
            craftingTab = -1;

        // Only two tabs are left, so the bar narrows to keep them close together.
        ((RectTransform)tabs[0].button.transform.parent).sizeDelta = new Vector2(480f, 60f);
    }

    /// Opens on the first tab and starts fading in each time the menu is shown.
    private void OnEnable()
    {
        Show(0);
        IsClosing = false;
        group.alpha = 0f;
    }

    /// Switches to a tab. The crafting page is shown together with the inventory page.
    public void Show(int index)
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            // The crafting page rides along with the inventory page.
            bool on = i == index || (i == craftingTab && index == inventoryTab);
            tabs[i].page.SetActive(on);
            if (backgrounds[i] != null) backgrounds[i].color = i == index ? Color.white : UITheme.PanelFill;
            if (labels[i] != null) labels[i].color = i == index ? UITheme.TextDark : UITheme.TextPrimary;
        }

        if (craftingTab >= 0 && index == inventoryTab) LayoutInventoryAndCrafting();
    }

    /// Puts the crafting panel against the right edge of the backpack at the same height,
    /// so the two read as one panel with a line down the middle.
    /// Both shrink a little if the screen is too narrow.
    private void LayoutInventoryAndCrafting()
    {
        Transform inventoryPage = tabs[inventoryTab].page.transform;
        Transform craftingPage = tabs[craftingTab].page.transform;

        var backpackCard = inventoryPage.Find("BackpackCard") as RectTransform;
        var craftingCard = craftingPage.Find("CraftingCard") as RectTransform;
        if (backpackCard == null || craftingCard == null) return;

        float widthA = backpackCard.sizeDelta.x;
        float widthB = craftingCard.sizeDelta.x;
        float offsetB = widthA - UITheme.PanelBorderWidth; // the touching borders overlap into one line
        float total = offsetB + widthB;
        craftingCard.sizeDelta = new Vector2(widthB, backpackCard.sizeDelta.y);

        float available = ((RectTransform)transform).rect.width - 80f;
        float scale = available > 0f ? Mathf.Min(1f, available / total) : 1f;

        float left = -total * scale * 0.5f;
        PlaceCard(backpackCard, left, scale);
        PlaceCard(craftingCard, left + offsetB * scale, scale);
    }

    /// Anchors a card by its left edge at `x`, vertically centred on the page.
    private static void PlaceCard(RectTransform card, float x, float scale)
    {
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0f, 0.5f);
        card.anchoredPosition = new Vector2(x, 0f);
        card.localScale = Vector3.one * scale;
    }

    /// Fades the menu out, then calls `done` (which hides the menu).
    public void Close(Action done)
    {
        if (IsClosing) return;
        IsClosing = true;
        closeDone = done;
    }

    /// Fades towards open or closed, and calls the close callback once it is invisible.
    private void Update()
    {
        group.alpha = Mathf.MoveTowards(group.alpha, IsClosing ? 0f : 1f, Time.unscaledDeltaTime / FadeTime);
        if (!IsClosing || group.alpha > 0f) return;

        IsClosing = false;
        var done = closeDone;
        closeDone = null;
        done?.Invoke();
    }
}
