Shader "PlanetFall/Cave Ground Blend"
{
    Properties
    {
        _MainTex ("Rock Colour", 2D) = "white" {}
        [Normal] _BumpMap ("Rock Normal", 2D) = "bump" {}
        _StrataTex ("Banded Rock Colour", 2D) = "gray" {}
        [Normal] _StrataNormal ("Banded Rock Normal", 2D) = "bump" {}
        _Gravel ("Gravel Colour", 2D) = "gray" {}
        [Normal] _GravelNormal ("Gravel Normal", 2D) = "bump" {}
        _GravelSize ("Gravel Repeat in World Units", Range(0.25,8)) = 1.6
        _EdgeSoftness ("Edge Softness", Range(.08,.65)) = .38
        _Coverage ("Banded Rock Coverage", Range(0,1)) = 0.43
        _PatchSize ("Patch Size in World Units", Range(3,100)) = 22
        _Frost ("Ledge Frost", Range(0,1)) = 0.22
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

        sampler2D _MainTex, _BumpMap, _StrataTex, _StrataNormal;
        sampler2D _Gravel, _GravelNormal;
        float _GravelSize, _EdgeSoftness;
        float _PatchSize, _Coverage, _Frost;
        float hashCell(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }
        float patchNoise(float3 p)
        {
            float3 k = floor(p);
            float3 f = frac(p);
            f = f*f*(3.0-2.0*f);
            return lerp(lerp(lerp(hashCell(k),hashCell(k+float3(1,0,0)),f.x),
                             lerp(hashCell(k+float3(0,1,0)),hashCell(k+float3(1,1,0)),f.x),f.y),
                        lerp(lerp(hashCell(k+float3(0,0,1)),hashCell(k+float3(1,0,1)),f.x),
                             lerp(hashCell(k+float3(0,1,1)),hashCell(k+float3(1,1,1)),f.x),f.y),f.z);
        }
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

            float3 p = IN.worldPos / _PatchSize + float3(9.7,2.8,11.6);
            float coarse = patchNoise(p);
            float fine = patchNoise(p*3.1+7.4);
            float field = coarse*.72 + fine*.28;
            float mixRock = smoothstep(.92,1.08,field+_Coverage);
            if (_Coverage <= 0) mixRock = 0;
            if (_Coverage >= 1) mixRock = 1;
            float frost = _Frost*smoothstep(.48,.94,n.y)*smoothstep(.39,.7,fine);

            fixed3 base = tex2D(_MainTex,uvX).rgb*weight.x
                        + tex2D(_MainTex,uvY).rgb*weight.y
                        + tex2D(_MainTex,uvZ).rgb*weight.z;
            fixed3 bands = tex2D(_StrataTex,uvX).rgb*weight.x
                         + tex2D(_StrataTex,uvY).rgb*weight.y
                         + tex2D(_StrataTex,uvZ).rgb*weight.z;
            float slope = n.y + (fine-.5)*.18 + (coarse-.5)*.11;
            float gravel = smoothstep(.77-_EdgeSoftness*.5,.77+_EdgeSoftness*.5,slope);
            float2 gravelUV = IN.worldPos.xz * float2(1,-1) / _GravelSize;
            half3 stone = lerp(base,bands,mixRock);
            half3 gravelColour = tex2D(_Gravel,gravelUV).rgb;
            half3 ground = lerp(stone,gravelColour,gravel);
            frost *= (1.0-gravel*.92);
            o.Albedo = lerp(_Color.rgb*ground,half3(.59,.73,.82),frost);

            half2 nx = lerp(UnpackNormal(tex2D(_BumpMap,uvX)).xy,UnpackNormal(tex2D(_StrataNormal,uvX)).xy,mixRock);
            half2 ny = lerp(UnpackNormal(tex2D(_BumpMap,uvY)).xy,UnpackNormal(tex2D(_StrataNormal,uvY)).xy,mixRock);
            half2 nz = lerp(UnpackNormal(tex2D(_BumpMap,uvZ)).xy,UnpackNormal(tex2D(_StrataNormal,uvZ)).xy,mixRock);
            float3 detail = float3(0,nx.y,-nx.x*side.x)*weight.x
                          + float3(ny.x,0,-ny.y*side.y)*weight.y
                          + float3(nz.x*side.z,nz.y,0)*weight.z;
            half2 gravelDetail = UnpackNormal(tex2D(_GravelNormal,gravelUV)).xy;
            detail = lerp(detail,float3(gravelDetail.x,0,-gravelDetail.y),gravel);
            float3 t = normalize(WorldNormalVector(IN,float3(1,0,0)));
            float3 b = normalize(WorldNormalVector(IN,float3(0,1,0)));
            o.Normal = normalize(float3(dot(detail,t)*_BumpScale,dot(detail,b)*_BumpScale,1));
            o.Metallic = 0;
            o.Smoothness = saturate(_Glossiness + .075*mixRock + .08*frost);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
