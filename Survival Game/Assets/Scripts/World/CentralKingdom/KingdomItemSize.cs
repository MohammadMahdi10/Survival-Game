#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;
using System.Text.RegularExpressions;

public static class KingdomItemSize
{
    [MenuItem("Tools/Central Kingdom/Make Special Item 1x1")]
    private static void Resize()
    {
        if(Application.isPlaying){ Debug.LogWarning("Exit Play Mode first."); return; }
        string file=null;
        foreach(var id in AssetDatabase.FindAssets("ItemShapes t:MonoScript",new[]{"Assets"}))
        {
            string path=AssetDatabase.GUIDToAssetPath(id);
            if(Path.GetFileName(path)!="ItemShapes.cs") continue;
            if(file!=null){ Debug.LogError("Multiple ItemShapes.cs files. No changes made.");return; }
            file=path;
        }
        if(file==null){Debug.LogError("Cannot locate ItemShapes.cs.");return;}
        var original=File.ReadAllBytes(file);
        string source=System.Text.Encoding.UTF8.GetString(original);
        var pattern=new Regex(@"(\[\s*ItemType\.SpecialItem\s*\]\s*=\s*new\s*(?:Vector2Int\s*)?\[\s*\]\s*\{)\s*(?:V\s*\(\s*\d+\s*,\s*\d+\s*\)\s*,?\s*)+\}");
        if(pattern.Matches(source).Count!=1)
        {
            Debug.LogError("Could not identify one SpecialItem shape. Edit its shapes entry in ItemShapes.cs manually. Nothing was changed.");
            return;
        }
        string output=pattern.Replace(source,"$1 V(0, 0) }");
        if(output==source){Debug.Log("SpecialItem is already 1x1.");return;}
        string backup="Library/KingdomItemShapes-"+System.Guid.NewGuid().ToString("N")+".bak";
        File.WriteAllBytes(backup,original);
        File.WriteAllBytes(file,System.Text.Encoding.UTF8.GetBytes(output));
        Debug.Log("SpecialItem now occupies one cell. Backup saved at "+backup);
        AssetDatabase.ImportAsset(file);
    }
}
#endif
