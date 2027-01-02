using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using System.Collections.Generic;

[DefaultExecutionOrder(500)]
[DisallowMultipleComponent]
public sealed class GridBuilder : MonoBehaviour
{
    public static event System.Action<Hotbar> PiecePlaced;

    [Header("Player")]
    [SerializeField] private Hotbar hotbar;
    [SerializeField] private Camera view;
    [SerializeField] private Transform playerRoot;
    [Header("Building prefabs")]
    [SerializeField] private GameObject woodBlock;
    [SerializeField] private GameObject plainsStoneBlock;
    [SerializeField] private GameObject desertStoneBlock;
    [SerializeField] private GameObject swampStoneBlock;
    [SerializeField] private GameObject iceStoneBlock;
    [SerializeField] private GameObject woodWall;
    [SerializeField] private GameObject woodStairs;
    [SerializeField] private GameObject woodDoor;
    [SerializeField] private GameObject glassBlock;
    [SerializeField] private GameObject logBlock;
    [Header("Spruce prefabs")]
    [SerializeField] private GameObject spruceLog;
    [SerializeField] private GameObject sprucePlanks;
    [SerializeField] private GameObject spruceWall;
    [SerializeField] private GameObject spruceStairs;
    [SerializeField] private GameObject spruceDoor;
    [SerializeField] private GameObject spruceFoundation;
    [Header("Mangrove prefabs")]
    [SerializeField] private GameObject mangroveLog;
    [SerializeField] private GameObject mangrovePlanks;
    [SerializeField] private GameObject mangroveWall;
    [SerializeField] private GameObject mangroveStairs;
    [SerializeField] private GameObject mangroveDoor;
    [SerializeField] private GameObject mangroveFoundation;
    [Header("Stone stairs and walls")]
    [SerializeField] private GameObject plainsStoneWallPrefab;
    [SerializeField] private GameObject plainsStoneStairsPrefab;
    [SerializeField] private GameObject desertStoneWallPrefab;
    [SerializeField] private GameObject desertStoneStairsPrefab;
    [SerializeField] private GameObject swampStoneWallPrefab;
    [SerializeField] private GameObject swampStoneStairsPrefab;
    [SerializeField] private GameObject iceStoneWallPrefab;
    [SerializeField] private GameObject iceStoneStairsPrefab;
    [Header("Ground and storage")]
    [SerializeField] private GameObject dirtPrefab;
    [SerializeField] private GameObject chestPrefab;
    [SerializeField] private GameObject respawnAnchorPrefab;
    [SerializeField] private GameObject sandPrefab;
    [SerializeField, Min(.1f)] private float dirtSeconds = .55f;
    [SerializeField, Min(.1f)] private float stoneWallSeconds = 1.2f;
    [SerializeField, Min(.1f)] private float stoneStairSeconds = 1.5f;
    private ChestWorld chests;
    private Vector2Int digCell;
    private ItemType digMaterial;
    private readonly Dictionary<ItemType, GameObject> generated = new();

    [Header("Placement")]
    [SerializeField, Min(1)] private float reach = 5f;

    [SerializeField] private LayerMask additionalGround;
    [SerializeField] private LayerMask noBuildZones;
    [SerializeField] private ProceduralBiomeGenerator world;
    [SerializeField] private ProceduralTerrainStreamer streamer;

    [Header("Mining times in seconds")]
    [UnityEngine.Serialization.FormerlySerializedAs("breakSeconds")]
    [SerializeField, Min(.1f)] private float plankSeconds = .7f;
    [SerializeField, Min(.1f)] private float logSeconds = 1.1f;
    [SerializeField, Min(.1f)] private float wallSeconds = .45f;
    [SerializeField, Min(.1f)] private float stairSeconds = .65f;
    [SerializeField, Min(.1f)] private float doorSeconds = .85f;
    [SerializeField, Min(.1f)] private float foundationSeconds = 1.2f;
    [SerializeField, Min(.1f)] private float glassSeconds = .3f;
    [SerializeField, Min(.1f)] private float smallStoneSeconds = .35f;
    [SerializeField, Min(.1f)] private float stoneBlockSeconds = 1.8f;
    [SerializeField, Min(.1f)] private float furnaceSeconds = 2.4f;
    [SerializeField, Min(.1f)] private float rockSeconds = 1.5f;
    [SerializeField, Min(.1f)] private float sandSeconds = .4f;

    [Header("Mining animation")]
    [SerializeField, Min(.1f)] private float swingInterval = .45f;
    [SerializeField, Min(0f)] private float chipDelay = .12f;
    private float nextSwing;
    private float chipAt;
    private bool chipPending;

    [Header("Furnace")]
    [SerializeField] GameObject furnace;
    [SerializeField] FurnacePanel furnacePanel;
    private float duration;

    [Header("Wooden foundations")]
    [SerializeField] private GameObject woodFoundation;
    [SerializeField, Min(1f)] private float maxLegLength = 8f;
    [SerializeField, Min(0f)] private float extraLift = .25f;
    private const float DeckHalf = .075f;
    private const float FootInset = .4f;
    private const float Embed = .08f;
    private readonly float[] lengths = new float[4];
    private readonly RaycastHit[] groundHits = new RaycastHit[48];
    private static readonly string[] legs = { "LegFL", "LegFR", "LegBL", "LegBR" };
    private static readonly Vector3[] corners =
    {
        new Vector3(-FootInset,0,FootInset), new Vector3(FootInset,0,FootInset),
        new Vector3(-FootInset,0,-FootInset), new Vector3(FootInset,0,-FootInset)
    };
    private string foundationError;

