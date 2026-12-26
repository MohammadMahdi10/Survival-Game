Shader "Kingdom/ElementWind"
{
Properties
{
    _Mode ("Mode", Float) = 0
    _Color ("Tint", Color) = (1,1,1,1)
    _Write ("Depth", Float) = 0
    _VictoryFade ("Victory Fade", Range(0,1)) = 1
    _VictorySpin ("Victory Spin", Float) = 0
}
 SubShader
 {
  Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
  Pass
  {
   Cull Off ZWrite [_Write] Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   float _Mode; float4 _Color;
   float _VictoryFade;
   float _VictorySpin;
   struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 p:TEXCOORD1;};
   V vert(appdata_base v){
    V o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy;
    o.p=mul(unity_ObjectToWorld,v.vertex).xyz; return o;
   }
   float hash(float2 p){float3 q=frac(p.xyx*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
   float cloud(float2 p){
    float2 f=frac(p),k=floor(p);f=f*f*(3-2*f);
    return lerp(lerp(hash(k),hash(k+float2(1,0)),f.x),lerp(hash(k+float2(0,1)),hash(k+1),f.x),f.y);
   }
   float4 frag(V i):SV_Target
   {
    float2 uv=i.uv; float3 c=_Color.rgb;
    float t=_Time.y;
    if(_Mode>6.5){
     float3 n=normalize(cross(ddx(i.p),ddy(i.p)));
     float v=.56+.44*abs(dot(n,float3(.31,.84,.42)));
     if (_Mode > 7.5)
        {
            return float4(
                lerp(c * v, float3(.95,1,1), uv.y * .85),
                .91 * _VictoryFade
            );
        }
     return float4(c*v,1);
    }
    if (_Mode > 4.5)
    {
        float2 p = uv * 2 - 1;
        float r = length(p);

        if (_Mode > 5.5)
            return float4(c, 1 - smoothstep(.12, 1, r));

        float angle = atan2(p.y, p.x + .0001);

        float distortion = cloud(p * 7 + t * .15);

        float cracks = abs(
            sin(angle * 7 + distortion * 4 + r * 5)
        );

        cracks = 1 - smoothstep(.015, .12, cracks);

        float mask = 1 - smoothstep(
            .72,
            1,
            r + distortion * .08
        );

        float pulse = .65 + .35 * sin(t * 9);

        float3 warningColor = lerp(
            float3(.35, .015, .005),
            float3(1, .28, .05),
            cracks
        );

        float alpha = mask * (.22 + cracks * .75) * pulse;

        return float4(warningColor, alpha);
    }
    float h = uv.y;

    float a =
        uv.x * 6.2831853
        - t * .43
        - 2 * h
        - _VictorySpin;
    float2 d=float2(cos(a),sin(a));
    float n=cloud(d*4+float2(h*1.3,h*8-t*.34));
    float f=cloud(d*10+float2(t*.64,34*h+n*2));
    float wisps=.63*n+.37*f;
    float alpha=.25+.49*wisps;
    if(_Mode<.5) c=lerp(c,float3(.96,.99,1),wisps);
    else if(_Mode<1.5){
     c=lerp(float3(.37,.43,.51),float3(.74,.81,.89),wisps);
     float arc=1-smoothstep(.001,.012,abs(h-.21-.18*sin(a*3+t)-.12*(f-.5)));
     c+=arc*float3(.36,.75,1); alpha=.36+arc*.52;
    }
    else if(_Mode<2.5){
     float ripple=pow(.5+.5*sin(h*39-t*3+n*6),5);
     c*=.46+.9*ripple;alpha=.23+.38*ripple+.22*wisps;
     return float4(c,alpha);
    }
    else if(_Mode<3.5) c=lerp(float3(.33,.15,.065),float3(1,.8,.44),wisps);
    else {
     float ribbons=pow(.5+.5*cos(4*a+t*3+6*n),4);
     c=lerp(float3(.055,.06,.14),lerp(float3(.24,.85,1),float3(1,.48,.12),.5+.5*sin(a*2+t)),ribbons);
     c+=float3(.12,.55,.2)*pow(f,4); alpha=.64+.3*ribbons;
    }
    float verticalFade =
    1 - smoothstep(.52, 1, h);

    float finalAlpha =
        alpha * verticalFade * _VictoryFade;

    return float4(c, finalAlpha);
   }
   ENDCG
  }
 }
}
