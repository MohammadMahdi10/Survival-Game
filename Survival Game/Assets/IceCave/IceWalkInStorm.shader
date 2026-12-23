Shader "IceArena/Blizzard"
{
 Properties { _Mode("Mode",Float)=0 _Color("Tint",Color)=(1,1,1,1) _Write("Depth",Float)=0 }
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
   float _Mode; float4 _Color;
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
    float t=_Time.y;
    if(_Mode>6.5){
     float3 n=normalize(cross(ddx(i.p),ddy(i.p)));
     float v=.56+.44*abs(dot(n,float3(.31,.84,.42)));
     if(_Mode>7.5) return float4(lerp(c*v,float3(.95,1,1),uv.y*.85),.91);
     return float4(c*v,1);
    }
    if(_Mode>4.5){
     float r=length(2*uv-1);
     if(_Mode>5.5) return float4(c,1-smoothstep(.12,1,r));
     return float4(c+.25*smoothstep(.8,1,r),(1-smoothstep(.94,1,r))*(.35+.53*smoothstep(.78,.9,r)+.1*sin(t*9)));
    }
    float h=uv.y, a=uv.x*6.2831853-t*.43-2*h;
    float2 d=float2(cos(a),sin(a));
    float n=cloud(d*4+float2(h*1.3,h*8-t*.34));
    float f=cloud(d*10+float2(t*.64,34*h+n*2));
    float wisps=.63*n+.37*f;
    float alpha=.25+.49*wisps;
    c=lerp(c,float3(.96,.99,1),wisps);
    return float4(c,alpha*(1-smoothstep(.52,1,h)));
   }
   ENDCG
  }
 }
}
