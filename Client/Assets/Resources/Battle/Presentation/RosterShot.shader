Shader "MyDefense/Battle/Roster shot"
{
    Properties
    {
        [PerRendererData] _MainTex ("Effect", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment Paint
            #pragma multi_compile_instancing
            #include "UnitySprites.cginc"
            fixed4 Paint(v2f input) : SV_Target
            {
                fixed4 ink = SampleSpriteTexture(input.texcoord);
                // Preserve the painted light and hot core, even on sheets with a strong base hue.
                half peak = max(ink.r,max(ink.g,ink.b));
                half neutral = min(ink.r,min(ink.g,ink.b));
                half3 colored = lerp(input.color.rgb * peak, peak.xxx, neutral * .85);
                half3 rgb = lerp(ink.rgb * input.color.rgb, colored, .84);
                half opacity = ink.a * input.color.a;
                return fixed4(rgb * opacity, opacity);
            }
            ENDCG
        }
    }
}
