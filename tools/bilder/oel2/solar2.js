// Solar Stufe 2 und 3: Spiegelwerk, Spiegel, Sonnenturm, Siliziumofen, Kristallzieher, Kristallmodul, Silizium, Kristall
import * as THREE from 'three';
import {teile,DIRS,DX,DZ,P} from './teile.js';import {werk,RUTSCHE} from './hallen.js';
import {norm,kreuz,dummy} from './welle1.js';
const HP=Math.PI/2;
// Flaches Vieleck aus Raumpunkten, n = Normale
const vieleck=(k,pts,n,pal,type,o={})=>{if(pts.length<3)return;const pp=[],nn=[];for(let i=1;i<pts.length-1;i++)for(const p of[pts[0],pts[i],pts[i+1]]){pp.push(...p);nn.push(...n)}const g=new THREE.BufferGeometry();g.setAttribute('position',new THREE.Float32BufferAttribute(pp,3));g.setAttribute('normal',new THREE.Float32BufferAttribute(nn,3));k.add(g,pal,type,o)};
// Vieleck [u,v] an der Geraden a*u+b*v<=c abschneiden
const schnitt=(q,a,b,c)=>{const r=[];for(let i=0;i<q.length;i++){const p=q[i],s=q[(i+1)%q.length],A=a*p[0]+b*p[1]-c,B=a*s[0]+b*s[1]-c;if(A<=0)r.push(p);if(A*B<0){const t=A/(A-B);r.push([p[0]+(s[0]-p[0])*t,p[1]+(s[1]-p[1])*t])}}return r};

// ---- Spiegel. az = Richtung der Flaeche (0 = Osten, im Uhrzeigersinn), el = Neigung der Blickrichtung ueber dem Horizont
const BLICK=[0,.78125,.6242],WOLKE=norm([-.62,1,.5]);
const punkt=(a,b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2];
// Welcher Himmel spiegelt sich? Senkrecht hoch = ruhiges Blaugrau, zum Horizont heller, unter dem Horizont dunkler, zur Sonne hin am hellsten
const himmel=n=>{const c=2*punkt(n,BLICK),r=[0,1,2].map(i=>c*n[i]-BLICK[i]);const h=r[1]<0?1.9+1.6*Math.max(r[1],-.9):2.9-1.5*r[1]*r[1];return h+1.6*Math.max(0,punkt(r,WOLKE)-.55)/.45};
export const SP={w:.79,h:.58,H:.92}; // halbe Breite, halbe Hoehe, Hoehe der Achse
export const spiegel=(k,x,z,az,el,o={})=>{const q=o.q||1,W=SP.w*q,Hh=SP.h*q,H=(o.H??SP.H)*q,c=[x,H,z];
 const n=[Math.cos(el)*Math.cos(az),Math.sin(el),Math.cos(el)*Math.sin(az)],v=[-Math.sin(el)*Math.cos(az),Math.cos(el),-Math.sin(el)*Math.sin(az)],u=kreuz(v,n);
 const p=(a,b,t=0)=>[0,1,2].map(i=>c[i]+u[i]*a+v[i]*b+n[i]*t);
 // Fuss: kleiner Betonsockel, Pfosten, Drehkopf
 if(!o.ohneFuss){k.O();k.cyl(x,0,z,.23*q,.2*q,.1*q,'concreteD','conc',{seg:8});k.cyl(x,.1*q,z,.065*q,.055*q,H-.2*q,'steel','metal',{seg:14});k.beam(p(0,-.04*q,-.14*q),[x,H-.2*q,z],.12*q,.12*q,'steelD','metal')}
 // Rahmen mit Traegern auf der Rueckseite
 k.O();k.platte(p(0,-Hh,-.035*q),p(0,Hh,-.035*q),2*W,2*W,.05*q,n,'spiegelRueck','metal');
 for(const s of[-.62,.62])k.beam(p(s*W,-Hh*.92,-.085*q),p(s*W,Hh*.92,-.085*q),.07*q,.06*q,'steel','metal');k.beam(p(-W*.95,0,-.13*q),p(W*.95,0,-.13*q),.055*q,1,'stahl','metal',{round:1});
 // Vier Facetten, jede minimal anders gekippt, dazu ein schmaler heller Streifen quer ueber alle vier
 k.O();if(o.eigen)k.eigen(1);const g=.035*q,r=.03*q,cw=.05;
 if(o.russ)vieleck(k,[[-W+r,-Hh+r],[W-r,-Hh+r],[W-r,Hh-r],[-W+r,Hh-r]].map(e=>p(e[0],e[1],.0)),n,'russ0','glut',{uv:()=>[2.5,3.2]});
 else for(const[a,b]of[[-1,1],[1,1],[-1,-1],[1,-1]]){const f=norm([0,1,2].map(i=>n[i]+(-u[i]*a-v[i]*b)*cw)),ton=t=>'spiegel'+Math.max(0,Math.min(5,Math.round(t))),t=himmel(f);
  const E=[[a>0?g:-W+r,b>0?g:-Hh+r],[a>0?W-r:-g,b>0?g:-Hh+r],[a>0?W-r:-g,b>0?Hh-r:-g],[a>0?g:-W+r,b>0?Hh-r:-g]];
  k.part();vieleck(k,E.map(e=>p(e[0],e[1],.0)),n,ton(t),'fluegel');
  if(o.streif!==0){const L=.34*Math.cos(az-1.2)*W;for(const[m,br]of[[L,.17],[L+.27*q,.05]]){let s=schnitt(E,1,-.75,m+br*q);s=schnitt(s,-1,.75,-m+br*q);if(s.length>2)vieleck(k,s.map(e=>p(e[0],e[1],.004)),n,ton(t+1),'fluegel',{same:1})}}}
 if(o.eigen)k.eigen(0)};

