// Kraftwerk 2 (4 x 4) im Stil des Kraftwerks: zwei Kammern (Kohle, Kohlenstaub), Backsteinhaus mit Rost fuer Kohle und drei runden Brennern fuer Staub, zwei Schornsteine, Maschinenhalle
// Sechs Ausbaustufen. Stufe 1 ist der Kern und steht in jeder Stufe gleich: Eingang, Kammern, Haus mit Rost und Brennern, Schornsteine, Halle, Stromschiene, Isolatoren. Was dazukommt, steht in PLAN
// Lagen: kraftwerk2_{R}_{Stufe}, _glut_{1-3} (Rost), _brenner_{1-3} (Brenner) je Stufe, kraftwerk2_{R}_kohle_{1-4} und _staub_{1-4} fuer alle Stufen. Nicht in der Galerie, deshalb nach dem Kraftwerk der Galerie gezeichnet
import * as THREE from 'three';
import {bau,DIRS,FARBEN as F,SHADER} from './bau.js';
export {SHADER};export const FARBEN={...F,mehl:'#5d5450',mehlL:'#776b64'},N=340;
const ORT={E:{x0:41,x1:87,z0:13,z1:44,H:30,G:12,sch:[[95,15.5],[109,24]],SH:57,halle:[44,88,65,89,13],gen:[93,84],kohle:[10,35,3,48,10],staub:[10,35,51.5,97,10],schiene:[112,116,8,90]},
 S:{x0:14,x1:60,z0:46,z1:66,H:18,G:9,sch:[[105.6,45],[119,45]],SH:42,halle:[76,120,57,76,9],gen:[67,80],kohle:[3,63,7,25,8],staub:[65,125,7,25,8],schiene:[12,116,83,87]},
 N:{x0:16,x1:60,z0:33,z1:56,H:20,G:9,sch:[[69,46],[82,46]],SH:40,halle:[90,124,31,55,10],gen:[74,31],kohle:[3,63,75,93,8],staub:[65,125,75,93,8],schiene:[12,116,12.5,16.5]}};
