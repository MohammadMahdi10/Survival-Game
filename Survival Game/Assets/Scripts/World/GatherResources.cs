using UnityEngine;

/// Represents a resource that the player can gather (a tree, a rock, ...).
/// It has hit points, so it has to be hit several times before it breaks. Bigger
/// objects take more hits, with a little randomness so no two trees are the same.
/// Every hit makes it wobble and throw out chips; breaking makes a tree fall over or
/// a rock crumble, and the drops pop out of it.
///
/// The component switches itself off while idle, so thousands of trees in the world
/// cost nothing per frame until one is actually hit.
public class GatherableResource : MonoBehaviour
{
    public ItemType resourceType;
    public int amount = 1;

    [Header("Health (0 = worked out from the object's size)")]
    [SerializeField] private int minHits = 0;
    [SerializeField] private int maxHits = 0;

    public int MaxHits { get; private set; }
    public int HitsLeft { get; private set; }
    public bool IsBroken => broken;

    private bool IsTree => resourceType == ItemType.Wood;

    // Remembered when the object is created, before the world spawner scales it.
    private Vector3 spawnScale;

    private bool initialised;
    private bool broken;

    private Renderer[] renderers;
    private Collider[] colliders;
    private Vector3 originPosition;
    private Quaternion originRotation;
    private Vector3 originScale;
    private Vector3 pivot;          // bottom centre of the object, what it tips over around
    private float height;
    private Vector3 axis = Vector3.right;
    private Vector3 awayFromPlayer = Vector3.forward;

    private Spring wobble = new Spring(0f);     // degrees of tilt
    private Spring squash = new Spring(0f);

    // Breaking.
    private float breakTime;
    private Spring landBounce = new Spring(0f);
    private bool landed;
    private float lieTime;

    private const float FallDuration = 1.05f;
    private const float LieDuration = 0.7f;
    private const float ShrinkDuration = 0.35f;
    private const float RockCrumbleDuration = 0.28f;
    private const float FallAngle = 88f;

    /// Remembers the object's size before the spawner scales it (used for its health), then switches off until needed.
    private void Awake()
    {
        spawnScale = transform.localScale;
        enabled = false;   // only runs while it is animating
    }

    /// Kept for older code: logs the amount and type of resource gathered.
    public void Gather()
    {
        Debug.Log("Gathered " + amount + " " + resourceType);
    }

    /// Adds a gatherable to an object created at runtime (call it right after Instantiate,
    /// before scaling the object, so the size can be used to work out its health).
    /// Objects with no solid collider are skipped, since they could not be hit.
    public static GatherableResource Attach(GameObject target, ItemType type, int amount = 1)
    {
        if (target == null) return null;
        if (target.GetComponentInChildren<GatherableResource>() != null) return null;

        bool solid = false;
        foreach (var c in target.GetComponentsInChildren<Collider>())
            if (!c.isTrigger) { solid = true; break; }
        if (!solid) return null;

        var resource = target.AddComponent<GatherableResource>();
        resource.resourceType = type;
        resource.amount = amount;
        return resource;
    }

    // ---------- Hitting ----------

    /// One hit. `point` is where the hit landed, `from` is where the player is.
    public void Hit(Vector3 point, Vector3 from, float power = 1f)
    {
        if (broken) return;
        EnsureInitialised();

        awayFromPlayer = transform.position - from;
        awayFromPlayer.y = 0f;
        awayFromPlayer = awayFromPlayer.sqrMagnitude > 0.0001f ? awayFromPlayer.normalized : Vector3.forward;
        axis = Vector3.Cross(Vector3.up, awayFromPlayer);

        HitsLeft -= Mathf.Max(1, Mathf.RoundToInt(power));

        Color chipColour = ChipColour();
        Vector3 toPlayer = -awayFromPlayer;
        ResourceChip.Burst(point, toPlayer + Vector3.up * 0.3f, chipColour, IsTree ? 4 : 5);

        if (HitsLeft <= 0)
        {
            Break();
            return;
        }

        // Smaller remaining health means a bigger shudder.
        wobble.Kick((IsTree ? 60f : 22f) * power);
        squash.Kick(IsTree ? 2f : 7f);
        enabled = true;
    }

