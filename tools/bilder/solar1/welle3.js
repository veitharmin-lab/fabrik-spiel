// Welle 3: Lithium, Batteriezelle, Elektro-Ofen, Zellenwerk (3x3), Batteriewerk (4x4), Batterie (3x3)
import {teile,DIRS,P} from './teile.js';import {werk,RUTSCHE} from './hallen.js';import {mine} from './welle1.js';
import {sockel3,isolatoren3,anschluss3} from './welle2.js';
const HP=Math.PI/2;
// Lithium: helle, scharf gebrochene Kristallbloecke
export const kristall=(k,x,z,s,w,pal='lithium',y=0)=>{k.O();k.at(x,y,z,w,()=>{k.stumpf(0,0,0,s*1.8,s*1.4,s*1.25,s*1.0,s*1.0,pal,'erz',s*.18,-s*.1);k.stumpf(s*.95,0,s*.25,s*1.0,s*.9,s*.5,s*.5,s*.62,pal,'erz',s*.1,0);k.stumpf(-s*.95,0,s*.2,s*.6,s*.7,s*.35,s*.35,s*.4,'gestein','erz',0,0)})};
// Eine Zelle: dunkler Zylinder, heller Kopf
export const zelle=(k,x,y,z,r,h,kopf='chimBand')=>{k.O();k.cyl(x,y,z,r,r,h,'zelle','metal',{seg:20});k.cyl(x,y+h,z,r*.92,r*.9,h*.1,kopf,'flat',{seg:20});k.cyl(x,y+h*1.1,z,r*.38,r*.38,h*.05,'steel','metal',{seg:12})};
// Batterie: zwoelf stehende Zellen in einem Stahlkasten, Kupferschienen ueber den Koepfen, vorn der Standanzeiger:
// eine helle Stahlplatte schiebt sich zwischen zwei Fuehrungen hoch. teil 1..5 = Bauzustand, stand 0..6
export const akku=(k,{teil=5,stand=0,eigen=0}={})=>{const X=[-.63,-.21,.21,.63],Z=[-.4,0,.4],H=1.0;
 k.O();k.box(0,0,0,1.78,.1,1.3,'steelD','metal');for(const s of[-1,1])k.box(0,.1,s*.6,1.74,.07,.08,'steel','metal');
 if(teil<2)return;
 const n=teil==2?1:3;for(let j=0;j<n;j++)for(const x of X)zelle(k,x,.1,Z[j],.185,H-.12,'concrete');
 if(teil<4)return;
 // Kasten mit Rand, die Koepfe schauen oben heraus
 k.O();for(const s of[-1,1]){k.box(s*.86,.1,0,.08,H-.1,1.3,'zelle','metal');k.box(0,.1,s*.62,1.8,H-.1,.06,'zelle','metal')}k.box(0,H-.16,0,1.7,.08,1.24,'dark','flat',{b:0});
 for(const s of[-1,1]){k.box(s*.88,H,0,.07,.05,1.34,'steel','metal');k.box(0,H,s*.64,1.83,.05,.07,'steel','metal')}for(const x of[-.88,-.56,.56,.88])k.box(x,.06,.66,.06,H-.04,.04,'steel','metal');for(const s of[-1,1])for(let i=0;i<3;i++)k.box(s*.72,.24+i*.2,.655,.22,.05,.02,'steelD','metal',{b:0});
 k.O();for(const x of[-.42,.42])k.box(x,H+.07,-.02,.09,.045,.92,'copper','metal');k.box(0,H+.085,-.4,1.3,.045,.08,'copper','metal');
 if(teil<5)return;
 // Standanzeiger
 k.O();const w=.6,h0=.16,h1=1.34;k.box(0,.08,.71,w+.24,h1-.02,.05,'dark','flat',{b:0});for(const s of[-1,1])k.box(s*(w/2+.07),.06,.75,.1,h1+.02,.12,'steelD','metal');k.box(0,h1+.08,.75,w+.3,.1,.14,'steel','metal');k.box(0,h0,.738,.09,h1-h0+.08,.02,'steel','metal',{b:0});for(const s of[-1,1])k.box(s*.2,h0,.738,.045,h1-h0+.08,.02,'steelD','metal',{b:0});k.box(0,.06,.75,w+.3,.1,.12,'steel','metal');
 // Rasten neben dem Schlitz
 for(let i=1;i<6;i++)for(const s of[-1,1])k.box(s*(w/2+.075),h0+(h1-h0)*i/6-.015,.815,.07,.035,.02,'steel','flat',{b:0});
 if(stand){if(eigen)k.eigen(1);const y=h0+(h1-h0)*stand/6;k.O();k.box(0,h0,.755,w-.04,y-h0-.09,.03,'chimBand','metal',{b:0});k.box(0,y-.11,.775,w-.02,.11,.07,'white','metal',{b:0});for(let i=0;i<stand;i++)if(i)k.box(0,h0+(h1-h0)*i/6-.02,.775,w-.04,.03,.02,'steelD','flat',{b:0});if(eigen)k.eigen(0)}};
