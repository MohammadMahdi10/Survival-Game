using UnityEngine;

[DisallowMultipleComponent]
public sealed class RespawnAnchor : MonoBehaviour
{
    private static RespawnAnchor active;
    private static readonly Vector3[] sides =
    {
        Vector3.forward, Vector3.right, Vector3.back, Vector3.left
    };

    public void Activate()
    {
        if (active && active != this) active.ShowActive(false);
        active = this;
        ShowActive(true);
        PromptUI.Show("Respawn point set");
    }

    private void ShowActive(bool value)
    {
        var eye = transform.Find("CompassEye");
        if (eye) eye.gameObject.SetActive(value);
        var spark = transform.Find("Spark");
        if (spark) spark.gameObject.SetActive(value);
        var cross = transform.Find("Crosslight");
        if (cross) cross.gameObject.SetActive(value);
        var prism = transform.Find("Prism");
        if (!prism || !prism.TryGetComponent<MeshRenderer>(out var renderer)) return;
        if (value) renderer.SetPropertyBlock(null);
        else
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color",new Color(.14f,.26f,.3f));
            block.SetColor("_EmissionColor",Color.black);
            renderer.SetPropertyBlock(block);
        }
    }

    private void OnDisable()
    {
        if (active == this) active = null;
    }

    public static bool TryDestination(Transform player, out Vector3 destination)
    {
        destination = default;
        if (!active || !active.isActiveAndEnabled || !player) return false;
        Physics.SyncTransforms();
        var controller = player.GetComponent<CharacterController>();
        Vector3 scale = player.lossyScale;
        float radius = controller ? controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) : .35f;
        float height = controller ? Mathf.Max(2f * radius, controller.height * Mathf.Abs(scale.y)) : 1.9f;
        Vector3 center = controller ? player.TransformVector(controller.center) : Vector3.up * (height * .5f);
        var anchor = active.transform;
        Vector3 top = anchor.position + Vector3.up * .5f;

        bool Clear(Vector3 floor, out Vector3 point)
        {
            var feet = floor + Vector3.up * .08f;
            point = feet + Vector3.up * (height * .5f) - center;
            var low = feet + Vector3.up * radius;
            var high = feet + Vector3.up * (height - radius);
            foreach (var obstacle in Physics.OverlapCapsule(low, high, radius + .015f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (obstacle.transform.IsChildOf(player)) continue;
                return false;
            }
            return true;
        }

        if (Clear(top, out destination)) return true;
        foreach (var direction in sides)
        {
            Vector3 origin = top + anchor.rotation * direction * Mathf.Max(1f, .6f + radius) + Vector3.up * .45f;
            if (!Physics.Raycast(origin, Vector3.down, out var support, 1.85f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (support.normal.y < .82f || support.transform.IsChildOf(player)) continue;
            if (!(support.collider is TerrainCollider) && !support.collider.GetComponentInParent<PlacedBuildingPiece>()) continue;
            if (Clear(support.point, out destination)) return true;
        }
        destination = default;
        return false;
    }
}
