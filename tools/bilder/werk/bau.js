// Baukasten fuer die Gebaeude im neuen Stil. Alles in Bildpunkten: x nach rechts, y hoch, z nach unten, auf dem Schirm liegt ein Punkt bei (x, z - y).
// bau(k,{W,m}) gibt die Helfer fuer ein Gebaeude von W Feldern Breite zurueck, m = gespiegelt (Richtung Westen). Der Kern (Farben, runde Waende, Ziegel) ist der des Kraftwerks.
import * as THREE from 'three';
import {DIRS,DX,DZ} from './teile.js';export {DIRS,DX,DZ};
export {FARBEN,SHADER} from './kraftwerk.js';
const FL=.62; // runde Teile sind in der Tiefe gestaucht, dann wirken Deckel flach wie in den Vorlagen
export const BROCKEN={kohle:[['kohle',.78],['kohleL',1]],eisen:[['eisen',.7],['gestein',1]]};
export function bau(k,{W=3,m=false}={}){const B=W*32;let sp=m;
 const sx=x=>sp?B-x:x,ohne=f=>{const a=sp;sp=false;f();sp=a};
 const b=(x0,x1,y0,y1,z0,z1,pal,type='werk',o={})=>{const a=sx(x0),c=sx(x1);k.box((a+c)/64,y0/20,(z0+z1)/50,Math.abs(c-a)/32,(y1-y0)/20,(z1-z0)/25,pal,type,o)};
 const linie=(x0,x1,y0,y1,z0,z1,pal)=>b(x0,x1,y0,y1,z0,z1,pal,'cable',{uv:()=>[0,1]}); // ohne dunkle Aussenkante
 const P=([x,y,z])=>[sx(x)/32,y/20,z/25];
 const balken=(a,c,w,h,pal,type='werk',o={})=>k.beam(P(a),P(c),w/32,h/20,pal,type,o);
 const dreh=(g,x,y,z,pal,type='eigen1',naht=0,fl=FL)=>{g.scale(1,1,fl);const X=sx(x)/32,Q=z/25;g.translate(X,y/20,Q);k.add(g,pal,type,{uv:(p,i)=>{const a=p.getX(i)-X,c=(p.getZ(i)-Q)/fl;return[a/Math.max(1e-4,Math.hypot(a,c)),naht]}})};
 const rund=(x,z,r,y0,y1,pal,o={})=>dreh(new THREE.CylinderGeometry((o.r1??r)/32,r/32,(y1-y0)/20,o.seg||40),x,(y0+y1)/2,z,pal,o.type,o.naht,o.fl);
 // Vieleck in der Bildebene bei Tiefe z0 bis z1
 const ziehen=(s,z0,z1,pal,type='werk',o={})=>{const g=new THREE.ExtrudeGeometry(s,{depth:(z1-z0)/25,bevelEnabled:false,curveSegments:28});g.translate(0,0,z0/25);k.add(g,pal,type,o)};
 const vieleck=(pts,z0,z1,pal,type,o)=>{const q=pts.map(p=>new THREE.Vector2(sx(p[0])/32,p[1]/20));ziehen(new THREE.Shape(q),z0,z1,pal,type,o)};
 const bogen=(s,x,y,r)=>s.absellipse(sx(x)/32,y/20,r/32,r/20,0,Math.PI*2);
 const scheibe=(x,y,r,z0,z1,pal,type,o)=>{const s=new THREE.Shape();bogen(s,x,y,r);ziehen(s,z0,z1,pal,type,o)};
 const ring=(x,y,ra,ri,z0,z1,pal,type,o)=>{const s=new THREE.Shape();bogen(s,x,y,ra);const h=new THREE.Path();bogen(h,x,y,ri);s.holes.push(h);ziehen(s,z0,z1,pal,type,o)};
 // Strich in der Bildebene von a nach c, Breite w
 const strich=(a,c,w,z0,z1,pal,type,o)=>{const dx=c[0]-a[0],dy=c[1]-a[1],l=Math.hypot(dx,dy)||1,nx=-dy/l*w/2,ny=dx/l*w/2;vieleck([[a[0]+nx,a[1]+ny],[a[0]-nx,a[1]-ny],[c[0]-nx,c[1]-ny],[c[0]+nx,c[1]+ny]],z0,z1,pal,type,o)};

 // ---- Grundflaeche, Ein- und Ausgang: ueberall gleich
 const grund=(pal='sockel')=>{const w=W-.04,c=W/2;k.box(c,0,c,w,.08,w,'sockelD','werk');k.box(c,.08,c,w-.06,.02,w-.06,pal,'conc');k.box(c,.06,W-.035,w,.045,.03,'hell','werk')};
 const backen=(d,cx,cz)=>{const i=[-DX[d],-DZ[d]];k.O();for(const s of[-1,1]){const p=(al,ac)=>[cx+i[0]*al+i[1]*ac,cz+i[1]*al+i[0]*ac];const a=p(.5,.46*s),c=p(.17,.3*s);k.beam([a[0],.2,a[1]],[c[0],.3,c[1]],.12,.34,'hell','werk')}
  const q=(al,ac)=>[cx+i[0]*al+i[1]*ac,.17-(.5-al)*.12,cz+i[1]*al+i[0]*ac];k.quad(q(.5,-.4),q(.5,.4),q(.17,.28),q(.17,-.28),'tief','flat')};
 // Alle Oeffnungen auf der Rueckseite, R = Richtung des Gebaeudes
 const eingang=R=>{const d=DIRS.indexOf(R);for(let i=0;i<W;i++)d%2==0?backen(d,d==0?.5:W-.5,i+.5):backen(d,i+.5,d==1?.5:W-.5)};
 // Offener Kasten fuer Ware. Lage in Bildpunkten, voll 0 bis n
 const kasten=(x0,x1,z0,z1,h,was,voll=0,n=2,o={})=>{const t=3;k.O();const q=o.pal||'bunker';b(x0,x0+t,1,h,z0,z1,q);b(x1-t,x1,1,h,z0,z1,q);b(x0,x1,1,h,z0,z0+t*.8,q);b(x0,x1,1,h,z1-t*.8,z1,q);
  b(x0+t,x0+t+.4,2,h,z0+2,z1-2,'innen');b(x1-t-.4,x1-t,2,h,z0+2,z1-2,'innen');b(x0+t,x1-t,2,h,z0+2.4,z0+2.8,'innen');b(x0+t,x1-t,1.6,2.4,z0+2,z1-2,'boden');
  if(o.rand)linie(x0,x1,h-1,h,z1,z1+.2,o.rand);
  if(!voll)return;k.eigen(1);k.seed(o.seed||9);const w=(x1-x0)/32-.2,D=(z1-z0)/25-.2,f=voll/n,lv=(h*.12+h*.72*f)/20,c=Math.round(78*w*D*(.5+.5*f)+4);for(let i=0;i<c;i++){k.O();haufenstueck(was,sx((x0+x1)/2)/32+k.rr(-.5,.5)*(w-.1),lv+k.rr(-.03,.05),(z0+z1)/50+k.rr(-.5,.5)*(D-.1),k.rr(.07,.11))}k.eigen(0)};
 const haufenstueck=(was,x,y,z,r)=>{const q=k.rr(0,1),p=BROCKEN[was].find(e=>q<e[1])[0];k.lump(x,y,z,r,{pal:p,type:was=='kohle'?'coal':'erz'})};
 // Foerderband schraeg hinauf, a und c in Bildpunkten
 const quer=(A,C,w,n,dy,pal,hoch=.02)=>{const dx=C[0]-A[0],ey=C[1]-A[1],dz=C[2]-A[2],l=Math.hypot(dx,dz)||1,nx=-dz/l*w*.52,nz=dx/l*w*.52;for(let t=.08;t<1;t+=n/l){const p=[A[0]+dx*t,A[1]+ey*t+dy,A[2]+dz*t];k.beam([p[0]-nx*.85,p[1],p[2]-nz*.85],[p[0]+nx*.85,p[1],p[2]+nz*.85],.045,hoch,pal,'werk')}return[nx,nz]};
 const steig=(a,c,w=12)=>{const A=P(a),C=P(c);w/=32;k.O();k.beam(A,C,w,.08,'gummi','werk');const[nx,nz]=quer(A,C,w,.14,.045,'rille');for(const s of[-1,1])k.beam([A[0]+nx*s,A[1]+.08,A[2]+nz*s],[C[0]+nx*s,C[1]+.08,C[2]+nz*s],.07,.14,'hell','werk')};
 // Rutsche am Ausgang, Lage wie an der Mine. Dort liegt die wartende Ware. Rechts, unten oder oben, je nach Richtung
 const rutsche=R=>{const q=W==2?1.5:2.5,A=R=='S'?[.5,.42,W-.9]:R=='N'?[.5,.42,.88]:R=='E'?[W-.8,.42,q]:[.8,.42,q],C=R=='S'?[.5,.24,W+.04]:R=='N'?[.5,.24,-.04]:R=='E'?[W+.04,.24,q]:[-.04,.24,q];
  k.O();k.beam(A,C,.4,.05,'gummi','werk');const dx=C[0]-A[0],dz=C[2]-A[2],l=Math.hypot(dx,dz);const nx=-dz/l*.4*.56,nz=dx/l*.4*.56;for(let t=.06;t<1;t+=.125/l){const p=[A[0]+dx*t,A[1]+(C[1]-A[1])*t+.028,A[2]+dz*t];k.beam([p[0]-nx*.85,p[1],p[2]-nz*.85],[p[0]+nx*.85,p[1],p[2]+nz*.85],.045,.02,'rille','werk')}
  for(const s of[-1,1])k.beam([A[0]+nx*s,A[1]+.05,A[2]+nz*s],[C[0]+nx*s,C[1]+.05,C[2]+nz*s],.06,.13,s*(dz?-dz:dx)>0?'gold':'hell','werk')};
 // Rinne fuer Gluehendes: orange Kanten, innen dunkel, bei Betrieb hell
 const rinne=(a,c,glut=0,w=8)=>{const A=P(a),C=P(c),q=w/32;k.O();k.beam(A,C,q,.05,'tief','werk');const dx=C[0]-A[0],dz=C[2]-A[2],l=Math.hypot(dx,dz)||1,nx=-dz/l*q*.5,nz=dx/l*q*.5;for(const s of[-1,1])k.beam([A[0]+nx*s,A[1]+.04,A[2]+nz*s],[C[0]+nx*s,C[1]+.04,C[2]+nz*s],.05,.11,s>0?'orange':'orangeD','werk');
  if(glut){k.eigen(1);const w=(j,s)=>A[j]+(C[j]-A[j])*s;for(let i=0;i<4;i++)k.beam([w(0,i/4),w(1,i/4)+.05,w(2,i/4)],[w(0,(i+1)/4),w(1,(i+1)/4)+.05,w(2,(i+1)/4)],q*.55,.03,(i+glut)%3?'glut3':'glut4','fire',{b:0});k.eigen(0)}};

 // ---- Teile
 const deckel=(x,z,r,y,pal='grau')=>{rund(x,z,r+.5,y-.5,y+2,pal,{type:'werk'});rund(x,z,r-1.5,y+2,y+2.2,'grauD',{type:'werk'});if(r>5)rund(x,z,1.8,y+2.2,y+3,'tief',{type:'werk'})};
 const tank=(x,z,r,y1,o={})=>{k.O();rund(x,z,r,o.y0||0,y1,o.pal||'blechN',{naht:o.naht??9});if(o.band)rund(x,z,r+.25,y1-7,y1-2,o.band);deckel(x,z,r,y1,o.deckel)};
 const schlot=(x,z,r,y1,o={})=>{k.O();rund(x,z,r,0,y1,o.pal||'blechN',{naht:12});rund(x,z,r+.3,y1-11,y1-6,o.band||'orange');rund(x,z,r+1,y1-3,y1,'grauD');rund(x,z,r-.6,y1,y1+.1,'tief',{type:'flat'})};
 // Gelaender rings um etwas Rundes: goldene Stange ueber orangem Steg
 const buehne=(x,z,r,y,u=4)=>{k.O();const q=z+r*.78;linie(x-r-u,x+r+u,y+5,y+6,q,q+1,'gold');linie(x-r-u,x+r+u,y,y+1,q,q+1,'orange');for(let i=0;i<=6;i++){const X=x-r-u+1+(2*(r+u)-2)*i/6;linie(X-.5,X+.5,y+1,y+5,q,q+.8,'grauD')}};
 const gelaender=(x0,x1,y,z,h=5)=>{linie(x0,x1,y+h,y+h+1,z,z+1,'gold');linie(x0,x1,y,y+1,z,z+1,'orange');const n=Math.max(1,Math.round((x1-x0)/4));for(let i=0;i<=n;i++){const X=x0+.5+(x1-x0-1)*i/n;linie(X-.5,X+.5,y+1,y+h,z,z+.8,'grauD')}};
 const ROHR={stahl:['blechN','hell'],orange:['orange','gold'],creme:['hell','creme'],gruen:['gruen','isolator']};
 const rohr=(z,pts,art='stahl',w=5)=>{const[p,h]=ROHR[art],q=w/2,t=w/2-.5;k.O();const Q=pts.map(([x,y])=>[sx(x),y]);ohne(()=>{for(let i=0;i<Q.length-1;i++){const[a,c]=Q[i],[d,e]=Q[i+1],x0=Math.min(a,d),x1=Math.max(a,d),y0=Math.min(c,e),y1=Math.max(c,e);if(x0==x1){b(x0-q,x0+q,y0,y1,z-t,z,p);linie(x0-q+1,x0-q+2,y0,y1-1,z,z+.2,h)}else{b(x0-q,x1+q,y0-t,y0,z-t,z,p);linie(x0-q+1,x1+q-1,y0,y0+.2,z-t+1,z-t+2,h)}}})};
 // Schrank mit Lueftungsschlitzen
 const schrank=(x0,x1,y1,z0,z1,pal='kasten',o={})=>{k.O();b(x0,x1,0,y1,z0,z1,pal);b(x0+1,x1-1,y1,y1+.4,z0+1,z1-1,o.dach||'grauD');ohne(()=>{const a=Math.min(sx(x0),sx(x1))});const A=m?B-x1:x0,C=m?B-x0:x1;ohne(()=>{linie(A+1,C-1,y1-1,y1,z1,z1+.3,'hell');if(o.glatt)return;for(let y=3;y<y1-3;y+=3)linie(A+2,C-2,y,y+1,z1,z1+.3,'tief')})};
 // Luefter in einer Vorderwand: dunkle Scheibe mit Fluegeln, w = Drehung
 const luefter=(x,y,r,z,w=0,pal='grauD')=>{ring(x,y,r,r-1.2,z,z+.3,pal);scheibe(x,y,r-1,z,z+.15,'tief');for(let i=0;i<5;i++){const a=w+i*Math.PI*2/5,c=q=>[x+Math.cos(a+q[1])*q[0]*r,y+Math.sin(a+q[1])*q[0]*r];vieleck([c([.15,0]),c([.74,-.1]),c([.80,.42]),c([.3,.55])],z+.15,z+.3,'grau')}scheibe(x,y,Math.max(1.3,r*.2),z+.3,z+.5,'orange')};
 // Grosses Rad: orange Felge, goldener Ring, helle Speichen, w = Drehung
 const rad=(x,y,r,z,w=0,n=8)=>{scheibe(x,y,r+1.4,z-1.5,z,'tief');ring(x,y,r,r-1.7,z,z+1,'orange');ring(x,y,r-1.5,r-2.6,z,z+1.2,'gold');for(let i=0;i<n;i++){const a=w+i*Math.PI*2/n;strich([x,y],[x+Math.cos(a)*(r-2.2),y+Math.sin(a)*(r-2.2)],1.6,z,z+.6,'hell')}scheibe(x,y,2.6,z,z+1.3,'orange');scheibe(x,y,1.3,z+1.3,z+1.6,'creme')};
 // Ofenmaul mit dunklem Rahmen, glut 0 bis 3
 const maul=(x,z,w,h,glut=0,y=1)=>{const q=w/2;k.O();b(x-q-2,x+q+2,y,y+h+2,z-.2,z+.4,'tief');b(x-q,x+q,y,y+h,z+.4,z+.5,'mulde');if(!glut)return;k.eigen(1);const f=[[1,1],[.72,.74],[.42,.45]],c=['glut1','glut3','glut4'],u=[[0,0,0],[.1,-.08,.05],[-.06,.09,-.04]][glut-1];f.forEach(([a,e],i)=>{const hh=h*(e+(i?u[i]:0));b(x-q*a,x+q*a,y,y+hh,z+.5+i*.1,z+.6+i*.1,c[i],'fire',{b:0})});k.eigen(0)};
 const fenster=(x0,x1,y,h,z,n,hell)=>{b(x0-1,x1+1,y-1,y+h+1,z,z+.2,'tief');const L=(x1-x0)/n;for(let i=0;i<n;i++){b(x0+i*L+.5,x0+(i+1)*L-.5,y,y+h,z+.2,z+.4,hell?'licht2':'schieferD',hell?'win':'werk');b(x0+i*L+.5,x0+(i+1)*L-.5,y+h*.4,y+h,z+.4,z+.5,hell?'licht1':'schiefer',hell?'win':'werk')}};
 const isolator=(x,z,y=0)=>{k.O();b(x-4,x+4,y,y+3,z-3.2,z+3.2,'grauD');rund(x,z,1.6,y+3,y+14,'tief',{type:'werk'});for(const[r,h]of[[4.4,6.4],[4.1,9.2],[3.6,12]])rund(x,z,r,y+h,y+h+1.1,'isolator',{type:'werk'});rund(x,z,2.1,y+13.3,y+15,'orange',{type:'werk'})};
 // Halle mit flachem Dach: dunkle Stahlwand, helle Dachkante, kleine Nieten
 const halle=(x0,x1,z0,z1,h,o={})=>{k.O();b(x0,x1,o.y0||0,h,z0,z1,o.wand||'schieferD',o.art||'werk');b(x0-1,x1+1,h,h+2.4,z0-1,z1+1.2,'grau');b(x0+1.5,x1-1.5,h+2.4,h+2.6,z0+1,z1-1.2,o.dach||'grauD');linie(x0-1,x1+1,h+1.4,h+2.4,z1+1.2,z1+1.4,o.kante||'hell');linie(x0-1,x1+1,h-.6,h,z1,z1+.3,'tief')};
 // Niedrige Vorhalle ueber dem Eingang: heller Sturz, darunter dunkel, auf dem Dach je Feld eine Luke. v0, v1 = Tiefe von hinten
 const vorhalle=(R,v0,v1,h=10)=>{const T=W*25,q=R=='E'||R=='W';eingang(R);k.O();
  if(q){b(5,v0,1.6,1.9,2,T-3,'tief','flat');halle(v0,v1,3,T-4,h);b(v0-1.6,v0+.4,h+.6,h+3.2,2,T-3,'hell');for(let i=0;i<W;i++)luke((v0+v1)/2+.5,h+2.6,i*25+12)}
  else if(R=='S'){b(3,B-3,1.6,1.9,4,v0,'tief','flat');halle(3,B-3,v0,v1,h);b(2,B-2,h+.6,h+3.2,v0-1.6,v0+.4,'hell');for(let i=0;i<W;i++)luke(i*32+16,h+2.6,(v0+v1)/2)}
  else{b(3,B-3,1.6,1.9,T-v0,T-4,'tief','flat');halle(3,B-3,T-v1,T-v0,h,{kante:'creme'});for(let i=0;i<W;i++){b(i*32+5,i*32+27,1,h-1,T-v0,T-v0+.3,'grau');b(i*32+6.5,i*32+25.5,1,h-2,T-v0+.3,T-v0+.5,'tief','flat');luke(i*32+16,h+2.6,T-(v0+v1)/2)}}};
 const luke=(x,y,z,q=4,t=2.6)=>{k.O();b(x-q,x+q,y,y+1,z-t,z+t,'tief');b(x-q+1,x+q-1,y+1,y+1.2,z-t+1,z+t-1,'schiefer')};
 // Trommel schraeg zum Betrachter: vorn die runde Flaeche, dahinter Baender nach rechts hinten. n Baender, abwechselnd p1 und p2. d = Versatz bis zum hinteren Ende, w = Drehung
 const trommel=(x,y,z,r,d,n,p1,p2,w=0,o={})=>{k.O();const[dx,dy,dz]=d,g=q=>[x+dx*q,y+dy*q,z-dz*q],s=.5;const N=Math.round(Math.hypot(dx,dy)/s);
  const B2=[];for(let i=0;i<=N;i++){const q=i/N,c=Math.min(n-1,Math.floor(q*n));(B2[c]??=[]).push(q)}
  for(let c=n-1;c>=0;c--)B2[c].reverse().forEach((q,i)=>{const[X,Y,Z]=g(q);scheibe(X,Y,r*(c%2?.94:1),Z-dz/N,Z,c%2?p2:p1,'werk',{same:i>0})});
  for(let i=0;i<(o.stege||0);i++){const a=w+i*Math.PI*2/o.stege;if(Math.cos(a)*dx+Math.sin(a)*dy<.15*Math.hypot(dx,dy))continue;const A=g(.02),C=g(.98),u=[Math.cos(a)*(r-1),Math.sin(a)*(r-1)];for(let j=0;j<12;j++){const q=.02+.96*j/12,e=q+.08,[X,Y,Z]=g(q),[U,V2]=g(Math.min(.98,e));strich([X+u[0],Y+u[1]],[U+u[0],V2+u[1]],1.3,Z+.05,Z+.15,'tief')}}
  // vordere Flaeche: heller Rand, dunkle Mitte, orange Nabe
  scheibe(x,y,r,z,z+.3,'hell');scheibe(x,y,r-1.2,z+.3,z+.5,'grauD');ring(x,y,r*.66,r*.46,z+.5,z+.8,'orange');scheibe(x,y,r*.46,z+.5,z+.7,'tief');if(o.stege)for(let i=0;i<3;i++){const a=w+i*Math.PI*2/3;strich([x+Math.cos(a)*r*.68,y+Math.sin(a)*r*.68],[x+Math.cos(a)*(r-1.6),y+Math.sin(a)*(r-1.6)],1.5,z+.5,z+.8,'grau')}};
 // Rotorblatt in der Bildebene: a = Winkel, L = Laenge. Creme mit farbiger Spitze
 const fluegel=(x,y,L,a,z,spitze='orange',q=1,o={})=>{const u=[Math.cos(a),Math.sin(a)],v=[-u[1],u[0]],P2=(t,s)=>[x+u[0]*L*t+v[0]*s*q,y+u[1]*L*t+v[1]*s*q];k.O();const L1={uv:()=>[0,1]};vieleck([P2(.05,-.9),P2(.05,.9),P2(.25,1.9),P2(.78,1.2),P2(.78,-.9)],z,z+.5,o.pal||'creme','cable',L1);vieleck([P2(.05,-.9),P2(.78,-.9),P2(.78,-.1),P2(.2,0)],z+.5,z+.6,'hell','cable',L1);vieleck([P2(.78,-.9),P2(.78,1.2),P2(1,.8),P2(1,-.6)],z,z+.6,spitze,'cable',L1)};
 // Liegendes Blatt auf dem Boden, Wurzel bei a, Spitze bei c
 const liegend=(a,c,w,spitze='orange',pal='creme')=>{const dx=c[0]-a[0],dz=c[2]-a[2],l=Math.hypot(dx,dz),n=[-dz/l,dx/l],F=(t,s,h=0)=>P([a[0]+dx*t+n[0]*s*w,a[1]+(c[1]-a[1])*t+h,a[2]+dz*t+n[1]*s*w]);k.O();const Q=[[0,.28,.28],[.06,.3,.3],[.2,.5,.5],[.45,.42,.42],[.82,.2,.24]];for(let i=0;i<Q.length-1;i++){const[t,s,r]=Q[i],[e,f,g]=Q[i+1];k.quad(F(t,-s,1.2),F(e,-f,1.2),F(e,g,1.2),F(t,r,1.2),pal,'werk',{same:i>0});k.quad(F(t,r,1.2),F(e,g,1.2),F(e,g,0),F(t,r,0),'hell','werk',{same:1})}k.quad(F(.82,-.2,1.2),F(1,-.08,1.2),F(1,.12,1.2),F(.82,.24,1.2),spitze,'werk')};
 return{halle,vorhalle,luke,trommel,fluegel,liegend,b,linie,P,balken,rund,vieleck,scheibe,ring,strich,grund,backen,eingang,kasten,haufenstueck,steig,rutsche,rinne,deckel,tank,schlot,buehne,gelaender,rohr,schrank,luefter,rad,maul,fenster,isolator,sx,ohne}}
// Bildpunkte ab der linken oberen Ecke, fuer game/pixel/leitungen.json: Fuss des Isolators auf dem Dach
export const dach=(m,W,[x,y,z])=>[m?W*32-x:x,z-y].map(v=>Math.round(v));
