// Labor 3 x 3 nach der Vorlage support/01: petrolfarbenes Haus, blaue Glaskuppel, zwei Antennentuerme. labor_licht liegt darueber, solange geforscht wird
import {bau,FARBEN as F,SHADER} from './bau.js';
export {SHADER};export const FARBEN={...F,glas:'#45689a',glasD:'#2b4763',glasH:'#86c9da',cyan:'#5fdcf0',cyanH:'#c8f6f7'},N=280;
const flach={uv:()=>[0,1]};
const labor=(k,v)=>{const B=bau(k,{W:3}),{b,linie}=B,an=v.licht,H=17,x0=9,x1=87,z0=18,z1=60;B.grund();
 const V=18,cx=48,zc=40,y0=H+2.6,bild=(pts,pal,t=0,ty='cable')=>B.vieleck(pts.map(([x,y])=>[x,y+V]),zc+V+t,zc+V+t+.1,pal,ty,ty=='cable'?flach:{}); // im Bild an gleicher Stelle, nur vor dem Dach
 const kuppel=(r,h,q,n=40)=>[...Array(n)].map((_,i)=>{const a=i*2*Math.PI/n,s=Math.sin(a);return[cx+r*Math.cos(a),y0+s*(s>0?h:q)]});
 const ellipse=(ra,rb,y,n=40)=>[...Array(n)].map((_,i)=>{const a=i*2*Math.PI/n;return[cx+ra*Math.cos(a),y+rb*Math.sin(a)]});
 // Tuerme hinten, mit Ring und Antenne
 for(const x of[17,79]){k.O();B.rund(x,z0+2,7,0,43,'blechN',{naht:10});B.rund(x,z0+2,7.3,37,41,x<48?'glasH':'orange');B.rund(x,z0+2,8,43,45.5,'grauD');B.rund(x,z0+2,5.4,45.5,45.7,'tief',{type:'werk'});linie(x-1.5,x+.5,28,35,z0+6.4,z0+6.6,'glasD');k.O();linie(x-.5,x+.5,45,57,z0+2,z0+2.5,'hell');linie(x-1.5,x+1.5,57,59,z0+2,z0+2.5,an?'cyan':'glas')
  if(an){k.eigen(1);linie(x-1.5,x+.5,28,35,z0+6.7,z0+6.9,'cyan');linie(x-1.5,x+1.5,57,59,z0+2.5,z0+2.7,'cyanH');k.eigen(0)}}
 B.halle(x0,x1,z0,z1,H,{wand:'gruen'});
 // Fensterband und Eingang
 b(x0+4,x1-4,7.5,13.5,z1,z1+.2,'tief');for(let i=0;i<9;i++)if(i<3||i>5)linie(x0+7+i*7.4,x0+12+i*7.4,9,12,z1+.2,z1+.3,'glasD');linie(x0+1,x1-1,2,3,z1,z1+.2,'gruenD');
 k.O();b(37,59,0,13,z1-2,z1+7,'grauD');b(36,60,13,15,z1-3,z1+8,'grau');linie(37,59,12,13,z1+7,z1+7.2,'hell');b(43,53,1,11,z1+7,z1+7.2,'tief');linie(47,49,2,10,z1+7.2,z1+7.3,'glasD');
 if(an){k.eigen(1);for(let i=0;i<9;i++)if(i<3||i>5)linie(x0+7+i*7.4,x0+12+i*7.4,9,12,z1+.4,z1+.5,'glasH');linie(47,49,2,10,z1+7.4,z1+7.5,'cyan');k.eigen(0)}
 // Kuppel: Fassung, Glas mit hellen Rippen, innen das Licht
 k.O();bild(ellipse(26,12,y0),'hell',0,'werk');k.O();bild(ellipse(24.6,11,y0),'grauD',.2);
 k.O();bild(kuppel(21,27,9),'glasD',.4,'werk');bild(kuppel(19,25,7.6),'glas',.6);
 bild([[cx-13,y0+14],[cx-10,y0+18],[cx-6,y0+20.5],[cx-8,y0+16],[cx-10,y0+12]],'glasH',.8);
 const rippe=(q,pal,t)=>{const L=[];for(let i=0;i<=16;i++){const a=Math.PI*i/16;L.push([cx+19*q*Math.sin(a+.0),y0-7+ (25+7)*(1-Math.cos(a))/2])}for(let i=0;i<16;i++)B.strich([L[i][0],L[i][1]+V],[L[i+1][0],L[i+1][1]+V],1,zc+V+t,zc+V+t+.1,pal,'cable',flach)};for(const q of[-.55,.55])rippe(q,'glasH',.7);
 // zwei Ringe um die Kuppel
 const ringe=(pal,t)=>{for(const[ra,rb,y]of[[20.6,8.4,y0+5]]){const E=ellipse(ra,rb,y);for(let i=20;i<40;i++){const c=E[(i+1)%40];B.strich([E[i][0],E[i][1]+V],[c[0],c[1]+V],1.2,zc+V+t,zc+V+t+.1,pal,'cable',flach)}}};ringe('glasH',.9);
 if(an){k.eigen(1);bild([[cx-3,y0-5],[cx+3,y0-5],[cx+3,y0+15],[cx-3,y0+15]],'cyan',1);bild([[cx-1.5,y0-4],[cx+1.5,y0-4],[cx+1.5,y0+14],[cx-1.5,y0+14]],'cyanH',1.2);ringe('cyan',1.3);const E=ellipse(14,4.6,y0-3.4);bild(E,'glasH',.95);k.eigen(0)}};
export const bilder=()=>[{name:'labor',w:3,d:3,h:3,ext:5.4,links:50,build:labor,layers:[['labor_licht',{licht:1},'eigen']]}];
