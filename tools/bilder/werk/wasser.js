// Wasser, ENTWURF: Grundwasserpumpe, Uferpumpe und Druckstation 2 x 2 nach den Vorlagen well/02, water/01 und pump/01, dazu der Anschluss am Kraftwerk.
// Wasser ist ueberall blau. Ein oranges Handrad sitzt nur dort, wo es hinausgeht, wie an der Tiefpumpe. Die Flansche liegen, wo OilRules.Ports sie hat.
import {bau,DIRS,FARBEN as F,SHADER} from './bau.js';
export {SHADER};export const FARBEN={...F,rohrB:'#2f6fb0',rohrBD:'#1f4d82',rohrBH:'#7cc0e4',saug:'#8fd0d6',saugH:'#d6f3ef',petrol:'#3f8a90',petrolH:'#86cfc9',petrolD:'#2a5a61',see:'#23495c',seeH:'#4d8796',zifferblatt:'#efe6cf'},N=230;
const TAU=Math.PI*2,BILDER=6,UV={uv:()=>[0,1]};
export const helfer=(k,B)=>{const{b}=B;
 // Rohr am Boden durch diese Punkte, y = Hoehe der Mitte
 const rohr=(w,y=5,p='rohrB',h='rohrBH')=>{k.O();for(let i=0;i+1<w.length;i++){const[a,c]=[w[i],w[i+1]];B.balken([a[0],y,a[1]],[c[0],y,c[1]],6,4.6,p,'werk');const q=a[0]==c[0]?-1.2:0;B.balken([a[0]+q,y+4.6,a[1]],[c[0]+q,y+4.6,c[1]],q?.9:1.4,.4,h,'werk')}};
 const schelle=(x,z,quer)=>{k.O();quer?b(x-4.6,x+4.6,2,11,z-.8,z+.8,'hell'):b(x-1.6,x+1.6,2,11,z-4.2,z+4.2,'hell')};
 const flansch=(x,z,s,d='rohrBD')=>{k.O();if(s=='E'||s=='W'){const i=s=='E'?-1:1;b(Math.min(x,x+i*3.4),Math.max(x,x+i*3.4),1,11.5,z-4.4,z+4.4,'hell')}else{const i=s=='S'?-1:1;b(x-4.8,x+4.8,1,11,Math.min(z,z+i*1.6),Math.max(z,z+i*1.6),'hell');if(s=='S'){B.scheibe(x,5.6,3.6,z,z+.2,d);B.scheibe(x,5.6,2,z+.2,z+.4,'tief')}}};
 const handrad=(x,z,y=15)=>{k.O();b(x-.7,x+.7,8,y-2,z-.5,z+.5,'grauD');B.ring(x,y,4,2,z-.2,z+.5,'orange','cable',UV);B.scheibe(x,y,1.2,z-.2,z+.5,'gold','cable',UV)};
 // Motor: dunkler Kasten mit Rippen auf dem Dach und einem Luefter vorn
 const motor=(x0,x1,h,z0,z1,w=0)=>{k.O();b(x0,x1,2,h,z0,z1,'schieferD');for(let z=z0+1.5;z<z1-1;z+=3)B.linie(x0+.5,x1-.5,h,h+.5,z,z+1.2,'grau');B.linie(x0,x1,h-1,h,z1,z1+.2,'hell');B.luefter((x0+x1)/2,(h+2)/2,Math.min((x1-x0)/2,(h-2)/2)-1,z1,w)};
 return{rohr,schelle,flansch,handrad,motor}};
