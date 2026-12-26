using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// Shows the equipped item's model in the player's first-person view,
/// because playtesters couldn't tell whether equipping had worked.
/// Models are assigned per item in the Inspector, and the script listens
/// to EquipmentManager so equipment logic doesn't depend on visuals.
///
/// The held item also moves: it rises into view when equipped, bobs as the player
/// walks, lags behind the mouse a little, and swings when the player attacks or
/// hits a resource (announced through SwingEvents).
public class HeldItemView : MonoBehaviour
{
    /// Pairs an item with the model shown when it is equipped, plus how to
    /// hold it. Imported models come in very different sizes and angles,
    /// so each one is fitted here instead of editing third-party prefabs.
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

    [Header("Empty hand (shown when nothing is equipped)")]
    [Tooltip("Where the shoulder sits in front of the camera, in metres (x right, y up, z forward).")]
    [SerializeField] private Vector3 armOffset = new Vector3(0.5f, -0.45f, 0.45f);
    [Tooltip("Which way the arm points, as camera-space angles (negative X raises the fist).")]
    [SerializeField] private Vector3 armAngles = new Vector3(-40f, 0f, -10f);
    [SerializeField] private float armLength = 0.42f;
    [SerializeField] private float armThickness = 0.11f;
    [SerializeField] private Color skinColour = new Color(0.87f, 0.67f, 0.52f);
    [SerializeField] private Color sleeveColour = new Color(0.20f, 0.45f, 0.52f);

    // Swing keyframes, written in camera space: x right, y up, z forward.
    // A positive X rotation tips the item forward and down, like a slash.
    private static readonly Vector3 AnticipationPos = new Vector3(0.03f, 0.05f, -0.06f);
    private static readonly Vector3 AnticipationRot = new Vector3(-32f, 12f, 18f);
    private static readonly Vector3 SlashPos = new Vector3(-0.06f, -0.09f, 0.14f);
    private static readonly Vector3 SlashRot = new Vector3(50f, -28f, -22f);

    // The empty hand throws a short jab instead of a slash.
    private static readonly Vector3 JabWindUpPos = new Vector3(0.03f, 0.03f, -0.10f);
    private static readonly Vector3 JabWindUpRot = new Vector3(-12f, 6f, 10f);
    private static readonly Vector3 JabPos = new Vector3(-0.04f, -0.02f, 0.20f);
    private static readonly Vector3 JabRot = new Vector3(18f, -14f, -8f);

    private const float AnticipationTime = 0.09f;
    private const float SlashTime = 0.10f;
    private const float RecoverTime = 0.28f;

    private GameObject current;
    private Transform handRoot;        // the bare arm, when nothing is equipped
    private bool handInCamera;         // the arm is placed straight in front of the camera, in metres
    private Transform pivot;           // everything moves this; the model sits inside it
    private Camera cam;

    private float swingTime = -1f;     // negative = not swinging
    private Spring equipRise = new Spring(0f);
    private Spring swayYaw = new Spring(0f);
    private Spring swayPitch = new Spring(0f);
    private float walkBlend;
    private float bobPhase;
    private Vector3 lastCamPosition;
    private bool hasLastCamPosition;

    /// Listens for equipment changes and shows the current item straight away.
    private void OnEnable()
    {
        equipment.Changed += Refresh;
        SwingEvents.Swung += StartSwing;
        Refresh();
    }

    /// Stops listening while disabled so a hidden view isn't updated.
    private void OnDisable()
    {
        equipment.Changed -= Refresh;
        SwingEvents.Swung -= StartSwing;
    }

    /// Starts the swing animation, if something is in the hand to swing.
    private void StartSwing()
    {
        if (current == null && handRoot == null) return;
        swingTime = 0f;
    }

    /// Replaces whatever is in the hand with the newly equipped item's model,
    /// or leaves the hand empty when nothing is equipped.
    private void Refresh()
    {
        if (pivot != null) Destroy(pivot.gameObject);
        pivot = null;
        current = null;
        handRoot = null;
        handInCamera = false;
        swingTime = -1f;

        if (!equipment.HasEquipped)
        {
            BuildHand();
            return;
        }

        ItemModel model = FindModel(equipment.Equipped);
        if (model == null)
        {
            // Warn rather than fail, so a missing model is easy to spot
            // in testing but never stops the player equipping the item.
            Debug.LogWarning("No held model assigned for " + equipment.Equipped);
            return;
        }

        CreatePivot();

        current = Instantiate(model.prefab, pivot, false);
        current.transform.localPosition = model.positionOffset;
        current.transform.localRotation = Quaternion.Euler(model.rotation);
        FitToSize(current, model.size);

        // The held item is only visual. Imported models often include
        // colliders, which would block the attack and gathering raycasts
        // fired from the camera.
        foreach (var c in current.GetComponentsInChildren<Collider>())
            Destroy(c);

        // New items rise into view from below.
        equipRise = new Spring(1f);
    }