// ---- Sonnenturm 4x4. Kopf offen nach allen Seiten: vier schlanke Pfosten, dazwischen rieselt der Sand am Rieselkoerper herab und wird nach unten hin immer heisser
export const TU={x:2,z:2,kopf:5.0,H:6.4,b:[2.68,2.62]}; // Mitte, Boden des Kopfes, Unterkante des Sandtrichters, Becherwerk
const PX=1/32; // ein Bildpunkt
// Glut: Vieleck aus Punkten [x,y,z,stufe], Stufe 0..5 wird dazwischen fein gerastert, koern = Koernung
const glut=(k,pts,n,koern=0,o={},was='kopf0')=>{const t=pts.map(p=>p[3]),R=[];for(let i=1;i<pts.length-1;i++)R.push(t[0],t[i],t[i+1]);vieleck(k,pts.map(p=>p.slice(0,3)),n,was,'glut',{uv:(p,i)=>[R[i],koern],...o})};
const scheibe=(k,x,y,z,r,t0,t1,koern,n=24,was='kopf0')=>{for(let i=0;i<n;i++){const a=i*2*Math.PI/n,b=(i+1)*2*Math.PI/n;glut(k,[[x,y,z,t0],[x+Math.cos(a)*r,y,z+Math.sin(a)*r,t1],[x+Math.cos(b)*r,y,z+Math.sin(b)*r,t1]],[0,1,0],koern,{same:i>0},was)}};
export const turm=(k,v)=>{const{x,z}=TU;k.box(2,0,2,3.94,.08,3.94,'concreteD','conc');k.O();k.cyl(x,.08,z,1.12,1.1,.05,'concrete','conc',{seg:36});
 // Rutschen auf allen vier Seiten, genau in der Seitenmitte. E, S, W: gerade Rinne. Steht dort ein Speicher, laeuft sie als kurze Rinne ueber den Rand bis an dessen Wand
 // (zwischen seinen Isolatoren hindurch, passt fuer beide moeglichen Plaetze). N: breiter Faecher, damit der Schaft ihn nicht verdeckt
 for(let d=0;d<4;d++){const f=[DX[d],DZ[d]],s=[-f[1],f[0]],p=(r,q,y)=>[x+f[0]*r+s[0]*q,y,z+f[1]*r+s[1]*q],heiss=v.rutsche===d,N=d==3,r0=.62,r1=heiss&&!N?[2.62,2.62,2.62][d]:2.03,y0=.56,y1=N?.27:.3-(r1-2.03)*.1,w0=N?.23:.33,w1=N?.74:.33-(r1-2.03)*.08;
  const rinne=(ra,rb)=>{const t=r=>(r-r0)/(r1-r0),Y=r=>y0+(y1-y0)*t(r),W=r=>w0+(w1-w0)*t(r);k.O();k.platte(p(ra,0,Y(ra)),p(rb,0,Y(rb)),W(ra)*2,W(rb)*2,.06,[0,1,0],'steelD','metal');for(const q of[-1,1])k.beam(p(ra,q*W(ra),Y(ra)+.07),p(rb,q*W(rb),Y(rb)+.07),.075,.17,'chimBand','metal')};
  rinne(r0,Math.min(r1,2.03));
  if(heiss){k.eigen(1);if(!N){rinne(2.03,r1);k.O();const c=p(r1+.0,0,0);for(const q of[-1,1])k.beam(p(r1,q*.3,.1),p(r1,q*.3,.72),.09,.12,'steel','metal');k.platte(p(r1,0,.6),p(r1,0,.76),.68,.68,.14,[f[0],0,f[1]],'steel','metal')}
   k.O();const W=r=>w0+(w1-w0)*(r-r0)/(r1-r0)-.045,Y=r=>y0+(y1-y0)*(r-r0)/(r1-r0)+.055,a=r0+.2,b=r1-.005;
   // in der Mitte am hellsten, zum Rand hin kuehler
   for(const[q0,q1,t0,t1]of[[-1,-.55,2.2,3.9],[-.55,.55,3.9,3.9],[.55,1,3.9,2.2]])glut(k,[[...p(a,W(a)*q0,Y(a)),t0+1],[...p(a,W(a)*q1,Y(a)),t1+1],[...p(b,W(b)*q1,Y(b)),t1],[...p(b,W(b)*q0,Y(b)),t0]],[0,1,0],1.5,{same:q0>-1});k.eigen(0)}
  // Schieberklappe am Bunker: zu = Platte unten, offen = hochgezogen
  k.O();for(const q of[-1,1])k.beam(p(.86,q*.36,.12),p(.86,q*.36,.98),.08,.08,'steel','metal');k.beam(p(.86,-.4,.99),p(.86,.4,.99),.09,.09,'steel','metal');
  if(heiss){k.eigen(1);k.O();const h=.315;glut(k,[[...p(.915,-h,.5),5],[...p(.915,h,.5),5],[...p(.915,h,.82),2.6],[...p(.915,-h,.82),2.6]],[f[0],0,f[1]],.6)} // offene Klappe: dahinter glueht der Bunker
  k.platte(p(.88,0,heiss?.8:.5),p(.88,0,heiss?1.08:.88),.64,.64,.05,[f[0],0,f[1]],'stahl','metal');k.eigen(0)}
 // Bunker fuer den heissen Sand
 k.O();k.cyl(x,.1,z,.8,.8,.72,'turmSand','blatt',{seg:40});for(const y of[.16,.7])k.cyl(x,y,z,.825,.825,.07,'steelD','metal',{seg:40});k.O();k.cyl(x,.82,z,.84,.46,.34,'turmSandD','flat',{seg:40});
 // Schaft
 k.O();const u=1.1,o=TU.kopf-.42,n=5;for(let i=0;i<n;i++){const a=i/n,b=(i+1)/n,R=q=>.35-.07*q;k.cyl(x,u+(o-u)*a,z,R(a),R(b),(o-u)/n,'turmSand','blatt',{seg:32});k.cyl(x,u+(o-u)*a-.02,z,R(a)+.03,R(a)+.03,.06,'steelD','metal',{seg:32})}
 // Kopf: Auffangtrichter, vier Pfosten, Vorhang aus Sand, oben der Sandtrichter. Die Oeffnungen bleiben frei, man sieht hindurch
 const y=TU.kopf,H=TU.H,a=.43,g=v.kopf||0;
 k.O();k.cyl(x,y-.42,z,.3,.5,.36,'steelD','metal',{seg:32});k.cyl(x,y-.06,z,.54,.54,.09,'steel','metal',{seg:36});scheibe(k,x,y+.034,z,.46,g?g+.3:0,g?g-.7:0,g?.5:0);
 k.O();for(const e of[-1,1])for(const f of[-1,1])k.beam([x+e*a,y,z+f*a*.8],[x+e*a,H+.05,z+f*a*.8],.075,.075,'steel','metal');
 const w=9.5*PX,kalt=Math.max(.6,g*.52);if(g)glut(k,[[x-w,y+.03,z+.1,g-.1],[x+w,y+.03,z+.1,g-.1],[x+w,H+.02,z+.1,kalt],[x-w,H+.02,z+.1,kalt]],[0,0,1],0);
 k.O();k.cyl(x,H,z,.33,.45,.26,'steelD','metal',{seg:32});k.cyl(x,H+.26,z,.48,.48,.09,'steel','metal',{seg:36});k.cyl(x,H+.351,z,.41,.41,.004,'dark','flat',{seg:32});k.cyl(x,H+.32,z,.36,.08,.12,'sand','flat',{seg:20});
 // Fallender Sand: kurze helle Striche, ein Bildpunkt breit, Abstand 12 Punkte, je Bild 3 Punkte tiefer
 if(v.sand){k.eigen(1);k.O();const T=.6,s=(v.sand-1)*T/4;for(let i=-9;i<10;i++){const ph=[0,7,3,10,5,1,8,4,11,2,9,6][(i+12)%12]/12*T,L=[.2,.34,.14][(i+12)%3],px=i*PX;if(i%2==0&&i%3==0)continue;for(let j=-1;j<4;j++){const b=y+.02+ph+j*T-s,B=Math.min(H,b+L),A=Math.max(y+.04,b);if(B-A>.03)vieleck(k,[[x+px-PX*.5,A,z+.12],[x+px+PX*.5,A,z+.12],[x+px+PX*.5,B,z+.12],[x+px-PX*.5,B,z+.12]],[0,0,1],'kopf0','glut',{same:1,uv:()=>[i%4==1||i%4==-3?2.6:5,0]})}}k.eigen(0)}
 // Becherwerk vorn rechts: zwei Schienen, dazwischen steigen Becher mit kaltem Sand. Fuss = Trog, Kopf = kurze Rinne in den Trichter
 const[bx,bz]=TU.b,top=H+.6;k.O();k.box(bx+.04,.08,bz+.06,.54,.34,.58,'steelD','metal');k.box(bx+.04,.421,bz+.1,.42,.004,.42,'dark','flat',{b:0});k.stumpf(bx+.04,.4,bz+.16,.4,.3,.2,.1,.1,'sand','flat');
 for(let i=0;i<4;i++){const h=1.5+i*1.12;k.O();k.beam([bx-.15,h,bz-.1],[x+.2,h,z+.18],.05,.05,'steelD','metal')}
 k.O();k.box(bx,.4,bz-.1,.26,top-.45,.03,'steelD','metal',{b:0});for(const q of[-1,1])k.beam([bx+q*.15,.3,bz-.03],[bx+q*.15,top,bz-.03],.06,.09,'steel','metal');
 k.O();k.box(bx,top-.03,bz-.03,.42,.12,.3,'steel','metal');k.beam([bx-.1,top-.08,bz-.12],[x+.14,H+.42,z+.1],.18,.07,'steel','metal');
 k.O();const T=.6,s=(v.lauf||0)*T/4;for(let j=0;j<12;j++){const h=.42+j*T+s;if(h>top-.16)continue;k.part();k.box(bx,h,bz+.03,.2,.14,.13,'stahl','metal',{b:0});k.box(bx,h+.14,bz+.03,.18,.05,.12,'sand','flat',{b:0})}
 // Schaltschrank mit Dach, hier kommt der Strom an
 k.O();k.box(3.42,.08,.66,.56,.44,.42,'trafo','metal');k.box(3.42,.52,.66,.62,.06,.48,'steelD','metal');k.box(3.42,.14,.88,.3,.3,.02,'dark','flat',{b:0});k.box(3.42,.58,.66,.2,.08,.2,'concrete','conc')};

