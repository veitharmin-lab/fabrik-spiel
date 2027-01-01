// Oel, Teil 2: Kolonne, Dieselgeneratorfarm, Koker, Einpresssonde, Koks. Gleiche Einheiten wie ueberall: 1 Feld = 1, x nach rechts, z nach vorn, y nach oben
import * as THREE from 'three';
import {teile,DIRS,DX,DZ,P} from './teile.js';import {RUTSCHE} from './hallen.js';
import {dummy} from './welle1.js';
const HP=Math.PI/2,PX=1/32;
// ---- Rohre. Achse und Dicke am Feldrand sind fuer alle Stoffe gleich, damit jedes Rohr an jeden Flansch passt
export const ROHR={y:.125,r:.094,rf:.15};
const DICKE={rohoel:.094,schweroel:.142,diesel:.09,gas:.058},FARBE={rohoel:'rohoel',schweroel:'mantelO',diesel:'diesel',gas:'gasrohr'},ART={rohoel:'metal',schweroel:'blatt',diesel:'blatt',gas:'blatt'};
const V=p=>new THREE.Vector3(...p);
// Rohr durch Raumpunkte mit runden Boegen
const rohr=(k,pts,r,pal,type='metal',bog=.17)=>{if(!k.P)return;const c=new THREE.CurvePath(),q=pts.map(V);let a=q[0];for(let i=1;i<q.length-1;i++){const u=q[i-1].clone().sub(q[i]),w=q[i+1].clone().sub(q[i]),b=Math.min(bog,u.length()*(i==1?.95:.48),w.length()*(i==q.length-2?.95:.48));const A=q[i].clone().addScaledVector(u.normalize(),b),B=q[i].clone().addScaledVector(w.normalize(),b);if(a.distanceTo(A)>1e-4)c.add(new THREE.LineCurve3(a,A));c.add(new THREE.QuadraticBezierCurve3(A,q[i],B));a=B}if(a.distanceTo(q.at(-1))>1e-4)c.add(new THREE.LineCurve3(a,q.at(-1)));
 k.add(new THREE.TubeGeometry(c,Math.max(16,Math.round(c.getLength()*22)),r,12,false),pal,type)};
// Scheibe quer zu einer Achse (0 = x, 1 = y, 2 = z)
const ring=(k,p,achse,r,dick,pal,type='metal',o={})=>k.cyl(p[0],achse==1?p[1]-dick/2:p[1],p[2],r,r,dick,pal,type,{seg:20,...(achse==0?{rz:HP}:achse==2?{rx:HP}:{}),...o});
// Leitung eines Stoffs: Mantel mit Blechbaendern beim Schweroel, sonst glatt
const leitung=(k,stoff,pts,o={})=>{k.O();const r=o.r||DICKE[stoff];rohr(k,pts,r,FARBE[stoff],ART[stoff],o.bog||(stoff=='schweroel'?.2:.15));
 if(stoff=='schweroel')for(let i=0;i<pts.length-1;i++){const a=pts[i],b=pts[i+1],d=[0,1,2].map(j=>b[j]-a[j]),l=Math.hypot(...d),ax=d.findIndex(e=>Math.abs(e)>l*.98);if(ax<0||l<.5)continue;const n=Math.max(1,Math.round((l-.3)/.3));for(let j=0;j<n;j++){const t=(.22+(l-.44)*(n==1?.5:j/(n-1)))/l;ring(k,a.map((e,m)=>e+d[m]*t),ax,r+.012,.035,'mantelB')}}};
// Bernsteinring auf dem Dieselrohr
const bernstein=(k,p,ax)=>ring(k,p,ax,.115,.085,'bernstein','blatt');
// Flansch am Gebaeuderand. fl = [x,y,Seite] bei Blick nach Osten, wird mit d echt gedreht. Gibt Punktfunktion p(a = Abstand vom Rand nach innen, y, q = seitlich) zurueck
const flansch=(k,W,d,fl,stoff)=>{let[x,y,s]=fl;for(let i=0;i<d;i++)[x,y]=[W-1-y,x];s=(s+d)%4;const ax=s%2==0?0:2,n=[-DX[s],-DZ[s]],e=[x+.5+DX[s]*.5,y+.5+DZ[s]*.5],Y=ROHR.y;
 const p=(a,h=Y,q=0)=>[e[0]+n[0]*a+Math.abs(n[1])*q,h,e[1]+n[1]*a+Math.abs(n[0])*q];
 // Flansch aus zwei Scheiben mit Schraubenkranz und Blinddeckel, gleiche Masse wie an den Rohren aus Teil 1
 const fp=stoff=='rohoel'?'flanschR':'flansch';k.O();ring(k,p(.082),ax,ROHR.rf,.044,fp);ring(k,p(.029),ax,ROHR.rf*.97,.042,stoff=='rohoel'?'rohoel':'blind');
 for(let i=0;i<8;i++){const w=(i+.5)*Math.PI/4,u=Math.cos(w)*ROHR.rf*.76,h=Y+Math.sin(w)*ROHR.rf*.76;k.beam(p(.11,h,u),p(-.004,h,u),.036,.036,'schraube','metal',{same:i>0})}
 ring(k,p(0),ax,ROHR.rf*.36,.012,fp);
 if(stoff=='gas'){k.O();const c=p(.17);k.cyl(c[0],.02,c[2],.1,.075,.19,'gasrohrD','metal',{seg:18});k.cyl(c[0],.21,c[2],.075,DICKE.gas,.07,'gasrohr','blatt',{seg:18})}
 return{p,s,ax,n,x,y}};
// Gerader Stutzen vom Flansch nach innen und weiter durch die Punkte pts
const ablauf=(k,F,stoff,pts)=>{const h=F.p;leitung(k,stoff,[h(stoff=='schweroel'?.2:.12),...pts]);if(stoff=='schweroel'){k.O();ring(k,h(.17),F.ax,ROHR.r,.1,'steel');ring(k,h(.215),F.ax,DICKE.schweroel+.012,.04,'mantelB')}if(stoff=='diesel')bernstein(k,h(.24),F.ax)};
// Gas kommt von oben: senkrecht auf den Flansch herab
const gasab=(k,F,hoehe,pts)=>{const c=F.p(.17);leitung(k,'gas',[[c[0],.24,c[2]],[c[0],hoehe,c[2]],...pts])};
const boden=(k,W)=>k.box(W/2,0,W/2,W-.04,.05,W-.04,'concreteD','conc');
// Fettiger Fleck auf dem Beton
const fleck=(k,x,z,a,b)=>k.cyl(x,.05,z,a,a,.002,'oelfleck','conc',{seg:14,same:0});
// Schaltschrank, hier kommt die duenne Leitung vom Mast an. Gibt den Punkt fuer den Dachisolator zurueck
const schrank=(k,x,z,q=1)=>{k.O();k.box(x,.04,z,.4*q,.44*q,.3*q,'trafo','metal');k.box(x,.04+.44*q,z,.46*q,.05,.36*q,'steelD','metal');k.box(x,.04+.08*q,z+.155*q,.24*q,.26*q,.012,'motorD','flat',{b:0});return[x,.09+.44*q,z]};
// Gluehendes Fenster eines Ofens: dunkle Oeffnung, bei g > 0 Feuer darin
const feuer=(k,x,y,z,w,h,g,i=0)=>{k.box(x,y,z,w+.07,h+.06,.05,'steelD','metal',{b:0});k.box(x,y+.02,z+.026,w,h,.01,'dark','flat',{b:0});if(!g)return;const s=(g+i)%3;k.box(x,y+.02,z+.034,w,h*[.55,.75,.62][s],.006,'fire2','fire',{b:0});k.box(x+[-.02,.015,0][s],y+.02,z+.041,w*.62,h*[.38,.45,.3][s],.006,'fire3','fire',{b:0})};
// Runde Laufbuehne mit Gelaender um einen Turm
const buehne=(k,x,y,z,r,o={})=>{k.O();k.cyl(x,y,z,r,r,.05,'laufsteg','metal',{seg:32});k.O();const g=new THREE.TorusGeometry(r-.02,.017,6,36);if(k.P){g.rotateX(HP);g.translate(x,y+.23,z);k.add(g,'gelaender','blatt')}for(let i=0;i<10;i++){const a=i*Math.PI/5+.31;k.beam([x+Math.cos(a)*(r-.02),y+.04,z+Math.sin(a)*(r-.02)],[x+Math.cos(a)*(r-.02),y+.23,z+Math.sin(a)*(r-.02)],.025,.025,'gelaender','metal',{same:1})}};

