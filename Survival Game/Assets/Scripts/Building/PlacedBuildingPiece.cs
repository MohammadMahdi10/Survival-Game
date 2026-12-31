using UnityEngine;

public sealed class PlacedBuildingPiece : MonoBehaviour
{
    public ItemType Kind { get; private set; }
    public bool Thin => Kind == ItemType.WoodWall || Kind == ItemType.WoodDoor;
    public bool IsDoor => Kind == ItemType.WoodDoor;
    public float Height => IsDoor ? 2f : 1f;
    public Vector3 Centre => transform.position;
    private Transform hinge;
    private bool open;
    private float target;

    public void Setup(ItemType kind)
    {
        Kind = kind;
        if (IsDoor) hinge = transform.Find("Hinge");
        enabled = false;
    }

    public void Toggle(Vector3 eye)
    {
        if (!hinge || enabled) return;
        float swing = transform.InverseTransformPoint(eye).z > 0f ? 90f : -90f;
        float desired = open ? 0f : swing;
        if (!Clear(desired))
        {
            if (open || !Clear(-desired)) return;
            desired = -desired;
        }
        open = !open;
        target = desired;
        enabled = true;
    }

    private bool Clear(float angle)
    {
        for (int i=1;i<=9;i++)
        {
            Quaternion turn = transform.rotation * Quaternion.Slerp(hinge.localRotation,
                Quaternion.Euler(0,angle,0),i/9f);
            Vector3 centre = hinge.position + turn * Vector3.right * .5f;
            foreach (Collider c in Physics.OverlapBox(centre+Vector3.up*.095f,new Vector3(.415f,.88f,.065f),
                turn, ~0, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(transform)) return false;
        }
        return true;
    }

    private void Update()
    {
        var goal = Quaternion.Euler(0,target,0);
        hinge.localRotation = Quaternion.RotateTowards(hinge.localRotation,goal,360f*Time.deltaTime);
        if (hinge.localRotation == goal) enabled = false;
    }
}
