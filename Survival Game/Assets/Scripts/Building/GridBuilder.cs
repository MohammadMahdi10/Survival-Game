using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using System.Collections.Generic;

[DefaultExecutionOrder(500)]
[DisallowMultipleComponent]
public sealed class GridBuilder : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private Hotbar hotbar;
    [SerializeField] private Camera view;
    [SerializeField] private Transform playerRoot;
    [Header("Building prefabs")]
    [SerializeField] private GameObject woodBlock;
    [SerializeField] private GameObject woodWall;
    [SerializeField] private GameObject woodStairs;
    [SerializeField] private GameObject woodDoor;
    [SerializeField] private GameObject glassBlock;
    [Header("Placement")]
    [SerializeField, Min(1)] private float reach = 5f;
    [SerializeField, Min(.1f)] private float breakSeconds = .7f;
    [SerializeField] private LayerMask additionalGround;
    [SerializeField] private LayerMask noBuildZones;
    [SerializeField] private ProceduralBiomeGenerator world;
    [SerializeField] private ProceduralTerrainStreamer streamer;

    private Material preview;
    [Header("Aim and outline")]
    [SerializeField] private RectTransform crosshair;
    [SerializeField] private Color outlineColor = new Color(.025f, .025f, .025f, .94f);
    [SerializeField, Range(1f, 4f)] private float outlinePixels = 1.6f;
    [SerializeField] private bool outlineTargetInstead;
    private Mesh lineMesh;
    private readonly List<Vector3> vertices = new(128);
    private readonly List<Vector3> normals = new(128);
    private readonly List<int> indices = new(192);
    private static readonly Vector2[] boxProfile = {
        new(-.5f,-.5f),new(.5f,-.5f),new(.5f,.5f),new(-.5f,.5f)
    };
    private static readonly Vector2[] stairProfile = {
        new(-.5f,-.5f),new(.5f,-.5f),new(.5f,.5f),new(.25f,.5f),
        new(.25f,.25f),new(0,.25f),new(0,0),new(-.25f,0),new(-.25f,-.25f),new(-.5f,-.25f)
    };
    private PlacedBuildingPiece breaking;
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
        if (keys == null || !keys.bKey.wasPressedThisFrame ||
            Cursor.lockState != CursorLockMode.Locked || Time.timeScale <= 0f) return;
        if (!hotbar || !hotbar.Inventory)
        {
            Debug.LogWarning("Assign Hotbar and its inventory to test building.", this);
            return;
        }

        ItemType type = keys.shiftKey.isPressed ? ItemType.Wood : ItemType.WoodBlock;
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
        if (type == ItemType.WoodBlock)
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
        woodBlock = Load("WoodBlock");
        woodStairs = Load("WoodStairs");
        woodWall = Load("WoodWall");
        woodDoor = Load("WoodDoor");
        glassBlock = Load("GlassBlock");
    }