// ---- Werke fuer Solar: helle Wand, blaugraues Dach
const SOLAR={wand:'solarWand',wt:'flat',dach:'solarDach'};
// Staender mit n Spiegeln, hochkant hintereinander wie Schallplatten. Vorn sieht man die Flaeche, dahinter nur die Oberkanten. x,z = Mitte
const staender=(k,x,y,z,w,h,n,dz,voll)=>{const T=dz*(n-1);k.O();for(const s of[-1,1])k.box(x+s*w*.32,y,z,.1,.045,T+.2,'bohle1','wood',{b:0});for(const s of[-1,1])k.box(x+s*(w/2+.02),y,z,.045,.12,T+.16,'steel','metal',{b:0});
 if(voll){k.eigen(1);const W=w/2-.02;for(let i=0;i<n;i++){const q=z-T/2+i*dz,o=y+.05;k.O();k.platte([x,o,q],[x,o+h,q-.05],2*W,2*W,.04,[0,.1,1],'spiegelRueck','metal');k.box(x,o+h-.012,q-.05,2*W,.03,.045,'kante','flat',{b:0});
   const E=[[-W+.03,.03],[W-.03,.03],[W-.03,h-.03],[-W+.03,h-.03]],p=e=>[x+e[0],o+e[1],q+.024-.05*e[1]/h];k.part();vieleck(k,E.map(p),[0,.1,1],i==n-1?'spiegel2':'spiegel1','fluegel');for(const[m,br]of[[.05,.075],[.2,.022]]){let s=schnitt(E,1,-.75,m-w*.32+br);s=schnitt(s,-1,.75,-(m-w*.32)+br);if(s.length>2)vieleck(k,s.map(e=>{const r=p(e);r[2]+=.004;return r}),[0,.1,1],'spiegel4','fluegel',{same:1})}}k.eigen(0)}};
export const spiegelwerk=(k,d,v)=>{const w=werk(k,d),{t,quer,G,kasten}=w;w.platte();
 const Z=quer?{v0:.45,v1:.98,b0:1.04,b1:2.02}:d==1?{v0:.8,v1:1.16,b0:1.22,b1:2.08}:{v0:.75,v1:1.1,b0:1.16,b1:2.02},bm=(Z.b0+Z.b1)/2,bt=Z.b1-Z.b0,vh=quer?.46:.38;
 w.eingang(Z.v0);w.vorhalle(Z.v0,Z.v1,vh,{...SOLAR,rippe:quer?.5:.6});
 // Hallenboden dunkel, Hof hell
 k.O();kasten(1.5,.08,bm,2.86,.015,bt,'hofD','flat',{b:0});kasten(1.5,.08,(Z.b1+2.95)/2,2.86,.02,2.95-Z.b1-.03,'concrete','conc',{b:0});kasten(1.5,.095,Z.b1,2.84,.03,.05,'steel','metal',{b:0});
 // Stirnwaende: hinten im Bild hoch, vorn niedrig
 k.O();if(quer){const xc=G(0,0,bm)[0];k.box(xc,.06,.1,bt+.06,.62,.1,'solarWand','flat');k.box(xc,.68,.1,bt+.1,.06,.16,'concrete','conc');k.box(xc,.32,.156,bt*.7,.22,.02,'windowDark','winD',{b:0});k.box(xc,.06,2.9,bt+.06,.14,.1,'solarWand','flat');k.box(xc,.2,2.9,bt+.1,.04,.14,'concrete','conc')}
 else for(const x of[.1,2.9]){const zc=G(0,0,bm)[2];k.box(x,.06,zc,.1,.34,bt+.06,'solarWand','flat');k.box(x,.4,zc,.16,.05,bt+.1,'concrete','conc')}
 // Drehteller mit einer quadratischen Scheibe aus vier Feldern, darueber der Arm mit zwei Filzkoepfen
 {const p=G(1.5,0,bm),x=p[0],z=p[2]+(quer?.04:0),r=.46,y=.36,a=(v.lauf||0)*Math.PI/8+.2;k.O();k.cyl(x,.09,z,.3,.24,.16,'steelD','metal',{seg:24});k.cyl(x,.25,z,r,r,.1,'steelD','metal',{seg:36});k.cyl(x,.35,z,r-.045,r-.045,.012,'zelle','flat',{seg:36});
  k.O();const q=.3,c=(m,n)=>[x+Math.cos(a)*m-Math.sin(a)*n,z+Math.sin(a)*m+Math.cos(a)*n];const F=(m0,m1,n0,n1,yy,pal,o)=>vieleck(k,[[m0,n0],[m1,n0],[m1,n1],[m0,n1]].map(e=>{const b=c(...e);return[b[0],yy,b[1]]}),[0,1,0],pal,'fluegel',o);
  k.part();F(-q,q,-q,q,y+.035,'kante');k.part();for(const m of[-1,1])for(const n of[-1,1])F(m<0?-q+.03:.015,m<0?-.015:q-.03,n<0?-q+.03:.015,n<0?-.015:q-.03,y+.04,m*n>0?'spiegel3':'spiegel2',{same:1});
  // Arm steht fest, von hinten im Bild
  k.O();const sx=quer?x+.0:x+.62,sz=quer?z-.6:z-.12;k.box(sx,.09,sz,.17,.62,.17,'mineBody','metal');k.beam([sx,.74,sz],[x,.74,z+.02],.12,.1,'mineBody','metal');for(const e of[-1,1]){const fx=quer?x+e*.15:x+.02,fz=quer?z+.04:z+e*.14;k.O();k.cyl(fx,y+.05,fz,.1,.1,.07,'filz','flat',{seg:18});k.cyl(fx,y+.12,fz,.045,.045,.22,'steel','metal',{seg:12})}k.O();if(quer)k.box(x,.68,z+.03,.42,.09,.13,'mineBody','metal');else k.box(x+.02,.68,z,.13,.09,.4,'mineBody','metal')}
 // Hinten in der Halle warten rohe Glasscheiben, auf der anderen Seite steht das Kupferbad fuer die Rueckseite
 {const A=G(.52,0,bm),B=G(2.5,0,bm);k.O();k.box(A[0],.09,A[2],.56,.06,.44,'steelD','metal');for(let i=0;i<4;i++){k.part();k.box(A[0]+(i%2)*.02,.15+i*.045,A[2],.5,.035,.38,i%2?'glass':'kante','flat',{b:0});}k.part();vieleck(k,[[-.24,-.18],[.24,-.18],[.24,.18],[-.24,.18]].map(e=>[A[0]+e[0]+.02,.322,A[2]+e[1]]),[0,1,0],'scheibe','fluegel');
  k.O();k.box(B[0],.09,B[2],.62,.24,.5,'steel','metal');k.box(B[0],.331,B[2],.5,.004,.38,'copper','flat',{b:0});for(const s of[-1,0,1])k.box(B[0]+s*.17,.336,B[2],.05,.05,.44,'spule','metal',{b:0})}
 // Hof: vier Staender
 for(let i=0;i<4;i++){const voll=i<(v.hof||0);if(quer){const p=G(0,0,2.5);staender(k,p[0],.1,.5+i*.68,.74,.4,4,.095,voll)}else{const z=G(0,0,d==1?2.56:2.5)[2];staender(k,.42+i*.72,.1,z,.62,.42,6,.095,voll)}}};

