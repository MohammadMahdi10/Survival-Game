Shader "Stranded/GridBuildPreview"
{
    Properties { _Color ("Tint",Color) = (0,1,0,0.42) }
    SubShader
    {
        Tags { "Queue"="Transparent+30" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct Data { float4 vertex:SV_POSITION; float light:TEXCOORD0; };
            Data vert(appdata_base v)
            {
                Data o;
                o.vertex=UnityObjectToClipPos(v.vertex);
                o.light=0.65+0.35*abs(dot(UnityObjectToWorldNormal(v.normal),normalize(float3(.21,1,.53))));
                return o;
            }
            fixed4 frag(Data i):SV_Target { return fixed4(_Color.rgb*i.light,_Color.a); }
            ENDCG
        }
    }
}
