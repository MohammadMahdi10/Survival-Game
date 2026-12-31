Shader "LowPolyWater/SwampRipple"
{
    Properties
    {
        _BaseColor ("Deep jade", Color) = (0.19,0.42,0.375,0.94)
        _ShallowColor ("Olive shallows", Color) = (0.53,0.61,0.36,0.68)
        _SunTint ("Ripple highlights", Color) = (0.86,0.94,0.73,1)
        _WaveHeight ("Wave height", Range(0,0.25)) = 0.16
        _WaveFrequency ("Wave cycles per second", Range(0,0.6)) = 0.21
        _WaveLength ("Wavelength", Range(12,60)) = 24
        _WaveOrigin ("Wave origin XZ", Vector) = (0,0,0,0)
        _Ripples ("Ripple contrast", Range(0,2)) = 1
        _Speed ("Animation speed", Range(0,3)) = 1
        _ShoreTex ("Pack foam texture", 2D) = "black" {}
        _Foam ("Shore highlights", Range(0,1)) = 0.45
        _Interval ("Seconds between ripples per area", Range(5,40)) = 15
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"

            float4 _BaseColor, _ShallowColor, _SunTint, _WaveOrigin;
            float _Interval, _WaveHeight, _WaveFrequency, _WaveLength, _Ripples, _Speed, _Foam;
            sampler2D _ShoreTex;

            struct Vertex
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 edge : TEXCOORD1;
            };
            struct Data
            {
                float4 pos : SV_POSITION;
                float3 relative : TEXCOORD0;
                float3 surface : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            float displace(float2 p, float depth, float t)
            {
                float d = length(p - _WaveOrigin.xz);
                float a = sin(6.2831853 * (d / _WaveLength + 0.62 * t * _WaveFrequency));
                float b = sin(dot(p,float2(0.17,-0.27)) - t * 0.58);
                return 0.42 * _WaveHeight * (0.68*a + 0.32*b) * smoothstep(0.0,0.28,depth);
            }

            float4 shadeWater(float2 p, float depth, float t, float3 n, float3 dir, float3 daylight, float packFoam)
            {
                float2 cell = floor(p / 17.0);
                float phase = frac(dot(frac(cell * float2(0.1031,0.11369)),float2(51.73,37.61)) + 0.27);
                float clockTime = t / _Interval + phase;
                float age = frac(clockTime) * _Interval;
                float3 seed = frac(float3(cell,floor(clockTime)) * float3(0.1031,0.1030,0.0973) + 0.19);
                seed += dot(seed,seed.yzx + 33.33);
                float2 center = 3.0 + 11.0 * frac((seed.xx + seed.yz) * seed.zy);
                float radius = length(p - cell * 17.0 - center);
                float width = clamp(length(fwidth(p))*0.32,0.065,0.23);
                float offset = radius - age * 0.84;
                float ring = 1.0 - smoothstep(0.0,width,abs(offset));
                ring += 0.38 * (1.0 - smoothstep(0.0,width,abs(offset+0.34)));
                float envelope = smoothstep(0.0,0.36,age) * (1.0-smoothstep(0.65,2.85,age));
                float ripple = ring * envelope * smoothstep(0.04,0.3,depth) * _Ripples;
                float4 water = lerp(_ShallowColor,_BaseColor,smoothstep(0.02,0.83,depth));
                water.rgb *= 1.0 + clamp(n.x-n.z,-0.04,0.04)*1.8;
                float bank = 1.0 - smoothstep(0.03,0.29,depth);
                float foam = bank * packFoam * _Foam * 0.33;
                float fresnel = pow(1.0 - saturate(dot(n,dir)), 3.0);
                water.rgb = lerp(water.rgb,_SunTint.rgb,saturate(foam + ripple*0.32 + 0.06*fresnel));
                water.rgb *= daylight;
                water.a *= smoothstep(0.0,0.045,depth);
                return water;
            }

            Data vert(Vertex v)
            {
                Data o;
                float3 world = mul(unity_ObjectToWorld,v.vertex).xyz;
                float depth = saturate(v.color.a);
                world.y += displace(world.xz,depth,_Time.y*_Speed) * saturate(1.0-v.edge.x);
                o.surface = float3(world.xz,depth);
                o.relative = world - _WorldSpaceCameraPos;
                o.pos = mul(UNITY_MATRIX_VP,float4(world,1.0));
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }

            half4 frag(Data i) : SV_Target
            {
                float3 n = cross(ddy(i.relative),ddx(i.relative));
                n *= (n.y < 0.0 ? -1.0 : 1.0);
                n = normalize(float3(n.x,max(n.y,1e-10),n.z));
                float t = _Time.y * _Speed;
                float2 p = i.surface.xy;
                float3 a = tex2D(_ShoreTex,p*0.16 + t*float2(0.016,0.01)).rgb;
                float3 b = tex2D(_ShoreTex,p*0.23 + t*float2(-0.018,0.012)).rgb;
                float foam = saturate(dot(a*b,float3(0.333,0.333,0.334))-0.125);
                float3 daylight = min(float3(1.1,1.1,1.1), max(0.0, ShadeSH9(float4(0,1,0,1)).rgb) + _LightColor0.rgb * saturate(_WorldSpaceLightPos0.y));
                half4 result = shadeWater(p,i.surface.z,t,n,normalize(-i.relative),daylight,foam);
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
    }
    Fallback Off
}
