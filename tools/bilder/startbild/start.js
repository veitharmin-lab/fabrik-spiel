// Startbild: Abendlandschaft aus den Spielmodellen, tiefe Kamera, Pixel-Look. Ausgabe je Biom:
// mitte (Landschaft, Werk, Stadt), licht (dasselbe mit Licht an), gruppe (welches Fenster), vorn (Huegel mit Figur)
import * as THREE from 'three';
import {PAL,T,kitApi} from './scene.js';import {STYLES} from './styles.js';import {COMP} from './comp.glsl.js';import {sprites} from './kit.js';
const W=1280,H=600,CX=640,HOR=265,F=1150,CAM=[0,3.7,30],S=STYLES.c;const SP={};for(const s of sprites())SP[s.name]=s;
const X=(col,d)=>(col-CX)*d/F;// Spalte und Entfernung -> Weltkoordinate
const hs=(x,y)=>{const s=Math.sin(x*127.1+y*311.7)*43758.5453;return s-Math.floor(s)},vn=(x,y)=>{const i=Math.floor(x),j=Math.floor(y);let u=x-i,v=y-j;u=u*u*(3-2*u);v=v*v*(3-2*v);return(hs(i,j)*(1-u)+hs(i+1,j)*u)*(1-v)+(hs(i,j+1)*(1-u)+hs(i+1,j+1)*u)*v};
const sm=(a,b,x)=>{x=Math.min(1,Math.max(0,(x-a)/(b-a)));return x*x*(3-2*x)};
const BIO=['wiese','wueste','bergland'];
// Fluss: Mitte in x je Entfernung d
export const fluss=d=>X(590,d)+3.2*Math.sin(d*.105+.6)-1.5-9*sm(34,12,d);
const GG=1.2,AX=3.9;const WERK=30,flach=(x,d)=>sm(9.5,6,Math.abs(x-6.2))*sm(9,5.5,Math.abs(d-30.5));
function hoehe(b,x,d){const far=sm(26,60,d);let h=(vn(x*.13+5,d*.13)-.45)*1.3+(vn(x*.4,d*.4+9)-.5)*.35;
 if(b==1)h=(vn(x*.1+3,d*.2+2)-.45)*1.9+Math.abs(vn(x*.22+8,d*.3)-.5)*.9;if(b==2)h=(vn(x*.16+2,d*.16)-.4)*2.1+(vn(x*.6,d*.6)-.5)*.6;
 const stadt=sm(34,20,Math.abs(d-84))*sm(26,14,Math.abs(x-X(735,84)));h*=(1-flach(x,d))*(1-stadt)*(1-.35*far);
 h+=sm(4,16,-x-d*.12)*sm(75,30,d)*1.1*(b==0?.8:1.2)*(1-flach(x,d));
 if(b==0){const r=Math.abs(x-fluss(d));h=h*sm(1.4,4.5,r)-.45*sm(2.2,1.3,r)}return h}
function gelaende(b,vorn){const pos=[],nor=[],dat=[],uv=[];const nx=150,nd=vorn?40:170,V=[];const hf=vorn?(x,d)=>hv(x,d):(x,d)=>hoehe(b,x,d);
 for(let j=0;j<=nd;j++){const d=vorn?4.2+10*j/nd:11+Math.pow(j/nd,2.1)*170;V.push([]);for(let i=0;i<=nx;i++){const x=X(-60+(W+120)*i/nx,d);V[j].push([x,hf(x,d),CAM[2]-d])}}
 for(let j=0;j<nd;j++)for(let i=0;i<nx;i++){const q=[V[j][i],V[j][i+1],V[j+1][i+1],V[j][i],V[j+1][i+1],V[j+1][i]];for(const p of q){const d=CAM[2]-p[2],e=.12,n=new THREE.Vector3(hf(p[0]-e,d)-hf(p[0]+e,d),2*e,hf(p[0],d+e)-hf(p[0],d-e)).normalize();pos.push(...p);nor.push(n.x,n.y,n.z);dat.push(0,T.ground,0,0);uv.push(0,0)}}
 return{pos,nor,dat,uv}}
