using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

public enum CrownElement { Ice, Plains, Swamp, Desert, Convergence }

public sealed class KingdomGate : MonoBehaviour
{
    [System.Serializable]
    public class Tower
    {
        public Transform tower;
        public Transform blockPoint;
        public ItemType item = ItemType.SpecialItem;
        public GameObject displayPrefab;
        [System.NonSerialized] public GameObject block;
        [System.NonSerialized] public bool filled;
    }
    public Tower ice=new Tower(), plains=new Tower(), swamp=new Tower(), desert=new Tower();
    public Transform movingGate, threshold;
    public float lift=12f, openSeconds=2f, reach=4f, openingWidth=10f, passageHeight=9f;
    public Transform arenaCentre, bossSpawn;
    public float arenaRadius=32f;
    public CrownBoss bossPrefab;
    private Tower[] slots;
    private Transform player;
    private GridInventory pack;
    private Vector3 closed, last;
    private float amount;
    private int filled;
    private bool tracking, crossed, won, entered;
    private CrownBoss active;
    private Material stone;
    private static readonly int Tint=Shader.PropertyToID("_Color"), Base=Shader.PropertyToID("_BaseColor");

    private void Start()
    {
        slots=new[]{ice,plains,swamp,desert};
        if(!movingGate || movingGate==transform || !movingGate.parent || !threshold || !arenaCentre || !bossSpawn || !bossPrefab ||
           !bossPrefab.GetComponent<EnemyHealth>() || arenaRadius<5 || lift<=0 ||
           !movingGate.GetComponentInChildren<Collider>() ||
           (bossSpawn.position-arenaCentre.position).magnitude>arenaRadius-1 ||
           !ElementStorm.Available)
        { Fail(); return; }
        for(int i=0;i<4;i++)
        {
            if(slots[i]==null || !slots[i].tower || !slots[i].blockPoint) { Fail(); return; }
            for(int j=0;j<i;j++) if(slots[i].tower==slots[j].tower || slots[i].blockPoint==slots[j].blockPoint)
            { Fail(); return; }
        }
        closed=movingGate.localPosition;
        stone=new Material(ElementStorm.Effect);
        stone.SetFloat("_Write",1); stone.renderQueue=2000;
        stone.SetFloat("_Mode",7);
        for(int i=0;i<4;i++)
        {
            Tower t=slots[i];
            Color c=ElementStorm.Tone((CrownElement)i);
            Paint(t.tower,c*.78f);
            t.block=GameObject.CreatePrimitive(PrimitiveType.Cube);
            t.block.name=((CrownElement)i)+" offering";
            t.block.transform.position=t.blockPoint.position+Vector3.up*.65f;
            t.block.transform.localScale=new Vector3(1.6f,1.3f,1.6f);
            t.block.transform.SetParent(transform,true);
            t.block.GetComponent<Renderer>().sharedMaterial=stone;
            Paint(t.block.transform,c*.55f);
        }
    }
    private void Fail()
    {
        Debug.LogError("KingdomGate needs four unique tower roots and points, gate collider, threshold, arena, storm shader and a boss with EnemyHealth inside the radius.",this);
        enabled=false;
    }
    private void Paint(Transform root,Color c)
    {
        c.a=1;
        var props=new MaterialPropertyBlock();
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.GetPropertyBlock(props);
            props.SetColor(Tint,c);
            props.SetColor(Base,c);
            r.SetPropertyBlock(props);
        }
    }
    private void Offer()
    {
        if(Keyboard.current==null || !Keyboard.current.fKey.wasPressedThisFrame) return;
        var movement=player.GetComponentInChildren<PlayerMovement>();
        if(movement && !movement.isActiveAndEnabled) return;
        if(!pack)
        {
            var link=player.GetComponentInParent<KingdomBackpack>();
            if(link) pack=link.backpack;
            else
            {
                var bags=player.GetComponentsInChildren<GridInventory>(true);
                if(bags.Length==1) pack=bags[0];
            }
        }
        if(!pack) { Debug.LogWarning("Assign KingdomBackpack on Player.",this); return; }
        int best=-1;
        float near=reach;
        for(int i=0;i<4;i++)
        {
            if(slots[i].filled) continue;
            float d=Vector3.Distance(slots[i].block.transform.position,player.position);
            if(d<=near){ best=i; near=d; }
        }
        if(best<0) return;
        Tower t=slots[best];
        if(!pack.RemoveOne(t.item)) return;
        t.filled=true;
        filled++;
        Color c=ElementStorm.Tone((CrownElement)best);
        Paint(t.tower,c*1.65f);
        Paint(t.block.transform,c);
        Vector3 p=t.blockPoint.position+Vector3.up*1.99f;
        if(t.displayPrefab)
            Instantiate(t.displayPrefab,p,Quaternion.identity,transform);
        else
        {
            var gem=GameObject.CreatePrimitive(PrimitiveType.Cube);
            gem.name="Socketed "+t.item;
            gem.GetComponent<Collider>().enabled=false;
            gem.transform.SetPositionAndRotation(p,Quaternion.Euler(35,45,0));
            gem.transform.localScale=Vector3.one*.77f;
            gem.transform.SetParent(transform,true);
            gem.GetComponent<Renderer>().sharedMaterial=stone;
            Paint(gem.transform,c*1.6f);
        }
    }
    private void Update()
    {
        if(Time.timeScale<=0) return;
        if(!player)
        {
            var p=GameObject.FindWithTag("Player");
            if(!p) return;
            player=p.transform; tracking=false;
        }
        if(filled<4) { Offer(); return; }
        if(!active && crossed && !won) { crossed=false; tracking=false; }
        bool open=won || !crossed;
        amount=Mathf.MoveTowards(amount,open?1:0,Time.deltaTime/Mathf.Max(.1f,openSeconds));
        movingGate.localPosition=closed+movingGate.parent.InverseTransformVector(Vector3.up*(lift*Mathf.SmoothStep(0,1,amount)));
        if(won || crossed) return;
        Vector3 now=Quaternion.Inverse(threshold.rotation)*(player.position-threshold.position);
        if(now.z<=0) entered=false;
        if(tracking && last.z<=0 && now.z>0)
        {
            Vector3 at=Vector3.Lerp(last,now,-last.z/(now.z-last.z));
            if(Mathf.Abs(at.x)<=openingWidth*.5f && at.y>=-.5f && at.y<=passageHeight)
                entered=true;
        }
        if(entered && amount>=.99f)
        {
            entered=false;
            Begin();
        }
        tracking=true;
        last=now;
    }
    private void Begin()
    {
        Vector3 pos=bossSpawn.position;
        var agent=bossPrefab.GetComponent<NavMeshAgent>();
        if(agent)
        {
            var filter=new NavMeshQueryFilter{agentTypeID=agent.agentTypeID,areaMask=agent.areaMask};
            var path=new NavMeshPath();
            if(!NavMesh.SamplePosition(pos,out NavMeshHit hit,4,filter) ||
               !NavMesh.SamplePosition(player.position,out NavMeshHit dest,4,filter) ||
               !NavMesh.CalculatePath(hit.position,dest.position,filter,path) ||
               path.status!=NavMeshPathStatus.PathComplete)
            {
                Debug.LogWarning("Gate left open. Move Boss Spawn closer to the entry and check NavMesh, then cross again.",this);
                return;
            }
            pos=hit.position;
        }
        active=Instantiate(bossPrefab,pos,bossSpawn.rotation);
        active.enabled=true;
        active.Begin(this,player,arenaCentre.position,arenaRadius);
        active.gameObject.SetActive(true);
        crossed=true;
    }
    public void Victory() { won=true; }
    public void Retry()
    {
        if(won) return;
        if(active) Destroy(active.gameObject);
        active=null; crossed=false; tracking=false;
    }
    private void OnDisable() { tracking=entered=false; if(crossed && !won) Retry(); }
    private void OnDestroy() { if(stone) Destroy(stone); }
    private void OnDrawGizmosSelected()
    {
        if(arenaCentre)
        {
            Gizmos.color=Color.cyan;
            Gizmos.DrawWireSphere(arenaCentre.position,arenaRadius);
        }
        if(!threshold) return;
        Gizmos.color=Color.green;
        Gizmos.DrawRay(threshold.position,threshold.forward*5);
        Gizmos.matrix=Matrix4x4.TRS(threshold.position,threshold.rotation,Vector3.one);
        Gizmos.DrawWireCube(Vector3.up*passageHeight*.5f,new Vector3(openingWidth,passageHeight,.15f));
    }
}
