Shader "Plains/BluBlu Built-in Preview"
{
 Properties
 {
  _MainTex ("Albedo", 2D) = "white" {}
  _Color ("Tint", Color) = (1,1,1,1)
  _Cutoff ("Alpha cutoff", Range(0,1)) = 0
  [Toggle] _UseVertex ("Multiply vertex colors", Float) = 0
 }
 SubShader
 {
  Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
  Cull Off
  CGPROGRAM
  #pragma surface surf Lambert addshadow fullforwardshadows
  #pragma target 3.0
  sampler2D _MainTex;
  fixed4 _Color;
  half _Cutoff, _UseVertex;
  struct Input { float2 uv_MainTex; fixed4 color : COLOR; };
  void surf(Input IN, inout SurfaceOutput o)
  {
   fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
   clip(c.a - _Cutoff);
   o.Albedo = c.rgb * lerp(fixed3(1,1,1), IN.color.rgb, _UseVertex);
   o.Alpha = 1;
  }
  ENDCG
 }
 Fallback "Diffuse"
}