// Vorderer Huegel: hoch in der Mitte, faellt nach rechts ab
function hv(x,d){return 1.75+.42*Math.exp(-Math.pow((x+.1)/2.1,2))-.32*sm(1.2,5,x)-.12*sm(-1,-5,x)+(vn(x*1.1+7,d*1.1)-.5)*.16-Math.pow(Math.max(0,d-9.3),2)*.55}
function bau(b,vorn,an){const k=kitApi(),put=(n,x,d,o={})=>{const s=SP[n];if(!s)throw n;const y=o.y??((vorn?hv(x,d):hoehe(b,x,d))-.03),c=o.c||[s.w/2,s.d/2];k.at(x,y,CAM[2]-d,o.ry||0,()=>k.at(-c[0],0,-c[1],0,()=>s.build(k,{...(s.base||{}),...(o.v||{})},o.f||0)),o.s||1)};
 const tanne=(x,d,h,sd)=>{const y=(vorn?hv(x,d):hoehe(b,x,d))-.05;k.at(x,y,CAM[2]-d,sd,()=>{k.O();k.seed(sd*13+5|0);k.cyl(0,0,0,.05*h,.03*h,h*.3,'trunk','flat',{seg:8});const n=8;for(let i=0;i<n;i++){const t=i/n,q=h*(.27*(1-t)+.035)*k.rr(.9,1.1),y0=h*(.13+t*.74);k.at(k.rr(-.01,.01)*h,y0,k.rr(-.01,.01)*h,k.rr(0,3),()=>{k.cyl(0,0,0,q,q*.12,h*.21,'tanne'+(1+(i+sd|0)%3),'leaf',{seg:11});for(let a=0;a<11;a++){const w=a/11*6.283+.28;k.beam([Math.cos(w)*q*.62,h*.075,Math.sin(w)*q*.62],[Math.cos(w)*q*1.12,-h*.018,Math.sin(w)*q*1.12],h*.055,h*.022,'tanne'+(1+(i+a)%3),'leaf',{same:a>0})}})}})};
 let r=17;const R=(a=0,z=1)=>{r=(r*16807)%2147483647;return a+(z-a)*r/2147483647};
 const baum=()=>b==0?(R()<.72?'wald_wiese_'+Math.floor(R(0,4)):'wald_wiese_4'):b==1?(R()<.35?'wald_wueste_'+Math.floor(R(0,4)):R()<.6?'kaktus_'+Math.floor(R(0,3)):'wald_wueste_4'):'wald_bergland_'+Math.floor(R(0,6));
 const gras=['gras_','gras_wueste_','gras_bergland_'][b],stein=['stein_','stein_wueste_','stein_bergland_'][b];
 if(vorn){put('figur_steht_leer_N',X(625,9.2),9.2,{s:.92,ry:-.22,c:[1,.5]});
  for(let i=0;i<150;i++){const d=R(7.4,9.9),x=X(R(-20,1300),d);if(Math.abs(x-X(625,d))<.3)continue;put(gras+Math.floor(R(0,6)),x,d,{s:R(.55,.95)})}
  for(const[c,d,i]of[[770,9,1],[800,8.9,0],[330,9,2],[1090,8.6,2],[1130,8.8,1]])put(stein+i,X(c,d),d,{s:.9});
  if(b==0){put('wald_wiese_1',X(1235,9.4),9.4,{s:1.05});put('wald_wiese_3',X(70,9),9,{s:1})}if(b==1){put('wald_wueste_1',X(1200,9),9,{s:.95});put('kaktus_0',X(120,8),8,{s:1.1})}if(b==2){tanne(X(1165,9.4),9.4,2.5,7);tanne(X(1225,8.8),8.8,2.1,21);tanne(X(95,8.6),8.6,2.3,33);tanne(X(200,9.3),9.3,1.7,40)}
  return k.done()}
 // Werk: Mine -> Band -> Kraftwerk 2 (Kohle), Muehle -> Kraftwerk 2 (Staub), hinten rechts ein altes Kraftwerk
 const g=GG,zx=x=>AX+x*g,zd=z=>32.5-z*g,P=(n,x,z,v,f)=>put(n,zx(x),zd(z),{y:0,s:g,v,f});
 P('kraftwerk2_E',4,2,{kohle:4,staub:4,glut:an?3:0,brenner:an?3:0});P('band_E',.5,1.5);P('mine_E',-2,1,{},2);
 k.seed(3);for(let i=0;i<12;i++)k.at(zx(-.9+i*.24),.17*g,CAM[2]-zd(1.5),0,()=>k.lump(0,.06,0,.13),g);
 P('kohlemuehle_E',0,3,{fill:3});P('band_E',.5,3.5);for(let i=0;i<4;i++)P('kohlenstaub_'+i,1.15+i*.26,3.5);
 put('kraftwerk_E',X(1135,41),41,{s:1.35,v:{fill:4,glow:an?3:0}});
 // Stadt am Horizont, wachsend zur Mitte
 const D0=84,HO=[.2,.3,.25,.45,.6,.5,.85,.7,1,.6,.8,.5,.35,.45,.25,.15];for(let j=0;j<5;j++)for(let i=0;i<16;i++){const c=612+i*16+R(-5,5)+(j%2)*8,m=HO[i]+R(-.2,.2)-(j<2?.35:0);if(R()<.16)continue;let n,q=1.5,v={lit:an?9:0};if(j==3&&i==9){n='rathaus_0_4';q=2.2}else if(m>.62&&j>1){n='wohnturm_'+Math.floor(R(0,3))+'_4';q=1.5+R(0,.75)*m}else if(m>.36){n='wohnblock_quer_'+Math.floor(R(0,3))+'_'+Math.floor(R(2,5));q=1.4}else{n=`haus_${Math.floor(R(0,4))}_${Math.floor(R(1,4))}`;v={lit:an?1:0}}put(n,X(c,D0),D0-7+j*3.6,{s:q,y:0,v})}
 // Strommasten vom Werk zur Stadt
 const M=[[1088,33],[985,43],[912,54],[862,65],[826,77]].map(([c,d],i)=>[X(c,d),d]);const top=(m,o)=>[m[0]+o*1.7,hoehe(b,...m)+1.9*1.7,CAM[2]-m[1]];
 for(const m of M)put('strommast',m[0],m[1],{s:1.7,c:[1.5,1]});
 const seil=(a,c,q)=>{const p=[];for(let i=0;i<=14;i++){const t=i/14;p.push([a[0]+(c[0]-a[0])*t,a[1]+(c[1]-a[1])*t-q*4*t*(1-t),a[2]+(c[2]-a[2])*t])}k.O();k.tube(p,.028,'dark','cable')};
 for(let i=0;i<M.length-1;i++)for(const o of[-.46,.46])seil(top(M[i],o),top(M[i+1],o),.55);seil(top(M[0],-.46),[zx(5.72),.8*g,CAM[2]-zd(.5)],.2);seil(top(M[0],.46),[zx(5.72),.8*g,CAM[2]-zd(1.5)],.2);
 // Baeume, Gras, Steine
 const frei=(x,d)=>flach(x,d)<.2&&!(b==0&&Math.abs(x-fluss(d))<2.3)&&!(Math.abs(d-84)<16&&Math.abs(x-X(735,84))<11)&&!M.some(m=>Math.abs(m[0]-x)<1.2&&Math.abs(m[1]-d)<4);
 const NB=[300,70,330][b];for(let i=0;i<NB;i++){const d=16+Math.pow(R(),.8)*62,x=X(R(-30,1310),d);if(!frei(x,d)||vn(x*.12+b*9,d*.09+4)<[.52,.4,.5][b]&&R()<.93)continue;{const c=CX+x*F/d;if(c>600&&c<860&&d<74&&d>24||c>600&&c<1080&&d<28)continue}if(b==2)tanne(x,d,R(2.4,4.6),R(1,60));else put(baum(),x,d,{s:R(1.0,1.5),c:[1.5,1]})}
 for(let i=0;i<420;i++){const d=12.5+R()*R()*40,x=X(R(-10,1290),d);if(frei(x,d))put(gras+Math.floor(R(0,6)),x,d,{s:R(1.1,1.9)})}
 for(let i=0;i<[26,50,90][b];i++){const d=14+R()*R()*50,x=X(R(-10,1290),d);if(frei(x,d))put(stein+Math.floor(R(0,3)),x,d,{s:R(1,2.1)})}
 return k.done()}
