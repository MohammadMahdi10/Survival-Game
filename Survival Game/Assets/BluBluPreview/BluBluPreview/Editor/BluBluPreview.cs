#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

internal static class BluBluPreview
{
    const string Root = "Assets/Plains/BluBlu Games/Low Poly Forest Mini Pack/Materials";
    const string Preview = "Plains/BluBlu Built-in Preview";
    static string Backup => Path.Combine(Application.dataPath, "..", "BluBluMaterialBackups");

    [MenuItem("Tools/BluBlu/Convert All Materials")]
    static void ConvertAll() => Run(false);

    [MenuItem("Tools/BluBlu/Restore Original Materials")]
    static void Restore() => Run(true);

    static void Run(bool restore)
    {
        string folder = Root;
        if (!AssetDatabase.IsValidFolder(folder))
        {
            folder = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (string.IsNullOrEmpty(folder) || !folder.StartsWith("Assets/") ||
                !folder.EndsWith("/Low Poly Forest Mini Pack/Materials") ||
                !AssetDatabase.IsValidFolder(folder))
            {
                EditorUtility.DisplayDialog("BluBlu", "Select the Low Poly Forest Mini Pack/Materials folder in Project and try again.", "OK");
                return;
            }
        }
        Shader shader = Shader.Find(Preview);
        if (!restore && (GraphicsSettings.currentRenderPipeline != null || !shader ||
                         !shader.isSupported || ShaderUtil.ShaderHasError(shader)))
        {
            Debug.LogError("BluBlu requires the Built-in pipeline and the included Forest.shader. Check Console for shader errors.");
            return;
        }
        var paths = AssetDatabase.FindAssets("t:Material", new[]{folder})
            .Select(g => AssetDatabase.GUIDToAssetPath(g))
            .Where(p => p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)).Distinct().ToArray();
        string action = restore ? "Restore" : "Convert";
        if (paths.Length == 0) { Debug.LogWarning("No .mat files in " + folder); return; }
        if (!EditorUtility.DisplayDialog("BluBlu", action + " materials in " + folder +
            "?\n" + paths.Length + " files found.\n" +
            (restore ? "Restoring replaces edits since the first backup." :
            "Originals are backed up once in BluBluMaterialBackups beside Assets. All uses of these materials will update."),
            action, "Cancel")) return;
        Directory.CreateDirectory(Backup);
        int done = 0, skipped = 0, failed = 0;
        foreach (string path in paths)
        {
            try
            {
                string original = Path.Combine(Backup, AssetDatabase.AssetPathToGUID(path) + ".mat");
                if (restore)
                {
                    if (!File.Exists(original)) { skipped++; continue; }
                    File.Copy(original, path, true);
                }
                else
                {
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!mat) throw new Exception("Cannot load material");
                    if (mat.shader == shader) { skipped++; continue; }
                    AssetDatabase.SaveAssetIfDirty(mat);
                    if (!File.Exists(original)) File.Copy(path, original);
                    Apply(mat, shader);
                    EditorUtility.SetDirty(mat);
                    AssetDatabase.SaveAssetIfDirty(mat);
                }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                done++;
            }
            catch (Exception ex) { failed++; Debug.LogError(path + " — " + ex.Message); }
        }
        EditorApplication.RepaintProjectWindow();
        EditorUtility.DisplayDialog("BluBlu", $"Updated {done}, skipped {skipped}, failed {failed}. Check Console for warnings.", "OK");
    }

    static string Key(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "");
    static bool Has(string s, string pattern) => Regex.IsMatch(s, pattern);

    static void Apply(Material mat, Shader shader)
    {
        var data = new SerializedObject(mat);
        string id = Key(mat.name);
        bool leaves = Has(id, "bush|leaf|leav|foliage|grass|willow|pine|cobweb|thorn");
        Texture2D albedo = null;
        Vector2 scale = Vector2.one, offset = Vector2.zero;
        Color tint = Color.white;
        int best = -1, bestColor = 0;
        bool vertex = false;

        // Read saved properties even if Shader Graph cannot compile.
        var textures = data.FindProperty("m_SavedProperties.m_TexEnvs");
        for (int i = 0; textures != null && i < textures.arraySize; i++)
        {
            var pair = textures.GetArrayElementAtIndex(i);
            var prop = pair.FindPropertyRelative("second");
            var tex = prop.FindPropertyRelative("m_Texture").objectReferenceValue as Texture2D;
            if (!tex) continue;
            string name = Key(pair.FindPropertyRelative("first").stringValue);
            string label = Key(tex.name);
            if (Has(name, "normal|bump|mask|emiss|metal|rough|noise|occlusion|height|wind|smooth|opacity")) continue;
            int rank = Has(name, "basematerial|basecolor|basemap|albedo|diffuse|maintex") ? 10 :
                Has(label, "albedo|basecolor|diffuse|palette|atlas") ? 6 : 1;
            if (rank <= best) continue;
            best = rank;
            albedo = tex;
            scale = prop.FindPropertyRelative("m_Scale").vector2Value;
            offset = prop.FindPropertyRelative("m_Offset").vector2Value;
        }
        var colors = data.FindProperty("m_SavedProperties.m_Colors");
        for (int i = 0; colors != null && i < colors.arraySize; i++)
        {
            var pair = colors.GetArrayElementAtIndex(i);
            string name = Key(pair.FindPropertyRelative("first").stringValue);
            if (Has(name, "emiss|specular|shadow|rim|wind|outline")) continue;
            int rank = Has(name, "leafcolou?rtint") ? 5 : Has(name,"basecolou?r|tint") ? 4 :
                Has(name,"colou?r") ? 2 : 0;
            if (rank <= bestColor) continue;
            bestColor = rank;
            tint = pair.FindPropertyRelative("second").colorValue;
        }
        var floats = data.FindProperty("m_SavedProperties.m_Floats");
        for (int i = 0; floats != null && i < floats.arraySize; i++)
        {
            var pair = floats.GetArrayElementAtIndex(i);
            if (Has(Key(pair.FindPropertyRelative("first").stringValue),"showvertexcolou?r|usevertexcolou?r"))
                vertex = pair.FindPropertyRelative("second").floatValue > .5f;
        }
        if (!albedo)
        {
            if (bestColor == 0 && !vertex)
                tint = Has(id,"water") ? new Color(.25f,.63f,.78f) :
                    Has(id,"bark|bridge") ? new Color(.46f,.31f,.2f) :
                    leaves ? new Color(.38f,.62f,.28f) : new Color(.66f,.65f,.61f);
            Debug.LogWarning("BluBlu preview — no base texture identified for " + mat.name + ". Using colour only.", mat);
        }
        tint.a = 1f;
        mat.shader = shader;
        mat.shaderKeywords = Array.Empty<string>();
        mat.renderQueue = -1;
        mat.SetTexture("_MainTex", albedo);
        mat.SetTextureScale("_MainTex", scale);
        mat.SetTextureOffset("_MainTex", offset);
        mat.SetColor("_Color", tint);
        mat.SetFloat("_Cutoff", leaves && albedo ? .35f : 0f);
        mat.SetFloat("_UseVertex", vertex ? 1f : 0f);
    }
}
#endif
