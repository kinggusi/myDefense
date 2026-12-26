Shader "MyDefense/Battle/Unit Relief"
{
    Properties { _MainTex ("Artwork", 2D) = "white" {} _PresentationDim ("Presentation dim",Range(0,1))=1 }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off
        ZWrite On
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _PresentationDim;
            float _BoardRelief;
            float4 _RankLight;
            float _BreathOffset;
            sampler2D _PreviousTex;
            sampler2D _GraftTex;
            float4 _DnaForm, _GraftLeft, _GraftRight;
            float _DnaBelly;
            float4 _PreviousRect;
            float4 _PoseMotion;
            float4 _PartMotion;
            float _PreviousWeight;
            float4 _PreviousGeometry;
            struct VertexInput { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 pose : TEXCOORD1; };
            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float2 uv : TEXCOORD1; float2 pose : TEXCOORD2; };
            Varyings Vert(VertexInput input)
            {
                Varyings output;
                float upper = smoothstep(.08, .92, input.pose.y);
                input.position.x += _PreviousWeight * (input.position.x * _PreviousGeometry.x + _PreviousGeometry.y);
                input.position.y += _PreviousWeight * (input.position.y * _PreviousGeometry.z + _PreviousGeometry.w);
                float2 growth = _DnaForm.xy;
                if (_BoardRelief > 0 && growth.y > .10)
                {
                    // Giant keeps its mass near the torso. Fold the excess depth
                    // towards the camera instead of covering the next tile's face.
                    growth.x *= 1 - .95 * smoothstep(.04, .545, abs(input.position.x));
                    growth.y *= .34;
                    input.position.z *= 1 + _DnaForm.y * 1.6;
                    float shoulders = smoothstep(.19,.43,input.pose.y) * (1-smoothstep(.5,.76,input.pose.y));
                    input.normal.x += shoulders * input.position.x * .68;
                    input.position.z -= shoulders * .035;
                }
                input.position.xy *= 1 + growth;
                if (_DnaBelly > 0)
                {
                    // Measure from the registered foot. Idle and strike sprites have
                    // different gutters, so UV height would move the belly between poses.
                    float y = input.position.y;
                    float x = abs(input.position.x);
                    float roundness = smoothstep(.01, .23, y) * (1 - smoothstep(.32, .76, y));
                    float fullness = _DnaBelly * roundness * (1 + .076 * sin(_Time.y * 2.6 + _BreathOffset));
                    // Leave feet planted and limit reach at outstretched arms and wings.
                    input.position.x *= 1 + fullness * (1 - .72 * smoothstep(.20, .48, x));
                    input.position.z -= fullness * .055 * (1 - smoothstep(.04, .4, x));
                    input.position.y += _DnaBelly * .055 * smoothstep(.06, .38, y);
                    input.normal.xy += fullness * float2(input.position.x, y - .26) * 2;
                }
                input.position.x += upper * _PoseMotion.x;
                input.position.y += upper * (_PoseMotion.y + (input.pose.x - .5) * _PoseMotion.z);
                // Roster motion stays pinned at the tile. The flank band flexes wings,
                // petals and blades without stretching the face or the tips of the feet.
                float across = input.pose.x * 2 - 1;
                float edge = smoothstep(.28, .90, abs(across)) * smoothstep(.08, .28, input.pose.y);
                float crest = smoothstep(.63, .97, input.pose.y);
                input.position.x += edge * across * _PartMotion.x;
                input.position.y += edge * _PartMotion.y + crest * _PartMotion.z;
                input.position.z += upper * _PartMotion.w;
                // Limit foreshortening of the painted features on the 25 degree relief.
                // Motion, DNA and the foot pivot still use the original local coordinates.
                input.position.y -= input.position.z * .295 * _BoardRelief;
                output.position = UnityObjectToClipPos(input.position);
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.uv = input.uv;
                output.pose = input.pose;
                return output;
            }
            fixed4 AddPart(fixed4 paint, float2 pose, float4 part)
            {
                if (part.w == 0) return paint;
                float cell = abs(part.w) - 1;
                float2 tile = float2(fmod(cell, 3), 2 - floor(cell / 3));
                float2 local = (pose - part.xy) * float2(sign(part.w), 1) / part.z + .5;
                fixed4 ink = tex2D(_GraftTex, (tile + clamp(local, .012, .988)) / 3);
                ink.a *= step(max(abs(local.x - .5), abs(local.y - .5)), .5);
                float a = ink.a + paint.a * (1 - ink.a);
                float3 rgb = _DnaForm.w > .5 ? paint.rgb * paint.a + ink.rgb * ink.a * (1 - paint.a)
                    : ink.rgb * ink.a + paint.rgb * paint.a * (1 - ink.a);
                return fixed4(rgb / max(a, .001), a);
            }
            fixed4 Frag(Varyings input) : SV_Target
            {
                // Keep a little of the original ink at a one-tile footprint, including when blending poses.
                float bias = -.33 * _BoardRelief;
                fixed4 paint = tex2Dbias(_MainTex, float4(input.uv, 0, bias));
                if (_PreviousWeight > 0)
                {
                    fixed4 old = tex2Dbias(_PreviousTex, float4(_PreviousRect.xy + input.pose * _PreviousRect.zw, 0, bias));
                    float alpha = lerp(paint.a, old.a, _PreviousWeight);
                    paint.rgb = lerp(paint.rgb * paint.a, old.rgb * old.a, _PreviousWeight) / max(alpha, .001);
                    paint.a = alpha;
                }
                if (_GraftLeft.w != 0)
                {
                    if (_DnaForm.z > 0)
                    {
                        float3 accent = _DnaForm.z < 1.5 ? float3(.98,.08,.06) :
                            _DnaForm.z < 2.5 ? float3(.30,.96,1) :
                            _DnaForm.z < 3.5 ? float3(.73,.08,1) :
                            _DnaForm.z < 4.5 ? float3(1,.67,.05) : float3(.20,.69,1);
                        float ends = smoothstep(.13,.42,abs(input.pose.x-.5));
                        paint.rgb = lerp(paint.rgb, accent * max(paint.r, max(paint.g, paint.b)), ends * .48);
                    }
                    // Animate grafts in their own space. Sealed DNA clears both part channels.
                    float2 p = input.pose;
                    float clock = _Time.y + _BreathOffset;
                    if (_DnaForm.z == 2) p.y += .048 * sin(clock * 8) * abs(p.x - .5) * 2;
                    if (_DnaForm.z == 3) p.y -= .029 * sin(clock * 3 + p.x * 6);
                    if (_DnaForm.z == 4) p.y += .020 * sin(clock * 2 + p.x * 5);
                    paint = AddPart(paint, p, _GraftLeft);
                    paint = AddPart(paint, p, _GraftRight);
                    float glint = smoothstep(.21,.39,abs(p.x-.5)) * saturate(paint.a);
                    if (_DnaForm.z == 1) paint.r += glint * (.13 + .10 * sin(clock * 6));
                    if (_DnaForm.z == 5) paint.rgb += float3(.14,.24,.32) * glint *
                        saturate(1 - abs(frac(clock * .36 - p.y * .5 - p.x * .2) - .5) * 19);
                }
                float coverage = saturate((paint.a - .43) / max(fwidth(paint.a), .33) + .5);
                clip(coverage - .045);
                paint.a = coverage;
                float3 n = normalize(input.normal);
                float height = smoothstep(.05, .82, input.pose.y);
                if (_BoardRelief > 0)
                {
                    // Use the camera's right/up axes so a mirrored strike or opposite
                    // player's board does not turn the key light around with the artwork.
                    float3 viewN = mul((float3x3)UNITY_MATRIX_V, n);
                    float key = dot(viewN, float3(-.57, .28, .77));
                    float rim = smoothstep(.38, .76, viewN.x) * smoothstep(.09, .44, input.pose.y);
                    float3 ambient = lerp(float3(.65,.75,.90), float3(.96,.99,1.02), height);
                    float3 surface = paint.rgb * ambient * lerp(.55, 1.24, smoothstep(-.08, .90, key));
                    // Ambient occlusion on downward-facing planes below the face and pauldrons.
                    surface *= 1 - .20 * smoothstep(.58, .9, -viewN.y);
                    surface += float3(.047,.097,.14) * rim * (.28 + .72 * paint.a);
                    float facets = smoothstep(.17,.40,abs(input.pose.x-.5)) + smoothstep(.73,.92,input.pose.y);
                    float sheen = saturate(1 - abs(frac(_Time.y * .245 + _BreathOffset
                        - input.pose.x * .21 - input.pose.y * .3) - .5) * 16);
                    float finish = (.07 * rim + .14 * sheen * saturate(facets)) * _RankLight.w;
                    surface += _RankLight.rgb * finish * saturate(dot(paint.rgb, float3(1,1,1)) * 2);
                    paint.rgb = surface + float3(.095,.09,.075) * smoothstep(.87,.995,key) * height;
                }
                else
                {
                    float diffuse = saturate(dot(n, normalize(float3(-.45, .8, -.55))));
                    paint.rgb *= lerp(float3(.74, .81, .89), float3(.95, .97, 1), height) * lerp(.93, 1.02, diffuse);
                }
                paint.rgb *= 1 + _PoseMotion.w * height;
                paint.rgb *= _PresentationDim;
                return paint;
            }
            ENDCG
        }
    }
}
