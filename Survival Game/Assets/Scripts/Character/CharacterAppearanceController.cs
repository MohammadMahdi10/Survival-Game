using System.Collections.Generic;
using UnityEngine;

namespace Stranded.Character
{
    /// One choice in a "< >" selector. Shows its objects when picked.
    /// Leave 'objects' empty to make a "None" / "Bald" option.
    [System.Serializable]
    public class AppearanceOption
    {
        public string label = "Option";
        public GameObject[] objects;
    }

    /// A renderer + which material slot on it should receive a colour.
    [System.Serializable]
    public class ColorTarget
    {
        public Renderer renderer;
        public int materialIndex;
    }

    /// Applies a PlayerAppearanceData to a character: toggles meshes, tints materials
    /// (via MaterialPropertyBlock, so shared materials are never modified), scales the body,
    /// and optionally hides the head from the first-person camera.
    /// Use the SAME component on the creator preview and on the in-game Player > Body model.
    [DisallowMultipleComponent]
    public class CharacterAppearanceController : MonoBehaviour
    {
        [Header("Data")]
        public AppearancePalette palette;
        [Tooltip("ON for the in-game body: applies the saved/current appearance on Start.")]
        public bool loadFromStoreOnStart = false;
        [Tooltip("What gets height/build scaling. Defaults to this object.")]
        public Transform scaleRoot;

        [Header("Mesh options (one active at a time)")]
        public AppearanceOption[] hairStyles;
        public AppearanceOption[] beards;
        public AppearanceOption[] tops;
        public AppearanceOption[] legs;
        public AppearanceOption[] boots;

        [Header("On / off pieces")]
        public GameObject[] hoodObjects;
        public GameObject[] shoulderPadObjects;
        public GameObject[] bracerObjects;
        public GameObject[] beltObjects;
        public GameObject[] kneePadObjects;

        [Header("Colour targets")]
        [Tooltip("Body, head and hands: every renderer/material slot that shows skin.")]
        public ColorTarget[] skinTargets;
        public ColorTarget[] eyeTargets;
        // Hair/beard renderers and outfit renderers (tops, legs, hood, shoulder pads, bracers, belts, knee pads) are found automatically.

        [Header("First person (in-game only)")]
        public bool hideHeadFromCamera = false;
        public string headLayerName = "PlayerHead";
        [Tooltip("Leave empty to use Camera.main.")]
        public Camera firstPersonCamera;
        [Tooltip("Head mesh, eyes, etc. Hair, beards and hood are added automatically.")]
        public GameObject[] headObjects;

        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private MaterialPropertyBlock block;
        private Vector3 baseScale;
        private int originalLayer;
        private bool initialised;
        private Renderer[] hairRenderers;
        private Renderer[] outfitRenderers;
        private List<GameObject> headGameObjects;

        public PlayerAppearanceData Current { get; private set; }

        private void Awake() { Init(); }

        private void Start()
        {
            if (loadFromStoreOnStart) Apply(PlayerAppearanceStore.Current);
        }

        private void Init()
        {
            if (initialised) return;
            initialised = true;

            block = new MaterialPropertyBlock();
            if (scaleRoot == null) scaleRoot = transform;
            baseScale = scaleRoot.localScale;
            originalLayer = gameObject.layer;

            var hair = new List<GameObject>();
            AddAll(hair, hairStyles);
            AddAll(hair, beards);
            hairRenderers = RenderersOf(hair);

            var outfit = new List<GameObject>();
            AddAll(outfit, tops);
            AddAll(outfit, legs);
            AddAll(outfit, hoodObjects);
            AddAll(outfit, shoulderPadObjects);
            AddAll(outfit, bracerObjects);
            AddAll(outfit, beltObjects);
            AddAll(outfit, kneePadObjects);
            outfitRenderers = RenderersOf(outfit);

            headGameObjects = new List<GameObject>();
            AddAll(headGameObjects, headObjects);
            headGameObjects.AddRange(hair);
            AddAll(headGameObjects, hoodObjects);
        }

        /// Applies every choice in the data to the model.
        public void Apply(PlayerAppearanceData data)
        {
            if (data == null) data = new PlayerAppearanceData();
            Init();
            Current = data;

            ShowOnly(hairStyles, data.hairStyleIndex);
            ShowOnly(beards, data.beardIndex);
            ShowOnly(tops, data.topIndex);
            ShowOnly(legs, data.legsIndex);
            ShowOnly(boots, data.bootsIndex);
            SetActive(hoodObjects, data.hoodUp);
            SetActive(shoulderPadObjects, data.shoulderPads);
            SetActive(bracerObjects, data.bracers);
            SetActive(beltObjects, data.belts);
            SetActive(kneePadObjects, data.kneePads);

            if (palette != null)
            {
                Tint(skinTargets, Pick(palette.skinTints, data.skinTintIndex));
                Tint(eyeTargets, Pick(palette.eyeColors, data.eyeColorIndex));
                TintAll(hairRenderers, Pick(palette.hairColors, data.hairColorIndex));
                TintAll(outfitRenderers, Pick(palette.outfitColors, data.outfitColorIndex));
            }

            scaleRoot.localScale = new Vector3(
                baseScale.x * data.build, baseScale.y * data.height, baseScale.z * data.build);

            ApplyHeadVisibility();
        }

