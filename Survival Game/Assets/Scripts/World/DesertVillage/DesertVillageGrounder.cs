#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DesertVillageGrounder
{
    private static readonly string[] Groups = { "Buildings", "Path", "Props", "Exterior", "Nature" };

    [MenuItem("Tools/Desert Village/Ground Floating Objects")]
    private static void Ground()
    {
        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (EditorApplication.isPlayingOrWillChangePlaymode || stage == null || !stage.prefabContentsRoot)
        {
            Debug.LogWarning("Exit Play Mode and double-click the DesertVillage prefab before grounding.");
            return;
        }
        Transform root = stage.prefabContentsRoot.transform;
        Transform floor = root.Find("DesertBossArena/ArenaCentre");
        if (!floor)
        {
            Debug.LogError("Missing DesertBossArena/ArenaCentre on the open prefab.", root);
            return;
        }

        var cache = new Dictionary<Mesh, Vector3[]>();
        int moved = 0, unchanged = 0, skipped = 0;
        Undo.IncrementCurrentGroup();
        int groupId = Undo.GetCurrentGroup();
        const string label = "Ground floating village objects";
        Undo.SetCurrentGroupName(label);

        try
        {
            foreach (string groupName in Groups)
            {
                Transform group = root.Find(groupName);
                if (!group) continue;
                foreach (Transform item in group)
                {
                    if (item.name.StartsWith("[Keep]", StringComparison.OrdinalIgnoreCase))
                    {
                        skipped++;
                        continue;
                    }
                    if (!Bottom(item, cache, out float bottom))
                    {
                        skipped++;
                        continue;
                    }
                    float clearance = groupName == "Path" ? 0.01f : 0f;
                    float gap = bottom - (floor.position.y + clearance);
                    if (gap <= 0.001f)
                    {
                        unchanged++;
                        continue;
                    }

                    Undo.RecordObject(item, label);
                    item.position -= Vector3.up * gap;
                    if (PrefabUtility.IsPartOfPrefabInstance(item))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(item);
                    moved++;
                }
            }
        }
        finally
        {
            Undo.CollapseUndoOperations(groupId);
            if (moved > 0) EditorSceneManager.MarkSceneDirty(stage.scene);
            SceneView.RepaintAll();
        }
        Debug.Log($"[Village] Grounded {moved}, already at or below floor {unchanged}, skipped {skipped}. Floor Y {floor.position.y:F3}.",root);
    }

    private static bool Bottom(Transform item, Dictionary<Mesh, Vector3[]> cache, out float bottom)
    {
        bottom = float.PositiveInfinity;
        foreach (MeshFilter filter in item.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!filter.sharedMesh || !filter.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled)
                continue;
            bool visible = true;
            for (Transform current = filter.transform; current != item; current = current.parent)
                if (!current.gameObject.activeSelf) { visible = false; break; }
            if (!visible) continue;

            Mesh mesh = filter.sharedMesh;
            if (!cache.TryGetValue(mesh, out Vector3[] points))
            {
                try { points = mesh.vertices; }
                catch (UnityException) { points = null; }
                cache.Add(mesh, points);
            }
            if (points == null || points.Length == 0)
            {
                Debug.LogWarning($"[Village] Skipped {item.name}. Could not read {mesh.name}.", item);
                return false;
            }

            Matrix4x4 m = filter.transform.localToWorldMatrix;
            foreach (Vector3 p in points)
            {
                float y = m.m10*p.x + m.m11*p.y + m.m12*p.z + m.m13;
                if (y < bottom) bottom = y;
            }
        }
        return !float.IsInfinity(bottom) && !float.IsNaN(bottom);
    }
}
#endif
