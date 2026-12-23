using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;

[DisallowMultipleComponent]
public sealed class IceWalkInArena : MonoBehaviour
{
    [Header("Assign the existing boss in this scene or its prefab")]
    public GameObject iceBoss;
    public Transform bossSpawn;
    [Min(5)] public float radius=22;
    [Min(1)] public float entryInset=3;
    [Min(.5f)] public float floorTolerance=3;
    public Transform playerOverride;
    public UnityEvent onBattleStarted=new UnityEvent();
    public UnityEvent onBattleEnded=new UnityEvent();
    private Shader Effect;
    private readonly Color ice=new Color(.35f,.88f,1f);
    private GameObject live;
    private Transform actor;
    private CharacterController controller;
    private bool fighting,ended,sceneBoss;
    private float retry;
    private float Entry => Mathf.Max(1,radius-Mathf.Clamp(entryInset,1,radius-1));
    private void Start()
    {
        Effect=Resources.Load<Shader>("IceWalkInStorm");
        if(!Effect || !Effect.isSupported || !iceBoss || transform.IsChildOf(iceBoss.transform))
        {
            Debug.LogError("Ice arena needs a separate Ice Boss and Resources/IceWalkInStorm.shader. Place this script on a stationary floor marker.",this);
            enabled=false; return;
        }
        sceneBoss=iceBoss.scene.IsValid();
        if(!sceneBoss && !bossSpawn)
        {
            Debug.LogError("Assign Boss Spawn for a prefab, or drag the cave's existing boss into Ice Boss.",this);
            enabled=false; return;
        }
        Vector3 offset=(sceneBoss?iceBoss.transform.position:bossSpawn.position)-transform.position;
        offset.y=0;
        if(offset.magnitude>radius-1)
        {
            Debug.LogError("Ice Boss is outside the ring. Move it inside the cyan circle.",this);
            enabled=false; return;
        }
        if(sceneBoss) iceBoss.SetActive(false);
    }

    private void FindActor()
    {
        actor=playerOverride;
        if(!actor)
        {
            var world=FindFirstObjectByType<ProceduralTerrainStreamer>();
            if(world) actor=world.NavigationPlayer;
        }
        if(!actor)
        {
            var movement=FindFirstObjectByType<PlayerMovement>();
            if(movement) actor=movement.transform;
        }
        if(!actor)
        {
            var go=GameObject.FindWithTag("Player");
            if(go) actor=go.transform;
        }
        if(actor)
        {
            controller=actor.GetComponentInParent<CharacterController>();
            if(!controller) controller=actor.GetComponentInChildren<CharacterController>();
        }
    }
    private void Update()
    {
        if(ended) return;
        if(fighting)
        {
            if(!live || !live.activeInHierarchy) EndBattle();
            return;
        }
        if(Time.timeScale<=0) return;
        if(!actor || !actor.gameObject.activeInHierarchy)
        {
            if(Time.unscaledTime<retry) return;
            retry=Time.unscaledTime+.25f;
            FindActor();
            if(!actor || !actor.gameObject.activeInHierarchy) return;
        }
        Vector3 feet=actor.position;
        if(controller && controller.enabled && controller.gameObject.activeInHierarchy)
        {
            Bounds b=controller.bounds;
            feet=new Vector3(b.center.x,b.min.y,b.center.z);
        }
        Vector3 d=feet-transform.position;
        if(Mathf.Abs(d.y)>floorTolerance || d.x*d.x+d.z*d.z>Entry*Entry) return;
        StartBattle();
    }
    public void StartBattle()
    {
        if(!isActiveAndEnabled || !Effect || !iceBoss || fighting || ended) return;
        live=sceneBoss?iceBoss:Instantiate(iceBoss,bossSpawn.position,bossSpawn.rotation);
        if(!sceneBoss) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(live,gameObject.scene);
        fighting=true;
        live.SetActive(true);
        Show(transform.position,radius);
        Debug.Log("Ice arena entered. Blizzard active.",this);
        onBattleStarted.Invoke();
    }
    public void EndBattle()
    {
        if(!fighting) return;
        fighting=false;
        ended=true;
        StopStorm();
        onBattleEnded.Invoke();
    }
    private void OnDisable()
    {
        if(fighting) StopStorm();
        else if(!ended && sceneBoss && iceBoss) iceBoss.SetActive(true);
    }
    private void OnEnable()
    {
        if(fighting && live && !root) Show(transform.position,radius);
        else if(!ended && sceneBoss && iceBoss) iceBoss.SetActive(false);
    }
    private void OnDrawGizmosSelected()
    {
        for(int ring=0;ring<2;ring++)
        {
            float r=ring==0?radius:Entry;
            Gizmos.color=ring==0?Color.cyan:Color.green;
            Vector3 last=transform.position+Vector3.right*r;
            for(int i=1;i<=96;i++)
            {
                float a=i*Mathf.PI/48;
                var p=transform.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*r;
                Gizmos.DrawLine(last,p); last=p;
            }
        }
    }
    private GameObject root;
    private readonly List<Material> mats=new List<Material>();

