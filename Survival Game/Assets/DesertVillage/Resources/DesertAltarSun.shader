Shader "PlanetFall/Desert Altar Sun"
{
    Properties { _Power ("Power",Float) = 0.65 }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Power;
            struct data {float4 pos:SV_POSITION; float2 uv:TEXCOORD0;};
            data vert(appdata_base v)
            {
                data o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=2*v.texcoord.xy-1;
                return o;
            }
            float4 frag(data i):SV_Target
            {
                float2 p=i.uv;
                float t=_Time.y;
                float r=length(p);
                float a=atan2(p.y,p.x+.00001);
                float d=min(abs(r-.235),abs(r-.31));
                float spoke=abs(frac(a*1.9098593+t*.13)-.5);
                float ray=max(spoke*.34+abs(r-.43)*.56-.053,.353-r);
                d=min(d,ray);
                d=min(d,abs(abs(p.x)*1.4+abs(p.y)-.15)*.72);
                float glow=exp(-max(0,d)*26)*(.72+.19*sin(3*t));
                float sparks=0;
                for(int k=0;k<14;k++)
                {
                    float progress=frac(t*(.19+.053*(k%3))+k*.618);
                    float2 q=float2(sin(9.7*k+progress*1.4)*.72,1.86*progress-.93);
                    float2 v=abs(p-q);
                    sparks+=sin(progress*3.14159)*exp(-65*(v.x+v.y*.54));
                }
                float core=saturate(1-smoothstep(.005,.017,d)+sparks*2);
                float3 col=lerp(float3(1,.44,.025),float3(1.4,1.17,.47),core);
                return float4(col,saturate((core+glow*.63+sparks)*_Power));
            }
            ENDCG
        }
    }
}
