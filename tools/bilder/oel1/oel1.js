// Oel Teil 1: Oelfeld, Rohre mit Bruecke und Schauglas, Tiefpumpe (2x2), Tank (2x2), Oelkraftwerk (3x3), getragene Bauteile und Symbole
import * as THREE from 'three';
import {PAL} from './scene.js';import {STYLES} from './styles.js';import {teile,DIRS,DX,DZ,P} from './teile.js';
const HP=Math.PI/2,PX=1/32;
// ================ Masse, die fuer ALLE Rohre und Flansche gelten (in Feldern, 1 Feld = 64 Einheiten breit) ================
export const ROHR={r:.094,h:.125}; // Halbmesser und Hoehe der Achse: 12 Einheiten dick, Achse 8 Einheiten ueber dem Boden
const R=ROHR.r,H=ROHR.h;
const plus=(a,b,s=1)=>[a[0]+b[0]*s,a[1]+b[1]*s,a[2]+b[2]*s],mal=(a,s)=>a.map(x=>x*s),len=a=>Math.hypot(...a),einh=a=>mal(a,1/len(a)),kreuz=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
// Ecken eines Linienzugs mit Halbmesser q abrunden
const rund=(pts,q)=>{const r=[pts[0]];for(let i=1;i<pts.length-1;i++){const p=pts[i],a=einh(plus(pts[i-1],p,-1)),b=einh(plus(pts[i+1],p,-1)),w=Math.min(q,len(plus(pts[i-1],p,-1))*.5,len(plus(pts[i+1],p,-1))*.5);
  const recht=Math.abs(a[0]*b[0]+a[1]*b[1]+a[2]*b[2])<.01;for(let j=0;j<=10;j++){const t=j/10;if(recht){const c=plus(plus(p,a,w),b,w),u=t*HP;r.push(plus(plus(c,b,-w*Math.cos(u)),a,-w*Math.sin(u)))}else r.push([0,1,2].map(n=>(1-t)*(1-t)*(p[n]+a[n]*w)+2*t*(1-t)*p[n]+t*t*(p[n]+b[n]*w)))}}
 r.push(pts.at(-1));return r};
// Rohr entlang eines Linienzugs, glatte Normalen, offen an den Enden
export const zug=(k,pts,r=R,pal='oelrohr',type='rohr',o={})=>{const n=pts.length,seg=o.seg||18,pp=[],nn=[];let S=null;const ringe=pts.map((p,i)=>{const t=einh(plus(pts[Math.min(n-1,i+1)],pts[Math.max(0,i-1)],-1));let s=kreuz(t,[0,1,0]);if(len(s)>.2)S=einh(s);else if(!S)S=[1,0,0];const u=einh(kreuz(S,t));return[...Array(seg+1)].map((_,j)=>{const a=j*2*Math.PI/seg,v=plus(mal(S,Math.cos(a)),u,Math.sin(a));return[plus(p,v,r),v]})});
 for(let i=0;i<n-1;i++)for(let j=0;j<seg;j++)for(const[a,b]of[[i,j],[i+1,j],[i+1,j+1],[i,j],[i+1,j+1],[i,j+1]]){pp.push(...ringe[a][b][0]);nn.push(...ringe[a][b][1])}
 const g=new THREE.BufferGeometry();g.setAttribute('position',new THREE.Float32BufferAttribute(pp,3));g.setAttribute('normal',new THREE.Float32BufferAttribute(nn,3));k.add(g,pal,type,o)};
// Scheibe oder Ring: Mitte p, Achse u, Halbmesser r, Dicke l (p liegt in der Mitte der Dicke)
export const scheibe=(k,p,u,r,l,pal,type='metal',o={})=>k.beam(plus(p,u,-l/2),plus(p,u,l/2),r,1,pal,type,{round:1,...o});
// Viereck mit vorgegebener Normale
export const vier=(k,a,b,c,d,n,pal,type,o={})=>{const g=new THREE.BufferGeometry();g.setAttribute('position',new THREE.Float32BufferAttribute([...a,...b,...c,...a,...c,...d],3));g.setAttribute('normal',new THREE.Float32BufferAttribute([...n,...n,...n,...n,...n,...n],3));k.add(g,pal,type,o)};
const quer=u=>{let s=kreuz(u,[0,1,0]);s=len(s)>.2?einh(s):[1,0,0];return[s,einh(kreuz(s,u))]};
// Flansch mit Blinddeckel und Schraubenkranz. e = Punkt auf der Achse, in dem die Aussenflaeche liegt, u = Richtung nach aussen
export const flansch=(k,e,u,o={})=>{const r=o.r||.15,pal=o.pal||'oelrohrD';k.O();scheibe(k,plus(e,u,-.082),u,r,.044,pal);scheibe(k,plus(e,u,-.029),u,r*.97,.042,o.deckel||'blind');
 const[s,v]=quer(u);for(let i=0;i<8;i++){const a=(i+.5)*Math.PI/4,q=plus(plus(e,s,Math.cos(a)*r*.76),v,Math.sin(a)*r*.76);k.beam(plus(q,u,-.11),plus(q,u,.004),.036,.036,'schraube','metal',{same:i>0})}
 if(!o.glatt)scheibe(k,plus(e,u,.0),u,r*.36,.012,pal)};
// Naht: schmaler genieteter Ring um das Rohr
const naht=(k,p,u,r=R)=>{scheibe(k,p,u,r+.012,.066,'oelrohrD','metal');const[s,v]=quer(u);for(const a of[.35,.85,1.35,1.85,2.35,2.85]){const q=plus(plus(p,s,Math.cos(a)*(r+.012)),v,Math.sin(a)*(r+.012));k.beam(plus(q,u,-.016),plus(q,u,.016),.03,.03,'niete','metal',{same:1})}};
// ---- Bild fuer Bild gemalte Lagen. eigen = nur Bildpunkte der mit k.eigen(1) gebauten Teile
const rgb=n=>{const h=STYLES.c.pal[n];return[1,3,5].map(i=>parseInt(h.slice(i,i+2),16))};
const STOFFE={roh:['stoffRoh',1],schwer:['stoffSchwer',1],diesel:['stoffDiesel',1],gas:['stoffGas',.62]};
// Fenster fuellen: alle Bildpunkte der Farbe 'glasleer' von unten nach oben bis zum Anteil t. Die Glasflaeche scheint leicht durch
const fuellung=(stoff,t)=>(q,{b,N3,I,N})=>{const g=PAL.indexOf('glasleer'),L=[];let y0=1e9,y1=-1;for(let i=0;i<N*N;i++)if(b[i*4+3]&&Math.round(I[i*4])==g){const y=i/N|0;y0=Math.min(y0,y);y1=Math.max(y1,y);L.push(i)}
 const n=Math.max(1,Math.round((y1-y0+1)*t)),[f,al]=STOFFE[stoff],F=rgb(f);for(const i of L){const y=i/N|0,x=i%N,o=y1-n+1;let drin=y>=o;if(stoff=='schwer'&&y==o-1&&t<1&&(x*7+3)%5==0)drin=true;if(!drin)continue; // Schweroel: zaeh, haengt am Glas
  const h=(b[i*4]+b[i*4+1]+b[i*4+2])/3/118,m=y==o&&stoff!='schwer'?1.16:1;for(let c=0;c<3;c++)q[i*4+c]=Math.min(255,Math.round(F[c]*(.72+.28*h)*m));q[i*4+3]=Math.round(255*al)}};