// Silizium: kantiger Brocken, dunkles Metall mit einer hellen Bruchflaeche
export const silizium=(k,x,y,z,s,w)=>{k.O();k.at(x,y,z,w,()=>{k.stumpf(0,0,0,s*2.0,s*1.6,s*1.1,s*.8,s*1.15,'silizium','metal',s*.22,-s*.12);k.quad([-s*.31,s*1.16,s*.26],[s*.75,s*1.16,s*.26],[s*.75,s*1.16,-s*.5],[-s*.31,s*1.16,-s*.5],'siliziumH','flat',{same:1});k.stumpf(-s*.85,0,s*.45,s*1.0,s*.9,s*.5,s*.4,s*.75,'siliziumD','metal',-s*.08,0);k.stumpf(s*.95,0,s*.3,s*.8,s*.8,s*.35,s*.3,s*.6,'silizium','metal',s*.1,0)})};
// ---- Siliziumofen 3x3: flache, offene Wanne aus hellem Stein, drei lange duenne Staebe haengen in einer Reihe an einem Portal in die Fuellung. Licht des Bogens fahlviolett-weiss
export const siliziumofen=(k,d,v)=>{const w=werk(k,d),{t,X,quer}=w;w.platte();for(let i=0;i<3;i++){const p=w.G(i+.5,0,.5);t.jaws(d,p[0],p[2])}
 // Trog mit hellem Quarzsand: glatter Haufen statt Brocken
 const sandtrog=(x,z,B,D,h,f)=>{t.trog(x,z,B,D,h,'steel','kohle',0);if(!f)return;k.eigen(1);k.O();const a=B-.2,b=D-.2,y=.06+(h-.14)*(f==1?.42:.86),n=Math.max(1,Math.round(D/.9)),m=Math.max(1,Math.round(B/.9));k.box(x,.1,z,a,y-.1,b,'quarzsand','staub',{b:0});for(let i=0;i<n;i++)for(let j=0;j<m;j++){k.part();k.stumpf(x-a/2+a*(j+.5)/m,y,z-b/2+b*(i+.5)/n,a/m*.92,b/n*.92,a/m*.3,b/n*.3,f==1?.09:.15,'quarzsand','staub')}k.eigen(0)};
 const wanne=(x,z,r,h,he)=>{const y=.1+h,g=v.glut;k.O();k.cyl(x,.06,z,r+.1,r+.08,.1,'concrete','conc',{seg:36});k.cyl(x,.14,z,r-.02,r,h-.04,'schamotte','blatt',{seg:40});for(const q of[.24,.74])k.cyl(x,.1+h*q,z,r+.025,r+.025,.07,'steelD','metal',{seg:40});
  // Rand als Ring, innen die Fuellung aus dunklem Gemenge
  k.O();k.cyl(x,y,z,r+.04,r+.04,.05,'steelD','metal',{seg:40});k.cyl(x,y+.05,z,r+.015,r+.015,.021,'schamotte','blatt',{seg:40});k.cyl(x,y+.076,z,r-.115,r-.1,.004,'siliziumD','staub',{seg:36});
  const S=[-.27,0,.27].map(a=>[x+a*r/.6,z+.02]),ys=y+.08;
  k.seed(17);k.O();for(let i=0;i<30;i++){const a=k.rr(0,6.283),q=Math.sqrt(k.rr(.0,1))*(r-.17),px=x+Math.cos(a)*q,pz=z+Math.sin(a)*q;if(S.some(e=>Math.hypot(e[0]-px,e[1]-pz)<.13))continue;k.lump(px,ys,pz,k.rr(.035,.06),{pal:i%3?'gestein':'quarzsand',type:'erz'})}
  for(const e of S){k.cyl(e[0],ys-.002,e[1],.13,.13,.006,'dark','flat',{seg:18})}
  if(g){k.eigen(1);const A=[[5,3.8,4.6],[4.1,5,3.9],[4.7,4.2,5]][g-1],B=[[.25,.2,.23],[.21,.26,.2],[.24,.21,.26]][g-1];S.forEach((e,i)=>{k.O();scheibe(k,e[0],ys+.02+.002*i,e[1],B[i],A[i]+.9,1.1,1.1,18,'bogen0')});k.eigen(0)}
  // Portal: zwei Pfosten, Querbalken, daran die drei Staebe mit Klemmen. Kupferschiene auf dem Balken
  const yb=y+he,a=r+.2;for(const s of[-1,1]){k.O();k.box(x+s*a,.08,z,.2,.1,.3,'concrete','conc');k.box(x+s*a,.1,z,.12,yb-.02,.14,'steel','metal')}k.O();k.box(x,yb,z,2*a+.2,.13,.2,'steel','metal');k.box(x,yb+.13,z-.04,2*a-.1,.05,.07,'copper','metal',{b:0});
  S.forEach((e,i)=>{k.O();if(g)k.eigen(1);const L=g?.3:0;if(g)k.cyl(e[0],ys+.01,e[1],.056,.056,L,['bogen4','bogen3','bogen4'][(i+g)%3],'fire',{seg:14});k.eigen(0);k.cyl(e[0],ys+.01+L,e[1],.055,.055,yb+.3-ys-L,'mastix','flat',{seg:14});k.O();k.box(e[0],yb-.07,e[1]+.03,.17,.1,.18,'copper','metal');k.cyl(e[0],yb+.3,e[1],.058,.058,.06,'steelD','metal',{seg:14})});
  // Abstich vorn unten
  const f=z+r;k.O();k.box(x,.12,f-.03,.36,.24,.12,'steel','metal');k.box(x,.16,f+.035,.22,.15,.02,'dark','flat',{b:0});if(g){k.eigen(1);glut(k,[[x-.11,.16,f+.05,4.6],[x+.11,.16,f+.05,4.6],[x+.11,.31,f+.05,2.4+(g%2)],[x-.11,.31,f+.05,2.4+(g%2)]],[0,0,1],.8,{},'bogen0');k.eigen(0)}
  return[x+a,yb+.15,z]};
 // Rinne vom Abstich zur Rutsche, fluessiges Silizium kuehlt darin ab
 const rinne=(a,b)=>{t.rutsche(a,b,.24,'steel');if(v.glut){k.eigen(1);k.O();const dx=b[0]-a[0],dz=b[2]-a[2],l=Math.hypot(dx,dz),nx=-dz/l*.075,nz=dx/l*.075,g=(v.glut-1)*.25;glut(k,[[a[0]+nx,a[1]+.05,a[2]+nz,4.8-g],[a[0]-nx,a[1]+.05,a[2]-nz,4.8-g],[b[0]-nx,b[1]+.05,b[2]-nz,2.4+g],[b[0]+nx,b[1]+.05,b[2]+nz,2.4+g]],[0,1,0],.9,{},'bogen0');k.eigen(0)}};
 // Kiste mit fertigen Brocken
 const kiste=(x,z)=>{k.O();k.box(x,.08,z,.5,.17,.42,'bohle1','wood');k.box(x,.251,z,.4,.004,.32,'bohleD','flat',{b:0});[[-.1,-.07,.075,.3],[.1,-.05,.07,-.5],[0,.08,.08,.1]].forEach(e=>silizium(k,x+e[0],.24,z+e[1],e[2]*1.1,e[3]))};
 let M;
 if(quer){sandtrog(X(.7),1.02,.74,1.84,.46,v.quarz);t.trog(X(.7),2.47,.74,.92,.46,'concrete','kohle',v.kohle);M=wanne(X(1.98),1.04,.62,.5,.95);t.lift([X(.8),.5,1.3],[X(1.48),.84,1.3],.32);t.lift([X(.86),.48,2.3],[X(1.58),.78,1.56],.22);
  rinne([X(1.98),.32,1.72],[X(2.36),.3,2.36]);kiste(X(1.46),2.52)}
 else if(d==1){sandtrog(1.02,.62,1.84,.7,.42,v.quarz);t.trog(2.47,.62,.92,.7,.42,'concrete','kohle',v.kohle);M=wanne(1.86,1.92,.58,.4,.78);t.lift([1.5,.46,.78],[1.66,.72,1.5],.32);t.lift([2.5,.44,.8],[2.2,.66,1.5],.22);
  rinne([1.4,.34,2.24],[.62,.3,2.24]);kiste(2.55,2.7)}
 else{M=wanne(1.86,1.0,.6,.46,.9);rinne([1.32,.36,.98],[.56,.32,.98]);sandtrog(1.02,2.34,1.84,.68,.38,v.quarz);t.trog(2.47,2.34,.92,.68,.38,'concrete','kohle',v.kohle);t.lift([1.3,.42,2.12],[1.5,.72,1.42],.32);t.lift([2.62,.42,2.12],[2.3,.68,1.4],.22);kiste(.5,1.6)}
 w.rutsche();return M};

