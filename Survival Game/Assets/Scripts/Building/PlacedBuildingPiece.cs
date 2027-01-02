using UnityEngine;

public sealed class PlacedBuildingPiece : MonoBehaviour
{
    public ItemType Kind { get; private set; }

    public bool Thin =>
        ItemInfo.Shape(Kind) == ItemType.WoodWall ||
        ItemInfo.Shape(Kind) == ItemType.WoodDoor;

    public bool IsDoor => ItemInfo.Shape(Kind) == ItemType.WoodDoor;

    public float Height => IsDoor ? 2f : 1f;

    public Vector3 Centre => transform.position;

    private Transform hinge;

    private bool open;
    private Quaternion closedRotation;
    private Quaternion targetRotation;

    private Vector3 panelOffset;
    private PlacedBuildingPiece pairedDoor;

    private const float DoorSpeed = 650f;

    public Vector3 PanelCentre =>
        hinge ? hinge.TransformPoint(panelOffset) : Centre;

    public Vector3 PanelNormal =>
        hinge ? hinge.forward : transform.forward;

    public void Setup(ItemType kind)
    {
        Kind = kind;
        enabled = false;

        if (!IsDoor) return;

        hinge = transform.Find("Hinge");

        if (!hinge)
        {
            Debug.LogError("Door is missing its Hinge.", this);
            return;
        }

        closedRotation = hinge.localRotation;
        targetRotation = closedRotation;

        panelOffset = hinge.InverseTransformPoint(Centre);

        open = false;
    }

    public bool TryPairWith(PlacedBuildingPiece other)
    {
        if (!other || other == this) return false;

        if (!IsDoor || !other.IsDoor) return false;

        if (!hinge || !other.hinge) return false;

        if (pairedDoor || other.pairedDoor) return false;

        if (open || other.open || enabled || other.enabled)
            return false;

        Vector3 difference = other.Centre - Centre;

        if (Mathf.Abs(difference.y) > 0.05f)
            return false;

        float alignment = Mathf.Abs(
            Vector3.Dot(
                transform.forward,
                other.transform.forward
            )
        );

        if (alignment < 0.99f)
            return false;

        float sideways = Vector3.Dot(
            difference,
            transform.right
        );

        float depth = Vector3.Dot(
            difference,
            transform.forward
        );

        if (Mathf.Abs(Mathf.Abs(sideways) - 1f) > 0.05f)
            return false;

        if (Mathf.Abs(depth) > 0.05f)
            return false;

        pairedDoor = other;
        other.pairedDoor = this;

        SetOutsideHinge(other.Centre);
        other.SetOutsideHinge(Centre);

        return true;
    }

    private void SetOutsideHinge(Vector3 neighbourCentre)
    {
        Vector3 towardsNeighbour =
            neighbourCentre - Centre;

        Vector3 towardsHinge =
            hinge.position - Centre;

        if (Vector3.Dot(towardsNeighbour, towardsHinge) > 0f)
        {
            transform.Rotate(
                0f,
                180f,
                0f,
                Space.Self
            );
        }

        closedRotation = hinge.localRotation;
        targetRotation = closedRotation;

        panelOffset = hinge.InverseTransformPoint(Centre);
    }

    private void OnDestroy()
    {
        if (pairedDoor)
            pairedDoor.pairedDoor = null;
    }

    public void Toggle(Vector3 eye) => TryToggle(eye);

    public bool TryToggle(Vector3 eye)
    {
        if (!hinge) return false;

        float playerSide =
            Mathf.Sign(transform.InverseTransformPoint(eye).z);

        float hingeSide =
            Mathf.Sign(panelOffset.x);

        float angle = 90f * playerSide * hingeSide;

        Quaternion desired = open
            ? closedRotation
            : closedRotation * Quaternion.Euler(0f, angle, 0f);

        if (!Clear(desired))
        {
            desired = closedRotation *
                Quaternion.Euler(0f, -angle, 0f);

            if (open || !Clear(desired))
            {
                PromptUI.Show("Door blocked");
                return false;
            }
        }

        open = !open;
        targetRotation = desired;

        enabled = true;
        return true;
    }

    private bool Clear(Quaternion destination)
    {
        for (int i = 1; i <= 9; i++)
        {
            Quaternion rotation = transform.rotation *
                Quaternion.Slerp(
                    hinge.localRotation,
                    destination,
                    i / 9f
                );

            Vector3 centre = hinge.position +
                rotation * Vector3.Scale(panelOffset, hinge.lossyScale);

            Collider[] obstacles = Physics.OverlapBox(
                centre + Vector3.up * 0.045f,
                new Vector3(0.405f, 0.925f, 0.061f),
                rotation,
                ~0,
                QueryTriggerInteraction.Ignore
            );

            foreach (Collider obstacle in obstacles)
            {
                if (obstacle.transform.IsChildOf(transform))
                    continue;

                if (pairedDoor &&
                    obstacle.transform.IsChildOf(pairedDoor.transform))
                    continue;

                Debug.LogWarning(
                    $"DOOR BLOCKED BY: {obstacle.gameObject.name} | " +
                    $"Collider: {obstacle.GetType().Name} | " +
                    $"Layer: {LayerMask.LayerToName(obstacle.gameObject.layer)} | " +
                    $"Root: {obstacle.transform.root.name} | " +
                    $"Paired: {pairedDoor != null}",
                    obstacle
                );

                return false;
            }
        }

        return true;
    }

    private void Update()
    {
        if (!hinge)
        {
            enabled = false;
            return;
        }

        hinge.localRotation = Quaternion.RotateTowards(
            hinge.localRotation,
            targetRotation,
            DoorSpeed * Time.deltaTime
        );

        if (Quaternion.Angle(
            hinge.localRotation,
            targetRotation) < 0.01f)
        {
            hinge.localRotation = targetRotation;
            enabled = false;
        }
    }
}
