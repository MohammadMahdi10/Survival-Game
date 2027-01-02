using Stranded.Character;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class HeldItemView : MonoBehaviour
{

    [Serializable]
    public class ItemModel
    {
        public ItemType item;
        public GameObject prefab;

        [Tooltip("Length of the model's longest side in the hand, in metres.")]
        public float size = 0.6f;
        public Vector3 positionOffset;
        public Vector3 rotation;
    }

    [SerializeField] private EquipmentManager equipment;
    [SerializeField] private List<ItemModel> models = new();

    [Header("Held building pieces")]
    [SerializeField] private Hotbar hotbar;
    [SerializeField] private Vector2 viewPosition = new Vector2(.90f, .15f);
    [SerializeField, Min(.2f)] private float blockDistance = .68f;
    [SerializeField, Range(.1f, .42f)] private float viewSize = .32f;
    [SerializeField, Range(.2f, .5f)] private float tallPieceSize = .335f;
    [SerializeField] private Vector3 viewAngles = new Vector3(29f, 36f, 0f);
    [SerializeField] private Vector3 tallPieceAngles = new Vector3(15f, 25f, -6f);

    [Header("Player shadow")]
    [SerializeField] private bool castBlockShadows = true;
    [SerializeField] private Transform rightHandBone;
    [SerializeField] private Vector3 shadowGripOffset = Vector3.zero;
    [SerializeField, Min(.05f)] private float shadowSize = .29f;
    [SerializeField, Min(.05f)] private float doorShadowSize = .48f;
    private Transform shadowModel;
    private Transform detectedHand;
    private float nextHandSearch;
    private bool shadowWarning;
    private ItemType? selectedBlock;
    private bool showingBlock;
    private Material solidShadow;
    private readonly HashSet<ItemType> missingVisuals = new();
    private float nextHotbarSearch;

    [Header("Empty hand (shown when nothing is equipped)")]
    [Tooltip("Where the shoulder sits in front of the camera, in metres (x right, y up, z forward).")]
    [SerializeField] private Vector3 armOffset = new Vector3(0.5f, -0.45f, 0.45f);
    [Tooltip("Which way the arm points, as camera-space angles (negative X raises the fist).")]
    [SerializeField] private Vector3 armAngles = new Vector3(-40f, 0f, -10f);
    [SerializeField] private float armLength = 0.42f;
    [SerializeField] private CharacterAppearanceController playerAppearance;
    [SerializeField] private CharacterArmData armData;
    [SerializeField] private float wristRoll;
    [SerializeField, Range(.5f, 2f)] private float armWidth = 1f;

    [SerializeField, Range(0f, 1.8f)] private float forearmExtension = .95f;

    private readonly Dictionary<Mesh, Mesh> extended = new();
    private float appliedExtension = -1f;

    private void ReleaseMeshes()
    {
        foreach (var mesh in extended.Values)
            if (mesh) Destroy(mesh);
        extended.Clear();
    }

    private void OnDestroy()
    {
        ReleaseMeshes();
        if (solidShadow) Destroy(solidShadow);
    }

    private float Extend(float z)
    {
        float weight = Mathf.Clamp01((.48f - z) / .48f);
        return z - weight * forearmExtension;
    }

    private Mesh ViewMesh(Mesh source)
    {
        if (forearmExtension <= 0f || !source.isReadable) return source;
        if (extended.TryGetValue(source, out var cached) && cached) return cached;
        var mesh = Instantiate(source);
        mesh.name = source.name + " View";
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        var tangents = mesh.tangents;
        float stretch = 1f + forearmExtension / .48f;
        for (int i = 0; i < vertices.Length; i++)
        {
            float z = vertices[i].z;
            vertices[i].z = Extend(z);
            if (z <= 0f || z >= .48f) continue;
            if (i < normals.Length)
            {
                var n = normals[i];
                normals[i] = new Vector3(n.x, n.y, n.z / stretch).normalized;
            }
            if (i < tangents.Length)
            {
                var t = tangents[i];
                var axis = new Vector3(t.x, t.y, t.z * stretch).normalized;
                tangents[i] = new Vector4(axis.x, axis.y, axis.z, t.w);
            }
        }
        mesh.vertices = vertices;
        if (normals.Length == vertices.Length) mesh.normals = normals;
        if (tangents.Length == vertices.Length) mesh.tangents = tangents;
        var bounds = source.bounds;
        var low = bounds.min;
        var high = bounds.max;
        low.z = Extend(low.z);
        high.z = Extend(high.z);
        bounds.SetMinMax(low, high);
        mesh.bounds = bounds;
        extended[source] = mesh;
        return mesh;
    }

    private sealed class Link
    {
        public Renderer source;
        public MeshRenderer copy;
    }

    private readonly List<Link> links = new();
    private readonly List<Material> liveMaterials = new();
    private readonly List<Material> previousMaterials = new();
    private MaterialPropertyBlock tint;
    private float retryAt;
    private bool warned;
    private Transform armModel;

    private static readonly Vector3 AnticipationPos = new Vector3(0.03f, 0.05f, -0.06f);
    private static readonly Vector3 AnticipationRot = new Vector3(-32f, 12f, 18f);
    private static readonly Vector3 SlashPos = new Vector3(-0.06f, -0.09f, 0.14f);
    private static readonly Vector3 SlashRot = new Vector3(50f, -28f, -22f);

    private static readonly Vector3 JabWindUpPos = new Vector3(0.03f, 0.03f, -0.10f);
    private static readonly Vector3 JabWindUpRot = new Vector3(-12f, 6f, 10f);
    private static readonly Vector3 JabPos = new Vector3(-0.04f, -0.02f, 0.20f);
    private static readonly Vector3 JabRot = new Vector3(18f, -14f, -8f);

    private const float AnticipationTime = 0.09f;
    private const float SlashTime = 0.10f;
    private const float RecoverTime = 0.28f;

    private GameObject current;
    private Transform handRoot;
    private bool handInCamera;
    private Transform pivot;
    private Camera cam;

    [Header("Placement motion")]
    [SerializeField, Range(.12f, .55f)] private float placementDuration = .24f;
    [SerializeField, Range(0f, 2f)] private float placementStrength = 1f;
    private float placeTime = -1f;
    private float swingTime = -1f;
    private Spring equipRise = new Spring(0f);
    private Spring swayYaw = new Spring(0f);
    private Spring swayPitch = new Spring(0f);
    private float walkBlend;
    private float bobPhase;
    private Vector3 lastCamPosition;
    private bool hasLastCamPosition;

    private void OnEnable()
    {
        equipment.Changed += Refresh;
        SwingEvents.Swung += StartSwing;
        GridBuilder.PiecePlaced += StartPlacement;
        Refresh();
    }

    private void OnDisable()
    {
        if (equipment) equipment.Changed -= Refresh;
        ClearModel();
        SwingEvents.Swung -= StartSwing;
        GridBuilder.PiecePlaced -= StartPlacement;
    }

    private void StartPlacement(Hotbar source)
    {
        if (!source || source != hotbar) return;
        if (SelectedBuildingPiece() != selectedBlock) Refresh();
        if (!showingBlock && !handRoot) return;
        swingTime = -1f;
        placeTime = 0f;
        equipRise = new Spring(0f);
    }

    private void AddPlacement(float dt, ref Vector3 position, ref Vector3 angles)
    {
        if (placeTime < 0f) return;
        placeTime += dt;
        float t = placeTime / Mathf.Max(.1f, placementDuration);
        if (t >= 1f)
        {
            placeTime = -1f;
            return;
        }
        float phase = t < .36f ? t / .36f : (1f - t) / .64f;
        float push = Mathf.SmoothStep(0f, 1f, phase) * placementStrength;
        if (showingBlock)
        {
            position += new Vector3(-position.x * .25f, -position.y * .16f, position.z * .15f) * push;
            angles += new Vector3(12f, -14f, -8f) * push;
        }
        else
        {
            position += new Vector3(-.095f, .055f, .145f) * push;
            angles += new Vector3(13f, -11f, -6f) * push;
        }
    }

    private void StartSwing()
    {
        if (current == null && handRoot == null) return;
        placeTime = -1f;
        swingTime = 0f;
    }

    private void ClearModel()
    {
        if (shadowModel)
        {
            shadowModel.gameObject.SetActive(false);
            Destroy(shadowModel.gameObject);
            shadowModel = null;
        }
        placeTime = -1f;
        showingBlock = false;
        selectedBlock = null;
        links.Clear();
        armModel = null;
        if (pivot != null)
        {
            pivot.gameObject.SetActive(false);
            Destroy(pivot.gameObject);
        }
        pivot = null;
        current = null;
        handRoot = null;
        handInCamera = false;
        swingTime = -1f;

    }

    private ItemType? SelectedBuildingPiece()
    {
        if (!hotbar && Time.unscaledTime >= nextHotbarSearch)
        {
            nextHotbarSearch = Time.unscaledTime + .5f;
            hotbar = GetComponentInParent<Hotbar>();
            if (!hotbar) hotbar = FindFirstObjectByType<Hotbar>();
        }
        if (!hotbar || !hotbar.Inventory) return null;
        var stack = hotbar.SelectedStack;
        if (stack.IsEmpty || !ItemInfo.IsBuildingPiece(stack.type)) return null;
        return stack.type;
    }

    private void Refresh()
    {
        var identity = SelectedBuildingPiece();
        if (showingBlock && identity == selectedBlock && current) return;
        ClearModel();
        selectedBlock = identity;
        if (identity.HasValue)
        {
            if (!BuildBlock(identity.Value)) BuildHand();
            return;
        }
        if (!equipment.HasEquipped)
        {
            BuildHand();
            return;
        }

        ItemModel model = FindModel(equipment.Equipped);
        if (model == null && ItemInfo.IsBuildingPiece(equipment.Equipped))
        {
            BuildHand();
            return;
        }

        if (model == null)
        {

            Debug.LogWarning("No held model assigned for " + equipment.Equipped);
            return;
        }

        CreatePivot();

        current = Instantiate(model.prefab, pivot, false);
        current.transform.localPosition = model.positionOffset;
        current.transform.localRotation = Quaternion.Euler(model.rotation);
        FitToSize(current, model.size);

        foreach (var c in current.GetComponentsInChildren<Collider>())
            Destroy(c);

        equipRise = new Spring(1f);
    }

    private void CreatePivot()
    {
        var pivotGo = new GameObject("SwingPivot");
        pivot = pivotGo.transform;
        pivot.SetParent(transform, false);
    }

    private bool BuildBlock(ItemType item)
    {
        var visual = WorldPickup.Model(item);
        if (!visual || !visual.GetComponentInChildren<MeshRenderer>())
        {
            if (missingVisuals.Add(item))
                Debug.LogWarning("Missing 3D pickup for " + item + ". Run Tools > Inventory > Bake Prefab Icons.", this);
            return false;
        }
        if (!cam) cam = GetComponentInParent<Camera>();
        if (!cam) cam = Camera.main;
        if (!cam) return false;
        CreatePivot();
        pivot.SetParent(cam.transform, false);
        handInCamera = true;
        showingBlock = true;
        current = Instantiate(visual, pivot, false);
        current.name = "Held " + item;
        current.transform.localPosition = Vector3.zero;
        foreach (var collider in current.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (var renderer in current.GetComponentsInChildren<MeshRenderer>(true))
        {
            renderer.receiveShadows = false;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        nextHandSearch = 0f;
        equipRise = new Spring(1f);
        pivot.localPosition = BlockPosition();
        return true;
    }

    private Transform FindRightHand()
    {
        if (rightHandBone) return rightHandBone;
        if (detectedHand) return detectedHand;
        if (Time.unscaledTime < nextHandSearch) return null;
        nextHandSearch = Time.unscaledTime + 1f;
        FindAppearance();
        if (!playerAppearance) return null;
        var root = playerAppearance.transform;
        var animator = root.GetComponentInChildren<Animator>(true);
        if (animator && animator.avatar && animator.avatar.isValid && animator.avatar.isHuman)
            detectedHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        if (!detectedHand)
        {
            foreach (var bone in root.GetComponentsInChildren<Transform>(true))
            {
                string n = System.Text.RegularExpressions.Regex.Replace(bone.name.ToLowerInvariant(), "[^a-z0-9]", "");
                if (!System.Text.RegularExpressions.Regex.IsMatch(n, "((right|r)(hand|wrist)|(hand|wrist)(right|r))$")) continue;
                detectedHand = bone;
                break;
            }
        }
        if (!detectedHand && !shadowWarning)
        {
            Debug.LogWarning("Assign the player's actual right wrist bone to Right Hand Bone on Held Item View.", this);
            shadowWarning = true;
        }
        return detectedHand;
    }

    private void MakeShadow()
    {
        var visual = WorldPickup.Model(selectedBlock.Value);
        if (!visual) return;
        var go = Instantiate(visual, playerAppearance ? playerAppearance.transform : transform.root, false);
        shadowModel = go.transform;
        go.name = "Held item shadow";
        foreach (var collider in go.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        if (!solidShadow)
        {
            var shader = Shader.Find("Standard");
            if (shader) solidShadow = new Material(shader) { name = "Held item shadow" };
        }
        foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            renderer.receiveShadows = false;
            if (!solidShadow) continue;
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = solidShadow;
            renderer.sharedMaterials = materials;
        }
    }

    private void FollowHand()
    {
        var wrist = castBlockShadows ? FindRightHand() : null;
        if (!wrist || !wrist.gameObject.activeInHierarchy)
        {
            if (shadowModel) shadowModel.gameObject.SetActive(false);
            return;
        }
        if (!shadowModel) MakeShadow();
        if (!shadowModel) return;
        if (!shadowModel.gameObject.activeSelf) shadowModel.gameObject.SetActive(true);
        bool door = ItemInfo.Shape(selectedBlock.Value) == ItemType.WoodDoor;
        var facing = playerAppearance ? playerAppearance.transform : wrist.root;
        var rotation = Quaternion.Euler(0f, facing.eulerAngles.y, 0f);
        Vector3 grip = wrist.position;
        if (wrist.parent)
            grip += (wrist.position - wrist.parent.position).normalized * .045f;
        var tilt = door ? new Vector3(-28f, 28f, -8f) : new Vector3(-17f, 28f, -6f);
        shadowModel.SetPositionAndRotation(grip + rotation * shadowGripOffset, rotation * Quaternion.Euler(tilt));
        float size = door ? doorShadowSize : shadowSize;
        var scale = shadowModel.parent.lossyScale;
        shadowModel.localScale = new Vector3(size / Mathf.Max(.001f, Mathf.Abs(scale.x)),
            size / Mathf.Max(.001f, Mathf.Abs(scale.y)), size / Mathf.Max(.001f, Mathf.Abs(scale.z)));
    }

    private Vector3 BlockPosition()
    {
        bool door = ItemInfo.Shape(selectedBlock.Value) == ItemType.WoodDoor;
        float fraction = door ? tallPieceSize : viewSize;
        float slope = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f);
        float depth = Mathf.Max(blockDistance, cam.nearClipPlane + .18f);
        if (!cam.orthographic)
        {
            float margin = Mathf.Max(.25f, 1f - 1.65f * slope * fraction);
            depth = Mathf.Max(depth, (cam.nearClipPlane + .14f) / margin);
        }
        float screenHeight = 2f * (cam.orthographic ? cam.orthographicSize : slope * depth);
        current.transform.localScale = Vector3.one * (screenHeight * fraction);
        var centre = new Vector3((viewPosition.x - .5f) * cam.aspect * screenHeight,
            (viewPosition.y - .5f) * screenHeight, depth);
        Vector3 angles = door ? tallPieceAngles : viewAngles;
        var towardsEye = Quaternion.LookRotation(cam.orthographic ? Vector3.back : -centre, Vector3.up);
        current.transform.localRotation = towardsEye * Quaternion.AngleAxis(angles.z, Vector3.forward)
            * Quaternion.AngleAxis(angles.x, Vector3.right) * Quaternion.AngleAxis(angles.y, Vector3.up);
        return centre;
    }

    private void BuildHand()
    {
        CreatePivot();

        if (cam == null) cam = GetComponentInParent<Camera>();
        if (cam == null) cam = Camera.main;
        if (cam != null)
        {
            pivot.SetParent(cam.transform, false);
            handInCamera = true;
        }

        var rootGo = new GameObject("Hand");
        handRoot = rootGo.transform;
        handRoot.SetParent(pivot, false);

        if (!armData) armData = Resources.Load<CharacterArmData>("PlayerRightArm");
        if (tint == null) tint = new MaterialPropertyBlock();
        retryAt = 0f;
        equipRise = new Spring(1f);
    }

    private static Mesh SourceMesh(Renderer renderer)
    {
        if (renderer is SkinnedMeshRenderer skin) return skin.sharedMesh;
        var filter = renderer.GetComponent<MeshFilter>();
        return filter ? filter.sharedMesh : null;
    }

    private void FindAppearance()
    {
        if (!playerAppearance)
        {
            var movement = GetComponentInParent<PlayerMovement>();
            if (movement) playerAppearance = movement.GetComponentInChildren<CharacterAppearanceController>(true);
            if (!playerAppearance) playerAppearance = transform.root.GetComponentInChildren<CharacterAppearanceController>(true);
            if (!playerAppearance)
            {
                var candidates = FindObjectsByType<CharacterAppearanceController>(FindObjectsSortMode.None);
                if (candidates.Length == 1) playerAppearance = candidates[0];
            }
        }
    }

    private void BindArm()
    {
        retryAt = Time.unscaledTime + .5f;
        FindAppearance();
        if (!playerAppearance || !armData || armData.parts == null)
        {
            if (!warned) Debug.LogWarning("Run Tools > Character > Bake Player Right Arm and assign Player Appearance on Held Item View.", this);
            warned = true;
            return;
        }
        var sources = playerAppearance.GetComponentsInChildren<Renderer>(true);
        if (armModel)
        {
            armModel.gameObject.SetActive(false);
            Destroy(armModel.gameObject);
        }
        links.Clear();
        armModel = new GameObject("Right Forearm").transform;
        armModel.SetParent(handRoot, false);
        foreach (var part in armData.parts)
        {
            if (!part.arm || !part.source) continue;
            var child = playerAppearance.transform.Find(part.path);
            Renderer source = child ? child.GetComponent<Renderer>() : null;
            if (!source || SourceMesh(source) != part.source)
            {
                source = null;
                foreach (var option in sources)
                {
                    if (option.transform.IsChildOf(handRoot) || SourceMesh(option) != part.source) continue;
                    if (!source) source = option;
                    if (option.name == part.rendererName) { source = option; break; }
                }
            }
            if (!source) continue;
            var piece = new GameObject(part.rendererName);
            piece.transform.SetParent(armModel, false);
            piece.AddComponent<MeshFilter>().sharedMesh = ViewMesh(part.arm);
            var copy = piece.AddComponent<MeshRenderer>();
            copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            copy.receiveShadows = false;
            links.Add(new Link { source = source, copy = copy });
        }
        if (links.Count == 0 && !warned)
        {
            Debug.LogWarning("No matching arm meshes. Bake the prefab used by the active Player Appearance.", this);
            warned = true;
        }
    }

    private void LateUpdate()
    {
        if (showingBlock)
        {
            FollowHand();
            return;
        }
        if (!handRoot) return;
        if (!Mathf.Approximately(appliedExtension, forearmExtension))
        {
            appliedExtension = forearmExtension;
            ReleaseMeshes();
            if (links.Count > 0) BindArm();
            else retryAt = 0f;
        }
        if (links.Count == 0 || !playerAppearance)
        {
            if (Time.unscaledTime >= retryAt) BindArm();
            if (!armModel || !playerAppearance) return;
        }
        var appearance = playerAppearance.Current;
        float width = armWidth * (appearance == null ? 1f : Mathf.Clamp(appearance.build, .65f, 1.45f));
        armModel.localScale = new Vector3(width, width, 1f) * Mathf.Max(.05f, armLength);
        armModel.localRotation = Quaternion.Euler(0f, 0f, wristRoll);
        foreach (var link in links)
        {
            if (!link.source)
            {
                BindArm();
                return;
            }
            var src = link.source;
            var dst = link.copy;
            dst.enabled = src.enabled && src.gameObject.activeInHierarchy;
            if (!dst.enabled) continue;
            src.GetSharedMaterials(liveMaterials);
            dst.GetSharedMaterials(previousMaterials);
            bool changed = liveMaterials.Count != previousMaterials.Count;
            for (int i = 0; !changed && i < liveMaterials.Count; i++)
                changed = liveMaterials[i] != previousMaterials[i];
            if (changed) dst.sharedMaterials = liveMaterials.ToArray();
            src.GetPropertyBlock(tint);
            dst.SetPropertyBlock(tint.isEmpty ? null : tint);
            for (int i = 0; i < liveMaterials.Count; i++)
            {
                src.GetPropertyBlock(tint, i);
                dst.SetPropertyBlock(tint.isEmpty ? null : tint, i);
            }
        }
    }

    private void Update()
    {
        if (SelectedBuildingPiece() != selectedBlock) Refresh();
        if (pivot == null) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (cam == null) cam = GetComponentInParent<Camera>();
        if (cam == null) cam = Camera.main;

        if (showingBlock && (!cam || !current)) return;
        Vector3 pos = showingBlock ? BlockPosition() : handRoot != null ? armOffset : Vector3.zero;
        Vector3 euler = Vector3.zero;

        AddEquip(dt, ref pos, ref euler);
        AddSwing(dt, ref pos, ref euler);
        AddPlacement(dt, ref pos, ref euler);
        AddWalkBob(dt, ref pos);
        AddSway(dt, ref euler);

        Quaternion toLocal = Quaternion.identity;
        if (cam != null && !handInCamera)
            toLocal = Quaternion.Inverse(Quaternion.Inverse(cam.transform.rotation) * transform.rotation);

        Quaternion cameraSpaceRotation = Quaternion.Euler(euler);
        Quaternion anchorFromCamera = Quaternion.Inverse(toLocal);
        pivot.localPosition = toLocal * pos;
        pivot.localRotation = toLocal * cameraSpaceRotation * anchorFromCamera;

        if (handRoot != null)
            handRoot.localRotation = toLocal * Quaternion.Euler(armAngles);
    }

    private void AddEquip(float dt, ref Vector3 pos, ref Vector3 euler)
    {
        equipRise.Step(0f, dt, 11f, 0.62f);
        pos.y -= 0.32f * equipRise.value;
        euler.x += 28f * equipRise.value;
    }

    private void AddSwing(float dt, ref Vector3 pos, ref Vector3 euler)
    {
        if (swingTime < 0f) return;
        swingTime += dt;

        float t = swingTime;
        Vector3 p, r;

        bool bare = handRoot != null || showingBlock;
        Vector3 windUpPos = bare ? JabWindUpPos : AnticipationPos;
        Vector3 windUpRot = bare ? JabWindUpRot : AnticipationRot;
        Vector3 strikePos = bare ? JabPos : SlashPos;
        Vector3 strikeRot = bare ? JabRot : SlashRot;

        if (t < AnticipationTime)
        {
            float k = Ease.OutQuad(t / AnticipationTime);
            p = Vector3.Lerp(Vector3.zero, windUpPos, k);
            r = Vector3.Lerp(Vector3.zero, windUpRot, k);
        }
        else if (t < AnticipationTime + SlashTime)
        {
            float k = Ease.OutCubic((t - AnticipationTime) / SlashTime);
            p = Vector3.Lerp(windUpPos, strikePos, k);
            r = Vector3.Lerp(windUpRot, strikeRot, k);
        }
        else if (t < AnticipationTime + SlashTime + RecoverTime)
        {
            float k = Ease.InOutCubic((t - AnticipationTime - SlashTime) / RecoverTime);
            p = Vector3.Lerp(strikePos, Vector3.zero, k);
            r = Vector3.Lerp(strikeRot, Vector3.zero, k);
        }
        else
        {
            swingTime = -1f;
            return;
        }

        pos += p;
        euler += r;
    }

    private void AddWalkBob(float dt, ref Vector3 pos)
    {
        if (cam == null) return;

        Vector3 now = cam.transform.position;
        float speed = 0f;
        if (hasLastCamPosition)
        {
            Vector3 delta = now - lastCamPosition;
            delta.y = 0f;
            speed = delta.magnitude / dt;
            if (speed > 25f) speed = 0f;
        }
        lastCamPosition = now;
        hasLastCamPosition = true;

        float target = Mathf.Clamp01(speed / 5f);
        walkBlend = Mathf.MoveTowards(walkBlend, target, dt * 4f);
        bobPhase += dt * Mathf.Lerp(0f, 11f, walkBlend);

        pos.x += Mathf.Cos(bobPhase * 0.5f) * 0.008f * walkBlend;
        pos.y += Mathf.Abs(Mathf.Sin(bobPhase * 0.5f)) * 0.014f * walkBlend - 0.004f * walkBlend;
    }

    private void AddSway(float dt, ref Vector3 euler)
    {
        float yawTarget = 0f;
        float pitchTarget = 0f;

        var mouse = Mouse.current;
        if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 delta = mouse.delta.ReadValue();
            yawTarget = Mathf.Clamp(-delta.x * 0.12f, -6f, 6f);
            pitchTarget = Mathf.Clamp(delta.y * 0.12f, -5f, 5f);
        }

        swayYaw.Step(yawTarget, dt, 9f, 0.7f);
        swayPitch.Step(pitchTarget, dt, 9f, 0.7f);

        euler.y += swayYaw.value;
        euler.x += swayPitch.value;
    }

    private static void FitToSize(GameObject model, float targetSize)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        float longest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        if (longest <= 0f) return;

        model.transform.localScale *= targetSize / longest;
    }

    private ItemModel FindModel(ItemType item)
    {
        foreach (var entry in models)
            if (entry.item == item && entry.prefab != null)
                return entry;
        return null;
    }
}
