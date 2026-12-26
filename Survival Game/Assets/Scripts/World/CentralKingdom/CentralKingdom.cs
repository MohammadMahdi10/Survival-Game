using UnityEngine;

[DefaultExecutionOrder(-190)]
[DisallowMultipleComponent]
[RequireComponent(typeof(ProceduralTerrainStreamer))]
public sealed class CentralKingdom : MonoBehaviour
{
    public GameObject kingdomPrefab;
    [Tooltip("Height of the design floor relative to the prefab pivot, in world units.")]
    public float floorOffset;
    [Min(0)] public float padding = 20f;
    [Min(0)] public float visibleBeyondWalls = 700f;
    [SerializeField, HideInInspector] private GameObject measuredPrefab;
    [SerializeField, HideInInspector] private Vector3 groundOffset;
    [SerializeField, HideInInspector] private float radius;
    private ProceduralTerrainStreamer stream;
    private GameObject instance;
    private Vector3 origin;

    private void Start()
    {
        stream=GetComponent<ProceduralTerrainStreamer>();
        if(!kingdomPrefab || kingdomPrefab!=measuredPrefab || radius<=0f)
        {
            Debug.LogError("Central Kingdom needs Measure and Reserve before Play.",this);
            enabled=false;
            return;
        }
        if(!stream.WorldReady) { enabled=false; return; }
        Vector2 c=stream.NavigationCentre;
        origin=new Vector3(c.x,GetComponent<ProceduralBiomeGenerator>().SampleWorldHeight(c.x,c.y),c.y);
        Refresh();
    }

    private void Update() => Refresh();

    private void Refresh()
    {
        if(!stream || !stream.WorldReady || !stream.NavigationPlayer) return;
        Vector3 delta=stream.NavigationPlayer.position-origin;
        delta.y=0;
        float limit=radius+visibleBeyondWalls+(instance && instance.activeSelf ? 80f:0f);
        bool visible=!stream.IsInsideCave && delta.sqrMagnitude<=limit*limit;
        if(visible && !instance)
        {
            // The world centre is the corner shared by four terrain chunks.
            // Keep this single instance independent of their individual lifetimes.
            instance=Instantiate(kingdomPrefab,origin-groundOffset,kingdomPrefab.transform.rotation);
            instance.name="Generated Central Kingdom";
        }
        if(instance && instance.activeSelf!=visible) instance.SetActive(visible);
    }

    private void OnDisable() { if(instance) instance.SetActive(false); }
    private void OnDestroy() { if(instance) Destroy(instance); }
}
