using UnityEngine;
using System.Collections.Generic;

public sealed class ElementStorm : MonoBehaviour
{
    public static Shader Effect => Resources.Load<Shader>("KingdomWind");
    public static bool Available => Effect && Effect.isSupported;
    public static Color Tone(CrownElement e)
    {
        switch(e)
        {
            case CrownElement.Ice:return new Color(.35f,.88f,1f);
            case CrownElement.Desert:return new Color(1f,.55f,.12f);
            case CrownElement.Swamp:return new Color(.27f,.81f,.22f);
            case CrownElement.Plains:return new Color(.18f,.38f,1f);
            default:return new Color(.92f,.66f,1f);
        }
    }
    private GameObject root;
    private readonly List<Material> mats=new List<Material>();
    private readonly List<GameObject> warnings=new List<GameObject>();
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
    public void Show(Vector3 centre,float radius,CrownElement e,bool solid)
    {
        StopStorm();
        root=new GameObject(e+" weather");
        root.transform.position=centre;
        var vertices=new List<Vector3>();
        var coords=new List<Vector2>();
        var indices=new List<int>();
        const int sides=96, rows=16;
        for(int j=0;j<=rows;j++)
        {
            float t=j/(float)rows;
            float y=e==CrownElement.Swamp?Mathf.Sin(t*1.5708f)*radius:t*radius*1.35f;
            float r=e==CrownElement.Swamp?radius*Mathf.Cos(t*1.5708f):radius*(1+t*t*.34f);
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
                if(solid && j==0 && i<sides)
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
        Part("Weather",surface,Make((int)e,Tone(e)));
        if(e==CrownElement.Ice || e==CrownElement.Convergence) Spires(radius,e);
        if(e==CrownElement.Ice) Snow(radius);
    }
    private void Spires(float radius,CrownElement e)
    {
        spike=new Mesh();
        spike.vertices=new[]{Vector3.left,Vector3.forward,Vector3.right,Vector3.back,new Vector3(.15f,1,0)};
        spike.uv=new[]{Vector2.zero,Vector2.right,Vector2.zero,Vector2.right,Vector2.up};
        spike.triangles=new[]{0,1,4,1,2,4,2,3,4,3,0,4};
        Material mat=Make(8,Tone(e));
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
    public void Mark(Vector3 position,float radius,CrownElement e)
    {
        var mark=GameObject.CreatePrimitive(PrimitiveType.Quad);
        mark.GetComponent<Collider>().enabled=false;
        mark.transform.SetParent(root.transform,false);
        mark.transform.SetPositionAndRotation(position,Quaternion.Euler(90,0,0));
        mark.transform.localScale=Vector3.one*radius*2;
        mark.GetComponent<Renderer>().sharedMaterial=Make(5,Tone(e));
        warnings.Add(mark);
    }
    public void ClearMarks()
    {
        foreach(var obj in warnings) if(obj)
        {
            var m=obj.GetComponent<Renderer>().sharedMaterial;
            mats.Remove(m); Destroy(m); Destroy(obj);
        }
        warnings.Clear();
    }
    public void StopStorm()
    {
        if(root) { root.SetActive(false); Destroy(root); root=null; }
        if(surface) Destroy(surface);
        if(spike) Destroy(spike);
        surface=spike=null;
        foreach(var m in mats) if(m) Destroy(m);
        mats.Clear(); warnings.Clear();
    }
    private void OnDestroy()=>StopStorm();

    public void PrepareWarnings(Vector3 centre)
    {
        StopStorm();

        root = new GameObject("Dragon Attack Warnings");

        root.transform.position = centre;
    }

    public void SetVictoryTransition(
    float visibility,
    float spin)
    {
        foreach (Material mat in mats)
        {
            if (!mat)
                continue;

            if (mat.HasProperty("_VictoryFade"))
            {
                mat.SetFloat(
                    "_VictoryFade",
                    Mathf.Clamp01(visibility)
                );
            }

            if (mat.HasProperty("_VictorySpin"))
            {
                mat.SetFloat(
                    "_VictorySpin",
                    spin
                );
            }
        }
    }
}
