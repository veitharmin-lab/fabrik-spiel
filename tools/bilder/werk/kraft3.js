// Kraftwerk 3 (4 x 4) aus derselben Familie wie Kraftwerk 2, aber auf den ersten Blick anders: ein hoher Kesselturm aus gruenem Stahl auf einem Backsteinsockel, ein einzelner hoher Schornstein, ein hellblauer Behaelter fuer aufbereitetes Wasser, eine Halle mit langer Turbine
// Sechs Ausbaustufen. Stufe 1 ist der Kern und steht in jeder Stufe gleich: Eingang, Kammern (kleine fuer Kohle, grosse fuer Staub), Kesselturm mit Rost und sechs Brennern, Schornstein, Behaelter mit seinen Leitungen, Halle, Stromschiene, Isolatoren. Was dazukommt, steht in PLAN, OBER, KUEHL und KOPF
// Lagen: kraftwerk3_{R}_{Stufe}, _glut_{1-3} (Rost), _brenner_{1-3} (Brenner) je Stufe, kraftwerk3_{R}_kohle_{1-4} und _staub_{1-4} fuer alle Stufen
// Wasseranschluesse wie am Kraftwerk 2 (sim/Energies/Oil.cs, Plant3). In Bildpunkten: nach Osten (80, 0) und (80, 100), nach Sueden (0, 62.5) und (128, 62.5), nach Norden (0, 37.5) und (128, 37.5). Den Flansch zeichnet der Satz wasser, hier liegen die Leitungen dahinter
import * as THREE from 'three';
import {bau,DIRS,FARBEN as F,SHADER} from './bau.js';import {technik} from './kraft2.js';
export {SHADER};export const FARBEN={...F,mehl:'#5d5450',mehlL:'#776b64',speise:'#97dbe4',speiseR:'#6aa9b4',speiseH:'#a9dce1',glas:'#c4e6e6'},N=380;
// turm = Kesselturm [x0, x1, z0, z1, Oberkante], B = Oberkante des Backsteinsockels, rost = halbe Breite und Hoehe, br = Brenner [Radius, Abstand, Hoehe der beiden Reihen], sch = Schornstein [x, z, Hoehe], tank = Behaelter [x, z, Radius, Hoehe]
// Nach Sueden liegen die Kammern hinten: Turm und Technik bleiben mit z - Hoehe bei mindestens 15, der Schornstein steht vor der Luecke zwischen den Kammern. Nach Norden bleiben die Koepfe der Isolatoren frei, Hohes steht dazwischen. In beiden steht der Schornstein hinter dem Kesselturm
const ORT={E:{turm:[38,70,24,44,66],B:17,rost:[11,9,4],br:[4,10,22.5,34.5],sch:[92,26,101],halle:[39,84,67,82,19],tank:[101,83,9.5,30],kohle:[10,35,3,28,10],staub:[10,35,31.5,97,10],schiene:[112,116,8,90]},
 S:{turm:[15,47,56,72,36],B:10,rost:[10,6],br:[2.9,8.6,16.3,24],sch:[33.5,49,68],halle:[54,95,63,77,16],tank:[106,68,8.5,34],kohle:[3,27,7,25,8],staub:[40,125,7,25,8],schiene:[12,116,83,87]},
 N:{turm:[15,47,46,64,44],B:13,rost:[10.5,7],br:[3.5,9.6,19,29],sch:[31,36,106],halle:[53,95,50,66,17],tank:[107,44,8.5,30],kohle:[3,31,75,93,8],staub:[34,125,75,93,8],schiene:[12,116,12.5,16.5]}};
