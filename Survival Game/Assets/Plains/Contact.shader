Shader "PlainsLiving/Contact" {
 Properties { _Strength("Strength",Float)=.36 }
 SubShader {
  Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off Cull Off Offset -1,-1
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   float _Strength;
   struct V { float4 pos:SV_POSITION; float a:TEXCOORD0; };
   V vert(appdata_full i) {
    V o; o.pos=UnityObjectToClipPos(i.vertex);
    float d=distance(mul(unity_ObjectToWorld,i.vertex).xyz,_WorldSpaceCameraPos);
    o.a=i.color.a*(1-smoothstep(55,95,d)); return o;
   }
   fixed4 frag(V i):SV_Target {return fixed4(.026,.035,.018,i.a*_Strength);}
   ENDCG
  }
 }
}