export function welle3(S,pkt){
 const each=f=>{for(let d=0;d<4;d++)f(d,DIRS[d])};
 // ---- Lithiumfeld: flache, gerissene Salzkruste, dazwischen einzelne Kristalle
 for(let i=0;i<8;i++)S(`lithiumfeld_${i}`,1,1,.4,k=>{k.seed(401+i*43);
   // Je Feld ein grosser und ein bis zwei kleine Flecken Kruste, jeder in kantige Schollen gerissen (Voronoi), dazu ein paar helle Kristalle
   const fleck=(cx,cz,R,n)=>{const m=8,dreh=k.rr(0,1),rand=[...Array(m)].map((_,j)=>{const a=dreh+j*2*Math.PI/m+k.rr(-.25,.25),r=R*k.rr(.68,1.15);return[cx+Math.cos(a)*r,cz+Math.sin(a)*r*.86]}),P=[];for(let j=0;j<n;j++){const a=dreh+j*2.4,r=j?R*k.rr(.45,.8):R*.1;P.push([cx+Math.cos(a)*r,cz+Math.sin(a)*r*.86])}
    k.O();k.scholle(rand,.015,.98,'gestein','erz');
    P.forEach((p,j)=>{let q=rand;for(const o of P){if(o==p)continue;const d=[o[0]-p[0],o[1]-p[1]],l=Math.hypot(...d),u=[d[0]/l,d[1]/l],g=v=>(v[0]-p[0])*u[0]+(v[1]-p[1])*u[1]-(l/2-.012),n=[];for(let e=0;e<q.length;e++){const a=q[e],b=q[(e+1)%q.length],A=g(a),B=g(b);if(A<=0)n.push(a);if(A*B<0){const t=A/(A-B);n.push([a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t])}}q=n;if(q.length<3)return}
     let F=0;for(let e=0;e<q.length;e++){const a=q[e],b=q[(e+1)%q.length];F+=a[0]*b[1]-a[1]*b[0]}if(Math.abs(F)<.008)return;k.scholle(q,k.rr(.03,.06),.88,(j+i)%3==1?'salzD':'salz','erz')})};
   const s=i%2?1:-1,x=.5+s*k.rr(.1,.18),z=k.rr(.36,.64);fleck(x,z,k.rr(.31,.37),5+i%2);fleck(.5-s*k.rr(.22,.3),z<.5?k.rr(.62,.78):k.rr(.22,.36),k.rr(.14,.19),2);if(i%3)fleck(.5-s*k.rr(.24,.32),z<.5?k.rr(.2,.32):k.rr(.7,.8),k.rr(.08,.11),1);
   kristall(k,x+k.rr(-.12,.12),z+k.rr(-.1,.1),k.rr(.065,.085),k.rr(-.6,.6),'lithium',.03);kristall(k,.5+s*k.rr(-.1,.3),k.rr(.15,.88),.045,k.rr(-.6,.6))},{});
 for(let i=0;i<4;i++){S(`lithium_${i}`,1,1,.4,k=>kristall(k,.49,.5,.122+.009*i,[.3,-.35,.55,-.15][i]),{});}
 for(let i=0;i<2;i++)S(`zelle_${i}`,1,1,.4,k=>{for(const s of[-1,1])zelle(k,.5+s*.1,0,.5+s*(i?-.045:.045),.092,.2)},{});
 each((d,D)=>S(`mine_lithium_${D}`,2,2,2.4,(k,v,f)=>mine(k,d,f,'lithium'),{geoFrames:6,noShadow:1}));
 // ---- Elektro-Ofen: runder Kessel, drei dicke Elektroden von oben, Kupferschienen vom Trafo. Hinten nur ein breiter Trog
 const eofen=(k,d,v)=>{const w=werk(k,d),{t,X,quer}=w;w.platte();for(let i=0;i<3;i++){const p=w.G(i+.5,0,.5);t.jaws(d,p[0],p[2])}
  const kessel=(x,z,r,h,he,tx,tz)=>{k.O();k.cyl(x,.06,z,r+.1,r+.08,.14,'concrete','conc',{seg:32});k.cyl(x,.2,z,r*.93,r,h,'kessel','metal',{seg:36});for(const y of[.16,.62])k.cyl(x,.2+h*y,z,r+.025,r+.025,.07,'steelD','metal',{seg:36});for(let i=0;i<9;i++){const a=(i+.5)*Math.PI/9;k.beam([x+Math.cos(a)*(r+.0),.22,z+Math.sin(a)*(r+.0)],[x+Math.cos(a)*(r+.03),.2+h,z+Math.sin(a)*(r+.03)],.05,.05,'steelD','metal')}
   k.O();const y=.2+h;k.cyl(x,y,z,r+.05,r+.05,.09,'steel','metal',{seg:36});k.cyl(x,y+.09,z,r-.02,r*.62,.17,'roofBoiler','metal',{seg:36});k.cyl(x,y+.26,z,r*.6,r*.6,.03,'steelD','metal',{seg:30});
   // Elektroden im Dreieck, dicke Graphitstaebe, oben Klemme aus Kupfer
   const E=[[-.27,.1],[.27,.1],[0,-.2]].map(([a,b])=>[x+a*r/.62,z+b*r/.62]);const yo=y+.26+he;
   for(const i of[2,0,1]){const[a,b]=E[i];k.O();k.cyl(a,y+.2,b,.15,.15,.09,'steel','metal',{seg:18});if(v.glut){k.eigen(1);k.cyl(a,y+.27,b,.14,.125,.05,(i+v.glut)%3?'fire2':'fire3','fire',{seg:18});k.eigen(0)}
    k.O();k.cyl(a,y+.24,b,.1,.1,he+.08,'mastix','flat',{seg:18});k.cyl(a,yo-.1,b,.145,.145,.13,'copper','metal',{seg:18});k.cyl(a,yo+.03,b,.1,.1,.09,'mastix','flat',{seg:18})}
   // Trafo mit Kuehlrippen, drei Schienen zu den Klemmen
   const s=Math.sign(tx-x);k.O();const th=.86;k.box(tx,.06,tz,.42,th,1.0,'trafo','metal');for(let i=0;i<4;i++)k.box(tx,.14,tz-.36+i*.24,.5,th-.2,.07,'trafo','metal');k.box(tx,.06+th,tz,.46,.05,1.04,'steelD','metal');for(let j=0;j<3;j++)k.box(tx-s*.02,.22,tz+.52-.0,.06,.0,.0,'steelD','flat');
   const T=[[tx,tz-.3],[tx,tz+.0],[tx,tz+.3]];[2,s>0?1:0,s>0?0:1].forEach((e,j)=>{const[a,b]=E[e],[c,q]=T[j];k.O();k.box(c,.1+th,q,.13,.16,.13,'insul','flat');k.beam([c,.24+th,q],[c,yo-.04,q],.1,.08,'copper','metal');k.beam([c,yo-.04,q],[a+s*.1,yo-.04,b],.11,.08,'copper','metal')});
   // Abstichloch an der sichtbaren Seite
   const f=z+r;k.O();k.box(x,.16,f-.02,.52,.34,.14,'steel','metal');k.box(x,.2,f+.06,.36,.24,.02,'dark','flat',{b:0});if(v.glut){k.eigen(1);const g=v.glut-1;k.box(x,.2,f+.075,.34,.08,.02,'fire2','fire',{b:0});const H=[[.12,.2,.14,.22],[.2,.13,.21,.12],[.11,.22,.18,.16]][g];for(let i=0;i<4;i++){k.box(x+(i-1.5)*.085,.2,f+.085,.086,H[i],.02,'fire2','fire',{b:0});k.box(x+(i-1.5)*.085,.2,f+.1,.086,H[i]*.6,.02,'fire3','fire',{b:0})}k.eigen(0)}
   return[tx,.11+th,tz]};
  const rinne=(a,b)=>{t.rutsche(a,b,.26,'steel');if(v.glut){k.eigen(1);const w=(j,s)=>a[j]+(b[j]-a[j])*s;for(let i=0;i<4;i++)k.beam([w(0,i/4),w(1,i/4)+.045,w(2,i/4)],[w(0,(i+1)/4),w(1,(i+1)/4)+.045,w(2,(i+1)/4)],.13,.03,(i+v.glut)%3?'fire3':'fire2','fire',{b:0});k.eigen(0)}};
  let M;
  if(quer){t.trog(X(.7),1.5,.74,2.84,.46,'steel','eisen',v.erz);M=kessel(X(1.9),1.16,.6,.62,.62,X(2.72),.92);t.lift([X(.8),.5,1.3],[X(1.5),1.16,1.2],.36);rinne([X(2.24),.5,1.66],[X(2.4),.45,2.4])}
  else if(d==1){t.trog(1.5,.62,2.84,.7,.42,'steel','eisen',v.erz);M=kessel(1.82,1.98,.56,.44,.44,2.68,1.98);t.lift([1.5,.46,.72],[1.7,.92,1.62],.34);rinne([1.4,.46,2.06],[.5,.45,2.06])}
  else{M=kessel(1.82,1.02,.58,.52,.56,2.68,.92);rinne([1.4,.5,.94],[.5,.45,.94]);t.trog(1.5,2.34,2.84,.68,.38,'steel','eisen',v.erz);t.lift([1.2,.42,2.14],[1.42,.92,1.42],.34)}
  w.rutsche();return M};
 // ---- Zellenwerk: sauberes flaches Gebaeude aus hellen Platten, unter dem offenen Oberlicht laeuft die Wickelrolle
 const SAUBER={wand:'wall2',wt:'flat',dach:'roof2'};
 const zellen=(k,d,v)=>{const w=werk(k,d),{t,X,quer}=w;w.platte();const a=(v.lauf||0)*Math.PI/12;
  const rolle=(x,y,z,L,r,w,n,pal)=>{k.O();k.cyl(x,y,z,r,r,L,pal,'metal',{seg:30,rz:HP});for(let i=0;i<n;i++){const b=w+i*2*Math.PI/n;k.beam([x-L/2+.02,y+Math.sin(b)*(r-.02),z+Math.cos(b)*(r-.02)],[x+L/2-.02,y+Math.sin(b)*(r-.02),z+Math.cos(b)*(r-.02)],.045,1,'chimBand','flat',{round:1})}for(const e of[-1,1])k.cyl(x+e*(L/2+.02),y,z,r+.045,r+.045,.05,'steel','metal',{rz:HP,seg:30})};
  const halle=(x0,x1,z0,z1,h)=>{const x=(x0+x1)/2,z=(z0+z1)/2,B=x1-x0,T=z1-z0,y=.06+h;k.O();
   // Waende, oben offen: Boden der Oeffnung dunkel
   k.box(x,.06,z,B,h-.3,T,'wall2','flat');const ox=B-.44,oz=T-.4;for(const s of[-1,1]){k.box(x+s*(B/2-.11),y-.3,z,.22,.3,T,'wall2','flat');k.box(x,y-.3,z+s*(T/2-.1),B,.3,.2,'wall2','flat')}k.box(x,y-.32,z,ox,.03,oz,'dark','flat',{b:0});
   for(const s of[-1,1]){k.box(x+s*(B/2-.09),y,z,.2,.06,T+.04,'concrete','conc');k.box(x,y,z+s*(T/2-.09),B+.04,.06,.2,'concrete','conc')}
   // Bahn von der grossen auf die kleine Rolle, dann die Rollen
   k.O();k.quad([x-ox*.3,y+.2,z-oz*.02],[x+ox*.3,y+.2,z-oz*.02],[x+ox*.3,y-.06,z+oz*.4],[x-ox*.3,y-.06,z+oz*.4],'stahl','metal');
   rolle(x,y+.0,z-oz*.16,ox*.76,.33,a,6,'zelle');rolle(x,y-.1,z+oz*.38,ox*.76,.11,-a*2,3,'steelD');
   // Schienen des geoeffneten Oberlichts und die aufgeklappten Scheiben links und rechts
   k.O();for(const s of[-1,1]){k.box(x+s*(ox/2-.03),y+.02,z,.05,.05,oz+.1,'steel','metal');k.box(x+s*(ox/2+.12),y+.06,z,.16,.05,oz*.8,'glasD','flat',{b:0});for(const q of[-1,0,1])k.box(x+s*(ox/2+.12),y+.07,z+q*oz*.4,.18,.06,.04,'steel','metal',{b:0})}
   return y};
  if(quer){w.eingang(.45);w.vorhalle(.45,1.1,.5,SAUBER);const p=[X(1.16),X(2.88)].sort((a,b)=>a-b);halle(p[0],p[1],.18,1.86,.74);w.fenster(p[0]+.1,p[1]-.1,.3,.2,1.875,4);
   const c=[X(1.16),X(2.1)].sort((a,b)=>a-b),m=(c[0]+c[1])/2;k.O();k.box(m,.06,2.42,c[1]-c[0],.48,.84,'wall2','flat');k.box(m,.54,2.42,c[1]-c[0]+.06,.07,.92,'concrete','conc');k.box(m,.61,2.42,.44,.06,.34,'glasD','flat',{b:0});w.fenster(c[0]+.08,c[1]-.08,.2,.2,2.85,2)}
  else if(d==1){w.eingang(.8);w.vorhalle(.8,1.3,.42,{...SAUBER,luken:[0]});halle(1.12,2.9,1.38,2.84,.58);w.fenster(1.22,2.8,.2,.2,2.855,4);
   k.O();k.box(.54,.06,1.7,.96,.48,.72,'wall2','flat');k.box(.54,.54,1.7,1.02,.07,.8,'concrete','conc');k.box(.54,.61,1.7,.44,.06,.34,'glasD','flat',{b:0});k.box(.5,.1,2.07,.56,.38,.03,'dark','flat',{b:0});k.box(.5,.48,2.08,.66,.06,.05,'chimBand','flat',{b:0})}
  else{w.eingang(.75);w.vorhalle(.75,1.2,.42,SAUBER);halle(1.12,2.9,.2,1.64,.74);w.fenster(1.22,2.8,.52,.18,1.655,4);k.O();k.box(.54,.06,1.44,.96,.4,.5,'wall2','flat');k.box(.54,.46,1.44,1.02,.07,.56,'concrete','conc')}
  w.rutsche()};
 // ---- Batteriewerk 4x4: gleicher Aufbau wie die Montagehalle, aber helle Platten und flaches Dach. In der Mitte entsteht die Batterie, vorn stehen die fertigen
 const bwerk=(k,d,v)=>{const w=werk(k,d,4),{t,quer,G,kasten}=w;w.platte();
  const Z=quer?{v0:.45,v1:1.12,b0:1.2,b1:2.84,wm:2.02,h:3.4,vh:.62}:d==1?{v0:.82,v1:1.34,b0:1.42,b1:2.84,wm:2.2,h:3.4,vh:.44}:{v0:.8,v1:1.34,b0:1.42,b1:2.84,wm:2.12,h:3.36,vh:.42};
  w.eingang(Z.v0);const bm=(Z.b0+Z.b1)/2,bt=Z.b1-Z.b0;
  k.O();kasten(2,.08,bm,3.84,.015,bt,'hofD','flat',{b:0});kasten(2,.08,(Z.b1+3.94)/2,3.84,.02,3.94-Z.b1-.04,'concrete','conc',{b:0});for(const q of[Z.b0+.1,Z.b1-.09])kasten(2,.095,q,3.8,.02,.045,'steel','metal',{b:0});
  w.vorhalle(Z.v0,Z.v1,Z.vh,{...SAUBER,rippe:.62});
  k.O();if(quer){const xc=G(0,0,bm)[0];k.box(xc,.06,.12,bt,.8,.1,'wall2','flat');k.box(xc,.86,.12,bt+.04,.06,.16,'concrete','conc');for(const s of[-1,1])k.box(xc+s*.38,.4,.18,.5,.24,.02,'windowDark','winD',{b:0});k.box(xc,.06,3.88,bt,.14,.1,'wall2','flat');k.box(xc,.2,3.88,bt+.04,.04,.14,'concrete','conc')}
  else{const zc=G(0,0,bm)[2];for(const x of[.12,3.88]){k.box(x,.06,zc,.1,.4,bt,'wall2','flat');k.box(x,.46,zc,.16,.06,bt+.04,'concrete','conc')}if(d==1)for(let i=0;i<4;i++)k.box(.5+i,.09,Z.v1+.01,.62,Z.vh-.1,.03,'dark','flat',{b:0})}
  // Kisten mit Zellen warten an beiden Enden
  for(const a of[.62,3.38]){const p=G(a,0,Z.wm+(quer?0:-.1));k.O();k.box(p[0],.09,p[2],.62,.16,.5,'steel','metal');k.box(p[0],.2,p[2],.54,.052,.42,'dark','flat',{b:0});for(let i=0;i<3;i++)for(let j=0;j<2;j++)zelle(k,p[0]+(i-1)*.18,.12,p[2]+(j-.5)*.2,.075,.17)}
  const c=G(2,0,Z.wm);if(v.bau){k.eigen(1);k.at(c[0],.1,c[2],0,()=>akku(k,{teil:v.bau}),.84);k.eigen(0)}
  k.eigen(1);for(let i=0;i<v.hof;i++){const p=G([.72,2,3.28][i],0,Z.h);k.O();k.at(p[0],.1,p[2],0,()=>akku(k,{teil:5}),.5)}k.eigen(0)};
 // Punkte: Rutsche und Platz fuer den Dachisolator
 const dach=(n,d,y)=>{return P(...[[.8,y,1],[1,y,1.06],[2.2,y,1],[1,y,2.02]][d])};
 pkt.elektroofen={};pkt.zellenwerk={};pkt.batteriewerk={};
 each((d,D)=>{const n=`elektroofen_${D}`,o={erz:0,glut:0};let M;S(n,3,3,3,(k,v)=>{eofen(k,d,v)},{base:o,layers:[1,2].map(f=>[`${n}_vorrat_${f}`,{...o,erz:f},'kran']).concat([1,2,3].map(g=>[`${n}_glut_${g}`,{...o,glut:g},'kran']))});
  M=[[2.72,.97,1.42],[2.68,.97,2.5],[.28,.97,1.42],[2.68,.97,1.42]][d];const R={rutsche_anfang:P(...RUTSCHE[d][0]),rutsche_ende:P(...RUTSCHE[d][1])};pkt.elektroofen[D]={...R,dachisolator:P(...M)};
  S(`zellenwerk_${D}`,3,3,3,(k,v)=>zellen(k,d,v),{base:{lauf:0},layers:[0,1,2,3].map(i=>[`zellenwerk_${D}_lauf_${i}`,{lauf:i},'satz'])});pkt.zellenwerk[D]={...R,dachisolator:dach('z',d,d%2?.55:.63)};
  const b=`batteriewerk_${D}`,q={bau:0,hof:0};S(b,4,4,3,(k,v)=>bwerk(k,d,v),{base:q,layers:[1,2,3,4,5].map(i=>[`${b}_bau_${i-1}`,{...q,bau:i},'kran']).concat([1,2,3].map(i=>[`${b}_hof_${i}`,{...q,hof:i},'kran']))});
  pkt.batteriewerk[D]={dachisolator:P(...[[.78,.75,1],[1,.57,1.08],[3.22,.75,1],[1,.55,2.94]][d])}});
 // ---- Batterie 3x3, Isolatoren an denselben Stellen wie das grosse Windrad
 const batterie=(k,v)=>{sockel3(k,.5,(x,z)=>[Math.min(2.3,Math.max(.7,x)),Math.min(2.3,Math.max(1.15,z))]);k.at(1.5,.08,1.72,0,()=>akku(k,{stand:v.stand,eigen:1}),1)};
 S('batterie',3,3,3,batterie,{base:{stand:0},layers:[1,2,3,4,5,6].map(i=>[`batterie_stand_${i}`,{stand:i},'kran'])});
 pkt.batterie={isolatoren:Object.fromEntries(['NW','N','NO','W','O','SW','S','SO'].map((D,i)=>[D,P(isolatoren3[i][0],.08+.72*.85,isolatoren3[i][1])]))};
 anschluss3(S,'batterie');
 // ---- Getragene Bauteile
 S('last_elektroofen',1,1,.6,k=>{k.box(.5,0,.5,.4,.05,.3,'concrete','conc');k.cyl(.5,.04,.5,.15,.16,.15,'kessel','metal',{seg:18});k.cyl(.5,.19,.5,.165,.1,.05,'roofBoiler','metal',{seg:18});for(const[a,b]of[[-.07,.02],[.07,.02],[0,-.05]]){k.O();k.cyl(.5+a,.22,.5+b,.03,.03,.16,'mastix','flat',{seg:10});k.cyl(.5+a,.33,.5+b,.045,.045,.04,'copper','metal',{seg:10})}},{noShadow:1});
 S('last_zellenwerk',1,1,.6,k=>{k.box(.5,0,.5,.44,.14,.32,'wall2','flat');k.box(.5,.14,.5,.46,.03,.34,'concrete','conc');k.box(.5,.171,.5,.32,.004,.2,'dark','flat',{b:0});k.O();k.cyl(.5,.18,.49,.07,.07,.28,'zelle','metal',{rz:HP,seg:14});k.box(.5,.22,.55,.28,.01,.03,'chimBand','flat',{b:0});for(const x of[.36,.64])k.cyl(x,.18,.49,.085,.085,.03,'steel','metal',{rz:HP,seg:14})},{noShadow:1});
 S('last_batteriewerk',1,1,.6,k=>{k.box(.5,0,.46,.46,.16,.26,'wall2','flat');k.box(.5,.16,.46,.49,.03,.29,'roof2','flat');k.box(.5,.19,.46,.3,.02,.1,'glasD','flat',{b:0});for(const x of[.38,.62]){k.O();k.box(x,0,.66,.17,.11,.1,'zelle','metal');k.box(x,.11,.66,.15,.03,.08,'chimBand','flat')}},{noShadow:1});
 S('last_batterie',1,1,.6,k=>k.at(.5,0,.5,0,()=>{k.box(0,0,0,.4,.04,.3,'steelD','metal');for(const x of[-.12,0,.12])for(const z of[-.07,.07])zelle(k,x,.03,z,.055,.2);k.O();k.box(0,.0,.16,.42,.13,.03,'zelle','metal');k.box(0,.12,.16,.44,.03,.04,'steel','metal')}),{noShadow:1});
 // ---- Symbole
 S('symbol_elektroofen',3,3,3,k=>eofen(k,0,{erz:2,glut:2}),{T:12,noShadow:1});
 S('symbol_zellenwerk',3,3,3,k=>zellen(k,0,{lauf:0}),{T:12,noShadow:1});
 S('symbol_batteriewerk',4,4,3,k=>bwerk(k,1,{bau:5,hof:2}),{T:9.5,noShadow:1});
 S('symbol_batterie',2,2,2,k=>{k.box(1,0,1,1.98,.1,1.6,'concrete','conc');k.at(1,.1,1,0,()=>akku(k,{stand:4}),.96)},{T:18,noShadow:1});
 S('symbol_lithium',1,1,.5,k=>kristall(k,.49,.5,.17,-.2),{noShadow:1});
 S('symbol_zelle',1,1,.5,k=>{zelle(k,.4,0,.46,.12,.32);zelle(k,.62,0,.54,.12,.32)},{noShadow:1});
}
