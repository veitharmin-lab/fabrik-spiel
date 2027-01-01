// Generatorwerk und Rotorwerk 3 x 3, Montagehalle 4 x 4, nach den Vorlagen parts/01 bis 03
// Lagen: {name}_{R}_lauf_{0-3} (bewegt sich beim Arbeiten), {name}_{R}_glut_1 (leuchtet beim Arbeiten), montagehalle_{R}_bau_{0-4} (Werkstueck), _hof_{1-3}, _hofgross_{1-3} (fertige Windraeder), _kran_0
import {bau,DIRS,FARBEN as F,SHADER} from './bau.js';
export {SHADER};export const FARBEN=F,N=290;
const TAU=Math.PI*2,HP=Math.PI/2;
// z = Vorderkante des Maschinensockels, h = seine Hoehe, aus = Ausgabe [x0,x1,z0,z1]
const GEN={E:{x0:37,x1:92,z:47,h:12,r:12,v:[13,31],aus:[50,70,55,71]},S:{x0:36,x1:93,z:66,h:11,r:11,v:[20,31],aus:[6,26,38,52]},N:{x0:36,x1:93,z:36,h:12,r:12,v:[18,29],aus:[6,26,22,35]}};
// Ausgabe: kleiner Kasten, aus dem die Rutsche kommt
const ausgabe=(B,R,[x0,x1,z0,z1],h=10)=>{B.halle(x0,x1,z0,z1,h,{wand:'kasten'});if(R=='S'){B.b(x0+3,x1-3,1,h-1,z1,z1+.3,'hell');B.b(x0+4,x1-4,1,h-2,z1+.3,z1+.6,'tief','flat')}else if(R=='N'){B.linie(x0+3,x1-3,3,4,z1,z1+.3,'tief');B.linie(x0+3,x1-3,6,7,z1,z1+.3,'tief')}else{for(const y of[3,6])B.linie(x0+3,x1-4,y,y+1,z1,z1+.3,'tief')}};
const generatorwerk=(k,R,v)=>{const B=bau(k,{W:3,m:R=='W'}),o=GEN[R=='W'?'E':R],{b,linie}=B,w=(v.lauf||0)*TAU/8/4;B.grund();B.vorhalle(R,...o.v);ausgabe(B,R,o.aus);
 const{x0,x1,z,h,r}=o,zh=z-20;
 // Portal: graue Stuetzen hinten, orange Traeger darueber, in der Mitte das Joch
 k.O();for(const x of[x0+1,x1-5]){b(x,x+4,0,h+2*r+12,zh,zh+4,'grauD');linie(x+1,x+2,0,h+2*r+12,zh+4,zh+4.2,'hell')}
 const y=h+2*r+10;k.O();b(x0-1,x1+1,y,y+5,zh+2.5,zh+4.5,'orange');linie(x0-1,x1+1,y+3,y+4,zh+4.5,zh+4.7,'gold');linie(x0-1,x1+1,y,y+1,zh+4.5,zh+4.7,'orangeD');
 k.O();b((x0+x1)/2-4,(x0+x1)/2+4,h+r,y+6,zh+1,zh+5.5,'grau');linie((x0+x1)/2-3,(x0+x1)/2-2,h+r,y+6,zh+5.5,zh+5.7,'hell');
 // Sockel: petrol mit Schlitzen und Anzeige
 k.O();b(x0,x1,0,h,z-20,z,'gruen');b(x0+1,x1-1,h,h+.4,z-19,z-1,'gruenD');linie(x0+1,x1-1,h-1,h,z,z+.2,'hell');for(let i=0;i<3;i++)linie(x0+4,x0+15,h-4-i*2.5,h-3-i*2.5,z,z+.2,'tief');b(x0+22,x1-10,h-5,h-2,z,z+.2,'tief');linie(x0+23,x1-11,h-4.4,h-2.6,z+.2,z+.3,'schieferD');
 if(v.an){k.eigen(1);linie(x0+23,x1-11,h-4.4,h-2.6,z+.4,z+.5,'isolator');k.eigen(0)}
 // Spule mit Welle
 const cx=x0+15,L=x1-x0-32;k.O();for(const x of[x0+4,x1-7])b(x,x+3,h,h+r+2,z-10,z-7,'grau');B.strich([x0+2,h+r+.5],[x1-2,h+r+.5],3,z-8.5,z-8,'hell');
 B.trommel(cx,h+r+.5,z-3,r,[L,2,5],7,'grau','orange',w,{stege:8});
 B.strich([cx-.5,h+r+.5],[cx-9,h+r-4],2.4,z-2.3,z-1.8,'hell');B.scheibe(cx,h+r+.5,1.8,z-1.8,z-1.6,'creme');
 B.rutsche(R)};
