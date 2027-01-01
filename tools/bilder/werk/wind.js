// Windrad 2 x 2 (Ocker), grosses Windrad 3 x 3 (Petrol), Batterie 3 x 3, Strommast 1 x 1, Fernmast 2 x 2, nach den Vorlagen wind, battery und mast
// Die Spitzen der Isolatoren stehen dort, wo sie immer standen (game/pixel/leitungen.json und fernleitung.json), deshalb passen Leitungen und Anschluesse weiter.
import * as THREE from 'three';
import {bau,FARBEN as F,SHADER} from './bau.js';
export {SHADER};export const FARBEN={...F,petrol:'#2f8f84',petrolD:'#2a6f6c',akku:'#86b896',akkuH:'#dcefe2',blatt:'#dfe8dc'},N=340;
const TAU=Math.PI*2;
export const ecken2=[[9.6,8],[54.4,8],[9.6,42.5],[54.4,42.5]],rand3=[[9.6,8],[33.3,8],[86.4,8],[9.6,37.5],[86.4,37.5],[9.6,67.5],[48,67.5],[86.4,67.5]];
const WR={W:2,f:'orange',H:90,L:42,x:27,z:25,r0:6.2,r1:3.6,q:1.35,g:[20,10]},WG={W:3,f:'petrol',H:126,L:70,x:41,z:37,r0:9,r1:5,q:2.1,g:[26,14]};
const flach={uv:()=>[0,1]}; // ohne dunkle Aussenkante
const schiene=(B,a,c)=>{B.balken(a,c,3.4,.6,'tief','cable',flach);const h=p=>[p[0],p[1]+.5,p[2]];B.balken(h(a),h(c),1.7,.6,'orange','cable',flach)};
// Platte, Schienen zu den Isolatoren, rundes Fundament
const platte=(B,o,iso)=>{B.grund();const cx=o.W*16,cz=o.W*12.5;for(const[x,z]of iso){const q=.5;schiene(B,[cx+(x-cx)*q*.5,2.4,cz+(z-cz)*q*.5],[x,2.4,z])}for(const[x,z]of iso)B.isolator(x,z)};
const turm=(k,o)=>{const B=bau(k,{W:o.W}),{b,linie}=B,cx=o.W*16,cz=o.W*12.5;B.k=k;platte(B,o,o.W==2?ecken2:rand3);
 k.O();B.rund(cx,cz,o.r0+7,2,4.5,'grau',{type:'werk'});B.rund(cx,cz,o.r0+5,4.5,4.7,'grauD',{type:'werk'});
 k.O();B.rund(cx,cz,o.r0,4.5,o.H-4,'hell',{r1:o.r1,naht:0});k.O();B.rund(cx,cz,o.r0+1.2,6,10,o.f);if(o.W==3){k.O();B.rund(cx,cz,o.r0+1,15,18,o.f);B.buehne(cx,cz,o.r0,11,4)}
 // Gondel: vorn heller Kasten mit farbigem Feld, rechts die dunkle Seite
 const[w,h]=o.g,x=o.x-3,y=o.H-h/2,z=cz+6;k.O();b(x,x+w,y,y+h,z-9,z,'grauD');b(x,x+w*.72,y,y+h,z,z+.2,'grau');linie(x+1,x+w-1,y+h-1,y+h,z+.2,z+.4,'hell');b(x+w*.42,x+w*.7,y+h*.28,y+h*.8,z+.2,z+.4,o.f)};
const rotor=(k,o,i)=>{const B=bau(k,{W:o.W}),z=o.W*12.5+11,y=o.H;const A=1.28-i*Math.PI/18;k.eigen(1);for(let j=0;j<3;j++)B.fluegel(o.x,y,o.L,A+j*TAU/3,z,o.f,o.q,{pal:'blatt'});
 k.O();const r=o.W==2?4.2:6.4;B.scheibe(o.x,y,r,z+.6,z+1.2,o.f);B.scheibe(o.x-.3,y+.3,r*.62,z+1.2,z+1.6,'creme');k.eigen(0)};
