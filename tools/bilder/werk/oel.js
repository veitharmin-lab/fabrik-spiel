// Tiefpumpe 2 x 2 nach den Vorlagen oil/01 bis 03: oranger Balken auf einem Stahlbock, hinten das Schwungrad mit orangem Kern, vorn der Kopf ueber dem Bohrloch.
// Der Flansch liegt, wo er immer lag: Osten rechts unten, Sueden unten links, Westen links oben, Norden oben rechts.
import {bau,DIRS,FARBEN as F,SHADER} from './bau.js';
export {SHADER};export const FARBEN={...F,rohrD:'#5b676c',rohrH:'#8f9c9e',oelfleck:'#3b2f26'},N=230;
const TAU=Math.PI*2,BILDER=8;
const ORT={E:{m:true,z:25,loch:[9,31],weg:[[9,37.5],[0,37.5]]},S:{m:false,z:25,loch:[10,31],weg:[[16,38],[16,50]]},W:{m:false,z:31,loch:[9,35],weg:[[5,26],[5,12.5],[0,12.5]]},N:{m:true,z:31,loch:[9,36],weg:[[4,30],[4,10],[16,10],[16,0]]}};
const pumpe=(k,R,v)=>{const o=ORT[R],B=bau(k,{W:2,m:o.m}),{b,linie}=B,z=o.z;B.grund();
 // Oelfleck und Bohrloch
 const[lx,lz]=o.loch;k.O();B.rund(lx+1,lz+1,7.5,2,2.1,'oelfleck',{type:'flat'});
 // Leitung zum Flansch mit orangem Handrad
 const w=o.weg,rohr=(a,c)=>{B.balken([a[0],5,a[1]],[c[0],5,c[1]],5,4,'rohrD','werk');B.balken([a[0],9,a[1]],[c[0],9,c[1]],1.4,.4,'rohrH','werk')};k.O();rohr([lx,lz],w[0]);for(let i=0;i<w.length-1;i++)rohr(w[i],w[i+1]);
 {const[e,d]=[w.at(-1),w.at(-2)],ix=Math.sign(d[0]-e[0]),iz=Math.sign(d[1]-e[1]);k.O();if(ix)b(Math.min(e[0],e[0]+ix*2),Math.max(e[0],e[0]+ix*2),1,10.5,e[1]-4,e[1]+4,'hell');else{b(e[0]-4.5,e[0]+4.5,1,10.5,Math.min(e[1],e[1]+iz*1.6),Math.max(e[1],e[1]+iz*1.6),'hell');if(iz<0){B.scheibe(e[0],5.5,3.4,e[1],e[1]+.2,'grauD');B.scheibe(e[0],5.5,1.8,e[1]+.2,e[1]+.4,'tief')}}}
 k.O();B.rund(lx,lz,3.6,2,9,'grauD',{type:'werk'});B.rund(lx,lz,4.2,9,10.5,'hell',{type:'werk'});B.rund(lx,lz,2.4,10.5,10.6,'tief',{type:'flat'});
 const[hx,hz]=w[0];k.O();b(hx-.7,hx+.7,8,13,hz-.5,hz+.5,'grauD');B.ring(hx,15,4,2,hz-.2,hz+.5,'orange','cable',{uv:()=>[0,1]});B.scheibe(hx,15,1.2,hz-.2,hz+.5,'gold','cable',{uv:()=>[0,1]});
 // Schlitten
 k.O();b(15,61,2,5,z-8,z+5,'grauD');linie(15,61,4,5,z+5,z+5.2,'hell');for(let x=18;x<60;x+=5)linie(x,x+1,2.6,3.6,z+5,z+5.2,'tief');
 // Bock: vier Beine zum Lager
 const px=32,py=35,bein=(q,zz,p)=>{k.O();for(const s of[-1,1]){B.strich([px+s*10,5],[px+s*1.4,py],q,zz-1,zz,p);if(p=='grau')B.strich([px+s*10-.7,5],[px+s*1.4-.7,py],1,zz,zz+.1,'hell')}b(px-7,px+7,13,15,zz-1,zz,p)};bein(3,z-6,'grauD');bein(3.4,z+3,'grau');
 if(v.nick!=null){k.eigen(1);const f=(v.nick||0)*TAU/BILDER,rx=51,ry=15,kx=rx+4.6*Math.cos(f),ky=ry+4.6*Math.sin(f),hinten=18,th=-Math.asin(4.6*Math.sin(f)/hinten)+.03; // Kurbel hoch = Kopf runter
 const C=Math.cos(th),Q=Math.sin(th),d=(u,h)=>[px-u*C+h*Q*-1*-1,py+u*Q+h*C]; // u nach vorn zum Kopf
 // Schwungrad hinter dem Balken
 B.rad(rx,ry,9.4,z-3,-f,6);
 // Stange vom Balken zur Kurbel
 k.O();B.strich([kx,ky],d(-hinten,0),2.6,z-1,z,'hell');
 // Balken
 k.O();B.vieleck([d(21,-2.4),d(21,2.2),d(-hinten-2,2.6),d(-hinten-2,-2.6)],z-1,z+1.4,'orange');B.vieleck([d(21,1.0),d(21,2.2),d(-hinten-2,2.6),d(-hinten-2,1.4)],z+1.4,z+1.5,'gold');B.vieleck([d(21,-2.4),d(21,-1.2),d(-hinten-2,-1.2),d(-hinten-2,-2.6)],z+1.4,z+1.5,'orangeD');
 // Kopf
 k.O();B.vieleck([d(18,3),d(23,6.2),d(27,2),d(27.4,-8),d(21.5,-9),d(18,-3.4)],z-1.4,z+2,'orange');B.vieleck([d(23,6.2),d(27,2),d(27.4,-8),d(26,-8.2),d(25.6,1.6),d(22.6,4.6)],z+2,z+2.1,'gold');
 // Seil und Stange ins Bohrloch
 {const s=d(26.4,-7.5);k.O();B.strich([lx,9],[lx+(s[0]-lx)*.2,s[1]],1.5,z+1,z+1.6,'hell')}
 k.eigen(0)}
 // Lager vor dem Balken
 k.O();B.scheibe(px,py,4,z+2.4,z+3.4,'hell');B.scheibe(px,py,1.9,z+3.4,z+3.6,'tief');
 // Motor vor dem Rad: ziegelroter Kasten mit Schlitzen
 k.O();b(44,61,2,11,z+2,z+9,'grauD');b(44.5,60.5,11,11.4,z+2.5,z+8.5,'grau');for(const y of[3,5.6,8.2])linie(46,59,y,y+1.5,z+9,z+9.2,'ziegel')};
export function bilder(){return DIRS.flatMap(R=>[{name:'tiefpumpe_'+R,w:2,d:2,h:3,links:55,nurSchatten:1,build:k=>pumpe(k,R,{nick:0})},{name:'tiefpumpe_'+R,w:2,d:2,h:3,links:55,noShadow:1,build:(k,v)=>pumpe(k,R,v),base:{},layers:[...Array(BILDER)].map((_,i)=>[`tiefpumpe_${R}_nick_${i}`,{nick:i},'eigen'])}])}