// Aufsatz auf dem Turm [x0, x1, z0, z1, Oberkante]: bis Stufe 4, dann groesser
const KOPF={E:{1:[43,65,27,41,81],5:[41,67,26,42,86],6:[40,68,26,42,92]},S:{1:[20,42,59,69,44],5:[18,44,59,70,44],6:[16.5,45.5,59,70,44]},N:{1:[21,43,49,61,64],5:[21,43,48,62,67],6:[21,43,48,62,70]}};
// Oberlicht auf der Halle [x0, x1, z0, z1, Hoehe, Fenster, Reihen], Kuehltuerme [x, z, Radius, Hoehe, schmaler Fuss, Form]. Nach Sueden sind sie kurz: schmaler Kragen und kaum Taille, damit man den Schaft sieht. Aus den Tuermen entstehen auch die Muendungen fuer den Dampf
const OBER={E:{3:[45,71,71,80,27.5,6,1],5:[42,71,71,81,28,7,1],6:[42,71,73.5,81.5,31.5,7,2]},S:{3:[63,88,68,75,23,5,1],5:[63,92,68,75,23.5,7,1],6:[63,92,69,76,27,7,2]},N:{3:[63,89,54,64,25,6,1],5:[63,92,54,64,25,7,1],6:[63,92,55,64,29,7,2]}};
const FLACH={kr:2,weit:.55},KUEHL={E:{5:[[111,2,13,60]],6:[[111,2,13,60],[67,8,15,83,.78]]},S:{5:[[75.5,54,8,33.5,1,FLACH]],6:[[75.5,54,8,33.5,1,FLACH],[93,54,8,33.5,1,FLACH]]},N:{5:[[96,7.5,13,62,.88]],6:[[96,7.5,13,62,.88],[64,7.5,13,70,.88]]}};
for(const R in OBER)OBER[R][4]=OBER[R][3];for(const R in KOPF)for(const s of[2,3,4])KOPF[R][s]=KOPF[R][1];
// Was mit den Stufen dazukommt: 2 Geblaese, 3 Oberlicht und ein gruener Behaelter, 4 Filter ueber dem Geblaese, Steg am Schornstein, zweiter Speisewasserbehaelter, 5 und 6 Kuehltuerme, groesserer Turm. Der Behaelter bleibt niedrig und breit, sonst sieht er wie ein zweiter Schornstein aus
const PLAN={
 E:(T,s)=>{T.saug(90.5,107.5,32,42,0,18,[[99,9.5,5.5]]);
  if(s==3||s==4)T.tank(106.5,14,6.5,27,{pal:'gruen'});
  if(s>3){T.filter(90.5,107.5,31,41,23,39,2);T.buehne(92,26,5.6,62);T.liegend2(42,68,94);T.leitung([[67,3,92],[80,3,92]])}},
 S:(T,s)=>{T.saug(54.5,67.5,49,57,0,s<4?33:18,s<4?[[61,24,5]]:[]);
  if(s>2&&s<6)T.tank(90.5,50,6,26,{pal:'gruen'});
  if(s>3){T.filter(54.5,67.5,49,57,18,33,2);T.buehne(33.5,49,5,62,1.5);T.tank(121,46,4.5,26,{pal:'speise',naht:10});T.leitung([[106,3,42],[121,3,42]],undefined,undefined,3)}},
 N:(T,s)=>{T.saug(86,101,30,39,0,s<4?30:18,s<4?[[93.5,24,5]]:[]);
  if(s>2&&s<6)T.tank(64,28,7,27,{pal:'gruen'});
  if(s>3){T.filter(86,101,30,39,18,40,2);T.buehne(31,36,5,74,2);T.leitung([[110,3,58],[110,3,50]]);T.liegend2(99,121,63)}}};