    private Material preview;
    [Header("Aim and outline")]
    [SerializeField] private RectTransform crosshair;
    [SerializeField] private Color outlineColor = new Color(.025f, .025f, .025f, .94f);
    [SerializeField, Range(1f, 4f)] private float outlinePixels = 1.6f;
    private Mesh lineMesh;
    private readonly List<Vector3> vertices = new(128);
    private readonly List<Vector3> normals = new(128);
    private readonly List<int> indices = new(192);
    private Component breaking;
    private float progress;
    private readonly List<PlacedBuildingPiece> doors = new();
    private readonly Collider[] overlaps = new Collider[96];
    private readonly RaycastHit[] hits = new RaycastHit[48];
    private Collider[] body;
    public bool HoldingPiece => hotbar && hotbar.Inventory && !hotbar.SelectedStack.IsEmpty &&
        ItemInfo.IsBuildingPiece(hotbar.SelectedStack.type);

#if UNITY_EDITOR
    private void Update()
    {
        var keys = Keyboard.current;
        if (keys != null && keys.f10Key.wasPressedThisFrame && hotbar && hotbar.Inventory &&
            Cursor.lockState == CursorLockMode.Locked && Time.timeScale > 0f)
        {
            hotbar.Inventory.TryAddItem(ItemType.RespawnAnchor, 2);
            return;
        }
        if (keys != null && keys.f9Key.wasPressedThisFrame && hotbar && hotbar.Inventory &&
            Cursor.lockState == CursorLockMode.Locked && Time.timeScale > 0f)
        {
            foreach (var test in new[] { ItemType.Chest, ItemType.Dirt, ItemType.Sand, ItemType.PlainsStoneBlock,
                ItemType.DesertStoneBlock, ItemType.SwampStoneBlock, ItemType.IceStoneBlock })
                hotbar.Inventory.TryAddItem(test, test == ItemType.Chest ? 2 : 8);
            return;
        }
        if (keys != null && keys.f8Key.wasPressedThisFrame && hotbar && hotbar.Inventory &&
            Cursor.lockState == CursorLockMode.Locked && Time.timeScale > 0f)
        {
            hotbar.Inventory.TryAddItem(keys.shiftKey.isPressed ? ItemType.MangroveLog : ItemType.SpruceLog, 32);
            return;
        }
        if (keys != null && keys.f7Key.wasPressedThisFrame && hotbar && hotbar.Inventory &&
            Cursor.lockState == CursorLockMode.Locked && Time.timeScale > 0f)
        {
            bool ok = true;
            foreach (ItemType t in new[] { ItemType.PlainsStone, ItemType.DesertStone, ItemType.SwampStone, ItemType.IceStone, ItemType.Sand, ItemType.Mutton })
                ok &= hotbar.Inventory.TryAddItem(t, FurnaceStation.IsStone(t) ? 9 : 8);
            PromptUI.Show(ok ? "Test supplies added" : "Some stacks did not fit");
            return;
        }
        if (keys == null || !keys.bKey.wasPressedThisFrame ||
            Cursor.lockState != CursorLockMode.Locked || Time.timeScale <= 0f) return;
        if (!hotbar || !hotbar.Inventory)
        {
            Debug.LogWarning("Assign Hotbar and its inventory to test building.", this);
            return;
        }

        ItemType type = keys.altKey.isPressed ? ItemType.WoodFoundation :
            keys.shiftKey.isPressed ? ItemType.Wood : ItemType.WoodBlock;
        GridInventory bag = hotbar.Inventory;
        int max = ItemInfo.MaxStack(type);
        int room = 0;
        for (int i = 0; i < bag.SlotCount; i++)
        {
            ItemStack stack = bag.GetSlot(i);
            if (stack.IsEmpty) room += max;
            else if (stack.type == type) room += Mathf.Max(0, max - stack.count);
        }

        int amount = Mathf.Min(64, room);
        if (amount == 0 || !bag.TryAddItem(type, amount))
        {
            PromptUI.Show("Inventory full");
            return;
        }

        string message = "+" + amount + " " + ItemInfo.GetName(type);
        if (ItemInfo.IsBuildingPiece(type))
        {
            for (int i = 0; i < GridInventory.HotbarSize; i++)
            {
                ItemStack stack = bag.GetSlot(i);
                if (stack.IsEmpty || stack.type != type) continue;
                hotbar.Select(i);
                PromptUI.Show(message);
                return;
            }
            message += " in backpack";
        }
        PromptUI.Show(message);
    }

    private void Reset()
    {
        playerRoot = transform;
        hotbar = FindFirstObjectByType<Hotbar>(FindObjectsInactive.Include);
        view = Camera.main;
        world = FindFirstObjectByType<ProceduralBiomeGenerator>();
        streamer = FindFirstObjectByType<ProceduralTerrainStreamer>();
        GameObject Load(string id) =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Building/Prefabs/" + id + ".prefab");
        woodFoundation = Load("WoodFoundation");
        woodBlock = Load("WoodBlock");
        plainsStoneBlock = Load("PlainsStoneBlock");
        desertStoneBlock = Load("DesertStoneBlock");
        swampStoneBlock = Load("SwampStoneBlock");
        iceStoneBlock = Load("IceStoneBlock");
        woodStairs = Load("WoodStairs");
        woodWall = Load("WoodWall");
        woodDoor = Load("WoodDoor");
        glassBlock = Load("GlassBlock");
    }
#endif

    private void Awake()
    {
        if (!furnacePanel) furnacePanel = GetComponent<FurnacePanel>();
        if (furnacePanel) furnacePanel.InteractionMotion += PlayInteraction;
        if (!playerRoot) playerRoot = transform;
        if (!hotbar) hotbar = FindFirstObjectByType<Hotbar>();
        if (!view) view = Camera.main;
        if (!world) world = FindFirstObjectByType<ProceduralBiomeGenerator>();
        if (!streamer) streamer = FindFirstObjectByType<ProceduralTerrainStreamer>();
        body = playerRoot.GetComponentsInChildren<Collider>(true);
        Shader shader = Resources.Load<Shader>("GridBuildPreview");
        if (!shader)
        {
            Debug.LogError("Keep GridBuildPreview.shader in a Resources folder.", this);
            enabled = false;
            return;
        }
        preview = new Material(shader);
        lineMesh = new Mesh { name = "Build outline" };
        lineMesh.MarkDynamic();
    }

    private void PlayInteraction()
    {
        PiecePlaced?.Invoke(hotbar);
    }

    private void OnDestroy()
    {
        if (furnacePanel) furnacePanel.InteractionMotion -= PlayInteraction;
        if (preview) Destroy(preview);
        if (lineMesh) Destroy(lineMesh);
    }

    private void OnDisable() => ResetBreak();

