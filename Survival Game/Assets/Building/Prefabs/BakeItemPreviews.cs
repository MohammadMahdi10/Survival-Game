using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class BakeItemPreviews
{
    const string Folder = "Assets/Building/Prefabs";
    const string Images = "Assets/Resources/CraftPreviews";
    const string Models = "Assets/Resources/DropModels";
    const int Size = 512;
    static readonly Dictionary<string, ItemType> names = new(StringComparer.OrdinalIgnoreCase)
    {
        {"plainsstonewall",ItemType.PlainsStoneWall},
        {"plainsstonestairs",ItemType.PlainsStoneStairs},
        {"desertstonewall",ItemType.DesertStoneWall},
        {"desertstonestairs",ItemType.DesertStoneStairs},
        {"swampstonewall",ItemType.SwampStoneWall},
        {"swampstonestairs",ItemType.SwampStoneStairs},
        {"icestonewall",ItemType.IceStoneWall},
        {"icestonestairs",ItemType.IceStoneStairs},
        {"dirt",ItemType.Dirt},
        {"chest",ItemType.Chest},
        {"respawnanchor",ItemType.RespawnAnchor},
        {"sprucelog",ItemType.SpruceLog},
        {"spruceplanks",ItemType.SprucePlanks},
        {"sprucewall",ItemType.SpruceWall},
        {"sprucestairs",ItemType.SpruceStairs},
        {"sprucedoor",ItemType.SpruceDoor},
        {"sprucefoundation",ItemType.SpruceFoundation},
        {"mangrovelog",ItemType.MangroveLog},
        {"mangroveplanks",ItemType.MangrovePlanks},
        {"mangrovewall",ItemType.MangroveWall},
        {"mangrovestairs",ItemType.MangroveStairs},
        {"mangrovedoor",ItemType.MangroveDoor},
        {"mangrovefoundation",ItemType.MangroveFoundation},
        {"plainsstoneblock",ItemType.PlainsStoneBlock},
        {"desertstoneblock",ItemType.DesertStoneBlock},
        {"swampstoneblock",ItemType.SwampStoneBlock},
        {"icestoneblock",ItemType.IceStoneBlock},
        {"logblock",ItemType.Wood},{"log",ItemType.Wood},{"wood",ItemType.Wood},
        {"woodplanks",ItemType.WoodBlock},{"woodplank",ItemType.WoodBlock},
        {"woodblock",ItemType.WoodBlock},{"woodstairs",ItemType.WoodStairs},
        {"woodstair",ItemType.WoodStairs},{"wooddoor",ItemType.WoodDoor},
        {"woodwall",ItemType.WoodWall},{"woodfoundation",ItemType.WoodFoundation},
        {"glassblock",ItemType.GlassBlock},{"glass",ItemType.GlassBlock},
        {"furnace",ItemType.Furnace},{"sand",ItemType.Sand},
        {"plainsstone",ItemType.PlainsStone},{"plainstone",ItemType.PlainsStone},
        {"plainsrock",ItemType.PlainsStone},{"desertstone",ItemType.DesertStone},
        {"desertrock",ItemType.DesertStone},{"swampstone",ItemType.SwampStone},
        {"swamprock",ItemType.SwampStone},{"icestone",ItemType.IceStone},
        {"snowstone",ItemType.IceStone},{"icerock",ItemType.IceStone},{"snowrock",ItemType.IceStone}
    };

    const string BuildFolder = Folder + "/Resources/Settlement";
    const string MaterialFolder = "Assets/Building/Materials/Settlement";

    [MenuItem("Tools/Building/Create Stone Pieces Ground and Chest")]
    static void CreateSettlement()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Directory.CreateDirectory(BuildFolder);
        Directory.CreateDirectory(MaterialFolder);
        AssetDatabase.Refresh();
        foreach (string biome in new[] { "Plains", "Desert", "Swamp", "Ice" })
        {
            string id = biome + "Stone";
            var original = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + id + "Block.prefab");
            if (!original)
            {
                var ingredient = (ItemType)Enum.Parse(typeof(ItemType), id);
                var block = (ItemType)Enum.Parse(typeof(ItemType), id + "Block");
                MakeBlock(ingredient, block);
                original = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + id + "Block.prefab");
            }
            if (!original)
            {
                Debug.LogError("Missing stone block " + id);
                continue;
            }
            Material Part(string label)
            {
                var t = original.transform.Find(label);
                var r = t ? t.GetComponent<MeshRenderer>() : null;
                return r ? r.sharedMaterial : null;
            }
            var dark = Part("Core");
            var mid = Part("Stone1");
            var light = Part("Stone2");
            if (!dark || !mid || !light)
            {
                var mesh = original.GetComponentInChildren<MeshRenderer>();
                if (!mesh || !mesh.sharedMaterial)
                {
                    Debug.LogError("No stone material on " + id);
                    continue;
                }
                if (!mid) mid = mesh.sharedMaterial;
                if (!light) light = mid;
                if (!dark) dark = mid;
            }
            CreatePiece(id + "Wall", root =>
            {
                Box(root, "Core", Vector3.zero, new Vector3(.99f, .99f, .125f), dark);
                root.AddComponent<BoxCollider>().size = new Vector3(1, 1, .14f);
                for (int row = 0; row < 4; row++)
                {
                    int n = row % 2 == 0 ? 2 : 3;
                    float x = -.5f;
                    for (int i = 0; i < n; i++)
                    {
                        float w = n == 2 || i == 1 ? .5f : .25f;
                        Box(root, "Brick" + row + "Part" + i, new Vector3(x + w / 2f, -.375f + row * .25f, 0),
                            new Vector3(w - .009f, .241f, .14f), (row + i) % 3 == 0 ? light : mid);
                        x += w;
                    }
                }
            });
            CreatePiece(id + "Stairs", root =>
            {
                for (int i = 0; i < 4; i++)
                {
                    float h = (i + 1) * .25f;
                    float z = -.375f + i * .25f;
                    var col = root.AddComponent<BoxCollider>();
                    col.center = new Vector3(0, -.5f + h / 2f, z);
                    col.size = new Vector3(1, h, .25f);
                    Box(root, "Step" + i, col.center, new Vector3(.99f, h - .012f, .245f), dark);
                    float split = i % 2 == 0 ? -.1f : .13f;
                    float y = -.5f + h / 2f;
                    Box(root, "Left" + i, new Vector3((split - .5f) / 2f, y, z),
                        new Vector3(.494f + split, h, .239f), i % 2 == 0 ? light : mid);
                    Box(root, "Right" + i, new Vector3((split + .5f) / 2f, y, z),
                        new Vector3(.494f - split, h, .239f), i % 2 == 0 ? mid : light);
                }
            });
        }
        TerrainCube("Dirt", "805539", "A8754C", "553A2C");
        TerrainCube("Sand", "E5BC72", "F8DC98", "CC9651");
        CreatePiece("Chest", root =>
        {
            var wood = Finish("ChestOak", "99542C");
            var honey = Finish("ChestHoney", "BD7638");
            var rim = Finish("ChestRim", "56331F");
            var iron = Finish("ChestIron", "373A41");
            var brass = Finish("ChestBrass", "E3AE4C");
            var body = root.AddComponent<BoxCollider>();
            body.size = new Vector3(.96f, .86f, .85f);
            body.center = new Vector3(0, -.07f, 0);
            Box(root, "Shell", new Vector3(0, -.19f, 0), new Vector3(.91f, .59f, .76f), rim);
            for (int i = 0; i < 3; i++)
                Box(root, "Plank" + i, new Vector3(0, -.37f + i * .173f, 0), new Vector3(.93f, .165f, .78f), i == 1 ? honey : wood);
            Box(root, "Base", new Vector3(0, -.46f, 0), new Vector3(.955f, .08f, .808f), rim);
            Box(root, "Lid", new Vector3(0, .218f, 0), new Vector3(.946f, .207f, .8f), honey);
            Box(root, "LidRim", new Vector3(0, .13f, 0), new Vector3(.96f, .055f, .82f), rim);
            foreach (int sign in new[] { -1, 1 })
            {
                Box(root, "Band" + (sign + 1), new Vector3(sign * .355f, -.066f, 0), new Vector3(.085f, .84f, .828f), iron);
                for (int j = 0; j < 3; j++)
                    Box(root, "Rivet" + (sign + 1) + "Row" + j, new Vector3(sign * .355f, -.39f + j * .325f, .417f), Vector3.one * .031f, brass);
            }
            Box(root, "Plate", new Vector3(0, .09f, .416f), new Vector3(.19f, .235f, .034f), iron);
            Box(root, "Latch", new Vector3(0, .085f, .445f), new Vector3(.107f, .163f, .045f), brass);
            Box(root, "Key", new Vector3(0, .083f, .47f), new Vector3(.03f, .06f, .01f), rim);
        });
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        foreach (string path in Directory.GetFiles(BuildFolder, "*.prefab"))
            if (Enum.TryParse<ItemType>(Path.GetFileNameWithoutExtension(path), out var kind))
                BakeOnly(kind);
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<DefaultAsset>(BuildFolder);
    }

    static Material Finish(string label, string hex)
    {
        string path = MaterialFolder + "/" + label + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat) return mat;
        var shader = Shader.Find("Standard");
        if (!shader) throw new Exception("Standard shader unavailable");
        mat = new Material(shader) { name = label };
        ColorUtility.TryParseHtmlString("#" + hex, out var colour);
        mat.color = colour;
        mat.SetFloat("_Glossiness", .07f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static void Box(GameObject root, string label, Vector3 position, Vector3 size, Material material)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = label;
        part.transform.SetParent(root.transform, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        Object.DestroyImmediate(part.GetComponent<BoxCollider>());
    }

    static void TerrainCube(string label, string baseHex, string lightHex, string darkHex)
    {
        CreatePiece(label, root =>
        {
            var mid = Finish(label + "Base", baseHex);
            var light = Finish(label + "Light", lightHex);
            var dark = Finish(label + "Dark", darkHex);
            root.AddComponent<BoxCollider>().size = Vector3.one;
            Box(root, "Body", Vector3.zero, Vector3.one * .996f, mid);
            var rng = new System.Random(label == "Sand" ? 51 : 27);
            int index = 0;
            foreach (var normal in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.back, Vector3.forward })
            {
                var axis = normal.y == 0 ? Vector3.up : Vector3.forward;
                var across = Vector3.Cross(normal, axis);
                for (int row = 0; row < 4; row++)
                {
                    float u = (float)rng.NextDouble() * .66f - .33f;
                    float v = (row - 1.5f) * .222f + (float)rng.NextDouble() * .055f;
                    Vector3 size = normal * .002f + axis * .064f + across * (.085f + (float)rng.NextDouble() * .14f);
                    Box(root, "Grain" + index++, normal * .499f + axis * v + across * u,
                        new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)), row % 2 == 0 ? light : dark);
                }
            }
        });
    }

    static void CreatePiece(string label, Action<GameObject> build)
    {
        string file = BuildFolder + "/" + label + ".prefab";
        if (File.Exists(file)) return;
        var root = new GameObject(label);
        try
        {
            build(root);
            if (!PrefabUtility.SaveAsPrefabAsset(root, file)) throw new Exception("Could not save " + file);
        }
        finally { Object.DestroyImmediate(root); }
    }


    const string Palette = "Assets/Building/Materials/WoodVariants";
    const string SourceTag = "WoodVariantSource=";
    static readonly System.Text.RegularExpressions.Regex LegacyName = new(
        @"^(Spruce|Mangrove)(Trim|Bark|End|Plank)([a-fA-F0-9]{32}|Default)(?:[ _-]+[0-9]+)?$");

    static string AvailableName(string prefix)
    {
        string name = prefix;
        int index = 2;
        while (File.Exists(Palette + "/" + name + ".mat") ||
               AssetDatabase.LoadMainAssetAtPath(Palette + "/" + name + ".mat"))
            name = prefix + index++;
        return name;
    }

    static void Remember(string path, string key)
    {
        var importer = AssetImporter.GetAtPath(path);
        if (!importer) return;
        var tag = SourceTag + key;
        var data = importer.userData ?? "";
        if (Array.IndexOf(data.Split('\n'), tag) >= 0) return;
        importer.userData = string.IsNullOrEmpty(data) ? tag : data + "\n" + tag;
        importer.SaveAndReimport();
    }

    static Material FindWoodMaterial(string key)
    {
        var legacy = AssetDatabase.LoadAssetAtPath<Material>(Palette + "/" + key + ".mat");
        if (legacy) return legacy;
        foreach (var id in AssetDatabase.FindAssets("t:Material", new[] { Palette }))
        {
            string path = AssetDatabase.GUIDToAssetPath(id);
            var importer = AssetImporter.GetAtPath(path);
            if (importer && Array.IndexOf((importer.userData ?? "").Split('\n'), SourceTag + key) >= 0)
                return AssetDatabase.LoadAssetAtPath<Material>(path);
        }
        return null;
    }

    [MenuItem("Tools/Building/Repair Wood Names and Verify")]
    static void FixWoodNames()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before repairing wood names.");
            return;
        }
        string selected = AssetDatabase.GetAssetPath(Selection.activeObject);
        string selectedId = string.IsNullOrEmpty(selected) ? "" : AssetDatabase.AssetPathToGUID(selected);
        var ids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
        Array.Sort(ids, StringComparer.Ordinal);
        int files = 0, namesFixed = 0, verified = 0, failed = 0;
        Material first = null;
        foreach (string id in ids)
        {
            string path = AssetDatabase.GUIDToAssetPath(id);
            if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!mat) continue;
                string original = Path.GetFileNameWithoutExtension(path);
                string folder = path.Substring(0, path.LastIndexOf('/'));
                var fileMatch = LegacyName.Match(original);
                var objectMatch = LegacyName.Match(mat.name);
                var match = fileMatch.Success ? fileMatch : objectMatch;
                if (!match.Success) continue;
                if (match.Groups[3].Value == "Default" && !path.StartsWith(Palette + "/", StringComparison.OrdinalIgnoreCase)) continue;
                string key = match.Groups[1].Value + match.Groups[2].Value + match.Groups[3].Value;
                string target = original;
                if (fileMatch.Success)
                {
                    string prefix = match.Groups[1].Value + match.Groups[2].Value;
                    target = prefix;
                    int suffix = 2;
                    while (File.Exists(folder + "/" + target + ".mat") ||
                        AssetDatabase.LoadMainAssetAtPath(folder + "/" + target + ".mat"))
                        target = prefix + suffix++;
                    var error = AssetDatabase.RenameAsset(path, target);
                    if (!string.IsNullOrEmpty(error)) throw new IOException(error);
                    files++;
                }
                string updated = AssetDatabase.GUIDToAssetPath(id);
                if (updated != folder + "/" + target + ".mat" || AssetDatabase.AssetPathToGUID(updated) != id)
                    throw new IOException("Asset path or GUID mismatch at " + updated);
                mat = AssetDatabase.LoadAssetAtPath<Material>(updated);
                if (!mat) throw new IOException("Cannot load " + updated);
                Remember(updated, key);
                mat = AssetDatabase.LoadAssetAtPath<Material>(updated);
                if (mat.name != target) namesFixed++;
                mat.name = target;
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssetIfDirty(mat);
                AssetDatabase.ImportAsset(updated, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                mat = AssetDatabase.LoadAssetAtPath<Material>(updated);
                if (!mat || mat.name != target || AssetDatabase.AssetPathToGUID(updated) != id)
                    throw new IOException("Material name or GUID failed verification at " + updated);
                verified++;
                if (!first || id == selectedId) first = mat;
                Debug.Log("Verified " + updated, mat);
            }
            catch (Exception ex)
            {
                failed++;
                Debug.LogError("Wood material repair failed for " + path + " — " + ex.Message);
            }
        }
        if (first)
        {
            Selection.activeObject = null;
            Selection.activeObject = first;
            EditorGUIUtility.PingObject(first);
        }
        string status = $"Wood repair V2 — {files} files renamed, {namesFixed} internal names corrected, {verified} verified, {failed} failed.";
        if (verified == 0 && failed == 0)
            status += " No legacy material names found. Selected asset path: " + selected;
        Debug.Log(status);
        EditorUtility.DisplayDialog("Wood repair V2", status, "OK");
    }

    [MenuItem("Tools/Building/Create Spruce and Mangrove")]
    static void MakeWoods()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!AssetDatabase.IsValidFolder(Folder)) { Debug.LogError("Missing " + Folder); return; }
        string output = Folder + "/Resources/WoodVariants";
        Directory.CreateDirectory(output);
        Directory.CreateDirectory(Palette);
        AssetDatabase.Refresh();
        var sources = new Dictionary<ItemType, List<string>>();
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string key = Key(Path.GetFileNameWithoutExtension(path));
            if (!names.TryGetValue(key, out var type) || ItemInfo.Shape(type) != type) continue;
            if (!sources.TryGetValue(type, out var paths)) sources[type] = paths = new List<string>();
            paths.Add(path);
        }
        int created = 0;
        foreach (ItemType variant in Enum.GetValues(typeof(ItemType)))
        {
            var source = ItemInfo.Shape(variant);
            if (source == variant) continue;
            string path = output + "/" + variant + ".prefab";
            if (!File.Exists(path))
            {
                if (!sources.TryGetValue(source, out var paths) || paths.Count != 1)
                {
                    Debug.LogWarning("Need one source prefab for " + source + " in " + Folder);
                    continue;
                }
                var root = PrefabUtility.LoadPrefabContents(paths[0]);
                try
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(root))
                        PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                    root.name = variant.ToString();
                    bool spruce = root.name.StartsWith("Spruce", StringComparison.Ordinal);
                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var materials = r.sharedMaterials;
                        for (int i = 0; i < materials.Length; i++)
                        {
                            var m = materials[i];
                            if (!m) continue;
                            string token = (r.name + " " + m.name).ToLowerInvariant();
                            if (token.Contains("glass") || token.Contains("metal") || token.Contains("hingeiron") ||
                                token.Contains("handle") || token.Contains("knob") || token.Contains("iron") ||
                                token.Contains("windowpane") || token.Contains("lockplate")) continue;
                            string prop = m.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                            if (!m.HasProperty(prop)) continue;
                            Color old = m.GetColor(prop);
                            if (old.a < .8f) continue;
                            bool ring = token.Contains("ring") || token.Contains("end") || token.Contains("cut") ||
                                token.Contains("top") || token.Contains("bottom") || token.Contains("cap");
                            string role = source == ItemType.Wood ? (ring ? "End" : "Bark") :
                                token.Contains("leg") || token.Contains("dark") || token.Contains("frame") ? "Trim" : "Plank";
                            string identity = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(m));
                            if (string.IsNullOrEmpty(identity)) identity = "Default";
                            string prefix = (spruce ? "Spruce" : "Mangrove") + role;
                            string sourceKey = prefix + identity;
                            var copy = FindWoodMaterial(sourceKey);
                            if (!copy)
                            {
                                var cleanName = AvailableName(prefix);
                                string materialPath = Palette + "/" + cleanName + ".mat";
                                string hex = role switch
                                {
                                    "End" => spruce ? "#C29C6B" : "#D58B65",
                                    "Bark" => spruce ? "#49382B" : "#633B35",
                                    "Trim" => spruce ? "#59402B" : "#753429",
                                    _ => spruce ? "#805C3E" : "#A84C38"
                                };
                                ColorUtility.TryParseHtmlString(hex, out var color);
                                string map = m.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                                if (m.HasProperty(map) && m.GetTexture(map))
                                    color = spruce ? new Color(.77f, .80f, .86f) : new Color(1f, .63f, .74f);
                                else color *= Mathf.Lerp(.85f, 1.12f, old.grayscale);
                                color.a = old.a;
                                copy = new Material(m) { name = cleanName };
                                copy.SetColor(prop, color);
                                AssetDatabase.CreateAsset(copy, materialPath);
                                Remember(materialPath, sourceKey);
                                copy = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                                if (!copy) throw new Exception("Could not create " + materialPath);
                            }
                            materials[i] = copy;
                        }
                        r.sharedMaterials = materials;
                    }
                    if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new Exception("Cannot save " + path);
                    created++;
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            BakeOnly(variant);
        }
        Debug.Log("New wood prefabs created: " + created + ". Existing prefabs preserved in " + output);
    }

    [MenuItem("Tools/Inventory/Bake Prefab Icons")]
    static void Bake() => BakeOnly(null);

    [MenuItem("Tools/Building/Bake Respawn Anchor")]
    static void BakeAnchor() => BakeOnly(ItemType.RespawnAnchor);

    [MenuItem("Tools/Building/Create Desert Swamp and Ice Blocks")]
    static void MakeOtherBlocks()
    {
        MakeDesertBlock();
        MakeSwampBlock();
        MakeIceBlock();
    }

    [MenuItem("Tools/Building/Create Plains Stone Block")]
    static void MakePlainsBlock() => MakeBlock(ItemType.PlainsStone, ItemType.PlainsStoneBlock);

    [MenuItem("Tools/Building/Create Desert Stone Block")]
    static void MakeDesertBlock() => MakeBlock(ItemType.DesertStone, ItemType.DesertStoneBlock);

    [MenuItem("Tools/Building/Create Swamp Stone Block")]
    static void MakeSwampBlock() => MakeBlock(ItemType.SwampStone, ItemType.SwampStoneBlock);

    [MenuItem("Tools/Building/Create Ice Stone Block")]
    static void MakeIceBlock() => MakeBlock(ItemType.IceStone, ItemType.IceStoneBlock);

    static string Key(string text) => text.Replace(" ", "").Replace("_", "").Replace("-", "");

    static Material Tone(string label)
    {
        foreach (var id in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(id);
            if (string.Equals(Key(Path.GetFileNameWithoutExtension(path)), label, StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<Material>(path);
        }
        return null;
    }

    static GameObject SmallStone(ItemType ingredient)
    {
        foreach (var id in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(id);
            if (names.TryGetValue(Key(Path.GetFileNameWithoutExtension(path)), out var t) && t == ingredient)
                return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        return null;
    }

    static void MakeBlock(ItemType ingredient, ItemType result)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        string file = Folder + "/" + result + ".prefab";
        if (!AssetDatabase.IsValidFolder(Folder)) { Debug.LogError("Missing " + Folder); return; }
        if (!File.Exists(file))
        {
            var small = SmallStone(ingredient);
            Material Part(string part, string suffix)
            {
                var mat = Tone(ingredient.ToString() + suffix);
                if (!mat && ingredient == ItemType.IceStone) mat = Tone("SnowStone" + suffix);
                if (mat) return mat;
                Transform t = small ? small.transform.Find(part) : null;
                var renderer = t ? t.GetComponent<MeshRenderer>() : null;
                return renderer ? renderer.sharedMaterial : null;
            }
            var stone = Part("Body", "");
            var light = Part("Top", "Light");
            var dark = Part("Left", "Dark");
            if (!stone || !light || !dark)
            {
                Debug.LogError($"Check materials {ingredient}, {ingredient}Light and {ingredient}Dark.");
                return;
            }
            var root = new GameObject(result.ToString());
            try
            {
                root.AddComponent<BoxCollider>().size = Vector3.one;
                void PartBox(string label, Vector3 pos, Vector3 size, Material mat)
                {
                    var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    box.name = label;
                    box.transform.SetParent(root.transform, false);
                    box.transform.localPosition = pos;
                    box.transform.localScale = size;
                    box.GetComponent<MeshRenderer>().sharedMaterial = mat;
                    Object.DestroyImmediate(box.GetComponent<BoxCollider>());
                }
                PartBox("Core", Vector3.zero, Vector3.one * .977f, dark);
                for (int row = 0; row < 3; row++)
                {
                    float y = (row - 1) / 3f;
                    float cut = row == 1 ? -.13f : .11f;
                    float split = row == 2 ? -.12f : .07f;
                    void Tile(int n, float x0, float x1, float z0, float z1, Material material)
                    {
                        const float gap = .006f;
                        if (x0 > -.5f) x0 += gap;
                        if (x1 < .5f) x1 -= gap;
                        if (z0 > -.5f) z0 += gap;
                        if (z1 < .5f) z1 -= gap;
                        float bottom = y - 1f / 6f + (row == 0 ? 0f : gap);
                        float top = y + 1f / 6f - (row == 2 ? 0f : gap);
                        PartBox("Stone" + (row * 3 + n), new Vector3((x0 + x1) / 2, (bottom + top) / 2, (z0 + z1) / 2),
                            new Vector3(x1 - x0, top - bottom, z1 - z0), material);
                    }
                    if (row == 1)
                    {
                        Tile(1, cut, .5f, -.5f, .5f, stone);
                        Tile(2, -.5f, cut, -.5f, split, light);
                        Tile(3, -.5f, cut, split, .5f, light);
                    }
                    else
                    {
                        Tile(1, -.5f, cut, -.5f, .5f, row == 2 ? light : stone);
                        Tile(2, cut, .5f, -.5f, split, row == 2 ? stone : light);
                        Tile(3, cut, .5f, split, .5f, stone);
                    }
                }
                if (!PrefabUtility.SaveAsPrefabAsset(root, file)) throw new Exception("Cannot save " + file);
            }
            finally { Object.DestroyImmediate(root); }
        }
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(file);
        BakeOnly(result);
    }

    static void BakeOnly(ItemType? only)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!AssetDatabase.IsValidFolder(Folder)) { Debug.LogError("Missing " + Folder); return; }
        var sources = new Dictionary<ItemType, List<string>>();
        foreach (var id in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(id);
            string key = Path.GetFileNameWithoutExtension(path).Replace(" ", "").Replace("_", "").Replace("-", "");
            if (!names.TryGetValue(key, out var type)) continue;
            if (only.HasValue && type != only.Value) continue;
            if (!sources.TryGetValue(type, out var paths)) sources[type] = paths = new List<string>();
            paths.Add(path);
        }
        Directory.CreateDirectory(Images);
        Directory.CreateDirectory(Models);
        AssetDatabase.Refresh();
        var complete = new HashSet<ItemType>();
        foreach (var pair in sources)
        {
            if (pair.Value.Count != 1)
            {
                Debug.LogWarning("Ambiguous " + pair.Key + " — " + string.Join(", ", pair.Value));
                continue;
            }
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(pair.Value[0]);
            var root = new GameObject(pair.Key.ToString());
            try
            {
                Copy(source.transform, root.transform, true);
                var renderers = root.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length == 0) throw new Exception("No active mesh renderers");
                Bounds bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                float width = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                if (width < .0001f) throw new Exception("Empty bounds");
                var child = root.transform.GetChild(0);
                child.localPosition = -bounds.center / width;
                child.localScale /= width;
                byte[] png = Draw(renderers, pair.Key);
                if (!PrefabUtility.SaveAsPrefabAsset(root, Models + "/" + pair.Key + ".prefab"))
                    throw new Exception("Could not save visual prefab");
                string file = Images + "/" + pair.Key + ".png";
                File.WriteAllBytes(file, png);
                AssetDatabase.ImportAsset(file, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(file);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                if (!AssetDatabase.LoadAssetAtPath<Sprite>(file)) throw new Exception("Sprite import failed");
                complete.Add(pair.Key);
            }
            catch (Exception ex) { Debug.LogError(pair.Value[0] + " — " + ex.Message); }
            finally { Object.DestroyImmediate(root); }
        }
        foreach (var item in new HashSet<ItemType>(names.Values))
            if ((!only.HasValue || only.Value == item) && item != ItemType.Sand && !complete.Contains(item) && (ItemInfo.Shape(item) == item || only.HasValue)) Debug.LogWarning("Missing prefab bake for " + item);
        Debug.Log("Generated " + complete.Count + " transparent PNGs and matching visual prefabs.");
    }

    static void Copy(Transform source, Transform parent, bool first)
    {
        if (!first && !source.gameObject.activeSelf) return;
        if (source.name == "Embers") return;
        var go = new GameObject(source.name);
        go.transform.SetParent(parent, false);
        if (!first)
        {
            go.transform.localPosition = source.localPosition;
            go.transform.localRotation = source.localRotation;
        }
        go.transform.localScale = source.localScale;
        var r = source.GetComponent<MeshRenderer>();
        var f = source.GetComponent<MeshFilter>();
        if (r && r.enabled && f && f.sharedMesh)
        {
            go.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
        }
        foreach (Transform c in source) Copy(c, go.transform, false);
    }

    static byte[] Draw(MeshRenderer[] renderers, ItemType kind)
    {
        var view = new Vector3(-.66f, .52f, 1f).normalized;
        var axes = Quaternion.Inverse(Quaternion.LookRotation(-view, Vector3.up));
        var light = new Vector3(.3f, .85f, .72f).normalized;
        var vertices = new List<Vector3[]>();
        Vector3 lo = Vector3.one * 999, hi = -lo;
        foreach (var r in renderers)
        {
            var points = r.GetComponent<MeshFilter>().sharedMesh.vertices;
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = axes * r.transform.TransformPoint(points[i]);
                lo = Vector3.Min(lo, points[i]); hi = Vector3.Max(hi, points[i]);
            }
            vertices.Add(points);
        }
        float scale = Size * .9f / Mathf.Max(hi.x - lo.x, hi.y - lo.y);
        var centre = (lo + hi) * .5f;
        var depth = new float[Size * Size];
        var pixels = new Color32[depth.Length];
        for (int i = 0; i < depth.Length; i++) depth[i] = float.PositiveInfinity;
        for (int k = 0; k < renderers.Length; k++)
        {
            var r = renderers[k];
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            var mats = r.sharedMaterials;
            var v = vertices[k];
            for (int i = 0; i < v.Length; i++) v[i] = (v[i] - centre) * scale + new Vector3(Size / 2, Size / 2, 0);
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var mat = mats.Length == 0 ? null : mats[Mathf.Min(sub, mats.Length - 1)];
                Color tint = ItemInfo.GetColor(kind);
                if (mat && mat.HasProperty("_BaseColor")) tint = mat.GetColor("_BaseColor");
                else if (mat && mat.HasProperty("_Color")) tint = mat.color;
                if (kind == ItemType.GlassBlock) tint.a = Mathf.Clamp(tint.a, .44f, .78f);
                if (tint.a <= .01f) continue;
                int[] indices = mesh.GetTriangles(sub);
                for (int j = 0; j < indices.Length; j += 3)
                {
                    var a = v[indices[j]]; var b = v[indices[j + 1]]; var c = v[indices[j + 2]];
                    var cross = Vector3.Cross(b - a, c - a);
                    if (Mathf.Abs(cross.z) < .0001f) continue;
                    var normal = Quaternion.Inverse(axes) * cross.normalized;
                    if (Vector3.Dot(normal, view) < 0) normal = -normal;
                    float shade = .62f + .56f * Mathf.Max(0, Vector3.Dot(normal, light));
                    Color color = tint * shade;
                    color.a = tint.a;
                    Raster(a, b, c, cross.z, color, depth, pixels);
                }
            }
        }
        var image = new Texture2D(Size / 2, Size / 2, TextureFormat.RGBA32, false);
        try
        {
            int visible = 0;
            for (int y = 0; y < Size; y += 2)
                for (int x = 0; x < Size; x += 2)
                {
                    Color mix = Color.clear;
                    for (int i = 0; i < 4; i++)
                    {
                        Color p = pixels[(y + i / 2) * Size + x + i % 2];
                        mix += new Color(p.r * p.a, p.g * p.a, p.b * p.a, p.a);
                    }
                    if (mix.a > 0)
                    {
                        visible++;
                        mix = new Color(mix.r / mix.a, mix.g / mix.a, mix.b / mix.a, mix.a * .25f);
                    }
                    image.SetPixel(x / 2, y / 2, mix);
                }
            if (visible == 0) throw new Exception("No visible pixels");
            image.Apply();
            return image.EncodeToPNG();
        }
        finally { Object.DestroyImmediate(image); }
    }

    static void Raster(Vector3 a, Vector3 b, Vector3 c, float area, Color32 tint, float[] depth, Color32[] pixels)
    {
        var min = Vector3.Min(a, Vector3.Min(b, c));
        var max = Vector3.Max(a, Vector3.Max(b, c));
        for (int y = Mathf.Max(0, (int)min.y); y <= max.y && y < Size; y++)
            for (int x = Mathf.Max(0, (int)min.x); x <= max.x && x < Size; x++)
            {
                float dx = x + .5f - a.x, dy = y + .5f - a.y;
                float u = (dx * (c.y - a.y) - dy * (c.x - a.x)) / area;
                float v = ((b.x - a.x) * dy - (b.y - a.y) * dx) / area;
                if (u < -.00001f || v < -.00001f || u + v > 1.00001f) continue;
                float z = a.z + u * (b.z - a.z) + v * (c.z - a.z);
                int index = y * Size + x;
                if (z >= depth[index]) continue;
                depth[index] = z;
                pixels[index] = tint;
            }
    }
}
