#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class KingdomTestTools
{
    [MenuItem("Tools/Central Kingdom/Top up to 4 Special Items _F8")]
    private static void Supply()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("Enter Play Mode first.");
            return;
        }
        var player=GameObject.FindWithTag("Player");
        var link=player ? player.GetComponentInParent<KingdomBackpack>() : null;
        if (!link || !link.backpack)
        {
            Debug.LogWarning("Check the Player tag and Kingdom Backpack reference on Player.");
            return;
        }
        var bag=link.backpack;
        int before=bag.Count(ItemType.SpecialItem);
        for(int i=before;i<4;i++)
            if(bag.TryAddItem(ItemType.SpecialItem)==null) break;
        int after=bag.Count(ItemType.SpecialItem);
        if(after<4)
            Debug.LogWarning($"Only {after}/4 Special Items fit. Make space or deposit these and press F8 again.",bag);
        else
            Debug.Log($"Added {after-before}. Backpack now holds {after} Special Items.",bag);
    }

    [MenuItem("CONTEXT/KingdomGate/Fit Arena Radius to Markers")]
    private static void Fit(MenuCommand command)
    {
        var gate=command.context as KingdomGate;
        if(Application.isPlaying || !gate || !gate.arenaCentre || !gate.threshold || !gate.bossSpawn)
        {
            Debug.LogWarning("Exit Play Mode and assign Threshold, Arena Centre and Boss Spawn first.");
            return;
        }
        Vector3 c=gate.arenaCentre.position;
        Vector3 offset=gate.threshold.right*(gate.openingWidth*.5f);
        float spawn=Vector3.Distance(c,gate.bossSpawn.position);
        float entry=Mathf.Max(Vector3.Distance(c,gate.threshold.position+offset),
            Vector3.Distance(c,gate.threshold.position-offset));
        float r=Mathf.Ceil(Mathf.Max(spawn,entry)+5f);
        Undo.RecordObject(gate,"Fit Arena Radius to Markers");
        gate.arenaRadius=r;
        if(PrefabUtility.IsPartOfPrefabInstance(gate)) PrefabUtility.RecordPrefabInstancePropertyModifications(gate);
        EditorUtility.SetDirty(gate);
        SceneView.RepaintAll();
        Debug.Log($"Arena radius {r:F0}. Includes both threshold ends and the dragon spawn with 5 units of clearance. Check the courtyard walls in Scene view.",gate);
        if(Vector3.Dot(gate.threshold.forward,c-gate.threshold.position)<=0)
            Debug.LogWarning("Threshold faces away from the arena centre. Check the green direction line.",gate);
        if(!gate.bossPrefab) Debug.LogWarning("Assign a dragon prefab with CrownBoss on its root.",gate);
        if(Vector3.Distance(gate.threshold.position,gate.bossSpawn.position)>32f)
            Debug.LogWarning("Spawn is over 32 units from the threshold. If the local NavMesh fails, move the spawn closer.",gate);
    }
}
#endif
