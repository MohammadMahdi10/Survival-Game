#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class KingdomWallGrounder : EditorWindow
{
    private sealed class Piece
    {
        public Transform item;
        public float gap;
        public bool apply;
    }
    private readonly List<Piece> pieces = new List<Piece>();
    private Transform root;
    private float floorOffset;
    private float sink = .08f;
    private bool children = true;
    private Vector2 scroll;
    private string info = "";

    [MenuItem("Tools/Central Kingdom/Ground Wall Sections")]
    private static void Open() => GetWindow<KingdomWallGrounder>("Wall Grounding");

    private void OnGUI()
    {
        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (Application.isPlaying || stage == null)
        {
            EditorGUILayout.HelpBox("Exit Play Mode and open the CentralKingdom prefab.", MessageType.Info);
            return;
        }
        if (root != stage.prefabContentsRoot.transform)
        {
            root = stage.prefabContentsRoot.transform;
            pieces.Clear();
            info = "";
        }
        EditorGUI.BeginChangeCheck();
        children = EditorGUILayout.ToggleLeft("Each direct child is a separate section", children);
        floorOffset = EditorGUILayout.FloatField("Floor Offset", floorOffset);
        sink = Mathf.Clamp(EditorGUILayout.FloatField("Embed by", sink), 0, 1);
        if (EditorGUI.EndChangeCheck()) { pieces.Clear(); info = ""; }
        EditorGUILayout.HelpBox(children ?
            "Select wall folders whose immediate children are complete wall or tower sections." :
            "Select one or more complete wall or tower roots. All children move with their root.", MessageType.Info);
        if (GUILayout.Button("Preview selected")) Scan();
        EditorGUILayout.LabelField(info, EditorStyles.wordWrappedLabel);
        if (pieces.Count == 0) return;
        EditorGUILayout.LabelField("Uncheck elevated parts such as arches and banners.", EditorStyles.wordWrappedLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (var p in pieces)
        {
            if (!p.item) continue;
            EditorGUILayout.BeginHorizontal();
            p.apply = EditorGUILayout.Toggle(p.apply, GUILayout.Width(20));
            if (GUILayout.Button(p.item.name, EditorStyles.miniButton))
                EditorGUIUtility.PingObject(p.item.gameObject);
            GUILayout.Label($"Lower {p.gap + sink:F2}", GUILayout.Width(94));
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
        if (GUILayout.Button("Ground checked sections")) ApplyChanges();
    }

    private void Scan()
    {
        pieces.Clear();
        var cache = new Dictionary<Mesh, Vector3[]>();
        int skipped = 0;
        foreach (Transform group in Selection.GetTransforms(SelectionMode.TopLevel | SelectionMode.Editable))
        {
            if (group == root || !group.IsChildOf(root)) continue;
            if (children)
            {
                foreach (Transform child in group)
                    if (!Inspect(child, cache)) skipped++;
            }
            else if (!Inspect(group, cache)) skipped++;
        }
        info = $"{pieces.Count} floating sections. {skipped} skipped. Already grounded sections stay in place.";
    }

    private bool Inspect(Transform item, Dictionary<Mesh, Vector3[]> cache)
    {
        if (!item.gameObject.activeInHierarchy || item.GetComponentInParent<Rigidbody>() ||
            item.GetComponentInChildren<Rigidbody>() || item.GetComponentInChildren<Animator>()) return false;
        if (!Gap(item, cache, out float gap)) return false;
        if (gap > .005f) pieces.Add(new Piece {item=item, gap=gap, apply=true});
        return true;
    }

    private bool Gap(Transform item, Dictionary<Mesh, Vector3[]> cache, out float gap)
    {
        gap = 0;
        float bottom = float.PositiveInfinity;
        foreach (var f in item.GetComponentsInChildren<MeshFilter>())
        {
            Mesh mesh = f.sharedMesh;
            if (!mesh || !f.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled) continue;
            if (!cache.TryGetValue(mesh, out Vector3[] points))
            {
                try { points = mesh.vertices; }
                catch (UnityException) { points = null; }
                cache.Add(mesh, points);
            }
            if (points == null || points.Length == 0)
            {
                Debug.LogWarning("Skipped section with unreadable mesh " + mesh.name, item);
                return false;
            }
            Matrix4x4 m = f.transform.localToWorldMatrix;
            foreach (var v in points)
                bottom = Mathf.Min(bottom, m.m10*v.x + m.m11*v.y + m.m12*v.z + m.m13);
        }
        gap = bottom - (root.position.y + floorOffset);
        return !float.IsInfinity(gap) && !float.IsNaN(gap);
    }

    private void ApplyChanges()
    {
        var cache = new Dictionary<Mesh, Vector3[]>();
        Undo.IncrementCurrentGroup();
        int id = Undo.GetCurrentGroup();
        const string label = "Ground kingdom wall sections";
        Undo.SetCurrentGroupName(label);
        int count = 0;
        foreach (var p in pieces)
        {
            if (!p.apply || !p.item || !p.item.IsChildOf(root)) continue;
            if (!Gap(p.item, cache, out float gap) || gap <= .005f || Mathf.Abs(gap-p.gap) > .005f) continue;
            Undo.RecordObject(p.item, label);
            p.item.position -= Vector3.up * (gap + sink);
            if (PrefabUtility.IsPartOfPrefabInstance(p.item))
                PrefabUtility.RecordPrefabInstancePropertyModifications(p.item);
            count++;
        }
        Undo.CollapseUndoOperations(id);
        if (count > 0) EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        SceneView.RepaintAll();
        pieces.Clear();
        info = $"Moved {count} sections. Check the bases and gate before saving. Ctrl+Z undoes this batch.";
    }
}
#endif