// ---- Kolonne 3x3. Hoehe H, unten dick und dunkel, oben schlank und hell
const KO={H:4.05,fl:{rohoel:[0,1,2],schweroel:[2,2,0],diesel:[2,0,0],gas:[1,2,1]}};
// Je Richtung: Mitte des Turms, des Ofens, des Schaltschranks
const KP=[{t:[1.78,1.12],o:[.76,1.5],s:[.48,2.5]},{t:[2.18,1.22],o:[.77,.72],s:[2.1,2.62]},{t:[2.2,1.2],o:[2.34,2.35],s:[.55,1.62]},{t:[1.5,1.15],o:[1.5,2.18],s:[.5,2.45]}];
export const kolonne=(k,d,v)=>{boden(k,3);const[tx,tz]=KP[d].t,[ox,oz]=KP[d].o,H=KO.H;
 const F=Object.fromEntries(Object.entries(KO.fl).map(([n,f])=>[n,flansch(k,3,d,f,n)]));
 // Turm: drei Schuesse, dazwischen Kegel, Boeden als Ringe
 const R=y=>y<1.35?.42:y<1.5?.42-.06*(y-1.35)/.15:y<2.75?.36:y<2.9?.36-.05*(y-2.75)/.15:.31,T='blatt',G={seg:36};
 k.O();k.cyl(tx,.05,tz,.5,.49,.1,'concrete','conc',G);k.cyl(tx,.14,tz,.46,.43,.2,'steelD','metal',G);
 k.cyl(tx,.34,tz,.42,.42,1.01,'turmU',T,G);k.cyl(tx,1.35,tz,.42,.36,.15,'turmU',T,G);k.cyl(tx,1.5,tz,.36,.36,1.25,'turmM',T,G);k.cyl(tx,2.75,tz,.36,.31,.15,'turmM',T,G);k.cyl(tx,2.9,tz,.31,.31,H-2.9,'turmO',T,G);
 for(const y of[.62,1.0,1.32,1.98,2.3,2.62,3.3,3.62])k.cyl(tx,y,tz,R(y)+.02,R(y)+.02,.05,'boden','metal',G);
 k.ball(tx,H,tz,.31,'turmO',T,{s:[1,.62,1],seg:28});k.cyl(tx,H-.05,tz,.345,.345,.07,'boden','metal',G);
 for(const[y,r]of[[1.62,.5],[2.98,.45]])buehne(k,tx,y,tz,r);
 // Leitern zwischen den Laufbuehnen, Mannloch unten
 for(const[a,b,r,w]of[[.3,1.62,.45,.5],[1.67,2.98,.385,1.05]]){const e=[Math.sin(d==1?-w:d==3?-w:w*.4),Math.cos(d==1?-w:d==3?-w:w*.4)],x=tx+e[0]*r,z=tz+e[1]*r;k.O();for(const q of[-1,1])k.beam([x+q*.05,a,z],[x+q*.05,b,z],.022,.022,'gelaender','metal');for(let h=a+.08;h<b;h+=.1)k.box(x,h,z-.005,.1,.03,.015,'gelaender','metal',{b:0})}
 // Ofen: gemauerter Kasten mit Schuerloechern, kurzer Schornstein
 {const w=d==2?.72:.8,D=.62;k.O();k.box(ox,.04,oz,w,.5,D,'ofenstein','brick');k.box(ox,.52,oz,w+.06,.06,D+.06,'concrete','conc');for(const s of d==3?[-1,1]:[-1,0,1])feuer(k,ox+s*w*.3,.14,oz+D/2+.005,.14,.2,v.glut,s+1);
  k.O();k.stumpf(ox,.58,oz-.02,.62,.4,.28,.2,.2,'steelD','metal');k.cyl(ox,.76,oz-.02,.1,.09,.42,'steelD','metal',{seg:18});k.cyl(ox,1.16,oz-.02,.115,.115,.05,'chimBand','flat',{seg:18});k.cyl(ox,1.211,oz-.02,.075,.075,.004,'dark','flat',{seg:14})}
 // Kopf: T-Stueck, daraus geht das Gasrohr nach aussen und herab, die duenne Fackel nach oben
 const o=H+.36;k.O();k.cyl(tx,H+.17,tz,.1,.08,.1,'steel','metal',{seg:16});k.cyl(tx,H+.26,tz,.07,.07,.17,'gasrohr',T,{seg:14});k.O();k.cyl(tx,H+.42,tz,.04,.036,.6,'gasrohrD',T,{seg:10});k.cyl(tx,H+1.0,tz,.062,.078,.1,'steelD','metal',{seg:14});
 // Abgaenge: gh = Hoehe, auf der das Gas vom Turm zum Flansch geht. sr, di = Wege von Schweroel und Diesel ab Flansch, zuletzt der Austritt am Turm
 const u=.15,y=.125,gh=.52,W=[
  {ro:[[ox-.3,y,1.5]],ue:[[ox+.3,.36,oz-.12],[tx-.3,.36,oz-.12]],sr:[[2.47,u,2.5],[2.47,u,1.42],[2.47,.8,1.36],[tx+.2,.8,1.3]],di:[[2.44,y,.5],[2.44,y,.85],[2.44,2.2,.9],[tx+.2,2.2,1.05]],bz:[2.44,1.35,.89],ga:[[1.5,gh,1.68],[1.5,o,1.68],[tx,o,tz]]},
  {ro:[[1.5,y,.82],[ox+.3,y,.82]],ue:[[ox+.3,.38,.62],[1.72,.38,1.1]],sr:[[.5,u,2.2],[1.74,u,2.2],[1.8,.75,1.9],[2.02,.75,1.5]],di:[[2.5,y,1.9],[2.5,2.2,1.82],[2.35,2.2,1.4]],bz:[2.5,1.35,1.85],ga:[[1.78,gh,1.5],[1.78,o,1.62],[tx,o,tz]]},
  {ro:[[2.66,y,1.5],[2.66,y,2.2]],ue:[[2.3,.36,2.2],[2.3,.36,1.5]],sr:[[1.28,u,.5],[1.28,u,1.05],[1.62,.6,1.28],[2.05,.62,1.34]],di:[[1.84,y,2.5],[1.84,y,1.8],[1.84,2.2,1.72],[2.1,2.2,1.4]],bz:[1.84,1.35,1.75],ga:[[1.72,gh,.9],[1.72,gh,1.22],[1.72,o,1.22],[tx,o,tz]]},
  {ro:[[1.5,y,2.3]],ue:[[1.5,.36,2.0],[1.5,.36,1.4]],sr:[[2.5,u,1.3],[2.13,u,1.3],[2.13,.8,1.3],[1.7,.8,1.3]],di:[[.5,y,1.32],[.92,y,1.32],[.92,2.2,1.32],[1.3,2.2,1.25]],bz:[.92,1.35,1.32],ga:[[1.88,gh,1.62],[1.88,o,1.5],[tx,o,tz]]}][d];
 ablauf(k,F.rohoel,'rohoel',W.ro);leitung(k,'rohoel',W.ue);ablauf(k,F.schweroel,'schweroel',W.sr);ablauf(k,F.diesel,'diesel',W.di);bernstein(k,W.bz,1);gasab(k,F.gas,gh,W.ga);
 // Schellen halten das Gasrohr am Turm
 {const g=W.ga.at(-2);for(const h of[1.15,2.45,3.45])k.beam([g[0],h,g[2]],[tx,h,tz],.05,.04,'steelD','metal')}
 return{fackel:[tx,H+1.1,tz],dach:schrank(k,...KP[d].s)}};
