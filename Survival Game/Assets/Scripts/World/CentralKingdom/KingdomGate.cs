using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

public enum CrownElement { Ice, Plains, Swamp, Desert, Convergence }

public sealed class KingdomGate : MonoBehaviour
{
    [System.Serializable]
    public class Tower
    {
        public Transform tower;
        public Transform blockPoint;
        public ItemType item = ItemType.SpecialItem;
        public GameObject displayPrefab;
        [System.NonSerialized] public GameObject block;
        [System.NonSerialized] public bool filled;
    }
    public Tower ice = new Tower(), plains = new Tower(), swamp = new Tower(), desert = new Tower();
    [Header("Double doors")]
    public Transform leftGate, rightGate;
    [Tooltip("Blue Z points into the arena. Place beyond both open leaves.")]
    public Transform threshold;
    [Range(45, 115)] public float openAngle = 90f;
    [Min(.1f)] public float openSeconds = 2.5f, closeSeconds = 1.8f;
    public bool reverseSwing;
    [Tooltip("Optional stationary pivot markers. Leave empty to use outer mesh edges.")]
    public Transform leftHinge, rightHinge;
    public bool addMissingColliders = true;
    [Header("Interaction and crossing")]
    public float reach = 5f, openingWidth = 12f, passageHeight = 10f;
    public Transform arenaCentre, bossSpawn;
    public float arenaRadius = 32f;
    public CrownBoss bossPrefab;
    [Header("Castle courtyard")]
    [Range(12f, 40f)] public float minimumSpawnDistance = 22f;
    [Tooltip("Use FinalArenaCentre by default. Enable to place the dragon manually at DragonSpawnPoint.")]
    public bool useSpawnMarker = false;
    [Tooltip("Distance from FinalArenaCentre towards the middle of the gate.")]
    [Min(0f)] public float centreInset = 0f;

    private readonly System.Collections.Generic.Dictionary
    <Renderer, bool> towerVisibility =
    new System.Collections.Generic.Dictionary
    <Renderer, bool>();

    public static KingdomGate Preparing { get; private set; }
    private void ReleasePreparation()
    {
        if (Preparing == this) Preparing = null;
    }
#if UNITY_EDITOR
    [Header("Play Mode testing")]
    [Range(1f, 25f)] public float fireSwordTestMultiplier = 5f;
    private WeaponData boostedSword;
    private float normalDamage, boostedDamage;
    private void RestoreSword()
    {
        if (boostedSword == null) return;
        if (Mathf.Approximately(boostedSword.damageMultiplier, boostedDamage))
            boostedSword.damageMultiplier = normalDamage;
        boostedSword = null;
    }
    [ContextMenu("Play Mode/Toggle fire sword boost (F7)")]
    private void ToggleSword()
    {
        if (!Application.isPlaying || !isActiveAndEnabled) return;
        if (boostedSword != null)
        {
            RestoreSword();
            Debug.Log("[Kingdom] Fire sword test boost off.", this);
            return;
        }
        var weapons = player ? player.GetComponentInChildren<WeaponStats>(true) : null;
        if (!weapons && player) weapons = player.GetComponentInParent<WeaponStats>();
        if (!weapons)
        {
            var list = FindObjectsByType<WeaponStats>(FindObjectsSortMode.None);
            if (list.Length == 1) weapons = list[0];
        }
        boostedSword = weapons ? weapons.GetStats(ItemType.FireSword) : null;
        if (boostedSword == null)
        {
            Debug.LogWarning("[Kingdom] Cannot find player WeaponStats with a FireSword entry.", this);
            return;
        }
        normalDamage = boostedSword.damageMultiplier;
        boostedDamage = normalDamage * fireSwordTestMultiplier;
        boostedSword.damageMultiplier = boostedDamage;
        Debug.Log($"[Kingdom] Fire sword {fireSwordTestMultiplier}x until F7 or gate disable.", this);
    }
    [ContextMenu("Play Mode/Fill all four stones (F8)")]
    private void FillForTest()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || slots == null || !stone) return;
        for (int i = 0; i < 4; i++) if (!slots[i].filled) PlaceStone(i);
        Debug.Log("[Kingdom] All four stones placed for testing.", this);
    }
