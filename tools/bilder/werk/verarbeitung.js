// Kohlemuehle 2 x 2, Schmelzofen und Elektro-Ofen 3 x 3, nach den Vorlagen process/01 bis 03
// Lagen wie bisher: kohlemuehle_{R}_{Bild}, _vorrat_{1-3}; schmelzofen_{R}_erz_{1-2}, _kohle_{1-2}, _glut_{1-3}; elektroofen_{R}_vorrat_{1-2}, _glut_{1-3}
import {bau,DIRS,FARBEN as F,SHADER} from './bau.js';
export {SHADER};export const FARBEN=F,N=260;
const TAU=Math.PI*2;
// ---- Kohlemuehle: Trichter mit Kohle ueber dem Ziegelkasten mit dem Schwungrad, daneben der Luefter
const MUEHLE={E:{x:38,z:25,lx:56,lz:20},S:{x:43,z:39,lx:57,lz:30},N:{x:42,z:24,lx:57,lz:19}};
const muehle=(k,R,v,f=0)=>{const B=bau(k,{W:2,m:R=='W'}),o=MUEHLE[R=='W'?'E':R],{b,linie}=B,w=f*TAU/8/6;B.grund();B.eingang(R);
 const voll=v.voll||0;
 if(R=='S')B.kasten(2,62,7,19,9,'kohle',voll,3);else if(R=='N')B.kasten(2,62,33,45,8,'kohle',voll,3);else B.kasten(9,22,2,48,10,'kohle',voll,3);
 const{x,z}=o,H=R=='S'?17:20;
 // Foerderband vom Kasten in den Trichter
 if(R=='S')B.steig([22,8,15],[x-6,H+11,z-8],9);else if(R=='N')B.steig([16,7,36],[x-9,H+11,z-8],9);else B.steig([17,9,15],[x-9,H+12,z-9],9);
 // Kasten mit Rad
 k.O();b(x-11,x+11,1,H,z-15,z,'wand','eigen2');b(x-12,x+12,H,H+2,z-16,z+1,'grau');linie(x-11,x+11,1,2.5,z,z+.2,'ziegelD');
 B.rad(x,H/2+1,R=='S'?7.4:8.4,z+1,w);
 // Trichter: unten orange Band, oben Rand mit Gelaender
 k.O();const y=H+2,T=R=='S'?10:12;B.vieleck([[x-6,y],[x+6,y],[x+13,y+T],[x-13,y+T]],z-12,z-2,'grau');B.vieleck([[x-6,y+.2],[x+6,y+.2],[x+6.8,y+2.2],[x-6.8,y+2.2]],z-2,z-1.6,'orange');B.vieleck([[x-12,y+T],[x-10.5,y+T],[x-5,y+2.4],[x-6.2,y+2.4]],z-2,z-1.6,'hell');
 k.O();b(x-14,x+14,y+T,y+T+1.5,z-13,z,'grauD');b(x-12,x+12,y+T+1.5,y+T+1.7,z-11.5,z-1.5,'tief');B.gelaender(x-15,x+15,y+T-1,z+.2,4);
 if(voll){k.eigen(1);k.seed(4);const n=[0,16,26,40][voll];for(let i=0;i<n;i++){const a=k.rr(0,TAU),q=Math.sqrt(k.rr(0,1)),h=(1-q)*[0,1,3.4,6][voll];k.O();const p=B.P([x+Math.cos(a)*q*(voll<2?8:10.6),y+T+1.6+h,z-6.5+Math.sin(a)*q*4.2]);B.haufenstueck('kohle',...p,k.rr(.06,.09))}k.eigen(0)}
 // Luefter
 {const{lx,lz}=o;k.O();b(lx-6,lx+6,1,15,lz-9,lz,'gruen');b(lx-6.5,lx+6.5,15,16.5,lz-9.5,lz+.5,'grauD');B.luefter(lx,8,5.6,lz,w*1.6)}
 if(R=='S')B.schrank(26,31,8,40,46,'kasten');
 B.rutsche(R)};
