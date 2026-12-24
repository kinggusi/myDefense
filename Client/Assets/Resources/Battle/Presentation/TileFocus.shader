Shader "MyDefense/Battle/Tile focus"
{
    Properties
    {
        _AuraStrength ("Foot light", Range(0,1)) = 0.8
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            half _AuraStrength;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Output Vert(Input v)
            {
                Output o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 Frag(Output i) : SV_Target
            {
                // Tile coordinates, bottom left at (0,0). Cut the corners to match the metal rim.
                float2 uv = i.uv;
                float2 edge = abs(uv - .5);
                float inset = max(max(edge.x, edge.y) - .469, edge.x + edge.y - .826);
                half mask = 1 - smoothstep(-.025, .005, inset);
                float2 p = (uv - float2(.5,.185)) / float2(.377,.095);
                float radius = length(p);
                // Keep a subtle fill behind the permanent grade rim, not a second cyan ring.
                float glow = saturate(1 - radius * .68);
                float pointer = saturate(1 - length((uv - float2(.5,.95)) * float2(2.5,4)));
                half3 floor = lerp(half3(.015,.46,.59), half3(.06,.89,.94), saturate(glow + pointer));
                half alpha = .26 + .39 * pointer + .25 * glow * _AuraStrength;
                return half4(floor, mask * saturate(alpha));
            }
            ENDCG
        }
    }
}