// Oberkante des Hausdachs bei x
const first=({x0,x1,H,G},x)=>{const c=(x0+x1)/2,e=(x1-x0)/2+2,a=2+H+.8,z=2+H+G+3;return z-(z-a)*Math.min(1,Math.abs(x-c)/e)};
// ---- Technik der Stufen. T = Bauteile, B = Baukasten, an = wie hell Fenster und Rohre sind
export const technik=(k,B,an)=>{const{b,linie,rund,rohr,tank}=B;
 // Lueftergehaeuse wie am Kraftwerk 1: rad = [x, y, halbe Breite]
 const saug=(x0,x1,z0,z1,y0,y1,rad)=>{k.O();b(x0,x1,y0,y1,z0,z1,'kasten');b(x0+1.5,x1-1.5,y1,y1+.3,z0+1.5,z1-1.5,'grauD');linie(x0+1,x1-1,y1-1,y1,z1,z1+.3,'hell');for(const[x,y,h=5.5]of rad){const X=B.sx(x);k.box(X/32,(y-h)/20,(z1+.15)/25,2*h/32,2*h/20,.02,'fluegel','eigen2',{uv:(p,i)=>[p.getX(i)*32-X,p.getY(i)*20-y].map(a=>a*4.9/h)})}};
 // Rauchgasfilter: stehende Kammern mit Schlitzen, unten spitze Trichter, oben Luken
 const filter=(x0,x1,z0,z1,y0,y1,n)=>{const q=(x1-x0)/n;k.O();b(x0+1,x1-1,y0-5,y0,z0+1,z1-2,'tief');for(let i=0;i<n;i++)B.vieleck([[x0+i*q+.5,y0],[x0+(i+1)*q-.5,y0],[x0+(i+.5)*q+1,y0-5],[x0+(i+.5)*q-1,y0-5]],z1-2,z1-.5,'grau');
  k.O();b(x0,x1,y0,y1,z0,z1,'gruen');for(let i=0;i<n;i++){const a=x0+i*q;if(i)linie(a-.5,a+.5,y0,y1,z1,z1+.3,'tief');for(let y=y0+2;y<y1-3;y+=3)linie(a+1.5,a+q-1.5,y,y+1,z1,z1+.3,'gruenD')}linie(x0,x1,y1-1,y1,z1,z1+.4,'hell');b(x0+1.5,x1-1.5,y1,y1+.3,z0+1.5,z1-1.5,'gruenD');for(let i=0;i<n;i++)B.luke(x0+(i+.5)*q,y1+.3,(z0+z1)/2,2.6,2)};
 // Steg rings um etwas Rundes wie am Kraftwerk 1, Pfosten nur an den Enden
 const buehne=(x,z,r,y,u=3,links=u)=>{k.O();const q=z+r*.78,a=x-r-links,e=x+r+u;linie(a,e,y+5,y+6,q,q+1,'gold');linie(a,e,y,y+1,q,q+1,'orange');for(const m of[a+1,e-1])linie(m-.5,m+.5,y+1,y+5,q,q+.9,'grauD')};
 const kolonne=(x,z,r,y1)=>{k.O();rund(x,z,r,0,y1,'gruen',{naht:12});rund(x,z,r+.3,y1-5,y1,'orangeD');B.deckel(x,z,r,y1,'grauD');buehne(x,z,r,y1-13,2)};
 // Kuehlturm wie am Kraftwerk 1: unten breit, Taille, oben weiter Rand mit offener dunkler Muendung
 // fuss < 1 = schmaler Fuss, wo er zwischen zwei Isolatoren steht, kr = Hoehe des orangen Kragens, weit 0 bis 1 = wie wenig Taille
 const turm=(x,z,r,y1,fuss=1,{kr=5,weit=0}={})=>{k.O();const t=q=>q+(1-q)*weit,P=[[0,fuss],[.2,Math.min(.9,fuss)],[.42,t(.78)],[.6,t(.69)],[.72,t(.67)],[.84,t(.72)],[.95,t(.86)]],FL=.62,X=B.sx(x)/32,Q=z/25,g=new THREE.LatheGeometry(P.map(([h,q])=>new THREE.Vector2(r*q/32,h*y1/20)),48);g.scale(1,1,FL);g.translate(X,0,Q);k.add(g,'turm','eigen1',{uv:(p,i)=>{const a=p.getX(i)-X,c=(p.getZ(i)-Q)/FL;return[a/Math.max(1e-4,Math.hypot(a,c)),0]}});
  rund(x,z,r*t(.78),y1-4-kr,y1-4,'orange',{r1:r*t(.87)});rund(x,z,r*.94,y1-3,y1,'grauD',{r1:r,type:'werk'});rund(x,z,r,y1,y1+.2,'hell',{type:'werk'});rund(x,z+.4,r-2.2,y1+.3,y1+.4,'tief',{type:'flat',fl:FL*.94})};
 // Oberlicht auf der Halle: schmaler zweiter Stock mit Fensterband
 const oberlicht=(y0,kante,[x0,x1,z0,z1,y1,n,r])=>{B.halle(x0,x1,z0,z1,y1,{y0,wand:'gruenD',dach:'grauD',kante});const h=(y1-y0-1.5)/r;for(let i=0;i<r;i++)B.fenster(x0+3,x1-3,y0+1.8+i*h,h-2,z1,n,an)};
 const kamin=(x,z,y,h=2.6)=>{k.O();rund(x,z,3,y,y+h,'grau',{type:'werk'});rund(x,z,1.8,y+h,y+h+.2,'tief',{type:'werk'})};
 // Kesselturm: das hohe Stahlhaus ueber dem hinteren Teil des Backsteinhauses. neu = letzter Ausbau, licht = Mitten der Lichtbaender
 const kessel=([x0,x1,z0,z1,y0,y1],neu,licht)=>{const c=(x0+x1)/2;k.O();b(x0,x1,y0,y1,z0,z1,neu?'gruen':'hell');if(!neu)linie(x0,x1,y0,y1-3,z1,z1+.1,'hell');
  for(let x=x0+4;x<x1-2;x+=neu?3:4)linie(x-.5,x+.5,y0,y1-4,z1,z1+.2,neu?'gruenD':'blechN');
  for(const s of[x0,x1-2])linie(s,s+2,y0,y1-3,z1,z1+.3,neu?'orangeD':'grauD');if(!neu)for(const s of[x0,x1-1])linie(s,s+1,y0,y1-3,z1,z1+.4,'tief');
  linie(x0,x1,y1-3,y1-1,z1,z1+.5,'orange');linie(x0,x1,y1-1,y1,z1,z1+.6,'gold');
  b(x0+1.5,x1-1.5,y1,y1+.3,z0+1.5,z1-1.5,'grauD');
  // Lichtband ueber die ganze Hoehe, im letzten Ausbau zwei schmale
  for(const m of licht||(neu?[c-4.5,c+4.5]:[c])){b(m-3,m+3,y0,y1-5,z1,z1+.4,'tief');for(let y=y1-9,i=0;y>y0;y-=4,i++)b(m-2,m+2,y,y+3,z1+.4,z1+.6,an?(i%3<2?'licht1':'licht2'):'schieferD',an?'win':'werk')}
  const t=z1-z0;for(const q of x1-x0>26?[-9,0,9]:[-5,5])kamin(c+q,z0+Math.max(t/2,4.5),y1+.3,t<10?1.4:2.6)};
 return{...B,saug,filter,buehne,kolonne,turm,oberlicht,kessel}};
