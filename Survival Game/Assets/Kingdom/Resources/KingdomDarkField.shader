Shader "Kingdom/DarkField"
{
    Properties
    {
        _DarkColor ("Dark Colour", Color) = (0.025,0.012,0.025,1)
        _EnergyColor ("Energy Colour", Color) = (0.32,0.035,0.045,1)
        _SkyColor ("Sky Colour", Color) = (0.29,0.16,0.19,1)
        _Speed ("Movement Speed", Float) = 0.12
    }

    SubShader
    {
        Tags
        {
            "Queue"="Geometry+10"
            "RenderType"="Opaque"
        }

        Cull Front
        ZWrite On
        ZTest LEqual

        Pass
        {
            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"

            float4 _DarkColor;
            float4 _EnergyColor;
            float4 _SkyColor;
            float _Speed;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 localPos : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;

                o.pos = UnityObjectToClipPos(v.vertex);
                o.localPos = v.vertex.xyz;

                return o;
            }

            float hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);

                return frac(p.x * p.y);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);

                f = f * f * (3.0 - 2.0 * f);

                return lerp(
                    lerp(hash(i), hash(i + float2(1,0)), f.x),
                    lerp(hash(i + float2(0,1)),
                    hash(i + float2(1,1)), f.x),
                    f.y
                );
            }

            float fbm(float2 p)
            {
                float value = 0;
                float amplitude = 0.5;

                for (int i = 0; i < 4; i++)
                {
                    value += noise(p) * amplitude;
                    p = p * 2.03 + 7.13;
                    amplitude *= 0.5;
                }

                return value;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.localPos);

                float time = _Time.y * _Speed;

                float height = saturate(dir.y);

                float2 p = dir.xz * 6.0;

                float clouds = fbm(
                    p + float2(time, -time * 0.4)
                    + dir.y * 4.0
                );

                float mist = fbm(
                    p * 2.0
                    + clouds * 2.0
                    + float2(-time * 0.6, time)
                );

                float energy = fbm(
                    dir.xz * 10.0
                    + dir.y * 8.0
                    - time
                );

                float veins = pow(
                    saturate(1.0 - abs(energy - 0.5) * 8.0),
                    3.0
                );

                float pulse =
                    0.75 + sin(_Time.y * 0.8) * 0.25;

                float3 wall = lerp(
                    _DarkColor.rgb,
                    _EnergyColor.rgb,
                    clouds * 0.45
                );

                wall += mist * float3(
                    0.045, 0.025, 0.035
                );

                wall += veins *
                    _EnergyColor.rgb *
                    pulse * 0.45;

                float3 sky = _SkyColor.rgb *
                    (0.65 + clouds * 0.65);

                sky += float3(
                    0.06, 0.035, 0.04
                ) * mist;

                float skyBlend =
                    smoothstep(0.12, 0.75, height);

                float3 finalColor =
                    lerp(wall, sky, skyBlend);

                return float4(finalColor, 1);
            }

            ENDCG
        }
    }
}