    private void OnGUI()
    {
        if (!breaking || progress <= 0f || Event.current.type != EventType.Repaint) return;
        Color previous = GUI.color;
        float x = Screen.width * .5f - 42f;
        float y = Screen.height * .5f + 23f;
        GUI.color = new Color(0f, 0f, 0f, .72f);
        GUI.DrawTexture(new Rect(x, y, 84f, 6f), Texture2D.whiteTexture);
        GUI.color = new Color(1f, .82f, .37f);
        GUI.DrawTexture(new Rect(x + 1f, y + 1f, 82f * Mathf.Clamp01(progress / duration), 4f), Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private GameObject Generated(ItemType kind, GameObject assigned)
    {
        if (assigned) return assigned;
        if (!generated.TryGetValue(kind, out var prefab))
            generated[kind] = prefab = Resources.Load<GameObject>("Settlement/" + kind);
        return prefab;
    }

    private GameObject Model(ItemType kind) => kind switch
    {
        ItemType.PlainsStoneWall => Generated(kind, plainsStoneWallPrefab),
        ItemType.PlainsStoneStairs => Generated(kind, plainsStoneStairsPrefab),
        ItemType.DesertStoneWall => Generated(kind, desertStoneWallPrefab),
        ItemType.DesertStoneStairs => Generated(kind, desertStoneStairsPrefab),
        ItemType.SwampStoneWall => Generated(kind, swampStoneWallPrefab),
        ItemType.SwampStoneStairs => Generated(kind, swampStoneStairsPrefab),
        ItemType.IceStoneWall => Generated(kind, iceStoneWallPrefab),
        ItemType.IceStoneStairs => Generated(kind, iceStoneStairsPrefab),
        ItemType.Dirt => Generated(kind, dirtPrefab),
        ItemType.Chest => Generated(kind, chestPrefab),
        ItemType.RespawnAnchor => Generated(kind, respawnAnchorPrefab),
        ItemType.Sand => Generated(kind, sandPrefab),
        ItemType.SpruceLog when spruceLog != null => spruceLog,
        ItemType.SprucePlanks when sprucePlanks != null => sprucePlanks,
        ItemType.SpruceWall when spruceWall != null => spruceWall,
        ItemType.SpruceStairs when spruceStairs != null => spruceStairs,
        ItemType.SpruceDoor when spruceDoor != null => spruceDoor,
        ItemType.SpruceFoundation when spruceFoundation != null => spruceFoundation,
        ItemType.MangroveLog when mangroveLog != null => mangroveLog,
        ItemType.MangrovePlanks when mangrovePlanks != null => mangrovePlanks,
        ItemType.MangroveWall when mangroveWall != null => mangroveWall,
        ItemType.MangroveStairs when mangroveStairs != null => mangroveStairs,
        ItemType.MangroveDoor when mangroveDoor != null => mangroveDoor,
        ItemType.MangroveFoundation when mangroveFoundation != null => mangroveFoundation,
        _ when ItemInfo.Shape(kind) != kind => Resources.Load<GameObject>("WoodVariants/" + kind),
        ItemType.Furnace => furnace,
        ItemType.WoodFoundation => woodFoundation,
        ItemType.Wood => logBlock,
        ItemType.WoodBlock => woodBlock,
        ItemType.PlainsStoneBlock => plainsStoneBlock,
        ItemType.DesertStoneBlock => desertStoneBlock,
        ItemType.SwampStoneBlock => swampStoneBlock,
        ItemType.IceStoneBlock => iceStoneBlock,
        ItemType.WoodStairs => woodStairs,
        ItemType.WoodWall => woodWall,
        ItemType.WoodDoor => woodDoor,
        ItemType.GlassBlock => glassBlock,
        _ => null
    };

    private Ray AimRay()
    {
        if (!crosshair) return view.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
        Canvas canvas = crosshair.GetComponentInParent<Canvas>();
        Camera ui = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? (canvas.worldCamera ? canvas.worldCamera : view) : null;
        Vector3 centre = crosshair.TransformPoint(crosshair.rect.center);
        return view.ScreenPointToRay(RectTransformUtility.WorldToScreenPoint(ui, centre));
    }

    private void Stroke(Vector3 a, Vector3 b)
    {
        Vector3 sa = view.WorldToScreenPoint(a);
        Vector3 sb = view.WorldToScreenPoint(b);
        float near = view.nearClipPlane + .002f;
        if (sa.z <= near && sb.z <= near) return;
        if (sa.z <= near) sa = view.WorldToScreenPoint(Vector3.Lerp(a, b, (near - sa.z) / (sb.z - sa.z)));
        else if (sb.z <= near) sb = view.WorldToScreenPoint(Vector3.Lerp(b, a, (near - sb.z) / (sa.z - sb.z)));
        Vector3 dir = new Vector3(sb.x - sa.x, sb.y - sa.y, 0f);
        if (dir.sqrMagnitude < .001f) return;
        dir = dir.normalized * (outlinePixels * .5f);
        Vector3 side = new Vector3(-dir.y, dir.x, 0f);
        sa -= dir;
        sb += dir;
        int start = vertices.Count;
        vertices.Add(view.ScreenToWorldPoint(sa - side));
        vertices.Add(view.ScreenToWorldPoint(sa + side));
        vertices.Add(view.ScreenToWorldPoint(sb + side));
        vertices.Add(view.ScreenToWorldPoint(sb - side));
        for (int i = 0; i < 4; i++) normals.Add(Vector3.up);
        indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
        indices.Add(start); indices.Add(start + 2); indices.Add(start + 3);
    }

    private void DrawSquare(Vector3 centre, Vector3 normal, bool stilts = false, float radius = .502f)
    {
        vertices.Clear();
        normals.Clear();
        indices.Clear();

        Vector3 right = Mathf.Abs(normal.y) > 0.7f
            ? Vector3.ProjectOnPlane(Vector3.right, normal).normalized
            : Vector3.Cross(Vector3.up, normal).normalized;

        Vector3 up = Vector3.Cross(normal, right).normalized;

        right *= radius;
        up *= radius;

        Vector3 a = centre - right - up;
        Vector3 b = centre + right - up;
        Vector3 c = centre + right + up;
        Vector3 d = centre - right + up;

        Stroke(a, b);
        Stroke(b, c);
        Stroke(c, d);
        Stroke(d, a);
        if (stilts)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 top = centre + corners[i];
                Stroke(top, top - Vector3.up * (lengths[i] + DeckHalf * 2f - Embed));
            }
        }

        if (indices.Count == 0) return;

        lineMesh.Clear();
        lineMesh.SetVertices(vertices);
        lineMesh.SetNormals(normals);
        lineMesh.SetTriangles(indices, 0);

        preview.color = outlineColor;

        Graphics.DrawMesh(
            lineMesh,
            Matrix4x4.identity,
            preview,
            0,
            view,
            0,
            null,
            ShadowCastingMode.Off,
            false
        );
    }

