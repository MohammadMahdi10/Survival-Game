Shader "LowPolyWater/SwampWaterShaded"
{
    Properties
    {
        _BaseColor ("Deep water", Color) = (0.145,0.248,0.181,0.94)
        _ShallowColor ("Shallow water", Color) = (0.37,0.43,0.25,0.56)
        _WaveHeight ("Wave height (metres)", Range(0,0.25)) = 0.075
        _WaveFrequency ("Wave cycles per second", Range(0,0.6)) = 0.14
        _WaveLength ("Wavelength (metres)", Range(4,80)) = 26
        _WaveOrigin ("Wave origin (world XZ)", Vector) = (0,0,0,0)
        _FacetStrength ("Facet contrast", Range(0,7)) = 3.5
        _SpecColor ("Highlight colour", Color) = (0.13,0.15,0.095,1)
        _Shininess ("Shininess", Range(1,90)) = 24
        _ShoreTex ("Pack shore and foam texture", 2D) = "black" {}
        _BumpTiling ("Foam tiling", Vector) = (0.08,0.08,0.115,0.115)
        _BumpDirection ("Foam drift", Vector) = (2,1.3,-1.6,1)
        _Foam ("Foam (intensity, cutoff)", Vector) = (0.14,0.125,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest LEqual
            ZWrite Off
            Cull Off
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"

            sampler2D _ShoreTex;
            float4 _BaseColor, _ShallowColor, _WaveOrigin;
            float4 _BumpTiling, _BumpDirection, _Foam;
            float _WaveHeight, _WaveFrequency, _WaveLength, _Shininess, _FacetStrength;

            struct WaterVertex
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 edge : TEXCOORD1;
            };

            struct WaterData
            {
                float4 pos : SV_POSITION;
                float3 relative : TEXCOORD0;
                float4 bumpCoords : TEXCOORD1;
                float depth : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            WaterData vert(WaterVertex v)
            {
                WaterData o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float d = length(world.xz - _WaveOrigin.xz);
                float phase = frac(d / max(0.01, _WaveLength) + _Time.y * _WaveFrequency);
                float wave = sin(6.2831853 * phase);
                float ripple = sin(6.2831853 * frac(dot(world.xz,float2(0.57,-0.82))
                    / max(0.01, _WaveLength * 0.73) + _Time.y * _WaveFrequency * 0.79));
                o.depth = saturate(v.color.a);
                float mask = smoothstep(0.0,0.36,o.depth) * saturate(1.0 - v.edge.x);
                world.y += _WaveHeight * (0.74 * wave + 0.26 * ripple) * mask;
                o.relative = world - _WorldSpaceCameraPos;
                o.bumpCoords = (world.xzxz + _Time.x * _BumpDirection) * _BumpTiling;
                o.pos = mul(UNITY_MATRIX_VP, float4(world,1.0));
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }

            half4 frag(WaterData i) : SV_Target
            {
                float3 n = cross(ddy(i.relative),ddx(i.relative));
                n *= n.y < 0.0 ? -1.0 : 1.0;
                n = normalize(float3(n.x * _FacetStrength,max(n.y,1e-10),n.z * _FacetStrength));
                float3 lightVector = _WorldSpaceLightPos0.xyz - (i.relative + _WorldSpaceCameraPos) * _WorldSpaceLightPos0.w;
                float3 lightDir = lightVector * rsqrt(max(dot(lightVector,lightVector),0.0001));
                float3 viewDir = normalize(-i.relative);
                half4 tint = lerp(_ShallowColor,_BaseColor,smoothstep(0.0,1.0,i.depth));
                half diffuse = saturate(dot(n,lightDir));
                half spec = pow(saturate(dot(reflect(-lightDir,n),viewDir)),_Shininess);
                half3 illumination = UNITY_LIGHTMODEL_AMBIENT.rgb + _LightColor0.rgb * diffuse;
                half3 water = tint.rgb * illumination + _SpecColor.rgb * _LightColor0.rgb * spec * diffuse;
                float2 a = i.bumpCoords.xy * 2.0;
                float2 b = i.bumpCoords.zw * 2.0;
                half3 foam = saturate(tex2D(_ShoreTex,a).rgb * tex2D(_ShoreTex,b).rgb - _Foam.y);
                half shore = 1.0 - smoothstep(0.04,0.55,i.depth);
                water += foam * _Foam.x * shore * illumination;
                half4 result = half4(water,tint.a * smoothstep(0.0,0.035,i.depth));
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
    }
    Fallback Off
}