// ---- Rotorwerk: Stahlhalle mit Fensterreihe und Ausleger, aus dem Tor ragt ein Blatt
const ROT={E:{x0:37,x1:92,z0:15,z:39,h:25,bl:[[40,1,46],[90,1,44]],v:[13,31],aus:[50,70,55,71]},S:{x0:36,x1:92,z0:43,z:64,h:21,bl:[[40,1,71],[93,1,69]],v:[20,31],aus:[6,26,38,52]},N:{x0:36,x1:92,z0:6,z:29,h:24,bl:[[38,1,36],[92,1,34]],v:[18,29],aus:[6,26,22,35]}};
const rotorwerk=(k,R,v)=>{const B=bau(k,{W:3,m:R=='W'}),o=ROT[R=='W'?'E':R],{b,linie}=B,hub=[0,2,4,2][v.lauf||0];B.grund();B.vorhalle(R,...o.v);ausgabe(B,R,o.aus);
 const{x0,x1,z0,z,h}=o;B.halle(x0,x1,z0,z,h);
 B.fenster(x0+5,x1-5,h-6.5,4,z,9,0);if(v.an){k.eigen(1);const L=(x1-x0-10)/9;for(let i=0;i<9;i++){const a=x0+5+i*L;b(a+.5,a+L-.5,h-6.5,h-2.5,z+.5,z+.7,'licht2','win');b(a+.5,a+L-.5,h-5,h-2.5,z+.7,z+.9,'licht1','win')}k.eigen(0)}
 B.gelaender(x0+1,x1-1,h-11.5,z+.3,3);
 b(x0+6,x1-6,0,h-12,z,z+.2,'grau');b(x0+8,x1-8,0,h-13,z+.2,z+.4,'tief','flat');for(const s of[x0+2,x1-5])linie(s,s+1,1,h-13,z,z+.2,'grau');
 // Ausleger auf dem Dach mit Haken, er hebt und senkt sich beim Arbeiten
 const y=h+2.6,zm=(z0+z)/2;k.O();b(x0+5,x0+9,y,y+15,zm-.6,zm+1,'orange');linie(x0+6,x0+7,y,y+15,zm+1,zm+1.2,'gold');b(x0+5,x0+37,y+12,y+16,zm-.6,zm+1,'orange');linie(x0+6,x0+37,y+14.4,y+15.4,zm+1,zm+1.2,'gold');
 const hx=x0+30;k.O();linie(hx-1,hx+1,y+3+hub,y+12,zm+1,zm+1.2,'hell');linie(hx-4,hx+1,y+2+hub,y+4+hub,zm+1,zm+1.2,'hell');linie(hx-4,hx-2.6,y+3+hub,y+6+hub,zm+1,zm+1.2,'hell');
 for(const u of[x0+16,x1-10])B.luke(u,y,zm-4,4,2.6);
 // Blatt
 B.liegend(o.bl[0],o.bl[1],7.5,'orange');for(const q of[.2,.55]){const[a,c]=o.bl,x=a[0]+(c[0]-a[0])*q;k.O();b(x-1.5,x+1.5,0,1.4,a[2]-4.5,a[2]+4,'grauD')}
 B.rutsche(R)};
