Shader "MyDefense/Battle/OrbitalDeck" {
 Properties { _MainTex ("Deck",2D)="white" {} _OrbitalSky ("Sky",2D)="black" {} }
 SubShader { Tags {"Queue"="Geometry" "RenderType"="Opaque"} Cull Off ZWrite On
 Pass {
 CGPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex, _OrbitalSky;
 float4 _OrbitalSky_TexelSize, _Area, _Pads;
 float _Layer;
 float4 _SkyDrift, _SkyLight;
 struct v { float4 p: POSITION; float2 uv:TEXCOORD0; float2 quad:TEXCOORD1; };
 struct f { float4 p:SV_POSITION; float2 uv:TEXCOORD0; float2 q:TEXCOORD1; float2 plane:TEXCOORD2; float4 screen:TEXCOORD3; };
 f vert(v i){
  f o; o.p=UnityObjectToClipPos(i.p); o.uv=i.uv; o.q=i.quad;
  o.plane=mul(unity_ObjectToWorld,i.p).xz; o.screen=ComputeScreenPos(o.p);return o;
 }
 float aa(float d){float a=max(.003,.52*fwidth(d));return 1-smoothstep(-a,a,d);}
 float cut(float2 p, float2 r,float c){float2 v=abs(p)-r;return max(max(v.x,v.y),.70710678*(v.x+v.y+c));}
 float stroke(float d,float w){return aa(abs(d)-w);}
 float bell(float2 p){return exp2(-dot(p,p)*1.44);}
 float3 Metal(float2 w,float2 p,float d) {
   float gloss=.22+.69*bell((p-float2(3.65,5.64))/float2(.9,1.35))+.38*bell((p-float2(1.5,6.3))/float2(.46,.72))+.3*bell((p-float2(4.83,1.57))/float2(.3,1.8));
   float t=gloss+.1*step(0,w.y);
   float3 silver=lerp(float3(.36,.45,.585),float3(.95,.982,1.),saturate(t));
   float3 rail=lerp(float3(.087,.135,.223),silver*.67,saturate(1+d*7.5));
   rail=lerp(rail,silver,stroke(d+.021,.018));
   rail=lerp(rail,silver*.73,stroke(d+.144,.009));
   return rail;
 }
 // An orthographic deck has a single vanishing direction. The lip and its
 // shadow are below the play surface on BOTH boards, outside the four rows.
 float3 Platform(float3 floorColor, float2 q) {
    float depth = _Pads.w;
    float2 halfSize = float2(3.385,2.262);
    float face = cut(q,halfSize,.196);
    float2 down = q + float2(0,depth);
    float body = cut(down,halfSize,.196);
    float occlusion = cut(down+float2(-.038,.076),halfSize+.038,.25);
    floorColor *= 1-.78*exp2(-max(0.,occlusion)*6.);

    float x = abs(q.x);
    float y = -q.y-halfSize.y;
    float3 front = lerp(float3(.063,.119,.225),float3(.024,.048,.119),saturate(y/depth));
    front += float3(.09,.125,.22)*bell(float2((x-3.29)/.11,y/.54));
    front *= 1-.65*stroke(x-3.178,.014);
    front += float3(.085,.155,.245)*stroke(body+.01,.009);
    // Three recessed trapezoids with short light strips.
    float2 panel = float2(min(x, abs(x-2.13)), y-depth*.60);
    float slot = max(abs(panel.y)-depth*.401, panel.x-.71-.63*panel.y);
    front = lerp(front,float3(.012,.028,.072),aa(slot-.058));
    front = lerp(front,float3(.054,.104,.202)+.023*panel.y,aa(slot));
    front += float3(.014,.32,.45)*bell(panel/float2(.31,.088));
    front += float3(.04,.69,.75)*aa(max(panel.x-.227,abs(panel.y)-.029));
    float3 c = lerp(floorColor,front,aa(body));

    // Brushed outer chamfer and a fine cool highlight along the playing edge.
    float key = .49 + .18*sign(q.y) + .4*bell(float2((q.x+2.88)/.41,q.y/3.))
                    + .35*bell(float2((q.x-.4)/.68,q.y/4.));
    float3 trim = lerp(float3(.15,.243,.405),float3(.66,.82,1.),saturate(key));
    c = lerp(c,trim,aa(face));
    c = lerp(c,float3(.85,.935,1.),stroke(face+.016,.012));
    c = lerp(c,trim*.51,aa(face+.041));
    c = lerp(c,float3(.029,.054,.111),aa(face+.067));
    return c;
 }
 float3 Deck(f i) {
    float2 w=i.plane-_Area.xy;
    float2 p=abs(w);
    float lane = i.plane.y-_Pads.z;
    float2 q = float2(w.x,i.plane.y-(lane>0?_Pads.x:_Pads.y));
    // Most of the pair of plates is hidden by the tiles. Their gaps only need the undercoat.
    UNITY_BRANCH if (p.x<3.16 && abs(q.y)<2.08) return float3(.029,.054,.111);
    float2 screen=i.screen.xy / i.screen.w;
    float aspect=_ScreenParams.x/_ScreenParams.y * _OrbitalSky_TexelSize.w / _OrbitalSky_TexelSize.z;
    float2 vis=min(1.,float2(aspect,1/max(aspect,.01)));
    // Slow orbital drift, a sparse second star field and coloured gas. Board coordinates stay fixed.
    float2 drift=_SkyDrift.xy;
    float2 orbit=sin(_Time.y * drift + _SkyDrift.z);
    float2 uv=screen*vis+(1-vis)*float2(.79,.53);
    uv=lerp(uv, .5 + (uv-.5)*.966 + .012*orbit, step(.5,_SkyDrift.z));
    float3 sky=LinearToGammaSpace(tex2D(_OrbitalSky,uv).rgb);
    sky=lerp(float3(.02,.046,.11),sky,.66);
    float2 star=screen*float2(_ScreenParams.x/_ScreenParams.y,1)*19 - drift*_Time.y;
    float2 cell=floor(star);
    float hash=frac(52.982*frac(dot(cell,float2(.06711,.005837))));
    float twinkle=.62+.38*sin(2*_Time.y+45*hash);
    float dust=bell((frac(star)-float2(.5,.5))*17)*step(.74,hash);
    float veil=bell(float2(uv.x*.7+orbit.x*.26,uv.y-uv.x*.34-.43+orbit.y*.14)*float2(1,6));
    sky+=_SkyLight.rgb*(_SkyDrift.w*veil + dust*.46*twinkle);
    float2 bounds=_Area.zw;
    float2 edge=p-bounds;
    float inset=saturate((1.57-p.x)*10.)*.105;
    float d=cut(p,bounds,.71);
    d=min(d,max(edge.y-inset,p.x-1.59));
    float3 navy = float3(.086,.151,.265)+float3(.041,.059,.085)*bell((w+float2(2.7,-2.4))/4.7);
    float2 road = float2(p.x,abs(lane));
    float inside = cut(road-float2(0,2.9),float2(3.63,2.613),.215);
    float outside = cut(road-float2(0,3.19),float2(4.375,3.19),.56);
    // Only outline the outer turns. Across the middle the two runs share a single bed.
    navy *= 1-.37*aa(outside)*smoothstep(3.77,4.15,road.x)*(1.-smoothstep(0.,.44,road.y));
    navy += float3(.14,.20,.29)*(stroke(inside,.016)+stroke(outside,.017)*smoothstep(3.8,4.18,road.x));
    navy += float3(.12,.17,.245)*stroke(d+.56,.015)*smoothstep(5.55,6.,p.y);
    navy *= 1-.8*exp2(-abs(d+.22)*5.3);
    navy = Platform(navy,q);
    float arrowX = abs(frac((w.x+.74*abs(lane))/2.44)*2.44-1.22);
    float arrows = aa(abs(arrowX-.071)-.036)*aa(abs(lane)-.103)*aa(p.x-4.07);
    navy = lerp(navy,float3(.35,.76,.98),arrows*.88);
    navy += float3(.03,.11,.17)*bell(float2(arrowX/.22,lane/.21));
    float3 rail=Metal(w,p,d);
    float seams=min(abs(p.x-1.57),abs(p.x-3.82));
    rail*=1.-.74*stroke(seams,.02)*step(5.7,p.y);
    float sidewall = cut(w+float2(0,.27),bounds,.71);
    float rimWall = min(sidewall,max(abs(w.y+.27)-bounds.y-inset,p.x-1.59));
    float3 result=sky*lerp(.18,1.,smoothstep(0,.43,min(rimWall,d)));
    result=lerp(result,float3(.024,.049,.109)+rail*.105,aa(rimWall));
    result=lerp(result,navy,aa(d));
    rail += float3(.055,.083,.139)*aa(-d-.021);
    rail += float3(.24,.30,.41)*stroke(d+.014,.009);
    result=lerp(result,rail,aa(d)*aa(-d-.16));
    float sideCap = cut(float2(p.x-bounds.x+.079,p.y-2.51),float2(.108,1.015),.086);
    float3 cap = lerp(float3(.155,.27,.45),float3(.606,.753,.945),saturate(.7+edge.x*4.-.26*w.y));
    result = lerp(result,cap,aa(sideCap));
    result += float3(.32,.42,.55)*stroke(sideCap,.009);
    float2 lightPos = float2(p.x,abs(edge.y-.035));
    result += float3(.023,.52,.64)*bell(lightPos/float2(.46,.064));
    result += float3(.07,.49,.56)*aa(max(lightPos.x-.25,lightPos.y-.012));
    result += float3(.015,.56,.68)*bell(float2((p.x-3.63)/.019,(abs(lane)-1.65)/.21));
    float strip=abs(p.x-1.99-.73*(p.y-bounds.y));
    float slats=aa(strip-.197)*aa(abs(edge.y+.077)-.043)*aa(abs(frac((strip+.064)/.128)-.5)-.289);
    result=lerp(result,float3(.41,.94,.83),slats);
    return result;
 }
 float3 Pad(f i){
    float2 p=i.q-.5;
    float d=cut(p,float2(.487,.487),.081);
    float2 q=float2(i.plane.x-_Area.x,i.plane.y-(i.plane.y>_Pads.z?_Pads.x:_Pads.y));
    float3 fill=lerp(float3(.117,.201,.342),float3(.204,.323,.487),saturate(.46+.41*p.y-.55*p.x));
    fill += float3(.21,.258,.324)*bell((q-float2(-3.09,2.06))/float2(1.42,1.31));
    float key=saturate(.29+1.15*p.y-.6*p.x);
    float3 bevel = lerp(float3(.02,.043,.083),float3(.51,.714,.94),key);
    float3 c=lerp(float3(.029,.054,.111),bevel,aa(d));
    return lerp(c,fill,aa(d+.015));
 }
 half4 frag(f i):SV_Target{
    if(_Layer<.5) return half4(GammaToLinearSpace(Deck(i)),1);
    clip(i.q.x);
    return half4(GammaToLinearSpace(Pad(i)),1);
 }
 ENDCG
 }
 }
}
