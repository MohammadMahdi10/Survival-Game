using UnityEngine;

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

    private bool IsTree => ItemInfo.Shape(resourceType) == ItemType.Wood;

    private Vector3 spawnScale;

    private bool initialised;
    private bool broken;

    private Renderer[] renderers;
    private Collider[] colliders;
    private Vector3 originPosition;
    private Quaternion originRotation;
    private Vector3 originScale;
    private Vector3 pivot;
    private float height;
    private float stoneWidth;
    private Vector3 axis = Vector3.right;
    private Vector3 awayFromPlayer = Vector3.forward;

    private Spring wobble = new Spring(0f);
    private Spring squash = new Spring(0f);

    private float breakTime;
    private Spring landBounce = new Spring(0f);
    private bool landed;
    private float lieTime;

    private const float FallDuration = 1.05f;
    private const float LieDuration = 0.7f;
    private const float ShrinkDuration = 0.35f;
    private const float RockCrumbleDuration = 0.28f;
    private const float FallAngle = 88f;

    private void Awake()
    {
        spawnScale = transform.localScale;
        enabled = false;
    }

    public void Gather()
    {
        Debug.Log("Gathered " + amount + " " + resourceType);
    }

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

        wobble.Kick((IsTree ? 60f : 22f) * power);
        squash.Kick(IsTree ? 2f : 7f);
        enabled = true;
    }

    public static int StoneHits(float width)
    {
        if (width < 1.5f) return 5;
        if (width < 3f) return 8;
        if (width < 6f) return 12;
        return 16;
    }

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
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        if (!any)
        {
            foreach (var c in colliders)
            {
                if (!c.enabled || c.isTrigger) continue;
                if (!any) { bounds = c.bounds; any = true; }
                else bounds.Encapsulate(c.bounds);
            }
        }
        pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        height = Mathf.Max(0.5f, bounds.size.y);
        stoneWidth = StoneYield.Width(bounds);
        if (FurnaceStation.IsStone(resourceType))
        {
            MaxHits = StoneHits(stoneWidth);
            if (maxHits > 0) MaxHits = Mathf.Min(MaxHits, maxHits);
            if (minHits > 0) MaxHits = Mathf.Max(MaxHits, minHits);
            HitsLeft = MaxHits;
            return;
        }

        float baseMagnitude = Mathf.Max(0.0001f, spawnScale.magnitude);
        float ratio = transform.localScale.magnitude / baseMagnitude;
        float size01 = Mathf.InverseLerp(1f, 8f, ratio);

        int low = minHits > 0 ? minHits : 3;
        int high = maxHits > 0 ? maxHits : (IsTree ? 7 : 6);
        int hits = Mathf.RoundToInt(Mathf.Lerp(low, high, size01)) + Random.Range(-1, 2);
        MaxHits = Mathf.Max(2, hits);
        HitsLeft = MaxHits;
    }

    private Color ChipColour()
    {
        Color c = ItemInfo.GetColor(resourceType);
        return IsTree ? Color.Lerp(c, new Color(0.35f, 0.24f, 0.12f), 0.5f) : Color.Lerp(c, new Color(0.45f, 0.45f, 0.47f), 0.4f);
    }

    private void Break()
    {
        broken = true;
        breakTime = 0f;
        landed = false;
        lieTime = 0f;

        foreach (var c in colliders) if (c != null) c.enabled = false;

        Vector3 dropOrigin = pivot + Vector3.up * Mathf.Min(height * 0.4f, 2.2f);
        if (FurnaceStation.IsStone(resourceType))
        {
            StoneYield.Drop(resourceType, dropOrigin, stoneWidth);
        }
        else
        {
            int count = IsTree
                ? TreeLogYield.FromHeight(height)
                : Mathf.Max(1, amount) * Mathf.Max(1, Mathf.RoundToInt(MaxHits / 2.5f));
            for (int i = 0; i < count; i++)
                WorldPickup.DropNear(resourceType, dropOrigin, 1.8f, 0.4f);
        }

        if (!IsTree)
            ResourceChip.Burst(pivot + Vector3.up * (height * 0.4f), Vector3.up, ChipColour(), 16, 0.22f, 5f);

        wobble = new Spring(0f);
        enabled = true;
    }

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

    private void UpdateTreeFall(float dt)
    {
        if (!landed)
        {
            breakTime += dt;
            float t = Mathf.Clamp01(breakTime / FallDuration);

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

    private void UpdateRockCrumble(float dt)
    {
        breakTime += dt;
        float t = Mathf.Clamp01(breakTime / RockCrumbleDuration);

        float swell = Mathf.Sin(t * Mathf.PI) * 0.08f;
        float shrink = (1f - Ease.InCubic(t)) * (1f + swell);
        ApplyPose(Mathf.Sin(breakTime * 60f) * (1f - t) * 3f, 0f, Mathf.Max(0.001f, shrink));

        if (t >= 1f) Destroy(gameObject);
    }
}