// Flamme der Fackel, Punkt fuer Punkt gesetzt: 1 aussen, 2 Mitte, 3 Kern
const FLAMME=[['...1...','...1...','..121..','..121..','.1221..','.12321.','.123321','1233321','.123321','.123321','..1221.'],
 ['..1....','..11...','..121..','.1221..','.12221.','.12321.','1233321','1233321','.123321','.12321.','..121..'],
 ['.......','..1....','..11...','..121..','.12221.','.123221','1233321','1233321','1233321','.12321.','..121..'],
 ['....1..','...11..','..121..','..1221.','.12221.','.12321.','.123321','1233321','1233321','.123321','..1221.']];
const flamme=(ort,i)=>(q,{OX,OY,N})=>{const X=OX+Math.floor(ort[0]*32),Y=OY+Math.round(ort[2]*25-ort[1]*19.974);const C=[,[164,82,46],[209,128,63],[230,185,104]];FLAMME[i].forEach((z,r)=>[...z].forEach((c,s)=>{if(!(+c))return;const j=((Y-11+r)*N+X-3+s)*4;C[+c].forEach((e,m)=>q[j+m]=e);q[j+3]=255}))};

// ---- Dieselgeneratorfarm 3x3: zwei stehende Schiffsdiesel, laengs von hinten nach vorn. Das Schwungrad vorn laeuft in einem Kranz aus Kupferspulen, dort entsteht der Strom
// Ein Motor. x = Mitte, z0..z1 = Laenge des Blocks, zr = Ebene des Schwungrads, lauf 0..3, seite = Seite der Einspritzpumpen (-1 links, 1 rechts)
const NZ=4,motor=(k,x,z0,z1,zr,lauf,seite)=>{const L=z1-z0,m=(z0+z1)/2;k.O();k.box(x,.04,(z0+zr)/2+.06,.78,.1,zr-z0+.22,'concrete','conc');
 k.O();k.box(x,.13,m,.6,.36,L,'motorD','metal');k.box(x,.49,m,.5,.05,L-.04,'motorH','metal');k.box(x,.54,m,.4,.34,L-.08,'motor','metal');k.box(x,.88,m,.44,.04,L-.06,'steelD','metal');
 // Stirnseite: Lagerdeckel und Typenschild
 k.box(x,.56,z1-.035,.3,.26,.02,'motorH','flat',{b:0});k.box(x,.64,z1-.022,.16,.08,.01,'messing','flat',{b:0});
 // Vier Zylinderkoepfe, je ein Kipphebel quer darueber
 for(let i=0;i<NZ;i++){const z=z0+.08+(L-.16)*(i+.5)/NZ;k.O();k.box(x,.92,z,.36,.09,.17,'steel','metal');k.O();const w=Math.sin((lauf*Math.PI/2)+[0,Math.PI,HP,-HP][i])*.07;k.box(x,1.0,z,.06,.08,.07,'steelD','metal',{b:0});k.beam([x-.19,1.1-w,z],[x+.19,1.1+w,z],.075,.055,'messing','blatt');for(const s of[-1,1])k.box(x+s*.17,.99,z,.045,.1+s*w,.05,'chimBand','flat',{b:0})}
 // Einspritzpumpen aus Messing, eine je Zylinder, darunter die Kraftstoffleitung
 for(let i=0;i<NZ;i++){const z=z0+.08+(L-.16)*(i+.5)/NZ;k.O();k.box(x+seite*.27,.54,z,.09,.15,.1,'messing','metal')}
 // Auspuffsammler auf der anderen Seite
 const q=x-seite*.29;k.O();rohr(k,[[q,.72,z1-.12],[q,.72,z0+.02],[q,.95,z0-.16]],.085,'auspuff','metal',.12);for(let i=0;i<NZ;i++){const z=z0+.08+(L-.16)*(i+.5)/NZ;k.beam([x-seite*.16,.76,z],[q,.74,z],.07,.07,'auspuff','metal')}
 // Kranz mit Spulen, steht fest. Schwungrad mit sechs Speichen darin
 const y=.56,ra=.5,ri=.375;k.O();k.beam([x,y,z1-.02],[x,y,zr+.09],.07,1,'steel','metal',{round:1});
 for(const s of[-1,1]){k.O();k.box(x+s*.4,.13,zr,.16,.3,.2,'steelD','metal')}
 k.O();if(k.P){const g=new THREE.TorusGeometry(ra-.035,.055,8,48);g.scale(1,1,1.5);g.translate(x,y,zr);k.add(g,'steelD','metal')}
 for(let i=0;i<14;i++){const a=(i+.5)*Math.PI/7;k.beam([x+Math.cos(a)*(ra-.055),y+Math.sin(a)*(ra-.055),zr-.02],[x+Math.cos(a)*(ra-.055),y+Math.sin(a)*(ra-.055),zr+.1],.115,.075,'copper','metal',{same:i>0})}
 k.O();k.cyl(x,y,zr-.03,ri+.04,ri+.04,.02,'dark','flat',{rx:HP,seg:36});
 k.O();if(k.P){const g=new THREE.TorusGeometry(ri-.045,.05,8,40);g.translate(x,y,zr+.03);k.add(g,'schwung','blatt')}
 k.part();for(let i=0;i<3;i++){const a=i*Math.PI/3+lauf*Math.PI/12+.1;k.beam([x-Math.cos(a)*(ri-.06),y-Math.sin(a)*(ri-.06),zr+.04],[x+Math.cos(a)*(ri-.06),y+Math.sin(a)*(ri-.06),zr+.04],.06,.06,'schwung','blatt',{same:1})}
 k.O();k.cyl(x,y,zr+.07,.075,.075,.1,'messing','metal',{rx:HP,seg:18})};
