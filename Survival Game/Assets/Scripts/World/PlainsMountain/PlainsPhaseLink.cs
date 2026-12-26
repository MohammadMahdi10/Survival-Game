using UnityEngine;

public sealed class PlainsPhaseLink : MonoBehaviour
{
    [System.NonSerialized] public PlainsGuardian owner;
    public void CheckHealth(float current, float maximum)
    {
        if(owner && maximum>0f && current>0f && current<=maximum*.5f) owner.Enrage();
    }
}
