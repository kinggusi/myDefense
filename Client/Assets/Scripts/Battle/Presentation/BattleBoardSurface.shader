Shader "MyDefense/Battle/Board Surface"
{
    Properties
    {
        _MainTex ("Painted floor", 2D) = "white" {}
        _OrbitalSky ("Orbital environment", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        ZWrite On
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local __ BATTLE_ORBITAL_SKY
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct SurfaceVertex
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                #if defined(BATTLE_ORBITAL_SKY)
                float2 edge : TEXCOORD1;
                float4 screen : TEXCOORD2;
                #endif
            };
            sampler2D _OrbitalSky;
            float4 _OrbitalSky_TexelSize;
            float4 _ArenaXZ;
            SurfaceVertex Vert(appdata_img input)
            {
                SurfaceVertex output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord;
                #if defined(BATTLE_ORBITAL_SKY)
                float2 world = mul(unity_ObjectToWorld, input.vertex).xz;
                output.edge = (world - _ArenaXZ.xy) / _ArenaXZ.zw;
                output.screen = ComputeScreenPos(output.position);
                #endif
                return output;
            }
            fixed4 Frag(SurfaceVertex input) : SV_Target
            {
                fixed4 floorColor = tex2D(_MainTex, input.uv);
                #if defined(BATTLE_ORBITAL_SKY)
                float2 screen = input.screen.xy / input.screen.w;
                float displayAspect = _ScreenParams.x / _ScreenParams.y;
                float artAspect = _OrbitalSky_TexelSize.z / _OrbitalSky_TexelSize.w;
                float2 visible = min(float2(1, 1), float2(displayAspect / artAspect, artAspect / displayAspect));
                // Keep the planet on the right of the authored panorama within a portrait crop.
                float2 skyUv = screen * visible + (1.0 - visible) * float2(.79, .53);
                fixed4 sky = tex2D(_OrbitalSky, skyUv);
                float2 edge = abs(input.edge);
                // The rim can have cutouts. Keep the world-space fade for the
                // oversized backing quad and legacy opaque terrain.
                float coverage = floorColor.a * (1.0 - smoothstep(.935, 1.0, max(edge.x, edge.y)));
                return fixed4(lerp(sky.rgb, floorColor.rgb, coverage), 1.0);
                #else
                return floorColor;
                #endif
            }
            ENDCG
        }
    }
}
