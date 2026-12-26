Shader "PlanetFall/Plains Storm"
{
    Properties { _Cloud("Turbulence",2D)="white" {}
        _Spin("Rotation", Float)=0
        _Fury("Phase transition", Range(0,1))=0
        _Depth("Depth",Float)=0
        _Solid("Solid",Float)=0
        _Tint("Tint",Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite [_Depth] Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _Cloud; float _Spin; float _Fury; float4 _Origin; float4 _Tint; float _Solid;
            struct Input { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
            struct V { float4 pos:SV_POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; float2 localXZ:TEXCOORD1; float3 dir:TEXCOORD2; };
            V vert(Input v)
            {
                V o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.dir=v.vertex.xyz-_WorldSpaceCameraPos;
                if(v.uv.x < -5 && _Solid<.5)
                {
                    #if defined(UNITY_REVERSED_Z)
                    o.pos.z=0;
                    #else
                    o.pos.z=o.pos.w;
                    #endif
                }
                o.color=v.color*_Tint;
                o.uv=v.uv;
                o.localXZ=v.vertex.xz-_Origin.xy;
                return o;
            }
            float4 frag(V i):SV_Target
            {
                if(_Solid>.5) return _Tint;
                if(i.uv.x < -5)
                {
                    float3 d=normalize(i.dir);
                    float2 q=d.xz/(1.15+max(0,d.y))+_Time.y*float2(.013,-.007);
                    float clouds=tex2D(_Cloud,.56*q).r*.82+tex2D(_Cloud,q*1.3).r*.18;
                    float3 grey=lerp(float3(.32,.355,.39),float3(.135,.16,.20),saturate(d.y));
                    float3 thunder=lerp(float3(.135,.235,.33),float3(.045,.105,.18),saturate(d.y));
                    grey=lerp(grey,thunder,smoothstep(.28,1,_Fury));
                    grey+=(clouds-.5)*.13;
                    #ifndef UNITY_COLORSPACE_GAMMA
                    grey=GammaToLinearSpace(grey);
                    #endif
                    return float4(grey,i.color.a*.94);
                }
                if(i.uv.x>2)
                {
                    float2 p=i.uv-float2(4,0);
                    float edge=saturate(1-dot(p,p));
                    float2 q=p*float2(.19,.31)+float2(i.color.g*7-_Spin*.29,i.color.g*5);
                    float gust=tex2D(_Cloud,q).r+.42*tex2D(_Cloud,q*float2(2,3)+_Spin*.07).r;
                    float3 mist=lerp(float3(.63,.67,.69),float3(.34,.56,.72),smoothstep(0,.5,_Fury))*(.84+.24*i.color.g);
                    #ifndef UNITY_COLORSPACE_GAMMA
                    mist=GammaToLinearSpace(mist);
                    #endif
                    return float4(mist,edge*edge*i.color.a*smoothstep(.19,1.02,gust));
                }
                if(i.uv.x < -1.5)
                {
                    float layer=i.color.g;
                    // Project the entire vault onto one disc. No angular UV seam
                    // or planar sky texture, even when looking directly overhead.
                    float h=i.uv.y;
                    float2 xz=i.localXZ*_Origin.z;
                    float3 ray=normalize(float3(xz,h));
                    float2 disc=ray.xy/(1+ray.z);
                    float r2=dot(disc,disc);
                    float angle=-_Spin*(.38+.17*layer)+2.05*r2+1.9*layer;
                    float sn=sin(angle),cs=cos(angle);
                    float2 swirl=float2(cs*disc.x-sn*disc.y,sn*disc.x+cs*disc.y);
                    float2 drift=float2(.019,-.013)*_Spin;
                    float2 warp=float2(tex2D(_Cloud,swirl*.57+drift).r,
                        tex2D(_Cloud,swirl*.69-drift+.37).r)-.5;
                    float2 p=swirl*.64+.14*warp;
                    float billow=tex2D(_Cloud,p+drift*.75).r;
                    float curl=tex2D(_Cloud,1.8*p-drift+warp*.12).r;
                    float cloud=.83*billow+.17*curl;
                    float2 lane=float2(.38*swirl.x+.23*swirl.y,
                        r2*1.25+.22*warp.y+.13*cloud+_Spin*.073);
                    float wisps=tex2D(_Cloud,lane).r;
                    float wind=smoothstep(.04,.82,r2);
                    float value=lerp(cloud,.61*cloud+.39*wisps,wind);
                    float3 smoke=lerp(float3(.47,.50,.525),float3(.72,.745,.76),value);
                    // A diffuse front climbs from the ground to the crown once.
                    float front=saturate(h/1.36+.16*(cloud-.5));
                    float fury=smoothstep(0,.44,_Fury-.56*front);
                    float3 stormBlue=lerp(float3(.075,.19,.31),float3(.28,.56,.78),value);
                    float crest=4*fury*(1-fury);
                    smoke=lerp(smoke,stormBlue,fury)+float3(.02,.085,.125)*crest;
                    float density=layer<.5 ? lerp(.15,.38,wind)+.19*(value-.5) : .055+.14*value;
                    #ifndef UNITY_COLORSPACE_GAMMA
                    smoke=GammaToLinearSpace(smoke);
                    #endif
                    return float4(smoke,density*i.color.a);
                }
                float d=abs(i.uv.y);
                float core=1-smoothstep(.055,.20,d);
                float halo=exp(-d*3.15);
                float special=step(.5,i.uv.x);
                return float4(i.color.rgb+special*core*1.15,i.color.a*lerp(1,saturate(core+halo),special));
            }
            ENDCG
        }
    }
}