    private void DrawTarget(
        PlacedBuildingPiece piece,
        RaycastHit hit)
    {
        if (FurnaceStation.IsStone(piece.Kind))
        {
            var box = piece.GetComponent<BoxCollider>();
            if (box) DrawSquare(box.bounds.center + Vector3.up * (box.bounds.extents.y + .006f), Vector3.up, false, .2f);
            return;
        }
        if (ItemInfo.Shape(piece.Kind) == ItemType.WoodFoundation)
        {
            DrawSquare(piece.Centre + Vector3.up * (DeckHalf + .004f), Vector3.up);
            return;
        }
        Vector3 centre = piece.PanelCentre;

        Vector3 normal = Mathf.Abs(hit.normal.y) > 0.7f
            ? Vector3.up * Mathf.Sign(hit.normal.y)
            : Cardinal(hit.normal);

        float depth = 0.503f;

        if (piece.Thin)
        {
            Vector3 panel = piece.PanelNormal;

            normal = Vector3.Dot(
                panel,
                view.transform.position - centre
            ) >= 0f ? panel : -panel;

            depth = 0.079f;
        }

        if (piece.IsDoor)
        {
            centre += Vector3.up *
                (hit.point.y >= centre.y ? 0.5f : -0.5f);
        }

        DrawSquare(centre + normal * depth, normal);
    }

    private static Vector3 Cardinal(Vector3 v)
    {
        if (Mathf.Abs(v.x) > Mathf.Abs(v.z)) return Vector3.right * Mathf.Sign(v.x);
        return Vector3.forward * Mathf.Sign(v.z);
    }

    private bool Aim(out RaycastHit best)
    {
        best = default;
        int n = Physics.RaycastNonAlloc(AimRay(), hits,
            reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (n == hits.Length) return false;
        float near = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            if (hits[i].distance >= near || hits[i].collider.transform.IsChildOf(playerRoot)) continue;
            best = hits[i];
            near = best.distance;
        }
        return best.collider != null;
    }

    private bool Ground(Collider c) => c is TerrainCollider ||
        (additionalGround.value & (1 << c.gameObject.layer)) != 0;

    private bool Snap(RaycastHit hit, PlacedBuildingPiece support, ItemType kind,
        out Vector3 p, out Quaternion rot)
    {
        kind = ItemInfo.Shape(kind);
        bool door = kind == ItemType.WoodDoor;
        bool thin = door || kind == ItemType.WoodWall;
        float height = door ? 2f : 1f;
        Vector3 eye = view.transform.position;
        Vector3 look = view.transform.forward;
        look.y = 0f;

        if (look.sqrMagnitude < 0.0001f)
            look = Vector3.Cross(view.transform.right, Vector3.up);

        Vector3 forward = Cardinal(look.normalized);
        Vector3 facing = forward;
        p = hit.point;
        rot = Quaternion.identity;
        if (support && FurnaceStation.IsStone(support.Kind)) return false;
        if (kind == ItemType.WoodFoundation)
            return PlanFoundation(hit, support, out p);
        if (support && ItemInfo.Shape(support.Kind) == ItemType.WoodFoundation)
        {
            if (hit.normal.y < .7f || hit.point.y < support.Centre.y) return false;
            p = support.Centre + Vector3.up * (DeckHalf + height * .5f);
            if (thin)
            {
                Vector3 edge = facing * Mathf.Sign(Vector3.Dot(hit.point - support.Centre, facing));
                p += edge * .5f;
                forward = -facing;
            }
        }
        else if (!support)
        {
            if (!Ground(hit.collider) || hit.normal.y < .82f) return false;
            p.x = Mathf.Round(p.x);
            p.z = Mathf.Round(p.z);
            if (thin)
            {
                Vector3 edge = facing *
                    Mathf.Sign(Vector3.Dot(hit.point - p, facing));

                p += edge * 0.5f;
                forward = -facing;
            }
            if (!hit.collider.Raycast(new Ray(p + Vector3.up * 1.2f, Vector3.down), out var ground, 2.4f))
                return false;
            p.y = ground.point.y + height * .5f - .025f;
            int count = Physics.OverlapSphereNonAlloc(p, 1.7f, overlaps, ~0, QueryTriggerInteraction.Ignore);
            float best = .31f;
            float y = p.y;
            for (int i = 0; i < count; i++)
            {
                var other = overlaps[i].GetComponentInParent<PlacedBuildingPiece>();
                if (!other || FurnaceStation.IsStone(other.Kind) || ItemInfo.Shape(other.Kind) == ItemType.WoodFoundation) continue;
                float baseY = other.Centre.y - other.Height * .5f + height * .5f;
                float snapY = baseY + Mathf.Round(p.y - baseY);
                if (Mathf.Abs(snapY - p.y) < best)
                {
                    best = Mathf.Abs(snapY - p.y);
                    y = snapY;
                }
            }
            p.y = y;
        }
        else
        {
            Vector3 at = support.Centre;
            bool vertical = Mathf.Abs(hit.normal.y) > .7f;
            Vector3 face = Cardinal(hit.normal);
            float sign = Mathf.Sign(hit.normal.y);
            if (support.Thin)
            {
                Vector3 normal = support.transform.forward;
                Vector3 right = support.transform.right;
                if (thin)
                {
                    forward = Vector3.Dot(normal, eye - at) >= 0 ? normal : -normal;
                    if (vertical) p = at + Vector3.up * sign * ((height + support.Height) * .5f);
                    else p = at + right * Mathf.Sign(Vector3.Dot(hit.point - at, right))
                        + Vector3.up * ((height - support.Height) * .5f);
                }
                else
                {
                    float side = Mathf.Sign(Vector3.Dot(vertical ? hit.point - at : hit.normal, normal));
                    if (!vertical && Mathf.Abs(Vector3.Dot(face, right)) > .7f)
                        p = at + face;
                    else
                        p = at + normal * side * (vertical ? .5f : .575f);
                    if (vertical) p.y += sign * (support.Height + 1f) * .5f;
                    else if (support.IsDoor) p.y += Mathf.Sign(hit.point.y - at.y) * .5f;
                }
            }
            else if (thin)
            {
                Vector3 edge = vertical ? facing * Mathf.Sign(Vector3.Dot(hit.point - at, facing)) : face;
                if (vertical)
                    p = at + edge * .5f + Vector3.up * sign * ((height + 1f) * .5f);
                else
                    p = at + edge * .575f + Vector3.up * ((height - 1f) * .5f);
                forward = Vector3.Dot(edge, eye - p) >= 0 ? edge : -edge;
            }
            else p = at + (vertical ? Vector3.up * sign : face);
        }
        if (thin)
        {
            rot = Quaternion.LookRotation(forward);
        }

        if (kind == ItemType.WoodStairs)
        {
            Vector3 lookDirection = view.transform.forward;
            lookDirection.y = 0f;

            if (lookDirection.sqrMagnitude < 0.0001f)
                lookDirection = Vector3.Cross(view.transform.right, Vector3.up);

            Vector3 direction = Cardinal(lookDirection.normalized);

            bool upsideDown = support &&
                (hit.normal.y < -0.7f ||
                (Mathf.Abs(hit.normal.y) <= 0.7f && hit.point.y > p.y));

            rot = Quaternion.LookRotation(
                direction,
                upsideDown ? Vector3.down : Vector3.up
            );
        }

        if (kind == ItemType.Furnace || kind == ItemType.Chest) rot = Quaternion.LookRotation(-facing);
        if (kind == ItemType.Wood)
        {
            if (!support || Mathf.Abs(hit.normal.y) > 0.7f)
            {
                rot = Quaternion.identity;
            }
            else
            {
                Vector3 axis = Cardinal(hit.normal);

                rot = Quaternion.FromToRotation(
                    Vector3.up,
                    axis
                );
            }
        }

        return true;
    }

