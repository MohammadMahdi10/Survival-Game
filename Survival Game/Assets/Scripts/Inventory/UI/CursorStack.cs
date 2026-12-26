using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// The stack the player is "holding" on the mouse while the E menu is open.
/// It is shared by the Inventory and Crafting pages, so one script owns it and
/// a stack picked up on one page can be carried to the other.
/// Sits on the menu root, so closing the menu returns the held items.
public class CursorStack : MonoBehaviour
{
    [SerializeField] private GridInventory inventory;
    [SerializeField] private Transform player;
    [SerializeField] private float slotSize = 90f;
    [SerializeField] private float dropDistance = 3f;

    public ItemStack Held { get; private set; }
    public event Action Changed;

    private RectTransform ghostRect;
    private InventorySlotUI ghostSlot;
    private Spring tilt = new Spring(0f);
    private Vector2 lastScreen;
    private readonly List<RectTransform> safeAreas = new();
    private readonly List<RaycastResult> hits = new();
    private bool quitting;

    /// Remembers the game is closing, so OnDisable does not try to return items mid-shutdown.
    private void OnApplicationQuit() => quitting = true;

    /// Pages register their slot areas so clicks in the gaps between slots
    /// are never mistaken for "clicked outside the menu".
    public void AddSafeArea(RectTransform area)
    {
        if (!safeAreas.Contains(area)) safeAreas.Add(area);
    }

    /// Replaces the stack on the cursor, redraws the ghost and tells listeners.
    public void SetHeld(ItemStack stack)
    {
        Held = stack;
        RefreshGhost();
        Changed?.Invoke();
    }

    /// Closing the menu must never destroy items: they go back into the
    /// inventory, or onto the ground if it is full.
    private void OnDisable()
    {
        if (quitting || Held.IsEmpty) return;

        if (!inventory.TryAddItem(Held.type, Held.count))
            DropItems(Held.type, Held.count);
        SetHeld(ItemStack.Empty);
    }

    /// Moves the carried stack with the mouse and tilts it. Clicking outside the menu throws it away.
    private void Update()
    {
        if (Held.IsEmpty) return;
        var mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 screen = mouse.position.ReadValue();
        MoveGhost(screen);

        // The carried stack leans into the direction the mouse is moving.
        float dt = Time.unscaledDeltaTime;
        float lean = Mathf.Clamp(-(screen.x - lastScreen.x) * 0.45f, -16f, 16f);
        lastScreen = screen;
        tilt.Step(lean, dt, 14f, 0.6f);
        ghostRect.localRotation = Quaternion.Euler(0f, 0f, tilt.value);

        // Pressing on empty space (not a slot or button) throws items away.
        // Left drops the whole stack, right drops a single item.
        bool left = mouse.leftButton.wasPressedThisFrame;
        bool right = mouse.rightButton.wasPressedThisFrame;
        if ((left || right) && !OverMenuUI(screen))
        {
            int amount = left ? Held.count : 1;
            DropItems(Held.type, amount);

            ItemStack remaining = Held;
            remaining.count -= amount;
            SetHeld(remaining.count <= 0 ? ItemStack.Empty : remaining);
        }
    }

    /// True if the point is over a slot area, tab or button, so those clicks are not treated as "outside".
    private bool OverMenuUI(Vector2 screen)
    {
        foreach (var area in safeAreas)
            if (RectTransformUtility.RectangleContainsScreenPoint(area, screen, null)) return true;

        if (EventSystem.current == null) return false;
        var data = new PointerEventData(EventSystem.current) { position = screen };
        hits.Clear();
        EventSystem.current.RaycastAll(data, hits);
        foreach (var hit in hits)
            if (hit.gameObject.GetComponentInParent<Selectable>() != null) return true; // tabs, buttons
        return false;
    }

    /// Throws items out in front of the player in a little arc. They have a short
    /// collect delay and land beyond the pickup radius, so they are not scooped
    /// straight back up.
    public void DropItems(ItemType type, int amount)
    {
        Vector3 origin = player.position + Vector3.up * 1.3f + player.forward * 0.5f;
        for (int i = 0; i < amount; i++)
        {
            Vector3 velocity = player.forward * (dropDistance * UnityEngine.Random.Range(1.0f, 1.35f))
                             + player.right * UnityEngine.Random.Range(-1.0f, 1.0f)
                             + Vector3.up * UnityEngine.Random.Range(3.6f, 4.8f);
            WorldPickup.Toss(type, origin, velocity, 1.2f);
        }
    }

    // The ghost has its own Canvas so it draws above every panel; otherwise a
    // carried stack disappears behind other panels (which playtesters hit).
    private void EnsureGhost()
    {
        if (ghostRect != null) return;

        var go = new GameObject("CursorStack", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);

        var canvas = go.GetComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 50;
        go.GetComponent<CanvasGroup>().blocksRaycasts = false;

        ghostRect = (RectTransform)go.transform;
        ghostRect.anchorMin = ghostRect.anchorMax = ghostRect.pivot = new Vector2(0.5f, 0.5f);
        ghostRect.sizeDelta = new Vector2(slotSize, slotSize);
        ghostRect.localScale = Vector3.one * 1.1f; // slightly larger, so it reads as lifted

        ghostSlot = InventorySlotUI.Create(ghostRect, slotSize, -1, false);
        ((RectTransform)ghostSlot.transform).anchoredPosition = Vector2.zero;
    }

    /// Shows or hides the carried icon to match what is held.
    private void RefreshGhost()
    {
        EnsureGhost();
        ghostRect.gameObject.SetActive(!Held.IsEmpty);
        if (Held.IsEmpty) return;

        ghostSlot.SetStack(Held);
        if (Mouse.current != null) MoveGhost(Mouse.current.position.ReadValue());
    }

    /// Places the carried icon under the mouse pointer.
    private void MoveGhost(Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, null, out Vector2 local);
        ghostRect.localPosition = local;
    }
}