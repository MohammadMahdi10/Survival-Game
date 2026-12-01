using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// A small popup showing an item's details, opened by right-clicking a slot.
/// One shared popup serves every page through a static Show call (the same
/// pattern as PromptUI), so slots and pages need no reference to it.
public class ItemInspectPopup : MonoBehaviour
{
    private static ItemInspectPopup instance;

    [SerializeField] private WeaponStats weaponStats;   // source of sword stats

    private RectTransform popup;
    private TMP_Text text;
    private RectTransform anchor;   // the slot it points at

    private void Awake()
    {
        instance = this;
        Build();
    }

    private void OnDisable() => Hide();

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
        go.GetComponent<CanvasGroup>().blocksRaycasts = false; // never steals clicks from slots

        go.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.08f, 0.95f);

        var layout = go.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 10, 10);
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        // The popup sizes itself to fit its text.
        var fitter = go.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        popup = (RectTransform)go.transform;
        popup.anchorMin = popup.anchorMax = new Vector2(0.5f, 0.5f);
        popup.pivot = new Vector2(0f, 1f); // grows right and down from its top-left corner

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(popup, false);
        text = textGo.GetComponent<TextMeshProUGUI>();
        text.fontSize = 24;
        text.color = Color.white;
        text.enableWordWrapping = false;
        text.raycastTarget = false;

        popup.gameObject.SetActive(false);
    }

    private void Display(ItemStack stack, RectTransform slot)
    {
        anchor = slot;
        text.text = Describe(stack);
        popup.gameObject.SetActive(true);
        LayoutRebuilder.ForceRebuildLayoutImmediate(popup); // so the size is known before positioning

        // Beside the slot, flipping to its left or sliding up if it would leave the screen.
        var corners = new Vector3[4];
        slot.GetWorldCorners(corners); // 0 bottom-left, 1 top-left, 2 top-right, 3 bottom-right
        float width = popup.rect.width * popup.lossyScale.x;
        float height = popup.rect.height * popup.lossyScale.y;

        float x = corners[2].x + 8f;
        if (x + width > Screen.width) x = corners[1].x - 8f - width;

        float y = corners[2].y;
        if (y - height < 0f) y = height;

        popup.position = new Vector3(x, y, 0f);
    }

    private string Describe(ItemStack stack)
    {
        var sb = new StringBuilder();
        sb.Append("<b>").Append(ItemInfo.GetName(stack.type)).Append("</b>");

        WeaponData data = weaponStats != null ? weaponStats.GetStats(stack.type) : null;
        if (data != null)
            sb.Append('\n').Append(ItemInfo.DescribeWeapon(data, "\n"));
        else if (ItemInfo.MaxStack(stack.type) > 1)
            sb.Append("\nStacks up to ").Append(ItemInfo.MaxStack(stack.type));

        return sb.ToString();
    }

    private void Hide()
    {
        anchor = null;
        if (popup != null) popup.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!popup.gameObject.activeSelf) return;

        // Any new click dismisses it, and so does the slot disappearing
        // (switching tabs). The right-click that opened it doesn't, because
        // the popup appears on release, after the press has passed.
        var mouse = Mouse.current;
        bool clicked = mouse != null &&
                       (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
        if (clicked || anchor == null || !anchor.gameObject.activeInHierarchy) Hide();
    }
}