// Isolator, Form und Masse wie teile.js. Bei N steht er im Schatten der Halle und braucht hellere Farben
const hellIsolator=(k,x,z)=>{k.O();k.box(x,0,z,.26,.14,.26,'concrete','conc');k.beam([x,.12,z],[x,.4,z],.09,.09,'steel','metal');for(let i=0;i<3;i++)k.cyl(x,.36+i*.11,z,.125-.012*i,.085,.085,'isoHell','fluegel',{seg:16});k.cyl(x,.68,z,.07,.07,.07,'isoKupfer','fluegel',{seg:12})};
export const motorenhalle=(k,d,v)=>{const t=teile(k),quer=d%2==0,X=x=>d==2?3-x:x;boden(k,3);const F=flansch(k,3,d,[0,1,2],'diesel');
 const xs=quer?[X(.98),X(1.98)]:d==1?[.78,2.22]:[.74,2.26],z0=1.0,z1=2.06,zr=2.26,hd=1.62,hz=[.12,.98];
 // Halle: Rueckwand, Dach auf Stuetzen. Bei S und N zwei Joche mit Durchgang, damit der Anschluss hinten zu sehen ist
 const joche=quer?[[Math.min(...xs)-.53,Math.max(...xs)+.53]]:d==1?[[.12,1.3],[1.7,2.88]]:[[.1,1.24],[1.76,2.9]];
 for(const[a,b]of joche){const c=(a+b)/2,w=b-a;k.O();k.box(c,.04,hz[0]+.07,w,hd-.04,.12,'ofenstein','brick');k.box(c,.05,1.5,w,.012,2.6,'hofD','conc',{b:0});
  for(const s of[-1,1]){k.O();k.box(c+s*(w/2-.05),.04,hz[1]-.05,.09,hd,.09,'steel','metal');k.box(c+s*(w/2-.05),.04,(hz[0]+hz[1])/2,.05,hd-.1,hz[1]-hz[0]-.2,'ofensteinD','brick')}
  k.O();k.box(c,hd,(hz[0]+hz[1])/2,w+.08,.07,hz[1]-hz[0]+.1,'turbineRoof','corr');k.box(c,hd-.05,hz[1]+.04,w+.08,.13,.06,'chimBand','flat');k.box(c,hd+.07,(hz[0]+hz[1])/2,w-.3,.09,.2,'roofBoiler','flat')}
 const seite=[-1,0,1,0][d],aus=[];
 xs.forEach((x,i)=>{const s=quer?seite:(d==1?1:-1)*(i?-1:1);motor(k,x,z0,z1,zr,v.lauf||0,s);
  // Auspuffrohr durch das Dach
  const q=x-s*.29,zq=.62;k.O();k.cyl(q,hd+.05,zq,.16,.16,.06,'steelD','metal',{seg:20});k.cyl(q,hd+.08,zq,.1,.1,.62,'auspuff','blatt',{seg:20});k.cyl(q,hd+.3,zq,.112,.112,.05,'steelD','metal',{seg:20});k.O();k.cyl(q,hd+.68,zq,.13,.13,.07,'chimBand','flat',{seg:22});k.cyl(q,hd+.751,zq,.09,.09,.004,'dark','flat',{seg:18});aus.push([q,hd+.75,zq])});
 // Diesel: vom Flansch an die Pumpen beider Motoren
 const y=.125,h=.34,pz=1.72;
 if(quer){const a=X(.98-.36),b=X(1.98-.36);ablauf(k,F,'diesel',[[X(.4),y,1.5]]);leitung(k,'diesel',[[X(.4),y,1.5],[X(.4),h+.1,1.5],[a,h+.1,1.5]],{r:.06});leitung(k,'diesel',[[X(.98+.3),h-.05,1.5],[b,h-.05,1.5]],{r:.06})}
 else if(d==1){ablauf(k,F,'diesel',[[1.5,y,1.5]]);leitung(k,'diesel',[[.78+.3,y+.05,1.5],[2.22-.3,y+.05,1.5]],{r:.075});k.O();k.cyl(1.5,.05,1.5,.13,.13,.24,'messing','metal',{seg:20})}
 else{ablauf(k,F,'diesel',[[1.5,y,2.74]]);leitung(k,'diesel',[[.2,h,1.3],[.2,y,1.3],[.2,y,2.7],[2.8,y,2.7],[2.8,y,1.3],[2.8,h,1.3]],{r:.06});for(const s of[-1,1])k.beam([1.5+s*1.3,h,1.3],[1.5+s*1.02,h,1.3],.05,1,'diesel','blatt',{round:1});k.O();k.cyl(1.5,.05,2.68,.12,.12,.2,'messing','metal',{seg:20})}
 // Strom: Kupferschiene von den Spulen zum Isolator, Isolator wie am Kohlekraftwerk
 const schiene=(a,b)=>{k.O();const q=a[0]==b[0];k.box((a[0]+b[0])/2,.05,(a[1]+b[1])/2,q?.1:Math.abs(a[0]-b[0])+.1,.15,q?Math.abs(a[1]-b[1])+.1:.1,'trafo','flat');k.beam([a[0],.25,a[1]],[b[0],.25,b[1]],.07,.07,'copper','metal')};
 if(quer){schiene([xs[0],2.52],[X(2.62),2.52]);schiene([X(2.62),2.52],[X(2.62),1.4]);for(const x of xs)k.beam([x,.25,2.52],[x,.2,2.34],.07,.07,'copper','metal');k.beam([X(2.62),.27,1.5],[X(2.72),.27,1.5],.07,.07,'copper','metal');t.isolator(X(2.72),1.5)}
 else if(d==1){schiene([.6,2.56],[2.4,2.56]);for(const x of xs)k.beam([x,.25,2.56],[x,.2,2.34],.07,.07,'copper','metal');k.beam([1.5,.27,2.56],[1.5,.27,2.72],.07,.07,'copper','metal');t.isolator(1.5,2.72)}
 else{hellIsolator(k,1.5,.28);schiene([1.5,.42],[1.5,2.2]);for(const s of[-1,1])k.beam([1.5,.25,2.2],[1.5+s*.3,.4,2.24],.07,.07,'copper','metal')}
 return{aus}};