// ---- Batterie: zwei Reihen zu drei Schraenken, auf jeder Tuer sechs Balken, orange Pole und Leitung
const batterie=(k,v)=>{const B=bau(k,{W:3}),{b,linie}=B;B.k=k;B.grund();const X=[20,39,58],w=17,H=33;
 for(const[x,z]of rand3){const tx=Math.max(24,Math.min(72,x)),tz=Math.max(28,Math.min(56,z));schiene(B,[tx,2.4,tz],[x,2.4,z])}for(const[x,z]of rand3)B.isolator(x,z);
 for(const[r,z]of[[0,36],[1,54]])for(const x of X){k.O();b(x,x+w,1,H,z-15,z,'gruen');b(x+.6,x+w-.6,H,H+.4,z-14.4,z-.6,'grau');linie(x+1,x+w-1,H-1,H,z,z+.2,'hell');b(x+w-2.5,x+w,1,H-1,z,z+.2,'gruenD');
  for(const u of[4,w-5]){b(x+u-2,x+u+2,H,H+1.6,z-9,z-5,'tief');b(x+u-1,x+u+1,H+1.6,H+3.6,z-8,z-6,'orange')}
  if(r){b(x+3,x+w-4,3.4,H-3,z+.2,z+.4,'tief');for(let i=0;i<6;i++){const y=4.4+i*4.1;linie(x+4,x+w-5,y,y+2.9,z+.4,z+.5,'schieferD')}
   if(v.stand){k.eigen(1);for(let i=0;i<v.stand;i++){const y=4.4+i*4.1;linie(x+4,x+w-5,y,y+2,z+.6,z+.7,'akku');linie(x+4,x+w-5,y+2,y+2.9,z+.6,z+.7,'akkuH')}k.eigen(0)}}}
 // gemeinsame Leitung vor den Schraenken
 k.O();b(18,77,1,3.4,57,59,'orange');linie(18,77,2.4,3.4,59,59.2,'gold')};
// ---- Gittermasten. Arm orange mit goldener Kante, schwarze Haengeisolatoren, am Fuss ein petrolfarbener Kasten
const gitter=(k,B,cx,cz,w0,w1,H,n)=>{for(const[q,p]of[[-1,'schieferD'],[1,'grau']]){const z=cz+q*2.5;k.O();for(const s of[-1,1])B.strich([cx+s*w0,1],[cx+s*w1,2+H],2,z,z+.4,q>0?'hell':'grauD');for(let i=0;i<n;i++){const t=i/n,e=(i+1)/n,a=w0+(w1-w0)*t,c=w0+(w1-w0)*e;B.strich([cx-a,2+H*t],[cx+c,2+H*e],1,z+.1,z+.3,p,'cable',flach);if(q>0)B.strich([cx+a,2+H*t],[cx-c,2+H*e],1,z+.1,z+.3,p,'cable',flach)}}};
const strommast=k=>{const B=bau(k,{W:3}),{b,linie}=B,cx=48,cz=25;k.O();b(cx-12,cx+12,0,1.8,cz-8,cz+9,'sockelD');b(cx-11,cx+11,1.8,2,cz-7,cz+8,'sockel','conc');linie(cx-12,cx+12,1,2,cz+9,cz+9.2,'hell');
 gitter(k,B,cx,cz-1,7.5,3,40,3);k.O();b(cx-16,cx+16,41,44,cz-1.5,cz+1,'orange');linie(cx-16,cx+16,42.6,43.6,cz+1,cz+1.2,'gold');b(cx-3,cx+3,40,46,cz-2,cz+1.4,'grau');
 for(const s of[-1,1]){k.O();b(cx+s*14.5-2,cx+s*14.5+2,36,41,cz-1,cz+1,'tief','flat')}
 k.O();b(cx-5,cx+6,2,10,cz+1,cz+7,'gruen');b(cx-5.5,cx+6.5,10,11,cz+.5,cz+7.4,'grau');for(const y of[4,6.5])linie(cx-3,cx+4,y,y+1,cz+7,cz+7.2,'tief')};