export function oel1(S,pkt){
 const each=f=>{for(let d=0;d<4;d++)f(d,DIRS[d])};
 // ================ Oelfeld ================ gemalt, nicht gebaut: flache Lachen ohne harte Kante
 const zahl=s=>{let v=s*7919%2147483647;return(a=0,b=1)=>{v=v*16807%2147483647;return a+(b-a)*v/2147483647}};
 const B4=[0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5],bay=(x,y)=>(B4[(y&3)*4+(x&3)]+.5)/16;
 const hsh=(x,y)=>{const s=Math.sin(x*127.1+y*311.7)*43758.5453;return s-Math.floor(s)},rausch=(x,y)=>{const a=Math.floor(x),b=Math.floor(y),u=x-a,v=y-b,f=t=>t*t*(3-2*t);return(hsh(a,b)*(1-f(u))+hsh(a+1,b)*f(u))*(1-f(v))+(hsh(a,b+1)*(1-f(u))+hsh(a+1,b+1)*f(u))*f(v)};
 // Je Bild eigene Lachen [x,y,Halbachse x,Halbachse y,Staerke] in Bildpunkten, Staerke unter .4 = nur feuchte Erde. Gross, lang, geteilt, fast trocken gemischt und zum Teil ueber den Feldrand hinaus, damit kein Raster entsteht
 const LACHEN=[[[13,12,13,7.6],[25,17,9,5],[6,20,7,4],[17,3,14,5,.3]],[[14,19,14,4],[27,23,9,4],[4,15,6,2.6],[16,13,13,6,.3]],[[10,6,8,3.4],[24,18,8,4],[15,11,14,8,.32]],[[8,17,10,6.6],[20,10,10,5],[30,6,7,4.6],[17,21,14,6,.3]],
  [[20,11,7,3.4],[14,13,15,9,.34]],[[3,3,8,3.8],[13,9,8,3.8],[22,17,8,4.4],[30,23,8,4],[20,8,12,6,.3]],[[24,7,10,6],[14,14,8,3.8],[9,12,12,8,.3]],[[7,21,9,3.8],[20,5,9,4],[28,15,6,3.6],[14,13,14,8,.33]]];
 const BLASEN=[[[20,14,2.4]],[[14,18,2.2]],[],[[9,17,2.3]],[],[[23,18,2.2]],[[25,7,2.6]],[]];
 const welle=(x,y,i)=>rausch(x*.17+y*.09+i*7.3,y*.21-x*.07+i*3.1)-.5; // schraeg liegendes, grobes Rauschen: keine senkrechten Kanten
 const lache=i=>({BL:BLASEN[i],wert:(x,y)=>{let v=0;const e=Math.min(x+5.5,36.5-x,(y+4.5)*1.2,(28.5-y)*1.2);if(e<=0)return 0;const X=x+welle(x,y,i)*5,Y=y+welle(x+40,y,i)*4;for(const[a,b,p,q,w=1]of LACHEN[i]){const d=((X-a)/p)**2+((Y-b)/q)**2;v+=w*Math.exp(-d*1.1)}return v*Math.min(1,.3+e/6)}});
 const malen=(b,{OX,OY,N},f)=>{for(let y=-5;y<31;y++)for(let x=-6;x<39;x++){const c=f(x,y);if(!c)continue;const i=((y+OY)*N+x+OX)*4;for(let j=0;j<4;j++)b[i+j]=Math.round(c[j])}};
 const RAUS=(x,y)=>x<-5||x>36||y<-4||y>28;
 for(let i=0;i<8;i++){const{wert,BL}=lache(i);
  // Schattenbild = feuchter Saum: die Erde ringsum ist getraenkt und laeuft weich aus
  S(`oelfeld_${i}_schatten`,1,1,.4,k=>k.O(),{noShadow:1,nach:(b,c)=>malen(b,c,(x,y)=>{if(RAUS(x,y))return;const a=Math.max(0,Math.min(1,(wert(x,y)-.08)/.36)),s=Math.floor(a*4+bay(x,y))/4;return s>0&&[30,23,17,s*92]})});
  S(`oelfeld_${i}`,1,1,.4,k=>k.O(),{noShadow:1,nach:(b,c)=>malen(b,c,(x,y)=>{if(RAUS(x,y))return;const v=wert(x,y);
   // zaehe Blase: flache Kuppel, nur oben links ein matter Bogen, unten rechts versinkt sie im Oel
   for(const[a,e,r]of BL){const dx=x-a,dy=(y-e)*1.2,d=Math.hypot(dx,dy);if(d<r+.45){const l=(-dx*.55-dy*.83)/Math.max(d,.1);if(d>=r-.55)return l>.55?[104,96,86,255]:l>0?[66,58,51,255]:[13,11,11,255];return l>.3&&r>2?[58,51,46,255]:[40,34,30,255]}}
   if(v<.44){const t=(v-.27)/.17;return t>0&&bay(x,y)<t?[43,34,27,215]:null} // Rand laeuft in feinem Punktmuster aus
   const gx=(wert(x+1,y)-wert(x-1,y))/2,gy=(wert(x,y+1)-wert(x,y-1))/2,g=Math.max(.035,Math.hypot(gx,gy)),l=(gx*.55+gy*.85)/g,w=(v-.44)/g; // l>0: Rand oben links, w = Abstand zum Rand in Bildpunkten
   if(w<1)return l>0?[31,24,20,255]:[52,42,34,255]; // die Lache liegt tiefer als der Boden: oben links Kante im Schatten, unten rechts Licht
   // matter Schimmer am Rand: der Film spiegelt den grauen Himmel, stumpf blaugrau, oliv und violettbraun
   if(w<2.3&&l<-.15&&v<.75){const t=rausch(x/4.5+i*3,y/3+5);return t>.62?[70,77,82,255]:t>.4?[70,67,54,255]:[64,54,57,255]}
   if(w<3.4&&l<.1)return[37,33,32,255];
   return rausch(x/7+y/9+i*5,y/2.4-x/12)>.66&&w>3.5?[31,27,27,255]:v>.95?[18,15,15,255]:[24,20,18,255]})})}
 // ================ Rohre ================ Bits: 1 O, 2 S, 4 W, 8 N. Gebaut mit gerader Fortsetzung in den Nachbarfeldern, ausgeschnitten wird das eigene Feld
 const CLIP=[0,0,1,1],M=[.5,H,.5],U=d=>[DX[d],0,DZ[d]],arm=(d,l)=>plus(M,U(d),l);
 const schelle=(k,d,sockel)=>{const u=U(d),s=U((d+1)%4);k.O();if(sockel){k.box(.5,0,.5,d%2?.36:.17,.045,d%2?.17:.36,'concrete','conc',{b:0})}else for(const q of[-1,1])k.beam(plus(plus([.5,.02,.5],s,q*.13),u,-.05),plus(plus([.5,.02,.5],s,q*.13),u,.05),.06,.04,'schelle','metal');
  k.O();scheibe(k,M,u,R+.022,.09,'schelle','metal');for(const q of[-1,1]){const p=plus([.5,.05,.5],s,q*.128);k.beam(plus(p,u,-.045),plus(p,u,.045),.05,.03,'schelle','metal',{same:1})}};
 const rohr=(k,n,o={})=>{const A=[0,1,2,3].filter(d=>n>>d&1);k.O();
  if(!A.length){zug(k,[arm(2,.2),arm(0,.2)]);k.O();naht(k,M,U(0));flansch(k,arm(0,.24),U(0));flansch(k,arm(2,.24),U(2));return}
  const nahtAn=d=>{for(const l of[.25,.75,1.25])naht(k,arm(d,l),U(d))};
  if(A.length==1){const d=A[0],g=(d+2)%4;zug(k,[arm(d,1.6),arm(d,-.02)]);nahtAn(d);flansch(k,arm(g,.05),U(g));return}
  if(A.length==2&&(A[1]-A[0])%2==0){const d=A[0];zug(k,[arm(d,1.6),arm(d+2,1.6)]);nahtAn(d);nahtAn(d+2);if(o.b)schelle(k,d,o.b);return}
  if(A.length==2){const q=.34,p=rund([arm(A[0],1.6),M,arm(A[1],1.6)],q);zug(k,p);for(const d of A)for(const l of[q+.01,.75])naht(k,arm(d,l),U(d));return}
  // Abzweig: dickere Muffe in der Mitte, an jedem Arm ein Bund
  for(const d of A)zug(k,[arm(d,0),arm(d,1.6)]);for(const d of A)naht(k,arm(d,.75),U(d));k.O();const L=A.filter(d=>A.includes((d+2)%4)&&d<2);for(const d of L)zug(k,[arm(d,-.19),arm(d,.19)],R+.03,'oelrohrD');
  for(const d of A){if(!L.includes(d%2))zug(k,[M,arm(d,.19)],R+.03,'oelrohrD');scheibe(k,arm(d,.19),U(d),R+.045,.05,'schelle','metal')}};
 for(let n=0;n<16;n++)S(`rohr_${n}`,1,1,.6,k=>rohr(k,n),{clip:n?CLIP:undefined});
 for(const n of[5,10])S(`rohr_${n}b`,1,1,.6,k=>rohr(k,n,{b:1}),{clip:CLIP});
 // Anschluss vorn: wird ueber den Blindflansch an der Suedseite eines Gebaeudes gelegt, wenn dort ein Rohr ansetzt. Ursprung = Randfeld des Gebaeudes
 S('rohr_anschluss_S',1,1,.6,k=>{k.O();zug(k,[[.5,H,-.5],[.5,H,2.5]]);const u=[0,0,1];k.O();scheibe(k,[.5,H,.918],u,.15,.044,'oelrohrD');scheibe(k,[.5,H,.971],u,.146,.042,'blind');const[s,v]=quer(u);for(let i=0;i<8;i++){const a=(i+.5)*Math.PI/4,q=plus(plus([.5,H,1],s,Math.cos(a)*.114),v,Math.sin(a)*.114);k.beam(plus(q,u,-.11),plus(q,u,.004),.036,.036,'schraube','metal',{same:i>0})}},{clip:[0,.94,1,1.1],noShadow:1});
 // Bruecke: West-Ost gerade am Boden, Nord-Sued steigt an und laeuft in einem dickeren Schutzrohr darueber hinweg
 const bruecke=k=>{k.O();zug(k,[[-.6,H,.5],[1.6,H,.5]]);for(const x of[-.25,.12,.88,1.25])naht(k,[x,H,.5],[1,0,0]);
  const h=.38,a=.14,b=.86;k.O();zug(k,rund([[.5,H,-.6],[.5,H,.06],[.5,h,a],[.5,h,b],[.5,H,.94],[.5,H,1.6]],.05));for(const z of[-.25,1.25])naht(k,[.5,H,z],[0,0,1]);
  k.O();zug(k,[[.5,h,a+.03],[.5,h,b-.02]],R+.03,'rohrhell');for(const z of[a+.03,b-.02]){k.O();scheibe(k,[.5,h,z],[0,0,1],R+.06,.06,'schelle','metal')}};
 S('rohr_bruecke',1,1,1,bruecke,{clip:CLIP});

 // ================ Schauglas fuer gerade Rohre ================ Messingfassung mit Glasrohr, darueber der Stoff. Beides sind Lagen ueber rohr_5, rohr_10 (auch _5b, _10b)
 const glasRohr=(k,d,v)=>{rohr(k,d?10:5);const u=U(d),s=U((d+1)%4),L=d?.24:.2,p=(l,q,y)=>plus(plus([.5,y,.5],u,l),s,q);k.eigen(v.nur?0:1);k.O();for(const q of[-1,1])scheibe(k,p(q*(L+.035),0,H),u,R+.045,.075,'messing');
  k.O();if(d){k.box(.5,H+R-.01,.5,.24,.03,2*L,'messing','metal',{b:0});k.eigen(1);k.O();k.quad([.5-.085,H+R+.03,.5-L+.03],[.5+.085,H+R+.03,.5-L+.03],[.5+.085,H+R+.03,.5+L-.03],[.5-.085,H+R+.03,.5+L-.03],'glasleer','stoff')}
  else{const n=[0,.78125,.6242],t=[0,.6242,-.78125],e=(x,h,v)=>plus(plus([x,H,.5],t,h),n,v);for(const q of[-1,1])k.beam(e(.5-L,q*.108,.07),e(.5+L,q*.108,.07),.035,.035,'messing','metal',{same:1}); // Fenster schaut den Betrachter an
   k.eigen(1);k.O();vier(k,e(.5-L+.005,.08,R+.03),e(.5+L-.005,.08,R+.03),e(.5+L-.005,-.08,R+.03),e(.5-L+.005,-.08,R+.03),n,'glasleer','stoff')}
  k.eigen(0)};
 for(let d=0;d<2;d++){const n=`rohr_glas_${d?10:5}`;S(n+'_bau',1,1,.6,(k,v)=>glasRohr(k,d,v),{ohneBild:1,noShadow:1,layers:[[n,{},'eigen']].concat(Object.keys(STOFFE).flatMap(w=>[1,2,3].map(i=>[`${n}_${w}_${i}`,{nur:1},fuellung(w,i/3)])))})}
 // ================ Drehung ================ Modelle sind fuer Blick nach Osten gebaut und werden echt im Uhrzeigersinn gedreht: E, S, W, N
 const gedreht=(k,W,d,fn)=>k.at(W/2,0,W/2,-d*HP,()=>k.at(-W/2,0,-W/2,0,fn)),dreh=(W,d,[x,y,z])=>{for(let i=0;i<d;i++)[x,z]=[W-z,x];return[x,y,z]};
 // Handrad aus Messing auf einer Spindel
 const rad=(k,x,y,z,r=.075,h=.12)=>{k.O();k.cyl(x,y,z,.03,.025,h,'schelle','metal',{seg:8});k.O();k.torus(x,y+h,z,r,.022,'messing',1);k.box(x,y+h-.012,z,r*2,.024,.03,'messingD','metal',{b:0});k.box(x,y+h-.012,z,.03,.024,r*2,'messingD','metal',{b:0})};
 // Oelfleck auf Beton
 const fleck=(k,x,y,z,a,b,w=0)=>{k.part();const n=14;for(let i=0;i<n;i++){const q=j=>{const t=j*2*Math.PI/n,f=1+.16*Math.sin(j*2.3+w)+.1*Math.sin(j*4.1+w);return[x+Math.cos(t)*a*f,y,z+Math.sin(t)*b*f]};const p=q(i),o=q((i+1)%n);k.quad([x,y,z],p,o,[x,y,z],'fett','flat',{same:1})}};
 // ================ Tiefpumpe 2x2 ================ Balken ueber dem Bock, vorn der Pferdekopf ueber dem Bohrloch, hinten Getriebe mit Gegengewicht. Flansch vorn, Zeile 1
 const TP={px:.93,py:1.3,z:1.24,L:.62,T:.52,cx:.44,cy:.5,rc:.17,bild:8}; // Drehpunkt, Achse, Laenge zum Kopf und nach hinten, Kurbelwelle, Kurbel
 const pumpe=(k,d,v)=>gedreht(k,2,d,()=>{const{px,py,z,L,T:TL,cx,cy,rc}=TP,xw=px+L,s=(a,b,w,h,pal,o)=>k.beam(a,b,w,h,pal,'metal',o);
  if(!v.symbol)k.box(1,0,1,1.95,.05,1.95,'concrete','conc');else k.box(1,0,z,1.9,.05,.8,'concrete','conc');if(!v.symbol)fleck(k,xw+.02,.052,z+.2,.38,.36,1);
  // Grundrahmen aus zwei Traegern
  k.O();for(const q of[-1,1])k.box(.76,.05,z+q*.17,1.3,.09,.07,'getriebe','metal');for(const x of[.14,.68,1.2])k.box(x,.05,z,.07,.08,.36,'getriebe','metal');
  // Bock: vier Beine, Querstreben, Lager
  k.O();for(const a of[-1,1])for(const b of[-1,1])s([px+a*.24,.1,z+b*.24],[px+a*.045,py-.06,z+b*.07],.085,.085,'mineBody');for(const b of[-1,1]){s([px-.17,.5,z+b*.17],[px+.17,.5,z+b*.17],.055,.055,'mineBody');s([px-.11,.85,z+b*.125],[px+.11,.85,z+b*.125],.05,.05,'mineBody')}
  k.O();k.box(px,py-.08,z,.18,.09,.26,'getriebe','metal');
  // Getriebe und Motor
  k.O();k.box(cx,.13,z,.3,.46,.2,'getriebe','metal');k.box(cx,.59,z,.34,.04,.24,'schelle','metal');k.O();k.cyl(.13,.24,z,.1,.1,.26,'schelle','metal',{rx:HP,seg:18});
  // Bohrlochkopf: Flansch am Boden, Steigrohr, Kreuzstueck, Ventil mit Handrad. Von hier laeuft der Stutzen zum Feldrand
  k.O();k.cyl(xw,.05,z,.15,.15,.045,'rohoelD','metal',{seg:22});k.cyl(xw,.09,z,.075,.075,.4,'rohoel','metal',{seg:18});k.O();k.cyl(xw,.47,z,.1,.1,.05,'schelle','metal',{seg:18});k.cyl(xw,.52,z,.045,.035,.07,'messing','metal',{seg:12});
  // Stutzen: biegt vom Bohrloch nach vorn auf die Mitte von Zeile 1 ab und bleibt so in jeder Richtung sichtbar
  k.O();zug(k,rund([[xw,H,z],[xw,H,1.5],[2,H,1.5]],.17),R,'rohoel');naht(k,[xw+.2,H,1.5],[1,0,0]);rad(k,xw+.27,H+R-.02,1.5,.08,.13);flansch(k,[2,H,1.5],[1,0,0],{pal:'rohoel'});
  // Schaltkasten mit flachem Blechdach, zwei Faesser
  if(!v.symbol){k.O();k.box(.42,.05,.40,.5,.36,.36,'mineRoof','corr');k.box(.42,.41,.40,.6,.05,.46,'roof2','flat');k.box(.42,.46,.40,.46,.02,.3,'blechD','flat',{b:0});
  k.O();k.cyl(1.22,.05,.32,.13,.13,.3,'gewicht','metal',{seg:20});k.cyl(1.22,.35,.32,.105,.105,.006,'rohoelD','flat',{seg:18});k.O();k.cyl(1.5,.05,.38,.13,.13,.3,'getriebe','metal',{seg:20});k.cyl(1.5,.35,.38,.105,.105,.006,'schelle','flat',{seg:18})}
  if(v.nick==null)return;k.eigen(1);
  // ---- Bewegtes. w = Stellung der Kurbel, t = Neigung des Balkens
  const w=v.nick*2*Math.PI/TP.bild,pin=[cx+rc*Math.cos(w),cy+rc*Math.sin(w)],t=Math.asin(rc*1.25*Math.sin(w)/TL),c=Math.cos(t),e=Math.sin(t),q=(a,b=0,y=0)=>[px+a*c+b*e,py-a*e+b*c,z+y]; // a = entlang des Balkens nach vorn, b = nach oben. t>0: hinten hoch, Kopf unten
  for(const m of[-1,1]){const y=z+m*.17,r=(l,o=0)=>[cx+l*Math.cos(w)-o*Math.sin(w),cy+l*Math.sin(w)+o*Math.cos(w),y];k.O();k.platte(r(-.06),r(.2),.09,.09,.05,[0,0,1],'schelle','metal');
   k.O();k.platte(r(.13),r(.35),.17,.32,.07,[0,0,1],'gewicht','metal');
   k.O();s([pin[0],pin[1],z+m*.235],q(-TL,-.02,m*.12),.05,.05,'schelle')}
  k.O();s(q(-TL,-.02,-.16),q(-TL,-.02,.16),.07,.07,'schelle');
  // Balken, Kopf als Kreisbogen um den Drehpunkt
  k.O();s(q(-TL-.08,.05),q(L-.16,.05),.13,.14,'mineBody');k.O();const seg=9,A0=-.60,A1=.44,K=(r,a,y)=>q(r*Math.cos(a),r*Math.sin(a),y),ri=a=>L-.14-.12*Math.cos((a+.06)*2.2),ty='metal';
  for(let i=0;i<seg;i++){const a=A0+(A1-A0)*i/seg,b=A0+(A1-A0)*(i+1)/seg,o={same:i>0};for(const m of[-1,1]){const y=m*.115;vier(k,K(ri(a),a,y),K(L,a,y),K(L,b,y),K(ri(b),b,y),[0,0,m],'mineBody',ty,o)}const n=a=>[Math.cos(a)*c+Math.sin(a)*e,-Math.cos(a)*e+Math.sin(a)*c,0];vier(k,K(L,a,-.115),K(L,a,.115),K(L,b,.115),K(L,b,-.115),n(a),'pferd',ty,o)}
  vier(k,K(ri(A1),A1,-.115),K(L,A1,-.115),K(L,A1,.115),K(ri(A1),A1,.115),[Math.sin(t),Math.cos(t),0],'pferd',ty);
  // Seil, Traverse, blanke Pumpstange
  const hub=-L*t,yt=.86+hub;k.O();for(const m of[-1,1])s([xw+.01,py-.02,z+m*.055],[xw+.01,yt,z+m*.055],.022,.022,'schraube');k.O();k.box(xw,yt-.02,z,.1,.05,.18,'schelle','metal');s([xw,.55,z],[xw,yt,z],.035,1,'schraube',{round:1});k.eigen(0)});
 pkt.tiefpumpe={};each((d,D)=>{const n=`tiefpumpe_${D}`;S(n,2,2,2,(k,v)=>pumpe(k,d,v),{base:{},schattenbau:k=>pumpe(k,d,{nick:7}),layers:[...Array(8)].map((_,i)=>[`${n}_nick_${i}`,{nick:i},'kran'])});
  pkt.tiefpumpe[D]={flansch:P(...dreh(2,d,[2,0,1.5])),dachisolator:P(...dreh(2,d,[.42,.48,.40]))}});

 // ================ Tank 2x2 ================ oben offener Kessel mit Schwimmdach. Steht etwas nach vorn versetzt und ist niedrig, damit die Flansche hinten zu sehen sind
 const TK={x:1,z:1.09,R:.665,H:.80,r:.80};
 // Mantel aus Vierecken, w = nach innen schauend. Kranz = flacher Ring
 const mantel=(k,x,y,z,r,h,pal,type='metal',o={})=>{const n=o.n||56;for(let i=0;i<n;i++){const a=i*2*Math.PI/n,b=(i+1)*2*Math.PI/n,m=(a+b)/2,g=o.innen?-1:1,q=(t,e)=>[x+Math.cos(t)*r,y+e,z+Math.sin(t)*r];vier(k,q(a,0),q(b,0),q(b,h),q(a,h),[Math.cos(m)*g,0,Math.sin(m)*g],pal,type,{same:i>0||o.same})}};
 const kranz=(k,x,y,z,r0,r1,pal,type='metal',o={})=>{const n=o.n||56;for(let i=0;i<n;i++){const a=i*2*Math.PI/n,b=(i+1)*2*Math.PI/n,q=(t,r)=>[x+Math.cos(t)*r,y,z+Math.sin(t)*r];vier(k,q(a,r0),q(b,r0),q(b,r1),q(a,r1),[0,1,0],pal,type,{same:i>0||o.same})}};
 const tank=(k,v)=>{const{x,z,R:r,H:h,r:rr}=TK,g=(a,q,y)=>[x+Math.cos(a)*q,y,z+Math.sin(a)*q];
  k.box(1,0,1,1.95,.05,1.95,'concreteD','conc');k.O();k.cyl(x,.05,z,r+.05,r+.05,.05,'concrete','conc',{seg:48});
  // Mantel: drei Schuesse, dazwischen Nietreihen, senkrechte Stoesse versetzt
  const y0=.1,n=3,s=(h-y0)/n;k.O();for(let i=0;i<n;i++){const q=r-.012*i;mantel(k,x,y0+i*s,z,q,s,'kesselblech','metal',{same:0});if(i<n-1)kranz(k,x,y0+(i+1)*s,z,q-.02,q,'kesselrand')}
  for(let i=0;i<n;i++)for(let j=0;j<7;j++){const a=(j+(i%2?.5:0))*2*Math.PI/7+.35,q=r-.012*i-.004;k.beam(g(a,q,y0+i*s+.02),g(a,q,y0+(i+1)*s-.03),.03,.02,'kesselblechD','metal',{same:1})}
  for(let i=0;i<n-1;i++)for(let j=0;j<30;j++){const a=(j+.5)*Math.PI/15,q=r-.012*i+.004,y=y0+(i+1)*s-.035;k.beam(g(a,q-.02,y),g(a,q+.006,y),.03,.05,'nietT','metal',{same:1})}
  // Innenwand, Boden, oberer Rand mit Winkelring
  const ri=r-.05;k.O();k.cyl(x,y0+.0,z,ri,ri,.01,'schlund','flat',{seg:48});mantel(k,x,y0,z,ri,h-y0,'kesselblechD','metal',{innen:1});for(let i=1;i<n;i++)mantel(k,x,y0+i*s-.02,z,ri-.006,.05,'schlund','metal',{innen:1});
  k.O();mantel(k,x,h-.05,z,r+.03,.07,'kesselrand');kranz(k,x,h+.02,z,ri,r+.03,'kesselrand');
  // Ringrohr mit acht Stutzen, einer je Randfeld
  k.O();zug(k,[...Array(65)].map((_,i)=>g(i*Math.PI/32,rr,H)));
  for(let d=0;d<4;d++)for(let i=0;i<2;i++){const c=i+.5,e=d%2?[c,H,d==1?2:0]:[d==0?2:0,H,c],a=d%2?[c,H,z+DZ[d]*Math.sqrt(rr*rr-(c-x)**2)]:[x+DX[d]*Math.sqrt(rr*rr-(c-z)**2),H,c];k.O();zug(k,[a,e]);scheibe(k,plus(a,U(d),.11),U(d),R+.03,.05,'schelle');flansch(k,e,U(d))}
  // Leiter aussen rechts vorn
  k.O();const la=.62,L0=g(la,r+.05,.1),L1=g(la,r+.05,h+.14),t=[-Math.sin(la),0,Math.cos(la)];for(const q of[-1,1])k.beam(plus(L0,t,q*.075),plus(L1,t,q*.075),.028,.028,'schelle','metal',{same:1});for(let i=1;i<7;i++){const y=.1+i*.115;k.beam(plus([L0[0],y,L0[2]],t,-.075),plus([L0[0],y,L0[2]],t,.075),.024,.024,'schelle','metal',{same:1})}
  // Schauglas vorn: Messingfassung, dahinter steht der Stoff
  const zf=z+r+.035,b=.15,u=.21,o=h-.07;k.O();for(const q of[-1,1])k.box(x+q*(b/2+.03),u-.03,zf-.02,.06,o-u+.06,.09,'messing','metal',{b:0});k.box(x,o,zf-.02,b+.12,.05,.1,'messing','metal',{b:0});k.box(x,u-.05,zf-.02,b+.12,.05,.1,'messing','metal',{b:0});k.O();k.box(x,u,zf,b,o-u,.03,'glasleer','stoff',{b:0});
  // Schwimmdach: Deckel mit Randwulst, Speichen, Luke. Die Rollleiter haengt am Rand und wird flacher, je voller der Kessel ist
  if(v.dach==null)return;const y=.17+(h-.17-.0)*v.dach/5,rd=ri-.035;k.O();mantel(k,x,y-.06,z,rd,.06,'deckD');k.cyl(x,y-.02,z,rd-.01,rd-.01,.02,'deckD','metal',{seg:48});kranz(k,x,y+.004,z,rd-.09,rd,'deck');
  k.part();for(let i=0;i<6;i++){const a=(i+.5)*Math.PI/3;k.beam(g(a,.12,y+.004),g(a,rd-.08,y+.004),.045,.012,'deck','metal',{same:1})}k.O();k.cyl(x,y,z,.13,.12,.045,'deck','metal',{seg:20});k.cyl(x,y+.045,z,.055,.05,.03,'messing','metal',{seg:12});
  const p0=g(-.95,ri-.01,h+.04),p1=g(-.95,.2,y+.03),tt=[Math.sin(.95),0,Math.cos(.95)];k.O();for(const q of[-1,1])k.beam(plus(p0,tt,q*.05),plus(p1,tt,q*.05),.026,.026,'mineBody','metal',{same:1});for(let i=1;i<7;i++){const m=plus(mal(p0,1-i/7),mal(p1,i/7));k.beam(plus(m,tt,-.05),plus(m,tt,.05),.022,.022,'mineBody','metal',{same:1})}};
 pkt.tank={flansche:Object.fromEntries(DIRS.map((D,d)=>[D,[0,1].map(i=>P(...(d%2?[i+.5,0,d==1?2:0]:[d==0?2:0,0,i+.5])))]))};
 S('tank',2,2,2,(k,v)=>tank(k,v),{base:{},layers:[0,1,2,3,4,5].map(i=>[`tank_dach_${i}`,{dach:i}]).concat(Object.keys(STOFFE).flatMap(w=>[1,2,3,4,5].map(i=>[`tank_glas_${w}_${i}`,{dach:5},fuellung(w,i/5)])))});

 // ================ Oelkraftwerk 3x3 ================ Oel kommt hinten in der Mitte an, wird im Vorwaermer warm und laeuft im gedaemmten Rohr zum Brenner.
 // Der dicke Kessel zeigt in jeder Richtung mit der Brennerfront zum Betrachter, innen ist daher je Richtung anders gestellt. Anschluesse sind echt gedreht
 const KW=[{bx:1.35,z0:.74,z1:2.24,vx:.43,vz:1.5,tx:2.24,t0:1.0,t1:1.98},{bx:2.14,z0:.62,z1:1.98,vx:1.26,vz:.56,tx:.66,t0:1.2,t1:2.08,f:.82},{bx:1.65,z0:.74,z1:2.24,vx:2.57,vz:1.5,tx:.76,t0:1.0,t1:1.98},{bx:2.18,z0:.55,z1:1.88,vx:1.12,vz:2.36,tx:.68,t0:.80,t1:1.62}];
 const KR={r:.56,y:.70,s:.25,h:2.42}; // Kessel: Halbmesser, Hoehe der Achse. Schornstein: Halbmesser, Hoehe der Muendung
 const kraftwerk=(k,d,v)=>{const a=KW[d],{r,y}=KR,t=teile(k),bx=a.bx;k.box(1.5,0,1.5,2.96,.06,2.96,'concreteD','conc');
  // ---- Kessel: Sattel, Mantel mit Spannbaendern, Nietreihen
  k.O();for(const z of[a.z0+.18,(a.z0+a.z1)/2,a.z1-.2])k.box(bx,.06,z,r*1.7,.34,.14,'concrete','conc');k.O();zug(k,[[bx,y,a.z0],[bx,y,a.z1]],r,'boiler','rohr',{seg:40});scheibe(k,[bx,y,a.z0+.02],[0,0,1],r,.03,'boilerD','metal',{seg:40});
  const L=a.z1-a.z0;for(const f of[.06,.36,.66,.94]){zug(k,[[bx,y,a.z0+L*f-.035],[bx,y,a.z0+L*f+.035]],r+.018,'boilerB','rohr',{seg:40});for(let j=0;j<18;j++){const w=j*Math.PI/9+.17,q=[bx+Math.cos(w)*(r+.015),y+Math.sin(w)*(r+.015),a.z0+L*f];if(Math.sin(w)>-.2)k.beam(plus(q,[0,0,-.016]),plus(q,[0,0,.016]),.032,.032,'niete','metal',{same:1})}}
  // ---- Brennerfront: Platte mit Nietkranz, Ring, Luke mit zwei Staeben
  const zf=a.z1;k.O();scheibe(k,[bx,y,zf+.02],[0,0,1],r+.03,.06,'front','metal',{seg:40});scheibe(k,[bx,y,zf+.055],[0,0,1],r-.09,.02,'frontH','metal',{seg:40});for(let j=0;j<18;j++){const w=j*Math.PI/9,q=[bx+Math.cos(w)*(r-.035),y+Math.sin(w)*(r-.035),zf+.05];k.beam(q,plus(q,[0,0,.02]),.04,.05,'nietT','metal',{same:1})}
  k.O();scheibe(k,[bx,y+.06,zf+.08],[0,0,1],.31,.08,'boilerD','metal',{seg:30});scheibe(k,[bx,y+.06,zf+.12],[0,0,1],.255,.02,'schelle','metal',{seg:30});scheibe(k,[bx,y+.06,zf+.128],[0,0,1],.20,.02,'luke','stoff',{seg:30});for(const q of[-.075,.075])k.beam([bx+q,y-.13,zf+.148],[bx+q,y+.25,zf+.148],.03,.02,'boilerD','metal');
  k.O();k.box(bx+.31,y-.02,zf+.09,.1,.18,.07,'schelle','metal'); // Scharnier der Luke
  // Schauloecher oben, Handrad am Brenner
  // ---- Oelleitung: vom Vorwaermer gedaemmt zum Brenner
  const zl=d==3?a.z1+.36:d==1?a.z1+.32:a.z1+.42,vk=[a.vx,H+.05,a.vz],weg=d==3?[[a.vx+.1,H+.03,zl],[bx,H+.03,zl],[bx,.33,zl-.12],[bx,.33,zf+.05]]:d==1?[[a.vx+.06,H+.03,a.vz+.1],[a.vx+.06,H+.03,zl],[bx,H+.03,zl],[bx,.33,zl-.12],[bx,.33,zf+.05]]:[[a.vx,H+.03,a.vz+.1],[a.vx,H+.03,zl],[bx,H+.03,zl],[bx,.33,zl-.12],[bx,.33,zf+.05]];
  k.O();zug(k,rund(weg,.14),R+.012,'daemm','metal');{const w=rund(weg,.14);let l=0;for(let i=1;i<w.length;i++){const e=plus(w[i],w[i-1],-1),n=len(e);for(let q=.16-(l%.28);q<n;q+=.28)if(q>0&&n>.1)scheibe(k,plus(w[i-1],e,q/n),einh(e),R+.02,.035,'daemmD','metal',{same:1});l+=n}}
  k.O();scheibe(k,[bx,.33,zf+.12],[0,0,1],.13,.05,'messing');
  // ---- Schornstein: kurz, dick, genietetes Blech, hinten auf dem Kessel
  const zs=a.z0+.36,ys=y+r-.12,hs=KR.h-ys;k.O();k.cyl(bx,ys,zs,KR.s+.14,KR.s+.05,.2,'boilerB','metal',{seg:32});k.cyl(bx,ys+.18,zs,KR.s,KR.s-.02,hs-.32,'schlot','metal',{seg:32});for(const f of[.36,.68])k.cyl(bx,ys+hs*f,zs,KR.s+.015,KR.s+.015,.05,'schelle','metal',{seg:32});
  k.O();k.cyl(bx,KR.h-.15,zs,KR.s+.035,KR.s+.035,.15,'chimBand','flat',{seg:32});k.cyl(bx,KR.h+.001,zs,KR.s-.04,KR.s-.04,.004,'dark','flat',{seg:28});
  // Dampfdom mit Sicherheitsventil, Dampfleitung zur Turbine
  const zd=a.z0+L*(a.f||.66)+.02,s=Math.sign(a.tx-bx);k.O();k.cyl(bx,y+r-.06,zd,.17,.17,.16,'boilerB','metal',{seg:24});k.ball(bx,y+r+.10,zd,.17,'boilerB','metal',{s:[1,.5,1]});k.O();k.cyl(bx,y+r+.16,zd,.045,.035,.12,'messing','metal',{seg:12});
  k.O();zug(k,rund([[bx+s*.1,y+r+.06,zd],[a.tx,y+r+.06,zd],[a.tx,.5,zd]],.2),.075,'copper','metal');
  // ---- Turbine und Generator, laengs zum Kessel. Kupferring am vorderen Ende
  k.O();const tz=(a.t0+a.t1)/2;k.box(a.tx,.06,tz,.5,.14,a.t1-a.t0-.02,'concrete','conc');k.O();zug(k,[[a.tx,.4,a.t0],[a.tx,.4,a.t1]],.26,'turbineRoof','metal');for(const z of[a.t0,a.t1])scheibe(k,[a.tx,.4,z],[0,0,1],.262,.03,'turbine','metal',{seg:28});for(let i=1;i<4;i++){const z=a.t0+(a.t1-a.t0)*i/4;zug(k,[[a.tx,.4,z-.022],[a.tx,.4,z+.022]],.275,'turbineRoof','metal')}
  const g0=d==3?a.t0-.06:a.t1+.06,gs=d==3?-1:1;k.O();scheibe(k,[a.tx,.38,g0+gs*.02],[0,0,1],.2,.16,'steel','metal',{seg:24});scheibe(k,[a.tx,.38,g0+gs*.03],[0,0,1],.215,.06,'copper','metal',{seg:24});
  // ---- Strom: derselbe Isolator an derselben Stelle wie das mittlere Feld am Kohlekraftwerk
  const iso=[[2.72,1.5],[1.5,2.72],[.28,1.5],[1.5,.28]][d];{k.O();if(d%2==0){const x=iso[0],z=g0+.05;k.box(x,.06,(z+1.72)/2,.12,.13,z-1.6,'trafo','flat');k.beam([x,.24,1.62],[x,.24,z+.06],.07,.07,'copper','metal');k.beam([a.tx,.3,z],[x,.24,z],.07,.07,'copper','metal')}
   else if(d==1){const z=iso[1];k.box((1.3+a.tx)/2,.06,z,1.4-a.tx,.13,.12,'trafo','flat');k.beam([1.38,.24,z],[a.tx-.04,.24,z],.07,.07,'copper','metal');k.beam([a.tx,.3,g0],[a.tx,.24,z],.08,.07,'copper','metal')}
   else{const z=.55;k.box((1.6+a.tx)/2,.06,z,1.6-a.tx+.3,.16,.1,'trafo','flat');k.beam([1.64,.27,z],[a.tx-.1,.27,z],.07,.07,'copper','metal');k.beam([a.tx,.3,g0],[a.tx,.27,z],.09,.07,'copper','metal')}}
  t.isolator(iso[0],iso[1]);
  // ---- Vorwaermer: stehender, gedaemmter Topf mit Blechdeckel und Schauglas. Davor der Flansch
  const vh=.86,vr=.21;k.O();k.cyl(a.vx,.06,a.vz,vr+.03,vr+.03,.07,'steelD','metal',{seg:26});k.cyl(a.vx,.12,a.vz,vr,vr,vh-.12,'daemm','metal',{seg:26});for(const h of[.34,.62])k.cyl(a.vx,h,a.vz,vr+.012,vr+.012,.035,'daemmD','metal',{seg:26});k.O();k.cyl(a.vx,vh,a.vz,vr+.03,vr+.02,.05,'schelle','metal',{seg:26});k.cyl(a.vx,vh+.05,a.vz,.06,.05,.05,'messing','metal',{seg:12});
  const zg=a.vz+vr+.03,b=.13;k.O();for(const q of[-1,1])k.box(a.vx+q*(b/2+.025),.2,zg-.03,.05,.56,.08,'messing','metal',{b:0});k.box(a.vx,.76,zg-.03,b+.1,.045,.08,'messing','metal',{b:0});k.box(a.vx,.17,zg-.03,b+.1,.045,.08,'messing','metal',{b:0});k.O();k.box(a.vx,.21,zg-.01,b,.55,.03,'glasleer','stoff',{b:0});
  const e=dreh(3,d,[0,H,1.5]),u=U((d+2)%4),i1=d==1?[1.5,H,a.vz-.04]:d==3?[1.5,H,a.vz+.04]:null;k.O();const st=i1?rund([e,i1,[a.vx,H,i1[2]]],.12):[e,[a.vx,H,1.5]];zug(k,st,R,'rohoel');flansch(k,e,u,{pal:'rohoel'});
  // helle Daemmung vom Vorwaermer bis kurz vor den Flansch: hier darf auch Schweroel hinein
  {const p0=plus(e,u,-.15),p1=d%2?plus(e,u,-.3):[a.vx-DX[d]*(vr-.02),H,1.5];k.O();if(d%2==0)zug(k,[p0,p1],R+.022,'daemm','metal');else zug(k,[p0,p1],R+.022,'daemm','metal')}
  rad(k,a.vx,vh+.08,a.vz,.075,.06)};
 // Feuer hinter der Luke: drei Flackerbilder, Bild fuer Bild gemalt, leuchtet selbst
 const feuer=g=>(q,{b,I,N})=>{const m=PAL.indexOf('luke'),L=[];let x0=1e9,x1=-1,y0=1e9,y1=-1;for(let i=0;i<N*N;i++)if(b[i*4+3]&&Math.round(I[i*4])==m){const x=i%N,y=i/N|0;x0=Math.min(x0,x);x1=Math.max(x1,x);y0=Math.min(y0,y);y1=Math.max(y1,y);L.push(i)}
  const F=['#4a2119','#8a3b22','#c0612c','#de8a3e','#eab564'].map(h=>[1,3,5].map(i=>parseInt(h.slice(i,i+2),16)));for(const i of L){const x=i%N-x0,y=y1-(i/N|0),u=(x+.5)/(x1-x0+1)*2-1,w=(y+.5)/(y1-y0+1);const zunge=.62+.30*Math.sin(x*1.15+g*2.1)+.12*Math.sin(x*2.3-g*1.7),h=(zunge*(1.15-.5*u*u)-w)*3.2+1.5+(hsh(x+g*7,y)-.5)*.5,c=F[Math.max(0,Math.min(4,Math.round(h)))];for(let j=0;j<3;j++)q[i*4+j]=c[j];q[i*4+3]=255}};
 pkt.oelkraftwerk={};each((d,D)=>{const n=`oelkraftwerk_${D}`,a=KW[d];S(n,3,3,3,(k,v)=>kraftwerk(k,d,v),{ext:4.4,layers:[1,2,3].map(g=>[`${n}_glut_${g}`,{},feuer(g)]).concat([1,2,3,4].map(i=>[`${n}_stand_${i}`,{},fuellung('roh',i/4)]))});
  const iso=[[2.72,1.5],[1.5,2.72],[.28,1.5],[1.5,.28]][d];pkt.oelkraftwerk[D]={flansch:P(...dreh(3,d,[0,0,1.5])),isolator:P(iso[0],.75,iso[1]),rauch:P(a.bx,KR.h,a.z0+.36)}});

 // ================ Getragene Bauteile ================
 S('last_rohr',1,1,.6,k=>{for(const[y,z,w]of[[.07,.56,0],[.07,.40,0],[.20,.48,.0]]){k.O();zug(k,[[.27,y,z],[.73,y,z]],.07);for(const s of[-1,1])scheibe(k,[.5+s*.22,y,z],[1,0,0],.092,.05,'schelle')}},{noShadow:1});
 S('last_tiefpumpe',1,1,.8,k=>{k.box(.5,0,.52,.48,.05,.3,'concrete','conc');const s=(a,b,w,p)=>k.beam(a,b,w,w,p,'metal');k.O();for(const m of[-1,1]){s([.5+m*.1,.05,.6],[.5,.34,.52],.05,'mineBody');s([.5+m*.1,.05,.44],[.5,.34,.52],.05,'mineBody')}k.O();k.box(.33,.05,.52,.1,.13,.12,'gewicht','metal');k.O();s([.30,.33,.52],[.66,.41,.52],.06,'mineBody');k.O();k.box(.69,.31,.52,.08,.16,.09,'pferd','metal');k.O();s([.72,.05,.52],[.72,.3,.52],.03,'schraube');k.box(.71,.05,.52,.1,.07,.1,'rohoel','metal')},{noShadow:1});
 S('last_tank',1,1,.7,k=>{k.cyl(.5,0,.5,.22,.22,.24,'kesselblech','metal',{seg:28});k.cyl(.5,.11,.5,.225,.225,.025,'kesselblechD','metal',{seg:28});k.O();k.cyl(.5,.24,.5,.235,.235,.03,'kesselrand','metal',{seg:28});k.cyl(.5,.271,.5,.19,.19,.003,'schlund','flat',{seg:26});k.cyl(.5,.274,.53,.15,.15,.003,'deck','flat',{seg:24});k.O();zug(k,[...Array(33)].map((_,i)=>[.5+Math.cos(i*Math.PI/16)*.25,.04,.5+Math.sin(i*Math.PI/16)*.25]),.04);k.O();k.box(.5,.07,.725,.07,.17,.02,'messing','metal',{b:0});k.box(.5,.085,.738,.035,.13,.01,'stoffRoh','stoff',{b:0})},{noShadow:1});
 S('last_oelkraftwerk',1,1,.9,k=>{k.box(.5,0,.52,.5,.04,.34,'concreteD','conc');k.O();zug(k,[[.46,.19,.36],[.46,.19,.64]],.16,'boiler','rohr');scheibe(k,[.46,.19,.645],[0,0,1],.17,.03,'front');k.O();scheibe(k,[.46,.2,.665],[0,0,1],.08,.02,'luke');k.quad([.41,.17,.685],[.51,.17,.685],[.51,.23,.685],[.41,.23,.685],'fire2','fire');k.O();k.cyl(.46,.32,.42,.075,.07,.22,'schlot','metal',{seg:16});k.O();k.cyl(.46,.52,.42,.09,.09,.05,'chimBand','flat',{seg:18});k.cyl(.46,.571,.42,.06,.06,.003,'dark','flat',{seg:14});k.O();k.cyl(.69,.04,.55,.065,.065,.2,'daemm','metal',{seg:14});k.cyl(.69,.24,.55,.07,.07,.02,'schelle','metal',{seg:14})},{noShadow:1});
 // ================ Symbole ================
 S('symbol_rohr',1,1,.6,k=>{k.O();zug(k,rund([[.06,H,.66],[.62,H,.66],[.62,H,.02]],.24),.14,'rohrhell');k.O();scheibe(k,[.075,H,.66],[1,0,0],.2,.055,'schelle');scheibe(k,[.62,H,.03],[0,0,1],.2,.055,'schelle');k.O();scheibe(k,[.30,H,.66],[1,0,0],.155,.05,'schelle');rad(k,.30,H+.1,.66,.13,.17)},{T:34,noShadow:1});
 S('symbol_tiefpumpe',2,2,2,k=>pumpe(k,0,{nick:5,symbol:1}),{T:18,noShadow:1});
 const kleinTank=k=>{k.O();mantel(k,.5,0,.5,.22,.26,'kesselblech');mantel(k,.5,.12,.5,.225,.02,'kesselblechD');k.O();for(let i=0;i<20;i++){const a=(i+.5)*Math.PI/10;k.box(.5+Math.cos(a)*.222,.155,.5+Math.sin(a)*.222,.016,.02,.016,'nietT','metal',{b:0,same:i>0})}k.O();mantel(k,.5,.26,.5,.232,.03,'kesselrand');mantel(k,.5,.16,.5,.2,.13,'kesselblechD','metal',{innen:1});kranz(k,.5,.29,.5,.2,.232,'kesselrand');
  k.O();k.cyl(.5,.16,.5,.185,.185,.03,'deck','metal',{seg:32});k.cyl(.5,.19,.5,.04,.035,.015,'messing','metal',{seg:12});k.O();zug(k,[...Array(33)].map((_,i)=>[.5+Math.cos(i*Math.PI/16)*.252,.045,.5+Math.sin(i*Math.PI/16)*.252]),.036);for(const q of[-1,1]){k.O();zug(k,[[.5+q*.25,.045,.5],[.5+q*.31,.045,.5]],.036);scheibe(k,[.5+q*.315,.045,.5],[1,0,0],.062,.025,'schelle')}
  k.O();k.box(.5,.065,.725,.075,.19,.02,'messing','metal',{b:0});k.box(.5,.08,.738,.04,.155,.01,'glasleer','stoff',{b:0});k.box(.5,.08,.745,.04,.085,.01,'stoffRoh','stoff',{b:0})};
 S('symbol_tank',1,1,.7,kleinTank,{T:56,noShadow:1});
 S('symbol_oelkraftwerk',3,3,3,k=>kraftwerk(k,0,{}),{T:12.5,noShadow:1,ext:4.4,nach:(b,c)=>{const q=new Uint8Array(b.length);feuer(2)(q,{b,...c});for(let i=0;i<b.length;i+=4)if(q[i+3])for(let j=0;j<4;j++)b[i+j]=q[i+j]}});
 // Stoffe: jede Form anders. Rohoel = offenes Stahlfass, Schweroel = helle Daemmhaube um zaehes Schwarz, Diesel = Glasflasche, Gas = schlanke Druckflasche
 const fass=(k,x,z,r,h,pal,band)=>{k.O();k.cyl(x,0,z,r,r,h,pal,'rohr',{seg:28});for(const f of[.0,.33,.66])k.cyl(x,h*f,z,r+.018,r+.018,.035,band,'metal',{seg:28})};
 S('symbol_rohoel',1,1,.8,k=>{fass(k,.5,.5,.26,.46,'schelle','blind');k.O();k.cyl(.5,.46,.5,.28,.28,.035,'kesselrand','metal',{seg:28});k.cyl(.5,.496,.5,.225,.225,.003,'stoffRoh','stoff',{seg:26});k.quad([.38,.503,.44],[.52,.503,.38],[.54,.503,.41],[.40,.503,.47],'rohoel','stoff');k.O();for(const[x,l]of[[.44,.26],[.52,.16],[.58,.32]])k.box(x,.47-l,.5+Math.sqrt(.078-(x-.5)**2)+.005,.055,l+.03,.02,'stoffRoh','stoff',{b:0,same:x>.45})},{noShadow:1});
 S('symbol_schweroel',1,1,.8,k=>{k.O();k.cyl(.5,0,.5,.31,.31,.05,'steelD','metal',{seg:30});k.cyl(.5,.05,.5,.325,.325,.20,'daemm','metal',{seg:30});k.cyl(.5,.135,.5,.332,.332,.025,'daemmD','metal',{seg:30});k.O();k.cyl(.5,.25,.5,.30,.30,.04,'steelD','metal',{seg:30});k.O();k.ball(.5,.28,.5,.27,'stoffSchwer','rohr',{s:[1,.62,1]});for(const[x,l]of[[.36,.15],[.44,.08],[.62,.11]])k.box(x,.27-l,.5+Math.sqrt(.111-(x-.5)**2),.07,l+.04,.02,'stoffSchwer','stoff',{b:0,same:1})},{noShadow:1});
 S('symbol_diesel',1,1,.9,k=>{k.O();k.cyl(.5,0,.5,.22,.22,.40,'stoffDiesel','stoff',{seg:28});k.cyl(.5,.40,.5,.22,.20,.04,'glasleer','stoff',{seg:28});k.cyl(.5,.44,.5,.20,.08,.10,'glasleer','stoff',{seg:28});k.cyl(.5,.54,.5,.075,.075,.08,'glasleer','stoff',{seg:16});k.O();k.cyl(.5,.60,.5,.095,.095,.07,'steelD','metal',{seg:16});k.box(.37,.05,.68,.035,.33,.02,'dieselH','stoff',{b:0,same:1})},{noShadow:1});
 S('symbol_gas',1,1,1,k=>{k.O();k.cyl(.5,0,.5,.15,.15,.52,'stoffGas','rohr',{seg:26});k.ball(.5,.52,.5,.15,'stoffGas','rohr',{s:[1,.8,1]});k.cyl(.5,.0,.5,.165,.165,.05,'steelD','metal',{seg:26});k.O();k.cyl(.5,.30,.5,.156,.156,.07,'gasBand','metal',{seg:26});k.O();k.cyl(.5,.62,.5,.05,.05,.09,'messing','metal',{seg:12});k.box(.5,.70,.5,.17,.04,.05,'messing','metal',{b:0})},{noShadow:1});
}