// Aufbereitetes Wasser: vom Anschluss zum Behaelter und von dort zum Kessel, mit hellen Schellen. Der zweite Anschluss trifft auf dieselbe Leitung. Nach Sueden laeuft sie unten hinter der Halle und den Kuehltuermen. Dampf: orange aus der Wand des Turms auf das Dach der Halle. Staub: creme aus der Kammer zu den Brennern
const ROHRE={
 E:(T,B,{x1,z1,c,bd,bo,wx,wz,hh})=>{const{leitung,schelle,b}=T,z=z1+5;
  leitung([[80,2,92],[80,2,88],[wx-4,2,88]]);schelle(87,2,88);leitung([[80,2,3],[80,2,13],[80,15,13],[80,15,37]]);schelle(80,15,23,1);leitung([[wx-5,15,wz-3],[87,15,wz-3],[87,15,37],[x1+2,15,37]],undefined,undefined,4,1);schelle(x1+1.3,15,37);schelle(wx-10,15,wz-3);for(const q of[48,64])schelle(87,15,q,1);
  leitung([[x1,28,40],[x1+7,28,40],[x1+7,28,74],[x1+7,hh+2,74]],'orange','gold');
  B.balken([32,3,z+1],[37,3,z+1],6,5,'hell');B.rohr(z,[[37,3],[37,bo],[c+bd,bo]],'creme');
  T.kohle(()=>{b(32,41,26,39,5,19,'kasten');b(31,42,39,40.6,4,20,'grauD')},[23,9,12],[38,33,12],9)},
 S:(T,B,{x0,x1,z1,c,bd,bo,wx,wz,hh})=>{const{leitung,schelle,b}=T,z=z1+5;
  leitung([[10,2,62.5],[x0-1,2,62.5]]);leitung([[118,2,62.5],[wx+6,2,62.5]]);leitung([[wx,3,62],[wx,3,42],[36,3,42]],undefined,undefined,3);for(const q of[59,76,93])schelle(q,3,42,0,3);
  leitung([[x1,24,70],[56,24,70],[56,hh+2,70]],'orange','gold');
  B.balken([51,3,24],[51,3,z],5,5,'hell');B.rohr(z,[[51,3],[51,bo],[c-bd,bo]],'creme');
  T.kohle(()=>{b(5,15.5,0,18,44,55,'kasten');b(4,16,18,19.4,43,56,'grauD')},[9.5,9.5,24],[9.5,12.5,45],9)},
 N:(T,B,{x0,x1,z1,c,bd,bo,wx,wz,hh})=>{const{leitung,schelle,b}=T,z=z1+5;
  leitung([[10,2,37.5],[x0+3,2,37.5]]);leitung([[118,2,37.5],[wx+6,2,37.5]]);leitung([[wx-6,22,48.5],[x1,22,48.5]]);for(const q of[x1+2,64,81,97])schelle(q,22,48.5);
  leitung([[x1,26,58],[56,26,58],[56,hh+2,58]],'orange','gold');
  B.balken([50.5,3,z],[50.5,3,77],5,5,'hell');B.rohr(z,[[50.5,3],[50.5,bo],[c-bd,bo]],'creme');
  T.kohle(()=>{b(4,15,10,19,57,65,'kasten');b(3,15,19,20.4,56,66,'grauD')},[9,8,80],[9,17,64],9)}};
for(const q of[ORT,KOPF,OBER,KUEHL,PLAN,ROHRE])q.W=q.E;
const teile=(k,B)=>{const{b,linie,sx,ohne}=B;
 // Liegende Walze entlang x: das Licht laeuft von oben nach unten
 const walze=(x0,x1,y,z,r,pal)=>{const g=new THREE.CylinderGeometry(1,1,1,40);g.rotateZ(Math.PI/2);g.scale(Math.abs(x1-x0)/32,r/20,r*.62/25);g.translate((sx(x0)+sx(x1))/64,y/20,z/25);k.add(g,pal,'eigen1',{uv:(p,i)=>[.4-1.35*(p.getY(i)*20-y)/r,0]})};
 // Rohr durch rechtwinklige Punkte [x, Unterkante, z]
 const leitung=(P,p='speiseR',h='speiseH',w=4,weiter)=>{if(!weiter)k.O();const q=w/2,t=q*.8,Q=P.map(([x,y,z])=>[sx(x),y,z]);ohne(()=>{for(let i=0;i+1<Q.length;i++){const[a,c]=[Q[i],Q[i+1]],[[x0,x1],[y0,y1],[z0,z1]]=[0,1,2].map(j=>[Math.min(a[j],c[j]),Math.max(a[j],c[j])]);
  b(x0-q,x1+q,y0,y1+w,z0-t,z1+t,p);
  if(x0!=x1)linie(x0-q+.5,x1+q-.5,y1+w,y1+w+.2,z0-t+.8,z0-t+1.8,h);else if(y0!=y1)linie(x0-q+.9,x0-q+1.9,y0+(y0?2.5:0),y1+w-1,z1+t,z1+t+.2,h);else linie(x0-q+.9,x0-q+1.9,y0+w,y0+w+.2,z0-t+.6,z1+t,h)}})};
 // Helle Schelle um eine Leitung bei [x, Unterkante, z], quer = die Leitung laeuft nach vorn
 const schelle=(x,y,z,quer=0,w=4)=>{const q=w/2+.9,t=w*.4+.5;quer?linie(x-q,x+q,y+w-1,y+w+.6,z-.7,z+.7,'hell'):linie(x-.8,x+.8,y-.8,y+w+.6,z-t,z+t,'hell')};
 // Kleiner liegender Speisewasserbehaelter auf zwei Boecken, hellblau mit grauen Kappen
 const liegend2=(x0,x1,z)=>{k.O();for(const x of[x0+4,x1-7])b(x,x+3,2,5,z-3,z+3,'grauD');k.O();walze(x0,x1,7.5,z,4.8,'speiseR');for(const x of[x0,x1-3])walze(x,x+3,7.5,z,5,'grau')};
 const kohle=(haus,a,c,w)=>{k.O();haus();B.steig(a,c,w)};
 return{walze,leitung,schelle,liegend2,kohle}};