// ---- Grundwasserpumpe: Wasser geht vorn und hinten hinaus, deshalb ein Rohr gerade durch. s = Mitte des Bocks, m = Motor
const BRUNNEN={E:{weg:[[0,37.5],[64,37.5]],s:[22,20],m:[39,60,8,24],ab:[22,37.5]},W:{weg:[[0,12.5],[64,12.5]],s:[42,34],m:[5,26,24,40],ab:[42,12.5]},S:{weg:[[16,0],[16,50]],s:[42,22],m:[33,54,32,44],ab:[16,22]},N:{weg:[[48,0],[48,50]],s:[21,22],m:[9,30,32,44],ab:[48,22]}};
const brunnen=(k,R,v)=>{const o=BRUNNEN[R],B=bau(k,{W:2}),H=helfer(k,B),{b}=B,quer=R=='S'||R=='N';B.grund();const[sx,sz]=o.s,[a,c]=o.weg;
 // Bohrloch
 k.O();B.rund(sx,sz+2,10,2,3,'hell',{type:'werk'});B.rund(sx,sz+2,8.6,3,3.2,'tief',{type:'flat'});
 // Leitung durch, Flansche an beiden Enden, dazu der Steigrohrbogen
 H.rohr([a,c]);H.flansch(...a,quer?'N':'W');H.flansch(...c,quer?'S':'E');
 k.O();H.rohr([[sx,sz+2],o.ab],9);B.rund(sx,sz+2,3.4,2,15,'rohrB',{type:'werk'});B.rund(sx,sz+2,4,13,15,'hell',{type:'werk'});
 // Bock
 const py=40,bein=(q,zz,p)=>{k.O();for(const s of[-1,1]){B.strich([sx+s*11,2],[sx+s*2.4,py],q,zz-1,zz,p);if(p=='grau')B.strich([sx+s*11-.7,2],[sx+s*2.4-.7,py],1,zz,zz+.1,'hell')}b(sx-7.5,sx+7.5,16,18,zz-1,zz,p);b(sx-5,sx+5,27,29,zz-1,zz,p)};bein(2.6,sz-5,'grauD');
 // Seil mit goldenen Gliedern
 k.O();for(let y=16;y<36;y+=4)b(sx-.8,sx+.8,y,y+2.4,sz-.5,sz+.5,'gold');
 bein(3,sz+5,'grau');
 H.motor(o.m[0],o.m[1],17,o.m[2],o.m[3]);
 if(v.lauf!=null){k.eigen(1);B.rad(sx,py+2,8.6,sz+6.5,v.lauf*TAU/6/BILDER,6);k.eigen(0)}};
// ---- Uferpumpe: hinten ein Becken, in das das Saugrohr taucht, vorn hinaus. q = Becken, p = Pumpe, saug = Weg des Saugrohrs, weg = Leitung hinaus
const UFER={E:{q:[3,25,8,46],p:[32,50,18,31],saug:[[13,28],[34,28]],weg:[[46,37.5],[64,37.5]],hand:[56,35]},W:{q:[39,61,8,46],p:[14,32,22,35],saug:[[51,30],[30,30]],weg:[[18,12.5],[0,12.5]],hand:[7,14]},S:{q:[4,60,3,18],p:[35,55,24,37],saug:[[27,11],[27,29],[37,29]],weg:[[38,34],[16,34],[16,50]],hand:[16,37]},N:{q:[4,60,33,47],p:[14,34,12,25],saug:[[22,40],[22,24]],weg:[[32,20],[48,20],[48,0]],hand:[48,18]}};
const ufer=(k,R,v)=>{const o=UFER[R],B=bau(k,{W:2}),H=helfer(k,B),{b}=B;B.grund();const[x0,x1,z0,z1]=o.q;
 // Becken: heller Rand, dunkles Wasser mit Ringen um das Saugrohr
 k.O();b(x0-1.4,x1+1.4,2,3,z0-1.2,z1+1.2,'hell');k.O();b(x0,x1,3,3.2,z0,z1,'see','flat');for(let i=0;i<7;i++){const z=z0+2+(z1-z0-4)*((i*37%100)/100),x=x0+2+(x1-x0-11)*((i*61%100)/100);B.linie(x,x+4+i%3*2,3.2,3.3,z,z+.9,'seeH')}
 const a=o.saug[0];k.O();B.rund(a[0],a[1],6.5,3.3,3.4,'seeH',{type:'flat'});B.rund(a[0],a[1],5,3.4,3.5,'see',{type:'flat'});
 B.rund(a[0],a[1],3.2,3.5,16,'saug',{type:'werk'});H.rohr(o.saug,13,'saug','saugH');
 const w=o.weg,e=w.at(-1);H.rohr(w);H.flansch(...e,R);H.handrad(...o.hand);
 const[p0,p1,q0,q1]=o.p,mx=(p0+p1)/2;k.O();b(p0-2,p1+2,2,4,q0-1,q1+3,'grauD');b(p0,p1,4,22,q0,q1,'schieferD');for(let z=q0+1.5;z<q1-1;z+=3)B.linie(p0+.5,p1-.5,22,22.5,z,z+1.2,'grau');B.linie(p0,p1,21,22,q1,q1+.2,'hell');B.linie(p0+2,p1-2,2.4,3.6,q1+3,q1+3.2,'gold');
 if(v.lauf!=null){k.eigen(1);B.rad(mx,13,8.4,q1+1.6,v.lauf*TAU/6/BILDER,6);k.eigen(0)}};