    /// Runs on the first hit: records the object's position and size, and works out its hit points.
    private void EnsureInitialised()
    {
        if (initialised) return;
        initialised = true;

        renderers = GetComponentsInChildren<Renderer>();
        colliders = GetComponentsInChildren<Collider>();

        originPosition = transform.position;
        originRotation = transform.rotation;
        originScale = transform.localScale;

        bool any = false;
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        foreach (var r in renderers)
        {
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        height = Mathf.Max(0.5f, bounds.size.y);

        // Health: scales with how much bigger than its original size the spawner made it.
        float baseMagnitude = Mathf.Max(0.0001f, spawnScale.magnitude);
        float ratio = transform.localScale.magnitude / baseMagnitude;
        float size01 = Mathf.InverseLerp(1f, 8f, ratio);

        int low = minHits > 0 ? minHits : 3;
        int high = maxHits > 0 ? maxHits : (IsTree ? 7 : 6);
        int hits = Mathf.RoundToInt(Mathf.Lerp(low, high, size01)) + Random.Range(-1, 2);
        MaxHits = Mathf.Max(2, hits);
        HitsLeft = MaxHits;
    }

    /// The colour of the chips thrown out: brown for trees, grey for rocks, based on the item colour.
    private Color ChipColour()
    {
        Color c = ItemInfo.GetColor(resourceType);
        return IsTree ? Color.Lerp(c, new Color(0.35f, 0.24f, 0.12f), 0.5f) : Color.Lerp(c, new Color(0.45f, 0.45f, 0.47f), 0.4f);
    }

    // ---------- Breaking ----------

    /// Breaks the object: turns off its colliders, drops the items, and starts the fall or crumble.
    private void Break()
    {
        broken = true;
        breakTime = 0f;
        landed = false;
        lieTime = 0f;

        // It can no longer be hit, bumped into or walked against.
        foreach (var c in colliders) if (c != null) c.enabled = false;

        // Drops: bigger objects give more.
        int count = Mathf.Max(1, amount) * Mathf.Max(1, Mathf.RoundToInt(MaxHits / 2.5f));
        Vector3 dropOrigin = pivot + Vector3.up * Mathf.Min(height * 0.4f, 2.2f);
        for (int i = 0; i < count; i++)
            WorldPickup.DropNear(resourceType, dropOrigin, 1.8f, 0.4f);

        if (!IsTree)
            ResourceChip.Burst(pivot + Vector3.up * (height * 0.4f), Vector3.up, ChipColour(), 16, 0.22f, 5f);

        wobble = new Spring(0f);
        enabled = true;
    }

    // ---------- Animation ----------

    /// Wobbles after a hit and switches off once still. After breaking, plays the fall or crumble.
    private void Update()
    {
        float dt = Time.deltaTime;

        if (broken)
        {
            if (IsTree) UpdateTreeFall(dt);
            else UpdateRockCrumble(dt);
            return;
        }

        wobble.Step(0f, dt, 10f, 0.16f);
        squash.Step(0f, dt, 14f, 0.3f);
        ApplyPose(wobble.value, squash.value);

        if (wobble.IsSettled(0f, 0.02f) && squash.IsSettled(0f, 0.02f))
        {
            ApplyPose(0f, 0f);
            enabled = false;
        }
    }

    /// Tilts the object about its base by `angle` degrees away from the player,
    /// and squashes it vertically a touch.
    private void ApplyPose(float angle, float squashAmount, float shrink = 1f)
    {
        Quaternion tilt = Quaternion.AngleAxis(angle, axis);
        float sy = 1f - squashAmount * 0.02f;

        Vector3 offset = originPosition - pivot;
        offset.y *= sy * shrink;
        offset.x *= shrink;
        offset.z *= shrink;

        transform.position = pivot + tilt * offset;
        transform.rotation = tilt * originRotation;
        transform.localScale = new Vector3(originScale.x * shrink * (1f + squashAmount * 0.01f),
                                           originScale.y * shrink * sy,
                                           originScale.z * shrink * (1f + squashAmount * 0.01f));
    }

    /// Tips the tree away from the player, bounces on landing, lies there briefly, then shrinks and is removed.
    private void UpdateTreeFall(float dt)
    {
        if (!landed)
        {
            breakTime += dt;
            float t = Mathf.Clamp01(breakTime / FallDuration);

            // Creaks over slowly, then picks up speed. A small shudder at the start.
            float angle = FallAngle * Ease.InQuad(t);
            angle += Mathf.Sin(breakTime * 38f) * (1f - t) * 1.2f;
            ApplyPose(angle, 0f);

            if (t >= 1f)
            {
                landed = true;
                landBounce = new Spring(0f);
                landBounce.Kick(32f);

                Vector3 land = pivot + awayFromPlayer * Mathf.Min(height * 0.5f, 14f);
                ResourceChip.Burst(land + Vector3.up * 0.3f, Vector3.up, ChipColour(), 14, 0.2f, 4.5f);
            }
            return;
        }

        lieTime += dt;
        landBounce.Step(0f, dt, 16f, 0.22f);
        float rest = FallAngle - Mathf.Abs(landBounce.value) * 0.35f;

        if (lieTime < LieDuration)
        {
            ApplyPose(rest, 0f);
            return;
        }

        float s = 1f - Ease.InCubic((lieTime - LieDuration) / ShrinkDuration);
        ApplyPose(FallAngle, 0f, Mathf.Max(0.001f, s));
        if (s <= 0.01f) Destroy(gameObject);
    }

    /// Swells slightly, then collapses into nothing and is removed.
    private void UpdateRockCrumble(float dt)
    {
        breakTime += dt;
        float t = Mathf.Clamp01(breakTime / RockCrumbleDuration);

        // A quick swell, then it collapses into nothing.
        float swell = Mathf.Sin(t * Mathf.PI) * 0.08f;
        float shrink = (1f - Ease.InCubic(t)) * (1f + swell);
        ApplyPose(Mathf.Sin(breakTime * 60f) * (1f - t) * 3f, 0f, Mathf.Max(0.001f, shrink));

        if (t >= 1f) Destroy(gameObject);
    }
}
