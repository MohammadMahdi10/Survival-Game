Shader "PlanetFall/Exploration Map"
{
    Properties
    {
        [PerRendererData]
        _MainTex ("Terrain", 2D) = "white" {}

        _Color ("Tint", Color) = (1,1,1,1)

        _CloudLight ("Cloud Highlights", Color)
            = (0.98,0.98,0.96,1)

        _CloudMiddle ("Cloud Midtones", Color)
            = (0.84,0.89,0.93,1)

        _CloudShadow ("Cloud Shadows", Color)
            = (0.66,0.75,0.84,1)

        _CloudScale ("Cloud Scale", Range(0.05,1))
            = 0.23

        _CloudSpeed ("Cloud Speed", Range(0,2))
            = 0.35

        _CloudDetail ("Cloud Detail", Range(0,1))
            = 0.42

        _EdgeStrength ("Fog Edge Variation", Range(0,1))
            = 0.35

        _PaperStrength ("Paper Grain", Range(0,0.15))
            = 0.025

        _TerrainContrast ("Terrain Contrast", Range(0.5,2))
            = 1.1

        _TerrainSaturation ("Terrain Saturation", Range(0,2))
            = 0.95

        _Circular ("Circular Minimap", Float) = 0

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)]
        _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]

        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
            };

            sampler2D _MainTex;
            sampler2D _ExplorationNoise;

            float4 _Color;

            float4 _CloudLight;
            float4 _CloudMiddle;
            float4 _CloudShadow;

            float4 _ClipRect;

            float _CloudScale;
            float _CloudSpeed;
            float _CloudDetail;
            float _EdgeStrength;

            float _PaperStrength;
            float _TerrainContrast;
            float _TerrainSaturation;

            float _ExplorationTime;
            float _Circular;

            float4 _ExplorationMiniUV;

            v2f vert(appdata input)
            {
                v2f output;

                output.worldPosition = input.vertex;

                output.vertex =
                    UnityObjectToClipPos(input.vertex);

                output.uv = input.uv;

                output.color = input.color * _Color;

                return output;
            }

            float Clouds(float2 uv, float time)
            {
                float2 p = uv * _CloudScale;

                float2 movementA =
                    float2(time * 0.0025, time * 0.0012);

                float2 movementB =
                    float2(-time * 0.0015, time * 0.002);

                float broad = tex2D(
                    _ExplorationNoise,
                    p + movementA
                ).r;

                float medium = tex2D(
                    _ExplorationNoise,
                    p * 2.1 + movementB + 0.34
                ).g;

                float detail = tex2D(
                    _ExplorationNoise,
                    p * 5.3 - movementA * 0.6
                ).b;

                float fine = tex2D(
                    _ExplorationNoise,
                    p * 11.2 + movementB * 0.35
                ).r;

                float cloud =
                    broad * 0.54 +
                    medium * 0.28 +
                    detail * 0.13 +
                    fine * 0.05;

                return smoothstep(0.24, 0.76, cloud);
            }

            float3 CloudColour(float cloud)
            {
                float3 lower = lerp(
                    _CloudShadow.rgb,
                    _CloudMiddle.rgb,
                    smoothstep(0.0, 0.55, cloud)
                );

                return lerp(
                    lower,
                    _CloudLight.rgb,
                    smoothstep(0.38, 1.0, cloud)
                );
            }

            float3 TerrainColour(float3 terrain, float2 uv)
            {
                float luminance = dot(
                    terrain,
                    float3(0.299, 0.587, 0.114)
                );

                terrain = lerp(
                    luminance.xxx,
                    terrain,
                    _TerrainSaturation
                );

                terrain =
                    (terrain - 0.5) *
                    _TerrainContrast + 0.5;

                float grain = tex2D(
                    _ExplorationNoise,
                    uv * 8.0
                ).b;

                terrain +=
                    (grain - 0.5) * _PaperStrength;

                return saturate(terrain);
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float2 uv = input.uv;

                float2 worldUV = uv;

                if (_Circular > 0.5)
                {
                    worldUV =
                        _ExplorationMiniUV.xy +
                        (uv - 0.5) *
                        _ExplorationMiniUV.zw;
                }

                float4 mapData = tex2D(_MainTex, uv);

                float time =
                    _ExplorationTime * _CloudSpeed;

                float cloud = Clouds(worldUV, time);

                float wisps = tex2D(
                    _ExplorationNoise,
                    worldUV * 2.3 +
                    float2(time * 0.003, 0)
                ).g;

                cloud = saturate(
                    cloud +
                    (wisps - 0.5) *
                    _CloudDetail * 0.35
                );

                float3 fogColour = CloudColour(cloud);

                float visibility = mapData.a;

                // Keep fully revealed areas permanently clear.
                float boundary =
                    4.0 * visibility *
                    (1.0 - visibility);

                visibility +=
                    (cloud - 0.5) *
                    _EdgeStrength *
                    boundary;

                visibility = smoothstep(
                    0.04,
                    0.96,
                    saturate(visibility)
                );

                float3 terrain = TerrainColour(
                    mapData.rgb,
                    worldUV
                );

                float3 finalColour = lerp(
                    fogColour,
                    terrain,
                    visibility
                );

                // Soft illuminated discovery boundary.
                float rim =
                    4.0 * visibility *
                    (1.0 - visibility);

                finalColour +=
                    rim * float3(0.028, 0.025, 0.018);

                float alpha = input.color.a;

                if (_Circular > 0.5)
                {
                    float radius =
                        length(uv - 0.5);

                    alpha *= 1.0 - smoothstep(
                        0.493,
                        0.5,
                        radius
                    );
                }

                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(
                    input.worldPosition.xy,
                    _ClipRect
                );
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha - 0.001);
                #endif

                return float4(
                    finalColour * input.color.rgb,
                    alpha
                );
            }

            ENDCG
        }
    }
}