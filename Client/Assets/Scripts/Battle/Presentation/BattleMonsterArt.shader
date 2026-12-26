Shader "MyDefense/Battle/Monster Artwork"
{
    Properties { _MainTex("Artwork",2D)="white"{} _Opacity("Opacity",Range(0,1))=1 _Flash("Hit",Range(0,1))=0 }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent"}
        Cull Off ZWrite On Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;float _Opacity,_Flash;
            float4 _MainTex_TexelSize, _Cell, _Planet, _BossCue, _Shell, _Accent, _Gait;

            // Authored silhouettes face left. Local motion is anchored at the body,
            // with the stride driven by distance so stopping does not slide the feet.
            float2 Articulate(float2 uv)
            {
                float world = _Planet.x, rank = _Planet.y;
                float stride = _Gait.x, time = _Gait.y, along = uv.x - .5;
                float wing = smoothstep(.19,.51,abs(along));
                float feet = 1-smoothstep(.04,.37,uv.y);
                float tail = smoothstep(.57,.97,uv.x);
                // Bank into a vertical turn without rolling a ground unit onto its side.
                float turn = _Gait.z * (world <= 3 || world == 8 ? .42 : .18);
                float2 d = float2(turn*(uv.y-.5)*.62 - abs(turn)*along*.35, -turn*along);
                float breathe = sin(time*3.7+stride*.27);
                if ((world == 1 && rank < 2) || world == 2 || world == 3 || world == 8)
                {
                    float wave = sin(stride*.74 + time*2.1 - 4*uv.x);
                    d.y += .018*breathe + .061*wave*(world==1 && rank==0 ? tail : wing);
                    d.x -= .025*tail*wave;
                }
                else if (world == 7)
                {
                    d.x += along*.092*breathe*smoothstep(.4,.95,uv.y);
                    d.y += (.017+.031*wing)*sin(stride*.65+time*2.4+uv.x*3);
                }
                else if (world == 6 && rank==2)
                {
                    d.y += .015*sin(stride*2.5)*smoothstep(.22,.55,uv.y);
                    d.x += .012*breathe*smoothstep(.5,.85,uv.y);
                }
                else
                {
                    float side = smoothstep(-.07,.07,along)*2-1;
                    float phase = stride + ((world==5 || world==1) ? uv.x*11 : 0);
                    d.x += feet*side*.053*sin(phase);
                    d.y += feet*.06*max(0,side*cos(phase));
                    d.y += (.012*breathe-.022*abs(sin(stride)))*uv.y;
                    if (world!=6) d.y += .035*tail*uv.y*sin(time*4.2+stride*.5);
                }
                return d*_Gait.w;
            }
            struct Input{float4 position:POSITION;float2 uv:TEXCOORD0;};
            struct Output{float4 position:SV_POSITION;float2 uv:TEXCOORD0;};
            Output Vert(Input v)
            {
                Output o;
                if (_Planet.z > .5)
                    v.position.xy += Articulate((v.uv*_MainTex_TexelSize.zw-_Cell.xy)/max(_Cell.zw,1.));
                float enter=_BossCue.z;
                float fall=_BossCue.y;
                v.position.x *= 1 - .16 * enter + .09 * fall;
                v.position.y *= 1 + .12 * enter - .36 * fall * fall;
                o.position=UnityObjectToClipPos(v.position);
                o.uv=v.uv;
                return o;
            }

            // Coordinates relative to the registered frame, never the entire animation atlas.
            float motif(float2 p,float world)
            {
                float x = p.x, y = p.y;
                if (world < 1.5) return abs(y-.80 + .085*cos(17*x));     // ocean swell
                if (world < 2.5) return abs(abs(x-.18)+y-.91);          // polar facets
                if (world < 3.5) return abs(length(float2(x*.66,y-.68))-.21);
                if (world < 4.5) return abs(frac(5*y+x*.52)-.5)*.27;    // storm belts
                if (world < 5.5) return abs(abs(y-.78)-abs(x-.17)*.61);
                if (world < 6.5) return min(abs(y-.76-x*.22),abs(x-.24)*1.4);
                if (world < 7.5) return abs(length(float2(x-.16,y-.76))-.12);
                if (world < 8.5) return abs(frac(4*x+2*y)-.5)*.32;
                return abs(length(float2(x,y-.52))-.3-.044*cos(29*x));
            }
            fixed4 Frag(Output input):SV_Target
            {
                fixed4 paint=tex2D(_MainTex,input.uv);
                paint.a=saturate((paint.a-.12)/max(fwidth(paint.a),.01)+.5)*_Opacity;
                clip(paint.a-.005);
                float2 uv=(input.uv*_MainTex_TexelSize.zw-_Cell.xy)/max(_Cell.zw,1.);
                float2 p=float2(abs(uv.x-.5),uv.y);
                if (_Planet.x > 0 && _Planet.z < .5)
                {
                    float light=max(max(paint.r,paint.g),paint.b);
                    float ink=smoothstep(.03,.16,light);
                    float eyes=smoothstep(.6,.94,paint.r)*smoothstep(.4,.77,paint.g);
                    float rank=_Planet.y;
                    float edge=smoothstep(.31,.5,p.x);
                    float3 enamel=lerp(_Shell.rgb,_Accent.rgb,.10*rank+.14*edge);
                    float band=1-smoothstep(.014,.036,motif(p,_Planet.x));
                    float crown=smoothstep(.60,.81,p.y);
                    float3 trim=lerp(_Accent.rgb,float3(1,.26,.04),_BossCue.w*.67);
                    float3 base=lerp(paint.rgb,enamel*(.58+light)*(.74+.46*uv.y),.84);
                    base=lerp(base,trim,(.42+.21*rank)*band*max(crown,edge));
                    paint.rgb=lerp(paint.rgb,base,ink*(1-eyes));
                    paint.rgb+=trim*.085*crown*ink;
                }
                if (_Planet.y>1.5)
                {
                    float pulse=.55+.45*sin(_Time.y*17);
                    float burn=_BossCue.x*pulse;
                    float cut=uv.y+.06*sin(uv.x*19)-_BossCue.y*1.10;
                    if (_BossCue.y>0)
                    {
                        clip(cut);
                        paint.rgb+=float3(1,.65,.20)*(1-smoothstep(0,.12,cut));
                    }
                    paint.rgb+=float3(.56,.13,.025)*burn+_Accent.rgb*_BossCue.z*.38;
                    paint.rgb+=float3(.14,.037,0)*_BossCue.w*_Planet.z*uv.y;
                }
                if (_Planet.z > .5)
                {
                    // Preserve the dark contours and the identifying shell colour under focus fire.
                    float lit = smoothstep(.002,.10,max(paint.r,max(paint.g,paint.b)));
                    paint.rgb += _Flash * lit * (paint.rgb * .62 + float3(.038,.074,.09));
                }
                else paint.rgb=lerp(paint.rgb,float3(.79,.97,1),_Flash*lerp(.28,.47,step(1.5,_Planet.y)));
                return paint;
            }
            ENDCG
        }
    }
}
