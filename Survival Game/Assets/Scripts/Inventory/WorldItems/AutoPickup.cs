using System.Collections.Generic;
using UnityEngine;

/// Collects nearby world items straight into the inventory with no key press.
/// It polls a few times a second instead of every frame, which is cheap and
/// still feels instant. Because it keeps polling, an item left on the ground
/// while the inventory was full is collected as soon as a slot frees up.
/// Collected items fly into the player before disappearing.
public class AutoPickup : MonoBehaviour
{
    /// Shared with WorldPickup so items can drift toward the player when they are near.
    public static Transform PlayerTransform { get; private set; }
    public static GridInventory Inventory { get; private set; }

    [SerializeField] private GridInventory inventory;
    [SerializeField] private Transform player;
    [SerializeField] private float pickupRadius = 2f;
    [SerializeField] private float checkInterval = 0.2f;
    [SerializeField] private float fullMessageCooldown = 3f;

    private float nextCheck;
    private float nextFullMessage;

    /// Shares the player and inventory with WorldPickup, so drops can drift towards the player.
    private void Awake()
    {
        PlayerTransform = player;
        Inventory = inventory;
    }

    /// Clears the shared references if they still belong to this object.
    private void OnDestroy()
    {
        if (PlayerTransform == player) PlayerTransform = null;
        if (Inventory == inventory) Inventory = null;
    }

    /// Every checkInterval seconds, collects pickups within range that fit in the inventory.
    private void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + checkInterval;

        var picked = new Dictionary<ItemType, int>();
        bool couldNotFit = false;

        // Iterate over a copy because collected pickups remove themselves from the list.
        foreach (var pickup in new List<WorldPickup>(WorldPickup.All))
        {
            if (!pickup.IsCollectable) continue;

            float limit = pickupRadius * pickupRadius;
            if ((player.position - pickup.transform.position).sqrMagnitude > limit) continue;

            // Only remove the pickup from the world once it has a slot,
            // so a full inventory never makes items vanish.
            if (inventory.TryAddItem(pickup.type))
            {
                picked.TryGetValue(pickup.type, out int n);
                picked[pickup.type] = n + 1;
                pickup.Collect(player);
            }
            else couldNotFit = true;
        }

        ShowFeedback(picked, couldNotFit);
    }

    /// One toast per item type, plus a warning if something did not fit.
    /// The "full" warning has a cooldown, because while the player stands next to an
    /// item that doesn't fit it would otherwise be re-triggered every 0.2 seconds.
    private void ShowFeedback(Dictionary<ItemType, int> picked, bool couldNotFit)
    {
        var lines = new List<string>();

        foreach (var entry in picked)
            lines.Add("+" + entry.Value + "  " + ItemInfo.GetName(entry.Key));

        if (couldNotFit && Time.time >= nextFullMessage)
        {
            lines.Add("Inventory full");
            nextFullMessage = Time.time + fullMessageCooldown;
        }

        if (lines.Count > 0) PromptUI.Show(string.Join("\n", lines));
    }
}