// Kristall: liegender Stab entlang x, glatt und fast schwarz, eine helle Glanzlinie oben, am einen Ende die Spitze
export const kristall=(k,x,y,z,L,r,w)=>k.at(x,y+r,z,w,()=>{k.O();k.cyl(-L*.1,0,0,r,r,L*.8,'kristall','metal',{rz:HP,seg:20});k.cyl(L*.3+L*.1,0,0,r,r*.18,L*.2,'kristall','metal',{rz:-HP,seg:20,same:1});k.cyl(-L*.5-r*.12,0,0,r*.72,r,r*.24,'siliziumD','metal',{rz:-HP,seg:20,same:1});const g=Math.abs(Math.sin(w))>.7?-Math.sign(Math.sin(w))*.45:Math.sign(Math.cos(w))*.2,b=Math.sqrt(1-g*g)*r;k.beam([-L*.44,b,g*r],[L*.28,b,g*r],r*.36,r*.2,'kristallH','flat',{same:1});k.beam([L*.3,b*.97,g*r],[L*.42,b*.5,g*r*.5],r*.3,r*.2,'silizium','flat',{same:1})});
// ---- Kristallzieher 3x3: Aufbau wie das Zellenwerk, aus dem flachen Bau ragt der hohe schmale Kessel. stab 1..6 = Stab waechst, 7 = abgerissen
export const KZ={r:.45,u:1.14,o:2.68}; // Radius des Kessels, Unter- und Oberkante des Fensters
export const kristallzieher=(k,d,v)=>{const w=werk(k,d),{X,quer}=w;w.platte();
 const bau=(x0,x1,z0,z1,h)=>{const x=(x0+x1)/2,z=(z0+z1)/2;k.O();k.box(x,.06,z,x1-x0,h,z1-z0,'solarWand','flat');k.box(x,.06+h,z,x1-x0+.06,.07,z1-z0+.06,'concrete','conc');k.box(x,.13+h,z,x1-x0-.12,.01,z1-z0-.12,'solarDach','flat',{b:0});return .14+h};
 const kessel=(x,z,y)=>{const{r,u,o}=KZ,top=o+.22,U=y+u-.45,Ob=y+o-.45,T=y+top-.45;
  // Unterteil mit Heizspule aus Kupfer, darauf der schlanke Zylinder mit Flanschen
  k.O();k.cyl(x,y,z,r+.2,r+.18,.1,'steelD','metal',{seg:36});k.cyl(x,y+.1,z,r+.1,r+.1,.42,'kessel','metal',{seg:36});for(const q of[.16,.27,.38])k.cyl(x,y+q,z,r+.135,r+.135,.055,q==.27?'spuleD':'spule','metal',{seg:36});k.cyl(x,y+.5,z,r+.13,r+.13,.06,'steel','metal',{seg:36});
  k.O();k.cyl(x,y+.56,z,r,r-.03,T-y-.56,'kessel','blatt',{seg:36});for(const q of[.52,1])k.cyl(x,y+.56+(T-y-.62)*q,z,r+.03,r+.03,.06,'steel','metal',{seg:36});
  // Fenster
  const f=z+r+.045,B=.2;k.O();k.box(x,U-.08,f-.06,2*B+.14,Ob-U+.16,.1,'steel','metal');k.box(x,U,f,2*B,Ob-U,.01,'dark','flat',{b:0});
  if(v.stab){k.eigen(1);k.O();const ab=v.stab==7,F=f+.012,h=Ob-U,R=(x0,x1,y0,y1,zz,t0,t1,ko=0)=>glut(k,[[x0,y0,zz,t0],[x1,y0,zz,t0],[x1,y1,zz,t1],[x0,y1,zz,t1]],[0,0,1],ko,{same:1},'bogen0');
   R(x-B,x+B,U,Ob,F,ab?2:3.3,ab?.6:1.6);R(x-B,x+B,U,U+.17,F+.004,ab?3.2:5,ab?2.6:4.4,ab?1:.6);
   const st=(pts,pal)=>vieleck(k,pts.map(p=>[x+p[0]*PX,p[1],F+.02]),[0,0,1],pal,'glut',{same:1,uv:()=>[0,0]});
   if(!ab){const L=(v.stab-1)/5*(h-.42),yo=U+.12+L; // Seil, Impfling, Schulter, Stab
    st([[-.5,yo+.06],[.5,yo+.06],[.5,Ob],[-.5,Ob]],'seil');st([[-1,U+.12],[1,U+.12],[1,yo+.12],[-1,yo+.12]],'stab');
    if(L>0){const q=4;st([[-q,U+.1],[q,U+.1],[q,yo-.1],[1.5,yo+.1],[-1.5,yo+.1],[-q,yo-.1]],'stab');if(L>.2){st([[-q+1,U+.18],[-q+2,U+.18],[-q+2,yo-.12],[-q+1,yo-.12]],'stabH');st([[q-2,U+.18],[q-1,U+.18],[q-1,yo-.14],[q-2,yo-.14]],'stabM')}}}
   else{const yo=Ob-.42;st([[-.5,yo],[.5,yo],[.5,Ob],[-.5,Ob]],'seil');st([[-2.5,yo-.12],[-.5,yo-.02],[.5,yo-.2],[2.5,yo-.08],[1.5,yo+.12],[-1.5,yo+.12]],'stab'); // oben haengt der abgerissene Hals, unten steckt der Stumpf schief in der Schmelze
    st([[-2,U+.1],[5.6,U+.1],[3.2,U+.62],[1.2,U+.5],[-.4,U+.72],[-3.4,U+.6]],'stab');st([[-1.6,U+.2],[-.6,U+.2],[-1.6,U+.56],[-2.6,U+.54]],'stabH')}k.eigen(0)}
  // Haube und Seilwinde
  k.O();k.cyl(x,T,z,r+.06,r+.06,.07,'steelD','metal',{seg:36});k.cyl(x,T+.07,z,r-.02,r-.14,.12,'solarDach','metal',{seg:32});const c=T+.42,l=.52,q=.17;
  k.O();for(const s of[-1,1])k.stumpf(x+s*(l/2+.09),T+.12,z,.09,.42,.09,.2,.42,'mineBody','metal');
  k.O();k.part();for(let j=0;j<32;j++){const e=j*Math.PI/16,f=(j+1)*Math.PI/16,m=(e+f)/2,g=(j-2*(v.lauf||0)+64)%8;vieleck(k,[[x-l/2,c+Math.sin(e)*q,z+Math.cos(e)*q],[x+l/2,c+Math.sin(e)*q,z+Math.cos(e)*q],[x+l/2,c+Math.sin(f)*q,z+Math.cos(f)*q],[x-l/2,c+Math.sin(f)*q,z+Math.cos(f)*q]],[0,Math.sin(m),Math.cos(m)],g<2?'steelD':'stahl','metal',{same:1})}for(const s of[-1,1])k.cyl(x+s*(l/2+.0),c,z,q+.07,q+.07,.05,'steel','metal',{rz:HP,seg:24});
  k.O();k.box(x+l/2+.24,c-.1,z,.2,.2,.24,'trafo','metal')};
 // Ausgabe: niedriger Anbau, darauf liegt ein fertiger Kristall in der Wiege
 const wiege=(x,z,y,B,D,w)=>{k.O();k.box(x,.06,z,B,y-.06,D,'solarWand','flat');k.box(x,y,z,B+.06,.06,D+.06,'concrete','conc');for(const s of[-1,1]){const u=Math.cos(w),q=-Math.sin(w);k.O();k.at(x+u*s*.2,y+.06,z+q*s*.2,w,()=>k.box(0,0,0,.07,.09,.32,'bohle1','wood'))}kristall(k,x,y+.1,z,.68,.11,w)};
 if(quer){w.eingang(.45);w.vorhalle(.45,1.1,.42,SOLAR);const p=[X(1.16),X(2.88)].sort((a,b)=>a-b);const y=bau(p[0],p[1],.2,1.84,.36);w.fenster(p[0]+.1,p[1]-.1,.16,.18,1.855,4);kessel(X(2.0),1.0,y);const c=[X(1.16),X(2.1)].sort((a,b)=>a-b);wiege((c[0]+c[1])/2,2.44,.32,c[1]-c[0],.78,X(1)==1?0:Math.PI)}
 else if(d==1){w.eingang(.8);w.vorhalle(.8,1.3,.36,{...SOLAR,luken:[0]});const y=bau(1.14,2.9,1.4,2.84,.32);w.fenster(1.24,2.8,.14,.16,2.855,4);kessel(2.02,2.06,y);wiege(.54,1.7,.32,.9,.7,-HP)}
 else{w.eingang(.75);w.vorhalle(.75,1.2,.36,SOLAR);const y=bau(1.14,2.9,.2,1.66,.36);kessel(2.02,.92,y);wiege(.54,1.32,.32,.9,.7,HP)}
 w.rutsche()};

