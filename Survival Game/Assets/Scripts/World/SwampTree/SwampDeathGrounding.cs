using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(200)]
public class SwampDeathGrounding : MonoBehaviour
{
    private Collider floor;
    private float floorY;
    private Animator animator;
    private NavMeshAgent agent;
    private SkinnedMeshRenderer skin;
    private Mesh pose;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private bool dying;
    private Vector3 anchor;

    public void Configure(Collider surface, float height)
    {
        floor = surface;
        floorY = height;
        animator = GetComponentInChildren<Animator>();
        agent = GetComponent<NavMeshAgent>();
        foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!renderer.sharedMesh || !renderer.enabled) continue;
            if (!skin || renderer.sharedMesh.vertexCount > skin.sharedMesh.vertexCount)
                skin = renderer;
        }
        if (!animator || !skin || !agent) enabled = false;
    }

    private void LateUpdate()
    {
        if (!animator || !skin || !agent || agent.enabled) return;
        if (!dying)
        {
            bool death = animator.GetCurrentAnimatorStateInfo(0).IsName("Death") ||
                (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName("Death"));
            if (!death) return;
            dying = true;
            anchor = transform.position;
            if (floor && floor.Raycast(new Ray(new Vector3(anchor.x, floorY + 0.5f, anchor.z),
                Vector3.down), out RaycastHit hit, 1f))
                floorY = hit.point.y;
            pose = new Mesh();
            pose.MarkDynamic();
        }

        skin.BakeMesh(pose, false);
        pose.GetVertices(vertices);
        if (vertices.Count == 0) return;
        var matrix = skin.transform.localToWorldMatrix;
        float lowest = float.PositiveInfinity;
        foreach (var v in vertices)
        {
            float y = matrix.m10 * v.x + matrix.m11 * v.y + matrix.m12 * v.z + matrix.m13;
            if (y < lowest) lowest = y;
        }
        float yPosition = transform.position.y + floorY - lowest;
        transform.position = new Vector3(anchor.x, yPosition, anchor.z);
    }

    private void OnDestroy()
    {
        if (pose) Destroy(pose);
    }
}