const G3=THREE.GLSL3,FV=`in vec3 position;void main(){gl_Position=vec4(position.xy,0.,1.);}`;
const MAIN=`uniform vec3 camp,fogc,g0,g1,g2,wl,wd,amb,key,gegen;uniform float vorn,an,bio,fogd;uniform vec4 feuer[4];
float dep(ivec2 q){return camp.z-texelFetch(P,q,0).z;}
float frv(float d){return (590.-640.)*d/1150.+3.2*sin(d*.105+.6)-1.5-9.*smoothstep(34.,12.,d);}
vec3 boden(vec3 p,out float w){w=0.;vec2 u=p.xz;float d=camp.z-p.z;float k=clamp(d/26.,.45,4.);float a=fbm(u*.28),b=fbm(u*1.1/k+7.),s=fbm(u*5./k);vec3 g=mix(g0,g1,smoothstep(.36,.62,a+.25*(b-.5)));g*=.92+.13*step(.55,b)+.06*step(.62,s);
 if(bio>.5&&bio<1.5){float r=sin((p.z*1.6+p.x*.35+2.2*vn(u*.35))*2.2);g*=.95+.1*step(.45,r)*step(d,40.);}
 if(bio>1.5)g=mix(g,g2,step(.56,fbm(u*.7+30.))*.85);
 float werk=max(abs(p.x-6.4)-7.4,abs(d-31.2)-5.)+1.6*(b-.5);vec3 e=g2*(.9+.2*step(.5,b));if(vorn<.5&&bio<1.5)g=mix(g,e,step(werk,0.));else if(vorn<.5)g=mix(g,g2*.72,step(werk,0.));
 if(bio<.5&&vorn<.5){float r=abs(p.x-frv(d));if(r<2.+.3*(b-.5))g=g2;if(r<1.62+.35*(b-.5)){w=1.;float v=vn(vec2(p.x*.7,p.z*(3.2/k)));g=mix(wd,wl,clamp(smoothstep(16.,75.,d)+.35*step(.62,v)-.12*step(v,.3),0.,1.));}}
 return g;}
vec2 kante(ivec2 q){vec4 a=texelFetch(P,q,0),b=texelFetch(N,q,0);float o=0.,e=0.,d0=camp.z-a.z,t=.25+d0*.012;ivec2 m=ivec2(res)-1;for(int i=0;i<4;i++){ivec2 k=clamp(q+ivec2(i==0?1:i==1?-1:0,i==2?1:i==3?-1:0),ivec2(0),m);vec4 A=texelFetch(P,k,0),B=texelFetch(N,k,0);float d1=camp.z-A.z;if(A.w!=a.w&&(d1>d0+t*.5||A.w<0.))o=1.;if(d1>d0+t)o=1.;if(A.w==a.w&&(B.w!=b.w||dot(B.xyz,b.xyz)<.8)&&d1>=d0-.02)e=1.;}return vec2(o,e);}
layout(location=1)out vec4 O2;
void main(){ivec2 q=ivec2(gl_FragCoord.xy);O2=vec4(0);if(texelFetch(P,q,0).w<-.5){O=vec4(0.);return;}vec3 c=albedo(q);vec4 p=pp,n=nn;int t=int(ii.y+.5);float wt=0.;float d=camp.z-p.z;
 if(t==4)c=boden(p.xyz,wt);else c=mix(c,pal[int(ii.x+.5)],smoothstep(30.,55.,d));
 vec2 L2=texelFetch(L,q,0).xy;float b=bayer(ivec2(q.x,int(res.y)-1-q.y))-.5;bool em=t==8||t==13;
 float back=max(0.,dot(normalize(n.xyz),normalize(vec3(.1,.42,-1.))));
 float a=floor(clamp(L2.x+b*.12,0.,1.2)*6.+.5)/6.,ke=floor(clamp(L2.y+b*.16,0.,1.2)*5.+.5)/5.,ba=floor(clamp(back*L2.x+b*.14,0.,1.)*5.+.5)/5.;
 if(t==12||(t==5&&d>60.))ke*=.8;
 vec3 li=amb*(.3+.8*a)+key*ke+gegen*ba;if(wt>.5)li=vec3(1.);
 vec3 o=c*li;
 if(an>.5){for(int i=0;i<4;i++){vec3 v=feuer[i].xyz-p.xyz;float r=length(v);float f=feuer[i].w/(1.+r*r*1.1)*(.35+.65*max(0.,dot(n.xyz,v/r)));f=floor(f*5.+.5+b*.8)/5.;o+=c*vec3(1.,.52,.22)*f*1.5;}
  if(d>60.&&t!=4){}else if(d>58.&&wt<.5){float f=smoothstep(15.,3.,length(vec2(p.x-frv(0.)*0.-(735.-640.)*84./1150.,(d-80.)*.6)));o+=c*vec3(1.,.66,.3)*floor(f*4.+b*.9+.5)/4.*.5;}}
 if(em)o=an>.5?c*1.06:c*.5;
 vec2 e=kante(q);if(t!=4&&!em){if(e.x>.5&&d<58.)o*=t==12?vec3(.78):vec3(.5,.5,.58);else if(e.y>.5&&n.y>.6)o*=1.18;else if(e.y>.5&&d<58.)o*=.86;}
 if(vorn<.5&&!(em&&an>.5)){float f=1.-exp(-max(0.,d-22.)/fogd);f=floor(f*14.+b*.9+.5)/14.;o=mix(o,fogc,f);}
 O=vec4(floor(clamp(o,0.,1.)*44.+.5)/44.,wt>.5?.8:1.);
 if(em){float h=t==13?1.:fract(sin(p.w*12.98+n.w*78.23)*43758.5)*.8+.1;O2=vec4(h,h,h,1.);}}`;
