// Wahrzeichen der Staedte. rechenturm_{1-14}: Funkturm auf dem Dach der ersten Rechenhalle, je Level ab dem zweiten ein Stockwerk.
// Dieselbe Sprache wie das Labor (stahlgrauer Rundturm, blaues Glas, tuerkises Licht), denn die Stadt macht die Labore schneller. rechenturm_{n}_licht liegt darueber, solange der Vorteil wirkt.
import {bau,FARBEN as F,SHADER} from './bau.js';
export {SHADER};export const FARBEN={...F,glas:'#45689a',glasD:'#2b4763',glasH:'#86c9da',cyan:'#5fdcf0',cyanH:'#c8f6f7'},N=300;
export const STOCK=7,STOCKWERKE=14;
const turm=n=>(k,v)=>{const B=bau(k,{W:1}),{b,linie,rund}=B,x=16,z=14,R=5.5,H=4+STOCK*n,an=v.licht,werk={type:'werk'};
 const vorn=z+R*.62; // Vorderkante des Schafts
 k.O();b(x-8,x+8,0,3,z-6,z+6,'grauD');b(x-7,x+7,3,3.3,z-5,z+5,'grau');
 k.O();rund(x,z,R,3,H,'blechN',{naht:STOCK});
 for(let i=0;i<n;i++){const y=4+STOCK*i;rund(x,z,R+.6,y+STOCK-1.2,y+STOCK,'grauD',werk);linie(x-1,x+1,y+1,y+5,vorn+.1,vorn+.3,'glasD');if(an){k.eigen(1);linie(x-1,x+1,y+1,y+5,vorn+.4,vorn+.5,'cyan');k.eigen(0)}}
 // Kanzel aus blauem Glas, darueber Deckel und Antenne
 k.O();rund(x,z,R+2.5,H,H+2,'grau',werk);rund(x,z,R+1.8,H+2,H+7,'glas',werk);linie(x-5,x-3,H+3,H+6,z+(R+1.8)*.62+.1,z+(R+1.8)*.62+.3,'glasH');rund(x,z,R+2.5,H+7,H+8.5,'grau',werk);rund(x,z,R-.5,H+8.5,H+8.7,'grauD',werk);
 linie(x-.5,x+.5,H+8.7,H+17,z,z+.2,'hell');
 if(an){const q=z+(R+1.8)*.62;k.eigen(1);linie(x-6.5,x+6.5,H+3.5,H+4.5,q+.4,q+.5,'cyan');linie(x-4,x+4,H+4.5,H+5.5,q+.4,q+.5,'glasH');linie(x-1,x+1,H+17,H+19,z,z+.3,'cyanH');k.eigen(0)}};
export const bilder=()=>[...Array(STOCKWERKE)].map((_,i)=>({name:`rechenturm_${i+1}`,w:1,d:1,h:6.5,ext:7,links:60,build:turm(i+1),layers:[[`rechenturm_${i+1}_licht`,{licht:1},'eigen']]}));
