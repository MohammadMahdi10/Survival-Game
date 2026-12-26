Shader "PlanetFall/Cave Rock Triplanar"
{
    Properties
    {
        _MainTex ("Rock Colour", 2D) = "white" {}
        [Normal] _BumpMap ("Rock Normal", 2D) = "bump" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _RepeatSize ("World Units Per Repeat", Range(0.25,12)) = 3
        _BumpScale ("Normal Strength", Range(0,2)) = 0.8
        _Glossiness ("Smoothness", Range(0,1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0
        #include "UnityStandardUtils.cginc"

        sampler2D _MainTex, _BumpMap;
        fixed4 _Color;
        half _RepeatSize, _BumpScale, _Glossiness;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        void vert(inout appdata_full v)
        {
            float3 n = normalize(v.normal);
            float3 axis = abs(n.y) < 0.9 ? float3(0,1,0) : float3(1,0,0);
            v.tangent = float4(normalize(cross(axis,n)),1);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 n = normalize(WorldNormalVector(IN, float3(0,0,1)));
            float3 weight = pow(abs(n), 4.0);
            weight /= max(dot(weight,float3(1,1,1)),0.0001);
            float3 pos = IN.worldPos / max(_RepeatSize,0.01);
            float3 side = step(0.0,n)*2.0-1.0;
            float2 uvX = float2(-pos.z*side.x,pos.y);
            float2 uvY = float2(pos.x,-pos.z*side.y);
            float2 uvZ = float2(pos.x*side.z,pos.y);

            o.Albedo = _Color.rgb * (tex2D(_MainTex,uvX).rgb*weight.x
                                    + tex2D(_MainTex,uvY).rgb*weight.y
                                    + tex2D(_MainTex,uvZ).rgb*weight.z);

            half2 nx = UnpackNormal(tex2D(_BumpMap,uvX)).xy;
            half2 ny = UnpackNormal(tex2D(_BumpMap,uvY)).xy;
            half2 nz = UnpackNormal(tex2D(_BumpMap,uvZ)).xy;
            float3 detail = float3(0,nx.y,-nx.x*side.x)*weight.x
                          + float3(ny.x,0,-ny.y*side.y)*weight.y
                          + float3(nz.x*side.z,nz.y,0)*weight.z;
            float3 t = normalize(WorldNormalVector(IN,float3(1,0,0)));
            float3 b = normalize(WorldNormalVector(IN,float3(0,1,0)));
            o.Normal = normalize(float3(dot(detail,t)*_BumpScale,dot(detail,b)*_BumpScale,1));
            o.Metallic = 0;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