    private bool Allowed(Vector3 p, Quaternion rot, ItemType kind)
    {
        kind = ItemInfo.Shape(kind);
        bool thin = kind == ItemType.WoodDoor || kind == ItemType.WoodWall;
        bool foundation = kind == ItemType.WoodFoundation;
        float height = foundation ? DeckHalf * 2f : kind == ItemType.WoodDoor ? 2f : 1f;
        Vector3 half = thin ? new Vector3(.416f, height * .5f - .012f, .068f) : Vector3.one * .488f;
        if (foundation) half.y = DeckHalf - .004f;
        if (Vector3.Distance(view.transform.position, p) > reach + .8f) return false;
        Vector2 xz = new Vector2(p.x, p.z);
        if (world && (world.IsInsidePlainsBossArena(p.x, p.z) || world.InsideSwampTreeClearing(xz) ||
            world.InsideVillageClearing(xz) || world.InShrineClearing(xz))) return false;
        if (noBuildZones.value != 0 && Physics.CheckBox(p, half, rot, noBuildZones, QueryTriggerInteraction.Collide)) return false;
        Vector3 extent = Mathf.Abs((rot * Vector3.forward).x) > .5f
            ? new Vector3(half.z, half.y, half.x) : half;
        var bounds = new Bounds(p, extent * 2);
        foreach (var c in body)
            if (c && c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy && bounds.Intersects(c.bounds))
                return false;
        for (int i = doors.Count - 1; i >= 0; i--)
        {
            if (!doors[i]) { doors.RemoveAt(i); continue; }
            Vector3 size = Mathf.Abs(doors[i].transform.forward.x) > .5f ?
                new Vector3(.14f, 1.98f, .83f) : new Vector3(.83f, 1.98f, .14f);
            if (bounds.Intersects(new Bounds(doors[i].Centre, size))) return false;
        }
        int n = Physics.OverlapBoxNonAlloc(p, half, overlaps, rot, ~0, QueryTriggerInteraction.Ignore);
        if (n == overlaps.Length) return false;
        for (int i = 0; i < n; i++)
        {
            var c = overlaps[i];

            if (c.GetComponentInParent<PlacedBuildingPiece>())
                return false;

            if (foundation) return false;
            if (c is TerrainCollider terrain)
            {
                TerrainData data = terrain.terrainData;

                Vector3 local = p - terrain.transform.position;

                float terrainHeight =
                    terrain.transform.position.y +
                    data.GetInterpolatedHeight(
                        Mathf.Clamp01(local.x / data.size.x),
                        Mathf.Clamp01(local.z / data.size.z)
                    );

                float blockTop = p.y + height * 0.5f;

                if (terrainHeight >= blockTop - 0.05f)
                    return false;

                continue;
            }

            if (!Ground(c))
                return false;

            if (Physics.CheckBox(
                p + Vector3.up * .105f,
                half - Vector3.up * .105f,
                rot,
                1 << c.gameObject.layer,
                QueryTriggerInteraction.Ignore))
                return false;
        }

        return true;
    }

    private bool RejectFoundation(string reason)
    {
        foundationError = reason;
        return false;
    }

