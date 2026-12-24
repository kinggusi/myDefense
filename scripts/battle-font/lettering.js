// Display lettering for a fixed set of Korean labels. The drawings are original.
// Coordinates inside a 100-unit syllable. Outer round corners and inside returns
// echo the radiused shoulders of the frame. Use a normal text face for longer copy.
(function(){
const glyph={};
const p=d=>'<path fill-rule="evenodd" d="'+d+'"/>';
const cut=(x,y,w,h,r=8)=>p('M'+x+' '+y+'h'+(w-r)+'q'+r+' 0 '+r+' '+h+'h-'+(w-r)+'q-'+r+' 0 -'+r+' -'+h+'z');
const H=(x,y,w,h=13)=>p('M'+x+' '+y+'h'+w+'q-'+(h*.15)+' '+h+' -'+h+' '+h+'h-'+(w-h)+'z');
const V=(x,y,w,h)=>p('M'+x+' '+(y+h)+'v-'+(h-w)+'q0 -'+w+' '+w+' -'+w+'v'+h+'z');
const r=(x,y,w,h)=>'<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'"/>';
const box=(w,h,t,rx=16)=>p('M0 '+rx+'Q0 0 '+rx+' 0H'+w+'V'+(h-rx)+'Q'+w+' '+h+' '+(w-rx)+' '+h+'H0Z M'+t+' '+t+'V'+(h-t-rx*.6)+'q0 '+rx*.6+' '+rx*.6+' '+rx*.6+'H'+(w-t)+'V'+(t+rx*.6)+'q0 -'+rx*.6+' -'+rx*.6+' -'+rx*.6+'Z');
function g(x,y,w,h,components){return '<g transform="translate('+x+' '+y+') scale('+w/100+' '+h/100+')">'+components+'</g>'}
const ring=(x,y,w,h,t=13,c=14)=>g(x,y,100,100,box(w,h,t,c));
const A=p('M4 70L25 40Q28 32 28 29H18Q7 29 6 14H64V29H43Q43 33 46 41L65 70H48L35 43L21 70Z');
const angled=p('M2 97L23 51Q26 45 26 41H16Q5 41 4 26H64V41H43Q43 45 46 51L66 97H49L35 58L19 97Z')+cut(12,5,48,14,12);
const J=p('M2 95L25 46Q29 37 29 28V7H45V30Q45 37 49 46L71 95H53L37 58L20 95Z');
const B=p('M6 2H21V15H79V2H94V44Q94 57 80 57H6Z M21 27V36Q21 44 30 44H79V27Z');
const fb=p('M10 57H24V66H77V57H91V86Q91 97 80 97H10Z M24 76V81Q24 87 31 87H77V76Z');
const R=p('M6 4H52Q64 4 64 17V94H48V26Q48 19 40 19H6Z');
glyph['왹']=ring(5,2,58,31,10,14)+r(27,38,14,14)+H(1,47,68,11)+V(78,2,16,57)+p('M8 65H82Q94 65 94 77V97H79V82Q79 77 74 77H8Z');
glyph['져']=g(0,-8,100,110,A.replace('4 70','1 91').replace('65 70H48','65 91H48').replace('L21 70','L19 91'))+V(80,3,15,94)+H(55,31,29,13)+H(55,55,29,13);
glyph['납']=p('M5 5H20V29Q20 37 28 37H63Q61 50 49 50H5Z')+V(68,3,15,48)+H(82,19,18,13)+fb;
glyph['치']=angled+V(77,3,16,94);
glyph['웨']=ring(2,5,48,40,12,14)+H(0,53,54,13)+r(19,62,14,32)+V(59,4,13,93)+V(82,4,13,93)+r(39,72,22,11);
glyph['이']=ring(5,9,57,80,15,19)+V(78,3,16,94);
glyph['브']=g(1,2,98,117,B)+H(1,80,98,15);
glyph['생']=g(0,0,78,57,J)+V(59,2,13,55)+V(82,2,13,55)+r(71,23,13,12)+ring(11,61,80,36,12,15);
glyph['체']=g(0,0,80,100,angled)+V(60,3,13,94)+V(82,3,13,94)+r(45,45,16,12);
glyph['변']=g(0,2,60,103,B)+V(79,3,15,66)+H(60,13,22,12)+H(60,36,22,12)+p('M10 66H25V76Q25 83 34 83H96Q94 96 81 96H10Z');
glyph['강']=g(0,3,91,57,R)+V(68,2,15,54)+H(81,21,19,13)+ring(11,60,78,37,12,15);
glyph['화']=cut(11,6,41,11,10)+H(2,23,60,12)+ring(8,40,48,31,10,12)+r(25,67,13,13)+H(0,79,66,12)+V(69,3,14,94)+H(82,41,18,13);
glyph['해']=cut(10,5,36,11)+H(1,22,53,13)+ring(4,41,47,50,12,13)+V(60,3,13,94)+V(82,3,13,94)+r(71,41,13,12);
glyph['왕']=ring(5,4,50,34,11,15)+r(23,35,14,13)+H(1,45,63,11)+V(67,2,15,55)+H(82,23,18,12)+ring(11,61,78,36,12,15);
glyph['성']=g(0,0,90,60,J)+V(78,3,15,54)+r(52,21,27,12)+ring(10,61,80,36,12,15);
glyph['0']=ring(1,4,77,92,16,19);
glyph['1']=p('M9 4H47V96H30V28Q30 19 21 19H9Z');
glyph['2']=p('M2 19Q2 4 18 4H78V40Q78 57 61 57H18V72Q18 81 27 81H78Q78 96 63 96H2V59Q2 42 19 42H62V28Q62 19 53 19Z');
glyph['3']=p('M1 4H78V33Q78 45 66 49Q78 52 78 67V78Q78 96 61 96H1V81H62V66Q62 57 53 57H13Q14 42 29 42H62V28Q62 19 53 19H16Q2 19 1 4Z');
glyph['4']=p('M1 4H17V47Q17 55 25 55H53V18Q53 4 70 4V55H80V70H70V96H53V70H1Z');
glyph['5']=p('M2 4H78Q78 19 63 19H18V34Q18 42 26 42H78V79Q78 96 61 96H2V81H62V66Q62 57 53 57H2Z');
glyph['6']=p('M2 22Q2 4 19 4H78Q78 19 62 19H18V42H78V78Q78 96 60 96H2Z M18 57V72Q18 81 26 81H62V66Q62 57 53 57Z');
glyph['7']=p('M1 4H79V22L38 96H19L62 19H16Q2 19 1 4Z');
glyph['8']=p('M2 21Q2 4 20 4H78V34Q78 46 67 49Q78 53 78 65V79Q78 96 60 96H2V65Q2 53 13 50Q2 46 2 35Z M18 19V34Q18 43 27 43H62V27Q62 19 54 19Z M18 57V73Q18 81 27 81H62V65Q62 57 54 57Z');
glyph['9']=p('M2 22Q2 4 19 4H78V78Q78 96 60 96H2Q2 81 19 81H62V58H2Z M18 19V34Q18 43 27 43H62V28Q62 19 53 19Z');
// The augment and roster extension is composed solely from original outlines.
// Construct each jamo in its actual cell: horizontal vowels compress a lead,
// paired vowels narrow it, and complex finals need extra vertical room.
glyph['G']=p('M2 22Q2 4 20 4H79Q78 19 62 19H18V72Q18 81 27 81H63V58H38Q38 43 53 43H79V79Q79 96 61 96H2Z');
glyph['·']=p('M6 49Q6 39 16 39H26V49Q26 59 16 59H6Z');
glyph['.']=p('M5 86Q5 77 14 77H24V87Q24 96 15 96H5Z');
const lead='ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ';
const vowel='ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ';
const final='*ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ';
// Use the same 15-unit strokes and rounded terminals as the battle digits.
glyph.W=p('M2 4H19L31 72L46 20Q48 13 55 13H61L78 72L90 4H107L89 86Q87 96 77 96H69L54 45L39 96H30Q21 96 19 86Z');
glyph.A=p('M2 96V23Q2 4 21 4H82V96H66V62H18V96Z M18 47H66V19H27Q18 19 18 28Z');
glyph.V=p('M2 4H20L46 76L72 4H90L59 86Q55 96 47 96H37Z');
glyph.E=p('M3 23Q3 4 22 4H79Q78 19 63 19H19V42H73Q72 57 58 57H19V72Q19 81 28 81H80V96H3Z');
const advance=c=>({'1':55,'·':32,'.':30,G:87,W:113,A:89,V:97,E:85}[c]||(/[0-9]/.test(c)?87:106));
function consonant(j,x,y,w,h,weight){
 const cx=w/2, k=Math.min(weight,w*.27,h*.40), t=Math.min(k,h*.215), m=(h-t)/2;
 const end=(w,h)=>'H'+w+'Q'+(w-1)+' '+h+' '+(w-k)+' '+h;
 const bent=(a,b,l,d,s)=>p('M'+a+' '+b+'h'+(l-s)+'q'+s+' 0 '+s+' '+s+'v'+(d-s)+'h-'+s+'v-'+Math.max(d-1.5*s,0)+'q0 -'+(.5*s)+' -'+(.5*s)+' -'+(.5*s)+'H'+a+'Z');
 let ink;
 switch (j){
 case 'ㄱ': ink=bent(0,0,w,h,k); break;
 case 'ㅋ': ink=bent(0,0,w,h,k)+r(0,(h-k)*.53,w-2,k); break;
 case 'ㄴ': ink=p(`M0 0H${k}V${h-k*1.5}Q${k} ${h-k} ${k*1.5} ${h-k}${end(w,h)}H0Z`);break;
 case 'ㄷ':case 'ㅌ':{
  const a=j==='ㅌ'?t:k;
  ink=p(`M0 ${a}Q0 0 ${a} 0H${w}V${a}H${k}V${h-a}H${w}Q${w-1} ${h} ${w-a} ${h}H0Z`);
  if(j==='ㅌ')ink+=H(k-1,m,w-k,t);break;}
 case 'ㄹ':
  ink=p(`M0 0H${w-k}Q${w} 0 ${w} ${t}V${m+t}H${k}V${h-t}H${w}Q${w-1} ${h} ${w-t} ${h}H0V${m+t}Q0 ${m} ${k} ${m}H${w-k}V${t}H0Z`);break;
 case 'ㅁ':
  ink=p(`M0 0H${w-k}Q${w} 0 ${w} ${k}V${h}H0Z M${k} ${k}V${h-k}H${w-k}V${k}Z`);break;
 case 'ㅂ':{
  const a=Math.min(h*.25,k);
  ink=p(`M0 0H${k}V${a}H${w-k}V0H${w}V${h-a}Q${w} ${h} ${w-k} ${h}H0Z M${k} ${2*a}V${h-a}H${w-k}V${2*a}Z`);break;}
 case 'ㅍ': {
  const a=Math.min(h*.30,k), b= Math.min(.16*w,k*.85);
  ink=r(0,0,w,a)+H(0,h-a,w,a)+r(b,0,k,h)+r(w-b-k,0,k,h);break;}
 case 'ㅇ':ink=ring(0,0,w,h,Math.min(k,h*.315),Math.min(18,w*.37,h*.39));break;
 case 'ㅎ':{
  const a=Math.min(k*.88,h*.15), s=a+Math.min(6,h*.105), d=h-s-a-Math.min(5,h*.10);
  ink=cut(w*.18,0,w*.64,a,a*.7)+H(0,s,w,a)+ring(3,h-d,w-6,d,Math.min(k,d*.29),Math.min(14,d*.36));break;}
 case 'ㅅ': case 'ㅈ': case 'ㅊ':{
  const cha=j==='ㅊ', hat=j!=='ㅅ', a=Math.min(k,h*(cha ? .20 : .28)), top=cha?h*.285:0;
  const start=hat?top+a*.9:0, neck=hat?start+(h-start)*.12:h*.23, thick=k*.53;
  const heel=Math.min(.36*w,Math.max(.205*w,k*1.12,.28*w*(1-h/110)+.12*w));
  ink=p(`M0 ${h}L${cx-thick-1} ${neck+2}Q${cx-thick} ${neck} ${cx-thick} ${start}H${cx+thick}Q${cx+thick} ${neck} ${cx+thick+1} ${neck+2}L${w} ${h}H${w-heel}L${cx} ${neck+(h-neck)*.35}L${heel} ${h}Z`);
  if(hat)ink+=H(2,top,w-4,a);
  if(cha)ink+=cut(w*.16,0,w*.68,Math.min(a,h*.17),a*.6);break;}
 case 'ㅃ':case 'ㅉ':case 'ㅆ':{
  const part={'ㅃ':'ㅂ','ㅉ':'ㅈ','ㅆ':'ㅅ'}[j], half=(w-3)/2;
  ink=consonant(part,0,0,half,h,k*.91)+consonant(part,w-half,0,half,h,k*.91);break;}
 default:throw Error('초성 또는 종성 없음 '+j);
 }
 return g(x,y,100,100,ink);
}
function tall(v,h){
 // End of initial's bounding box, and the right-hand vowel.
 const a=3, pair='ㅐㅔㅒㅖ'.includes(v), reverse='ㅓㅔㅕㅖ'.includes(v), doubled='ㅑㅒㅕㅖ'.includes(v);
 const post=pair?60:reverse||v==='ㅣ'?78:68, gap=pair?8:13;
 const y=a+(h-12)*.46, offset=doubled?Math.max(10,h*.14):0;
 const x=reverse?post-(pair?13:22):post+12;
 let ink=V(post,a,pair?13:15,h);
 if(pair)ink+=V(82,a,13,h);
 if(v!=='ㅣ'){
  const w=reverse?post+2-x:pair?12:20;
  for(const yy of (doubled?[y-offset,y+offset]:[y]))
   ink+=reverse||pair?r(x,yy,w,doubled?11:12):H(x,yy,w,doubled?11:12);
 }
 return [reverse?x-6:post-gap,ink];
}
function flat(l,v,w,b){
 const bottom='ㅜㅠ'.includes(v), twin='ㅛㅠ'.includes(v), wide=v==='ㅡ';
 const compact=b<80&&'ㅎㅊ'.includes(l);
 const weight=b>80?14:compact?9:11;
 const stem=wide?0:Math.min(22,b*(compact ? .15 : .18));
 const line=b-weight-(bottom?stem:0), center=w/2;
 const h=b-weight-stem-8;
 let ink=H(1,line,w-2,weight);
 if(!wide){
  for(const middle of (twin?[center-w*.16,center+w*.16]:[center]))
   ink+=r(middle-weight/2,bottom?line+weight-1:line-stem,weight,stem+1);
 }
 const side=w>=90?8:4;
 ink+=consonant(l,side,3,w-2*side,h,Math.min(15,b>80?14:11.8));
 return ink;
}
function syllable(c){
 const code=c.charCodeAt(0)-0xAC00;
 if(code<0||code>=11172)throw Error('글자 없음 '+c);
 const l=lead[Math.floor(code/588)], v=vowel[Math.floor(code/28)%21], f=final[code%28];
 const bottom=f==='*'?97:f==='ㄹ'?53:'ㄱㄴㅅㅆ'.includes(f)?59:56;
 let ink='';
 if('ㅗㅛㅜㅠㅡ'.includes(v))ink=flat(l,v,100,bottom-1);
 else if('ㅚㅘㅙㅟㅞㅢ'.includes(v)){
  const pair='ㅙㅞ'.includes(v), a=pair?60:v==='ㅘ'?68:78;
  const u='ㅞㅟ'.includes(v)?'ㅜ':v==='ㅢ'?'ㅡ':'ㅗ';
  ink=flat(l,u,a-3,bottom-2)+V(a,3,pair?13:15,bottom-3);
  if(pair)ink+=V(82,3,13,bottom-3);
  if(v==='ㅘ')ink+=H(81,bottom*.39,19,12);
  if(v==='ㅙ')ink+=r(72,bottom*.39,12,12);
  if(v==='ㅞ')ink+=r(40,bottom*.79,22,11);
 } else {
  const [right,stem]=tall(v,bottom-3);
  ink=stem+consonant(l,4,5,right-4,bottom-(bottom>80?12:7),bottom>80?14:13);
 }
 if(f!=='*')ink+=consonant(f,10,bottom+5,82,92-bottom,13);
 return ink;
}
window.letters=(str,height,extra='')=>{
 let x=0,body='';
 for (const char of str){
  if(char===' '){x+=32;continue}
  if(!glyph[char])glyph[char]=syllable(char);
  body+='<g transform="translate('+x+' 0)">'+glyph[char]+'</g>';
  x+=advance(char);
 }
 return '<svg xmlns="http://www.w3.org/2000/svg" class="letters '+extra+'" role="img" aria-label="'+str+'" viewBox="0 0 '+(x-6)+' 100" width="'+((x-6)*height/100).toFixed(2)+'" height="'+height+'" fill="currentColor">'+body+'</svg>';
};
})();
