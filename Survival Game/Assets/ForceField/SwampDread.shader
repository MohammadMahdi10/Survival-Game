Shader "PlanetFall/Swamp Dread"
{
    Properties
    {
        _Mist ("Deep mist", Color) = (0.045,0.145,0.118,1)
        _Sap ("Poison sap", Color) = (0.58,0.86,0.14,1)
        _Opacity ("Mist opacity", Range(0,1)) = 0.66
        _Glow ("Glow strength", Range(0,3)) = 1.35
        _Speed ("Pulse speed", Range(0,2)) = 1
        [HideInInspector] _Visibility ("Visibility", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Mist, _Sap;
            float _Opacity, _Glow, _Speed, _Visibility;

            struct v2f { float4 pos : SV_POSITION; float3 local : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.local = vertex.xyz;
                return o;
            }

            float4 shade(float u, float h, float t)
            {
                float tau = 6.2831853;
                float a = tau*u;
                float pulse = pow(max(0.0,cos(t*2.15)),8.0);
                float fog = 0.5 + 0.25*sin(a*7.0+h*15.0+t) + 0.25*cos(a*11.0-h*24.0-t*0.7);
                float belt = 1.0-smoothstep(0.48,0.94,abs(h));
                float drift = 0.09*sin(15.0*h+a*4.0+t*0.5)+0.045*sin(32.0*h-a*5.0);
                float x = u*24.0+drift;
                float id = floor(x);
                float seed = frac((id+24.0)*7.0/24.0);
                float rise = (abs(h)+0.01)/(0.21+seed*0.48);
                float width = 0.19*max(0.0,1.0-rise);
                float b = frac(x)-0.5;
                float tooth = frac(h*11.0+seed);
                float thorn = max(0.0,1.0-abs(tooth-0.5)*4.0);
                float side = sin(h*34.55752+seed*3.14159);
                float dist = abs(b)-width*(1.0+thorn*max(0.0,sign(b)*side)*1.65);
                float taper = 1.0-smoothstep(0.82,1.0,rise);
                float root = (1.0-smoothstep(-0.006,0.009,dist))*taper;
                float sap = (1.0-smoothstep(0.0,0.022,abs(dist)))*taper;
                float wave = abs(h-0.018*sin(a*9.0+t)-0.012*cos(a*17.0-t));
                float rim = exp(-wave*45.0)+0.55*exp(-abs(wave-0.04)*140.0);
                float scan = exp(-abs(frac(h*3.0-t*0.17+fog*0.13)-0.5)*40.0);
                float energy = (rim+sap*0.7+scan*0.17)*(0.68+0.47*pulse)*belt;
                float3 col = _Mist.rgb*(0.48+fog*0.8)*(1.0-root*0.92);
                col += _Sap.rgb*_Glow*energy*(1.0-root*0.7);
                float alpha = _Opacity*(0.38+0.5*belt+0.2*fog)+root*0.52+energy*0.65;
                return float4(col,saturate(alpha)*saturate(_Visibility));
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 p = normalize(i.local);
                float u = atan2(p.z,p.x+0.000001)*0.15915494+0.5;
                return shade(u,p.y,_Time.y*_Speed);
            }
            ENDCG
        }
    }
    Fallback Off
}
