Shader "Kingdom/DragonOmen"
{
    Properties
    {
        _Element ("Element", Color) = (1,0.5,0.1,1)
        _Wave ("Burst", Float) = 0
        _Ring ("Ring", Float) = 1
        _Charge ("Charge", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent-20"
            "RenderType"="Transparent"
        }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"

            float4 _Element;
            float _Wave;
            float _Ring;
            float _Charge;

            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Output vert(appdata_base v)
            {
                Output o;

                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;

                return o;
            }

            float4 frag(Output i) : SV_Target
            {
                float2 p = i.uv * 2 - 1;
                float r = length(p);

                float radius = max(0.001, _Ring);

                float d = abs(r / radius - 0.91);

                float aa = clamp(fwidth(d), 0.002, 0.04);

                float ringLine =
                    1 - smoothstep(0.018, 0.018 + aa, d);

                float3 color = lerp(
                    float3(1, 0.09, 0.035),
                    _Element.rgb,
                    saturate(_Charge * 2)
                );

                float pulse =
                    0.7 + 0.3 * sin(_Time.y * 10);

                float alpha = 0.88 * ringLine;

                alpha += _Charge * pulse *
                    exp(-13 * d);

                // Resurrection shockwave
                if (_Wave > 0)
                {
                    float waveRadius =
                        0.96 * (1 - (1-_Wave)*(1-_Wave));

                    float x = waveRadius - r;

                    float fade =
                        1 - smoothstep(0.55, 1, _Wave);

                    float edge = exp(-95 * abs(x));

                    float rays = pow(
                        abs(cos(16 * atan2(
                            p.y, p.x + 0.00001))),
                        6
                    );

                    float trail =
                        smoothstep(-0.012, 0.01, x) *
                        exp(-11 * max(0, x));

                    float glow = fade *
                        (edge + trail * (0.55 + 0.4 * rays));

                    color = lerp(
                        color,
                        lerp(
                            _Element.rgb,
                            float3(1,1,1),
                            edge * 0.85
                        ),
                        saturate(glow * 5)
                    );

                    alpha += glow;
                }

                return float4(color, saturate(alpha));
            }

            ENDCG
        }
    }
}