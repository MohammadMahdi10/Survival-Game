using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// A small popup showing an item's details, opened by right-clicking a slot.
/// One shared popup serves every page through a static Show call (the same
/// pattern as PromptUI), so slots and pages need no reference to it.
/// It is a rounded card with an accent bar in the item's colour, and it pops in.
public class ItemInspectPopup : MonoBehaviour
{
    private static ItemInspectPopup instance;

    [SerializeField] private WeaponStats weaponStats;   // source of sword stats

    private RectTransform popup;
    private CanvasGroup popupGroup;
    private Image accentBar;
    private TMP_Text text;
    private RectTransform anchor;   // the slot it points at
    private float appearTime;
    private bool appearing;

    /// Registers this popup as the shared one and builds it.
    private void Awake()
    {
        instance = this;
        Build();
    }

    /// Hides the popup when the menu closes.
    private void OnDisable() => Hide();

    /// Opens the popup for a stack beside the given slot. Empty stacks do nothing.
    public static void Show(ItemStack stack, RectTransform slot)
    {
        if (instance == null || stack.IsEmpty) return;
        instance.Display(stack, slot);
    }

    /// Own Canvas so the popup draws above the slots but below the carried stack.
    private void Build()
    {
        var go = new GameObject("ItemInspect", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup),
                                typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        go.transform.SetParent(transform, false);

        var canvas = go.GetComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 45;
        popupGroup = go.GetComponent<CanvasGroup>();
        popupGroup.blocksRaycasts = false; // never steals clicks from slots

        var background = go.GetComponent<Image>();
        background.sprite = UITheme.Rounded(16);
        background.type = Image.Type.Sliced;
        background.color = new Color(0.05f, 0.085f, 0.10f, 0.97f);
        background.raycastTarget = false;

        var layout = go.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(26, 22, 16, 16);
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        // The popup sizes itself to fit its text.
        var fitter = go.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        popup = (RectTransform)go.transform;
        popup.anchorMin = popup.anchorMax = new Vector2(0.5f, 0.5f);
        popup.pivot = new Vector2(0f, 1f); // grows right and down from its top-left corner

        // Decoration that must not take part in the layout.
        var border = UITheme.MakeImage(popup, "Border", UITheme.RoundedOutline(16, 2), UITheme.PanelBorder);
        UITheme.Stretch(border.rectTransform);
        border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        accentBar = UITheme.MakeImage(popup, "Accent", UITheme.Rounded(3), UITheme.Accent);
        accentBar.rectTransform.anchorMin = new Vector2(0f, 0f);
        accentBar.rectTransform.anchorMax = new Vector2(0f, 1f);
        accentBar.rectTransform.pivot = new Vector2(0f, 0.5f);
        accentBar.rectTransform.offsetMin = new Vector2(10f, 12f);
        accentBar.rectTransform.offsetMax = new Vector2(16f, -12f);
        accentBar.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        text = UITheme.MakeText(popup, "Text", 24f, UITheme.TextPrimary, TextAlignmentOptions.TopLeft);
        text.richText = true;
        text.lineSpacing = 6f;

        popup.gameObject.SetActive(false);
    }

    /// Fills the popup, places it beside the slot and starts the pop-in.
    private void Display(ItemStack stack, RectTransform slot)
    {
        anchor = slot;
        Color itemColour = ItemInfo.GetColor(stack.type);
        accentBar.color = itemColour;
        text.text = Describe(stack, itemColour);

        popup.gameObject.SetActive(true);
        LayoutRebuilder.ForceRebuildLayoutImmediate(popup); // so the size is known before positioning

        // Beside the slot, flipping to its left or sliding up if it would leave the screen.
        var corners = new Vector3[4];
        slot.GetWorldCorners(corners); // 0 bottom-left, 1 top-left, 2 top-right, 3 bottom-right
        float width = popup.rect.width * popup.lossyScale.x;
        float height = popup.rect.height * popup.lossyScale.y;

        float x = corners[2].x + 12f;
        if (x + width > Screen.width) x = corners[1].x - 12f - width;

        float y = corners[2].y;
        if (y - height < 0f) y = height;

        popup.position = new Vector3(x, y, 0f);

        appearing = true;
        appearTime = 0f;
        ApplyAppear(0f);
    }

    /// Builds the popup text: name, category, then weapon stats or the stack limit.
    private string Describe(ItemStack stack, Color itemColour)
    {
        string muted = "#" + ColorUtility.ToHtmlStringRGB(UITheme.TextMuted);
        string tint = "#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(itemColour, Color.white, 0.35f));

        var sb = new StringBuilder();
        sb.Append("<size=130%><b><color=").Append(tint).Append('>')
          .Append(ItemInfo.GetName(stack.type)).Append("</color></b></size>");
        sb.Append("\n<size=80%><color=").Append(muted).Append('>')
          .Append(ItemInfo.GetCategory(stack.type).ToUpperInvariant()).Append("</color></size>");

        WeaponData data = weaponStats != null ? weaponStats.GetStats(stack.type) : null;
        if (data != null)
        {
            sb.Append('\n');
            AppendStat(sb, muted, "Damage", data.damageMultiplier.ToString());
            AppendStat(sb, muted, "Element", data.damageType.ToString());
            AppendStat(sb, muted, "Range", data.damageRange.ToString());
            AppendStat(sb, muted, "Arc", data.damageArea + " deg");
        }
        else if (ItemInfo.MaxStack(stack.type) > 1)
        {
            sb.Append("\n<color=").Append(muted).Append(">Stacks up to ")
              .Append(ItemInfo.MaxStack(stack.type)).Append("</color>");
        }
        return sb.ToString();
    }

    /// Adds one "label    value" line to the popup text.
    private static void AppendStat(StringBuilder sb, string muted, string label, string value)
        => sb.Append("\n<color=").Append(muted).Append('>').Append(label).Append("</color><pos=105>").Append(value);

    /// Closes the popup.
    private void Hide()
    {
        anchor = null;
        appearing = false;
        if (popup != null) popup.gameObject.SetActive(false);
    }

    /// Sets the pop-in animation: fade and a small overshoot scale (k goes from 0 to 1).
    private void ApplyAppear(float k)
    {
        popupGroup.alpha = Mathf.Clamp01(k * 1.4f);
        popup.localScale = Vector3.one * Mathf.Lerp(0.88f, 1f, Ease.OutBack(k, 2.2f));
    }

    /// Plays the pop-in and closes the popup on any click or when its slot goes away.
    private void Update()
    {
        if (!popup.gameObject.activeSelf) return;

        if (appearing)
        {
            appearTime += Time.unscaledDeltaTime;
            float k = appearTime / 0.16f;
            ApplyAppear(Mathf.Clamp01(k));
            if (k >= 1f) appearing = false;
        }

        // Any new click dismisses it, and so does the slot disappearing
        // (switching tabs). The right-click that opened it doesn't, because
        // the popup appears on release, after the press has passed.
        var mouse = Mouse.current;
        bool clicked = mouse != null &&
                       (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
        if (clicked || anchor == null || !anchor.gameObject.activeInHierarchy) Hide();
    }
}
