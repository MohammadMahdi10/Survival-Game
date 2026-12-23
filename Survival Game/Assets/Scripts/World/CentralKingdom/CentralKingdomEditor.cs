using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(CentralKingdom))]
public class CentralKingdomEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        using(new EditorGUI.DisabledScope(Application.isPlaying))
        {
            if(GUILayout.Button("Measure and Reserve")) Reserve((CentralKingdom)target);
        }
        float radius=serializedObject.FindProperty("radius").floatValue;
        if(radius>0) EditorGUILayout.LabelField("Measured wall radius",radius.ToString("F1"));
    }

    private static void Reserve(CentralKingdom k)
    {
        var world=k.GetComponent<ProceduralBiomeGenerator>();
        var streamer=new SerializedObject(k.GetComponent<ProceduralTerrainStreamer>());
        var spawner=streamer.FindProperty("treeSpawner")?.objectReferenceValue;
        if(!spawner) spawner=world.EnvironmentSpawner;
        if(!spawner || !world.CrashSpawn || !k.kingdomPrefab || !PrefabUtility.IsPartOfPrefabAsset(k.kingdomPrefab)
            || k.kingdomPrefab.transform.parent)
        {
            Debug.LogError("Assign the root prefab from Project and check the environment and crash references.",k);
            return;
        }
        var points=new List<Vector3>();
        Transform root=k.kingdomPrefab.transform;
        foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if(!f.sharedMesh || !f.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled) continue;
            bool skip=false;
            for(Transform t=f.transform;t!=root;t=t.parent)
                if(!t.gameObject.activeSelf || t.name=="FinalBossArena") skip=true;
            if(skip) continue;
            Bounds b=f.sharedMesh.bounds;
            for(int i=0;i<8;i++)
            {
                Vector3 corner=new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z);
                points.Add(f.transform.TransformPoint(corner)-root.position);
            }
        }
        if(points.Count==0) { Debug.LogError("The prefab has no visible static meshes.",k); return; }
        Bounds bounds=new Bounds(points[0],Vector3.zero);
        foreach(var p in points) bounds.Encapsulate(p);
        Vector3 centre=bounds.center;
        centre.y=k.floorOffset;
        float radius=0;
        foreach(var p in points) radius=Mathf.Max(radius,new Vector2(p.x-centre.x,p.z-centre.z).magnitude);
        float flat=Mathf.Ceil(radius+k.padding+12f);
        if(radius<1 || flat>550)
        {
            Debug.LogError($"Measured clearing {flat} units. Check for a temporary plane, stray objects or wrong scale.",k);
            return;
        }
        var env=new SerializedObject(spawner);
        var exclusion=env.FindProperty("kingdomExclusionRadius");
        var crash=new SerializedObject(world.CrashSpawn);
        var min=crash.FindProperty("minimumRadius");
        var max=crash.FindProperty("maximumRadius");
        float clearance=flat+Mathf.Max(60f,crash.FindProperty("playerDistanceFromSpaceship")?.floatValue??0f,
            crash.FindProperty("spaceshipFootprintRadius")?.floatValue??0f);
        if(exclusion==null || min==null || max==null || max.floatValue<=clearance)
        {
            Debug.LogError("Check kingdomExclusionRadius on the spawner and minimumRadius / maximumRadius on Crash Spawn. No settings changed.",k);
            return;
        }
        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Reserve central kingdom");
        var data=new SerializedObject(k);
        data.FindProperty("groundOffset").vector3Value=centre;
        data.FindProperty("radius").floatValue=radius;
        data.FindProperty("measuredPrefab").objectReferenceValue=k.kingdomPrefab;
        data.ApplyModifiedProperties();
        var biome=new SerializedObject(world);
        var flatProp=biome.FindProperty("kingdomRadius");
        flatProp.floatValue=Mathf.Max(flatProp.floatValue,flat);
        biome.ApplyModifiedProperties();
        exclusion.floatValue=Mathf.Max(exclusion.floatValue,flat+10f);
        env.ApplyModifiedProperties();
        min.floatValue=Mathf.Max(min.floatValue,clearance);
        crash.ApplyModifiedProperties();
        Undo.CollapseUndoOperations(group);
        Debug.Log($"Kingdom measured radius {radius:F1}, flat radius {world.kingdomRadius:F0}. Save the world scene.",k);
    }

    [MenuItem("Tools/Central Kingdom/Ground selected items and add missing colliders")]
    private static void Prepare()
    {
        var stage=PrefabStageUtility.GetCurrentPrefabStage();
        if(Application.isPlaying || stage==null)
        {
            Debug.LogWarning("Open the kingdom prefab in Prefab Mode and select individual prop or building roots.");
            return;
        }
        var root=stage.prefabContentsRoot.transform;
        var items=Selection.GetTransforms(SelectionMode.TopLevel|SelectionMode.Editable);
        int moved=0, added=0;
        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Prepare kingdom objects");
        foreach(Transform item in items)
        {
            if(item==root || !item.IsChildOf(root) || item.GetComponentInParent<Rigidbody>()) continue;
            float bottom=float.PositiveInfinity;
            foreach(var f in item.GetComponentsInChildren<MeshFilter>())
            {
                if(!f.sharedMesh || !f.TryGetComponent(out MeshRenderer r) || !r.enabled ||
                    f.GetComponentInParent<Rigidbody>()) continue;
                bottom=Mathf.Min(bottom,r.bounds.min.y);
                bool solid=false;
                foreach(var col in f.GetComponents<Collider>())
                    if(col.enabled && !col.isTrigger) solid=true;
                if(solid) continue;
                var mesh=Undo.AddComponent<MeshCollider>(f.gameObject);
                if(mesh) { mesh.sharedMesh=f.sharedMesh; added++; }
            }
            float gap=bottom-root.position.y;
            if(float.IsInfinity(bottom) || gap<=.005f) continue;
            Undo.RecordObject(item,"Ground kingdom item");
            item.position-=Vector3.up*gap;
            if(PrefabUtility.IsPartOfPrefabInstance(item)) PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            moved++;
        }
        Undo.CollapseUndoOperations(group);
        Debug.Log($"Grounded {moved} selected roots to prefab Y=0 and added {added} colliders. Inspect before saving.");
    }
}
