Shader "MyDefense/UI/PlanetWindow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Observatory", 2D) = "white" {}
        _Planet ("Planet index", Float) = 0
        _Pulse ("Reveal", Range(0,1)) = 0
        _BoundsUV ("Source crop", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Planet, _Pulse;
            float4 _BoundsUV;
            struct varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            varyings vert(appdata_full v)
            {
                varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }
            float hash(float2 p)
            {
                float3 h = frac(p.xyx * float3(.1031,.1030,.0973));
                h += dot(h,h.yzx + 33.33);
                return frac((h.x+h.y)*h.z);
            }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3.-2.*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1.),f.x),f.y);
            }
            float clouds(float2 p)
            {
                return .55*noise(p)+.28*noise(p*2.15)+.17*noise(p*5.43);
            }
            // Palette values are in display space. The atlas is sampled in the project color space.
            float3 rgb(float3 c)
            {
                #if defined(UNITY_COLORSPACE_GAMMA)
                    return c;
                #else
                    return GammaToLinearSpace(c);
                #endif
            }
            float3 terrain(float id, float3 n, float3 air)
            {
                float2 uv = n.xy / (.7 + .5*n.z);
                float f = clouds(uv*6.7);
                float band = uv.y - .23*uv.x + .09*(f-.5);
                float streak = clouds(float2(uv.x*3.,band*24.));
                float3 c = float3(0,0,0);
                if (id < 1.5)
                    c = lerp(float3(.13,.58,.69),float3(.73,1,1), .51+.42*band+.34*streak);
                else if (id < 2.5)
                    c = lerp(float3(.69,.34,.13),float3(1,.93,.71),.24+.66*streak+.16*sin(band*14.));
                else if (id < 3.5)
                {
                    float storm = length((uv+float2(.29,.31))*float2(5.,11.));
                    float stripe = .65*streak+.2*sin(band*21.)+.23*sin(band*10.)+.28;
                    c = lerp(float3(.64,.25,.12),float3(1,.95,.81),saturate(stripe));
                    c = lerp(c,float3(.96,.39,.16),1.-smoothstep(.6,1.1,storm+.12*sin(storm*18.)));
                }
                else if (id < 4.5)
                {
                    c = lerp(float3(.41,.11,.085),float3(1,.55,.28),smoothstep(.19,.67,f));
                    c = lerp(c,float3(1,.86,.75),smoothstep(.83,.91,n.y+.13*f));
                }
                else if (id < 5.5)
                {
                    float land = clouds(uv*3.+.32*f);
                    c = lerp(float3(.045,.29,.72),lerp(float3(.1,.51,.34),float3(.82,.74,.39),f),
                        smoothstep(.51,.54,land+.12*(f-.5)));
                    c = lerp(c,float3(.96,1,1),saturate(smoothstep(.54,.76,.65*f+.35*streak)+smoothstep(.77,.97,abs(n.y))));
                }
                else if (id < 6.5)
                    c = lerp(float3(.89,.37,.05),float3(1,.98,.73),clouds(uv*4. + f*1.6));
                else if (id < 7.5)
                {
                    float2 cell = floor(uv*5.);
                    float2 offset = .42 * (float2(hash(cell+3.),hash(cell+6.))-.5);
                    float pits = length(frac(uv*5.)-.5+offset) - .24*hash(cell);
                    c = float3(.86,.83,.81)*(.46+.68*f+.14*noise(uv*70.)
                        - .25*(1.-smoothstep(-.05,.02,pits))+.12*(1.-smoothstep(.0,.04,abs(pits))));
                }
                else
                {
                    float heat = clouds(uv*13. + f*2.);
                    c = lerp(float3(1,.24,.018),float3(1,.97,.51),smoothstep(.18,.81,heat));
                }
                float light = smoothstep(-.32,.86,dot(n,float3(-.74,.62,.23)));
                float rim = pow(1.-n.z,3.);
                return id >= 7.5 ? rgb(c) + float3(.6,.38,.1)*rim
                                 : rgb(c)*(.048+light) + air*(rim+.09)*(light+.16) + float3(.003,.009,.035);
            }
            fixed4 frag(varyings i) : SV_Target
            {
                float4 base = tex2D(_MainTex,i.uv);
                // Coordinates in the source illustration, independent of RawImage cover crop.
                float2 p = (i.uv-float2(.502,.711))*float2(4.66,6.21);
                float r = length(p);
                float id = _Planet;
                float3 air = id < 1.5 ? float3(.17,.92,1) : id < 4.5 ? float3(1,.5,.22)
                           : id < 5.5 ? float3(.16,.59,1) : id < 6.5 ? float3(1,.77,.32)
                           : id < 7.5 ? float3(.68,.78,.98) : float3(1,.32,.038);
                if (id > .5 && p.y > -.79 && r < 1.78)
                {
                    float3 col = base.rgb;
                    if (r < 1.02)
                    {
                        float3 n = float3(p,sqrt(saturate(1.-r*r)));
                        col = lerp(terrain(id,n,air), col, smoothstep(.992,1.014,r));
                    }
                    float haze = saturate(1.-abs(1.-r)*3.2);
                    col += air * haze*haze*haze * (id>7.5 ? .67 : .11);
                    if (id == 2. || id == 1.)
                    {
                        float2 q = id == 2. ? float2(.977*p.x+.213*p.y,.977*p.y-.213*p.x)
                                             : float2(.57*p.x-.82*p.y,.82*p.x+.57*p.y);
                        float d = length(q*float2(1.,4.));
                        float rings = smoothstep(1.1,1.22,d)*(1.-smoothstep(1.61,1.66,d));
                        rings *= smoothstep(.008,.024,abs(d-1.46))*(.69+.18*sin(d*125.)+.1*sin(d*56.));
                        if (id == 1.) rings *= .64*(1.-smoothstep(.013,.06,abs(d-1.25)));
                        if (q.y < 0. || r>1.)
                            col = lerp(col,air*.71+.21,rings*(1.-smoothstep(.3,1.5,p.x)*.66));
                    }
                    // Retain luminous dots and lines from the original foreground orbital display.
                    float hud = (1.-smoothstep(-.76,-.37,p.y))*smoothstep(.08,.43,base.b);
                    base.rgb = lerp(base.rgb, col, smoothstep(-.79,-.49,p.y)*(1.-hud));
                }
                base.rgb += _Pulse * air * (.28*saturate(1.-r*.7) + .83*pow(saturate(1.-abs(r-1.)*2.3),3.));
                float2 window = (i.uv-_BoundsUV.xy)/_BoundsUV.zw;
                base.a *= smoothstep(0.,.048,min(window.x,1.-window.x))
                        * smoothstep(.025,.14,window.y) * smoothstep(0.,.035,1.-window.y);
                return base*i.color;
            }
            ENDCG
        }
    }
}