const kraftwerk3=(k,R,v,s)=>{const B=bau(k,{W:4,m:R=='W'}),o=ORT[R],an=v.glut||v.brenner||0,T={...technik(k,B,an),...teile(k,B)},{b,linie,rund}=B,neu=s>4;B.grund();B.eingang(R);
 B.kasten(...o.kohle,'kohle',v.kohle,4);B.kasten(...o.staub,'kohle',0,4,{rand:'creme'});
 // Staub liegt glatt: eine Flaeche mit weichen Huegeln
 if(v.staub){k.eigen(1);const[a,e,f,g,h]=o.staub,lv=h*(.18+.7*v.staub/4),q=.45+.55*v.staub/4,X=(a+e)/2,Z=(f+g)/2,wx=(e-a)/2-3.4,wz=(g-f)/2-3;k.O();b(X-wx*q,X+wx*q,2,lv,Z-wz*q,Z+wz*q,'mehl','staub');const lang=e-a>g-f,m=lang?6:5;for(let i=0;i<m;i++){const u=(i-(m-1)/2)*2/m*q;k.ball(B.sx(X+(lang?u*wx:0))/32,(lv-.6)/20,(Z+(lang?0:u*wz))/25,Math.min(wx/32,wz/25)*.9*q,i%2?'mehl':'mehlL','staub',{s:[1,.25,.8],same:i})}k.eigen(0)}
 // ---- Schornstein: einer, hoch, nach oben schlanker, Backsteinfuss, zwei breite Streifen an der Spitze
 {const[x,z,h]=o.sch,r=y=>6.6-1.9*y/h;k.O();rund(x,z,r(0)+1.4,0,9,'ziegel');rund(x,z,r(0)+1.4,9,10.5,'hell',{type:'werk'});let y=10;for(const[q,p]of[[.58,'hell'],[.68,'orange'],[.78,'hell'],[.88,'orange'],[1-3/h,'hell']]){rund(x,z,r(y),y,h*q,p,{r1:r(h*q),naht:y<11?11:0});y=h*q}rund(x,z,r(h)+1.5,h-3,h,'grauD');rund(x,z,r(h)-.2,h,h+.1,'tief',{type:'flat'})}
 // ---- Kesselturm: Backsteinsockel mit dem Rost, darueber Stahl mit den Brennern, oben ein Aufsatz
 const[x0,x1,z0,z1,H]=o.turm,c=(x0+x1)/2,zs=z1+1,band=(m,y0,y1,z,w=2)=>{b(m-w-1,m+w+1,y0,y1,z,z+.4,'tief');for(let y=y1-4,i=0;y>y0;y-=4,i++)b(m-w,m+w,y,y+3,z+.4,z+.6,an?(i%3<2?'licht1':'licht2'):'schieferD',an?'win':'werk')};
 const stahl=([a,e,f,g,y1],y0,reich)=>{k.O();b(a,e,y0,y1,f,g,'gruen');for(let x=a+4;x<e-2;x+=3)linie(x-.5,x+.5,y0,y1-4,g,g+.2,'gruenD');for(const q of[a,e-2])linie(q,q+2,y0,y1-3,g,g+.3,reich?'orangeD':'hell');linie(a,e,y1-4,y1-3,g,g+.4,reich?'orange':'tief');linie(a,e,y1-3,y1,g,g+.5,'creme');b(a+1.5,e-1.5,y1,y1+.3,f+1.5,g-1.5,'grauD')};
 k.O();b(x0-1,x1+1,0,o.B,z0,zs,'wand','eigen2');linie(x0-1,x1+1,2,4,zs,zs+.2,'ziegelD');b(x0-1.5,x1+1.5,o.B,o.B+1.5,z0,zs+1,'hell');
 stahl(o.turm,o.B+1.5);const kopf=KOPF[R][s],[k0,k1,t0,t1,K]=kopf;stahl(kopf,H+.3,neu);
 for(const q of neu&&k1-k0>24?[-8,0,8]:[-5,5]){const Z=(t0+t1)/2-.5;k.O();rund(c+q,Z,3,K+.3,K+2.6,'grau',{type:'werk'});rund(c+q,Z,1.8,K+2.6,K+2.8,'tief',{type:'werk'})}
 const[rw,rh,ru=2]=o.rost,n=5,L=rw*2/n;b(c-rw-2,c+rw+2,ru,ru+2+rh,zs,zs+.3,'grau');b(c-rw-1,c+rw+1,ru,ru+1+rh,zs,zs+.4,'tief');for(let i=0;i<n;i++){const a=c-rw+i*L+.6,e=a+L-1.2;b(a,e,ru+1,ru+rh,zs+.4,zs+.5,'mulde');if(v.glut){const hh=(rh-1)*[0,.4,.7,1][v.glut]*(i%2?1:.82);b(a,e,ru+1,ru+1+hh,zs+.5,zs+.6,v.glut>1?'glut2':'glut1','fire');b(a,e,ru+1,ru+1+hh*.6,zs+.6,zs+.7,v.glut>1?'glut3':'glut2','fire');if(v.glut>2)b(a,e,ru+1,ru+1+hh*.35,zs+.7,zs+.8,'glut4','fire')}}
 const[br,bd,...by]=o.br,bo=by[1]+br+3.5;b(c-bd-br-1.5,c+bd+br+1.5,by[0]-br-1.5,by[1]+br+1.5,z1,z1+.5,'gruenD');for(let i=-1;i<2;i++)b(c+i*bd-1.5,c+i*bd+1.5,by[0],bo-3,z1+.5,z1+1.6,'hell');
 for(const y of by)for(let i=-1;i<2;i++){const X=c+i*bd,z=z1+1.6;B.scheibe(X,y,br+.9,z,z+.4,'tief');B.ring(X,y,br,br-1.3,z+.4,z+1.4,'grau');B.scheibe(X,y,br-1.2,z+.4,z+.6,'mulde');if(v.brenner){B.scheibe(X,y,br-1.2,z+.7,z+.8,v.brenner>1?'glut2':'glut1','fire');B.scheibe(X,y,(br-1.2)*.68,z+.9,z+1,v.brenner>1?'glut3':'glut2','fire');if(v.brenner>2)B.scheibe(X,y,(br-1.2)*.36,z+1.1,z+1.2,'glut4','fire')}}
 if(H-bo>12)band(c,bo+4,H-5,z1);for(const m of neu?[c-6,c+6]:[c])band(m,Math.max(H+1,K-5-4*Math.floor((K-6-H)/4)),K-5,t1,1.5);
 // Rauchgas: Kanal vom Turm zum Schornstein
 {const[x,z]=o.sch;if(x>x1){const a=z-4,y=46;k.O();b(x1,x-4,y,y+9,a,a+8,'grau');linie(x1,x-4,y+8,y+9,a+8,a+8.2,'hell');for(let q=x1+5;q<x-6;q+=6)linie(q,q+1,y,y+9,a+8,a+8.3,'grauD')}else{k.O();b(x-4,x+4,H-14,H-5,z+3,z0,'grau')}}
 // ---- Speisewasserbehaelter mit Schauglas, Leitungen
 const[wx,wz,wr,wh]=o.tank,[h0,h1,d0,d1,hh]=o.halle;ROHRE[R](T,B,{x0,x1,z1,c,bd,bo,wx,wz,hh});
 B.tank(wx,wz,wr,wh,{pal:'speise',naht:10});{const z=wz+wr*.62;b(wx-2.2,wx+2.2,6,wh-7,z,z+.4,'tief');b(wx-1.1,wx+1.1,7,wh-12,z+.4,z+.5,'glas','cable',{uv:()=>[0,1]})}
 if(s>1){PLAN[R](T,s);for(const q of KUEHL[R][s]||[])T.turm(...q);if(s>2)T.oberlicht(hh+2.4,neu?'gold':'hell',OBER[R][s])}
 // ---- Halle mit offener Front, darin die lange Turbine: Hochdruck, Mitteldruck, Niederdruck, Generator
 B.halle(h0,h1,d0,d1,hh,{wand:'gruenD',dach:'grauD',kante:'creme'});
 {const t=hh-4.5,m=t/2+1,q=t/12.5;b(h0+3,h1-3,2,t,d1,d1+.3,'tief');const l=h1-h0-8,X=h0+4;let x=X;for(const[w,r,p]of[[.13,3.6,'orange'],[.03,1.8,'grau'],[.15,4.8,'grau'],[.03,1.8,'grau'],[.28,5.8,'hell'],[.05,2,'orangeD'],[.25,5.2,'gruen'],[.08,2.8,'grauD']]){k.O();walze(T,x,x+w*l,m,d1+2.6,r*q,p);x+=w*l}
  for(let i=0;i<6;i++){const a=X+l*(i+.5)/6;b(a-2,a+2,hh-3.6,hh-1.6,d1+.3,d1+.5,an?'licht1':'schieferD',an?'win':'werk')}b(h0+2,h1-2,0,2.6,d1,d1+5,'sockelD')}
 // ---- Stromschiene und Isolatoren, hell je nach Last, genau wie am Kraftwerk 2
 const[s0,s1,u0,u1]=o.schiene;k.O();b(s0,s1,0,4,u0,u1,'grauD');const q=s1-s0>u1-u0;linie(s0+1,s1-1,4,4.1,u0+1,u1-1,['gummi','orangeD','orange','gold'][an]);if(an>1)q?linie(s0+1,s1-1,4.1,4.2,u0+1,u0+2,an>2?'creme':'gold'):linie(s0+1,s0+2,4.1,4.2,u0+1,u1-1,an>2?'creme':'gold');
 for(let i=0;i<4;i++)R=='S'?B.isolator(i*32+16,93):R=='N'?B.isolator(i*32+16,7):B.isolator(119.04,i*25+12.5)};
