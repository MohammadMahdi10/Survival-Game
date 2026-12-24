using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

public static class NightmareBuilder
{
    private const string Path="Assets/KingdomDragon";
    private static string Key(string s)=>s.Replace(" ","").Replace("_","").ToLowerInvariant();
    [MenuItem("Tools/Central Kingdom/Build Nightmare Dragon")]
    private static void Build()
    {
        GameObject source=Selection.activeObject as GameObject;
        if(Application.isPlaying || !source || !PrefabUtility.IsPartOfPrefabAsset(source)
            || source.transform.parent || !source.TryGetComponent(out Animator animator) ||
            !(animator.runtimeAnimatorController is AnimatorController original))
        { Debug.LogError("Exit Play Mode and select the Albino prefab in Project under Prefab/DragonNightmare.");return; }
        if(original.layers.Length!=1 || original.layers[0].name!="Base Layer")
        { Debug.LogError("Select the original NightmareCTRL prefab with one Base Layer.");return; }
        string[] needed={"Idle","Scream","Run","Basic Attack","Claw Attack","Horn Attack"};
        var found=new HashSet<string>();
        foreach(var node in original.layers[0].stateMachine.states)
            if(node.state.motion) found.Add(Key(node.state.name));
        foreach(string state in needed)
            if(!found.Contains(Key(state)))
            { Debug.LogError("Missing Nightmare state or motion: "+state+". Select DragonNightmare/Albino.",original);return; }
        if(!AssetDatabase.IsValidFolder(Path)) AssetDatabase.CreateFolder("Assets","KingdomDragon");
        string controllerPath=AssetDatabase.GenerateUniqueAssetPath(Path+"/NightmareBattle.controller");
        if(!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original),controllerPath))
        { Debug.LogError("Could not copy NightmareCTRL.");return; }
        var copy=AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        var machine=copy.layers[0].stateMachine;
        foreach(var tr in machine.anyStateTransitions) machine.RemoveAnyStateTransition(tr);
        foreach(var tr in machine.entryTransitions) machine.RemoveEntryTransition(tr);
        foreach(var node in machine.states)
        {
            var state=node.state;
            foreach(var tr in state.transitions) state.RemoveTransition(tr);
            foreach(string name in needed) if(Key(state.name)==Key(name)) state.name=name;
            if(state.name=="Idle") machine.defaultState=state;
            EditorUtility.SetDirty(state);
        }
        EditorUtility.SetDirty(machine); EditorUtility.SetDirty(copy);
        AssetDatabase.SaveAssets();
        var root=new GameObject("NightmareDragon");
        try
        {
            var child=(GameObject)PrefabUtility.InstantiatePrefab(source,root.transform);
            child.transform.localPosition=Vector3.zero;
            child.transform.localRotation=Quaternion.identity;
            child.SetActive(true);
            Animator model=child.GetComponent<Animator>();
            model.runtimeAnimatorController=copy;
            model.applyRootMotion=false;
            model.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            PrefabUtility.RecordPrefabInstancePropertyModifications(model);
            var agent=root.AddComponent<NavMeshAgent>();
            agent.radius=1.25f; agent.height=3.5f;agent.speed=5.5f;agent.acceleration=18;
            var body=root.AddComponent<CapsuleCollider>();
            body.radius=1.5f; body.height=3.6f;body.center=Vector3.up*1.8f;
            var hp=root.AddComponent<EnemyHealth>();
            var data=new SerializedObject(hp);
            var maximum=data.FindProperty("maxHealth");
            if(maximum!=null && maximum.propertyType==SerializedPropertyType.Float) maximum.floatValue=1000;
            foreach(string field in new[]{"isMiniBoss","isFinalBoss","dropsItem"})
            {
                var prop=data.FindProperty(field);
                if(prop!=null && prop.propertyType==SerializedPropertyType.Boolean) prop.boolValue=false;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            var combat=root.AddComponent<NightmareCombat>(); combat.model=model;
            string output=AssetDatabase.GenerateUniqueAssetPath(Path+"/NightmareDragon.prefab");
            GameObject result=PrefabUtility.SaveAsPrefabAsset(root,output);
            if(!result){Debug.LogError("Failed to save dragon prefab.");return;}
            Selection.activeObject=result;
            EditorGUIUtility.PingObject(result);
            Debug.Log("Built "+output+". Test on an active NavMesh. Check feet, body collider and attack reach.",result);
        }
        finally { Object.DestroyImmediate(root); }
    }
}
