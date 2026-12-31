using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// Manages items dropped into the game world.
/// A pickup is a floating icon with a soft glow and a ground shadow. It is thrown
/// in an arc, bounces a couple of times, then rests and bobs gently. When the
/// player is close it is pulled toward them, and when collected it flies into
/// the player and shrinks away. Far-away ordinary pickups are removed, while
/// important quest items are protected.
public class WorldPickup : MonoBehaviour
{
    public static readonly List<WorldPickup> All = new();
    public static float DespawnDistance = 30f;

    public ItemType type;
    public float collectableFrom;
    public bool IsCollectable => !collecting && Time.time >= collectableFrom;

    private enum State { Flying, Resting, Magnet }

    private const float Gravity = 24f;
    private const float RestHeight = 0.34f;      // item centre above the ground when resting
    private const float IconSize = 0.72f;        // world size of the icon
    private const float MagnetRadius = 3.6f;
    private const float LabelRadius = 3.2f;
    private const float CollectTime = 0.22f;

    private static readonly RaycastHit[] hits = new RaycastHit[8];

    private State state = State.Flying;
    private Vector3 velocity;
    private float groundY;
    private bool hasGround;
    private int bounces;

    private Transform visual;
    private Transform glow;
    private Transform shadow;
    private SpriteRenderer shadowRenderer;
    private TextMeshPro label;
    private float labelAlpha;
    private Spring squash = new Spring(0f);
    private float bobPhase;
    private float baseScale = 1f;
    private float magnetSpeed;
    private float nextCheck;
    private float nextDespawnCheck;
    private float age;
    private static float softUnit;

    private bool collecting;
    private float collectTime;
    private Vector3 collectFrom;
    private Transform collectTarget;

    /// Adds this pickup to the list of active world pickups
    /// when the GameObject becomes enabled.
    private void OnEnable() => All.Add(this);

    /// Removes this pickup from the list of active world pickups
    /// when the GameObject becomes disabled.
    private void OnDisable() => All.Remove(this);

    /// Runs the pickup's current stage (flying, resting or magnet), then its visuals, label and despawn check.
    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;

        if (collecting) { UpdateCollect(dt); return; }

        switch (state)
        {
            case State.Flying: UpdateFlight(dt); break;
            case State.Resting: UpdateResting(dt); break;
            case State.Magnet: UpdateMagnet(dt); break;
        }

