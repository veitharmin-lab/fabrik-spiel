// Kohlekraftwerk 3 x 3, vier Richtungen, sechs Ausbaustufen. Sockel, Kohleeingang, Haus, Schornstein, Stromschiene und Isolatoren stehen in jeder Stufe gleich, dahinter und daneben waechst die Technik.
// Lagen im Spiel: kraftwerk_{R}_{Stufe}, kraftwerk_{R}_vorrat_{1-4} (gilt fuer alle Stufen), kraftwerk_{R}_{Stufe}_last_{0-3}
// Masse hier in Bildpunkten: x nach rechts, y hoch, z nach unten. Auf dem Schirm liegt ein Punkt bei (x, z - y).
import * as THREE from 'three';
import {PAL} from './scene.js';import {DIRS,DX,DZ} from './teile.js';
export const N=280; // Kantenlaenge der Zeichenflaeche
export const FARBEN={wand:'#a04c31',giebel:'#8a4230',dachL:'#566a72',dachR:'#465860',fluegel:'#516268',turm:'#a7b0a5',mulde:'#222b33',boden:'#4a585d',glut0:'#6e2a1c',glut1:'#b23f1b',glut2:'#ee7a22',glut3:'#ffb63e',glut4:'#ffef96',schein2:'#7d6a53',schein3:'#9a7448',bunker:'#748682',innen:'#3b484e',kasten:'#7c8d89',blechN:'#7f908c'};
const nr=n=>(PAL.length+Object.keys(FARBEN).indexOf(n))+'.';
// eigen1: runde Waende in klaren senkrechten Streifen, Licht von links. uv.y = Abstand der dunklen Naehte
// eigen2: Ziegel, Dach, Luefterrad. Beide laufen danach als ruhige Flaeche 'werk' weiter
export const SHADER=`
if(t==21){float a=ii.z;vec3 H=vec3(.902,.859,.729),D=vec3(.106,.157,.176);if(n.y<.6){
 if(abs(ii.x-${nr('turm')})<.5){vec3 g=vec3(.478,.541,.557);c=a<-.84?mix(g,D,.55):a<-.58?g:a<-.34?c:a<.02?H:a<.34?c:a<.62?g:a<.86?mix(g,D,.45):mix(g,D,.7);}
 else c=a<-.80?mix(c,D,.25):a<-.36?mix(c,H,.52):a<.30?c:a<.70?mix(c,D,.38):mix(c,D,.60);
 if(ii.w>0.&&mod(floor(p.y*20.+.5),ii.w)<.5)c=mix(c,D,.45);
 nn.xyz=vec3(0.,0.,1.);}ii.y=20.;}
if(t==22){vec2 q=floor(vec2(p.x*32.,p.y*20.));
 if(abs(ii.x-${nr('wand')})<.5){float r=floor(q.y/4.);if(mod(q.y,4.)<.5)c*=.84;else if(mod(q.x+r*5.,10.)<.5)c*=.88;}
 else if(abs(ii.x-${nr('fluegel')})<.5){vec2 f=ii.zw;float R=length(f);vec3 D=vec3(.106,.157,.176),G=vec3(.478,.541,.557);c=D;if(R>3.7&&R<5.)c=vec3(.655,.69,.647);else if(R<3.7&&abs(abs(f.x)-abs(f.y))<.8)c=G;if(max(abs(f.x),abs(f.y))<1.5)c=vec3(.812,.404,.184);}
 else {float a=floor(abs(ii.z)),b=floor(p.z*25.);if(mod(a,5.)<.5)c*=.80;else if(mod(b+floor(a/5.)*3.,6.)<.5)c*=.88;}
 ii.y=20.;}
`;
const W2=18.5,H=22,G=11,UK=2; // halbe Hausbreite, Wandhoehe, Giebelhoehe, Oberkante Sockel
// Haus: Mitte cx, Vorderwand zv, Tiefe d. sch: Mitte des Schornsteins
export const ORT={E:{cx:53.5,zv:67,d:22,sch:[61,39]},W:{cx:53.5,zv:67,d:22,sch:[61,39]},S:{cx:33.5,zv:57,d:24,sch:[41,28.5]},N:{cx:32.5,zv:43,d:17,sch:[37.5,21.5]}};
const FL=.62,SH=62,SR=5.2; // Hoehe und Radius des Schornsteins