#endif
    private Tower[] slots;
    private Transform player;
    private GridInventory pack;
    private Vector3 last;
    private float amount;
    private int filled;
    private bool tracking, crossed, won, entered;
    private CrownBoss active;
    private Material stone;
    private static readonly int Tint = Shader.PropertyToID("_Color"), Base = Shader.PropertyToID("_BaseColor");

    private sealed class Leaf
    {
        public Transform door;
        public Vector3 closedPosition, pivot, centre;
        public Quaternion closedRotation;
        public float sign;
        public Vector3 half;
        public Quaternion Turn(float degrees) => Quaternion.AngleAxis(sign * degrees, Vector3.up);
        public void Move(float degrees)
        {
            var q = Turn(degrees);
            door.SetPositionAndRotation(pivot + q * (closedPosition - pivot), q * closedRotation);
        }
    }
    private Leaf left, right;
    private bool Measure(out Leaf l, out Leaf r)
    {
        l = r = null;
        if (!threshold || !leftGate || !rightGate ||
           leftGate.IsChildOf(rightGate) || rightGate.IsChildOf(leftGate) ||
           threshold.IsChildOf(leftGate) || threshold.IsChildOf(rightGate)) return false;
        if (!leftGate.TryGetComponent(out MeshFilter lf) || !lf.sharedMesh ||
           !rightGate.TryGetComponent(out MeshFilter rf) || !rf.sharedMesh) return false;
        Vector3 axis = Vector3.ProjectOnPlane(rightGate.TransformPoint(rf.sharedMesh.bounds.center)
            - leftGate.TransformPoint(lf.sharedMesh.bounds.center), Vector3.up);
        if (axis.sqrMagnitude < .01f) return false;
        axis.Normalize();
        Vector3 inward = Vector3.ProjectOnPlane(threshold.forward, Vector3.up).normalized;
        if (Mathf.Abs(Vector3.Dot(Vector3.Cross(Vector3.up, axis), inward)) < .65f) return false;
        if (reverseSwing) inward = -inward;
        l = Describe(leftGate, lf.sharedMesh.bounds, -axis, inward, leftHinge);
        r = Describe(rightGate, rf.sharedMesh.bounds, axis, inward, rightHinge);
        return true;
    }
    private static Leaf Describe(Transform door, Bounds bounds, Vector3 outward, Vector3 inward, Transform marker)
    {
        Vector3 c = door.TransformPoint(bounds.center);
        Vector3 e = bounds.extents;
        Vector3 x = door.TransformVector(Vector3.right * e.x);
        Vector3 y = door.TransformVector(Vector3.up * e.y);
        Vector3 z = door.TransformVector(Vector3.forward * e.z);
        float span = Mathf.Abs(Vector3.Dot(x, outward)) + Mathf.Abs(Vector3.Dot(y, outward)) + Mathf.Abs(Vector3.Dot(z, outward));
        Vector3 hinge = marker ? marker.position : c + outward * span;
        hinge.y = c.y;
        float direction = Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, c - hinge), inward));
        return new Leaf
        {
            door = door,
            closedPosition = door.position,
            closedRotation = door.rotation,
            pivot = hinge,
            centre = c,
            half = new Vector3(x.magnitude, y.magnitude, z.magnitude),
            sign = direction
        };
    }
    private void EnsureSolid(Transform leaf)
    {
        if (!addMissingColliders) return;
        foreach (var col in leaf.GetComponentsInChildren<Collider>())
            if (col.enabled && !col.isTrigger) return;
        var box = leaf.gameObject.AddComponent<BoxCollider>();
        var bounds = leaf.GetComponent<MeshFilter>().sharedMesh.bounds;
        box.center = bounds.center;
        box.size = Vector3.Max(bounds.size, Vector3.one * .01f);
    }
    private void DrawLeaf(Leaf leaf)
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(leaf.pivot, .21f);
        Vector3 tip = leaf.centre * 2 - leaf.pivot, previous = tip;
        for (int i = 1; i <= 24; i++)
        {
            Vector3 p = leaf.pivot + leaf.Turn(openAngle * i / 24f) * (tip - leaf.pivot);
            Gizmos.DrawLine(previous, p);
            previous = p;
        }
        Gizmos.color = Color.cyan;
        var old = Gizmos.matrix;
        Quaternion q = leaf.Turn(openAngle);
        Gizmos.matrix = Matrix4x4.TRS(leaf.pivot + q * (leaf.centre - leaf.pivot), q * leaf.closedRotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, leaf.half * 2);
        Gizmos.matrix = old;
    }

    [Header("Tower colours")]
    public Color iceColour = new Color(.35f, .94f, 1f);
    public Color plainsColour = new Color(.15f, .35f, 1f);
    public Color swampColour = new Color(.32f, 1f, .09f);
    public Color desertColour = new Color(1f, .48f, .045f);
    [Range(0, 2)] public float idleGlow = .34f;
    [Range(0, 3)] public float offeredGlow = 1.05f;
    private readonly System.Collections.Generic.Dictionary<Material, Material> litCopies =
        new System.Collections.Generic.Dictionary<Material, Material>();

    private Color Hue(int index)
    {
        return index == 0 ? iceColour : index == 1 ? plainsColour : index == 2 ? swampColour : desertColour;
    }
    private Transform Named(string label)
    {
        Transform found = null;
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (!string.Equals(t.name, label, System.StringComparison.OrdinalIgnoreCase)) continue;
            if (found) return null;
            found = t;
        }
        return found;
    }
    private void FindNamed(bool replace)
    {
        slots = new[] { ice, plains, swamp, desert };
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            if (slot == null) continue;
            string biome = ((CrownElement)i).ToString();
            Transform tower = Named(biome + "Tower"), point = Named(biome + "Offering");
            if (tower && (replace || !slot.tower)) slot.tower = tower;
            if (point && (replace || !slot.blockPoint)) slot.blockPoint = point;
        }
        if (!arenaCentre) arenaCentre = Named("FinalArenaCentre");
        if (!bossSpawn) bossSpawn = Named("DragonSpawnPoint");
        if (!threshold) threshold = Named("GateThreshold");
        if (!leftGate) leftGate = Named("gate_left_V3_LOD0");
        if (!rightGate) rightGate = Named("gate_right_V3_LOD0");
    }

