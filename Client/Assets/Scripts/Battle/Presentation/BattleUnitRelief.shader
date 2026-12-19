Shader "MyDefense/Battle/Unit Relief"
{
    Properties { _MainTex ("Artwork", 2D) = "white" {} _PresentationDim ("Presentation dim",Range(0,1))=1 }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off
        ZWrite On
        AlphaToMask On
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _PresentationDim;
            sampler2D _PreviousTex;
            float4 _PreviousRect;
            float4 _PoseMotion;
            float _PreviousWeight;
            float4 _PreviousGeometry;
            struct VertexInput { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 pose : TEXCOORD1; };
            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float2 uv : TEXCOORD1; float2 pose : TEXCOORD2; };
            Varyings Vert(VertexInput input)
            {
                Varyings output;
                float upper = smoothstep(.08, .92, input.pose.y);
                input.position.x += _PreviousWeight * (input.position.x * _PreviousGeometry.x + _PreviousGeometry.y);
                input.position.x += upper * _PoseMotion.x;
                input.position.y += upper * (_PoseMotion.y + (input.pose.x - .5) * _PoseMotion.z);
                output.position = UnityObjectToClipPos(input.position);
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.uv = input.uv;
                output.pose = input.pose;
                return output;
            }
            fixed4 Frag(Varyings input) : SV_Target
            {
                fixed4 paint = tex2D(_MainTex, input.uv);
                if (_PreviousWeight > 0)
                {
                    fixed4 old = tex2D(_PreviousTex, _PreviousRect.xy + input.pose * _PreviousRect.zw);
                    float alpha = lerp(paint.a, old.a, _PreviousWeight);
                    paint.rgb = lerp(paint.rgb * paint.a, old.rgb * old.a, _PreviousWeight) / max(alpha, .001);
                    paint.a = alpha;
                }
                float coverage=saturate((paint.a-.43)/max(fwidth(paint.a),.20)+.5);
                clip(coverage-.001);
                paint.a=coverage;
                float diffuse = saturate(dot(normalize(input.normal), normalize(float3(-.45, .8, -.55))));
                // Cool bounce from the deck at the hem, soft overhead light over the original paint.
                float height = smoothstep(.05, .82, input.pose.y);
                paint.rgb *= lerp(float3(.74, .81, .89), float3(.95, .97, 1), height) * lerp(.93, 1.02, diffuse);
                paint.rgb *= _PresentationDim;
                return paint;
            }
            ENDCG
        }
    }
}