    private bool GroundBelow(Vector3 point, out float y)
    {
        float range = Mathf.Max(1f, maxLegLength) + 1f;
        int count = Physics.RaycastNonAlloc(point + Vector3.up * range, Vector3.down,
            groundHits, range * 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        y = float.NegativeInfinity;
        if (count == groundHits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var h = groundHits[i];
            if (!Ground(h.collider) || h.collider.GetComponentInParent<PlacedBuildingPiece>() ||
                h.collider.transform.IsChildOf(playerRoot)) continue;
            y = Mathf.Max(y, h.point.y);
        }
        return !float.IsNegativeInfinity(y);
    }

    private bool PlanFoundation(RaycastHit hit, PlacedBuildingPiece support, out Vector3 p)
    {
        p = hit.point;
        bool locked = false;
        if (support)
        {
            if (ItemInfo.Shape(support.Kind) != ItemType.WoodFoundation) return false;
            Vector3 side = Mathf.Abs(hit.normal.y) > .7f ? Cardinal(hit.point - support.Centre) : Cardinal(hit.normal);
            p = support.Centre + side;
            locked = true;
        }
        else
        {
            if (!Ground(hit.collider)) return false;
            p.x = Mathf.Round(p.x);
            p.z = Mathf.Round(p.z);
        }

        Vector3 scan = new Vector3(1.01f, maxLegLength + 1f, 1.01f);
        int nearby = Physics.OverlapBoxNonAlloc(p, scan, overlaps, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        if (nearby == overlaps.Length) return RejectFoundation("Too many nearby objects");
        for (int i = 0; i < nearby; i++)
        {
            var neighbour = overlaps[i].GetComponentInParent<PlacedBuildingPiece>();
            if (!neighbour || ItemInfo.Shape(neighbour.Kind) != ItemType.WoodFoundation) continue;
            Vector3 diff = neighbour.Centre - p;
            float dx = Mathf.Abs(diff.x), dz = Mathf.Abs(diff.z);
            if (dx < .02f && dz < .02f) return RejectFoundation("Already a foundation here");
            if (!((dx < .02f && Mathf.Abs(dz - 1f) < .02f) || (dz < .02f && Mathf.Abs(dx - 1f) < .02f))) continue;
            if (locked && Mathf.Abs(diff.y) > .015f)
                return RejectFoundation("Adjacent foundations have different heights");
            p.y = neighbour.Centre.y;
            locked = true;
        }

        float highest = float.NegativeInfinity;
        for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                if (!GroundBelow(p + new Vector3(.499f * x, 0, .499f * z), out float y))
                    return RejectFoundation("Ground missing under the deck");
                highest = Mathf.Max(highest, y);
            }
        for (int i = 0; i < 4; i++)
        {
            if (!woodFoundation.transform.Find(legs[i]))
                return RejectFoundation("Missing " + legs[i] + " on WoodFoundation");
            if (!GroundBelow(p + corners[i], out float foot))
                return RejectFoundation("A leg cannot reach ground");
            lengths[i] = foot;
            highest = Mathf.Max(highest, foot);
        }

        if (!locked) p.y = highest + DeckHalf + .06f + extraLift;
        float bottom = p.y - DeckHalf;
        if (bottom < highest + .01f)
            return RejectFoundation("Ground too high. Start the first deck uphill");
        for (int i = 0; i < 4; i++)
        {
            float length = bottom - lengths[i] + Embed;
            lengths[i] = length;
            if (length > maxLegLength)
                return RejectFoundation($"Leg needs {length:F1} m. Increase Max Leg Length");
            Vector3 mid = p + corners[i] - Vector3.up * (DeckHalf + length * .5f);
            Vector3 half = new Vector3(.059f, length * .5f - .002f, .059f);
            if (noBuildZones.value != 0 && Physics.CheckBox(mid, half, Quaternion.identity, noBuildZones,
                QueryTriggerInteraction.Collide)) return RejectFoundation("Protected area");
            int count = Physics.OverlapBoxNonAlloc(mid, half, overlaps, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length) return RejectFoundation("Leg obstructed");
            for (int j = 0; j < count; j++)
            {
                var c = overlaps[j];
                if (!Ground(c) || c.GetComponentInParent<PlacedBuildingPiece>() ||
                    c.transform.IsChildOf(playerRoot)) return RejectFoundation("Leg blocked by " + c.name);
            }
        }
        return true;
    }

    private float SecondsFor(ItemType item)
    {
        if (item == ItemType.Dirt) return dirtSeconds;
        if (item == ItemType.Sand) return sandSeconds;
        if (item == ItemType.RespawnAnchor) return stoneBlockSeconds;
        if (item == ItemType.Chest) return logSeconds;
        if (item is ItemType.PlainsStoneWall or ItemType.DesertStoneWall or ItemType.SwampStoneWall or ItemType.IceStoneWall) return stoneWallSeconds;
        if (item is ItemType.PlainsStoneStairs or ItemType.DesertStoneStairs or ItemType.SwampStoneStairs or ItemType.IceStoneStairs) return stoneStairSeconds;
        if (FurnaceStation.IsStone(item)) return smallStoneSeconds;
        return ItemInfo.Shape(item) switch
        {
            ItemType.Wood => logSeconds,
            ItemType.WoodWall => wallSeconds,
            ItemType.WoodStairs => stairSeconds,
            ItemType.WoodDoor => doorSeconds,
            ItemType.WoodFoundation => foundationSeconds,
            ItemType.GlassBlock => glassSeconds,
            ItemType.Furnace => furnaceSeconds,
            ItemType.PlainsStoneBlock or ItemType.DesertStoneBlock or
                ItemType.SwampStoneBlock or ItemType.IceStoneBlock => stoneBlockSeconds,
            _ => plankSeconds
        };
    }

    private bool AdvanceBreak(Component target, float seconds, ItemType material, RaycastHit hit)
    {
        if (breaking != target)
        {
            breaking = target;
            progress = 0f;
            duration = Mathf.Max(.1f, seconds);
        }

        float interval = Mathf.Max(.1f, swingInterval);
        float delay = Mathf.Clamp(chipDelay, 0f, interval * .9f);
        if (progress == 0f)
        {
            nextSwing = 0f;
            chipPending = false;
        }

        if (progress >= nextSwing && (progress == 0f || progress + delay < duration))
        {
            SwingEvents.Raise();
            chipAt = progress + delay;
            chipPending = true;
            nextSwing += interval;
        }

        progress += Time.deltaTime;
        bool finished = progress >= duration;
        if (finished || (chipPending && progress >= chipAt))
        {
            chipPending = false;
            Color colour = ItemInfo.GetColor(material);
            Vector3 direction = hit.normal + Vector3.up * .3f;
            ResourceChip.Burst(hit.point + hit.normal * .025f, direction, colour, finished ? 10 : 4);
        }

        return finished;
    }

    private void ResetBreak()
    {
        breaking = null;
        chipPending = false;
        progress = 0f;
    }

    void PlaceStone(RaycastHit hit, PlacedBuildingPiece support, ItemType type, bool pressed)
    {
        if (support || !Ground(hit.collider) || hit.normal.y < .7f) return;
        var prefab = WorldPickup.Model(type);
        if (!prefab)
        {
            if (pressed) Debug.LogWarning("Bake the visual model for " + type + " in Tools > Inventory > Bake Prefab Icons.");
            return;
        }
        var at = hit.point;
        var normal = hit.normal.normalized;
        var rot = Quaternion.FromToRotation(Vector3.up, normal);
        var xz = new Vector2(at.x, at.z);
        if (world && (world.IsInsidePlainsBossArena(at.x, at.z) || world.InsideSwampTreeClearing(xz) ||
            world.InsideVillageClearing(xz) || world.InShrineClearing(xz))) return;
        var half = new Vector3(.185f, .14f, .185f);
        Vector3 centre = at + normal * .135f;
        if (noBuildZones.value != 0 && Physics.CheckBox(centre, half, rot, noBuildZones, QueryTriggerInteraction.Collide)) return;
        int count = Physics.OverlapBoxNonAlloc(centre, half, overlaps, rot, ~0, QueryTriggerInteraction.Ignore);
        if (count >= overlaps.Length) return;
        for (int i = 0; i < count; i++) if (overlaps[i] != hit.collider) return;
        DrawSquare(at + normal * .015f, normal, false, .2f);
        if (!pressed) return;
        var obj = Instantiate(prefab);
        obj.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        obj.transform.localScale = Vector3.one * .38f;
        var parts = obj.GetComponentsInChildren<MeshRenderer>();
        if (parts.Length == 0) { Destroy(obj); return; }
        Bounds bounds = parts[0].bounds;
        foreach (var part in parts) bounds.Encapsulate(part.bounds);
        var box = obj.AddComponent<BoxCollider>();
        box.center = bounds.center / .38f;
        box.size = bounds.size / .38f;
        obj.transform.SetPositionAndRotation(at - normal * (bounds.min.y + .012f), rot);
        obj.AddComponent<PlacedBuildingPiece>().Setup(type);
        if (!hotbar.Inventory.TryConsumeSlot(hotbar.SelectedIndex, type)) Destroy(obj);
        else PiecePlaced?.Invoke(hotbar);
    }

    private void LateUpdate()
    {
        if (world && (!streamer || streamer.WorldReady))
        {
            if (!chests) chests = world.GetComponent<ChestWorld>() ?? world.gameObject.AddComponent<ChestWorld>();
            chests.Ready(world.seed, Model(ItemType.Chest));
        }
        if (furnacePanel && furnacePanel.BlocksBuilding)
        {
            ResetBreak();
            return;
        }
        var mouse = Mouse.current;

        if (!view) view = Camera.main;

        if (!view || !view.isActiveAndEnabled ||
            !hotbar || !hotbar.Inventory ||
            mouse == null ||
            Cursor.lockState != CursorLockMode.Locked ||
            Time.timeScale <= 0f ||
            (streamer && (streamer.IsInsideCave || !streamer.WorldReady)) ||
            !Aim(out var hit))
        {
            ResetBreak();
            return;
        }

        var piece = hit.collider
            .GetComponentInParent<PlacedBuildingPiece>();

        ItemStack held = hotbar.SelectedStack;
        bool canMine = held.IsEmpty || !ItemInfo.IsEquippable(held.type);

        if (!piece && canMine && mouse.leftButton.isPressed && world &&
            hit.collider is TerrainCollider && hit.normal.y > .45f &&
            !hit.collider.GetComponentInParent<GatherableResource>())
        {
            Vector3 point = hit.point;
            Vector2Int cell = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z));
            if (breaking != hit.collider || cell != digCell)
            {
                ResetBreak();
                digCell = cell;
                world.GetBiomeBlend(point.x, point.z, out float snow, out float plains, out float desert, out float swamp);
                digMaterial = desert > 0f && desert >= Mathf.Max(snow, plains, swamp) ? ItemType.Sand : ItemType.Dirt;
            }
            if (AdvanceBreak(hit.collider, SecondsFor(digMaterial), digMaterial, hit))
            {
                WorldPickup.DropNear(digMaterial, point + hit.normal * .1f, .35f, .45f);
                ResetBreak();
            }
            return;
        }

