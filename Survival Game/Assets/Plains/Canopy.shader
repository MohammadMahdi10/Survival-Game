Shader "PlainsLiving/Canopy" {
 Properties {
  _MainTex ("Albedo", 2D) = "white" {}
  _Color ("Tint", Color) = (1,1,1,1)
  _Cutoff ("Alpha threshold", Range(0,1)) = 0
  _UseVertex ("Colour vertices", Float) = 0
  _Breeze ("Wind", Float) = 1
  _BaseHeight ("Root and height", Vector) = (0,1,0,0)
 }
 SubShader {
  Tags { "RenderType"="Opaque" "DisableBatching"="True" }
  Cull Off
  CGPROGRAM
  #pragma surface surf Lambert vertex:bend addshadow fullforwardshadows
  #pragma target 3.0
  sampler2D _MainTex;
  fixed4 _Color;
  float _Breeze,_Cutoff,_UseVertex;
  float4 _BaseHeight;
  struct Input {float2 uv_MainTex; float4 color:COLOR;};
  void bend(inout appdata_full v) {
    float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
    float h=saturate((p.y-_BaseHeight.x)/max(.01,_BaseHeight.y));
    float phase=dot(_BaseHeight.zw,float2(.31,.14));
    float wave=sin(_Time.y*1.65+phase)+.32*sin(_Time.y*2.51+p.z*.37);
    float strength=h*h*_Breeze*min(.32,.018*_BaseHeight.y);
    float3 shift=float3(1,0,.38)*strength*wave;
    v.vertex.xyz += mul((float3x3)unity_WorldToObject,shift);
  }
  void surf(Input IN,inout SurfaceOutput o) {
    fixed4 c=tex2D(_MainTex,IN.uv_MainTex)*_Color;
    clip(c.a-_Cutoff);
    o.Albedo=c.rgb*lerp(fixed3(1,1,1),IN.color.rgb,_UseVertex);
    o.Alpha=1;
  }
  ENDCG
 }
 Fallback "Diffuse"
}