// ---- Koker 4x4. Trommel A wird vom Ofen darunter beheizt und fuellt sich (Schaufenster), Trommel B wird aufgebohrt, der Koks bricht unten heraus und laeuft auf die Rutsche
const KF={schweroel:[0,1,2],diesel:[3,1,0],gas:[1,3,1]},KR=.54;
const KK=[{a:[.95,1.55],b:[2.5,1.55],s:[.45,3.4]},{a:[3.2,1.5],b:[1.7,1.5],s:[3.4,3.5]},{a:[3.2,1.5],b:[1.7,1.5],s:[3.4,3.45]},{a:[3.36,1.45],b:[2.22,1.45],s:[.55,2.9]}];
// Koksbrocken: kantig und matt, oben und vorn dunkle Poren. s = halbe Groesse, o.n = Bruchstuecke daneben, o.p = Poren
export const brocken=(k,x,y,z,s,o={})=>{if(!k.P)return;k.O();const teil=(X,Z,q,w,pal)=>k.at(X,y,Z,w,()=>{const h=q*k.rr(.95,1.2);k.stumpf(0,0,0,q*2,q*1.7,q*k.rr(1.35,1.6),q*k.rr(1.15,1.35),h,pal,'erz',q*k.rr(-.15,.15),-q*.1);k.part();for(let i=0;i<(o.p??2);i++){const oben=i%2==0;k.box(q*(i%4<2?-1:1)*k.rr(.1,.55),oben?h-.004:h*k.rr(.25,.5),oben?q*k.rr(-.3,.3):q*.8,.034,oben?.008:.036,oben?.042:.05,'koksP','flat',{b:0,same:1})}});
 teil(x,z,s,k.rr(-.5,.5),'koks');for(let i=0;i<(o.n||0);i++){const e=i?-1:1;teil(x+e*s*1.05,z+s*k.rr(.3,.6),s*k.rr(.5,.65),k.rr(-.7,.7),'koksD')}};
const koker=(k,d,v)=>{const t=teile(k);boden(k,4);const K=KK[d],y0=.98,yt=2.62,F=Object.fromEntries(Object.entries(KF).map(([n,f])=>[n,flansch(k,4,d,f,n)]));
 const trommel=(x,z)=>{const G={seg:40};k.O();k.cyl(x,y0-.28,z,.24,KR-.02,.3,'trommelD','metal',G);k.cyl(x,y0,z,KR,KR,yt-y0,'trommel','blatt',G);k.ball(x,yt,z,KR,'trommelO','blatt',{s:[1,.34,1],seg:32});
  for(const h of[y0+.02,y0+.42,y0+.84,y0+1.26,yt-.05])k.cyl(x,h,z,KR+.022,KR+.022,.06,'boden','metal',G);
  // Nieten auf den Baendern
  k.part();for(const h of[y0+.42,y0+.84,y0+1.26])for(let i=0;i<15;i++){const a=(i+.5)*Math.PI/15;k.box(x+Math.cos(a)*(KR+.03),h+.015,z+Math.sin(a)*(KR+.03),.03,.03,.02,'schraube','flat',{b:0,same:1})}};
 // Bohrgeruest: vier Beine, Streben, oben Kopf mit Seilrolle. dreh = 0..3 oder -1 (steht, Gestaenge hochgezogen)
 const geruest=(x,z,dreh)=>{const u=yt+.2,H=1.75,q=(s,h)=>s*(.4-.24*h);k.O();k.box(x,yt+.12,z,.98,.05,.92,'laufsteg','metal');k.box(x,yt+.171,z,.8,.004,.74,'boden','flat',{b:0});
  k.O();for(const a of[-1,1])for(const b of[-1,1])k.beam([x+q(a,0),u,z+q(b,0)*.9],[x+q(a,1),u+H,z+q(b,1)*.9],.06,.06,'gelaender','metal');
  for(const h of[.3,.62]){for(const b of[-1,1])k.beam([x+q(-1,h),u+H*h,z+q(b,h)*.9],[x+q(1,h),u+H*h,z+q(b,h)*.9],.05,.05,'gelaender','metal',{same:1});for(const a of[-1,1])k.beam([x+q(a,h),u+H*h,z+q(-1,h)*.9],[x+q(a,h),u+H*h,z+q(1,h)*.9],.05,.05,'gelaender','metal',{same:1})}
  for(const e of[-1,1])k.beam([x+q(e,.02),u,z+q(1,.02)*.9],[x+e*.05,u+H*.3,z+q(1,.3)*.9],.035,.035,'gelaender','metal',{same:1});
  k.O();k.box(x,u+H,z,.42,.07,.38,'steel','metal');k.O();k.cyl(x,u+H+.17,z+.06,.13,.13,.08,'steelD','metal',{rx:HP,seg:20});k.cyl(x,u+H+.17,z+.11,.05,.05,.03,'messing','metal',{rx:HP,seg:12});
  // Gestaenge mit Wendel: die dunklen Gaenge wandern nach unten, der Drehteller auf der Trommel dreht mit. Steht das Geruest, haengt nur die Krone oben am Seil
  const yo=u+H;if(dreh<0){k.O();k.beam([x,yo-.5,z],[x,yo,z],.02,1,'steelD','metal',{round:1});k.cyl(x,yo-.72,z,.1,.05,.24,'steel','metal',{seg:14});k.O();k.cyl(x,yt+.175,z,.2,.2,.05,'steelD','metal',{seg:24});return}
  k.O();k.cyl(x,yt+.2,z,.062,.062,yo-yt-.2,'gestaenge','blatt',{seg:12});k.part();for(let h=yo-.02-dreh*.06;h>yt+.36;h-=.24)k.beam([x-.035,h+.025,z+.06],[x+.035,h-.025,z+.06],.02,.1,'boden','flat',{same:1});
  k.O();k.cyl(x,yt+.175,z,.29,.29,.07,'steelD','metal',{seg:28});k.O();for(let i=0;i<4;i++){const a=i*HP+dreh*HP/4+.2;k.beam([x+Math.cos(a)*.08,yt+.27,z+Math.sin(a)*.08],[x+Math.cos(a)*.26,yt+.27,z+Math.sin(a)*.26],.08,.06,'messing','blatt',{same:i>0})}};
 // Trommel A: Ofen darunter, davor das Schaufenster
 const[ax,az]=K.a,[bx,bz]=K.b,w=1.12,D=1.1;
 k.O();k.box(ax,.04,az,w,.62,D,'ofenstein','brick');k.box(ax,.64,az,w+.08,.07,D+.08,'concrete','conc');for(const s of[[-1,0,1],[-1,0,1],[-1,0],[-1,0]][d])feuer(k,ax+s*.33,.16,az+D/2+.005,.2,.28,v.glut,s+1);
 trommel(ax,az);
 {const z=az+KR,h=y0+.2,H=1.22,W=.19;k.O();k.box(ax,h-.05,z-.02,W+.12,H+.1,.09,'steel','metal');k.box(ax,h,z+.03,W,H,.01,'dark','flat',{b:0});
  if(v.koks){const f=H*[0,.3,.62,.94][v.koks];k.box(ax,h,z+.036,W,f-.05,.006,'koks','fluegel',{b:0});k.seed(5+v.koks);k.part();for(let y=h;y<h+f-.06;y+=.1)for(const s of[-1,0,1])if(k.rr(0,1)<.6)k.box(ax+s*.062,y+k.rr(0,.04),z+.043,.034,.05,.004,k.rr(0,1)<.5?'koksP':'koksD','flat',{b:0,same:1});[.07,.02,.055].forEach((e,i)=>k.box(ax+(i-1)*.0625,h+f-.06,z+.043,.0625,e,.004,'koks','fluegel',{b:0,same:1}))}}
 geruest(ax,az,-1);
 // Trommel B auf vier Betonbeinen, unten offen
 k.O();for(const a of[-1,1])for(const b of[-1,1])k.box(bx+a*.47,.04,bz+b*.44,.18,.62,.18,'concrete','conc');k.box(bx,.05,bz-.3,.8,.6,.1,'dark','flat',{b:0});k.box(bx,.64,bz,w+.08,.07,D+.08,'concrete','conc');trommel(bx,bz);geruest(bx,bz,v.bohrer||0);
 KOKERWEG[d](k,F,t,{ax,az,bx,bz,y0,yt,D});
 return{dach:schrank(k,...K.s)}};
