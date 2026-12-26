Shader "PlanetFall/Willow Fragments"
{
    Properties { _Glass ("Glass",Float) = 0
         _Tint ("Tint",Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Tint;
            float _Glass;
            struct Input { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Output { float4 pos:SV_POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color*_Tint;
                o.uv = v.uv;
                return o;
            }
            float4 frag(Output i):SV_Target
            {
                if (_Glass > 0.5)
                {
                    float edge = min(min(i.uv.x,i.uv.y),1-i.uv.x-i.uv.y);
                    float rim = 1-smoothstep(0.003,0.033,edge);
                    float glint = pow(saturate(1-abs(i.uv.y+0.38*i.uv.x-0.45)*5),5);
                    float3 face = i.color.rgb*(.64+.3*i.uv.x)+float3(.12,.16,.2);
                    return float4(face+rim*.7+glint*.35,i.color.a*(.38+.62*rim));
                }
                float2 p = abs(i.uv*2-1);
                float d = p.x*1.8+p.y;
                float core = 1-smoothstep(.44,.55,d);
                float glow = exp(-d*2.9);
                return float4(i.color.rgb*(1.5+glow)+core*.25, i.color.a*(core+glow));
            }
            ENDCG
        }
    }
}
