Shader "IceArena/Frozen Veil"
{
 Properties
 {
    _Ice("Glacier blue",Color)=(.065,.38,.68,1)
    _Rime("Frost highlights",Color)=(.53,.93,1,1)
    _Opacity("Opacity",Range(0,1))=.48
    _Scale("Frost scale",Range(.2,4))=1
    _Veins("Crystal veins",Range(0,2))=.85
    _Speed("Drift speed",Range(0,3))=.82
    _Glow("Glow",Range(0,2))=.95
    [HideInInspector] _Radius("Radius",Float)=1
    [HideInInspector] _Born("Start",Float)=-5
    [HideInInspector] _Shard("Shard",Float)=0
    [HideInInspector] _Fade("Fade",Float)=1
    [HideInInspector] _Fracture("Cracking",Float)=0
 }
 SubShader
 {
  Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "DisableBatching"="True" }
  Pass
  {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off Cull Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   float4 _Ice,_Rime;
   float _Opacity,_Scale,_Veins,_Speed,_Glow,_Radius,_Born,_Shard,_Fade,_Fracture;
   struct Input {float4 vertex:POSITION; float4 color:COLOR;};
   struct V {float4 pos:SV_POSITION; float3 local:TEXCOORD0; float3 view:TEXCOORD1; float4 color:COLOR;};
   V vert(Input v)
   {
    V o;
    o.pos=UnityObjectToClipPos(v.vertex);
    o.local=v.vertex.xyz;
    o.view=ObjSpaceViewDir(v.vertex);
    o.color=v.color;
    return o;
   }
   float hashIce(float2 p)
   {
    float3 f=frac(p.xyx*float3(.1031,.1030,.0973));
    f+=dot(f,f.yzx+33.33);
    return frac((f.x+f.y)*f.z);
   }
   float fogNoise(float2 p)
   {
    float2 k=floor(p),f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(hashIce(k),hashIce(k+float2(1,0)),f.x),
                lerp(hashIce(k+float2(0,1)),hashIce(k+1),f.x),f.y);
   }
   float4 frag(V i):SV_Target
   {
    if(_Shard>.5) return float4(i.color.rgb*(.65+.65*_Rime.rgb)*(.9+.55*_Glow),_Fade);
    float age=max(0,_Time.y-_Born), t=age*_Speed;
    float3 n=normalize(i.local);
    float grazing=pow(saturate(1-abs(dot(n,normalize(i.view)))),2.4);
    float2 p=float2(n.x+.64*n.z,n.y+.38*n.z)*_Scale*clamp(_Radius*.12,4,22);
    float cloud=fogNoise(p*.54+float2(t*.095,-t*.16));
    float fold=fogNoise(p*1.9+float2(cloud,-t*.24));
    float2 drift=float2(cloud,fold)-.5;
    float2 q=p+drift*.42;
    float coarse=fogNoise(q*1.2);
    float fine=fogNoise(q*4.7+.29*coarse);
    float lineA=abs(coarse+.13*(fine-.5)-.5);
    float lineB=abs(fine-.5);
    float cut=1-smoothstep(.002,.012+fwidth(lineA),lineA);
    float vein=1-smoothstep(.002,.01+fwidth(lineB),lineB);
    float cracks=(cut+.52*vein*(1-smoothstep(.02,.19,lineA)))*_Veins;
    float curl=sin(n.y*23+cloud*4+fold*1.3-t*1.65);
    float ribbon=pow(saturate(.5+.5*curl),5);
    float baseGlow=exp(-abs(i.local.y)/max(.5,_Radius*.021));
    float frost=saturate(.38*cloud+.22*fold+.31*ribbon+.38*grazing);
    float charge=cracks*(.33+.4*fold+_Fracture)+baseGlow*.6+grazing*.65+.22*ribbon;
    float3 rgb=lerp(_Ice.rgb,_Rime.rgb,frost)+_Rime.rgb*_Glow*(charge+.65*_Fracture);
    float visible=smoothstep(0,.3,age)*smoothstep(-.15,.04,age/1.05-abs(n.y));
    float alpha=saturate(_Opacity*(.31+.45*frost+.59*charge)+_Fracture*.4);
    return float4(rgb,alpha*max(visible,_Fracture));
   }
   ENDCG
  }
 }
}
