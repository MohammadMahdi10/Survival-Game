using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

public static class AddChildColliders {
    [MenuItem("Tools/Add Colliders To Children")]
    private static void AddColliders() {
        foreach (GameObject selected in Selection.gameObjects) {
            foreach (MeshFilter filter in selected.GetComponentsInChildren<MeshFilter>(true)) {
                if (filter.sharedMesh == null || filter.GetComponent<Collider>() != null)
                    continue;

                MeshCollider collider = Undo.AddComponent<MeshCollider>(filter.gameObject);
                collider.sharedMesh = filter.sharedMesh;
            }
        }
    }
}