        /// Random but valid appearance for the RANDOMISE button.
        public PlayerAppearanceData CreateRandom(string characterName)
        {
            int R(int n) { return n <= 0 ? 0 : Random.Range(0, n); }
            int L(Color[] a) { return a == null ? 0 : a.Length; }
            int O(AppearanceOption[] a) { return a == null ? 0 : a.Length; }

            return new PlayerAppearanceData
            {
                characterName = characterName,
                height = Random.Range(0.95f, 1.05f),
                build = Random.Range(0.95f, 1.05f),
                skinTintIndex = R(palette != null ? L(palette.skinTints) : 0),
                eyeColorIndex = R(palette != null ? L(palette.eyeColors) : 0),
                hairColorIndex = R(palette != null ? L(palette.hairColors) : 0),
                outfitColorIndex = R(palette != null ? L(palette.outfitColors) : 0),
                hairStyleIndex = R(O(hairStyles)),
                beardIndex = R(O(beards)),
                topIndex = R(O(tops)),
                legsIndex = R(O(legs)),
                bootsIndex = R(O(boots)),
                hoodUp = Random.value > 0.5f,
                shoulderPads = Random.value > 0.5f,
                bracers = Random.value > 0.5f,
                belts = Random.value > 0.5f,
                kneePads = Random.value > 0.5f
            };
        }

        public static string LabelOf(AppearanceOption[] options, int index)
        {
            if (options == null || index < 0 || index >= options.Length) return "-";
            return options[index].label;
        }

        // ---------- first person ----------

        private void ApplyHeadVisibility()
        {
            int headLayer = LayerMask.NameToLayer(headLayerName);
            bool hide = hideHeadFromCamera;

            if (hide && headLayer < 0)
            {
                Debug.LogWarning("Layer '" + headLayerName + "' does not exist. Add it in Project Settings > Tags and Layers.");
                hide = false;
            }

            int layer = hide ? headLayer : originalLayer;
            foreach (var go in headGameObjects)
                if (go != null) SetLayerRecursive(go, layer);

            if (hide)
            {
                Camera cam = firstPersonCamera != null ? firstPersonCamera : Camera.main;
                if (cam != null) cam.cullingMask &= ~(1 << headLayer);
            }
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }

        // ---------- helpers ----------

        private static void ShowOnly(AppearanceOption[] options, int index)
        {
            if (options == null || options.Length == 0) return;
            index = Mathf.Clamp(index, 0, options.Length - 1);

            // Hide everything first so objects shared between options stay visible.
            foreach (var o in options)
                if (o.objects != null)
                    foreach (var go in o.objects) if (go != null) go.SetActive(false);

            var chosen = options[index].objects;
            if (chosen != null)
                foreach (var go in chosen) if (go != null) go.SetActive(true);
        }

        private static void SetActive(GameObject[] objects, bool active)
        {
            if (objects == null) return;
            foreach (var go in objects) if (go != null) go.SetActive(active);
        }

        private static Color Pick(Color[] colors, int index)
        {
            if (colors == null || colors.Length == 0) return Color.white;
            return colors[Mathf.Clamp(index, 0, colors.Length - 1)];
        }

        private void Tint(ColorTarget[] targets, Color color)
        {
            if (targets == null) return;
            foreach (var t in targets)
            {
                if (t == null || t.renderer == null) continue;
                int max = Mathf.Max(0, t.renderer.sharedMaterials.Length - 1);
                TintRenderer(t.renderer, Mathf.Clamp(t.materialIndex, 0, max), color);
            }
        }

        private void TintAll(Renderer[] renderers, Color color)
        {
            if (renderers == null) return;
            foreach (var r in renderers)
            {
                if (r == null) continue;
                for (int m = 0; m < r.sharedMaterials.Length; m++) TintRenderer(r, m, color);
            }
        }

        private void TintRenderer(Renderer r, int materialIndex, Color color)
        {
            r.GetPropertyBlock(block, materialIndex);
            block.SetColor(ColorId, color);
            r.SetPropertyBlock(block, materialIndex);
        }

        private static void AddAll(List<GameObject> list, AppearanceOption[] options)
        {
            if (options == null) return;
            foreach (var o in options) AddAll(list, o.objects);
        }

        private static void AddAll(List<GameObject> list, GameObject[] objects)
        {
            if (objects == null) return;
            foreach (var go in objects) if (go != null) list.Add(go);
        }

        private static Renderer[] RenderersOf(List<GameObject> objects)
        {
            var result = new List<Renderer>();
            foreach (var go in objects) result.AddRange(go.GetComponentsInChildren<Renderer>(true));
            return result.ToArray();
        }
    }
}