// ---- Kristallmodul 3x3. Lage der Bahnen, Schienen und Staender genau wie `modul` in solar1.js, damit beide nahtlos nebeneinander passen
const PY=.6242*32,REIHEN=[2,19,41,59],HB=.31,HF=.1,RPX=12,SCHLITZ=3*PX,SCHIENE={y0:.05,h:.07,b:.125};
// p = Groesse eines Bildpunkts in Feldern, px = Hoehe der Bahn, bw = Breite eines Paneels, zw = Breite einer Zelle in Bildpunkten
const bahn=(k,x0,n,zb,hb,zf,hf,o={})=>{const p=o.p||PX,px=o.px||RPX,bw=o.bw||24,zw=o.zw||6,q=(x,t,e)=>[x,hb+(hf-hb)*t+e,zb+(zf-zb)*t],von=o.von??-99,bis=o.bis??99,ton=o.ton||(()=>'kzell');
 const feld=(a,b,t0,t1,e,pal)=>{a=Math.max(a,von);b=Math.min(b,bis);if(b-a>.001)k.quad(q(a,t0,e),q(b,t0,e),q(b,t1,e),q(a,t1,e),pal,'paneel',{same:1})};
 k.O();k.part();for(let i=0;i<n;i++){const a=x0+i*bw*p,b=a+bw*p,m=Math.floor(px/2);feld(a,b,0,1,0,ton(i));
   for(let c=zw;c<bw;c+=zw)feld(a+c*p,a+(c+1)*p,1/px,1-1/px,.002,'kzellN');feld(a,b,m/px,(m+1)/px,.002,'kzellN');
   for(let c=zw;c<bw;c+=zw)feld(a+c*p,a+(c+1)*p,m/px,(m+1)/px,.003,'kzellE'); // helle Ecken, wo vier Zellen zusammenstossen
   feld(a,a+p,0,1,.004,'kzellR');feld(a,b,0,1/px,.004,'kzellR')}
 const A=Math.max(von,x0),E=Math.min(bis,x0+n*bw*p);k.box((A+E)/2,hf-.045,zf-.01,E-A,.045,.02,'kzellR','flat',{b:0,same:1})};
const reihe=a=>({zb:(a+HB*PY)/25,zf:(a+RPX+HF*PY)/25});
const KTON=[[0,1,0,0, 0,0,0,1, 0,0,1,0, 1,0,0,0],[0,0,0,1, 1,0,0,0, 0,1,0,0, 0,0,1,0],[0,0,1,0, 0,1,0,0, 0,0,0,1, 0,1,0,0]];
const kmodul=(k,v)=>{for(let iz=-1;iz<2;iz++)for(let r=0;r<4;r++){const{zb,zf}=reihe(REIHEN[r]),z=iz*3,ton=i=>KTON[iz==0&&i>=4&&i<8?v.art:0][r*4+((i%4)+4)%4]?'kzell2':'kzell',b=o=>bahn(k,-3,12,zb+z,HB,zf+z,HF,{ton,...o});
   if(iz==0&&((v.S&&r>1)||(v.N&&r<2))){b({bis:1.5-SCHLITZ});b({von:1.5+SCHLITZ})}else b({});
   k.O();for(let x=-3+.375;x<6;x+=.75)k.box(x,0,zf+z-.03,PX*1.5,HF,.03,'schieneD','flat',{b:0})}
 for(let iz=-1;iz<2;iz++)for(let ix=-1;ix<2;ix++){k.O();k.box(1.5+ix*3,0,1.5+iz*3,.24,.17,.17,'gehause','metal');k.box(1.5+ix*3,.17,1.5+iz*3,.16,.012,.09,'schieneD','flat',{b:0})}
 k.eigen(1);DIRS.forEach((D,d)=>{if(!v[D])return;const y=SCHIENE.y0+SCHIENE.h/2;k.O();k.beam([1.5+DX[d]*.12,y,1.5+DZ[d]*.08],[1.5+DX[d]*1.9,y,1.5+DZ[d]*1.9],SCHIENE.b,SCHIENE.h,'schiene','metal')});k.eigen(0)};