let C;
function init(){const r=new THREE.WebGLRenderer({antialias:false});r.setSize(W,H,false);r.autoClear=false;r.outputColorSpace=THREE.LinearSRGBColorSpace;const near={minFilter:THREE.NearestFilter,magFilter:THREE.NearestFilter,type:THREE.FloatType,generateMipmaps:false};const cam=new THREE.Camera();
 const gm=new THREE.RawShaderMaterial({glslVersion:G3,side:THREE.DoubleSide,vertexShader:`in vec3 position,normal;in vec4 dat;in vec2 uv;out vec3 p,n;out vec2 u;flat out vec4 d;void main(){p=position;n=normal;d=dat;u=uv;float z=${CAM[2]}.-p.z;vec2 s=vec2(${CX}.*z+${F}.*p.x,${H-HOR}.*z+${F}.*(p.y-${CAM[1]}))/vec2(${W}.,${H}.)*2.;float n0=3.,f0=260.;gl_Position=vec4(s-z,((f0+n0)*z-2.*f0*n0)/(f0-n0),z);}`,fragmentShader:`precision highp float;in vec3 p,n;in vec2 u;flat in vec4 d;layout(location=0)out vec4 a;layout(location=1)out vec4 b;layout(location=2)out vec4 c;void main(){a=vec4(p,d.w);b=vec4(normalize(n),d.z);c=vec4(d.xy,u);}`});
 const gb=new THREE.WebGLRenderTarget(W,H,{...near,count:3}),SM=2048,sh=new THREE.WebGLRenderTarget(SM,SM,{...near,format:THREE.RedFormat});
 const lu={U:{value:new THREE.Vector4()},V:{value:new THREE.Vector4()},D:{value:new THREE.Vector3()},c0:{value:new THREE.Vector3()}},LV=`uniform vec4 U,V;uniform vec3 D,c0;vec3 L(vec3 p){return vec3(dot(p,U.xyz)*U.w,dot(p,V.xyz)*V.w,dot(p,D));}`;
 const dm=new THREE.RawShaderMaterial({glslVersion:G3,side:THREE.DoubleSide,uniforms:lu,vertexShader:`in vec3 position;${LV}out float z;void main(){vec3 l=L(position-c0);z=l.z;gl_Position=vec4(l.xy,-l.z/200.,1.);}`,fragmentShader:`precision highp float;in float z;out vec4 o;void main(){o=vec4(z,0,0,1);}`});
 const lt=new THREE.WebGLRenderTarget(W,H,{...near,type:THREE.HalfFloatType}),O=THREE.OneFactor;
 const lm=new THREE.RawShaderMaterial({glslVersion:G3,depthTest:false,depthWrite:false,transparent:true,blending:THREE.CustomBlending,blendSrc:O,blendDst:O,blendEquation:THREE.AddEquation,blendSrcAlpha:O,blendDstAlpha:O,uniforms:{...lu,P:{value:gb.textures[0]},N:{value:gb.textures[1]},S:{value:sh.texture},w:{value:new THREE.Vector4()},bi:{value:.02}},vertexShader:FV,fragmentShader:`precision highp float;uniform sampler2D P,N,S;uniform vec4 w;uniform float bi;${LV}out vec4 o;void main(){ivec2 q=ivec2(gl_FragCoord.xy);vec3 p=texelFetch(P,q,0).xyz,n=texelFetch(N,q,0).xyz;float c=dot(n,D),v=0.;if(c>0.){vec3 l=L(p+n*bi-c0);float z=texture(S,l.xy*.5+.5).r;v=(max(abs(l.x),abs(l.y))>.99||z<l.z+bi+bi*3.*(1.-c)||z==-999.)?1.:0.;}o=w*v*max(c,0.);}`});
 const pal=PAL.map(k=>{const n=parseInt(S.pal[k].slice(1),16);return new THREE.Vector3((n>>16)/255,(n>>8&255)/255,(n&255)/255)}),v3=()=>({value:new THREE.Vector3()});
 const pre=COMP.slice(0,COMP.indexOf('float lum(')).replace('out vec4 O;','layout(location=0)out vec4 O;'),by=COMP.slice(COMP.indexOf('float bayer('),COMP.indexOf('float smk('));
 const cm=new THREE.RawShaderMaterial({glslVersion:G3,depthTest:false,blending:THREE.NoBlending,defines:{STYLE:2,NP:PAL.length},uniforms:{P:{value:gb.textures[0]},N:{value:gb.textures[1]},I:{value:gb.textures[2]},L:{value:lt.texture},pal:{value:pal},smoke:{value:[...Array(22)].map(()=>new THREE.Vector4())},tile:{value:32},time:{value:0},ismain:{value:0},res:{value:new THREE.Vector2(W,H)},sprite:{value:0},clip:{value:new THREE.Vector4()},camp:{value:new THREE.Vector3(...CAM)},fogc:v3(),g0:v3(),g1:v3(),g2:v3(),wl:v3(),wd:v3(),amb:v3(),key:v3(),gegen:v3(),vorn:{value:0},an:{value:0},bio:{value:0},fogd:{value:60},feuer:{value:[...Array(4)].map(()=>new THREE.Vector4())}},vertexShader:FV,fragmentShader:pre+by+MAIN});
 const out=new THREE.WebGLRenderTarget(W,H,{minFilter:THREE.NearestFilter,magFilter:THREE.NearestFilter,count:2});const mk=m=>{const s=new THREE.Scene(),q=new THREE.Mesh(new THREE.PlaneGeometry(2,2),m);q.frustumCulled=false;s.add(q);return s};
 const li=[],NS=30,NK=6;let tot=0;for(let i=0;i<NS;i++){const y=.15+.85*(i+.5)/NS,a=i*2.399963,q=Math.sqrt(1-y*y),e=(1+2*y)/3;li.push([q*Math.cos(a),y,q*Math.sin(a),e,0]);tot+=e*y}li.forEach(l=>l[3]/=tot);const K=new THREE.Vector3(-1,.42,.55).normalize();for(let i=0;i<NK;i++){const v=K.clone().add(new THREE.Vector3(0,.02*(i-2),.03*(i%3-1))).normalize();li.push([v.x,v.y,v.z,0,1/NK])}
 C={r,cam,gm,dm,lm,cm,gb,sh,lt,out,lu,li,ls:mk(lm),cs:mk(cm)}}
