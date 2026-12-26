Shader "Kingdom/DragonFire"
{
    Properties
    {
        _Intensity ("Fire Intensity", Range(0,5)) = 1.6
        _Speed ("Flame Speed", Range(0,5)) = 2
        _NoiseScale ("Noise Scale", Range(1,12)) = 4
        _Distortion ("Distortion", Range(0,1)) = 0.38
        _Opacity ("Opacity", Range(0,1)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"

            float _Intensity;
            float _Speed;
            float _NoiseScale;
            float _Distortion;
            float _Opacity;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float3 worldPos : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;

                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;

                o.worldPos = mul(
                    unity_ObjectToWorld,
                    v.vertex
                ).xyz;

                return o;
            }

            float hash(float2 p)
            {
                p = frac(p * float2(123.34, 345.45));
                p += dot(p, p + 34.345);

                return frac(p.x * p.y);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);

                f = f * f * (3.0 - 2.0 * f);

                float a = hash(i);
                float b = hash(i + float2(1,0));
                float c = hash(i + float2(0,1));
                float d = hash(i + float2(1,1));

                return lerp(
                    lerp(a,b,f.x),
                    lerp(c,d,f.x),
                    f.y
                );
            }

            float fbm(float2 p)
            {
                float value = 0;

                value += noise(p) * 0.5;

                p = p * 2.03 + 14.7;
                value += noise(p) * 0.25;

                p = p * 2.01 + 8.3;
                value += noise(p) * 0.125;

                return value;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;

                float time = _Time.y * _Speed;

                float2 p = uv * 2.0 - 1.0;

                float2 noiseUV =
                    uv * _NoiseScale;

                noiseUV +=
                    i.worldPos.xz * 0.18;

                noiseUV.y -= time;

                float turbulence = fbm(noiseUV);

                float detail = noise(
                    noiseUV * 2.4 +
                    float2(time * 0.3, -time)
                );

                float distortion =
                    (turbulence - 0.44) *
                    _Distortion;

                p.x += distortion;
                p.y += (detail - 0.5) *
                    _Distortion * 0.5;

                float distanceFromCentre = length(p);

                float flame =
                    1.0 - distanceFromCentre;

                flame +=
                    (turbulence - 0.4) * 0.9;

                flame +=
                    (detail - 0.5) * 0.25;

                float core =
                    smoothstep(0.3, 0.95, flame);

                float3 outer =
                    float3(0.9, 0.045, 0.002);

                float3 middle =
                    float3(1.0, 0.42, 0.015);

                float3 inner =
                    float3(1.0, 0.94, 0.58);

                float3 fireColor = lerp(
                    outer,
                    middle,
                    smoothstep(0.02, 0.6, flame)
                );

                fireColor = lerp(
                    fireColor,
                    inner,
                    core
                );

                fireColor *= lerp(
                    float3(1,1,1),
                    i.color.rgb,
                    0.55
                );

                fireColor *= _Intensity;

                float alpha =
                    smoothstep(0.02, 0.48, flame);

                float edgeFade =
                    1.0 - smoothstep(
                        0.72,
                        1.0,
                        length(uv * 2.0 - 1.0)
                    );

                alpha *= edgeFade;
                alpha *= i.color.a;
                alpha *= _Opacity;

                return float4(
                    fireColor,
                    saturate(alpha)
                );
            }

            ENDCG
        }
    }
}