    /// Creates the pivot that every motion moves. The model or arm sits inside it.
    private void CreatePivot()
    {
        var pivotGo = new GameObject("SwingPivot");
        pivot = pivotGo.transform;
        pivot.SetParent(transform, false);
    }

    /// A blocky bare arm, in the style of Minecraft's empty hand. The pivot sits at the
    /// shoulder so swings rotate the whole arm naturally.
    private void BuildHand()
    {
        CreatePivot();

        // The arm hangs straight off the camera, so its position is in plain metres
        // and does not depend on where (or how scaled) the hand anchor is.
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

        float t = armThickness;
        AddArmPart("Sleeve", new Vector3(t * 1.18f, t * 1.18f, armLength * 0.5f), armLength * 0.25f, sleeveColour);
        AddArmPart("Fist", new Vector3(t, t, armLength * 0.5f), armLength * 0.75f, skinColour);

        // Rises into view like a newly equipped item.
        equipRise = new Spring(1f);
    }

    /// Adds one coloured cube (sleeve or fist) to the arm, with no collider and no shadow.
    private void AddArmPart(string partName, Vector3 size, float zCentre, Color colour)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = partName;
        Destroy(cube.GetComponent<Collider>());
        cube.transform.SetParent(handRoot, false);
        cube.transform.localPosition = new Vector3(0f, 0f, zCentre);
        cube.transform.localScale = size;

        var renderer = cube.GetComponent<Renderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", colour);   // URP
        block.SetColor("_Color", colour);       // built-in
        renderer.SetPropertyBlock(block);
    }

    /// Adds up the equip, swing, walk bob and sway motions each frame and applies them to the pivot.
    private void Update()
    {
        if (pivot == null) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (cam == null) cam = GetComponentInParent<Camera>();
        if (cam == null) cam = Camera.main;

        Vector3 pos = handRoot != null ? armOffset : Vector3.zero;     // camera-space offsets
        Vector3 euler = Vector3.zero;

        AddEquip(dt, ref pos, ref euler);
        AddSwing(dt, ref pos, ref euler);
        AddWalkBob(dt, ref pos);
        AddSway(dt, ref euler);

        // The anchor may be rotated relative to the camera, so convert the camera-space
        // movement into the anchor's own space.
        Quaternion toLocal = Quaternion.identity;
        if (cam != null && !handInCamera)
            toLocal = Quaternion.Inverse(Quaternion.Inverse(cam.transform.rotation) * transform.rotation);

        Quaternion cameraSpaceRotation = Quaternion.Euler(euler);
        Quaternion anchorFromCamera = Quaternion.Inverse(toLocal);
        pivot.localPosition = toLocal * pos;
        pivot.localRotation = toLocal * cameraSpaceRotation * anchorFromCamera;

        // The arm's own aim, also converted from camera space.
        if (handRoot != null)
            handRoot.localRotation = toLocal * Quaternion.Euler(armAngles);
    }

    // ---------- Motion layers ----------

    /// Newly equipped items start low and tilted, then spring up into place.
    private void AddEquip(float dt, ref Vector3 pos, ref Vector3 euler)
    {
        equipRise.Step(0f, dt, 11f, 0.62f);
        pos.y -= 0.32f * equipRise.value;
        euler.x += 28f * equipRise.value;
    }

    /// Plays the swing as three steps: wind up, strike, then recover. The empty hand jabs instead of slashing.
    private void AddSwing(float dt, ref Vector3 pos, ref Vector3 euler)
    {
        if (swingTime < 0f) return;
        swingTime += dt;

        float t = swingTime;
        Vector3 p, r;

        bool bare = handRoot != null;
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

    /// Small up-and-side bob that follows how fast the player is walking.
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
            if (speed > 25f) speed = 0f;   // a teleport or a world shift, not walking
        }
        lastCamPosition = now;
        hasLastCamPosition = true;

        float target = Mathf.Clamp01(speed / 5f);
        walkBlend = Mathf.MoveTowards(walkBlend, target, dt * 4f);
        bobPhase += dt * Mathf.Lerp(0f, 11f, walkBlend);

        pos.x += Mathf.Cos(bobPhase * 0.5f) * 0.008f * walkBlend;
        pos.y += Mathf.Abs(Mathf.Sin(bobPhase * 0.5f)) * 0.014f * walkBlend - 0.004f * walkBlend;
    }

    /// The item trails behind mouse movement and swings back into place.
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

    // ---------- Fitting ----------

    /// Scales a model so its longest side matches the target size.
    /// This makes any imported model fit the hand without hand-tuning its
    /// scale, however large or small the original asset was made.
    private static void FitToSize(GameObject model, float targetSize)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        // Combine every part's bounds, since models are often split into
        // several meshes (e.g. blade and handle).
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        float longest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        if (longest <= 0f) return;

        model.transform.localScale *= targetSize / longest;
    }

    /// Finds the settings for an item, or null if no model is assigned.
    private ItemModel FindModel(ItemType item)
    {
        foreach (var entry in models)
            if (entry.item == item && entry.prefab != null)
                return entry;
        return null;
    }
}