    private Mesh surface,spike;
    private Material Make(int mode,Color c)
    {
        var m=new Material(Effect);
        m.SetFloat("_Mode",mode); m.SetColor("_Color",c); mats.Add(m);
        return m;
    }
    private GameObject Part(string label,Mesh shape,Material mat)
    {
        var obj=new GameObject(label);
        obj.transform.SetParent(root.transform,false);
        obj.AddComponent<MeshFilter>().sharedMesh=shape;
        var r=obj.AddComponent<MeshRenderer>();
        r.sharedMaterial=mat;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows=false;
        return obj;
    }
    private void Show(Vector3 centre,float radius)
    {
        StopStorm();
        root=new GameObject("Ice arena blizzard");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,gameObject.scene);
        root.transform.position=centre;
        var vertices=new List<Vector3>();
        var coords=new List<Vector2>();
        var indices=new List<int>();
        const int sides=96, rows=16;
        for(int j=0;j<=rows;j++)
        {
            float t=j/(float)rows;
            float y=t*radius*1.35f;
            float r=radius*(1+t*t*.34f);
            for(int i=0;i<=sides;i++)
            {
                float a=i*Mathf.PI*2/sides;
                var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                int n=vertices.Count;
                vertices.Add(dir*r+Vector3.up*(y-.65f));
                coords.Add(new Vector2(i/(float)sides,t));
                if(i>0 && j>0)
                {
                    indices.Add(n); indices.Add(n-1); indices.Add(n-sides-1);
                    indices.Add(n-1); indices.Add(n-sides-2); indices.Add(n-sides-1);
                }
                if(j==0 && i<sides)
                {
                    var wall=new GameObject("Ice boundary");
                    wall.transform.SetParent(root.transform,false);
                    wall.transform.localPosition=dir*radius+Vector3.up*6;
                    wall.transform.rotation=Quaternion.LookRotation(dir);
                    wall.AddComponent<BoxCollider>().size=new Vector3(2*radius*Mathf.Tan(Mathf.PI/sides)+.23f,18,1);
                }
            }
        }
        surface=new Mesh();
        surface.SetVertices(vertices); surface.SetUVs(0,coords); surface.SetTriangles(indices,0);
        Part("Weather",surface,Make(0,ice));
        Spires(radius);
        Snow(radius);
    }
    private void Spires(float radius)
    {
        spike=new Mesh();
        spike.vertices=new[]{Vector3.left,Vector3.forward,Vector3.right,Vector3.back,new Vector3(.15f,1,0)};
        spike.uv=new[]{Vector2.zero,Vector2.right,Vector2.zero,Vector2.right,Vector2.up};
        spike.triangles=new[]{0,1,4,1,2,4,2,3,4,3,0,4};
        Material mat=Make(8,ice);
        int n=Mathf.Clamp(Mathf.CeilToInt(radius*4),48,180);
        for(int i=0;i<n;i++)
        {
            float a=i*2*Mathf.PI/n;
            var obj=Part("Shard",spike,mat).transform;
            obj.localPosition=new Vector3(Mathf.Cos(a)*radius,-.5f,Mathf.Sin(a)*radius);
            obj.localRotation=Quaternion.Euler(0,-a*Mathf.Rad2Deg,6*Mathf.Sin(i*7.1f));
            obj.localScale=new Vector3(.88f,4+2*Mathf.Sin(i*17.39f),radius*3.9f/n);
        }
    }
    private void Snow(float radius)
    {
        var flakes=new GameObject("Crosswind snow");
        flakes.transform.SetParent(root.transform,false);
        flakes.transform.localPosition=new Vector3(-radius*.52f,10,0);
        var ps=flakes.AddComponent<ParticleSystem>();
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;
        main.startLifetime=2.5f; main.startSpeed=0; main.startSize=new ParticleSystem.MinMaxCurve(.035f,.145f);
        main.maxParticles=2800; main.loop=true; main.prewarm=true;
        var emission=ps.emission; emission.rateOverTime=1000;
        var shape=ps.shape; shape.shapeType=ParticleSystemShapeType.Box;
        shape.scale=new Vector3(radius*2,3,radius*2);
        var vel=ps.velocityOverLifetime; vel.enabled=true;
        vel.x=radius*.42f; vel.y=-5; vel.z=1.1f;
        var noise=ps.noise; noise.enabled=true; noise.strength=.65f; noise.frequency=.36f;
        flakes.GetComponent<ParticleSystemRenderer>().sharedMaterial=Make(6,Color.white);
        ps.Play();
    }
    public void StopStorm()
    {
        if(root) { root.SetActive(false); Destroy(root); root=null; }
        if(surface) Destroy(surface);
        if(spike) Destroy(spike);
        surface=spike=null;
        foreach(var m in mats) if(m) Destroy(m);
        mats.Clear(); 
    }
    private void OnDestroy()=>StopStorm();
}
