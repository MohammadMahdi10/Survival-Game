using System.Collections.Generic;
using UnityEngine;

public class WorldPickup : MonoBehaviour
{
    public static readonly List<WorldPickup> All = new();
    public static float DespawnDistance = 30f;
    static readonly Dictionary<ItemType, GameObject> models = new();
    static readonly RaycastHit[] hits = new RaycastHit[32];
    public ItemType type;
    public float collectableFrom;
    public int Count { get; private set; } = 1;
    public bool IsCollectable => !collecting && Count > 0 && Time.time >= collectableFrom;
    public bool Protected => type == ItemType.SpecialItem || type == ItemType.RepairComponent;
    const float Rest = .265f;
    Transform visual, target;
    SpriteRenderer shadow;
    Vector3 velocity, origin;
    float age, phase, nextCheck, collectTime, ground, visualScale;
    bool resting, collecting, solid, hasGround;
    int bounces;

    public static GameObject Model(ItemType item)
    {
        if (!models.TryGetValue(item, out var model))
            models[item] = model = Resources.Load<GameObject>("DropModels/" + item);
        return model;
    }

    void OnEnable()
    {
        if (!collecting && !All.Contains(this)) All.Add(this);
    }

    void OnDisable() => All.Remove(this);

    void Build()
    {
        var prefab = Model(type);
        solid = prefab != null;
        if (solid)
        {
            visual = Instantiate(prefab, transform, false).transform;
            visualScale = FurnaceStation.IsStone(type) ? .27f : .34f;
        }
        else
        {
            visual = new GameObject("Icon").transform;
            visual.SetParent(transform, false);
            var renderer = visual.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = ItemInfo.GetIcon(type);
            visualScale = renderer.sprite ? .38f / Mathf.Max(.001f, renderer.sprite.bounds.size.x, renderer.sprite.bounds.size.y) : 1f;
        }
        visual.localScale = Vector3.one * visualScale;
        shadow = new GameObject("Shadow").AddComponent<SpriteRenderer>();
        shadow.transform.SetParent(transform, false);
        shadow.sprite = UITheme.SoftCircle();
        shadow.transform.rotation = Quaternion.Euler(90, 0, 0);
        shadow.color = new Color(0, 0, 0, .32f);
        shadow.enabled = false;
        phase = Random.Range(0f, 6.28f);
    }

    void Start()
    {
        if (!visual) Build();
    }

    public static WorldPickup Spawn(ItemType type, Vector3 position)
    {
        var obj = new GameObject(type + " pickup");
        obj.transform.position = position;
        var pickup = obj.AddComponent<WorldPickup>();
        pickup.type = type;
        pickup.Build();
        return pickup;
    }

    public static WorldPickup Toss(ItemType type, Vector3 from, Vector3 velocity, float pickupDelay = 0f)
    {
        var p = Spawn(type, from);
        p.velocity = velocity;
        p.collectableFrom = Time.time + Mathf.Max(.45f, pickupDelay);
        return p;
    }

    public static WorldPickup DropNear(ItemType type, Vector3 center, float radius, float pickupDelay = 0f)
    {
        Vector2 direction = Random.insideUnitCircle * radius * 2.4f;
        return Toss(type, center + Vector3.up * .24f,
            new Vector3(direction.x, Random.Range(2.6f, 3.8f), direction.y), pickupDelay);
    }

    public static void DropStack(ItemType type, Vector3 point, int count, float radius)
    {
        while (count > 0)
        {
            var p = DropNear(type, point, radius, .55f);
            p.Count = Mathf.Min(count, Mathf.Max(1, ItemInfo.MaxStack(type)));
            count -= p.Count;
        }
    }

    void Sample(Vector3 at)
    {
        hasGround = false;
        int n = Physics.RaycastNonAlloc(at + Vector3.up * .15f, Vector3.down, hits, 80f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            if (h.normal.y < .45f || h.distance >= best) continue;
            if (AutoPickup.PlayerTransform && h.collider.transform.IsChildOf(AutoPickup.PlayerTransform)) continue;
            best = h.distance;
            ground = h.point.y;
            hasGround = true;
        }
    }