// Rutsche mit Brocken darin, Punkte von oben nach unten. Am Anfang liegt der Haufen, der gerade aus der Trommel bricht
const kokslauf=(k,t,pts,w,n)=>{k.seed(31);for(let j=0;j<pts.length-1;j++){const a=pts[j],b=pts[j+1];t.rutsche(a,b,w,'steel');const dx=b[0]-a[0],dz=b[2]-a[2],l=Math.hypot(dx,dz),N=Math.max(2,Math.round(n*l));for(let i=0;i<N;i++){const u=(i+.6)/N,q=(i%2?1:-1)*k.rr(.06,.24)*w;brocken(k,a[0]+dx*u-dz/l*q,a[1]+(b[1]-a[1])*u+.03,a[2]+dz*u+dx/l*q,k.rr(.07,.1),{p:2})}}
 const[x,y,z]=pts[0];for(const[e,f,g,r]of[[-.17,0,.02,.12],[.15,.02,0,.13],[0,.08,.04,.14],[-.05,.0,.17,.1],[.2,-.02,.17,.08]])brocken(k,x+e,y+f,z+g,r,{p:3})};
const KOKERWEG=[
 (k,F,t,{ax,bx,bz,yt})=>{const u=.15,y=.125,h=yt+.05;ablauf(k,F.schweroel,'schweroel',[[ax-.4,u,1.5]]);
  ablauf(k,F.diesel,'diesel',[[3.5,y,1.5],[3.5,2.1,1.42],[bx+.45,2.1,1.5]]);bernstein(k,[3.5,1.1,1.46],1);
  gasab(k,F.gas,1.0,[[1.5,1.0,2.5],[1.73,1.0,2.25],[1.73,h,2.12],[1.73,h,1.55],[bx-.45,h,1.55]]);
  kokslauf(k,t,[[bx+.02,.5,bz+.52],[3.0,.46,3.36]],.5,5);t.rutsche([3.2,.42,3.5],[4.04,.24,3.5])},
 (k,F,t,{ax,bx,bz,yt})=>{const u=.15,y=.125,h=yt+.05;ablauf(k,F.schweroel,'schweroel',[[2.48,u,1.75],[2.8,u,1.75]]);
  ablauf(k,F.diesel,'diesel',[[2.5,y,2.75],[3.86,y,2.75],[3.86,y,1.7],[3.86,2.1,1.62],[ax+.4,2.1,1.5]]);bernstein(k,[3.86,1.1,1.66],1);
  gasab(k,F.gas,1.0,[[.98,1.0,1.5],[.98,h,1.5],[bx-.45,h,1.5]]);
  kokslauf(k,t,[[bx-.08,.5,bz+.55],[.64,.46,2.92]],.5,5);t.rutsche([.5,.42,3.1],[.5,.24,4.04])},
 (k,F,t,{ax,bx,bz,yt})=>{const u=.15,y=.125,h=yt+.05;ablauf(k,F.schweroel,'schweroel',[[3.54,u,2.5],[3.54,u,1.9]]);
  ablauf(k,F.diesel,'diesel',[[.92,y,2.5],[.92,y,1.55],[.92,2.1,1.48],[bx-.4,2.1,1.5]]);bernstein(k,[.92,1.1,1.51],1);
  gasab(k,F.gas,.42,[[2.52,.42,1.2],[2.36,.42,1.35],[2.36,h,1.35],[bx+.45,h,1.45]]);
  kokslauf(k,t,[[bx-.02,.5,bz+.55],[1.02,.46,3.36]],.5,5);t.rutsche([.8,.42,3.5],[-.04,.24,3.5])},
 (k,F,t,{ax,bx,bz,yt})=>{const u=.15,y=.125,h=yt+.05;ablauf(k,F.schweroel,'schweroel',[[1.5,u,2.72],[3.56,u,2.72],[3.56,u,1.9]]);
  ablauf(k,F.diesel,'diesel',[[1.5,y,1.32],[1.24,y,1.32],[1.24,2.1,1.32],[bx-.4,2.1,1.42]]);bernstein(k,[1.24,1.35,1.32],1);
  gasab(k,F.gas,.6,[[3.83,.6,2.2],[3.86,h,2.02],[ax+.2,h,1.7]]);
  kokslauf(k,t,[[bx-.02,.52,bz+.55],[.72,.48,1.95]],.46,5);kokslauf(k,t,[[.5,.47,2.12],[.5,.43,.96]],.42,4);t.rutsche([.5,.42,.88],[.5,.24,-.04])}];