#if UNITY_EDITOR
    [ContextMenu("Match Towers and Check Setup")]
    private void Match()
    {
        if (Application.isPlaying) return;
        UnityEditor.Undo.RecordObject(this, "Match kingdom markers");
        FindNamed(true);
        if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(this))
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
        UnityEditor.EditorUtility.SetDirty(this);
        if (CheckSetup()) Debug.Log("[Kingdom] All four offerings, gate, arena and boss references passed.", this);
    }
#endif

    private bool CheckSetup()
    {
        var issues = new System.Collections.Generic.List<string>();
        for (int i = 0; i < 4; i++)
        {
            var slot = slots[i];
            string name = ((CrownElement)i).ToString();
            if (slot == null) { issues.Add(name + " slot is missing."); continue; }
            if (!slot.tower) issues.Add(name + " > Tower needs " + name + "Tower.");
            if (!slot.blockPoint) issues.Add(name + " > Block Point needs " + name + "Offering.");
            if (slot.tower && slot.tower == slot.blockPoint) issues.Add(name + " needs a separate offering point.");
            for (int j = 0; j < i; j++)
            {
                if (slots[j] == null) continue;
                if (slot.tower && slot.tower == slots[j].tower)
                    issues.Add(name + " and " + (CrownElement)j + " share Tower " + slot.tower.name + ".");
                if (slot.blockPoint && slot.blockPoint == slots[j].blockPoint)
                    issues.Add(name + " and " + (CrownElement)j + " share Block Point " + slot.blockPoint.name + ".");
            }
        }
        if (!threshold) issues.Add("Assign GateThreshold.");
        if (!leftGate) issues.Add("Assign gate_left_V3_LOD0.");
        if (!rightGate) issues.Add("Assign gate_right_V3_LOD0.");
        if (threshold && leftGate && rightGate && !Measure(out left, out right))
            issues.Add("Check for two separate mesh leaves and a stationary threshold pointing through the gate.");
        if (!arenaCentre) issues.Add("Assign FinalArenaCentre.");
        if (useSpawnMarker && !bossSpawn) issues.Add("Assign DragonSpawnPoint.");
        if (!bossPrefab) issues.Add("Assign NightmareDragon from Project to Boss Prefab. Its root needs CrownBoss.");
        else if (!bossPrefab.GetComponent<EnemyHealth>()) issues.Add("Add EnemyHealth to the root of " + bossPrefab.name + ".");
        if (arenaRadius < 5) issues.Add("Arena Radius must be at least 5.");
        if (useSpawnMarker && bossSpawn && arenaCentre)
        {
            float distance = Vector3.Distance(bossSpawn.position, arenaCentre.position);
            if (distance > arenaRadius - 1)
                issues.Add($"Boss Spawn is {distance:F1} units from Arena Centre. Set Arena Radius to at least {Mathf.Ceil(distance + 1)} or move the spawn closer.");
        }
        if (!ElementStorm.Effect) issues.Add("Missing Resources/KingdomWind.shader. Put one copy directly under a Resources folder.");
        else if (!ElementStorm.Effect.isSupported) issues.Add("KingdomWind.shader is unsupported. Check shader compilation errors.");
        foreach (string issue in issues) Debug.LogError("[Kingdom] " + issue, this);
        return issues.Count == 0;
    }

    private void Illuminate(int index, bool charged)
    {
        Transform tower = slots[index].tower;
        if (!tower || tower == transform) return;
        Color hue = Hue(index);
        var props = new MaterialPropertyBlock();
        foreach (var r in tower.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            var materials = r.sharedMaterials;
            bool window = r.name.ToLowerInvariant().Contains("window");
            if (!charged)
            {
                for (int k = 0; k < materials.Length; k++)
                {
                    Material original = materials[k];
                    if (!original || !original.HasProperty("_EmissionColor")) continue;
                    if (!litCopies.TryGetValue(original, out Material copy))
                    {
                        copy = new Material(original);
                        copy.EnableKeyword("_EMISSION");
                        litCopies.Add(original, copy);
                    }
                    materials[k] = copy;
                }
                r.sharedMaterials = materials;
            }
            r.GetPropertyBlock(props);
            Color tint = charged ? Color.Lerp(hue, Color.white, .28f) : hue;
            props.SetColor(Tint, tint);
            props.SetColor(Base, tint);
            Color emission = hue * (charged ? offeredGlow : idleGlow) * (window ? 2.3f : 1f);
            props.SetColor("_EmissionColor", emission);
            r.SetPropertyBlock(props);
        }
    }

    [Header("Tower collision")]
    public bool solidTowerCores = true;
    [Range(.3f, 1f)] public float towerWidth = 1f;

    private void AddCore(Tower slot)
    {
        if (!solidTowerCores || !slot.tower || slot.tower == transform) return;
        Transform tower = slot.tower;
        const string label = "Kingdom solid core";
        if (tower.Find(label)) return;
        // Project the actual mesh bounds into an upright frame, even for a rotated FBX.
        Vector3 axis = Vector3.ProjectOnPlane(tower.forward, Vector3.up);
        if (axis.sqrMagnitude < .01f) axis = Vector3.ProjectOnPlane(tower.up, Vector3.up);
        Quaternion orientation = Quaternion.LookRotation(axis.normalized, Vector3.up);
        Quaternion inv = Quaternion.Inverse(orientation);
        Bounds bounds = default;
        bool found = false;
        foreach (var mf in tower.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!mf.sharedMesh) continue;
            if (slot.blockPoint && mf.transform.IsChildOf(slot.blockPoint)) continue;
            if (mf.name.ToLowerInvariant().Contains("window")) continue;
            Bounds b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 q = inv * (mf.transform.TransformPoint(corner) - tower.position);
                if (!found) { bounds = new Bounds(q, Vector3.zero); found = true; }
                else bounds.Encapsulate(q);
            }
        }
        if (!found || bounds.size.x <= .01f || bounds.size.z <= .01f)
        {
            Debug.LogWarning("[Kingdom] No tower body mesh found on " + tower.name + ". Select its full root.", tower);
            return;
        }
        var go = new GameObject(label);
        go.layer = 0;
        float floor = slot.blockPoint ? slot.blockPoint.position.y : tower.position.y + bounds.min.y;
        float bottom = Mathf.Min(tower.position.y + bounds.min.y, floor) - 1f;
        float top = Mathf.Max(tower.position.y + bounds.max.y, floor + 5f);
        Vector3 mid = tower.position + orientation * bounds.center;
        mid.y = (bottom + top) * .5f;
        go.transform.SetPositionAndRotation(mid, orientation);
        go.transform.SetParent(transform, true);
        var box = go.AddComponent<BoxCollider>();
        box.size = new Vector3(bounds.size.x * towerWidth, top - bottom, bounds.size.z * towerWidth);
        cores.Add(box);
        go.name = tower.name + " solid core";
        box.isTrigger = false;
    }