const geo=(...gs)=>{const g=new THREE.BufferGeometry(),j=(k,n)=>{const l=gs.reduce((s,q)=>s+q[k].length,0),a=new Float32Array(l);let o=0;for(const q of gs){a.set(q[k],o);o+=q[k].length}return new THREE.BufferAttribute(a,n)};g.setAttribute('position',j('pos',3));g.setAttribute('normal',j('nor',3));g.setAttribute('dat',j('dat',4));g.setAttribute('uv',j('uv',2));return g};
const ohneBoden=k=>({pos:k.pos.subarray(18),nor:k.nor.subarray(18),dat:k.dat.subarray(24),uv:k.uv.subarray(12)});
function zeichne(b,vorn,an,F0){const{r,cam,lu}=C;const g=geo(gelaende(b,vorn),ohneBoden(bau(b,vorn,an)));const mesh=m=>{const s=new THREE.Scene(),q=new THREE.Mesh(g,m);q.frustumCulled=false;s.add(q);return s};
 r.setRenderTarget(C.gb);r.setClearColor(0,0);r.clear();// leere Punkte: Objekt -1
 C.cl??=(()=>{const m=new THREE.RawShaderMaterial({glslVersion:G3,depthTest:false,depthWrite:false,vertexShader:FV,fragmentShader:`precision highp float;layout(location=0)out vec4 a;layout(location=1)out vec4 b;layout(location=2)out vec4 c;void main(){a=vec4(0,0,-999,-1);b=vec4(0,1,0,0);c=vec4(0);}`});const s=new THREE.Scene(),q=new THREE.Mesh(new THREE.PlaneGeometry(2,2),m);q.frustumCulled=false;s.add(q);return s})();r.render(C.cl,cam);r.render(mesh(C.gm),cam);
 r.setRenderTarget(C.lt);r.clear();const ds=mesh(C.dm),ext=vorn?6:17;lu.c0.value.set(vorn?0:3,vorn?2:.5,vorn?21:-1);C.lm.uniforms.bi.value=vorn?.012:.03;
 for(const l of C.li){const D=new THREE.Vector3(l[0],l[1],l[2]),U=new THREE.Vector3(0,0,1).cross(D).normalize(),V=D.clone().cross(U);lu.U.value.set(U.x,U.y,U.z,1/ext);lu.V.value.set(V.x,V.y,V.z,1/ext);lu.D.value.copy(D);r.setRenderTarget(C.sh);r.setClearColor(new THREE.Color(-999,0,0),1);r.clear();r.render(ds,cam);r.setRenderTarget(C.lt);C.lm.uniforms.w.value.set(l[3],l[4],0,0);r.render(C.ls,cam)}
 const u=C.cm.uniforms;for(const n of['fogc','g0','g1','g2','wl','wd','amb','key','gegen'])u[n].value.set(...F0[n]);u.fogd.value=F0.fogd;u.vorn.value=vorn?1:0;u.an.value=an?1:0;u.bio.value=b;
 const gg=GG,fx=x=>AX+x*gg,fz=z=>CAM[2]-(32.5-z*gg);[[fx(4.05),.6,fz(2.3),1.5],[fx(4.05),1.3,fz(2.3),1.0],[X(1135,41),1.,-10.2,1.],[0,-99,0,0]].forEach((f,i)=>u.feuer.value[i].set(...f));
 r.setRenderTarget(C.out);r.setClearColor(0,0);r.clear();r.render(C.cs,cam);const lies=i=>{const a=new Uint8Array(W*H*4),f=new Uint8Array(W*H*4);r.readRenderTargetPixels(C.out,0,0,W,H,a,undefined,i);for(let y=0;y<H;y++)f.set(a.subarray((H-1-y)*W*4,(H-y)*W*4),y*W*4);return f};
 const enc=a=>{let s='';for(let i=0;i<a.length;i+=8192)s+=String.fromCharCode(...a.subarray(i,i+8192));return btoa(s)};const o=[enc(lies(0)),an?enc(lies(1)):null];g.dispose();return o}
window.start=(b,F0,teile)=>{if(!C)init();const o={};if(teile.includes('m'))o.mitte=zeichne(b,false,false,F0)[0];if(teile.includes('l'))[o.licht,o.gruppe]=zeichne(b,false,true,F0);if(teile.includes('v'))o.vorn=zeichne(b,true,false,F0)[0];return o};