// ---- Druckstation: gerade Leitung durch eine runde Pumpe, Manometer, kein Gitter. Handrad am Ausgang
const DRUCK={E:{weg:[[0,37.5],[64,37.5]],p:[30,41],hand:[54,35],mot:[22,40,8,26]},W:{weg:[[64,12.5],[0,12.5]],p:[34,18],hand:[9,14],mot:null},S:{weg:[[16,0],[16,50]],p:[16,27],hand:[16,41],mot:[30,56,14,27]},N:{weg:[[48,50],[48,0]],p:[48,27],hand:[48,12],mot:[8,34,14,27]}};
const druck=(k,R,v)=>{const o=DRUCK[R],B=bau(k,{W:2}),H=helfer(k,B),{b}=B,quer=R=='S'||R=='N';B.grund();const[a,c]=o.weg,[px,pz]=o.p,G={E:'W',W:'E',S:'N',N:'S'}[R];
 H.rohr([a,c]);H.flansch(...a,G);H.flansch(...c,R);
 if(quer){H.schelle(px,pz-15,1);H.schelle(px,pz+15,1)}else{H.schelle(px-17,a[1]);H.schelle(px+17,a[1])}
 H.handrad(...o.hand);
 // Elektromotor in Petrol: liegende Trommel hinter oder neben der Pumpe
 const tonne=(x0,x1,z0,z1,h)=>{k.O();b(x0+1,x1-1,2,4,z0+2,z1,'grauD');b(x0,x1,4,h,z0,z1,'petrolD');b(x0+1,x1-1,h,h+1.6,z0+2,z1-2,'petrol');for(let x=x0+3;x<x1-2;x+=4)B.linie(x,x+1.4,5,h-1,z1,z1+.2,'petrol');B.linie(x0,x1,h-1,h,z1,z1+.3,'petrolH');k.O();b((x0+x1)/2-5,(x0+x1)/2+5,h+1.6,h+5,(z0+z1)/2-3,(z0+z1)/2+3,'petrol')};
 if(o.mot)tonne(...o.mot,quer?15:20);
 else{k.O();B.linie(0,0,0,0,0,0,'petrol')}
 if(R=='W')tonne(22,46,24,38,14);
 // Pumpe: Sockel, dunkles Gehaeuse, petrolfarbener Ring mit Schrauben, blaues Inneres
 const r=quer?10.5:11.5,y=13;k.O();b(px-9,px+9,2,5,pz-3,pz+2.5,'grauD');B.scheibe(px,y,r+.9,pz-3,pz,'tief');B.ring(px,y,r,r-3.2,pz,pz+1,'petrol');B.ring(px,y,r-.2,r-1.1,pz+1,pz+1.1,'petrolH');B.scheibe(px,y,r-3,pz,pz+.2,'rohrBD');B.ring(px,y,r-3.4,r-4.4,pz+.2,pz+.4,'rohrB');
 for(let i=0;i<8;i++){const w=(i+.5)*TAU/8;B.scheibe(px+Math.cos(w)*(r-1.9),y+Math.sin(w)*(r-1.9),.75,pz+1,pz+1.3,'creme')}
 // Manometer
 const my=33;k.O();b(px-.9,px+.9,y+r,my-5,pz-1,pz,'grau');k.O();B.scheibe(px,my,6.6,pz-.8,pz+.2,'grauD');B.scheibe(px,my,5.4,pz+.2,pz+.4,'zifferblatt','cable',UV);
 for(let i=0;i<=4;i++){const w=TAU*(.62-.31*i/2);B.scheibe(px+Math.cos(w)*4.1,my+Math.sin(w)*4.1,.55,pz+.4,pz+.5,i>3?'orange':'petrolD','cable',UV)}
 if(v.druck!=null){k.eigen(1);const w=TAU*(.62-.31*v.druck/2);k.O();B.strich([px-Math.cos(w)*1.2,my-Math.sin(w)*1.2],[px+Math.cos(w)*3.8,my+Math.sin(w)*3.8],1.3,pz+.5,pz+.8,'tief','cable',UV);k.eigen(0)}
 if(v.lauf!=null){k.eigen(1);k.O();for(let i=0;i<4;i++){const w=v.lauf*TAU/4/BILDER+i*TAU/4,q=(a,l)=>[px+Math.cos(w+a)*l,y+Math.sin(w+a)*l];B.vieleck([q(-.2,1.4),q(-.5,r-4.9),q(.35,r-5.6),q(.9,1.8)],pz+.5,pz+.8,'hell')}B.scheibe(px,y,1.9,pz+.8,pz+1.2,'orange');B.scheibe(px,y,.9,pz+1.2,pz+1.4,'gold');k.eigen(0)}};