#if UNITY_EDITOR
    [ContextMenu("Link Dragon and Fit Arena")]
    private void LinkDragon()
    {
        if (Application.isPlaying) return;
        UnityEditor.Undo.RecordObject(this, "Link kingdom dragon and fit radius");
        FindNamed(false);
        if (!bossPrefab)
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/KingdomDragon/NightmareDragon.prefab");
            if (asset)
            {
                bossPrefab = asset.GetComponent<CrownBoss>();
                if (!bossPrefab)
                    Debug.LogWarning("[Kingdom] Open NightmareDragon.prefab, add Crown Boss to the top-level NightmareDragon object, save and run Link Dragon and Fit Arena again.", asset);
            }
        }
        if (arenaCentre && threshold)
        {
            Vector3 c = arenaCentre.position;
            Vector3 w = threshold.right * openingWidth * .5f;
            float required = Mathf.Max(useSpawnMarker && bossSpawn ? Vector3.Distance(c, bossSpawn.position) : 0f,
                Vector3.Distance(c, threshold.position + w), Vector3.Distance(c, threshold.position - w));
            arenaRadius = Mathf.Max(arenaRadius, Mathf.Ceil(required + 5f));
            Debug.Log($"[Kingdom] Arena Radius set to {arenaRadius:F0}. Check the cyan outline against the courtyard.", this);
        }
        if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(this))
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.SceneView.RepaintAll();
        if (CheckSetup()) Debug.Log("[Kingdom] Setup passed.", this);
    }