// Oberlicht auf der Halle je Richtung und Stufe: [x0, x1, z0, z1, Hoehe, Fenster, Reihen]
const OBER={E:{3:[51,81,69,80,24,5,1],5:[48,84,70,82,25,6,1],6:[48,84,73,84,28,6,2]},S:{3:[81,113,60,70,19,6,1],5:[77.5,114,60,71,20,7,1],6:[77.5,114,60,71,24,7,2]},N:{3:[92.5,114,34,44,21,4,1],5:[91.5,114.5,35,46,22,5,1],6:[91.5,114.5,35,46,24,5,2]}};
for(const R in OBER)OBER[R][4]=OBER[R][3];
// Kuehltuerme je Richtung und Stufe: [x, z, Radius, Hoehe, schmaler Fuss]. Daraus entstehen auch die Muendungen fuer den Dampf
const TURM={E:{5:[[101,7,13,60]],6:[[101,7,14,62],[77,5,15,70]]},S:{5:[[77,50,10,28.5]],6:[[95,43,9,22],[77,50,10,28.5]]},N:{5:[[96,7.5,13,54,.86]],6:[[96,7.5,14,56,.8],[64,7.5,14,64,.8]]}};
// Kesselturm je Richtung und Stufe: [x0, x1, z0, z1, unten, oben]. Nach Sueden hoechstens z0 - oben = 15, sonst verdeckt er die Kohlekammer
const KESSEL={E:{5:[47,71,14,28,26,62],6:[46.5,76.5,13,28,26,66]},S:{5:[39,60.5,53,61,16,37],6:[28.5,60.5,55,62,16,40]},N:{5:[21.5,42.5,33,46,20,50],6:[21.5,42.5,33,46,20,60]}};
const PLAN={
 E:(T,s)=>{const{rohr,tank,balken,linie}=T; // nach Westen gespiegelt
  T.saug(97,111,27,37,0,s<4?19:17,[[104,s<4?10:9,5.5]]);
  // Tanks hinter dem First, damit die Achse des Wasseranschlusses (x = 80) frei bleibt
  if(s<5){tank(64,6,6,49);rohr(8,[[64,51],[64,57],[72.5,57],[72.5,34]])}
  if(s>2&&s<5)tank(51,6,6.5,52,{band:'orange'});
  if(s>3){T.filter(97,111,26,37,22,37,2);for(const[x,z]of[[95,15.5],[109,24]])T.buehne(x,z,5.2,42)}
  if(s==4||s==5)tank(40,6,4,57,{pal:'gruen',band:'orange'});
  if(s>5)T.kolonne(40,6,4,61);
  if(s>2){
   // Rohrbuendel: ein Querrohr vor dem Haus, davon Dampf (orange) und Wasser (Stahl) gerade zum Generator
   const n=s>3?[[102.5,'blechN','hell'],[108.5,'orange','gold']]:[[102.5,'blechN','hell']],e=n.at(-1)[0]+2.5;balken([91,3,48],[e,3,48],5,7,'grau');linie(91,e,6.5,6.7,46.5,47.5,'hell');for(const[x,p,h]of n){balken([x,3,50.5],[x,3,70],4,6,p);linie(x-1.5,x-.5,6,6.2,50.5,70,h)}}},
 // Nach Sueden liegen die Kammern hinten: nichts ragt ueber ihre Vorderkante (z - Hoehe mindestens 15)
 S:(T,s)=>{const{rohr,tank}=T;
  T.saug(104.5,120.5,49,55.5,0,s<4?31:16,s<4?[[112.5,24,5.5]]:[]);
  if(s<5){tank(76,46,6,24);rohr(49,s<3?[[76,26],[76,31],[88,31],[88,2]]:[[76,26],[76,32],[88,32],[88,28]])}
  if(s>2&&s<5)tank(88,38,7,17,{band:'orange'});
  if(s>3){T.filter(104.5,120.5,49,55.5,16,27,2);T.buehne(105.6,45,5.2,27,3,.5);T.buehne(119,45,5.2,27);tank(7.5,38,4.5,s>5?20:17,{pal:'gruen',band:'orange'})}
  if(s>2)for(const[z,a]of s>3?[[57,'orange'],[62.5,'stahl'],[68,'orange']]:[[59,'stahl'],[65,'orange']])rohr(z,[[61,9],[75,9]],a,5)},
 N:(T,s)=>{const{rohr,tank}=T;
  T.saug(89,106,20,30,0,s<4?33:20,s<4?[[97.5,25,5.5]]:[]);
  if(s<6){tank(66,24,5.5,36);rohr(26,[[66,38],[66,43],[73,43],[73,18]])}
  if(s>2&&s<5)tank(32,8,7,40,{band:'orange'});
  if(s>3){T.filter(89,106,20,30,24,42,2);for(const[x,z]of[[69,46],[82,46]])T.buehne(x,z,5.2,31);tank(7,17,4,s>5?46:34,{pal:'gruen',band:'orange'})}
  if(s>2)for(const[y,a]of[[5,'stahl'],[11,'orange'],[17,'stahl']].slice(0,s-1))rohr(50,[[61,y],[90,y]],a,5)}};