        UpdateVisual(dt);
        UpdateLabel(dt);
        CheckDespawn();
    }

    // ---------- Flight ----------

    /// Moves the item along its throw with gravity, and bounces it off the ground up to three times before it rests.
    private void UpdateFlight(float dt)
    {
        velocity.y -= Gravity * dt;
        Vector3 next = transform.position + velocity * dt;

        SampleGround(next);

        if (hasGround && velocity.y < 0f && next.y <= groundY + RestHeight)
        {
            next.y = groundY + RestHeight;
            bounces++;

            if (Mathf.Abs(velocity.y) < 2.2f || bounces >= 3)
            {
                velocity = Vector3.zero;
                state = State.Resting;
                squash.Kick(-4f);
            }
            else
            {
                squash.Kick(-Mathf.Min(7f, Mathf.Abs(velocity.y)) * 0.8f);
                velocity.y = -velocity.y * 0.42f;
                velocity.x *= 0.6f;
                velocity.z *= 0.6f;
            }
        }

        transform.position = next;
    }

    /// Finds the ground under a point, ignoring the player and sloped walls.
    private void SampleGround(Vector3 from)
    {
        hasGround = false;
        int count = Physics.RaycastNonAlloc(from + Vector3.up * 1.0f, Vector3.down, hits, 60f, ~0,
                                            QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var h = hits[i];
            if (h.normal.y < 0.5f) continue;
            if (AutoPickup.PlayerTransform != null && h.transform.IsChildOf(AutoPickup.PlayerTransform)) continue;
            if (h.distance < best)
            {
                best = h.distance;
                groundY = h.point.y;
                hasGround = true;
            }
        }
    }

    // ---------- Resting and magnet ----------

    /// Checks a few times a second whether the player is close enough, with room, to start pulling the item in.
    private void UpdateResting(float dt)
    {
        Transform player = AutoPickup.PlayerTransform;
        if (player == null || Time.time < nextCheck || !IsCollectable) return;
        nextCheck = Time.time + 0.1f;

        float limit = MagnetRadius * MagnetRadius;
        if ((player.position - transform.position).sqrMagnitude > limit) return;

        var inventory = AutoPickup.Inventory;
        if (inventory != null && inventory.HasRoomFor(type, 1))
        {
            state = State.Magnet;
            magnetSpeed = 1.5f;
        }
    }

    /// Pulls the item towards the player, faster each frame. It drops back to the ground if the pull stops being wanted.
    private void UpdateMagnet(float dt)
    {
        Transform player = AutoPickup.PlayerTransform;
        var inventory = AutoPickup.Inventory;
        if (player == null || inventory == null || !inventory.HasRoomFor(type, 1))
        {
            state = State.Flying;   // fall back to the ground if the pull is no longer wanted
            velocity = Vector3.zero;
            bounces = 3;
            return;
        }

        Vector3 target = player.position + Vector3.up * 0.9f;
        magnetSpeed += 22f * dt;    // accelerates, so it feels like being drawn in
        transform.position = Vector3.MoveTowards(transform.position, target, magnetSpeed * dt);
        SampleGround(transform.position);
    }

    /// Removes ordinary items that are far from the camera. Quest items are never removed.
    private void CheckDespawn()
    {
        if (type == ItemType.SpecialItem || type == ItemType.RepairComponent) return;
        if (Time.time < nextDespawnCheck) return;
        nextDespawnCheck = Time.time + 1f;

        Camera cam = Camera.main;
        if (cam == null) return;

        float limit = DespawnDistance;
        if ((cam.transform.position - transform.position).sqrMagnitude > limit * limit)
            Destroy(gameObject);
    }

    // ---------- Visuals ----------

    /// Animates the icon: pop-in, squash on landing, bob and sway while resting, glow pulse and the ground shadow.
    private void UpdateVisual(float dt)
    {
        squash.Step(0f, dt, 14f, 0.45f);

        // Gentle bob and sway while resting; a steady scale while flying.
        float bob = 0f;
        float sway = 0f;
        if (state != State.Flying)
        {
            bobPhase += dt * 2.6f;
            bob = Mathf.Sin(bobPhase) * 0.06f;
            sway = Mathf.Sin(bobPhase * 0.7f) * 8f;
        }

        float pop = Mathf.Clamp01(age / 0.18f);
        float s = baseScale * Ease.OutBack(pop, 2.6f);
        float sq = squash.value * 0.05f;

        visual.localPosition = new Vector3(0f, bob, 0f);
        visual.localScale = new Vector3(s * (1f + sq), s * (1f - sq), s);

        Camera cam = Camera.main;
        if (cam != null)
        {
            visual.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, sway);
            glow.rotation = cam.transform.rotation;
        }
        glow.localScale = GlowScale(s * (1f + Mathf.Sin(bobPhase * 1.3f) * 0.05f));

        // The shadow stays on the ground and shrinks and fades as the item rises.
        if (hasGround)
        {
            float height = Mathf.Max(0f, transform.position.y - groundY - RestHeight);
            float k = 1f / (1f + height * 0.9f);
            shadow.position = new Vector3(transform.position.x, groundY + 0.04f, transform.position.z);
            float sh = softUnit * 0.75f * k;
            shadow.localScale = new Vector3(sh, sh, 1f);
            shadowRenderer.color = new Color(0f, 0f, 0f, 0.38f * k * pop);
        }
        else shadowRenderer.color = Color.clear;
    }

    /// The name label only appears when the player is close, so a field of drops stays clean.
    private void UpdateLabel(float dt)
    {
        Transform player = AutoPickup.PlayerTransform;
        bool want = state == State.Resting && IsCollectable && player != null &&
                    (player.position - transform.position).sqrMagnitude < LabelRadius * LabelRadius;

        float target = want ? 1f : 0f;
        labelAlpha = Mathf.MoveTowards(labelAlpha, target, dt * 5f);

        if (labelAlpha <= 0.001f)
        {
            if (label != null && label.gameObject.activeSelf) label.gameObject.SetActive(false);
            return;
        }

        if (label == null) CreateLabel();
        if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);

        label.alpha = labelAlpha;
        label.transform.position = transform.position + Vector3.up * (0.62f + (1f - labelAlpha) * -0.1f);
        Camera cam = Camera.main;
        if (cam != null) label.transform.rotation = cam.transform.rotation;
    }

    /// Creates the item's name label the first time the player gets close.
    private void CreateLabel()
    {
        var go = new GameObject("Label");
        go.transform.SetParent(transform, false);
        label = go.AddComponent<TextMeshPro>();
        label.text = ItemInfo.GetName(type);
        label.fontSize = 2.2f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.outlineWidth = 0.22f;
        label.outlineColor = Color.black;
        label.enableWordWrapping = false;
    }

    /// The soft glow sprite has its own size, so it is scaled relative to the icon.
    private Vector3 GlowScale(float visualScale)
        => Vector3.one * (softUnit * IconSize * 1.7f * (visualScale / baseScale));

    // ---------- Collecting ----------

    /// Starts the fly-into-the-player animation. The item is already counted by the
    /// caller, so this is purely visual and the pickup can no longer be collected.
    public void Collect(Transform player)
    {
        if (collecting) return;
        collecting = true;
        collectTime = 0f;
        collectFrom = transform.position;
        collectTarget = player;
        All.Remove(this);
        if (label != null) label.gameObject.SetActive(false);
        shadowRenderer.color = Color.clear;
    }

    /// Flies the item into the player while shrinking it, then removes it.
    private void UpdateCollect(float dt)
    {
        collectTime += dt;
        float t = collectTime / CollectTime;

        Vector3 target = collectTarget != null ? collectTarget.position + Vector3.up * 1.0f : collectFrom;
        transform.position = Vector3.Lerp(collectFrom, target, Ease.InQuad(t));
        visual.localScale = Vector3.one * baseScale * Mathf.Lerp(1f, 0.2f, Ease.InCubic(t));
        glow.localScale = GlowScale(visual.localScale.x);

        Camera cam = Camera.main;
        if (cam != null) visual.rotation = glow.rotation = cam.transform.rotation;

        if (t >= 1f) Destroy(gameObject);
    }

    // ---------- Spawning ----------

    /// Creates a world pickup with an icon, glow and shadow.
    /// Uses shared item definitions so all pickups display consistently
    /// without requiring separate prefabs for every item type.
    public static WorldPickup Spawn(ItemType type, Vector3 position)
    {
        var root = new GameObject(type + " (pickup)");
        root.transform.position = position;
        var pickup = root.AddComponent<WorldPickup>();
        pickup.type = type;
        pickup.Build();
        return pickup;
    }

    /// Creates the glow, icon and ground shadow sprites. They start at zero scale so the item pops in.
    private void Build()
    {
        Sprite icon = ItemIcons.Get(type);
        if (softUnit <= 0f) softUnit = 1f / Mathf.Max(0.01f, UITheme.SoftCircle().bounds.size.x);

        var glowGo = new GameObject("Glow");
        glowGo.transform.SetParent(transform, false);
        var glowRenderer = glowGo.AddComponent<SpriteRenderer>();
        glowRenderer.sprite = UITheme.SoftCircle();
        Color c = ItemInfo.GetColor(type);
        glowRenderer.color = new Color(c.r, c.g, c.b, 0.42f);
        glowRenderer.sortingOrder = 0;
        glow = glowGo.transform;

        var visualGo = new GameObject("Visual");
        visualGo.transform.SetParent(transform, false);
        var renderer = visualGo.AddComponent<SpriteRenderer>();
        renderer.sprite = icon;
        renderer.sortingOrder = 1;
        visual = visualGo.transform;
        baseScale = icon != null ? IconSize / Mathf.Max(0.01f, icon.bounds.size.x) : 1f;

        var shadowGo = new GameObject("Shadow");
        shadowGo.transform.SetParent(transform, false);
        shadowGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        shadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
        shadowRenderer.sprite = UITheme.SoftCircle();
        shadowRenderer.color = Color.clear;
        shadow = shadowGo.transform;

        bobPhase = Random.value * 6.28f;
        glow.localScale = Vector3.zero;
        visual.localScale = Vector3.zero;
    }

    /// Throws an item from a point with a given velocity. It arcs, bounces and settles.
    public static WorldPickup Toss(ItemType type, Vector3 from, Vector3 velocity, float pickupDelay = 0f)
    {
        var pickup = Spawn(type, from);
        pickup.velocity = velocity;
        pickup.collectableFrom = Time.time + pickupDelay;
        return pickup;
    }

    /// Pops an item out of a point (such as a broken tree) in a random direction
    /// so that it lands within about `radius` of the point.
    public static WorldPickup DropNear(ItemType type, Vector3 center, float radius, float pickupDelay = 0f)
    {
        Vector2 dir = Random.insideUnitCircle;
        if (dir.sqrMagnitude < 0.05f) dir = Vector2.right;
        dir = dir.normalized * Random.Range(0.5f, 1f);

        float up = Random.Range(4.8f, 6.4f);
        float flight = 2f * up / Gravity + 0.1f;
        Vector3 velocity = new Vector3(dir.x, 0f, dir.y) * (radius / flight) + Vector3.up * up;

        return Toss(type, center + Vector3.up * 0.4f, velocity, Mathf.Max(0.35f, pickupDelay));
    }
}