#endif

    private void Awake()
    {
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

    private void OnDestroy()
    {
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
        GUI.DrawTexture(new Rect(x + 1f, y + 1f, 82f * Mathf.Clamp01(progress / breakSeconds), 4f), Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private GameObject Model(ItemType kind) => kind switch
    {
        ItemType.WoodBlock => woodBlock,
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

    private void Draw(ItemType kind, Vector3 centre, Quaternion rotation)
    {
        vertices.Clear();
        normals.Clear();
        indices.Clear();
        bool thin = kind == ItemType.WoodDoor || kind == ItemType.WoodWall;
        float h = kind == ItemType.WoodDoor ? 2f : 1f;
        float depth = thin ? .15f : 1f;
        var profile = kind == ItemType.WoodStairs ? stairProfile : boxProfile;
        Vector3 left = rotation * Vector3.left * .502f;
        Vector3 Offset(Vector2 v) => centre + rotation * new Vector3(0, v.y * (h + .004f), v.x * (depth + .004f));
        for (int i = 0; i < profile.Length; i++)
        {
            Vector3 a = Offset(profile[i]);
            Vector3 b = Offset(profile[(i + 1) % profile.Length]);
            Stroke(a + left, b + left);
            Stroke(a - left, b - left);
            Stroke(a + left, a - left);
        }
        if (indices.Count == 0) return;
        lineMesh.Clear();
        lineMesh.SetVertices(vertices);
        lineMesh.SetNormals(normals);
        lineMesh.SetTriangles(indices, 0);
        preview.color = outlineColor;
        Graphics.DrawMesh(lineMesh, Matrix4x4.identity, preview, 0, view, 0, null, ShadowCastingMode.Off, false);
    }

    private void DrawTarget(PlacedBuildingPiece piece)
    {
        if (piece.IsDoor)
        {
            var hinge = piece.transform.Find("Hinge");
            if (hinge)
            {
                Draw(piece.Kind, hinge.TransformPoint(Vector3.right * .5f), hinge.rotation);
                return;
            }
        }
        Draw(piece.Kind, piece.Centre, piece.transform.rotation);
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
        bool door = kind == ItemType.WoodDoor;
        bool thin = door || kind == ItemType.WoodWall;
        float height = door ? 2f : 1f;
        Vector3 eye = view.transform.position;
        Vector3 forward = Cardinal(hit.point - eye);
        p = hit.point;
        rot = Quaternion.identity;
        if (!support)
        {
            if (!Ground(hit.collider) || hit.normal.y < .82f) return false;
            p.x = Mathf.Round(p.x);
            p.z = Mathf.Round(p.z);
            if (thin)
            {
                Vector3 edge = Cardinal(hit.point - p);
                if ((hit.point - p).sqrMagnitude < .01f) edge = -forward;
                p += edge * .5f;
                forward = Vector3.Dot(edge, eye - p) >= 0 ? edge : -edge;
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
                if (!other) continue;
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
                Vector3 edge = vertical ? Cardinal(hit.point - at) : face;
                if (vertical)
                    p = at + edge * .5f + Vector3.up * sign * ((height + 1f) * .5f);
                else
                    p = at + edge * .575f + Vector3.up * ((height - 1f) * .5f);
                forward = Vector3.Dot(edge, eye - p) >= 0 ? edge : -edge;
            }
            else p = at + (vertical ? Vector3.up * sign : face);
        }
        if (thin || kind == ItemType.WoodStairs) rot = Quaternion.LookRotation(forward);
        return true;
    }

    private bool Allowed(Vector3 p, Quaternion rot, ItemType kind)
    {
        bool thin = kind == ItemType.WoodDoor || kind == ItemType.WoodWall;
        float height = kind == ItemType.WoodDoor ? 2f : 1f;
        Vector3 half = thin ? new Vector3(.416f, height * .5f - .012f, .068f) : Vector3.one * .488f;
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
            if (c.GetComponentInParent<PlacedBuildingPiece>() || !Ground(c)) return false;
            if (Physics.CheckBox(p + Vector3.up * .105f, half - Vector3.up * .105f, rot,
                1 << c.gameObject.layer, QueryTriggerInteraction.Ignore)) return false;
        }
        return true;
    }

    private void ResetBreak()
    {
        breaking = null;
        progress = 0f;
    }

    private void LateUpdate()
    {
        var mouse = Mouse.current;
        if (!view) view = Camera.main;
        if (!view || !view.isActiveAndEnabled || !hotbar || !hotbar.Inventory || mouse == null ||
            Cursor.lockState != CursorLockMode.Locked || Time.timeScale <= 0f ||
            (streamer && (streamer.IsInsideCave || !streamer.WorldReady)) || !Aim(out var hit))
        {
            ResetBreak();
            return;
        }
        var piece = hit.collider.GetComponentInParent<PlacedBuildingPiece>();
        ItemStack held = hotbar.SelectedStack;
        if (piece && mouse.leftButton.isPressed && (held.IsEmpty || HoldingPiece))
        {
            DrawTarget(piece);
            if (breaking != piece) { breaking = piece; progress = 0f; }
            progress += Time.deltaTime;
            if (progress >= breakSeconds)
            {
                bool drop = !hotbar.Inventory.TryAddItem(piece.Kind);
                doors.Remove(piece);
                piece.gameObject.SetActive(false);
                Destroy(piece.gameObject);
                if (drop) WorldPickup.DropNear(piece.Kind, hit.point, .15f, .4f);
                ResetBreak();
            }
            return;
        }
        ResetBreak();
        if (piece && piece.IsDoor)
        {
            DrawTarget(piece);
            if (mouse.rightButton.wasPressedThisFrame) piece.Toggle(view.transform.position);
            return;
        }
        if (!HoldingPiece)
        {
            if (piece && held.IsEmpty) DrawTarget(piece);
            return;
        }
        var prefab = Model(held.type);
        if (!prefab || !Snap(hit, piece, held.type, out var p, out var rotation)) return;
        bool valid = Allowed(p, rotation, held.type);
        if (held.type == ItemType.WoodDoor && !prefab.transform.Find("Hinge")) valid = false;
        if (!valid || !mouse.rightButton.wasPressedThisFrame)
        {
            if (outlineTargetInstead && piece) DrawTarget(piece);
            else if (valid) Draw(held.type, p, rotation);
            return;
        }
        var obj = Instantiate(prefab, p, rotation);
        var marker = obj.AddComponent<PlacedBuildingPiece>();
        marker.Setup(held.type);
        if (!hotbar.Inventory.TryConsumeSlot(hotbar.SelectedIndex, held.type))
        {
            Destroy(obj);
            return;
        }
        if (marker.IsDoor) doors.Add(marker);
    }
}