KESSEL.W=KESSEL.E;PLAN.W=PLAN.E;TURM.W=TURM.E;OBER.W=OBER.E;
const kraftwerk2=(k,R,v,s)=>{const B=bau(k,{W:4,m:R=='W'}),o=ORT[R=='W'?'E':R],{b,linie,rund}=B,{x0,x1,z0,z1,H,G}=o,c=(x0+x1)/2,w=(x1-x0)/2,an=v.glut||v.brenner||0;B.grund();B.eingang(R);
 B.kasten(...o.kohle,'kohle',v.kohle,4);B.kasten(...o.staub,'kohle',0,4,{rand:'creme'});
 // Staub liegt glatt: eine Flaeche mit weichen Huegeln
 if(v.staub){k.eigen(1);const[a,e,f,g,h]=o.staub,lv=h*(.18+.7*v.staub/4),q=.45+.55*v.staub/4,X=(a+e)/2,Z=(f+g)/2,wx=(e-a)/2-3.4,wz=(g-f)/2-3;k.O();b(X-wx*q,X+wx*q,2,lv,Z-wz*q,Z+wz*q,'mehl','staub');const lang=e-a>g-f,m=lang?5:4;for(let i=0;i<m;i++){const u=(i-(m-1)/2)*2/m*q;k.ball(B.sx(X+(lang?u*wx:0))/32,(lv-.6)/20,(Z+(lang?0:u*wz))/25,Math.min(wx/32,wz/25)*.9*q,i%2?'mehl':'mehlL','staub',{s:[1,.25,.8],same:i})}k.eigen(0)}
 // Schornsteine: hell und orange gestreift wie beim Kraftwerk, bleibende Hoehe fuer den Rauch
 for(const[x,z]of o.sch){k.O();let y=0;const n=7,t=(o.SH-3-8)/(n-1);for(let i=0;i<n;i++){const e=i?y+t:8;rund(x,z,5.2,y,e,i%2?'orange':'hell');y=e}rund(x,z,6.6,o.SH-3,o.SH,'grauD');rund(x,z,5,o.SH,o.SH+.1,'tief',{type:'flat'})}
 // Haus mit Giebel. Nach Sueden ist das Dach hinter dem Kesselturm weg, sonst stuende es darueber hinaus
 const turm=KESSEL[R][s];
 k.O();b(x0,x1,0,2+H,z0,z1,'wand','eigen2');const f=(u0,u1,y0,y1,pal,type='werk',q=.3)=>b(c+u0,c+u1,2+y0,2+y1,z1-.1,z1+q,pal,type,{same:1});
 f(-w,w,0,2,'ziegelD');f(-w,w,H-1,H,'tief','werk',.5);B.vieleck([[c-w,2+H],[c+w,2+H],[c,2+H+G]],z0,z1,'giebel');
 const e=w+2,yE=2+H-1.2,yF=2+H+G+1;for(const s of[-1,1]){const V=[[c+s*e,yE],[c,yF],[c,yF+2],[c+s*e,yE+2]];const pal=s*(R=='W'?-1:1)<0?'dachL':'dachR',uv=(p,i)=>[p.getX(i)*32-B.sx(c),0];
  if(R=='S'&&turm){const[a,d]=s<0?[c-e,c]:[c,c+e],X=[a,...turm.slice(0,2).filter(x=>x>a&&x<d),d];for(let i=1;i<X.length;i++){const p=X[i-1],q=X[i],weg=p>=turm[0]&&q<=turm[1];B.vieleck([[p,first(o,p)-2],[q,first(o,q)-2],[q,first(o,q)],[p,first(o,p)]],weg?turm[2]+1:z0-1,z1+1,pal,'eigen2',{uv,same:i>1})}}
  else B.vieleck(V,z0-1,z1+1,pal,'eigen2',{uv});
  // Anschluss am Kesselturm: dunkle Kante, die der Schraege folgt
  if(turm){const[a,d]=(s<0?[turm[0],Math.min(c,turm[1])]:[Math.max(c,turm[0]),turm[1]]);if(d>a)B.vieleck([[a,first(o,a)-1],[d,first(o,d)-1],[d,first(o,d)+1],[a,first(o,a)+1]],turm[3]+.6,turm[3]+1.8,'tief','cable',{uv:()=>[0,1],same:1})}
  B.vieleck([[c+s*e,yE-.6],[c,yF-.6],[c,yF+2.2],[c+s*e,yE+2.2]],z1+1,z1+1.8,'gold')}
 b(c-1,c+1,yF+1,yF+2.4,R=='S'&&s>5?turm[3]:z0-1,z1+1,'hell');
 const gy=2+H+G*.42;B.scheibe(c,gy,3,z1,z1+.3,'grau');B.scheibe(c,gy,2,z1+.3,z1+.4,an?'licht1':'tief',an?'win':'werk');
 // unten der Rost fuer Kohle, darueber drei runde Brenner fuer Staub
 const rh=Math.round(H*.36),by=2+rh+3+(H>25?7:4.2),br=H>25?4.6:3.4;f(-w*.62-2,w*.62+2,0,rh+2,'grau');f(-w*.62-1,w*.62+1,0,rh+1,'tief','werk',.35);const n=6,L=w*1.24/n;
 for(let i=0;i<n;i++){const u=-w*.62+i*L;f(u+.7,u+L-.7,1,rh,'mulde','werk',.4);if(v.glut){const hh=(rh-1)*[0,.4,.7,1][v.glut]*(i%2?1:.82);f(u+.7,u+L-.7,1,1+hh,v.glut>1?'glut2':'glut1','fire',.45);f(u+.7,u+L-.7,1,1+hh*.6,v.glut>1?'glut3':'glut2','fire',.5);if(v.glut>2)f(u+.7,u+L-.7,1,1+hh*.35,'glut4','fire',.55)}}
 for(let i=-1;i<2;i++){const X=c+i*w*.6;B.scheibe(X,by,br+1,z1,z1+.6,'tief');B.ring(X,by,br,br-1.3,z1+.6,z1+1.6,'grau');B.scheibe(X,by,br-1.2,z1+.6,z1+.8,'mulde');if(v.brenner){B.scheibe(X,by,br-1.2,z1+.9,z1+1,v.brenner>1?'glut2':'glut1','fire');B.scheibe(X,by,(br-1.2)*.68,z1+1.1,z1+1.2,v.brenner>1?'glut3':'glut2','fire');if(v.brenner>2)B.scheibe(X,by,(br-1.2)*.36,z1+1.3,z1+1.4,'glut4','fire')}}
 if(H>25)for(const s of[-1,1]){const u=s*w*.82;f(u-2.5,u+2.5,3,10,'tief','werk',.35);for(let i=0;i<2;i++)f(u-1.5,u+1.5,4+i*3,6+i*3,an?(i?'licht1':'licht2'):'schieferD',an?'win':'werk',.4)}
 // Staubleitung: creme, von der Staubkammer zu den Brennern. Dampfleitung: orange, vom Haus zur Halle
 const zl=z1+5.5,yl=by+br+6.5,xr=c+w*.6;for(let i=-1;i<2;i++)b(c+i*w*.6-1.5,c+i*w*.6+1.5,yl-5,yl,zl-1.5,zl,'hell');
 if(R=='E'||R=='W'){B.rohr(zl,[[30,5],[30,yl],[xr,yl]],'creme');B.steig([24,10,20],[43,31,20]);k.O();b(37,45,26,37,12,28,'kasten');b(36,46,37,38.6,11,29,'grauD');B.rohr(41,[[86,23],[95,23],[95,3]],'orange',6);B.balken([95,3,41],[95,3,70],6,6,'orange');linie(93,94,6,6.2,42,70,'gold')}
 else if(R=='S'){k.O();B.balken([66,4,25],[66,4,zl],5,5,'hell');linie(64.5,65.5,6.5,6.7,26,zl,'creme');B.rohr(zl,[[66,3],[66,yl],[c-w*.6,yl]],'creme');B.steig([22,8,20],[22,20,48],11)}
 else{B.rohr(zl,[[67,3],[67,yl],[c-w*.6,yl]],'creme');k.O();B.balken([67,3,zl],[72,3,78],5,5,'hell');B.steig([9,8,80],[9,22,50],10);k.O();b(3.5,15,14,26,38,50,'kasten');b(2.5,16,26,27.6,37,51,'grauD')}
 // Maschinenhalle und Generator
 if(s>1){const T=technik(k,B,an);PLAN[R](T,s);if(turm)T.kessel(turm,s>5,R=='S'?{5:[54],6:[46,54.5]}[s]:0);for(const q of TURM[R][s]||[])T.turm(...q);if(s>2)T.oberlicht(o.halle[4]+2.4,s>4?'gold':'hell',OBER[R][s])}
 const[a0,a1,t0,t1,hh]=o.halle,[l0,l1,d0,d1,vy]=OBER[R][s]||o.halle;B.halle(a0,a1,t0,t1,hh,{wand:'gruenD',dach:'grauD'});B.fenster(a0+5,a1-5,3,Math.min(6,hh-5),t1,7,an);{const L=l1-l0,Z=(d0+d1)/2,e=L<33?3:3.6;for(const q of L<28?[.3,.7]:[.25,.5,.75]){const X=l0+L*q;k.O();rund(X,Z,e,vy+2.4,vy+5,'grau',{type:'werk'});rund(X,Z,e-1.2,vy+5,vy+5.2,'tief',{type:'werk'})}}
 {const[x,z]=o.gen,r=R=='E'||R=='W'?8:6;B.trommel(x,r+2,z,r,[R=='S'?8:11,1.5,4],4,s>4?'gruen':'grau','orange')}
 // Stromschiene und Isolatoren, hell je nach Last
 const[s0,s1,u0,u1]=o.schiene;k.O();b(s0,s1,0,4,u0,u1,'grauD');const q=s1-s0>u1-u0;linie(s0+1,s1-1,4,4.1,u0+1,u1-1,['gummi','orangeD','orange','gold'][an]);if(an>1)q?linie(s0+1,s1-1,4.1,4.2,u0+1,u0+2,an>2?'creme':'gold'):linie(s0+1,s0+2,4.1,4.2,u0+1,u1-1,an>2?'creme':'gold');
 for(let i=0;i<4;i++)R=='S'?B.isolator(i*32+16,93):R=='N'?B.isolator(i*32+16,7):B.isolator(119.04,i*25+12.5)};
