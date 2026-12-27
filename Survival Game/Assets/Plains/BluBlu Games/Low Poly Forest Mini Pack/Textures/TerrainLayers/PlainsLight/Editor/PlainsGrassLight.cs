#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

public static class PlainsGrassLight
{
    [MenuItem("Tools/Plains/Lighten Selected Grass")]
    static void Lighten()
    {
        TerrainLayer layer = Selection.activeObject as TerrainLayer;
        if (!layer || !layer.diffuseTexture || layer.name.Replace(" ", "") != "PlainsGrass")
        {
            EditorUtility.DisplayDialog("Plains", "Select the duplicated PlainsGrass Terrain Layer in the Project window.", "OK");
            return;
        }
        Texture2D src = layer.diffuseTexture;
        if (src.name.StartsWith("PlainsMeadowLight"))
        {
            EditorUtility.DisplayDialog("Plains", "The lighter texture is already assigned. To start again, assign the original diffuse texture first.", "OK");
            return;
        }
        int w = src.width, h = src.height;
        var temp = RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        bool oldWrite = GL.sRGBWrite;
        var copy = new Texture2D(w,h,TextureFormat.RGBA32,false,false);
        string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(layer)).Replace('\\','/');
        string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/PlainsMeadowLight.png");
        try
        {
            GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Graphics.Blit(src,temp);
            RenderTexture.active = temp;
            copy.ReadPixels(new Rect(0,0,w,h),0,0,false);
            Color32[] pixels = copy.GetPixels32();
            long r=0,g=0,b=0;
            foreach (var p in pixels) { r+=p.r; g+=p.g; b+=p.b; }
            // Move halfway toward meadow green, preserving the original pixel variations.
            int dr = Mathf.Max(0,Mathf.RoundToInt((145f - (float)r/pixels.Length)*.5f));
            int dg = Mathf.Max(0,Mathf.RoundToInt((188f - (float)g/pixels.Length)*.5f));
            int db = Mathf.Max(0,Mathf.RoundToInt((89f - (float)b/pixels.Length)*.5f));
            for (int i=0;i<pixels.Length;i++)
            {
                Color32 p = pixels[i];
                pixels[i] = new Color32((byte)Mathf.Min(255,p.r+dr),
                    (byte)Mathf.Min(255,p.g+dg),(byte)Mathf.Min(255,p.b+db),p.a);
            }
            copy.SetPixels32(pixels);
            copy.Apply(false,false);
            File.WriteAllBytes(path, copy.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            GL.sRGBWrite = oldWrite;
            RenderTexture.ReleaseTemporary(temp);
            Object.DestroyImmediate(copy);
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!importer) { Debug.LogError("Could not import " + path); return; }
        importer.sRGBTexture = true;
        importer.isReadable = true;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.mipmapEnabled = true;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = 4;
        importer.maxTextureSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(w,h)),32,16384);
        importer.SaveAndReimport();
        var result = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (!result) { Debug.LogError("Could not load " + path); return; }
        Undo.RecordObject(layer,"Lighten Plains grass");
        layer.diffuseTexture = result;
        EditorUtility.SetDirty(layer);
        AssetDatabase.SaveAssetIfDirty(layer);
        Debug.Log("Assigned " + path + " to PlainsGrass. Original texture: " + AssetDatabase.GetAssetPath(src), layer);
    }
}
#endif
