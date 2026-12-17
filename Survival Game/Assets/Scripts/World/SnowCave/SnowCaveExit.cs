using UnityEngine;

public class SnowCaveExit : MonoBehaviour
{
    public Transform arrival;
    [System.NonSerialized] public SnowCaveDoorway doorway;

    private void OnTriggerEnter(Collider other)
    {
        if (doorway != null && doorway.IsPlayer(other))
            doorway.ReturnOutside();
    }
}
