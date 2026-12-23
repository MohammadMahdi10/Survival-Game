using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(EnemyHealth))]
public sealed class CrownBoss : MonoBehaviour
{
    [Header("Stage two in descending health order")]
    public CrownElement first=CrownElement.Desert, second=CrownElement.Swamp,
        third=CrownElement.Plains, fourth=CrownElement.Ice;
    [Min(0)] public float hazardDamage=15;
    public float warningSeconds=1.65f, attackInterval=4.5f;
    private KingdomGate gate;
    private Transform target;
    private PlayerStats stats;
    private Vector3 centre;
    private float radius, next, impact;
    private ElementStorm storm;
    private int stage=1, quarter=-1, rotation;
    private bool finished;
    private CrownElement[] order;
    private readonly Vector3[] spots=new Vector3[12];
    private readonly float[] sizes=new float[12];
    private int count;
    private CrownElement attack;
    public void Begin(KingdomGate owner,Transform player,Vector3 origin,float size)
    {
        gate=owner; target=player; centre=origin; radius=size;
        stats=player.GetComponentInParent<PlayerStats>();
        if(!stats) stats=player.GetComponentInChildren<PlayerStats>();
        order=new[]{first,second,third,fourth};
        int mask=0;
        foreach(var e in order) mask|=1<<(int)e;
        if(mask!=15) order=new[]{CrownElement.Desert,CrownElement.Swamp,CrownElement.Plains,CrownElement.Ice};
        var ai=GetComponent<MiniBossAI>();
        if(ai)
        {
            ai.playerTarget=player;
            ai.detectionRange=ai.healthBarRange=radius*2+15;
            ai.enabled=true;
        }
    }
    // Call immediately after EnemyHealth subtracts damage, before UI and death checks.
    public void AfterDamage(ref float hp,float max)
    {
        if(!gate || finished || max<=0) return;
        if(stage==1 && hp<=0)
        {
            hp=max; stage=2;
            Change(0);
        }
        else if(stage==2)
        {
            float boundary=max*(3-quarter)*.25f;
            if(hp>boundary) return;
            // Cap overkill at the next checkpoint so one hit cannot skip a biome.
            if(quarter<3){ hp=boundary; Change(quarter+1); }
            else { hp=max; stage=3; Change(4); }
        }
        else if(stage==3 && hp<=0)
        {
            finished=true;
            if(storm) storm.StopStorm();
            gate.Victory();
        }
    }
    private void Change(int index)
    {
        quarter=index;
        if(!storm) storm=gameObject.AddComponent<ElementStorm>();
        storm.Show(centre,radius,index==4?CrownElement.Convergence:order[index],false);
        next=Time.time+1.1f;
        count=0;
    }
    private void Add(Vector3 p,float r)
    {
        p.y=centre.y+.09f;
        if(Vector3.Distance(p,centre)>radius || count>=spots.Length) return;
        spots[count]=p; sizes[count]=r; count++;
        storm.Mark(p,r,attack);
    }
    private void Pattern(CrownElement e,Vector3 p)
    {
        attack=e;
        Vector3 dir=p-transform.position;
        dir.y=0;
        dir=dir.sqrMagnitude<.01f?Vector3.forward:dir.normalized;
        Vector3 side=Vector3.Cross(dir,Vector3.up);
        if(e==CrownElement.Ice)
            for(int i=-2;i<=2;i++) Add(p+side*i*3,1.55f);
        else if(e==CrownElement.Swamp) Add(p,4.3f);
        else if(e==CrownElement.Desert)
            for(int i=-2;i<=2;i++) Add(p+dir*i*3.6f,1.85f);
        else
        {
            Add(p,2.2f); Add(p+side*4+dir*3,2.1f); Add(p-side*4+dir*3,2.1f);
        }
    }
    private void Update()
    {
        if(!gate || finished || !target) return;
        Vector3 pos=target.position; pos.y=centre.y;
        if(Vector3.Distance(pos,centre)>radius+12) { gate.Retry(); return; }
        if(stage==1 || !storm) return;
        if(count==0 && Time.time>=next)
        {
            if(stage==2) Pattern(order[quarter],pos);
            if(stage==3)
            {
                // Two simultaneous, dodgeable patterns. Alternate pairs each cast.

                Pattern(order[rotation%4],pos);
                Pattern(order[(rotation+1)%4],pos+Vector3.forward*4);
                rotation+=2;
            }
            impact=Time.time+Mathf.Max(.8f,warningSeconds);
            next=impact+Mathf.Max(.6f,attackInterval-(stage==3?1.5f:0));
        }
        if(count>0 && Time.time>=impact)
        {
            for(int i=0;i<count;i++)
                if(Vector3.Distance(pos,spots[i])<=sizes[i] && stats)
                { stats.TakeDamage(hazardDamage); break; }
            count=0; storm.ClearMarks();
        }
    }
    private void OnDisable(){ if(storm) storm.StopStorm(); }
}