export function bilder(){const o={kohle:0,staub:0,glut:0,brenner:0},L=[];for(const R of DIRS)for(let s=1;s<=6;s++){const n='kraftwerk2_'+R,layers=[];
 if(s==1)for(const q of['kohle','staub'])for(let i=1;i<5;i++)layers.push([`${n}_${q}_${i}`,{...o,[q]:i},'eigen']);
 for(const q of['glut','brenner'])for(let i=1;i<4;i++)layers.push([`${n}_${s}_${q}_${i}`,{...o,[q]:i}]);
 L.push({name:`${n}_${s}`,w:4,d:4,h:3.4,links:60,ext:5.6,base:o,build:(k,v)=>kraftwerk2(k,R,v,s),layers})}return L}
// Muendungen der Schornsteine und Kuehltuerme, Bildpunkte ab der linken oberen Ecke, fuer game/pixel/werk.json
const je=f=>Object.fromEntries(DIRS.map(R=>[R,f(R=='W'?'E':R,x=>R=='W'?128-x:x)]));
export const punkte=()=>({kraftwerk2:{rauch:je((R,m)=>ORT[R].sch.map(([x,z])=>[m(x),z-ORT[R].SH])),dampf:{5:je((R,m)=>TURM[R][5].map(([x,z,r,h])=>[m(x),z-h])),6:je((R,m)=>TURM[R][6].map(([x,z,r,h])=>[m(x),z-h]))}}});
