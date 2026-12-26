Shader "Custom/SwampForceField"
{
    Properties
    {
        _Color ("Energy Colour", Color) = (0.05, 1, 0.3, 1)
        _Glow ("Glow Strength", Range(0, 5)) = 1.5
        _Opacity ("Opacity", Range(0, 1)) = 0.12
        _Speed ("Energy Speed", Float) = 1
        _Visibility ("Visibility", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 localPos : TEXCOORD2;
            };

            float4 _Color;
            float _Glow;
            float _Opacity;
            float _Speed;
            float _Visibility;

            v2f vert(appdata v)
            {
                v2f o;

                o.vertex = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.localPos = v.vertex.xyz;

                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float time = _Time.y * _Speed;

                float3 normal = normalize(i.worldNormal);

                float3 viewDir = normalize(
                    _WorldSpaceCameraPos - i.worldPos);

                float fresnel = pow(
                    1.0 - saturate(abs(dot(normal, viewDir))),
                    2.5);

                float3 p = i.localPos * 2.0;

                float flow =
                    sin(p.x * 7.0 + time) +
                    sin(p.z * 9.0 - time * 0.7) +
                    sin(p.y * 12.0 + time * 1.2);

                flow = flow / 6.0 + 0.5;

                float energy = sin(
                    p.y * 16.0 +
                    flow * 5.0 -
                    time * 2.0);

                energy = pow(
                    saturate(energy * 0.5 + 0.5), 5.0);

                float pulse = 0.85 + 0.15 * sin(time * 2.0);

                float3 colour = _Color.rgb *
                    (0.65 + fresnel * _Glow +
                    energy * 0.4) * pulse;

                float alpha = saturate(
                    _Opacity +
                    fresnel * 0.65 +
                    energy * 0.12 +
                    flow * 0.08);

                return float4(colour, alpha * _Visibility);
            }

            ENDCG
        }
    }
}