// ---- Montagehalle: hinten die Vorhalle, in der Mitte die Buehne mit dem Windrad in Arbeit, vorn der Hof
const MON={E:{v:[13,33],b:[37,91,4,95],c:[62,64],L:21,hof:x=>[[97+x*11,3,90],[97+x*11,3,12]],kran:19},S:{v:[20,32],b:[4,124,36,70],c:[88,62],L:19,hof:x=>[[14,3,77+x*8],[112,3,77+x*8]],kran:24},N:{v:[20,33],b:[4,124,29,62],c:[88,54],L:19,hof:x=>[[14,3,7+x*8],[112,3,7+x*8]],kran:24}};
const montage=(k,R,v)=>{const q=R=='E'||R=='W',B=bau(k,{W:4,m:R=='W'}),o=MON[R=='W'?'E':R],{b,linie}=B,[x0,x1,z0,z1]=o.b;B.grund();B.vorhalle(R,...o.v,q?11:9);
 // Buehne
 k.O();b(x0,x1,1,5,z0,z1,'gruen');b(x0+.6,x1-.6,5,5.3,z0+.6,z1-.6,'grauD');linie(x0+1,x1-1,4,5,z1,z1+.2,'hell');linie(x0,x1,1,2,z1,z1+.2,'tief');
 if(q){for(const x of[x0+3,x1-4]){linie(x,x+1,5.3,5.5,z0+2,z1-2,'hell')}for(let z=z0+6;z<z1-2;z+=8)linie(x0+6,x1-6,5.3,5.4,z,z+1,'schieferD')}else{for(const z of[z0+2,z1-3])linie(x0+2,x1-2,5.3,5.5,z,z+1,'hell');for(let x=x0+8;x<x1-4;x+=9)linie(x,x+1,5.3,5.4,z0+5,z1-5,'schieferD')}
 B.gelaender(x0+1,x1-1,5,z1-1.2,4);
 // Hof: Schwellen, auf denen die Bauteile liegen
 k.O();if(q)for(const z of[24,52,78])b(94,125,2,3.4,z-1.5,z+1.5,'grauD');else for(const x of[26,64,100]){const z=R=='S'?[72,97]:[3,27];b(x-1.5,x+1.5,2,3.4,...z,'grauD')}
 // Bock fuer die Gondel
 const[cx,cz]=o.c,y=19;k.O();for(const s of[4,18]){b(cx+s-1.5,cx+s+1.5,5,y-4,cz-9,cz-6,'grau');b(cx+s-3,cx+s+3,5,7,cz-10,cz-4,'grauD')}
 // Werkstueck: 1 leerer Bock, 2 halbe Gondel, 3 ganze Gondel, 4 Nabe mit einem Blatt, 5 alle drei Blaetter
 if(v.bau){k.eigen(1);const t=v.bau;if(t==1){k.O();b(cx+1,cx+21,y-5,y-3,cz-10,cz-5,'hell')}
  if(t>1){const n=t==2?3:6;B.trommel(cx,y,cz,t==2?8:8.5,[t==2?12:25,1.5,5],n,'grau','orange')}
  if(t>3){B.scheibe(cx,y,4,cz+1,cz+1.5,'orange');B.scheibe(cx,y,2.4,cz+2.4,cz+2.6,'creme');const A=[1.35,1.35+TAU/3,1.35+TAU*2/3];for(const a of t==4?[A[0]]:A)B.fluegel(cx,y,o.L,a,cz+1.6,'orange',2.1)}k.eigen(0)}
 // Hof: je Windrad Turm, Gondel und drei Blaetter. Das grosse ist laenger und petrol statt orange
 for(let i=0;i<(v.hof||0);i++){k.eigen(1);const[a,c]=o.hof(i),g=v.gross,f=g?'gruen':'orange',P=t=>[a[0]+(c[0]-a[0])*t,a[1]+2.4,a[2]+(c[2]-a[2])*t];
  k.O();const T=(s,e,r,p)=>B.balken(P(s),P(e),r*(q?2:1.5),r*(q?2:1.3),p,'werk');T(0,.62,g?2.9:2.3,'hell');T(0,.03,g?3.2:2.6,f);T(.3,.33,g?3.1:2.5,'grau');T(.6,.63,g?3.1:2.5,'grau');
  k.O();T(.68,.84,g?4:3.2,'grau');T(.73,.79,g?4.2:3.4,f);T(.85,.9,g?2.6:2,'creme');
  for(let j=0;j<3;j++){const u=(j-1)*(g?2.6:2.2),s=.05+j*.06,e=s+(g?.62:.5),h=a[1]+6.4+j*.8,Q=t=>q?[P(t)[0]+u,h,P(t)[2]]:[P(t)[0],h,P(t)[2]+u*.8];B.liegend(Q(s),Q(e),g?4.4:3.6,f)}k.eigen(0)}
 // Portalkran: graue Beine, orange Bruecke, Katze mit Haken
 if(v.kran){k.eigen(1);const H=40;if(q){const z=o.kran;k.O();for(const x of[x0+1.5,x1-5.5]){b(x,x+4,5,H,z-2,z+2,'grauD');linie(x+1,x+2,5,H,z+2,z+2.2,'hell');b(x-1,x+5,5,8,z-4,z+4,'grau')}
   k.O();b(x0-1,x1+1,H,H+5,z+.4,z+2.4,'orange');linie(x0-1,x1+1,H+3,H+4,z+2.4,z+2.6,'gold');linie(x0-1,x1+1,H,H+1,z+2.4,z+2.6,'orangeD');const m=(x0+x1)/2+6;k.O();b(m-6,m+6,H+1,H+7,z-3,z+3.4,'grau');linie(m-5,m+5,H+6,H+7,z+3.4,z+3.6,'hell');linie(m-3,m-2,H-8,H+1,z+3,z+3.2,'hell');linie(m+2,m+3,H-8,H+1,z+3,z+3.2,'hell');b(m-4,m+4,H-10,H-8,z+1,z+3.4,'orangeD')}
  else{const x=o.kran,H2=30;k.O();for(const z of[z0+3,z1-2]){b(x-2,x+2,5,H2,z-3,z,'grauD');linie(x-1,x,5,H2,z,z+.2,'hell');b(x-4,x+4,5,8,z-3.4,z+.4,'grau')}k.O();b(x-3,x+3,H2,H2+4,z0-1,z1+1,'orange');linie(x-2,x-1,H2+4,H2+4.2,z0,z1,'gold');b(x-3,x+3,H2,H2+4,z1+1,z1+1.2,'orangeD');const zm=(z0+z1)/2;k.O();b(x-5,x+5,H2+2,H2+7,zm-4,zm+4,'grau');linie(x-4,x+4,H2+6,H2+7,zm+4,zm+4.2,'hell')}k.eigen(0)}};
export function bilder(){const L=[];
 for(const R of DIRS){for(const[n,f]of[['generatorwerk',generatorwerk],['rotorwerk',rotorwerk]]){const a=`${n}_${R}`;L.push({name:a,w:3,d:3,h:3,ext:5.4,links:50,base:{lauf:0},build:(k,v)=>f(k,R,v),layers:[0,1,2,3].map(i=>[`${a}_lauf_${i}`,{lauf:i},'satz']).concat([[`${a}_glut_1`,{lauf:0,an:1},'eigen']])})}
  const a='montagehalle_'+R;L.push({name:a,w:4,d:4,h:3,ext:6.4,links:60,build:(k,v)=>montage(k,R,v),layers:[1,2,3,4,5].map(b=>[`${a}_bau_${b-1}`,{bau:b},'eigen']).concat([1,2,3].map(h=>[`${a}_hof_${h}`,{hof:h},'eigen']),[1,2,3].map(h=>[`${a}_hofgross_${h}`,{hof:h,gross:1},'eigen']),[[`${a}_kran_0`,{kran:1},'eigen']])})}
 return L}
