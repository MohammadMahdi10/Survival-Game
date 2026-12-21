using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// One visual inventory slot. The HUD hotbar, the inventory menu, the crafting
/// grid and the carried cursor stack all share this one definition of what a slot
/// looks like. A slot shows an icon, a stack count and an optional hotkey number,
/// and it animates: it grows slightly under the pointer, pops when an item is
/// added, and can pulse to show a crafting result is ready.
///
/// All the motion happens on a child "Body" so the parent's position (set by the
/// grid layouts) is never touched by the animation.
public class InventorySlotUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    private const int Radius = 14;

    /// Set by whoever owns the slot. The slot only reports clicks and hovers,
    /// it never edits the inventory itself.
    public Action<int, bool> OnClick;   // (slot index, was it a right click)
    public Action<int> OnHover;         // slot index, or -1 when the pointer leaves

    public int Index { get; private set; }

    private RectTransform body;
    private CanvasGroup group;
    private Image background;
    private Image glow;
    private Image icon;
    private Image rim;
    private Image selectFrame;
    private Image flash;
    private TMP_Text countText;
    private TMP_Text hotkeyText;

    private bool interactive;
    private bool hovered;
    private bool selected;
    private bool highlighted;
    private ItemStack current;

    private Spring scale = new Spring(1f);
    private Spring lift = new Spring(0f);
    private float scaleTarget = 1f;
    private float liftTarget;
    private float flashAmount;
    private float pulseTime;
    private bool introActive;
    private float introDelay;
    private float introAlpha = 1f;
    private bool animating;

    /// Builds a slot. Non-interactive slots (the HUD hotbar, the cursor stack)
    /// don't block raycasts, so they never steal clicks from the menu beneath.
    public static InventorySlotUI Create(Transform parent, float size, int index, bool interactive)
    {
        var go = new GameObject("Slot " + index, typeof(RectTransform), typeof(Image), typeof(InventorySlotUI));
        go.transform.SetParent(parent, false);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
        rt.sizeDelta = new Vector2(size, size);

        var slot = go.GetComponent<InventorySlotUI>();
        slot.Index = index;
        slot.interactive = interactive;

        // An (almost) invisible image that receives the pointer events for the whole slot.
        var hit = go.GetComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0.01f);
        hit.raycastTarget = interactive;
        hit.canvasRenderer.cullTransparentMesh = false;

        slot.Build(size);
        slot.SetStack(ItemStack.Empty);
        slot.RefreshStyle();
        return slot;
    }

    /// Creates the layers of a slot: shadow, background, glow, icon, rim, selection frame, flash, count and hotkey.
    private void Build(float size)
    {
        var bodyGo = new GameObject("Body", typeof(RectTransform), typeof(CanvasGroup));
        bodyGo.transform.SetParent(transform, false);
        body = (RectTransform)bodyGo.transform;
        UITheme.Stretch(body);
        group = bodyGo.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;

        var shadow = UITheme.MakeImage(body, "Shadow", UITheme.Shadow(Radius, 10), new Color(0f, 0f, 0f, 0.40f));
        shadow.rectTransform.anchorMin = Vector2.zero;
        shadow.rectTransform.anchorMax = Vector2.one;
        shadow.rectTransform.offsetMin = new Vector2(-10f, -14f);
        shadow.rectTransform.offsetMax = new Vector2(10f, 6f);

        background = UITheme.MakeImage(body, "Background", UITheme.Rounded(Radius), UITheme.SlotFill);
        UITheme.Stretch(background.rectTransform);

        glow = UITheme.MakeImage(body, "Glow", UITheme.SoftCircle(), Color.clear);
        UITheme.Stretch(glow.rectTransform, size * 0.04f);

        icon = UITheme.MakeImage(body, "Icon", null, Color.white);
        icon.preserveAspect = true;
        UITheme.Stretch(icon.rectTransform, size * 0.13f);

        rim = UITheme.MakeImage(body, "Rim", UITheme.RoundedOutline(Radius, 2), UITheme.SlotBorder);
        UITheme.Stretch(rim.rectTransform);

        selectFrame = UITheme.MakeImage(body, "Selected", UITheme.RoundedOutline(Radius, 4), Color.clear);
        UITheme.Stretch(selectFrame.rectTransform, -2f);

        flash = UITheme.MakeImage(body, "Flash", UITheme.Rounded(Radius), Color.clear);
        UITheme.Stretch(flash.rectTransform);

        countText = UITheme.MakeText(body, "Count", size * 0.27f, Color.white,
                                     TextAlignmentOptions.BottomRight, FontStyles.Bold);
        UITheme.Stretch(countText.rectTransform, 6f);
        countText.outlineWidth = 0.25f;
        countText.outlineColor = new Color32(0, 0, 0, 255);

        hotkeyText = UITheme.MakeText(body, "Hotkey", size * 0.19f, UITheme.TextMuted,
                                      TextAlignmentOptions.TopLeft, FontStyles.Bold);
        UITheme.Stretch(hotkeyText.rectTransform, 7f);
    }

    /// Wakes the animation so anything interrupted while the page was hidden carries on.
    private void OnEnable()
    {
        // Resume any animation that was interrupted when the page was hidden.
        animating = true;
    }

    // ---------- Content ----------

    /// Shows a stack, or an empty slot. A stack that just grew or changed pops.
    public void SetStack(ItemStack stack)
    {
        bool has = !stack.IsEmpty;
        bool gained = has && (current.IsEmpty || current.type != stack.type || stack.count > current.count);
        current = stack;

        icon.enabled = has;
        glow.enabled = has;
        if (has)
        {
            icon.sprite = ItemInfo.GetIcon(stack.type);
            Color c = ItemInfo.GetColor(stack.type);
            glow.color = new Color(c.r, c.g, c.b, 0.26f);
        }
        countText.text = has && stack.count > 1 ? stack.count.ToString() : "";

        if (gained && isActiveAndEnabled) Punch();
    }

    /// Sets the small number shown in the corner (hotbar slots only).
    public void SetHotkey(string label)
    {
        hotkeyText.text = label;
    }

    /// Marks the slot as the held hotbar slot, which gives it a gold frame.
    public void SetSelected(bool value)
    {
        selected = value;
        RefreshStyle();
    }

    /// A pulsing gold frame, used on the crafting output when a recipe is ready.
    public void SetHighlight(bool value)
    {
        highlighted = value;
        if (!value) RefreshStyle();
        Wake();
    }

    /// Raises the slot above its row (the selected hotbar slot floats up).
    public void SetLift(float pixels)
    {
        liftTarget = pixels;
        Wake();
    }

    /// A quick bounce and white flash, for pickups and crafting.
    public void Punch()
    {
        scale.Kick(5.5f);
        flashAmount = 1f;
        Wake();
    }

    /// Fades and springs the slot in after `delay` seconds, so a page can reveal
    /// its slots in a quick cascade when it opens.
    public void PlayIntro(float delay)
    {
        if (!isActiveAndEnabled) return;
        introActive = true;
        introDelay = delay;
        introAlpha = 0f;
        group.alpha = 0f;
        scale.value = 0.7f;
        scale.velocity = 0f;
        body.localScale = Vector3.one * 0.7f;
        Wake();
    }

    /// Turns the animation on. Update goes back to sleep once everything has settled.
    private void Wake() => animating = true;

    /// Applies the colours and target size for the slot's hover and selected state.
    private void RefreshStyle()
    {
        background.color = hovered ? UITheme.SlotHover : UITheme.SlotFill;
        rim.color = hovered ? new Color(1f, 1f, 1f, 0.40f) : UITheme.SlotBorder;

        if (!highlighted)
        {
            Color a = UITheme.Accent;
            selectFrame.color = selected ? a : new Color(a.r, a.g, a.b, 0f);
        }

        scaleTarget = hovered && interactive ? 1.07f : (selected ? 1.05f : 1f);
        Wake();
    }

    // ---------- Animation ----------

    /// Plays the slot's animations: cascade intro, hover scale, lift, white flash and ready pulse.
    private void Update()
    {
        if (!animating) return;

        float dt = Time.unscaledDeltaTime;
        bool busy = false;

        if (introActive)
        {
            introDelay -= dt;
            if (introDelay > 0f)
            {
                group.alpha = 0f;
                return; // still waiting for its turn in the cascade
            }
            introAlpha = Mathf.MoveTowards(introAlpha, 1f, dt * 7f);
            group.alpha = introAlpha;
            if (introAlpha >= 1f) introActive = false;
            busy = introActive;
        }
        else if (group.alpha < 1f)
        {
            group.alpha = 1f;
        }

        scale.Step(scaleTarget, dt, 17f, 0.62f);
        lift.Step(liftTarget, dt, 17f, 0.8f);
        body.localScale = Vector3.one * Mathf.Max(0.01f, scale.value);
        body.anchoredPosition = new Vector2(0f, lift.value);
        if (!scale.IsSettled(scaleTarget) || !lift.IsSettled(liftTarget)) busy = true;

        if (flashAmount > 0f)
        {
            flashAmount = Mathf.MoveTowards(flashAmount, 0f, dt * 4.5f);
            flash.color = new Color(1f, 1f, 1f, flashAmount * 0.45f);
            busy = true;
        }

        if (highlighted)
        {
            pulseTime += dt;
            Color a = UITheme.Accent;
            selectFrame.color = new Color(a.r, a.g, a.b, 0.55f + 0.45f * Mathf.Sin(pulseTime * 4.5f));
            busy = true;
        }

        animating = busy;
    }

    // ---------- Pointer ----------

    /// Reports left and right clicks to whoever owns the slot.
    public void OnPointerClick(PointerEventData e)
    {
        bool right = e.button == PointerEventData.InputButton.Right;
        if (e.button == PointerEventData.InputButton.Left || right)
            OnClick?.Invoke(Index, right);
    }

    /// Hover starts: brightens the slot and tells the owner which slot it is.
    public void OnPointerEnter(PointerEventData e)
    {
        hovered = true;
        RefreshStyle();
        OnHover?.Invoke(Index);
    }

    /// Hover ends: returns to normal and tells the owner (-1 means no slot).
    public void OnPointerExit(PointerEventData e)
    {
        hovered = false;
        RefreshStyle();
        OnHover?.Invoke(-1);
    }

    // A slot hidden while hovered never receives an exit event, so clear it here.
    private void OnDisable()
    {
        hovered = false;
        if (background != null) RefreshStyle();
    }
}