#endif

    private void Start()
    {
        FindNamed(false);
        for (int i = 0; i < 4; i++)
        {
            if (slots[i] == null) continue;
            AddCore(slots[i]);
            Illuminate(i, false);
        }
        if (arenaCentre && threshold)
        {
            Vector3 c = arenaCentre.position, w = threshold.right * openingWidth * .5f;
            float radiusNeeded = Mathf.Max(useSpawnMarker && bossSpawn ? Vector3.Distance(c, bossSpawn.position) : 0f,
                Vector3.Distance(c, threshold.position + w), Vector3.Distance(c, threshold.position - w));
            arenaRadius = Mathf.Max(arenaRadius, Mathf.Ceil(radiusNeeded + 5f));
        }
        Physics.SyncTransforms();
        if (!CheckSetup()) { enabled = false; return; }
        PrepareEntry();
        EnsureSolid(leftGate);
        EnsureSolid(rightGate);
        stone = new Material(ElementStorm.Effect);
        stone.SetFloat("_Write", 1); stone.renderQueue = 2000;
        stone.SetFloat("_Mode", 7);
        for (int i = 0; i < 4; i++)
        {
            Tower t = slots[i];
            Color c = Hue(i);
            t.block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            t.block.name = ((CrownElement)i) + " offering";
            t.block.transform.position = t.blockPoint.position + Vector3.up * .65f;
            t.block.transform.localScale = new Vector3(1.6f, 1.3f, 1.6f);
            t.block.transform.SetParent(transform, true);
            t.block.GetComponent<Renderer>().sharedMaterial = stone;
            Paint(t.block.transform, c * .87f);
        }
    }
    private void Paint(Transform root, Color c)
    {
        c.a = 1;
        var props = new MaterialPropertyBlock();
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.GetPropertyBlock(props);
            props.SetColor(Tint, c);
            props.SetColor(Base, c);
            r.SetPropertyBlock(props);
        }
    }
    // Backstop for controllers moved directly by scripts or at high sprint speeds.
    private void LateUpdate()
    {
        if (!body || !body.enabled || !body.gameObject.activeInHierarchy || Time.timeScale <= 0)
        { haveLast = false; return; }
        Vector3 now = body.bounds.center;
        Vector3 travel = now - lastBody;
        float length = travel.magnitude;
        if (haveLast && length > .001f && length < 40f)
        {
            var ray = new Ray(lastBody, travel / length);
            foreach (var core in cores)
            {
                if (!core || !core.enabled || !core.gameObject.activeInHierarchy) continue;
                if (!core.Raycast(ray, out RaycastHit hit, length)) continue;
                Vector3 safe = lastBody + ray.direction * Mathf.Max(0, hit.distance - body.bounds.extents.x - .06f);
                body.enabled = false;
                body.transform.position += safe - now;
                body.enabled = true;
                now = safe;
                break;
            }
        }
        lastBody = now;
        haveLast = true;
    }
    private int prompt = -1;
    private GUIStyle promptStyle;
    private float missingUntil;
    private PlayerMovement movement;
    private CharacterController body;
    private readonly System.Collections.Generic.List<BoxCollider> cores = new System.Collections.Generic.List<BoxCollider>();
    private Vector3 lastBody;
    private bool haveLast;

    private void OnGUI()
    {
        if (prompt < 0 || Time.timeScale <= 0 || !player || !isActiveAndEnabled) return;
        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label);
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.fontStyle = FontStyle.Bold;
        }
        promptStyle.fontSize = Mathf.Clamp(Screen.height / 45, 14, 26);
        promptStyle.normal.textColor = Color.Lerp(Hue(prompt), Color.white, .55f);
        string label = Time.time < missingUntil ? "Special Item required" : "[ F ]   Insert Special Item";
        float w = Mathf.Min(Screen.width - 12f, promptStyle.fontSize * 17f);
        Rect rect = new Rect((Screen.width - w) * .5f, Screen.height * .75f, w, promptStyle.fontSize * 2.3f);
        Color old = GUI.color;
        GUI.color = new Color(.035f, .045f, .06f, .87f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(rect, label, promptStyle);
        GUI.color = old;
    }
    private void Offer()
    {
        int best = -1;
        if (!movement || movement.isActiveAndEnabled)
        {
            float nearest = reach;
            Vector3 point = body && body.enabled ? body.bounds.center : player.position;
            for (int i = 0; i < 4; i++)
            {
                Tower candidate = slots[i];
                if (candidate.filled || !candidate.block) continue;
                float d = Vector3.Distance(candidate.block.transform.position, point);
                if (d <= nearest) { best = i; nearest = d; }
            }
        }
        if (best != prompt) missingUntil = 0;
        prompt = best;
        if (best < 0 || Keyboard.current == null || !Keyboard.current.fKey.wasPressedThisFrame ||
           Keyboard.current.eKey.wasPressedThisFrame) return;
        if (!pack)
        {
            var link = player.GetComponentInParent<KingdomBackpack>();
            if (link) pack = link.backpack;
            else
            {
                var bags = player.GetComponentsInChildren<GridInventory>(true);
                if (bags.Length == 1) pack = bags[0];
            }
        }
        if (!pack) { Debug.LogWarning("Assign KingdomBackpack on Player.", this); return; }
        Tower t = slots[best];
        if (!pack.RemoveOne(t.item)) { missingUntil = Time.time + 1.2f; return; }
        PlaceStone(best);
    }
    private void PlaceStone(int best)
    {
        Tower t = slots[best];
        if (t.filled) return;
        prompt = -1;
        t.filled = true;
        filled++;
        Color c = Hue(best);
        Illuminate(best, true);
        Paint(t.block.transform, c);
        Vector3 p = t.blockPoint.position + Vector3.up * 1.99f;
        if (t.displayPrefab)
            Instantiate(t.displayPrefab, p, Quaternion.identity, transform);
        else
        {
            var gem = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gem.name = "Socketed " + t.item;
            gem.GetComponent<Collider>().enabled = false;
            gem.transform.SetPositionAndRotation(p, Quaternion.Euler(35, 45, 0));
            gem.transform.localScale = Vector3.one * .77f;
            gem.transform.SetParent(transform, true);
            gem.GetComponent<Renderer>().sharedMaterial = stone;
            Paint(gem.transform, c * 1.6f);
        }
    }
    private void Update()
    {
        if (Time.timeScale <= 0) return;
        if (!player)
        {
            var p = GameObject.FindWithTag("Player");
            if (!p) return;
            player = p.transform; tracking = false; pack = null; haveLast = false;
            movement = player.GetComponentInChildren<PlayerMovement>(true);
            body = player.GetComponentInParent<CharacterController>();
            if (!body) body = player.GetComponentInChildren<CharacterController>(true);
        }
#if UNITY_EDITOR
        if (Keyboard.current != null)
        {
            if (Keyboard.current.f7Key.wasPressedThisFrame) ToggleSword();
            if (Keyboard.current.f8Key.wasPressedThisFrame && filled < 4) FillForTest();
        }
#endif
        if (filled < 4)
        {
            Offer();
            last = GatePosition();
            tracking = true;
            return;
        }
        if (!active && crossed && !won) { crossed = false; tracking = false; }
        bool open = won || !crossed;
        float old = amount;
        amount = Mathf.MoveTowards(amount, open ? 1f : 0f, Time.deltaTime / Mathf.Max(.1f, open ? openSeconds : closeSeconds));
        if (old != amount)
        {
            float angle = openAngle * Mathf.SmoothStep(0, 1, amount);
            left.Move(angle); right.Move(angle);
        }
        if (won || crossed) return;
        Vector3 now = GatePosition();
        if (now.z < -.25f) { ReleasePreparation(); passedDoor = false; entered = false; }
        if (tracking && last.z <= 0 && now.z > 0 && InPassage(last, now, 0))
            passedDoor = true;
        bool crossedMarker = tracking && last.z <= triggerDepth && now.z > triggerDepth &&
                           InPassage(last, now, triggerDepth);
        if (!entered && (passedDoor || crossedMarker) && now.z >= triggerDepth && amount > .01f)
        {
            Preparing = this;
            entered = true;
            nextAttempt = Time.time + .45f;
            warnAfter = Time.time + 2;
            Debug.Log("[Kingdom] Entry detected. Looking for a walkable dragon spawn.", this);
        }
        if (entered && amount >= .99f && now.z >= triggerDepth && Time.time >= nextAttempt)
        {
            nextAttempt = Time.time + .45f;
            if (Begin()) { ReleasePreparation(); entered = false; passedDoor = false; }
            else if (Time.time >= warnAfter)
            {
                Debug.LogWarning("[Kingdom] " + reason + " Gate stays open. Retrying while you are inside.", this);
                warnAfter = Time.time + 6;
            }
        }
        tracking = true;
        last = now;
    }

    private Vector3 gateOrigin, inward, across;
    private bool passedDoor;
    private float halfWidth, triggerDepth, nextAttempt, warnAfter;
    private string reason;
    private void PrepareEntry()
    {
        gateOrigin = (left.pivot + right.pivot) * .5f;
        gateOrigin.y = arenaCentre.position.y;
        across = Vector3.ProjectOnPlane(right.pivot - left.pivot, Vector3.up).normalized;
        inward = Vector3.Cross(across, Vector3.up);
        if (Vector3.Dot(inward, arenaCentre.position - gateOrigin) < 0) inward = -inward;
        float span = Vector3.ProjectOnPlane(right.pivot - left.pivot, Vector3.up).magnitude;
        halfWidth = Mathf.Max(openingWidth, span) * .5f + .75f;
        float depth = Vector3.Dot(threshold.position - gateOrigin, inward);
        float sweep = 2 * Mathf.Max(Vector3.Distance(left.centre, left.pivot), Vector3.Distance(right.centre, right.pivot));
        float margin = Mathf.Max(1.5f, sweep + 1f);
        triggerDepth = Mathf.Clamp(depth, margin, margin + 3f);
        Vector3 line = gateOrigin + inward * triggerDepth;
        arenaRadius = Mathf.Max(arenaRadius, 5 + Mathf.Max(Vector3.Distance(line + across * halfWidth, arenaCentre.position),
            Vector3.Distance(line - across * halfWidth, arenaCentre.position)));
        Debug.Log($"[Kingdom] Entry ready. Walk {triggerDepth:F1} units past the doors towards the arena centre.", this);
    }
    private Vector3 GatePosition()
    {
        Vector3 p = body && body.enabled ? body.bounds.center : player.position;
        Vector3 d = p - gateOrigin;
        return new Vector3(Vector3.Dot(d, across), d.y, Vector3.Dot(d, inward));
    }
    private bool InPassage(Vector3 a, Vector3 b, float plane)
    {
        Vector3 p = Vector3.Lerp(a, b, Mathf.InverseLerp(a.z, b.z, plane));
        return Mathf.Abs(p.x) <= halfWidth && p.y >= -3 && p.y <= passageHeight + 3;
    }
    private bool FindSpawn(NavMeshAgent agent, out Vector3 pos)
    {
        Vector3 centre = arenaCentre.position;
        Vector3 toGate = Vector3.ProjectOnPlane(gateOrigin - centre, Vector3.up).normalized;
        pos = useSpawnMarker && bossSpawn ? bossSpawn.position : centre + toGate * centreInset;
        float minimum = Mathf.Clamp(minimumSpawnDistance, 12f, 40f);
        if (!agent)
        {
            if (Vector3.ProjectOnPlane(pos - player.position, Vector3.up).magnitude >= minimum) return true;
            reason = "Move away from the spawn position.";
            return false;
        }
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        Vector3 feet = player.position;
        if (body && body.enabled) feet = body.bounds.center - Vector3.up * body.bounds.extents.y;
        if (!NavMesh.SamplePosition(feet, out NavMeshHit dest, 6, filter))
        {
            reason = "No player NavMesh. Check ProceduralNavMeshManager and the dragon's agent type.";
            return false;
        }
        var path = new NavMeshPath();
        // Probe only along the centre line. Manual markers stay fixed.
        int steps = useSpawnMarker ? 0 : 12;
        for (int i = 0; i <= steps; i++)
        {
            Vector3 probe = pos + toGate * (2f * i);
            if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, 5f, filter)) continue;
            Vector3 point = hit.position;
            if (Vector3.ProjectOnPlane(point - probe, Vector3.up).sqrMagnitude > .25f ||
               Vector3.Dot(point - gateOrigin, inward) < triggerDepth + 2f ||
               Vector3.Distance(point, centre) > arenaRadius - 1 ||
               Vector3.ProjectOnPlane(point - feet, Vector3.up).magnitude < minimum) continue;
            float r = Mathf.Max(.65f, agent.radius);
            if (Physics.CheckCapsule(point + Vector3.up * (r + .32f),
                point + Vector3.up * Mathf.Max(r + .32f, agent.height - r), r,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            if (!NavMesh.CalculatePath(point, dest.position, filter, path) ||
               path.status != NavMeshPathStatus.PathComplete) continue;
            pos = point;
            return true;
        }
        reason = useSpawnMarker ? "Check DragonSpawnPoint is on clear walkable ground inside the arena." :
            "No reachable spawn on the castle centre line. Check FinalArenaCentre height, Centre Inset and Minimum Spawn Distance.";
        return false;
    }
    private bool Begin()
    {
        var agent = bossPrefab.GetComponent<NavMeshAgent>();
        if (!FindSpawn(agent, out Vector3 pos)) return false;
        Vector3 aim = Vector3.ProjectOnPlane(player.position - pos, Vector3.up);
        var candidate = Instantiate(bossPrefab, pos, aim.sqrMagnitude > .01f ? Quaternion.LookRotation(aim) : Quaternion.LookRotation(-inward));
        candidate.enabled = true;
        candidate.gameObject.SetActive(true);
        var spawned = candidate.GetComponent<NavMeshAgent>();
        if (spawned)
        {
            spawned.enabled = true;
            if (!spawned.isOnNavMesh)
            {
                candidate.gameObject.SetActive(false);
                Destroy(candidate.gameObject);
                reason = "Dragon agent could not bind to the NavMesh.";
                return false;
            }
        }
        active = candidate;
        SetBattleTowerVisibility(false);
        active.Begin(this, player, arenaCentre.position, arenaRadius);
        var dragon = active.GetComponent<NightmareCombat>();
        if (dragon)
        {
            dragon.target = player;
            dragon.detectionRange = Mathf.Max(dragon.detectionRange, arenaRadius * 2f + 10f);
            dragon.enabled = true;
        }
        crossed = true;
        Debug.Log("[Kingdom] Dragon spawned. Closing both doors.", active);
        return true;
    }
    public void Victory()
    {
        won = true;

        SetBattleTowerVisibility(true);
    }
    public void Retry()
    {
        SetBattleTowerVisibility(true);
        ReleasePreparation();
        if (won) return;
        if (active) Destroy(active.gameObject);
        active = null; crossed = entered = passedDoor = tracking = false;
    }
    private void OnDisable()
    {
        SetBattleTowerVisibility(true);
        ReleasePreparation();
        RestoreSword();
        haveLast = false; prompt = -1; tracking = entered = passedDoor = false; if (crossed && !won) Retry();
    }
    private void OnDestroy()
    {
        if (stone) Destroy(stone);
        foreach (var copy in litCopies.Values) if (copy) Destroy(copy);
    }
    private void OnDrawGizmosSelected()
    {
        if (Application.isPlaying)
        {
            if (left != null && right != null) { DrawLeaf(left); DrawLeaf(right); }
        }
        else if (Measure(out Leaf l, out Leaf r)) { DrawLeaf(l); DrawLeaf(r); }
        if (arenaCentre)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(arenaCentre.position, arenaRadius);
        }
        if (arenaCentre && (threshold || (leftGate && rightGate)))
        {
            Vector3 gateMid = threshold ? threshold.position : (leftGate.position + rightGate.position) * .5f;
            if (leftGate && rightGate && Measure(out Leaf gl, out Leaf gr)) gateMid = (gl.pivot + gr.pivot) * .5f;
            Vector3 axis = Vector3.ProjectOnPlane(gateMid - arenaCentre.position, Vector3.up).normalized;
            Vector3 start = useSpawnMarker && bossSpawn ? bossSpawn.position : arenaCentre.position + axis * centreInset;
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(start, 1.5f);
            if (!useSpawnMarker) Gizmos.DrawLine(start, start + axis * 24f);
        }
        if (!threshold) return;
        if (Application.isPlaying && triggerDepth > 0)
        {
            var cache = Gizmos.matrix;
            Gizmos.color = Color.green;
            Gizmos.matrix = Matrix4x4.TRS(gateOrigin + inward * triggerDepth, Quaternion.LookRotation(inward), Vector3.one);
            Gizmos.DrawWireCube(Vector3.up * passageHeight * .5f, new Vector3(halfWidth * 2, passageHeight, .2f));
            Gizmos.DrawRay(Vector3.zero, Vector3.forward * 5);
            Gizmos.matrix = cache;
            return;
        }
        Gizmos.color = Color.green;
        Gizmos.DrawRay(threshold.position, threshold.forward * 5);
        var previousMatrix = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.TRS(threshold.position, threshold.rotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.up * passageHeight * .5f, new Vector3(openingWidth, passageHeight, .15f));
        Gizmos.matrix = previousMatrix;
    }

    private void SetBattleTowerVisibility(bool visible)
    {
        if (!visible)
        {
            if (slots == null)
                return;

            foreach (Tower slot in slots)
            {
                if (slot == null || !slot.tower)
                    continue;

                foreach (Renderer renderer in
                    slot.tower.GetComponentsInChildren<Renderer>(true))
                {
                    if (!towerVisibility.ContainsKey(renderer))
                    {
                        towerVisibility.Add(
                            renderer,
                            renderer.forceRenderingOff
                        );
                    }

                    renderer.forceRenderingOff = true;
                }
            }
        }
        else
        {
            foreach (var entry in towerVisibility)
            {
                if (entry.Key)
                    entry.Key.forceRenderingOff = entry.Value;
            }

            towerVisibility.Clear();
        }
    }
}