// ---- Einpresssonde 2x2: ein stehender Kolben drueckt das Gas in ein Bohrloch. Alle Rohre laufen in Boegen von oben in das dunkle Loch hinunter
const EK=[{c:[.7,.95],b:[1.5,1.12],s:[1.76,.26]},{c:[1.4,1.0],b:[.52,1.4],s:[1.72,1.76]},{c:[1.3,.98],b:[.5,1.12],s:[.24,.26]},{c:[1.3,.92],b:[.5,1.1],s:[.24,.26]}];
export const einpresssonde=(k,d,v)=>{boden(k,2);const[cx,cz]=EK[d].c,[bx,bz]=EK[d].b,F=flansch(k,2,d,[0,1,2],'gas'),hub=[.3,.12,0,.19][v.lauf||0];
 // Zylinder mit Kuehlrippen, gedrungen
 k.O();k.cyl(cx,.04,cz,.44,.42,.1,'concrete','conc',{seg:32});k.cyl(cx,.13,cz,.36,.36,.08,'steelD','metal',{seg:32});k.cyl(cx,.2,cz,.31,.31,.5,'boden','metal',{seg:32});for(let i=0;i<3;i++)k.cyl(cx,.25+i*.155,cz,.35,.35,.075,'sonde','blatt',{seg:32});k.cyl(cx,.7,cz,.35,.33,.09,'steelD','metal',{seg:32});k.cyl(cx,.79,cz,.12,.1,.05,'messing','metal',{seg:18});
 // Fuehrung: zwei Saeulen mit Joch, dazwischen faehrt der schwere Kolbenkopf auf und ab
 for(const s of[-1,1]){k.O();k.cyl(cx+s*.29,.76,cz,.045,.045,.72,'stahl','blatt',{seg:12})}k.O();k.box(cx,1.46,cz,.78,.09,.2,'steelD','metal');for(const s of[-1,1])k.cyl(cx+s*.29,1.55,cz,.05,.05,.04,'messing','metal',{seg:12});
  k.O();k.box(cx,.79,cz-.1,.72,.68,.04,'boden','metal',{b:0});
 k.O();k.cyl(cx,.82,cz,.06,.06,.2+hub,'gasrohr','blatt',{seg:14});k.O();k.box(cx,.92+hub,cz,.68,.17,.26,'kolben','metal');k.box(cx,.985+hub,cz+.132,.5,.04,.01,'chimBand','flat',{b:0});
 // Manometer
 k.O();k.cyl(cx,.5,cz+.36,.09,.09,.04,'messing','metal',{rx:HP,seg:16});k.cyl(cx,.5,cz+.385,.062,.062,.01,'chimBand','flat',{rx:HP,seg:14});
 // Bohrloch: Betonkranz, dunkler Schacht, Standrohr mit Ventilkreuz
 k.O();k.cyl(bx,.04,bz,.38,.36,.09,'concrete','conc',{seg:32});k.cyl(bx,.131,bz,.28,.28,.003,'dark','flat',{seg:32});
 k.O();k.cyl(bx,.1,bz,.09,.09,.62,'stahl','blatt',{seg:18});for(const h of[.3,.52,.72])k.cyl(bx,h,bz,.135,.135,.045,'steelD','metal',{seg:20});
 k.O();k.cyl(bx,.44,bz,.06,.06,.56,'stahl','blatt',{rz:HP,seg:14});for(const s of[-1,1]){k.O();k.cyl(bx+s*.3,.44,bz,.12,.12,.06,'messing','fluegel',{rz:HP,seg:18})}
 k.O();k.cyl(bx,.44,bz+.13,.085,.085,.05,'messing','blatt',{rx:HP,seg:16});k.cyl(bx,.44,bz+.165,.03,.03,.03,'dark','flat',{rx:HP,seg:8});
 // Druckrohr: vom Zylinderkopf hoch, im Bogen herueber und von oben in das Kreuz. Zwei duenne Rohre laufen daneben gleich in die Erde
 const m=Math.sign(bx-cx),y=d==1?.98:1.22;leitung(k,'gas',[[cx+m*.3,.66,cz+.1],[cx+m*.44,.66,cz+.1],[cx+m*.44,y,cz+.1],[bx,y,bz],[bx,.74,bz]],{r:.066,bog:.16});
 for(const s of[-1,1])leitung(k,'gas',[[bx,.82,bz+.02],[bx+s*.17,.82,bz+.07],[bx+s*.17,.1,bz+.07]],{r:.036,bog:.12});
 // Zulauf vom Flansch
 const h=[.72,.42,.5,.6][d];gasab(k,F,h,[[[.17,h,1.25],[cx-.3,h-.1,cz+.12]],[[.5,h,.36],[1.06,h,.36],[1.16,h,.8]],[[1.83,h,.98],[cx+.3,h,.98]],[[1.5,h,cz+.4],[cx+.12,h-.05,cz+.2]]][d]);
 return{dach:schrank(k,...EK[d].s,.7)}};

