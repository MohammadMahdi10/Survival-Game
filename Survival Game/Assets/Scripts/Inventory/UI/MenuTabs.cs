using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The tab bar at the top of the E menu. Each tab shows one page (Inventory,
/// Crafting, Stats) and hides the others. The menu always opens on the first
/// tab so the player always starts somewhere predictable.
///
/// This script also owns the menu's open and close animation, and the look of the
/// tab bar: a glass pill with a gold highlight that slides to the selected tab.
public class MenuTabs : MonoBehaviour
{
    [Serializable]
    public class Tab
    {
        public Button button;
        public GameObject page;
    }

    [SerializeField] private Tab[] tabs;
    // Kept so existing scenes still load; the highlight now uses the shared theme.
    [SerializeField] private Color activeColour = new Color(0.95f, 0.75f, 0.2f);
    [SerializeField] private Color inactiveColour = new Color(0.35f, 0.35f, 0.35f);

    private const float OpenTime = 0.20f;
    private const float CloseTime = 0.12f;

    private enum Phase { Idle, Opening, Closing }

    private CanvasGroup group;
    private RectTransform tabBar;
    private RectTransform highlight;
    private TMP_Text[] labels;
    private int activeIndex;
    private int inventoryTab = -1;   // the tab that shows the backpack
    private int craftingTab = -1;    // its page is shown beside the backpack, with no tab of its own
    private Spring highlightX = new Spring(0f);
    private Spring highlightW = new Spring(0f);
    private bool highlightPlaced;

    private Phase phase = Phase.Idle;
    private float phaseTime;
    private Action closeDone;

    /// True while the close animation is playing, so a second key press can't restart it.
    public bool IsClosing => phase == Phase.Closing;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        labels = new TMP_Text[tabs.Length];
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i; // copy, so each button keeps its own index
            var button = tabs[i].button;
            button.onClick.AddListener(() => Show(index));
            button.transition = Selectable.Transition.None;

            // The button keeps an almost invisible image so it still receives clicks.
            if (button.targetGraphic is Image image)
            {
                image.sprite = null;
                image.color = new Color(0f, 0f, 0f, 0.01f);
                image.raycastTarget = true;
                image.canvasRenderer.cullTransparentMesh = false;
            }

            if (tabs[i].page.GetComponent<CraftingGridUI>() != null) craftingTab = i;
            else if (inventoryTab < 0 && tabs[i].page.GetComponentInChildren<InventoryGridUI>(true) != null) inventoryTab = i;

            labels[i] = button.GetComponentInChildren<TMP_Text>();
            if (labels[i] != null)
            {
                labels[i].fontSize = 26f;
                labels[i].fontStyle = FontStyles.Bold | FontStyles.UpperCase;
                labels[i].characterSpacing = 4f;
                labels[i].alignment = TextAlignmentOptions.Center;
                labels[i].raycastTarget = false;
                labels[i].enableWordWrapping = false;
            }

            // Each page fades and slides in when it is shown.
            if (tabs[i].page.GetComponent<MenuPageFx>() == null)
                tabs[i].page.AddComponent<MenuPageFx>();
        }

        // Crafting now shares the Inventory tab, so its own tab button goes away.
        if (craftingTab >= 0 && inventoryTab >= 0)
            tabs[craftingTab].button.gameObject.SetActive(false);
        else
            craftingTab = -1;

        BuildTabBarStyle();
    }

    /// Adds the glass pill behind the tabs and the sliding highlight.
    private void BuildTabBarStyle()
    {
        if (tabs.Length == 0) return;
        tabBar = tabs[0].button.transform.parent as RectTransform;
        if (tabBar == null) return;

        var backdrop = UITheme.MakeImage(tabBar, "TabBackdrop", UITheme.Rounded(30), UITheme.PanelFill);
        backdrop.rectTransform.anchorMin = Vector2.zero;
        backdrop.rectTransform.anchorMax = Vector2.one;
        backdrop.rectTransform.offsetMin = new Vector2(-8f, -8f);
        backdrop.rectTransform.offsetMax = new Vector2(8f, 8f);
        backdrop.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        var border = UITheme.MakeImage(backdrop.transform, "Border", UITheme.RoundedOutline(30, 2), UITheme.PanelBorder);
        UITheme.Stretch(border.rectTransform);
        backdrop.transform.SetAsFirstSibling();

        var glow = UITheme.MakeImage(tabBar, "TabHighlight", UITheme.Rounded(24), UITheme.Accent);
        glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        glow.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        glow.transform.SetSiblingIndex(1);
        highlight = glow.rectTransform;
    }

    private void OnEnable()
    {
        Show(0);
        highlightPlaced = false;
        phase = Phase.Opening;
        phaseTime = 0f;
        ApplyOpenAmount(0f);
    }

    public void Show(int index)
    {
        activeIndex = index;
        for (int i = 0; i < tabs.Length; i++)
        {
            // The crafting page rides along with the inventory page.
            bool on = i == index || (i == craftingTab && index == inventoryTab);
            tabs[i].page.SetActive(on);
        }

        if (craftingTab >= 0 && index == inventoryTab) LayoutInventoryAndCrafting();
    }

    private const float CardGap = 36f;

    /// Puts the backpack on the left and the crafting card on the right, shrinking
    /// both a little if the screen is too narrow for them side by side.
    private void LayoutInventoryAndCrafting()
    {
        Transform inventoryPage = tabs[inventoryTab].page.transform;
        Transform craftingPage = tabs[craftingTab].page.transform;

        var backpack = inventoryPage.GetComponentInChildren<InventoryGridUI>(true);
        var backpackCard = inventoryPage.Find("BackpackCard") as RectTransform;
        var craftingCard = craftingPage.Find("CraftingCard") as RectTransform;
        if (backpackCard == null || craftingCard == null) return;

        // The crafting page has its own copy of the backpack, which is no longer needed.
        foreach (var extra in craftingPage.GetComponentsInChildren<InventoryGridUI>(true))
        {
            if (extra == backpack) continue;
            var extraCard = extra.transform.Find("BackpackCard") as RectTransform;
            if (extraCard != null)
            {
                extraCard.sizeDelta = Vector2.zero;   // so it can't swallow clicks as a "safe area"
                extraCard.gameObject.SetActive(false);
            }
            extra.enabled = false;
        }

        float widthA = backpackCard.sizeDelta.x;
        float widthB = craftingCard.sizeDelta.x;
        float total = widthA + CardGap + widthB;

        float available = ((RectTransform)transform).rect.width - 80f;
        float scale = available > 0f ? Mathf.Min(1f, available / total) : 1f;

        float left = -total * scale * 0.5f;
        PlaceCard(backpackCard, left, scale);
        PlaceCard(craftingCard, left + (widthA + CardGap) * scale, scale);
    }

    /// Anchors a card by its left edge at `x`, vertically centred on the page.
    private static void PlaceCard(RectTransform card, float x, float scale)
    {
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0f, 0.5f);
        card.anchoredPosition = new Vector2(x, 0f);
        card.localScale = Vector3.one * scale;
    }

    /// Plays the close animation, then calls `done` (which hides the menu).
    public void Close(Action done)
    {
        if (phase == Phase.Closing) return;
        phase = Phase.Closing;
        phaseTime = 0f;
        closeDone = done;
    }

    private void ApplyOpenAmount(float k)
    {
        group.alpha = k;
        transform.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, k);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (phase == Phase.Opening)
        {
            phaseTime += dt;
            float t = phaseTime / OpenTime;
            ApplyOpenAmount(Ease.OutCubic(t));
            if (t >= 1f)
            {
                phase = Phase.Idle;
                ApplyOpenAmount(1f);
            }
        }
        else if (phase == Phase.Closing)
        {
            phaseTime += dt;
            float t = phaseTime / CloseTime;
            ApplyOpenAmount(1f - Ease.InQuad(t));
            if (t >= 1f)
            {
                phase = Phase.Idle;
                ApplyOpenAmount(1f);
                var done = closeDone;
                closeDone = null;
                done?.Invoke();
            }
        }
    }

    /// Runs after the layout group has positioned the buttons, so the highlight can follow them.
    private void LateUpdate()
    {
        if (highlight == null || tabBar == null || activeIndex >= tabs.Length) return;

        var target = (RectTransform)tabs[activeIndex].button.transform;
        Vector3 centre = tabBar.InverseTransformPoint(target.TransformPoint(target.rect.center));
        float width = Mathf.Max(10f, target.rect.width - 6f);
        float height = Mathf.Max(10f, target.rect.height - 6f);

        float dt = Time.unscaledDeltaTime;
        if (!highlightPlaced)
        {
            highlightX = new Spring(centre.x);
            highlightW = new Spring(width);
            highlightPlaced = true;
        }
        highlightX.Step(centre.x, dt, 15f, 0.72f);
        highlightW.Step(width, dt, 15f, 0.72f);

        highlight.sizeDelta = new Vector2(highlightW.value, height);
        highlight.anchoredPosition = new Vector2(highlightX.value, centre.y);

        // The label on top of the gold highlight turns dark, the others stay soft.
        Color dark = new Color(0.07f, 0.09f, 0.10f, 1f);
        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i] == null) continue;
            Color goal = i == activeIndex ? dark : UITheme.TextMuted;
            labels[i].color = Color.Lerp(labels[i].color, goal, 1f - Mathf.Exp(-16f * dt));
        }
    }
}