// ---- Anschluss am Rand eines Kraftwerks, ein Feld gross
export const anschluss=(k,R,p='rohrB',h='rohrBH',d='rohrBD')=>{const B=bau(k,{W:1}),H=helfer(k,B),e={E:[32,12.5],W:[0,12.5],S:[16,25],N:[16,0]}[R],i={E:[22,12.5],W:[10,12.5],S:[16,17],N:[16,8]}[R];H.rohr([i,e],5,p,h);k.O();R=='E'||R=='W'?B.b(i[0]-2.4,i[0]+2.4,1,12,7,18,'grauD'):B.b(10,22,1,12,i[1]-2,i[1]+2,'grauD');H.flansch(...e,R,d)};
const satz=(n,h,bild,mehr=[])=>DIRS.flatMap(R=>[{name:`${n}_${R}`,w:2,d:2,h,links:55,nurSchatten:1,build:k=>bild(k,R,{lauf:0,druck:2})},{name:`${n}_${R}`,w:2,d:2,h,links:55,noShadow:1,build:(k,v)=>bild(k,R,v),base:{},layers:[...Array(BILDER)].map((_,i)=>[`${n}_${R}_lauf_${i}`,{lauf:i},'eigen']).concat(mehr.map(([q,v])=>[`${n}_${R}_${q}`,v,'eigen']))}]);
export function bilder(){return[...satz('grundwasserpumpe',3,brunnen),...satz('uferpumpe',2,ufer),...satz('druckstation',3,druck,[0,1,2,3,4].map(i=>[`druck_${i+1}`,{druck:i}])),...DIRS.map(R=>({name:'wasseranschluss_'+R,w:1,d:1,h:1,links:20,noShadow:1,build:k=>anschluss(k,R)}))]}
