// Wasseraufbereitung 3 x 3 nach der Vorlage "Feinfiltration": vier Saeulen, die vom Eingang zum Ausgang wachsen, oben mit grauen Bogen verbunden.
// Wo es hineingeht und wo sauber hinaus, sagt nur das Wasser: dunkelblaues Rohr hinein, im Schauglas von Saeule zu Saeule klarer, helles Rohr hinaus.
// Lagen im Spiel: wasseraufbereitung_{R}, _schatten, _lauf_0..5 (Blasen in den Glaesern, Lampe am Schaltkasten). Die Flansche liegen, wo OilRules.Ports sie hat.
import {bau,DIRS,SHADER} from './bau.js';import {FARBEN as F,helfer,anschluss} from './wasser.js';
export {SHADER};export const N=230,FARBEN={...F,rein:'#6a9dab',reinD:'#4b8794',reinH:'#c3d8dc',reinS:'#8dc3c8',schrank:'#5b978f',band4:'#9fbdbb',glas1:'#31547f',glas2:'#477f70',glas3:'#62a5a9',glas4:'#cfe3d9',blase1:'#7fa6cc',blase2:'#9cc7b4',blase3:'#c4e4e2',blase4:'#8fc2c2'};
const BILDER=6,R0=9,HOCH=[42,47,52,57],GX=-1; // Radius und Hoehe der Saeulen, Mitte des Glases neben der Saeulenmitte
// s = Saeulen in der Reihenfolge des Wassers [x,z], roh = Weg zur ersten, rein = Weg von der letzten, k = Schaltkasten, luft = Seite der Entlueftung
const LAGE={E:{s:[[15,24],[35,24],[55,24],[75,24]],roh:[[0,37.5],[14,37.5]],rein:[[74,37.5],[96,37.5]],k:[32,60,54,64],luft:1},
W:{s:[[81,24],[61,24],[41,24],[21,24]],roh:[[96,37.5],[80,37.5]],rein:[[20,37.5],[0,37.5]],k:[36,64,54,64],luft:-1},
S:{s:[[12,20],[32,20],[63,20],[83,20]],roh:[[48,0],[48,35],[11,35]],rein:[[82,52],[48,52],[48,75]],k:[7,35,58,68],luft:1},
N:{s:[[12,23],[32,23],[63,23],[83,23]],roh:[[48,75],[48,53],[11,53]],rein:[[82,37.5],[48,37.5],[48,0]],k:[60,88,59,69],luft:1}};
const werk=(k,R,v)=>{const o=LAGE[R],B=bau(k,{W:3}),H=helfer(k,B),{b,linie}=B,G={E:'W',W:'E',S:'N',N:'S'}[R];B.grund();
 // Rohr durch Punkte im Raum, an den Ecken geschlossen
 const leitung=(p,w,h,pal,hell)=>{k.O();const q=w*.2,t=h/2;for(let i=0;i+1<p.length;i++){const a=[...p[i]],c=[...p[i+1]],j=[0,1,2].find(q=>a[q]!=c[q]),s=Math.sign(c[j]-a[j]),e=[w/2,t,w*.39][j],erst=i==0,letzt=i+2==p.length;
   // heller Strich: endet an der Ecke genau dort, wo der naechste beginnt
   const l=[a[j]-(erst?0:j==1?-t:q),c[j]-(letzt?0:j==1?-t:q)].sort((m,n)=>m-n),L=q+.5;if(!erst)a[j]-=s*e;if(!letzt)c[j]+=s*e;
   B.balken(a,c,w,j==1?w*.62:h,pal,'werk');l[0]-=l[0]>.5?.5:0;l[1]+=l[1]<95.5?.5:0;
   if(j==0)linie(l[0],l[1],a[1]+t,a[1]+t+.1,a[2]-q-.5,a[2]-q+.5,hell);else if(j==2)linie(a[0]-L,a[0]-L+1,a[1]+t,a[1]+t+.1,l[0],l[1],hell);else linie(a[0]-L,a[0]-L+1,l[0],l[1],a[2]+w*.39,a[2]+w*.39+.1,hell)}};
 const vorn=([,z])=>z+R0*.62; // vorderste Linie einer Saeule
 o.s.forEach((p,i)=>{const[x,z]=p,h=HOCH[i],f=vorn(p);
  k.O();B.rund(x,z,R0,2,3.2,'tief',{type:'werk'});B.rund(x,z,R0,3.2,h,'blechN',{naht:13});B.rund(x,z,R0+.2,h-8,h-4,i>2?'band4':'glas'+(i+1),{type:'werk'});B.deckel(x,z,R0,h);
  // Schauglas: dunkler Rahmen, oben Luft, darunter das Wasser
  const g=x+GX;k.O();b(g-5,g+5,15,33,f-.6,f+.4,'tief');linie(g-4,g+4,16,32,f+.4,f+.5,'hell');linie(g-4,g+4,16,30,f+.5,f+.6,'glas'+(i+1));
  if(v.lauf!=null){k.eigen(1);[[-3,0],[1,3],[-1,6],[2,9]].forEach(([q,t])=>{const y=(t+i*2+v.lauf)%12;linie(g+q,g+q+1,17+y,18+y,f+.6,f+.65,'blase'+(i+1))});k.eigen(0)}});
 // Bogen von Deckel zu Deckel, am letzten die Entlueftung
 const oben=i=>HOCH[i]+9;o.s.forEach(([x,z],i)=>{const y=oben(i),n=o.s[i+1],s=o.luft;k.O();B.rund(x,z,3,HOCH[i]+2,HOCH[i]+3.4,'grauD',{type:'werk'});
  leitung(n?[[x,HOCH[i]+3,z],[x,y,z],[n[0],y,z],...(n[1]==z?[]:[[n[0],y,n[1]]])]:[[x,HOCH[i]+3,z],[x,y,z],[x+s*10,y,z],[x+s*10,y-6,z]],3.6,3,'grau','hell')});
 // Leitungen am Boden und hinauf zum Glas
 const y=4.6,steig=(i,z)=>{const g=o.s[i][0]+GX,f=vorn(o.s[i])+2.4;return[[g,y,f],[g,15,f]]};
 leitung([...o.roh.map(([x,z])=>[x,y,z]),...steig(0)],5.6,4.2,'rohrB','rohrBH');leitung([...steig(3).reverse(),...o.rein.map(([x,z])=>[x,y,z])],5.6,4.2,'rein','reinH');
 // Schelle an der Muendung: sie sitzt vor der Schnittflaeche des Rohrs
 for(const i of[0,3]){const g=o.s[i][0]+GX,f=vorn(o.s[i])+4.7;k.O();b(g-4,g+4,14.6,18.4,f,f+.4,'grau');linie(g-4,g+4,17.4,18.4,f+.4,f+.5,'hell')}
 H.flansch(...o.roh[0],G);H.flansch(...o.rein.at(-1),R,'reinD');
 // Schaltkasten in Petrol: Schlitze, kleine Lampe
 const[x0,x1,z0,z1]=o.k;k.O();b(x0,x1,2,18,z0,z1,'schrank');b(x0,x1,18,18.4,z0,z1,'schieferD');b(x0+2,x1-2,18.4,18.6,z0+2,z1-2,'schiefer');linie(x0,x1,17,18,z1,z1+.2,'hell');linie(x0,x1,2,4,z1,z1+.2,'tief');for(let q=6;q<16;q+=3)linie(x0+2,x0+15,q,q+1,z1,z1+.3,'tief');
 linie(x1-7,x1-3,10,15,z1,z1+.2,'tief');linie(x1-6,x1-4,11,14,z1+.2,z1+.3,'petrol');if(v.lauf!=null){k.eigen(1);linie(x1-6,x1-4,11,14,z1+.3,z1+.4,'saug');k.eigen(0)}};
// Flansch am Kraftwerk wie der blaue. Nach vorn und hinten verdeckt die Halterung das Rohr, dort traegt sie oben einen Streifen in seiner Farbe
const flansch=(k,R)=>{anschluss(k,R,'rein','reinH','reinD');const z={S:17,N:8}[R];if(z)bau(k,{W:1}).linie(12,20,12,12.1,z-1,z+1,'reinS')};
export function bilder(){const n='wasseraufbereitung',h=3;return[...DIRS.flatMap(R=>[{name:`${n}_${R}`,w:3,d:3,h,links:55,nurSchatten:1,build:k=>werk(k,R,{})},{name:`${n}_${R}`,w:3,d:3,h,links:55,noShadow:1,build:(k,v)=>werk(k,R,v),base:{},layers:[...Array(BILDER)].map((_,i)=>[`${n}_${R}_lauf_${i}`,{lauf:i},'eigen'])}]),
 ...DIRS.map(R=>({name:'reinwasseranschluss_'+R,w:1,d:1,h:1,links:20,noShadow:1,build:k=>flansch(k,R)}))]}
