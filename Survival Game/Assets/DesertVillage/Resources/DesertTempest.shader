Shader "PlanetFall/Desert Tempest"
{
    Properties
    {
        _Stone ("Stone", Float) = 0
        _Storm ("Storm", Range(0,1)) = 0
        _Rage ("Rage", Range(0,1)) = 0
        _Wind ("Wind", Float) = 0
        _Layer ("Layer", Float) = 0
        _Density ("Wall density", Float) = 1
        _Inside ("Street dust", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent-75" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Storm, _Rage, _Wind, _Stone, _Layer, _Density, _Inside;
            struct InData { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct OutData { float4 pos:SV_POSITION; float3 p:TEXCOORD0; float2 uv:TEXCOORD1; float4 color:COLOR; };
            OutData vert(InData v)
            {
                OutData o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.p=v.vertex.xyz;
                o.uv=v.uv;
                o.color=v.color;
                return o;
            }
            float hash21(float2 p)
            {
                float3 v=frac(p.xyx*float3(.1031,.1030,.0973));
                v+=dot(v,v.yzx+33.33);
                return frac((v.x+v.y)*v.z);
            }
            float dust(float2 p)
            {
                float2 f=frac(p);
                float2 k=floor(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash21(k),hash21(k+float2(1,0)),f.x),
                    lerp(hash21(k+float2(0,1)),hash21(k+1),f.x),f.y);
            }
            float4 frag(OutData i):SV_Target
            {
                if (_Stone > .5)
                {
                    float3 n=normalize(cross(ddx(i.p),ddy(i.p)));
                    float shade=.53+.47*abs(dot(n,float3(.34,.81,.46)));
                    return float4(float3(.32,.15,.065)*shade,1);
                }
                if (_Layer > 1.5)
                {
                    float2 p=i.uv;
                    float softness=saturate(1-dot(p,p));
                    float2 q=float2(2*p.x-_Wind*1.6,3*p.y)+i.color.g*120;
                    float turbulence=dust(q)+.46*dust(q*2.6+_Wind*.28);
                    float opacity=softness*softness*lerp(.4+1.1*turbulence,1.4,i.color.b);
                    float3 tint=lerp(float3(.87,.73,.50),float3(.81,.50,.27),_Rage);
                    tint*=.85+.27*i.color.g+.13*i.color.b;
                    return float4(tint,saturate(i.color.a*opacity*_Inside*_Storm*(1+.3*_Rage)));
                }
                float h=saturate(i.p.y);
                float a=atan2(i.p.z,i.p.x+.00001)+_Wind*(.39+.17*_Layer)-2.2*h+_Layer*1.5;
                float2 spin=float2(cos(a),sin(a));
                float2 q=spin*(3+2*h)+float2(1.5*h,7*h);
                float billow=dust(q)+.42*dust(q*2.7+_Wind*.14);
                float lift=h+.039*(billow-.71)+.018*sin(4*a+7*h);
                float gust=dust(spin*2.6+float2(_Wind*.09,h*5));
                float body=smoothstep(.22,.84,.61*gust+.39*billow);
                float bands=dust(float2(3.3*spin.x+2*spin.y+_Wind*.35,lift*23));
                float grit=dust(float2(18*spin.y+_Wind*3,155*lift+4*spin.x));
                float strand=pow(saturate(.5+.5*sin(lift*75+3*a+billow*2)),4);
                float plume=smoothstep(.23,.87,bands+.14*(grit-.5));
                float sand=.24+.29*body+.27*plume+.15*strand+.12*exp(-abs(i.p.y)*24);
                float light=saturate(.11+.35*billow+.32*bands+.12*grit+.15*strand);
                float3 dark=lerp(float3(.32,.23,.15),float3(.27,.125,.068),_Rage);
                float3 bright=lerp(float3(.98,.83,.61),float3(.94,.58,.32),_Rage);
                float3 col=lerp(dark,bright,light);
                float elevation=normalize(i.p).y;
                float ceiling=smoothstep(.19,.58,elevation);
                float density=saturate(sand*_Density*(1+.1*_Rage));
                if (_Layer<.5)
                {
                    float2 skyUV=i.p.xz/max(.22,i.p.y);
                    float2 flow=skyUV*1.4+float2(-.09,.045)*_Wind;
                    float clouds=.68*dust(flow)+.24*dust(flow*2.9)+.08*dust(flow*7);
                    float3 zenith=lerp(float3(.38,.41,.43),float3(.32,.27,.26),_Rage);
                    float3 horizon=lerp(float3(.86,.75,.59),float3(.76,.48,.32),_Rage);
                    float3 sky=lerp(horizon,zenith,smoothstep(.36,1,elevation));
                    sky*=.7+.57*clouds;
                    col=lerp(col,sky,ceiling);
                    density=lerp(density,1,ceiling);
                }
                else density*=.66*(1-ceiling);
                float alpha=density*smoothstep(0,1,saturate(_Storm*(1.28-.28*body)));
                return float4(col,alpha);
            }
            ENDCG
        }
    }
}