// Gemalte Lagen ueber den Paneelen: Staub am Rand, Russ, Glanz. Gleiche Rechnung wie in Stufe 1. f(x,y,t,pan,voll) = [r,g,b,a] oder nichts, t = Zeile im Paneel
const B4=[0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5],bay=(x,y)=>(B4[(y&3)*4+(x&3)]+.5)/16,hash=(x,y)=>{const s=Math.sin(x*127.1+y*311.7)*43758.5453;return s-Math.floor(s)};
const rausch=(x,y,p)=>{const a=Math.floor(x),b=Math.floor(y),u=x-a,v=y-b,m=(n,p)=>((n%p)+p)%p,h=(i,j)=>hash(m(a+i,p[0]),m(b+j,p[1])),f=t=>t*t*(3-2*t);return(h(0,0)*(1-f(u))+h(1,0)*f(u))*(1-f(v))+(h(0,1)*(1-f(u))+h(1,1)*f(u))*f(v)};
const malen=f=>(q,{b,I,OX,OY,N})=>{for(let y=0;y<75;y++)for(let x=0;x<96;x++){const i=((y+OY)*N+x+OX)*4,pan=b[i+3]&&Math.round(I[i+1])==21;let t=0;for(const r of REIHEN)if(y>=r&&y<r+RPX)t=y-r+1;const c=f(x,y,t,pan,b[i+3]>0);if(c&&c[3]>0)for(let j=0;j<4;j++)q[i+j]=Math.round(c[j])}};
const stufe=(a,x,y,L)=>{const n=L.length-1;return L[Math.max(0,Math.min(n,Math.floor(a*n+bay(x,y))))]};
const RAHMEN=[200,192,172]; // Rahmen an der rechten Kante, siehe staub E
const staub=D=>malen((x,y,t,pan)=>{if(!pan)return;if(D=='E'&&x==95)return[...RAHMEN,255];const e={E:95-x,W:x,N:y-2,S:72-y}[D],w=D=='E'||D=='W'?26:22;if(e>w)return;const n=rausch(x/7,y/6,[999,999]),a=(1-e/w)*.95+(n-.5)*.45+(t>9?.16:0)-.08,al=stufe(Math.max(0,Math.min(1,a)),x,y,[0,58,100,138]);return al&&[156,146,122,al]});
const russ=malen((x,y,t,pan,voll)=>{const n=rausch(x/8,y/7.5,[12,10]);if(!voll){const a=n>.45&&bay(x,y)<.5?46:0;return a&&[44,45,49,a]}if(!pan)return[52,53,57,90];return[82,82,83,stufe(.35+n*.75,x,y,[96,122,150,172])]});
const glanz=i=>malen((x,y,t,pan)=>{if(!pan||t<2)return;const r=REIHEN.findIndex(a=>y>=a&&y<a+RPX),m=((x-(i*12+6)+(t-6)*.75+r*24)%96+96)%96,d=Math.min(m,96-m),a=d<1.6?74:d<3.2?(bay(x,y)<.5?56:28):d<5?(bay(x,y)<.35?36:0):0;return a&&[196,214,224,a]});
export function solar2(S,pkt){
 const each=f=>{for(let d=0;d<4;d++)f(d,DIRS[d])};
 // ---- Spiegel 2x2
 const NEIG=[.42,.96]; // steil, flach
 for(let h=0;h<16;h++)for(let n=0;n<2;n++)S(`spiegel_${h}_${n}`,2,2,2,(k,v)=>spiegel(k,1,1,h*Math.PI/8,NEIG[n],{eigen:1,russ:v.russ}),{base:{},
  // Russ nur, wo man die Vorderseite sieht. Bei 10 bis 14 steil schaut man auf den Ruecken
  layers:n||h<10||h>14?[[`spiegel_${h}_${n}_russ`,{russ:1},'halb:.45']]:[]});
 S('spiegel_nacht',2,2,2,k=>spiegel(k,1,1,HP,-HP,{H:.62}),{});
 // ---- Spiegelwerk 3x3
 pkt.spiegelwerk={};each((d,D)=>{const n=`spiegelwerk_${D}`,o={lauf:0,hof:0};S(n,3,3,3,(k,v)=>spiegelwerk(k,d,v),{base:o,layers:[0,1,2,3].map(i=>[`${n}_lauf_${i}`,{...o,lauf:i},'satz']).concat([1,2,3,4].map(i=>[`${n}_hof_${i}`,{...o,hof:i},'kran']))});
  pkt.spiegelwerk[D]={dachisolator:P(...[[.72,.59,.98],[1,.51,.98],[2.28,.59,.98],[1,.51,2.08]][d])}});
 // ---- Siliziumofen 3x3
 pkt.siliziumofen={};each((d,D)=>{const n=`siliziumofen_${D}`,o={quarz:0,kohle:0,glut:0};let M;S(n,3,3,3,(k,v)=>siliziumofen(k,d,v),{base:o,layers:[1,2].map(f=>[`${n}_quarz_${f}`,{...o,quarz:f},'kran']).concat([1,2].map(f=>[`${n}_kohle_${f}`,{...o,kohle:f},'kran']),[1,2,3].map(g=>[`${n}_glut_${g}`,{...o,glut:g},'kran']))});
  M=siliziumofen(dummy(),d,o);pkt.siliziumofen[D]={rutsche_anfang:P(...RUTSCHE[d][0]),rutsche_ende:P(...RUTSCHE[d][1]),dachisolator:P(...M)}});
 // ---- Kristallzieher 3x3
 pkt.kristallzieher={};each((d,D)=>{const n=`kristallzieher_${D}`,o={lauf:0,stab:0};S(n,3,3,4,(k,v)=>kristallzieher(k,d,v),{ext:5.2,base:o,layers:[0,1,2,3].map(i=>[`${n}_lauf_${i}`,{...o,lauf:i},'satz']).concat([0,1,2,3,4,5].map(i=>[`${n}_stab_${i}`,{...o,stab:i+1},'eigen']),[[`${n}_stab_ab`,{...o,stab:7},'eigen']])});
  pkt.kristallzieher[D]={rutsche_anfang:P(...RUTSCHE[d][0]),rutsche_ende:P(...RUTSCHE[d][1]),dachisolator:P(...[[.8,.55,1],[1,.49,1.06],[2.2,.55,1],[1,.49,2.02]][d])}});
 // ---- Stuecke auf dem Band
 for(let i=0;i<4;i++)S(`silizium_${i}`,1,1,.4,k=>silizium(k,.5,0,.5,.115+.008*i,[.3,-.4,.7,-.12][i]),{});
 for(let i=0;i<2;i++)S(`kristall_${i}`,1,1,.4,k=>kristall(k,.5,0,.5,.52,.095,[.16,-.2][i]),{});
 // ---- Sonnenturm 4x4
 {const o={kopf:0,lauf:0};S('sonnenturm',4,4,8,turm,{ext:7.5,base:o,layers:[0,1,2,3,4,5].map(i=>[`sonnenturm_kopf_${i}`,{...o,kopf:i},'satz:kopf']).concat([0,1,2,3].map(i=>[`sonnenturm_sand_${i}`,{...o,sand:i+1},'halb:.55']),[0,1,2,3].map(i=>[`sonnenturm_lauf_${i}`,{lauf:i,kopf:0},'satz:lauf']),DIRS.map((D,d)=>[`sonnenturm_rutsche_${D}`,{...o,rutsche:d},'kran']))});
 pkt.sonnenturm={dachisolator:P(3.42,.66,.66)}}
 // ---- Kristallmodul 3x3
 for(let a=0;a<3;a++)S(`kristallmodul_${a}`,3,3,.6,kmodul,{base:{art:a},clip:[0,0,3,3],noShadow:1,layers:a?[]:DIRS.map(D=>[`kristallmodul_schiene_${D}`,{art:0,[D]:1}]).concat(DIRS.map(D=>[`kristallmodul_rand_${D}`,{art:0},staub(D)]),[['kristallmodul_russ',{art:0},russ]],[...Array(8)].map((_,i)=>[`kristallmodul_glanz_${i}`,{art:0},glanz(i)]))});
 // ---- Getragene Bauteile
 S('last_spiegelwerk',1,1,.6,k=>{k.box(.5,0,.5,.44,.13,.3,'solarWand','flat');k.box(.5,.13,.5,.47,.03,.33,'solarDach','flat');k.box(.5,.16,.5,.3,.005,.2,'dark','flat',{b:0});k.O();k.cyl(.5,.165,.5,.1,.1,.03,'steel','metal',{seg:18});for(const x of[.36,.5,.64]){k.O();k.platte([x,0,.7],[x,.13,.67],.12,.12,.02,[0,.2,1],'spiegel3','fluegel')}},{noShadow:1});
 S('last_spiegel',1,1,.8,k=>spiegel(k,.5,.55,1.75,.7,{q:.29}),{noShadow:1});
 S('last_sonnenturm',1,1,1.1,k=>{k.box(.5,0,.55,.36,.05,.3,'concrete','conc');k.O();k.cyl(.5,.04,.55,.12,.07,.1,'turmSand','blatt',{seg:16});k.cyl(.5,.12,.55,.05,.045,.42,'turmSand','blatt',{seg:14});k.O();k.cyl(.5,.52,.55,.06,.1,.05,'steelD','metal',{seg:16});for(const s of[-1,1])k.box(.5+s*.085,.56,.55,.025,.17,.03,'steel','metal',{b:0});k.box(.5,.56,.55,.11,.17,.08,'kopf4','fire',{b:0});k.O();k.cyl(.5,.73,.55,.1,.12,.06,'steel','metal',{seg:16});k.cyl(.5,.791,.55,.085,.085,.004,'dark','flat',{seg:14});k.cyl(.5,.796,.55,.045,.045,.004,'sand','flat',{seg:12})},{noShadow:1});
 S('last_siliziumofen',1,1,.6,k=>{k.box(.5,0,.5,.42,.05,.32,'concrete','conc');k.O();k.cyl(.5,.04,.5,.16,.17,.12,'steelD','metal',{seg:20});k.cyl(.5,.16,.5,.18,.18,.02,'schamotte','blatt',{seg:20});k.cyl(.5,.181,.5,.13,.13,.004,'bogen4','fire',{seg:18});for(const x of[-.075,0,.075]){k.O();k.cyl(.5+x,.18,.5,.018,.018,.24,'mastix','flat',{seg:8})}k.O();for(const s of[-1,1])k.box(.5+s*.2,.05,.5,.035,.32,.05,'steel','metal',{b:0});k.box(.5,.36,.5,.45,.045,.06,'steel','metal',{b:0})},{noShadow:1});
 S('last_kristallzieher',1,1,.9,k=>{k.box(.5,0,.5,.42,.1,.3,'solarWand','flat');k.box(.5,.1,.5,.45,.03,.33,'solarDach','flat');k.O();k.cyl(.5,.13,.5,.12,.12,.05,'spule','metal',{seg:18});k.cyl(.5,.18,.5,.095,.09,.36,'kessel','blatt',{seg:18});k.box(.5,.22,.595,.08,.28,.01,'bogen2','fire',{b:0});k.box(.5,.22,.603,.036,.18,.01,'stab','fire',{b:0});k.O();k.cyl(.5,.54,.5,.1,.06,.04,'solarDach','metal',{seg:16});k.cyl(.5,.62,.5,.045,.045,.14,'stahl','metal',{rz:HP,seg:12});for(const s of[-1,1])k.box(.5+s*.09,.56,.5,.025,.1,.05,'mineBody','metal',{b:0})},{noShadow:1});
 // ---- Symbole
 S('symbol_spiegelwerk',3,3,3,k=>spiegelwerk(k,1,{lauf:1,hof:4}),{T:12,noShadow:1});
 S('symbol_spiegel',2,2,2,k=>spiegel(k,1,1.1,1.85,.62,{}),{T:18,noShadow:1});
 S('symbol_sonnenturm',2,2,4,k=>{k.box(1,0,1.1,1.5,.14,1.2,'concrete','conc');k.O();k.cyl(1,.12,1.1,.5,.24,.4,'turmSand','blatt',{seg:24});k.cyl(1,.4,1.1,.2,.17,1.35,'turmSand','blatt',{seg:20});k.cyl(1,1.0,1.1,.215,.215,.06,'steelD','metal',{seg:20});k.O();k.cyl(1,1.7,1.1,.2,.4,.2,'steelD','metal',{seg:24});k.cyl(1,1.9,1.1,.42,.42,.06,'steel','metal',{seg:24});scheibe(k,1,1.965,1.1,.36,5.2,3.6,0,20);k.O();for(const s of[-1,1])k.box(1+s*.33,1.95,1.1,.07,.8,.1,'steel','metal',{b:0});glut(k,[[.8,1.95,1.18,5],[1.2,1.95,1.18,5],[1.2,2.75,1.18,2.4],[.8,2.75,1.18,2.4]],[0,0,1],0);k.O();k.cyl(1,2.72,1.1,.28,.4,.2,'steelD','metal',{seg:24});k.cyl(1,2.92,1.1,.43,.43,.07,'steel','metal',{seg:24});k.cyl(1,2.99,1.1,.34,.34,.004,'dark','flat',{seg:20});k.cyl(1,2.995,1.1,.2,.2,.004,'sand','flat',{seg:16})},{T:14,links:40,noShadow:1,ext:4});
 S('symbol_siliziumofen',3,3,3,k=>siliziumofen(k,0,{quarz:2,kohle:2,glut:2}),{T:12,noShadow:1});
 S('symbol_kristallzieher',3,3,4,k=>kristallzieher(k,1,{lauf:0,stab:5}),{T:12,noShadow:1});
 S('symbol_silizium',1,1,.5,k=>{silizium(k,.4,0,.42,.125,.5);silizium(k,.62,0,.58,.135,-.2)},{noShadow:1});
 S('symbol_kristall',1,1,.5,k=>kristall(k,.5,0,.5,.74,.13,.3),{noShadow:1});
 // Tragebild und Symbol gebaut wie bei `modul`
 S('last_kristallmodul',1,1,.6,k=>{for(const z of[.3,.56]){k.O();const zf=z+.2;bahn(k,.5-8*PX,1,z,.24,zf,.08,{px:8,bw:16,zw:5});for(const s of[-1,1])k.box(.5+s*(8*PX-PX/2),0,zf-.03,PX,.08,.03,'schieneD','flat',{b:0})}},{noShadow:1});
 S('symbol_kristallmodul',3,3,.6,k=>{const p=1/12,py=12*.6242,pz=12*.78125,R=9;for(let r=0;r<3;r++){const a=1+r*11,hb=.55,hf=.12,zf=(a+R+hf*py)/pz;bahn(k,0,3,(a+hb*py)/pz,hb,zf,hf,{p,px:R,bw:12,zw:4});k.O();for(const x of[.25,1.5,2.75])k.box(x,0,zf-.06,p,hf,.05,'schieneD','flat',{b:0});for(const x of[0,3-p]){k.O();k.quad([x,hb+.01,(a+hb*py)/pz],[x+p,hb+.01,(a+hb*py)/pz],[x+p,hf+.01,zf],[x,hf+.01,zf],'kzellR','paneel')}}},{T:12,noShadow:1});
}