const walze=(T,...a)=>T.walze(...a);
export function bilder(){const o={kohle:0,staub:0,glut:0,brenner:0},L=[];for(const R of DIRS)for(let s=1;s<=6;s++){const n='kraftwerk3_'+R,layers=[];
 if(s==1)for(const q of['kohle','staub'])for(let i=1;i<5;i++)layers.push([`${n}_${q}_${i}`,{...o,[q]:i},'eigen']);
 for(const q of['glut','brenner'])for(let i=1;i<4;i++)layers.push([`${n}_${s}_${q}_${i}`,{...o,[q]:i}]);
 L.push({name:`${n}_${s}`,w:4,d:4,h:3.4,links:100,ext:6.4,base:o,build:(k,v)=>kraftwerk3(k,R,v,s),layers})}return L}
// Muendung des Schornsteins und der Kuehltuerme, Bildpunkte ab der linken oberen Ecke, fuer game/pixel/werk.json
const je=f=>Object.fromEntries(DIRS.map(R=>[R,f(R,x=>R=='W'?128-x:x)])),oben=(s,m)=>([x,z,h])=>[m(x),z-h];
export const punkte=()=>({kraftwerk3:{rauch:je((R,m)=>[oben(0,m)(ORT[R].sch)]),dampf:Object.fromEntries([5,6].map(s=>[s,je((R,m)=>KUEHL[R][s].map(([x,z,r,h])=>[m(x),z-h]))]))}});