export function oel2(S,pkt){const each=f=>DIRS.forEach((D,d)=>f(d,D));
 pkt.kolonne={};each((d,D)=>{const n=`kolonne_${D}`,o={glut:0},M=kolonne(dummy(),d,o);S(n,3,3,5,(k,v)=>kolonne(k,d,v),{ext:6.2,base:o,layers:[1,2,3].map(g=>[`${n}_glut_${g}`,{glut:g}]).concat([0,1,2,3].map(i=>[`${n}_fackel_${i}`,o,flamme(M.fackel,i)]))});
  pkt.kolonne[D]={fackel:P(...M.fackel),dachisolator:P(...M.dach)}});
 pkt.motorenhalle={};each((d,D)=>{const n=`motorenhalle_${D}`,o={lauf:0},M=motorenhalle(dummy(),d,o);S(n,3,3,3,(k,v)=>motorenhalle(k,d,v),{ext:5.2,links:70,base:o,layers:[0,1,2,3].map(i=>[`${n}_lauf_${i}`,{lauf:i},'satz'])});
  pkt.motorenhalle[D]={auspuff:M.aus.map(a=>P(...a)),isolator:P(...[[2.72,.75,1.5],[1.5,.75,2.72],[.28,.75,1.5],[1.5,.75,.28]][d])}});
 pkt.koker={};each((d,D)=>{const n=`koker_${D}`,o={glut:0,koks:0,bohrer:0},M=koker(dummy(),d,o),v4=q=>[q[0]+(d==0?1:0),q[1],q[2]+(d==3?0:1)];S(n,4,4,5,(k,v)=>koker(k,d,v),{ext:6.6,links:60,base:o,layers:[1,2,3].map(i=>[`${n}_koks_${i}`,{...o,koks:i}]).concat([1,2,3].map(i=>[`${n}_glut_${i}`,{...o,glut:i}]),[0,1,2,3].map(i=>[`${n}_bohrer_${i}`,{...o,bohrer:i},'satz']))});
  pkt.koker[D]={rutsche_anfang:P(...v4(RUTSCHE[d][0])),rutsche_ende:P(...v4(RUTSCHE[d][1])),dachisolator:P(...M.dach)}});
 pkt.einpresssonde={};each((d,D)=>{const n=`einpresssonde_${D}`,o={lauf:0},M=einpresssonde(dummy(),d,o);S(n,2,2,2.4,(k,v)=>einpresssonde(k,d,v),{ext:4.4,base:o,layers:[0,1,2,3].map(i=>[`${n}_lauf_${i}`,{lauf:i},'satz'])});pkt.einpresssonde[D]={dachisolator:P(...M.dach)}});
 // ---- Koks auf dem Band
 for(let i=0;i<4;i++)S(`koks_${i}`,1,1,.4,k=>{k.seed(23+i*61);brocken(k,.5+[-.02,0,.03,.01][i],0,.49,.104+.008*i,{n:[1,1,1,2][i],p:4})},{});
 // ---- Getragene Bauteile
 const mini={kolonne:(k,q=1)=>{const x=.5,z=.56;k.box(x,0,z,.44,.05,.32,'concrete','conc');k.O();k.cyl(x+.05,.04,z-.02,.1,.09,.18,'turmU','blatt',{seg:20});k.cyl(x+.05,.22,z-.02,.085,.085,.2,'turmM','blatt',{seg:20});k.cyl(x+.05,.42,z-.02,.075,.075,.14,'turmO','blatt',{seg:20});k.ball(x+.05,.56,z-.02,.075,'turmO','blatt',{s:[1,.6,1]});for(const h of[.12,.2,.31,.41])k.cyl(x+.05,h,z-.02,.1,.1,.02,'boden','metal',{seg:20});k.O();k.cyl(x+.05,.58,z-.02,.016,.016,.16,'gasrohr','blatt',{seg:8});k.O();k.box(x-.13,.04,z+.03,.15,.12,.15,'ofenstein','flat');k.box(x-.13,.06,z+.11,.08,.05,.01,'fire2','fire',{b:0});k.O();k.beam([x+.185,.04,z+.03],[x+.185,.24,z+.03],.03,1,'mantelO','blatt',{round:1})},
  motorenhalle:k=>{const x=.5,z=.5;k.box(x,0,z,.46,.04,.38,'concrete','conc');k.O();k.box(x,.04,z-.11,.44,.24,.1,'ofensteinD','flat');k.box(x,.28,z-.1,.46,.03,.18,'turbineRoof','flat');for(const s of[-1,1]){k.O();k.box(x+s*.11,.04,z+.04,.13,.14,.2,'motor','metal');k.box(x+s*.11,.18,z+.02,.1,.03,.14,'messing','blatt');k.O();k.cyl(x+s*.11,.13,z+.17,.1,.1,.03,'copper','metal',{rx:HP,seg:20});k.cyl(x+s*.11,.13,z+.19,.07,.07,.02,'schwung','blatt',{rx:HP,seg:18});k.cyl(x+s*.11,.13,z+.205,.022,.022,.01,'dark','flat',{rx:HP,seg:8});k.O();k.cyl(x+s*.1,.31,z-.1,.03,.03,.14,'auspuff','blatt',{seg:12});k.cyl(x+s*.1,.45,z-.1,.038,.038,.025,'chimBand','flat',{seg:12})}},
  koker:k=>{const z=.56;k.box(.5,0,z,.48,.04,.32,'concrete','conc');for(const s of[-1,1]){const x=.5+s*.115;k.O();k.box(x,.04,z,.2,.09,.22,s<0?'ofenstein':'concreteD','flat');if(s<0)k.box(x,.055,z+.115,.11,.05,.01,'fire2','fire',{b:0});else{k.box(x,.045,z+.115,.13,.075,.01,'dark','flat',{b:0});k.seed(4);brocken(k,x,.03,z+.17,.045,{p:1})}k.O();k.cyl(x,.13,z,.1,.1,.22,'trommel','blatt',{seg:22});for(const h of[.17,.26])k.cyl(x,h,z,.105,.105,.018,'boden','metal',{seg:22});k.O();for(const e of[-1,1])k.beam([x+e*.07,.35,z+.03],[x+e*.022,.62,z],.026,.026,'gelaender','metal');k.box(x,.45,z+.02,.1,.022,.022,'gelaender','metal',{b:0});k.box(x,.61,z,.075,.03,.06,'steel','metal')}},
  einpresssonde:k=>{const z=.52;k.box(.5,0,z,.44,.04,.34,'concrete','conc');k.O();k.cyl(.41,.04,z,.105,.105,.14,'sonde','blatt',{seg:20});k.cyl(.41,.09,z,.112,.112,.02,'boden','metal',{seg:20});k.O();for(const e of[-1,1])k.box(.41+e*.085,.18,z,.025,.2,.03,'stahl','blatt',{b:0});k.box(.41,.25,z,.15,.06,.07,'kolben','metal');k.O();k.box(.41,.37,z,.22,.035,.07,'steelD','metal');k.O();k.cyl(.61,.041,z+.05,.085,.085,.004,'dark','flat',{seg:18});k.O();rohr(k,[[.5,.16,z],[.53,.16,z],[.53,.32,z],[.61,.32,z+.03],[.61,.04,z+.05]],.024,'gasrohr','blatt',.06);k.O();k.box(.61,.14,z+.05,.14,.04,.03,'messing','blatt',{b:0})}};
 for(const n in mini)S('last_'+n,1,1,1,k=>mini[n](k),{noShadow:1});
 // ---- Symbole: eigene, vereinfachte Fassungen, damit man sie klein noch erkennt
 S('symbol_kolonne',2,2,4,k=>{const x=1.12,z=1.1;k.box(1,0,1.1,1.7,.12,1.3,'concrete','conc');k.O();k.cyl(x,.1,z,.36,.36,.75,'turmU','blatt',{seg:26});k.cyl(x,.85,z,.31,.31,.8,'turmM','blatt',{seg:26});k.cyl(x,1.65,z,.27,.27,.55,'turmO','blatt',{seg:26});k.ball(x,2.2,z,.27,'turmO','blatt',{s:[1,.6,1]});for(const h of[.45,.82,1.22,1.62,1.95])k.cyl(x,h,z,.34-.02*h,.34-.02*h,.07,'boden','metal',{seg:26});k.O();k.cyl(x,2.3,z,.05,.05,.42,'gasrohrD','blatt',{seg:10});k.O();k.ball(x,2.92,z,.17,'flammeA','fire',{s:[.8,1.5,1]});k.ball(x,2.86,z+.15,.09,'flammeB','fire',{s:[1,1.5,1]});
  leitung(k,'gas',[[.7,.15,1.72],[.7,2.45,1.35],[x,2.45,z]],{r:.055});leitung(k,'schweroel',[[1.85,.25,1.6],[1.62,.25,1.5],[1.62,.75,1.3],[1.3,.75,1.2]],{r:.15});k.O();k.box(.42,.1,1.2,.5,.42,.6,'ofenstein','flat');k.box(.42,.52,1.2,.56,.08,.66,'concrete','conc');k.box(.42,.18,1.51,.26,.2,.01,'fire2','fire',{b:0})},{T:17,links:40,noShadow:1,ext:4.5});
 S('symbol_motorenhalle',1,1,1,mini.motorenhalle,{T:76,noShadow:1});
 S('symbol_koker',2,2,4,k=>{const z=1.05;k.box(1,0,1.15,1.9,.1,1.5,'concrete','conc');for(const s of[-1,1]){const x=1+s*.46;k.O();k.box(x,.08,z,.8,.42,.8,s<0?'ofenstein':'concreteD','flat');if(s<0)k.box(x,.16,z+.41,.42,.22,.01,'fire2','fire',{b:0});else{k.box(x,.1,z+.41,.5,.34,.01,'dark','flat',{b:0});k.seed(4);for(const[a,b,r]of[[-.12,.5,.13],[.13,.52,.15],[0,.68,.13]])brocken(k,x+a,.1,z+b,r,{p:2})}k.O();k.cyl(x,.5,z,.4,.4,.95,'trommel','blatt',{seg:28});for(const h of[.6,.95,1.3])k.cyl(x,h,z,.42,.42,.07,'boden','metal',{seg:28});if(s<0)k.box(x,.7,z+.42,.13,.6,.02,'dark','flat',{b:0});if(s<0)k.box(x,.7,z+.435,.13,.3,.01,'koks','fluegel',{b:0});
   k.O();for(const e of[-1,1])k.beam([x+e*.3,1.45,z+.15],[x+e*.09,2.6,z],.09,.09,'gelaender','metal');k.box(x,1.85,z+.12,.42,.08,.08,'gelaender','metal',{b:0});k.box(x,2.56,z,.3,.12,.26,'steel','metal');if(s>0)k.cyl(x,1.45,z,.05,.05,1.1,'gestaenge','blatt',{seg:8})}},{T:16,links:40,noShadow:1,ext:4.5});
 S('symbol_einpresssonde',1,1,1,mini.einpresssonde,{T:80,noShadow:1});
 S('symbol_koks',1,1,.5,k=>{k.seed(12);brocken(k,.42,0,.42,.2,{p:8});brocken(k,.7,0,.56,.14,{p:5});brocken(k,.4,0,.72,.12,{p:4})},{noShadow:1});
}
