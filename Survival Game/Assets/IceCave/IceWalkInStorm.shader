Shader "IceArena/Blizzard"
{
 Properties { _Mode("Mode",Float)=0 _Color("Tint",Color)=(1,1,1,1) _Write("Depth",Float)=0
 _Opacity("Opacity",Range(0,1))=.42
 _Speed("Pulse speed",Float)=1
 _Born("Start",Float)=0
 _Centre("World centre and radius",Vector)=(0,0,0,22) }
 SubShader
 {
  Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
  Pass
  {
   Cull Off ZWrite [_Write] Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   float _Mode, _Opacity, _Speed, _Born; float4 _Color, _Centre;
   struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 p:TEXCOORD1;};
   V vert(appdata_base v){
    V o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy;
    o.p=mul(unity_ObjectToWorld,v.vertex).xyz; return o;
   }
   float hash(float2 p){float3 q=frac(p.xyx*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
   float cloud(float2 p){
    float2 f=frac(p),k=floor(p);f=f*f*(3-2*f);
    return lerp(lerp(hash(k),hash(k+float2(1,0)),f.x),lerp(hash(k+float2(0,1)),hash(k+1),f.x),f.y);
   }
   float4 frag(V i):SV_Target
   {
    float2 uv=i.uv; float3 c=_Color.rgb;
    if(_Mode>5.5) return float4(c,1-smoothstep(.12,1,length(2*uv-1)));
    float age=max(0,_Time.y-_Born);
    float t=age*_Speed;
    float3 rel=i.p-_Centre.xyz;
    float3 n=normalize(rel);
    float rim=pow(saturate(1-abs(dot(n,normalize(_WorldSpaceCameraPos-i.p)))),2.5);
    float2 q=float2(n.x+n.z*.57,n.z-n.x*.34)*5;
    float mist=cloud(q+float2(t*.16,n.y*3-t*.27));
    float threads=cloud(q*3+float2(mist,t*.4)+n.y*4);
    float wave=sin(rel.y*1.45-t*2.7+mist*3+threads*.75);
    float strand=pow(saturate(.5+.5*wave),10);
    float crest=exp(-abs(rel.y)*1.45);
    float glow=exp(-abs(rel.y)*.25);
    float band=exp(-abs(frac(rel.y*.0625-t*.17+.05*mist)-.5)*38);
    float frost=.48*mist+.32*threads+.2*strand;
    float shimmer=.65*strand+.7*band+rim+crest;
    float3 rgb=lerp(c*.54,c*1.15,frost)+float3(.43,.65,.72)*shimmer;
    float alpha=_Opacity*(.30+.41*frost+.56*shimmer+.35*glow);
    float reveal=smoothstep(0,.28,age)*smoothstep(-.15,.03,age/1.1-abs(n.y));
    return float4(rgb,saturate(alpha)*reveal);
   }
   ENDCG
  }
 }
}
