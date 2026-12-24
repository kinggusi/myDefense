Shader "MyDefense/Battle/DNA orbit"
{
    Properties
    {
        _Tint ("Mutation", Color) = (1,1,1,1)
        _Phase ("Phase", Float) = 0
        _Facets ("Orbit accents", Float) = 2
        _Size ("World width and height", Vector) = (1,.8,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            float4 _Tint, _Size;
            float _Phase, _Facets;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Output Vert(Input v)
            {
                Output o;
                float3 foot = UnityObjectToViewPos(float3(0,0,0));
                // Project around the foot in world units even on a flattened board.
                // Keep the rising wisps above the actual board depth. Frag masks
                // the rear arc at the center so no bright stroke crosses the body.
                foot.xy += float2(v.vertex.x, v.vertex.y - .125) * _Size.xy;
                foot.z += .38;
                o.position = mul(UNITY_MATRIX_P, float4(foot,1));
                o.uv = v.uv;
                return o;
            }

            fixed4 Frag(Output input) : SV_Target
            {
                float2 p = float2(input.uv.x * 2 - 1, input.uv.y);
                float2 ring = float2(p.x / .805, (p.y - .26) / .175);
                float radius = length(ring);
                float2 n = ring / max(radius,.001);
                float2 head = float2(cos(_Phase), sin(_Phase));
                float sweep = abs(dot(n,head));
                float d = abs(radius - 1);
                float aa = clamp(fwidth(radius), .03, .23);
                float band = 1 - smoothstep(.04, .105 + aa, d);
                float halo = saturate(1 - d * 1.7);
                float accents = pow(saturate(.5 + .5*cos(n.x*_Facets*3.14 + _Phase)), 4);
                float light = band * (.34 + .45 * sweep + .21 * accents) + .19 * halo * halo;

                // A pair of tapered wisps carries a four-point glint up either side.
                float t = saturate((p.y - .19) / .76);
                float side = p.x < 0 ? -1 : 1;
                float edge = .80 + .05 * sin(5*t + _Phase*side) - .23*t*t;
                float x = abs(abs(p.x) - edge);
                float tail = (1-smoothstep(.014, .10, x)) * (1-t) * smoothstep(.15,.29,p.y);
                float glintHeight = .585 + .155 * sin(_Phase*1.7 + side*1.2);
                float star = saturate(1 - (x * 5.2 + abs(p.y - glintHeight) * 4.2));
                float fade = smoothstep(0,.065,p.y) * (1-smoothstep(.90,1,p.y));
                fade *= 1 - smoothstep(.23,.44,p.y) * (1 - smoothstep(.38,.69,abs(p.x)));
                float3 tint = _Tint.rgb / max(.08,max(_Tint.r,max(_Tint.g,_Tint.b)));
                // A low, broken rim at the foot keeps the mutation legible on crowded boards.
                // The body and its attachments carry the silhouette above it.
                float3 rgb = lerp(tint,1,.055) * (light + .26*tail + .24*star*star);
                rgb += (.32 * band * sweep * sweep + .18 * star * star) * lerp(tint,1,.7);
                return float4(rgb,fade * .42);
            }
            ENDCG
        }
    }
}