        if (piece && piece.Kind == ItemType.RespawnAnchor && mouse.rightButton.wasPressedThisFrame &&
            (Keyboard.current == null || !Keyboard.current.shiftKey.isPressed))
        {
            ResetBreak();
            var anchor = piece.GetComponent<RespawnAnchor>();
            if (anchor)
            {
                anchor.Activate();
                PlayInteraction();
            }
            return;
        }
        if (piece && piece.Kind == ItemType.Chest)
        {
            var chest = piece.GetComponent<StorageChest>();
            if (!chest || !chests || !chests.Loaded)
            {
                ResetBreak();
                return;
            }
            if (mouse.rightButton.wasPressedThisFrame)
            {
                ResetBreak();
                if (furnacePanel) furnacePanel.OpenChest(chest, hotbar.Inventory);
                else Debug.LogError("Assign Furnace Panel on Grid Builder.", this);
                return;
            }
        }

        RockDeposit deposit = piece ? null : hit.collider.GetComponentInParent<RockDeposit>();
        if (deposit && deposit.isActiveAndEnabled && mouse.leftButton.isPressed && canMine)
        {
            float seconds = sandSeconds;
            if (!deposit.IsSand && breaking != deposit)
            {
                float width = StoneYield.Measure(deposit.gameObject, hit.collider);
                int hits = GatherableResource.StoneHits(width);
                float interval = Mathf.Max(.1f, swingInterval);
                float impact = Mathf.Clamp(chipDelay, 0f, interval * .9f);
                seconds = Mathf.Max(rockSeconds, (hits - 1) * interval + impact);
            }
            if (AdvanceBreak(deposit, breaking == deposit ? duration : seconds, deposit.DropType, hit))
            {
                ResetBreak();
                deposit.Collect(hotbar.Inventory);
            }
            return;
        }
        if (piece && piece.Kind == ItemType.Furnace)
        {
            var station = piece.GetComponent<FurnaceStation>();
            if (mouse.rightButton.wasPressedThisFrame)
            {
                ResetBreak();
                if (station && furnacePanel) furnacePanel.Open(station, hotbar.Inventory);
                else PromptUI.Show("Check Furnace Panel and Furnace Station");
                return;
            }
        }

