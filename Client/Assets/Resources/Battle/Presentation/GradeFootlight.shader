Shader "MyDefense/Battle/Grade Footlight"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest LEqual Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            struct Input
            {
                float4 vertex : POSITION;
                float2 localXZ : TEXCOORD0;
                float2 gradeSeed : TEXCOORD1;
                float4 hue : COLOR;
            };

            // Each quad shares a seed across its four vertices. Compute the spark
            // cycle here so the fragment shader never needs to generate randomness.
            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 localGradeTime : TEXCOORD0;
                half4 hueBeat : TEXCOORD1;
                float4 randomA : TEXCOORD2;
                float4 randomB : TEXCOORD3;
                float4 phaseA : TEXCOORD4;
                float4 phaseB : TEXCOORD5;
                half4 strengthA : TEXCOORD6;
                half4 strengthB : TEXCOORD7;
                float4 lift : TEXCOORD8;
                float4 amplitude : TEXCOORD9;
            };

            float4 Strength(float4 phase)
            {
                return smoothstep(0, .28, phase) * (1 - smoothstep(.54, 1, phase));
            }

            Varyings Vert(Input input)
            {
                Varyings o;
                float grade = input.gradeSeed.x;
                float seed = input.gradeSeed.y;
                float cycle = frac(_Time.y / 2.448);
                float t = seed + 6.2831853 * cycle;
                o.position = UnityObjectToClipPos(input.vertex);
                o.localGradeTime = float4(input.localXZ, grade * .25, t);
                o.hueBeat = half4(input.hue.rgb, .99 + .047 * sin(t) + .03 * cos(t * 2 + 1));

                // One additional pair of embers per grade above Normal.
                const float4 ids = float4(0, 1, 2, 3);
                o.randomA = frac(sin((seed + ids) * 74.21) * 1003.7);
                o.randomB = frac(sin((seed + (ids + 4)) * 74.21) * 1003.7);
                o.phaseA = frac(cycle + ids * .425 + o.randomA * .55);
                o.phaseB = frac(cycle + (ids + 4) * .425 + o.randomB * .55);
                float4 activePairs = step(ids, grade * .98 - .30);
                o.strengthA = Strength(o.phaseA) * activePairs.xxyy;
                o.strengthB = Strength(o.phaseB) * activePairs.zzww;
                o.lift = .027 * sin(ids + t);
                o.amplitude = .62 + .32 * sin(t * 2 + ids * 1.6);
                return o;
            }

            float Glow(float2 offset)
            {
                return exp2(-dot(offset, offset) * 2.25);
            }

            float Pool(float2 p, float2 center, float2 radius)
            {
                return Glow((p - center) / radius);
            }

            half4 Frag(Varyings f) : SV_Target
            {
                float2 p = f.localGradeTime.xy;
                float k = f.localGradeTime.z;
                float t = f.localGradeTime.w;
                float width = .21 + .165 * k;
                float2 q = p / float2(width, .098 + .038 * k);
                float2 ripple = q;
                ripple.y += .051 * sin(q.x * 6 + t) + .014 * sin(21 * q.x + t * 2);

                // The middle stays dark at the contact point, including on hover poses.
                float halo = Pool(q, float2(0, .1), float2(1.18, 1.37));
                float pool = Pool(ripple, float2(0, -.09), float2(1.03, .82));
                float core = Pool(ripple, float2(-.295, -.28), float2(.51, .335))
                           + Pool(ripple, float2(.40, -.25), float2(.42, .365));
                float shadow = Pool(q, float2(.03, .061), float2(.535, .39));
                float density = (halo * .195 + pool * .805 + core * .373) * (1 - shadow * .95);
                density += .115 * Pool(q, float2(0, -.61), float2(.65, .27));

                float side = abs(q.x) - .65;
                float fold = .72 + .28 * sin(17 * q.x - t * 2 + q.y * 4);
                float beams = exp2(-5 * side * side) * fold * Pool(q, float2(0, .48), float2(1.6, .87)) * (.095 + .30 * k);
                float specks = 0;
                float pearls = 0;
                UNITY_BRANCH
                if (k > .125)
                {
                    [unroll] for (int i = 0; i < 8; ++i)
                    {
                        int pair = i / 2;
                        int index = i % 4;
                        float signX = (i % 2 == 0) ? -1 : 1;
                        float r = i < 4 ? f.randomA[index] : f.randomB[index];
                        float phase = i < 4 ? f.phaseA[index] : f.phaseB[index];
                        float strength = i < 4 ? f.strengthA[index] : f.strengthB[index];
                        float x = (.42 + pair * .163 + .10 * r + .19 * phase) * signX * width;
                        float y = .005 + .116 * phase * (.44 + .62 * k) + f.lift[pair];
                        float2 tip = p - float2(x, y);
                        tip.x -= tip.y * signX * (.36 + .37 * r);
                        float radius = .013 + (.0045 + .004 * k) * r;
                        specks += strength * Glow(tip / float2(radius, radius * 1.55));
                        beams += strength * .37 * Glow(tip / float2(.039, .055));
                    }

                    float tier = saturate(k * 1.3 + .05);
                    [unroll] for (int j = 0; j < 4; ++j)
                    {
                        float direction = (j % 2 == 0) ? -1 : 1;
                        float2 d = p - float2(direction * (.45 + .18 * j) * width, -.018 + .032 * f.randomA[j]);
                        float height = (.062 + .044 * k) * f.amplitude[j];
                        float progress = saturate((d.y + .02) / (height + .02));
                        d.x -= direction * (.040 + .016 * k) * progress * progress;
                        float taper = .005 + .054 * (1 - smoothstep(.12, .99, progress));
                        float spark = Glow(float2(d.x / taper, (d.y - .018) / height)) * smoothstep(-.026, .012, d.y);
                        beams += spark * (.39 + .56 * k) * f.amplitude[j] * tier;
                        pearls += spark * .222 * tier;
                    }
                }

                // Fade to zero before the edge of the supporting tile.
                float edge = (1 - smoothstep(.347, .476, abs(p.x))) * (1 - smoothstep(.177, .266, abs(p.y)));
                float amount = (density * f.hueBeat.a * (.83 + .38 * k) + beams) * edge;
                half3 glowColor = f.hueBeat.rgb * (amount + specks * 2);
                half3 hot = lerp(f.hueBeat.rgb, half3(1, 1, 1), .67);
                float highlight = pow(saturate(core), 5) * (.23 + .33 * k) + pearls + specks * 1.36;
                return half4(glowColor + hot * highlight * edge, saturate(amount * .82 + specks));
            }
            ENDCG
        }
    }
}