// Fernmast: gleiche Hoehen und Haken wie tools/bilder/fernleitung/fern.js, sonst haengen die Seile daneben
const M={u:3.85,o:4.75,top:5.55,la:1.38,li:.76,lo:.86,kette:.42},HAKEN=[[-M.la,M.u],[-M.li,M.u],[-M.lo,M.o],[M.lo,M.o],[M.li,M.u],[M.la,M.u]];
const fernmast=(k,w)=>{const B=bau(k,{W:2}),{b,linie}=B;B.grund();
 k.at(1,0,1,-w,()=>{const q=y=>y<M.u?.58+(.17-.58)*(y/M.u):.17+(.08-.17)*((y-M.u)/(M.o-M.u)),C=[[-1,-1],[1,-1],[1,1],[-1,1]],L=[.1,1.5,2.75,M.u,M.o];
  for(const[a,c]of C){k.O();k.box(a*.58,.08,c*.58,.24,.12,.24,'grauD','werk')}
  k.O();for(const[a,c]of C){const vorn=Math.sin(w)*a+Math.cos(w)*c>0;for(const[p,r]of[[.1,M.u],[M.u,M.o]])k.beam([a*q(p),p,c*q(p)],[a*q(r),r,c*q(r)],.085,.085,vorn?'hell':'grauD','werk')}
  for(let l=0;l<L.length-1;l++)for(let f=0;f<4;f++){const A=C[f],D=C[(f+1)%4],y0=L[l],y1=L[l+1],nz=Math.sin(w)*(A[0]+D[0])/2+Math.cos(w)*(A[1]+D[1])/2,vorn=nz>.3;if(!vorn&&l%2)continue;const p=vorn?'grau':'grauD';if(vorn)k.beam([A[0]*q(y0),y0,A[1]*q(y0)],[D[0]*q(y1),y1,D[1]*q(y1)],.045,.045,p,'werk');k.beam([D[0]*q(y0),y0,D[1]*q(y0)],[A[0]*q(y1),y1,A[1]*q(y1)],.045,.045,p,'werk')}
  for(const[a,c]of C)k.beam([a*q(M.o),M.o,c*q(M.o)],[0,M.top,0],.055,.055,'grau','werk');
  for(const[y,l]of[[M.u,M.la+.12],[M.o,M.lo+.12]]){k.O();k.beam([-l,y+.02,0],[l,y+.02,0],.13,.15,'orange','werk');k.beam([-l,y+.11,.02],[l,y+.11,.02],.07,.04,'gold','werk');k.O();for(const s of[-1,1])k.beam([s*q(y)*.8,y+.38,0],[s*l*.86,y+.1,0],.045,.045,'grau','werk')}
  for(const[x,y]of HAKEN){k.O();k.box(x,y-M.kette,0,.13,M.kette-.06,.13,'tief','werk')}});
 k.O();b(24,38,2,12,35,43,'gruen');b(23.4,38.6,12,13,34.5,43.5,'grau');for(const y of[4,6.5,9])linie(26,35,y,y+1,43,43.2,'tief')};
export function bilder(){const L=[];
 for(const[n,o]of[['windrad',WR],['windrad2',WG]]){const q={w:o.W,d:o.W,h:8,links:o.W==2?60:70,ext:o.W==2?6.5:9.5};
  L.push({name:n,...q,build:(k,v)=>{turm(k,o);if(v.rotor)rotor(k,o,v.rotor-1)},layers:[...Array(12)].map((_,i)=>[`${n}_rotor_${i}`,{rotor:i+1},'eigen'])});
  L.push({name:n+'_rotor',...q,base:{i:0},nurSchatten:1,noShadow:1,build:(k,v)=>rotor(k,o,v.i||0),layers:[...Array(12)].map((_,i)=>[`${n}_rotor_${i}_schatten`,{i},'schatten'])})}
 L.push({name:'batterie',w:3,d:3,h:3,links:60,ext:5.4,build:batterie,layers:[1,2,3,4,5,6].map(i=>[`batterie_stand_${i}`,{stand:i},'eigen'])});
 L.push({name:'strommast',w:3,d:2,h:3,links:60,ext:5,center:[1.5,1],build:strommast});
 for(let i=0;i<8;i++)L.push({name:'fernmast_'+i,w:2,d:2,h:6,links:70,ext:8,build:k=>fernmast(k,i*Math.PI/8)});
 return L}
