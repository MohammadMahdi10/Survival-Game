using System.Collections.Generic;
using UnityEngine;

public class AutoPickup : MonoBehaviour
{
    public static Transform PlayerTransform { get; private set; }
    public static GridInventory Inventory { get; private set; }
    [SerializeField] GridInventory inventory;
    [SerializeField] Transform player;
    [SerializeField, Min(.1f)] float pickupRadius = 1.5f;
    [SerializeField, Min(.02f)] float checkInterval = .1f;
    readonly List<WorldPickup> snapshot = new();
    float nextCheck;

    void Awake()
    {
        PlayerTransform = player;
        Inventory = inventory;
    }

    void OnDestroy()
    {
        if (PlayerTransform == player) PlayerTransform = null;
        if (Inventory == inventory) Inventory = null;
    }

    void Update()
    {
        if (!player || !inventory || Time.timeScale <= 0 || Time.time < nextCheck) return;
        nextCheck = Time.time + checkInterval;
        snapshot.Clear();
        snapshot.AddRange(WorldPickup.All);
        foreach (var p in snapshot)
        {
            if (!p || !p.isActiveAndEnabled || !p.IsCollectable) continue;
            if ((player.position - p.transform.position).sqrMagnitude > pickupRadius * pickupRadius) continue;
            p.TryCollect(inventory, player);
        }
    }
}