export function bilder(){const L=[];let spiegel=false;
 const sx=x=>spiegel?96-x:x;
 const b=(k,x0,x1,y0,y1,z0,z1,pal,type='werk',o={})=>{const a=sx(x0),c=sx(x1);k.box((a+c)/64,y0/20,(z0+z1)/50,Math.abs(c-a)/32,(y1-y0)/20,(z1-z0)/25,pal,type,o)};
 // Runde Teile sind in der Tiefe gestaucht (FL), dann wirken Deckel und Muendungen flach wie in den Vorlagen. uv.x = Lage am Umfang, -1 links bis 1 rechts
 const dreh=(k,g,x,y,z,pal,type='eigen1',naht=0)=>{g.scale(1,1,FL);const X=sx(x)/32,Q=z/25;g.translate(X,y/20,Q);k.add(g,pal,type,{uv:(p,i)=>{const a=p.getX(i)-X,c=(p.getZ(i)-Q)/FL;return[a/Math.max(1e-4,Math.hypot(a,c)),naht]}})};
 const rund=(k,x,z,r,y0,y1,pal,o={})=>dreh(k,new THREE.CylinderGeometry((o.r1??r)/32,r/32,(y1-y0)/20,40),x,(y0+y1)/2,z,pal,o.type,o.naht);
 // duenne Linie ohne dunkle Aussenkante
 const linie=(k,x0,x1,y0,y1,z0,z1,pal)=>b(k,x0,x1,y0,y1,z0,z1,pal,'cable',{uv:()=>[0,1]});
 const vieleck=(k,pts,z0,z1,pal,type='werk',o={})=>{const s=new THREE.Shape(pts.map(p=>new THREE.Vector2(p[0]/32,p[1]/20)));const g=new THREE.ExtrudeGeometry(s,{depth:(z1-z0)/25,bevelEnabled:false});g.translate(0,0,z0/25);k.add(g,pal,type,o)};

 // ---- Kohleeingang: Lage und Form wie seit der ersten Version, Einheit Felder
 const backen=(k,d,cx,cz)=>{const i=[-DX[d],-DZ[d]];k.O();for(const s of[-1,1]){const p=(al,ac)=>[cx+i[0]*al+i[1]*ac,cz+i[1]*al+i[0]*ac];const a=p(.5,.46*s),c=p(.17,.3*s);k.beam([a[0],.2,a[1]],[c[0],.3,c[1]],.12,.34,'hell','werk')}
  const q=(al,ac)=>[cx+i[0]*al+i[1]*ac,.17-(.5-al)*.12,cz+i[1]*al+i[0]*ac];k.quad(q(.5,-.4),q(.5,.4),q(.17,.28),q(.17,-.28),'tief','flat')};
 // flach: nach Sueden verdeckt die Vorderwand den Boden, deshalb liegt dort schon wenig Kohle hoeher
 const bunker=(k,v,x,z,w,D,h,flach)=>{const t=.11;k.O();for(const s of[-1,1]){k.box(x+s*(w/2-t/2),.06,z,t,h,D,'bunker','werk');k.box(x,.06,z+s*(D/2-t/2),w,h,t,'bunker','werk')}
  for(const s of[-1,1]){k.box(x+s*(w/2-t-.01),.08,z,.02,h-.08,D-2*t,'innen','werk');k.box(x,.08,z-D/2+t+.01,w-2*t,h-.08,.02,'innen','werk')}
  k.quad([x-w/2+t,.1,z-D/2+t],[x+w/2-t,.1,z-D/2+t],[x+w/2-t,.1,z+D/2-t],[x-w/2+t,.1,z+D/2-t],'boden','werk');
  if(v.voll){k.eigen(1);k.seed(9);const n=[0,46,90,130,170][v.voll],lv=(flach?[0,.21,.27,.34,.42]:[0,.1,.2,.3,.42])[v.voll],br=flach?1:[0,.66,.86,1,1][v.voll];for(let i=0;i<n;i++){k.O();k.lump(x+k.rr(-1,1)*br*(w/2-t-.05),lv+k.rr(-.03,.05),z+k.rr(-1,1)*br*(D/2-t-.05),k.rr(.07,.11),{pal:k.rr(0,1)<.78?'kohle':'kohleL',type:'coal'})}k.eigen(0)}};
 // Schraegfoerderer vom Bunker zum Haus
 const steig=(k,a,c,w=.4)=>{k.O();k.beam(a,c,w,.08,'gummi','werk');const dx=c[0]-a[0],dy=c[1]-a[1],dz=c[2]-a[2],l=Math.hypot(dx,dz),nx=-dz/l*w*.52,nz=dx/l*w*.52;for(let t=.08;t<1;t+=.14/l){const p=[a[0]+dx*t,a[1]+dy*t+.045,a[2]+dz*t];k.beam([p[0]-nx*.85,p[1],p[2]-nz*.85],[p[0]+nx*.85,p[1],p[2]+nz*.85],.045,.02,'rille','werk')}for(const s of[-1,1])k.beam([a[0]+nx*s,a[1]+.08,a[2]+nz*s],[c[0]+nx*s,c[1]+.08,c[2]+nz*s],.07,.14,'hell','werk')};
 const isolator=(k,x,z)=>{k.O();k.box(x,0,z,.26,.16,.26,'grauD','werk');const X=sx(x*32),Q=z*25;rund(k,X,Q,1.6,3,14,'tief',{type:'werk'});for(const[r,y]of[[4.4,6.4],[4.1,9.2],[3.6,12]])rund(k,X,Q,r,y,y+1.1,'isolator',{type:'werk'});rund(k,X,Q,2.1,13.3,15,'orange',{type:'werk'})};

 // ---- Kern
 const GLUT=[null,[['glut0',0,2]],[['glut1',0,3],['glut2',0,2]],[['glut1',0,8],['glut2',0,6],['glut3',0,3]],[['glut2',0,12],['glut3',0,10],['glut4',0,6]]];
 const haus=(k,R,v)=>{const{cx,zv,d}=ORT[R],c=sx(cx),l=v.last??-1,hell=l>0;const m=spiegel;spiegel=false;k.O();
  b(k,c-W2,c+W2,0,UK+H,zv-d,zv,'wand','eigen2');
  const f=(u0,u1,y0,y1,pal,type='werk',q=.3)=>b(k,c+u0,c+u1,UK+y0,UK+y1,zv-.1,zv+q,pal,type,{same:1});
  f(-W2,W2,0,2,'ziegelD');
  // Tor mit Feuerrost: 4 Schlitze zu 2 Punkten, dunkle Staebe dazwischen
  f(-8.5,8.5,0,16,'grau');f(-8.5,8.5,15,16,'hell','werk',.35);f(-7.5,7.5,0,14,'tief','werk',.35);
  for(let i=0;i<4;i++){const u=-5.5+i*3,h=i==1||i==2?1:0;f(u,u+2,1,13,'mulde','werk',.4);let q=.45;for(const[p,y0,y1]of GLUT[l+1]||[])f(u,u+2,1+y0,Math.min(13,1+y1+(y1<12?h:0)),p,'fire',q+=.05)}
  // Fenster: je drei kleine Scheiben uebereinander
  for(const s of[-1,1]){const u=s*13.5;f(u-2.5,u+2.5,3,17,'tief','werk',.35);for(let i=0;i<3;i++)f(u-1.5,u+1.5,4+i*4,7+i*4+(i==2?1:0),hell?(i?'licht1':'licht2'):'schieferD',hell?'win':'werk',.4)}
  // Giebel mit rundem Fenster und goldener Kante
  vieleck(k,[[c-W2,UK+H],[c+W2,UK+H],[c,UK+H+G]],zv-d,zv,'giebel');f(-W2,W2,H-1,H,'tief','werk',.5);
  const rf=(r,pal,type,q)=>k.cyl(c/32,(UK+H+4)/20,(zv+q)/25,r/32,r/32,.01,pal,type,{rx:Math.PI/2,seg:20,same:1});
  f(-2.5,2.5,1.5+H,6.5+H,'grau','werk',.4);f(-1.5,1.5,.5+H,7.5+H,'grau','werk',.4);f(-1.5,1.5,2+H,6+H,'tief','werk',.5);f(-1.5,1.5,3+H,5+H,hell?'licht1':'schieferD',hell?'win':'werk',.6);
  // Dach: links heller, rechts dunkler
  const e=W2+2,yE=UK+H-1.2,yF=UK+H+G+1;for(const s of[-1,1]){const P=[[c+s*e,yE],[c,yF],[c,yF+2],[c+s*e,yE+2]];vieleck(k,s<0?P:P.slice().reverse(),zv-d-1,zv+1,s<0?'dachL':'dachR','eigen2',{uv:(p,i)=>[p.getX(i)*32-c,0]});
   const Q=[[c+s*e,yE-.6],[c,yF-.6],[c,yF+2.2],[c+s*e,yE+2.2]];vieleck(k,s<0?Q:Q.slice().reverse(),zv+1,zv+1.8,'gold')}
  b(k,c-1,c+1,yF+1,yF+2.4,zv-d-1,zv+1,'hell');
  if(l>1)b(k,c-7.5,c+7.5,UK,UK+.3,zv,zv+(l>2?4:3),l>2?'schein3':'schein2','cable',{uv:()=>[0,1]});
  spiegel=m};
 const schornstein=(k,R,s)=>{const[x,z]=ORT[R].sch;k.O();let y=0;const st=[[14,'hell'],[22,'orange'],[30,'hell'],[38,'orange'],[46,'hell'],[53,'orange'],[SH-3,'hell']];for(const[t,p]of st){rund(k,x,z,SR,y,t,p);y=t}
  rund(k,x,z,SR+1.4,SH-3,SH,'grauD');rund(k,x,z,SR-.2,SH,SH+.1,'tief',{type:'flat'});if(s>=4)buehne(k,x,z,SR,45)};
 // Stromschiene: dunkler Kasten auf dem Sockel, oben die Schiene
 const SCH=['gummi','gummi','orangeD','orange','gold'],KERN=[null,null,null,'gold','creme'];
 const schiene=(k,v,stuecke)=>{const l=(v.last??-1)+1;k.O();for(const[x0,x1,z0,z1]of stuecke)b(k,x0,x1,0,4,z0,z1,'grauD','werk');for(const[x0,x1,z0,z1]of stuecke){const q=x1-x0>z1-z0;linie(k,x0+1,x1-1,4,4.1,z0+1,z1-1,SCH[l]);if(KERN[l])q?linie(k,x0+1,x1-1,4.1,4.2,z0+1,z0+2,KERN[l]):linie(k,x0+1,x0+2,4.1,4.2,z0+1,z1-1,KERN[l])}};

 // ---- Technik der Stufen
 const deckel=(k,x,z,r,y,pal='grau')=>{rund(k,x,z,r+.5,y-.5,y+2,pal,{type:'werk'});rund(k,x,z,r-1.5,y+2,y+2.2,'grauD',{type:'werk'});if(r>5)rund(k,x,z,1.8,y+2.2,y+3,'tief',{type:'werk'})};
 const tank=(k,x,z,r,y1,o={})=>{k.O();const B=o.band;rund(k,x,z,r,0,y1,o.pal||'blechN',{naht:o.naht??9});if(B)rund(k,x,z,r+.25,y1-7,y1-2,B);deckel(k,x,z,r,y1,o.deckel)};
 const luefter=(k,x0,x1,z0,z1,y1,rad,pal='kasten')=>{k.O();b(k,x0,x1,0,y1,z0,z1,pal);b(k,x0+2,x1-2,y1,y1+.3,z0+2,z1-2,'grauD');linie(k,x0+1,x1-1,y1-1,y1,z1,z1+.3,'hell');for(const[x,y,h=5.5]of rad){const X=sx(x);k.box(X/32,(y-h)/20,(z1+.15)/25,2*h/32,2*h/20,.02,'fluegel','eigen2',{uv:(p,i)=>[p.getX(i)*32-X,p.getY(i)*20-y].map(a=>a*4.9/h)})}};
 // Rohr in einer Ebene z: Punkte [x,y], w = Dicke mit dunkler Kante
 const ROHR={stahl:['blechN','hell'],orange:['orange','gold'],creme:['hell','creme']};
 const rohr=(k,z,pts,art='stahl',w=5)=>{const[p,h]=ROHR[art],q=w/2,t=w/2-.5;k.O();const P=pts.map(([x,y])=>[sx(x),y]),m=spiegel;spiegel=false;
  for(let i=0;i<P.length-1;i++){const[a,c]=P[i],[d,e]=P[i+1],x0=Math.min(a,d),x1=Math.max(a,d),y0=Math.min(c,e),y1=Math.max(c,e);if(x0==x1){b(k,x0-q,x0+q,y0-(i&&y0==c?0:0),y1,z-t,z,p);linie(k,x0-q+1,x0-q+2,y0,y1-1,z,z+.2,h)}else{b(k,x0-q,x1+q,y0-t,y0,z-t,z,p);linie(k,x0-q+1,x1+q-1,y0,y0+.2,z-t+1,z-t+2,h)}}spiegel=m};
 // Buehne: goldenes Gelaender ueber orangem Steg, rings um etwas mit Radius r
 const buehne=(k,x,z,r,y,u=4)=>{k.O();linie(k,x-r-u,x+r+u,y+5,y+6,z+r*.78,z+r*.78+1,'gold');linie(k,x-r-u,x+r+u,y,y+1,z+r*.78,z+r*.78+1,'orange');for(const s of[-1,1])linie(k,x+s*(r+u-1)-.5,x+s*(r+u-1)+.5,y,y+5,z+r*.78,z+r*.78+.9,'grauD')};
 const kolonne=(k,x,z,r,y1,o={})=>{k.O();rund(k,x,z,r,0,y1,o.pal||'gruen',{naht:12});rund(k,x,z,r+.3,y1-5,y1,'orangeD');deckel(k,x,z,r,y1,'grauD');buehne(k,x,z,r,y1-13,2)};
 // Kuehlturm: unten breit, Taille, oben weiter Rand mit offener dunkler Muendung
 const turm=(k,x,z,r,y1)=>{k.O();const P=[[0,1],[.2,.9],[.42,.78],[.6,.69],[.72,.67],[.84,.72],[.95,.86]];dreh(k,new THREE.LatheGeometry(P.map(([h,q])=>new THREE.Vector2(r*q/32,h*y1/20)),48),x,0,z,'turm');
  rund(k,x,z,r*.78,y1-8.5,y1-4,'orange',{r1:r*.87});rund(k,x,z,r*.94,y1-3,y1,'grauD',{r1:r,type:'werk'});rund(k,x,z,r,y1,y1+.2,'hell',{type:'werk'});const q=r*FL*25/32;dreh(k,new THREE.CylinderGeometry((r-2.2)/32,(r-2.2)/32,.01,40).scale(1,1,(q-1.7)/25/FL/((r-2.2)/32)),x,y1+.4,z+.4,'tief','flat')};

 const grund=k=>{k.box(1.5,0,1.5,2.96,.08,2.96,'sockelD','werk');k.box(1.5,.08,1.5,2.90,.02,2.90,'sockel','conc');k.box(1.5,.06,2.965,2.96,.045,.03,'hell','werk')};
 const plan={
  E:(k,v,s)=>{for(let i=0;i<3;i++)backen(k,spiegel?2:0,sx(16)/32,i+.5);bunker(k,v,sx(21.76)/32,1.5,.72,2.8,.5);steig(k,[sx(24)/32,.5,2.1],[sx(37)/32,1.1,2.1]);
   schiene(k,v,[[71,82,58,62],[78,82,10,65]]);for(let i=0;i<3;i++)isolator(k,sx(87.04)/32,i+.5);
   // links hinter dem Haus Luefter und Kessel, rechts Kessel, ganz hinten die Kuehltuerme
   if(s>=2){luefter(k,35,s>2?56:46,34,40,44,s>2?[[40.5,37.5],[50.5,37.5]]:[[40.5,37.5]]);if(s==2)tank(k,50,35,5.5,40);else if(s<5)tank(k,47,24,8,46,{band:'orange'});if(s<5)rohr(k,37,[[39,44],[39,54],[50,54],[50,s>2?47:42]]);else rohr(k,38,[[39,44],[39,55],[51,55],[51,44]],'orange',6)}
   if(s>=3){tank(k,73,36,5.5,38,{band:'orange'});s<6?rohr(k,37,[[73,40],[73,48],[64,48]],s<5?'orange':'stahl'):rohr(k,37,[[73,40],[73,49],[64,49]],'orange',6)}
   if(s==4||s==5)tank(k,71,22,7.5,46,{pal:'gruen',band:'orange'});if(s==4)tank(k,40,14,5,48,{pal:'gruen'});
   if(s==5){turm(k,48,10,13,58);turm(k,70,8,9.5,50)}
   if(s==6){turm(k,54,12,16,64);turm(k,71,7,10.5,58);kolonne(k,39,24,4.5,58);kolonne(k,76.5,25,4,56)}},
  // Nach Sueden: hinten liegt der Eingang, alles bleibt unter der Vorderkante des Bunkers, die Technik steht rechts und links neben dem Haus
  S:(k,v,s)=>{for(let i=0;i<3;i++)backen(k,1,i+.5,.5);bunker(k,v,1.5,.62,2.8,.66,.42,1);
   schiene(k,v,[[12,84,59,63]]);for(let i=0;i<3;i++)isolator(k,i+.5,2.72);
   if(s>=2&&s<5){luefter(k,69,94,46,55,15,s>2?[[75.5,7.8],[87.5,7.8]]:[[75.5,7.8]]);tank(k,61,46,6,27,{band:s>2?'orange':0});rohr(k,49,[[61,28],[61,34],[73,34],[73,15]],'stahl')}
   if(s>=3&&s<5){tank(k,83,40,8.5,21,{band:'orange',pal:s>3?'gruen':'blechN'});rohr(k,55.5,[[69,9],[51,9]],'orange')}
   if(s>=4)tank(k,7.5,48,5.5,s>5?22:30,{pal:'gruen',band:'orange'});
   if(s==5){turm(k,82,49,12,28);luefter(k,55,68,41,50,28,[[61.5,21],[61.5,10]]);rohr(k,56,[[51,8],[74,8]],'orange',6)}
   if(s==6){turm(k,81,49,13.5,28);turm(k,60.5,39,8,20);for(const z of[49,56.5])rohr(k,z,[[51,9],[72,9]],'orange',6);kolonne(k,7,55,4.5,37)}},
  // Nach Norden: zwischen den Isolatoren bleibt oben Platz fuer die Kuehltuerme, vor den Isolatoren bleibt es niedrig
  N:(k,v,s)=>{for(let i=0;i<3;i++)isolator(k,i+.5,.28);schiene(k,v,[[12,95,11,15],[91,95,11,40],[50,95,36,40]]);
   for(let i=0;i<3;i++)backen(k,3,i+.5,2.5);bunker(k,v,1.5,2.34,2.8,.7,.42);
   if(s>=2){luefter(k,69,89,26,34,15,s>2?[[74,8],[84,8]]:[[74,8]]);tank(k,59,30,6,34,{band:s>2?'orange':0});if(s<5)rohr(k,33,[[60,36],[60,42],[72,42],[72,15]]);else rohr(k,33,[[60,36],[60,42],[73,42],[73,15]],'orange',6)}
   if(s>=3){tank(k,67,22,7,42,{band:'orange',pal:s>3?'gruen':'blechN'});rohr(k,23,[[67,44],[67,51],[42,51]],s<5?'orange':'stahl')}
   if(s>=4)tank(k,7,30,5,42,{pal:'gruen',band:'orange'});
   if(s==5){turm(k,65,7.5,11.5,50);turm(k,31,7.5,10,52)}
   if(s==6){turm(k,64,7.5,12,62);turm(k,31.5,7.5,12,58);kolonne(k,6.5,18,4.5,54);kolonne(k,87,24,3.8,50)}
  }};
 plan.W=plan.E;
 for(const R of DIRS)for(let s=1;s<=6;s++){const n=`kraftwerk_${R}_${s}`,lagen=[];
  if(s==1)for(let f=1;f<=4;f++)lagen.push([`kraftwerk_${R}_vorrat_${f}`,{voll:f},'eigen']);
  for(let l=0;l<4;l++)lagen.push([`${n}_last_${l}`,{last:l}]);
  L.push({name:n,w:3,d:3,h:3.5,ext:5.4,links:64,layers:lagen,build:(k,v)=>{spiegel=R=='W';grund(k);plan[R](k,v,s);schornstein(k,R,s);haus(k,R,v);spiegel=false}})}
 return L}
// Muendungen fuer Rauch und Dampf, Spitzen der Isolatoren: Bildpunkte ab der linken oberen Ecke des Kraftwerks, fuer game/pixel/werk.json
export const punkte=()=>({kraftwerk:{"rauch":{"E":[61,-23],"S":[41,-33.5],"W":[35,-23],"N":[37.5,-40.5]},"dampf":{"5":{"E":[[48,-48],[70,-42]],"S":[[82,21]],"W":[[48,-48],[26,-42]],"N":[[65,-42.5],[31,-44.5]]},"6":{"E":[[54,-52],[71,-51]],"S":[[81,21],[60.5,19]],"W":[[42,-52],[25,-51]],"N":[[64,-54.5],[31.5,-50.5]]}}}});
