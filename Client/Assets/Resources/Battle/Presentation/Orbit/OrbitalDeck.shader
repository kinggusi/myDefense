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
 float3 Deck(f i) {
    float2 w=i.plane-_Area.xy;
    float2 p=abs(w);
    float2 screen=i.screen.xy / i.screen.w;
    float aspect=_ScreenParams.x/_ScreenParams.y * _OrbitalSky_TexelSize.w / _OrbitalSky_TexelSize.z;
    float2 vis=min(1.,float2(aspect,1/max(aspect,.01)));
    float3 sky=LinearToGammaSpace(tex2D(_OrbitalSky,screen*vis+(1-vis)*float2(.79,.53)).rgb);
    sky=lerp(float3(.02,.046,.11),sky,.66);
    float2 bounds=_Area.zw;
    float2 edge=p-bounds;
    float inset=saturate((1.57-p.x)*10.)*.105;
    float d=cut(p,bounds,.71);
    d=min(d,max(edge.y-inset,p.x-1.59));
    float3 navy=lerp(float3(.026,.058,.119),float3(.073,.134,.217),.22+.7*bell((p-float2(1.23,3.2))/float2(3.72,2.76)));
    navy+=float3(.014,.024,.032)*exp2(-abs(d+.38)*8);
    float2 q=float2(w.x, i.plane.y-(i.plane.y>_Area.y?_Pads.x:_Pads.y));
    float bed=cut(q,float2(3.556,2.463),.062);
    float padBorder=cut(q,float2(3.38,2.282),.056);
    float3 steel=float3(.26,.368,.508);
    navy=lerp(navy,float3(.088,.136,.214),aa(bed));
    navy=lerp(navy,steel*(.80+.21*step(0,q.y)),stroke(bed,.013));
    navy=lerp(navy,float3(.027,.048,.092),aa(bed+.05));
    navy=lerp(navy,float3(.145,.203,.30),stroke(padBorder,.016));
    float channel=abs(w.y)-.35;
    navy=lerp(navy,float3(.071,.122,.204),aa(channel));
    navy=lerp(navy,steel*.83,stroke(channel,.013)*aa(p.x-4.26));
    navy*=1-.6*exp2(-abs(d+.17)*17);
    float3 rail=Metal(w,p,d);
    float seams=min(abs(p.x-1.57),abs(p.x-3.82));
    rail*=1.-.74*stroke(seams,.02)*step(5.7,p.y);
    float3 result=lerp(sky*lerp(.32,1.,smoothstep(0,.26,d)),navy,aa(d));
    result=lerp(result,rail,aa(d)*aa(-d-.157));
    float strip=abs(p.x-1.99-.73*(p.y-bounds.y));
    float slats=aa(strip-.197)*aa(abs(edge.y+.077)-.043)*aa(abs(frac((strip+.064)/.128)-.5)-.289);
    result=lerp(result,float3(.41,.94,.83),slats);
    return result;
 }
 float3 Pad(f i){
    float2 p=i.q-.5;
    float d=cut(p,float2(.49,.49),.091);
    float3 base=float3(.029,.052,.096);
    float3 fill=lerp(float3(.041,.073,.128),float3(.111,.166,.24),bell((p-float2(.014,-.145))/float2(.51,.494)));
    float3 bevel=lerp(float3(.066,.1,.161),float3(.163,.211,.286),saturate(.42+1.38*p.y+.26*p.x));
    float3 c=lerp(base,bevel,aa(d));
    c=lerp(c,fill,aa(d+.044));
    float dim=.74;
    float notch=aa(abs(p.x)-.073)*aa(abs(abs(p.y)-.469)-.011);
    c=lerp(c,float3(.305,.86,.792),notch*dim*.81);
    c+=dim*float3(.04,.16,.154)*bell(float2(p.x/.093,(abs(p.y)-.44)/.04));
    return c;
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
