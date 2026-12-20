Shader "PlanetFall/Willow Veil"
{
    Properties { _Fade ("Fog visibility", Range(0,1)) = 0
         _Rage ("Rage", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent-80" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite On
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Rage, _Fade;
            struct Output { float4 pos:SV_POSITION; float3 p:TEXCOORD0; };
            Output vert(float4 vertex:POSITION)
            {
                Output o;
                o.pos = UnityObjectToClipPos(vertex);
                o.p = vertex.xyz;
                return o;
            }
            float4 frag(Output i):SV_Target
            {
                float3 p = normalize(i.p);
                float a = atan2(p.z,p.x+0.00001);
                float h = p.y;
                float t = _Time.y*0.41;
                float w = sin(6*a+3*h-t)+0.48*cos(13*a-5*h+t);
                float curls = sin(16*h+w*2+t)+0.55*sin(32*h+3*w-t*1.4);
                float horizon = exp(-abs(h-0.03)*3.2);
                float cloud = saturate(0.56+0.18*w+0.14*curls);
                float3 sky = lerp(float3(.026,.19,.09),float3(.34,.008,.03),_Rage);
                float3 glow = lerp(float3(.28,.67,.22),float3(.91,.06,.036),_Rage);
                float3 col = sky*(0.5+0.5*(1-saturate(h)))+glow*horizon*(.17+.48*cloud);
                clip(_Fade-0.001);
                return float4(col,_Fade);
            }
            ENDCG
        }
    }
}