// ---- Oefen: runder Kessel mit flachem Deckel, orangem Ring, Gelaender und gluehendem Maul, Schlot daneben
const OFEN={E:{x:57,z:38,r:17.5,h:34,sx:85,sz:30,sh:56},S:{x:58,z:52,r:16,h:25,sx:84,sz:50,sh:44},N:{x:57,z:28,r:17,h:30,sx:84,sz:22,sh:50}};
const ofen=(k,R,v,strom)=>{const B=bau(k,{W:3,m:R=='W'}),o=OFEN[R=='W'?'E':R],{b,linie}=B,g=v.glut||0;B.grund();B.eingang(R);const{x,z,r,h}=o,f=z+r*.62; // f = vorderster Punkt
 // Kaesten hinten: breit das Erz, schmal die Kohle. Der Elektro-Ofen braucht nur Erz
 if(strom){if(R=='S')B.kasten(3,93,7,22,9,'eisen',v.erz);else if(R=='N')B.kasten(3,93,51,66,8,'eisen',v.erz);else B.kasten(11,33,3,72,10,'eisen',v.erz)}
 else if(R=='S'){B.kasten(3,61,7,22,9,'eisen',v.erz);B.kasten(64,93,7,22,9,'kohle',v.kohle)}else if(R=='N'){B.kasten(3,61,51,66,8,'eisen',v.erz);B.kasten(64,93,51,66,8,'kohle',v.kohle)}
 else{B.kasten(11,33,3,48,10,'eisen',v.erz);B.kasten(11,33,51,72,10,'kohle',v.kohle)}
 // Schlot und Rohr
 B.schlot(o.sx,o.sz,5.5,o.sh,{band:strom?'gruen':'orange'});
 if(R=='S')B.steig([40,9,18],[x-8,h+2,z-6],10);else if(R=='N')B.steig([34,8,55],[x-15,h-4,z+2],10);else B.steig([24,10,22],[x-12,h+2,z-4],10);
 // Kessel
 k.O();B.rund(x,z,r+1.5,0,3,'grauD',{type:'werk'});B.rund(x,z,r,3,h,strom?'blechN':'ziegel',{naht:strom?11:0});B.rund(x,z,r+.3,h-5,h-1,'orange');B.rund(x,z,r+.3,3,5,strom?'grauD':'ziegelD');
 k.O();B.rund(x,z,r+1,h-1,h+1.5,'grauD',{type:'werk'});B.rund(x,z,r-.6,h+1.5,h+1.7,'schieferD',{type:'werk'});
 B.buehne(x,z,r,h*(R=='S'?.6:.58),2);
 B.maul(x,f,13,R=='S'?10:13,g,2);
 if(strom){ // drei Elektroden haengen an einer Schiene und tauchen in den Deckel
  const y=h+19;k.O();b(o.sx-10,o.sx-6.5,0,y+1,z-7,z-4,'grau');k.O();for(const q of[-9,0,9]){const u=z-1+(q?2.5:-2);b(x+q-1.8,x+q+1.8,h+3,y,u-1.5,u,'grau');linie(x+q-1,x+q,h+5,y,u,u+.2,'hell');b(x+q-2,x+q+2,h+1.6,h+5,u-1.6,u+.2,g?'isolator':'schiefer','werk')}
  k.O();b(x-14,o.sx-5,y,y+3,z-4,z+1,'grauD');linie(x-13,o.sx-6,y+3,y+3.2,z-3,z-2,'hell');
  if(g){k.eigen(1);for(const q of[-9,0,9]){const u=z-1+(q?2.5:-2);b(x+q-2,x+q+2,h+1.6,h+5-(g+q)%2,u+.2,u+.5,g==2?'glut4':'isolator','fire',{b:0})}k.eigen(0)}}
 else B.rohr(z+1,[[x,h+1],[x,h+10],[o.sx,h+10]],'stahl',6);
 // Abstich: Rinne vom Maul zur Rutsche
 if(R=='S')B.rinne([x-3,5,f+3],[22,9,f+1],g);else if(R=='N')B.rinne([x-8,6,f+1.5],[17,9,21],g);else B.rinne([x+2,5,f+1],[72,9,62],g);
 B.rutsche(R)};
export function bilder(){const L=[];
 for(const R of DIRS){{const n='kohlemuehle_'+R;L.push({name:n,w:2,d:2,h:2,geoFrames:6,build:(k,v,f)=>muehle(k,R,v,f),layers:[1,2,3].map(f=>[`${n}_vorrat_${f}`,{voll:f},'eigen'])})}
  {const n='schmelzofen_'+R;L.push({name:n,w:3,d:3,h:3,ext:5.4,links:50,build:(k,v)=>ofen(k,R,v,false),layers:[1,2].map(f=>[`${n}_erz_${f}`,{erz:f},'eigen']).concat([1,2].map(f=>[`${n}_kohle_${f}`,{kohle:f},'eigen']),[1,2].map(f=>[`${n}_vorrat_${f}`,{erz:f,kohle:f},'eigen']),[1,2,3].map(f=>[`${n}_glut_${f}`,{glut:f},'eigen']))})}
  {const n='elektroofen_'+R;L.push({name:n,w:3,d:3,h:3,ext:5.4,links:50,build:(k,v)=>ofen(k,R,v,true),layers:[1,2].map(f=>[`${n}_vorrat_${f}`,{erz:f},'eigen']).concat([1,2,3].map(f=>[`${n}_glut_${f}`,{glut:f},'eigen']))})}}
 return L}