        bool placingDeck = HoldingPiece && ItemInfo.Shape(held.type) == ItemType.WoodFoundation;
        if (placingDeck && Keyboard.current != null && Keyboard.current.shiftKey.isPressed)
        {
            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > .1f)
                extraLift = Mathf.Clamp(extraLift + Mathf.Sign(wheel) * .25f, 0f, Mathf.Max(0f, maxLegLength - .15f));
        }
        if (piece && (!placingDeck || mouse.leftButton.isPressed))
        {
            DrawTarget(piece, hit);
        }

        if (piece && mouse.leftButton.isPressed && canMine)
        {
            if (AdvanceBreak(piece, SecondsFor(piece.Kind), piece.Kind, hit))
            {
                ItemType broken = piece.Kind;
                Vector3 point = hit.point + hit.normal * .08f;
                if (broken == ItemType.Chest && !chests.Remove(piece.GetComponent<StorageChest>()))
                {
                    ResetBreak();
                    return;
                }
                if (broken == ItemType.Chest)
                {
                    var contents = piece.GetComponent<StorageChest>().Record.items;
                    foreach (var stack in contents)
                        if (!stack.IsEmpty) WorldPickup.DropStack(stack.type, point, stack.count, 1.2f);
                }
                else if (broken == ItemType.Furnace)
                {
                    var device = piece.GetComponent<FurnaceStation>();
                    if (device)
                    {
                        for (int slot = 0; slot < 3; slot++)
                        {
                            var stack = device.Slot(slot);
                            if (!stack.IsEmpty) WorldPickup.DropStack(stack.type, point, stack.count, 1.2f);
                        }
                    }
                }
                doors.Remove(piece);
                piece.gameObject.SetActive(false);
                Destroy(piece.gameObject);
                WorldPickup.DropStack(broken, point, 1, .32f);

                ResetBreak();
            }

            return;
        }

        ResetBreak();

        if (piece && piece.IsDoor)
        {
            if (mouse.rightButton.wasPressedThisFrame)
            {
                if (piece.TryToggle(view.transform.position)) PlayInteraction();
            }

            return;
        }

        if (!HoldingPiece) return;

        if (FurnaceStation.IsStone(held.type))
        {
            PlaceStone(hit, piece, held.type, mouse.rightButton.wasPressedThisFrame);
            return;
        }

        var prefab = Model(held.type);
        if (!prefab && mouse.rightButton.wasPressedThisFrame)
            Debug.LogWarning("Assign " + held.type + " to Grid Builder.", this);

        foundationError = null;
        if (!prefab || !Snap(hit, piece, held.type, out var p, out var rotation))
        {
            if (placingDeck && mouse.rightButton.wasPressedThisFrame)
                PromptUI.Show(!prefab ? "Assign Wood Foundation on Grid Builder" :
                    foundationError ?? "Aim at the ground or another foundation");
            return;
        }

        bool valid = Allowed(p, rotation, held.type);

        if (ItemInfo.Shape(held.type) == ItemType.WoodDoor &&
            !prefab.transform.Find("Hinge"))
            valid = false;

        if (placingDeck)
        {
            DrawSquare(p + Vector3.up * (DeckHalf + .004f), Vector3.up, true);
            if (!valid && mouse.rightButton.wasPressedThisFrame)
                PromptUI.Show("Deck blocked, protected or out of reach");
        }
        else if (!piece)
        {
            float halfHeight =
                ItemInfo.Shape(held.type) == ItemType.WoodDoor ? 1f : 0.5f;

            Vector3 groundCentre =
                p - Vector3.up * halfHeight;

            DrawSquare(
                groundCentre + Vector3.up * 0.04f,
                Vector3.up
            );
        }

        if (!valid || !mouse.rightButton.wasPressedThisFrame)
            return;

        if (held.type == ItemType.Chest && (!chests || !chests.Loaded)) return;
        var obj = Instantiate(prefab, p, rotation);

        if (placingDeck)
        {
            for (int i = 0; i < 4; i++)
            {
                Transform leg = obj.transform.Find(legs[i]);
                leg.localPosition = corners[i] - Vector3.up * (DeckHalf + lengths[i] * .5f);
                leg.localScale = new Vector3(.12f, lengths[i], .12f);
            }
        }
        if (held.type == ItemType.Furnace && !obj.GetComponent<FurnaceStation>())
            obj.AddComponent<FurnaceStation>();
        var marker = obj.AddComponent<PlacedBuildingPiece>();

        marker.Setup(held.type);

        if (!hotbar.Inventory.TryConsumeSlot(
            hotbar.SelectedIndex, held.type))
        {
            Destroy(obj);
            return;
        }

        if (held.type == ItemType.Chest && !chests.Register(obj))
        {
            Destroy(obj);
            if (!hotbar.Inventory.TryAddItem(ItemType.Chest))
                WorldPickup.DropNear(ItemType.Chest, p, .4f);
            return;
        }

        if (held.type == ItemType.RespawnAnchor)
        {
            var anchor = obj.GetComponent<RespawnAnchor>();
            if (!anchor) anchor = obj.AddComponent<RespawnAnchor>();
            anchor.Activate();
        }

        if (marker.IsDoor)
        {
            for (int i = doors.Count - 1; i >= 0; i--)
            {
                if (!doors[i])
                {
                    doors.RemoveAt(i);
                    continue;
                }

                if (marker.TryPairWith(doors[i]))
                    break;
            }

            doors.Add(marker);
        }

        PiecePlaced?.Invoke(hotbar);
    }
}