    void Fly(float dt)
    {
        Vector3 p = transform.position;
        velocity.y -= 20f * dt;
        Vector3 move = velocity * dt;
        if (move.sqrMagnitude > .000001f)
        {
            int n = Physics.SphereCastNonAlloc(p, .07f, move.normalized, hits, move.magnitude, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Vector3 normal = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance >= nearest || h.normal.y > .45f) continue;
                if (AutoPickup.PlayerTransform && h.collider.transform.IsChildOf(AutoPickup.PlayerTransform)) continue;
                normal = h.normal;
                nearest = h.distance;
            }
            if (nearest < float.PositiveInfinity)
            {
                move = move.normalized * Mathf.Max(0, nearest - .005f);
                velocity = Vector3.Reflect(velocity, normal) * .34f;
            }
        }
        Sample(p + new Vector3(move.x, 0, move.z));
        if (!hasGround && velocity.y < 0)
        {
            velocity = Vector3.zero;
            return;
        }
        p += move;
        if (hasGround && velocity.y <= 0 && p.y <= ground + Rest)
        {
            p.y = ground + Rest;
            if (++bounces >= 2 || velocity.y > -1.5f)
            {
                velocity = Vector3.zero;
                resting = true;
            }
            else velocity = new Vector3(velocity.x * .46f, -velocity.y * .3f, velocity.z * .46f);
        }
        transform.position = p;
    }

    void MergeNearby()
    {
        int max = ItemInfo.MaxStack(type);
        if (!IsCollectable || Count >= max || Protected) return;
        for (int i = All.Count - 1; i >= 0 && Count < max; i--)
        {
            var other = All[i];
            if (!other || other == this || !other.resting || !other.IsCollectable || other.type != type ||
                other.GetInstanceID() < GetInstanceID() || (other.transform.position - transform.position).sqrMagnitude > .64f) continue;
            int moved = Mathf.Min(other.Count, max - Count);
            Count += moved;
            other.Count -= moved;
            age = Mathf.Min(age, other.age);
            if (other.Count == 0) { other.gameObject.SetActive(false); Destroy(other.gameObject); }
        }
    }

    public int TryCollect(GridInventory bag, Transform player)
    {
        if (!IsCollectable || !bag || !player) return 0;
        int n = Count;
        while (n > 0 && !bag.HasRoomFor(type, n)) n--;
        if (n == 0 || !bag.TryAddItem(type, n)) return 0;
        Count -= n;
        if (Count == 0) Collect(player);
        return n;
    }

    public void Collect(Transform player)
    {
        if (collecting) return;
        collecting = true;
        target = player;
        origin = transform.position;
        All.Remove(this);
        if (shadow) shadow.enabled = false;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        if (collecting)
        {
            collectTime += dt;
            float t = Mathf.Clamp01(collectTime / .16f);
            transform.position = Vector3.Lerp(origin, target ? target.position + Vector3.up * .85f : origin, t * t);
            visual.localScale = Vector3.one * (visualScale * (1 - t));
            if (t >= 1) Destroy(gameObject);
            return;
        }
        age += dt;
        if (!Protected && age >= 300f) { gameObject.SetActive(false); Destroy(gameObject); return; }
        if (!resting) Fly(dt);
        else if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + .32f;
            Sample(transform.position);
            if (hasGround && Mathf.Abs(transform.position.y - ground - Rest) > .03f) resting = false;
            else MergeNearby();
        }
        visual.localPosition = Vector3.up * (resting ? Mathf.Sin(age * 2.9f + phase) * .045f : 0);
        if (solid) visual.localRotation = Quaternion.Euler(0, age * 88f + phase * 57f, 0);
        else
        {
            var cam = Camera.main;
            if (cam) visual.rotation = cam.transform.rotation;
        }
        shadow.enabled = hasGround;
        if (hasGround)
        {
            float scale = .45f / (1 + Mathf.Max(0, transform.position.y - ground - Rest));
            shadow.transform.position = new Vector3(transform.position.x, ground + .008f, transform.position.z);
            shadow.transform.localScale = Vector3.one * (scale / Mathf.Max(.01f, shadow.sprite.bounds.size.x));
        }
    }
}
