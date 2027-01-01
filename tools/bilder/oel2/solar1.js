// Solar Stufe 1: Quarz, Glas, Mine, Glasofen (3x3), Modulwerk (4x4), Modul (3x3), Wechselrichter (3x3), Sandspeicher (3x3)
import {teile,sand,DIRS,DX,DZ,P} from './teile.js';import {werk,RUTSCHE} from './hallen.js';import {mine} from './welle1.js';import {isolatoren3,amRand,anschluss3} from './welle2.js';
const HP=Math.PI/2,PX=1/32,PY=.6242*32; // ein Bildpunkt in Feldern, Bildpunkte je Hoehe 1
// ---- Glasscheibe, liegend. L = Laenge, B = Breite, h = Dicke
export const scheibe=(k,x,y,z,L,B,h=.03,w=0)=>k.at(x,y,z,w,()=>{k.O();k.box(0,0,0,L,h,B,'glasK','flat',{b:0});k.box(0,h,0,L-.03,.002,B-.03,'glas','flat',{b:0});
 k.quad([-L*.34,h+.004,B*.5-.03],[-L*.2,h+.004,B*.5-.03],[L*.06,h+.004,-B*.5+.03],[-L*.08,h+.004,-B*.5+.03],'glasH','flat',{same:1});k.quad([L*.0,h+.004,B*.5-.03],[L*.06,h+.004,B*.5-.03],[L*.32,h+.004,-B*.5+.03],[L*.26,h+.004,-B*.5+.03],'glasH','flat',{same:1})});
// ---- Solarpaneele. Eine Bahn aus n Paneelen entlang x, hinten hoch (zb,hb), vorn niedrig (zf,hf). Alle Linien liegen auf dem Bildraster
// px = Hoehe der Bahn in Bildpunkten, ton(i) = Farbe der Zellen, bw = Breite eines Paneels in Bildpunkten, luecke = [x0,x1] ausgespart
export const bahn=(k,x0,n,zb,hb,zf,hf,o={})=>{const PX=o.p||1/32,px=o.px||12,bw=o.bw||24,zw=o.zw||6,ton=o.ton||(()=>'zell');const q=(x,t,e)=>[x,hb+(hf-hb)*t+e,zb+(zf-zb)*t];
 const von=o.von??-99,bis=o.bis??99,feld=(a,b,t0,t1,e,pal,same=1)=>{a=Math.max(a,von);b=Math.min(b,bis);if(b-a>.001)k.quad(q(a,t0,e),q(b,t0,e),q(b,t1,e),q(a,t1,e),pal,'paneel',{same})};
 k.O();k.part();for(let i=0;i<n;i++){const a=x0+i*bw*PX,b=a+bw*PX;feld(a,b,0,1,0,ton(i));
   for(let c=zw;c<bw;c+=zw)feld(a+c*PX,a+(c+1)*PX,1/px,1-1/px,.002,'zellN');            // Naehte zwischen den Zellen
   feld(a,b,Math.floor(px/2)/px,(Math.floor(px/2)+1)/px,.002,'zellN');
   feld(a,a+PX,0,1,.004,'zellR');feld(a,b,0,1/px,.004,'zellR')}
 const A=Math.max(von,x0),E=Math.min(bis,x0+n*bw*PX);k.box((A+E)/2,hf-.045,zf-.01,E-A,.045,.02,'schieneD','flat',{b:0,same:1})};
// Reihen einer Modulkachel: Oberkante im Bild, von hinten nach vorn. Mittlere Gasse breiter, dort laeuft die Schiene
export const REIHEN=[2,19,41,59],HB=.31,HF=.1,RPX=12;
const reihe=a=>({zb:(a+HB*PY)/25,zf:(a+RPX+HF*PY)/25});
const SCHLITZ=3*PX;
export const SCHIENE={y0:.05,h:.07,b:.125}; // Unterkante, Hoehe, Breite. Gleich in Modul und Wechselrichter
export const schiene=(k,a,b,o={})=>{const y=SCHIENE.y0,h=SCHIENE.h;k.O();k.beam([a[0],y+h/2,a[1]],[b[0],y+h/2,b[1]],SCHIENE.b,h,'schiene','schiene');};
export function solar1(S,pkt){
 const each=f=>{for(let d=0;d<4;d++)f(d,DIRS[d])};
 // ---- Quarzfeld: flache helle Sandflecken mit ausgefranstem Rand, darauf matte, milchige Brocken
 const fransen=(b,{I,N})=>{const weg=[],h=(x,y)=>{const s=Math.sin(x*12.99+y*78.23)*43758.5;return s-Math.floor(s)};for(let y=1;y<N-1;y++)for(let x=1;x<N-1;x++){const i=y*N+x;if(!b[i*4+3]||Math.round(I[i*4+1])!=21)continue;let n=0;for(const o of[-N,-1,1,N])if(!b[(i+o)*4+3])n++;if(n&&h(x,y)<.35*n)weg.push(i)}for(const i of weg)b[i*4+3]=0};
 const brocken=(k,x,z,s,w)=>{k.O();k.at(x,0,z,w,()=>{k.stumpf(0,0,0,s*2,s*1.6,s*1.1,s*.9,s*1.15,'quarz','quarz',s*.15,-s*.05);k.stumpf(s*1.0,0,s*.35,s*1.1,s*1.0,s*.6,s*.55,s*.62,'quarzD','quarz',-s*.05,0)})};
 for(let i=0;i<8;i++)S(`quarzfeld_${i}`,1,1,.4,k=>{k.seed(601+i*53);const s=i%2?1:-1,cx=.5+s*k.rr(.04,.12),cz=k.rr(.42,.58);
   k.O();for(let j=0;j<6;j++){const a=j*1.05+i,q=j?k.rr(.16,.3):0;sand(k,cx+Math.cos(a)*q*1.15,0,cz+Math.sin(a)*q*.8,j?k.rr(.12,.2):.26,j?k.rr(.08,.13):.18,j?k.rr(.02,.035):.045,0,{type:'sandweich'})}
   if(i%2)sand(k,.5-s*k.rr(.34,.42),0,k.rr(.12,.2),.12,.07,.02,0,{type:'sandweich'});
   brocken(k,cx+k.rr(-.2,.2),cz+k.rr(-.12,.12),[.13,.125,.15,.11,.14,.12,.12,.13][i],k.rr(-.7,.7));
   if(i%3!=1)brocken(k,.5-s*k.rr(.22,.34),k.rr(.2,.8),k.rr(.055,.075),k.rr(-.7,.7))},{nach:fransen,leer:'schatten'});
 // ---- Stuecke auf dem Band
 for(let i=0;i<4;i++)S(`quarz_${i}`,1,1,.4,k=>{k.seed(71+i*13);const r=.15+.012*i;sand(k,.5,0,.5,r*1.12,r,.15+.01*i);k.O();const a=[.6,2.4,4.2,5.4][i];k.lump(.5+Math.cos(a)*r*.7,.06,.5+Math.sin(a)*r*.55+.03,.05,{pal:'quarz',type:'quarz'})},{schattenbau:k=>k.cyl(.5,0,.5,.17+.01*i,.12,.2,'quarz','flat')});
 for(let i=0;i<2;i++)S(`glas_${i}`,1,1,.4,k=>{const w=[.12,-.16][i];scheibe(k,.5,0,.5,.42,.3,.035,w);scheibe(k,.5+[.02,-.02][i],.05,.49,.4,.28,.035,w+[-.1,.12][i])},{});
 each((d,D)=>S(`mine_quarz_${D}`,2,2,2.4,(k,v,f)=>mine(k,d,f,'quarz'),{geoFrames:6,noShadow:1}));
 // ---- Glasofen 3x3: hinten der helle Sandtrog ueber alle drei Felder, in der Mitte die Wanne aus feuerfestem Stein mit offenem Glasbad,
 // daneben laeuft das Glasband auf Rollen zur Rutsche und kuehlt ab: honiggelb, rot, am Ende klar
 const glasofen=(k,d,v)=>{const w=werk(k,d),{t,X,quer}=w;w.platte();for(let i=0;i<3;i++){const p=w.G(i+.5,0,.5);t.jaws(d,p[0],p[2])}
  const g=v.glut;
  // Wanne: x0..x1, z0..z1, Hoehe h. dach = Anteil der Tiefe (hinten), den das Gewoelbe deckt
  const wanne=(x0,x1,z0,z1,h,dach,ex=(x0+x1)/2)=>{const x=(x0+x1)/2,z=(z0+z1)/2,B=x1-x0,D=z1-z0;k.O();k.box(x,.06,z,B+.1,.1,D+.1,'concrete','conc');
   const m=.17,zi=z0+D*dach;k.box(x,.1,z,B,h-.16,D,'schamotte','brick');for(const s of[-1,1])k.box(x+s*(B/2-m/2),.1,z,m,h,D,'schamotte','brick');k.box(x,.1,z1-m/2,B,h,m,'schamotte','brick');
   // Glasbad
   const y=h-.02,bx=B-2*m,bz=z1-m-zi;k.box(x,y-.04,zi+bz/2,bx,.04,bz,'dark','flat',{b:0});
   if(!g)for(const[a,b,l]of[[-.22,.3,.3],[.18,.62,.36]])k.box(x+a*bx,y+.001,zi+bz*b,bx*l,.002,PX,'glasK','flat',{b:0});
   else{k.eigen(1);const nx=Math.round(bx*32),nz=Math.round(bz*25);for(let i=0;i<nx;i++)for(let j=0;j<nz;j++){const u=i/nx,q=j/nz,e=Math.min(i,nx-1-i,j+1,nz-1-j);const f=Math.sin(u*9+g*2.1+q*4)+Math.sin(q*8-g*1.7+u*5);const s=e<1?2:f>1.45?5:f>.05?4:3;k.quad([x-bx/2+i*PX,y+.004,zi+j/25],[x-bx/2+(i+1)*PX,y+.004,zi+j/25],[x-bx/2+(i+1)*PX,y+.004,zi+(j+1)/25],[x-bx/2+i*PX,y+.004,zi+(j+1)/25],'glut'+s,'fire',{same:1})}k.eigen(0)}
   // Gewoelbe ueber dem hinteren Teil: liegende Tonne aus Stein, Stahlbaender darum
   const zg=(z0+zi)/2,r=(zi-z0)/2+.02;const tonne=(a,b,R,pal,ty)=>{const g=8;k.part();for(let i=0;i<g;i++){const p=i*Math.PI/g,q=(i+1)*Math.PI/g,y1=e=>.1+h+Math.sin(e)*R*.62,z1=e=>zg-Math.cos(e)*R;k.quad([a,y1(p),z1(p)],[b,y1(p),z1(p)],[b,y1(q),z1(q)],[a,y1(q),z1(q)],pal,ty,{same:1})}};
   k.O();tonne(x0+.02,x1-.02,r,'schamotte','flat');k.box(x,.1,zi-.04,B,h+.02,.08,'schamotteD','brick');
   for(const s of[-1,1]){k.part();const xs=x+s*(B/2-.02);k.scholle&&0;for(let i=0;i<8;i++){const p=i*Math.PI/8,q=(i+1)*Math.PI/8;k.quad([xs,.1+h,zg],[xs,.1+h+Math.sin(p)*r*.62,zg-Math.cos(p)*r],[xs,.1+h+Math.sin(q)*r*.62,zg-Math.cos(q)*r],[xs,.1+h,zg],'schamotteD','flat',{same:1})}}
   k.O();const n=B>1.5?4:3;for(let i=0;i<n;i++){const a=x0+.12+i*(B-.24)/(n-1);tonne(a-.04,a+.04,r+.035,'steelD','metal')}
   // Stahlstuetzen vorn und Traeger rundum
   k.O();for(let i=0;i<n;i++){const a=x0+.05+i*(B-.1)/(n-1);k.box(a,.1,z1+.02,.08,h+.03,.07,'steelD','metal')}k.box(x,.1+h*.62,z1+.02,B+.04,.07,.06,'steelD','metal');
   // Einwurf oben auf dem Gewoelbe
   k.O();const ye=.1+h+r*.62;k.box(ex,ye-.1,zg,.44,.16,.36,'steel','metal');k.box(ex,ye+.06,zg,.32,.004,.25,'dark','flat',{b:0});
   // Schauloecher in der Vorderwand
   for(let i=0;i<n-1;i++){const a=x0+.05+(i+.5)*(B-.1)/(n-1);k.O();k.box(a,.2,z1+.005,.24,.16,.03,'steel','metal',{b:0});k.box(a,.225,z1+.022,.17,.1,.02,'dark','flat',{b:0});if(g){k.eigen(1);k.box(a,.225,z1+.034,.17,.1,.02,(i+g)%3?'glut3':'glut4','fire',{b:0});k.eigen(0)}}
   return[x,ye,zg]};
  // Glasband von a nach b (Mitte, waagrecht), Breite br. Rollen quer darunter, seitlich Stahltraeger. Abkuehlung entlang des Wegs
  const band=(a,b,br)=>{const L=Math.hypot(b[0]-a[0],b[1]-a[1]),u=[(b[0]-a[0])/L,(b[1]-a[1])/L],q=(s,o,y)=>[a[0]+u[0]*s-u[1]*o,y,a[1]+u[1]*s+u[0]*o],y=.36;k.O();
   for(const s of[-1,1])k.beam(q(-.04,s*(br/2+.05),y-.06),q(L,s*(br/2+.05),y-.06),.08,.18,'steel','metal');k.beam(q(0,0,.2),q(L,0,.2),br,.08,'steelD','metal');for(const s of[.12,L-.12])for(const e of[-1,1])k.box(...q(s,e*(br/2+.02),.06),.1,.24,.1,'steelD','metal');
   const n=Math.round(L/.125);for(let i=0;i<n;i++)k.beam(q((i+.5)*L/n,-br/2,y-.06),q((i+.5)*L/n,br/2,y-.06),.045,1,i%2?'steel':'stahl','metal',{round:1});
   if(g){k.eigen(1);const G=['glut5','glut4','glut4','glut3','glut3','glut2','glut2','glasW','glasW','glas','glas','glas'],m=Math.round(L*(quer?32:25));for(let i=0;i<m;i++){const s=(i+.5)/m*G.length,w=((i*7+g*5)%3-1)*.35,p=G[Math.max(0,Math.min(G.length-1,Math.floor(s+w)))],f=p.startsWith('glut');k.quad(q(i*L/m,-br/2+.03,y+.01),q((i+1)*L/m,-br/2+.03,y+.01),q((i+1)*L/m,br/2-.03,y+.01),q(i*L/m,br/2-.03,y+.01),p,f?'fire':'flat',{same:1})}
    // eine Schnittfuge kurz vor der Rutsche, sie wandert mit
    const s=L*(.74+.07*g);k.quad(q(s,-br/2+.03,y+.014),q(s+PX,-br/2+.03,y+.014),q(s+PX,br/2-.03,y+.014),q(s,br/2-.03,y+.014),'glasK','flat',{same:1});k.eigen(0)}};
  // Lippe: aus der Wanne fliesst das Glas in einer kurzen Rinne auf das Band
  const lippe=(a,b)=>{t.rutsche(a,b,.34,'schamotteD');if(g){k.eigen(1);const w=(j,s)=>a[j]+(b[j]-a[j])*s;for(let i=0;i<3;i++)k.beam([w(0,i/3),w(1,i/3)+.045,w(2,i/3)],[w(0,(i+1)/3),w(1,(i+1)/3)+.045,w(2,(i+1)/3)],.27,.03,(i+g)%3?'glut5':'glut4','fire',{b:0,same:i>0});k.eigen(0)}};
  let M;
  if(quer){t.trog(X(.7),1.5,.74,2.84,.44,'putz','quarz',v.sand);const p=[X(1.2),X(2.9)].sort((a,b)=>a-b);band([X(1.24),2.5],[X(2.24),2.5],.44);M=wanne(p[0],p[1],.2,1.86,.52,.46);
   t.lift([X(.8),.48,.62],[X(1.86),1.12,.58],.32);lippe([X(1.46),.56,1.84],[X(1.46),.4,2.42])}
  else if(d==1){t.trog(1.5,.62,2.84,.7,.4,'putz','quarz',v.sand);band([.5,1.16],[.5,2.14],.44);M=wanne(1.2,2.9,1.2,2.78,.48,.42);t.lift([1.9,.44,.72],[2.04,.98,1.4],.32);lippe([1.22,.56,1.42],[.6,.4,1.42])}
  else{band([.5,1.9],[.5,.84],.44);M=wanne(1.2,2.62,.2,1.7,.5,.44,2.3);lippe([1.22,.56,1.62],[.6,.4,1.62]);t.trog(1.5,2.34,2.84,.68,.36,'putz','quarz',v.sand);t.lift([2.8,.4,2.14],[2.5,.98,.62],.28)}
  w.rutsche();return M};
 pkt.glasofen={};each((d,D)=>{const n=`glasofen_${D}`,o={sand:0,glut:0};S(n,3,3,3,(k,v)=>glasofen(k,d,v),{base:o,layers:[1,2].map(f=>[`${n}_vorrat_${f}`,{...o,sand:f},'kran']).concat([1,2,3].map(g=>[`${n}_glut_${g}`,{...o,glut:g},'kran']))});
  pkt.glasofen[D]={rutsche_anfang:P(...RUTSCHE[d][0]),rutsche_ende:P(...RUTSCHE[d][1]),dachisolator:P(...[[2.72,.75,.9],[2.72,.7,1.86],[.28,.75,.9],[1.38,.72,.82]][d])}});
 // ---- Modulwerk 4x4: Aufbau wie das Batteriewerk. Auf dem Dach der Vorhalle eigene Paneele, in der Mitte der Tisch, auf dem das Modul waechst, daneben der Greifarm, vorn der Hof
 // Flache Tafel: Ecke x0,z0 bis x1,z1 auf Hoehe y. teil 1 = Glas, 2 = Folie, Kupferbaender und erste Zellreihe, 3 = halb belegt, 4 = ganz belegt, 5 = mit Rahmen
 const tafel=(k,x0,z0,x1,z1,y,teil,zx=8,zz=6)=>{const B=x1-x0,D=z1-z0,c=(x0+x1)/2,m=(z0+z1)/2;k.O();k.box(c,y,m,B,.045,D,'glasK','flat',{b:0});k.box(c,y+.045,m,B-.05,.003,D-.06,'glas','flat',{b:0});const e=y+.05;
  if(teil==1){for(const[a,b,w]of[[.12,.3,.1],[.36,.54,.05],[.62,.8,.12]])k.quad([x0+B*a,e,z1-.06],[x0+B*(a+w),e,z1-.06],[x0+B*(b+w),e,z0+.06],[x0+B*b,e,z0+.06],'glasH','flat',{same:1});return}
  const r=.07,u=x0+r,o=z0+r+.02,nx=Math.max(1,Math.round((B-2*r)*32/zx)),nz=Math.max(1,Math.round((D-2*r-.04)*25/zz)),dx=(B-2*r)/nx,dz=(D-2*r-.04)/nz;
  if(teil<4){k.box(c,e,m,B-2*r,.004,D-2*r-.04,'folie','flat',{b:0});for(let i=0;i<nx;i++)k.box(u+(i+.5)*dx,e+.004,m,PX,.003,D-2*r-.06,'spule','flat',{b:0,same:i>0})}
  const reihen=teil==2?Math.max(1,Math.round(nz*.25)):teil==3?Math.round(nz*.6):nz;k.part();
  for(let j=0;j<reihen;j++)for(let i=0;i<nx;i++){const X=u+i*dx,Z=o+j*dz;k.quad([X,e+.01,Z],[X+dx,e+.01,Z],[X+dx,e+.01,Z+dz],[X,e+.01,Z+dz],'zellN','paneel',{same:1});k.quad([X+(i?PX:0),e+.012,Z+(j?.04:0)],[X+dx,e+.012,Z+(j?.04:0)],[X+dx,e+.012,Z+dz],[X+(i?PX:0),e+.012,Z+dz],(i*3+j*2)%7==1?'zell2':'zell','paneel',{same:1})}
  if(teil>4){k.O();for(const s of[-1,1]){k.box(c+s*(B/2-.02),y,m,.06,.075,D+.04,'stahl','metal');k.box(c,y,m+s*(D/2-.02),B+.04,.075,.075,'stahl','metal')}
   k.quad([x0+B*.3,e+.02,z1-.08],[x0+B*.36,e+.02,z1-.08],[x0+B*.36+D*.45,e+.02,z0+.08],[x0+B*.3+D*.45,e+.02,z0+.08],'zellN','paneel',{same:1})}};
 // Stapel fertiger Module auf einer Palette, n Stueck
 const stapel=(k,x,z,B,D,n)=>{k.O();for(const s of[-1,0,1])if(B>D)k.box(x+s*B*.38,.1,z,.12,.08,D,'bohle1','wood');else k.box(x,.1,z+s*D*.38,B,.08,.12,'bohle1','wood');
  // Lagen zu je zwei Bildpunkten, auf dem Raster: heller Rahmen, dunkle Fuge
  const zv=(z+D/2)*25,y0=(zv-Math.round(zv-.18*PY))/PY,s=2/PY;for(let i=0;i<n;i++){const y=y0+i*s;k.part();k.box(x,y,z,B-.02,s/2,D,'zell','blatt',{b:0});k.box(x,y+s/2,z,B,s/2,D,i%2?'zellR':'schiene','blatt',{b:0})}
  const y=y0+n*s,nx=Math.round((B-.08)*32/6),nz=Math.round((D-.1)*25/5),dx=(B-.08)/nx,dz=(D-.1)/nz,u=x-B/2+.04,o=z-D/2+.05;k.part();for(let j=0;j<nz;j++)for(let i=0;i<nx;i++){const X=u+i*dx,Z=o+j*dz;k.quad([X,y+.002,Z],[X+dx,y+.002,Z],[X+dx,y+.002,Z+dz],[X,y+.002,Z+dz],'zellN','paneel',{same:1});k.quad([X+(i?PX:0),y+.004,Z+(j?.04:0)],[X+dx,y+.004,Z+(j?.04:0)],[X+dx,y+.004,Z+dz],[X+(i?PX:0),y+.004,Z+dz],'zell','paneel',{same:1})}};
 const modulwerk=(k,d,v)=>{const w=werk(k,d,4),{t,quer,G,kasten}=w;w.platte();
  const Z=quer?{v0:.45,v1:1.12,b0:1.2,b1:2.84,wm:2.1,h:3.4,vh:.5}:d==1?{v0:.82,v1:1.36,b0:1.42,b1:2.84,wm:2.2,h:3.4,vh:.4}:{v0:.8,v1:1.34,b0:1.42,b1:2.84,wm:2.2,h:3.36,vh:.4};
  w.eingang(Z.v0);const bm=(Z.b0+Z.b1)/2,bt=Z.b1-Z.b0;
  k.O();kasten(2,.08,bm,3.84,.015,bt,'hofD','flat',{b:0});kasten(2,.08,(Z.b1+3.94)/2,3.84,.02,3.94-Z.b1-.04,'concrete','conc',{b:0});for(const q of[Z.b0+.05,Z.b1-.05])kasten(2,.095,q,3.8,.02,.045,'steel','metal',{b:0});
  const yd=w.vorhalle(Z.v0,Z.v1,Z.vh,{wand:'wall2',wt:'flat',dach:'roof2',luken:[]});
  // eigene Paneele auf dem Dach der Vorhalle, je Feld eines
  {const c=(Z.v0+Z.v1)/2+.05,D=Z.v1-Z.v0-.16;for(let i=0;i<4;i++){const p=G(i+.5,0,c),B=quer?D:.78,T=quer?.72:D;k.O();k.box(p[0],yd,p[2],B,.05,T,'zellR','flat',{b:0});const nx=Math.round((B-.07)*32/6),dx=(B-.07)/nx;for(let j=0;j<2;j++)for(let i=0;i<nx;i++){const X=p[0]-B/2+.035+i*dx,Z=p[2]-T/2+.05+j*(T-.1)/2;k.quad([X,yd+.052,Z],[X+dx,yd+.052,Z],[X+dx,yd+.052,Z+(T-.1)/2],[X,yd+.052,Z+(T-.1)/2],'zellN','paneel',{same:1});k.quad([X+(i?PX:0),yd+.054,Z+(j?.04:0)],[X+dx,yd+.054,Z+(j?.04:0)],[X+dx,yd+.054,Z+(T-.1)/2],[X+(i?PX:0),yd+.054,Z+(T-.1)/2],'zell','paneel',{same:1})}}}
  k.O();if(quer){const xc=G(0,0,bm)[0];k.box(xc,.06,.12,bt,.62,.1,'wall2','flat');k.box(xc,.68,.12,bt+.04,.06,.16,'concrete','conc');for(const s of[-1,1])k.box(xc+s*.38,.3,.18,.5,.24,.02,'windowDark','winD',{b:0});k.box(xc,.06,3.88,bt,.14,.1,'wall2','flat');k.box(xc,.2,3.88,bt+.04,.04,.14,'concrete','conc')}
  else{const zc=G(0,0,bm)[2];for(const x of[.12,3.88]){k.box(x,.06,zc,.1,.3,bt,'wall2','flat');k.box(x,.36,zc,.16,.06,bt+.04,'concrete','conc')}if(d==1)for(let i=0;i<4;i++)k.box(.5+i,.09,Z.v1+.01,.62,Z.vh-.1,.03,'dark','flat',{b:0})}
  // An den Enden wartet, was hineinkommt: stehende Glasscheiben im Gestell und Kupferrollen
  {const p=G(.5,0,Z.wm);k.O();k.box(p[0],.09,p[2],.56,.07,.42,'steelD','metal');for(let i=0;i<4;i++){k.O();k.box(p[0],.16,p[2]-.13+i*.09,.5,.3-.03*(i%2),.035,'glas','flat',{b:0});k.box(p[0],.45-.03*(i%2),p[2]-.13+i*.09,.5,.02,.04,'glasH','flat',{b:0,same:1})}k.O();for(const s of[-1,1])k.box(p[0]+s*.28,.1,p[2],.05,.3,.42,'steel','metal')}
  {const p=G(3.5,0,Z.wm);for(let i=0;i<2;i++){const z=p[2]+(i-.5)*.34;k.O();k.cyl(p[0],.23,z,.13,.13,.3,'spule','metal',{rz:HP,seg:20});for(const s of[-1,1])k.cyl(p[0]+s*.17,.24,z,.16,.16,.04,'steel','metal',{rz:HP,seg:20})}}
  // Tisch mit Rollen am Rand
  const la=2.12,lq=quer?1.16:.98,y=.34;k.O();for(const a of[-1,0,1])for(const s of[-1,1])kasten(2+a*(la/2-.08),.09,Z.wm+s*(lq/2-.08),.1,y-.12,.1,'steelD','metal');kasten(2,y-.06,Z.wm,la+.12,.08,lq+.1,'steel','metal');kasten(2,y+.02,Z.wm,la+.02,.006,lq,'steelD','metal',{b:0});
  if(v.bau){k.eigen(1);const A=G(2-la/2+.04,0,Z.wm-lq/2+.03),B=G(2+la/2-.04,0,Z.wm+lq/2-.03);tafel(k,Math.min(A[0],B[0]),Math.min(A[2],B[2]),Math.max(A[0],B[0]),Math.max(A[2],B[2]),y+.03,v.bau);k.eigen(0)}
  // Greifarm: steht zwischen Vorhalle und Tisch, der Saugkopf faehrt ueber den Tisch
  const fuss=G(2,0,Z.b0+.2);k.O();k.cyl(fuss[0],.09,fuss[2],.17,.17,.12,'steelD','metal',{seg:20});k.cyl(fuss[0],.2,fuss[2],.12,.12,.16,'mineBody','metal',{seg:18});
  if(v.arm){k.eigen(1);const a=1.28+(v.arm-1)*.48,kopf=G(a,.66,Z.wm+.05),kn=[(fuss[0]*.45+kopf[0]*.55),1.12,(fuss[2]*.45+kopf[2]*.55)];k.O();k.beam([fuss[0],.36,fuss[2]],kn,.11,.12,'mineBody','metal');k.beam(kn,[kopf[0],.72,kopf[2]],.09,.1,'mineBody','metal');k.O();k.ball(...kn,.09,'steelD','metal',{seg:12});k.O();k.box(kopf[0],.54,kopf[2],.07,.18,.07,'steelD','metal');k.box(kopf[0],.5,kopf[2],.34,.05,.26,'steel','metal');k.eigen(0)}
  // Hof
  for(const a of[.72,2,3.28]){const p=G(a,0,Z.h);k.O();for(const s of[-1,1])kasten(a+s*.3,.1,Z.h,.09,.03,.86,'bohle1','wood')}
  k.eigen(1);const N=[[],[3],[5,3],[6,5,4]][v.hof];N.forEach((n,i)=>{const p=G([.72,2,3.28][i],0,Z.h);if(quer)stapel(k,p[0],p[2],.76,.98,n);else stapel(k,p[0],p[2]+.0,1.02,.68,n)});k.eigen(0)};
 pkt.modulwerk={};each((d,D)=>{const n=`modulwerk_${D}`,o={bau:0,hof:0,arm:0};S(n,4,4,3,(k,v)=>modulwerk(k,d,v),{base:o,layers:[1,2,3,4,5].map(i=>[`${n}_bau_${i-1}`,{...o,bau:i},'kran']).concat([1,2,3].map(i=>[`${n}_hof_${i}`,{...o,hof:i},'kran']),[1,2,3,4].map(i=>[`${n}_arm_${i-1}`,{...o,arm:i},'kran']))});
  pkt.modulwerk[D]={dachisolator:P(...[[.78,.63,1],[1,.53,1.1],[3.22,.63,1],[1,.53,2.94]][d])}});
 // ---- Modul 3x3: vier niedrige Bahnen, die nahtlos zum Nachbarn weiterlaufen. Gerendert wird immer mit Nachbarn ringsum, ausgeschnitten wird die eigene Flaeche
 const TON=[[0,0,1,0, 1,0,0,0, 0,0,0,1, 0,1,0,0],[0,1,0,0, 0,0,0,1, 1,0,0,0, 0,0,1,0],[1,0,0,0, 0,0,1,0, 0,1,0,0, 0,0,0,1]];
 const modul=(k,v)=>{for(let iz=-1;iz<2;iz++)for(let r=0;r<4;r++){const{zb,zf}=reihe(REIHEN[r]),z=iz*3;
   const ton=i=>{const c=((i%4)+4)%4,own=iz==0&&i>=4&&i<8;return TON[own?v.art:0][r*4+c]?'zell2':'zell'};
   // Schienen nach N und S liegen in einem Schlitz zwischen den Paneelen
   const schlitz=iz==0&&((v.S&&r>1)||(v.N&&r<2));
   if(!schlitz)bahn(k,-3,12,zb+z,HB,zf+z,HF,{ton});else{bahn(k,-3,12,zb+z,HB,zf+z,HF,{ton,bis:1.5-SCHLITZ});bahn(k,-3,12,zb+z,HB,zf+z,HF,{ton,von:1.5+SCHLITZ})}
   k.O();for(let x=-3+.375;x<6;x+=.75)k.box(x,0,zf+z-.03,PX*1.5,HF,.03,'schieneD','flat',{b:0})}
  // Sammelkasten in der Mitte jeder Kachel, von ihm gehen die Schienen aus
  for(let iz=-1;iz<2;iz++)for(let ix=-1;ix<2;ix++){k.O();k.box(1.5+ix*3,0,1.5+iz*3,.24,.17,.17,'gehause','metal');k.box(1.5+ix*3,.17,1.5+iz*3,.16,.012,.09,'schieneD','flat',{b:0})}
  k.eigen(1);DIRS.forEach((D,d)=>{if(v[D])schiene(k,[1.5+DX[d]*.12,1.5+DZ[d]*.08],[1.5+DX[d]*1.9,1.5+DZ[d]*1.9])});k.eigen(0)};
 const CLIP=[0,0,3,3];
 // Gemaltes ueber den Paneelen. f(x,y,t) = [r,g,b,a] oder nichts, x und y im Bild der Kachel, t = Lage im Paneel von oben
 const B4=[0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5],bay=(x,y)=>(B4[(y&3)*4+(x&3)]+.5)/16;
 const hash=(x,y)=>{const s=Math.sin(x*127.1+y*311.7)*43758.5453;return s-Math.floor(s)};
 const rausch=(x,y,p)=>{const a=Math.floor(x),b=Math.floor(y),u=x-a,v=y-b,m=(n,p)=>((n%p)+p)%p,h=(i,j)=>hash(m(a+i,p[0]),m(b+j,p[1])),f=t=>t*t*(3-2*t);return(h(0,0)*(1-f(u))+h(1,0)*f(u))*(1-f(v))+(h(0,1)*(1-f(u))+h(1,1)*f(u))*f(v)};
 const malen=f=>(q,{b,I,OX,OY,N})=>{for(let y=0;y<75;y++)for(let x=0;x<96;x++){const i=((y+OY)*N+x+OX)*4,pan=b[i+3]&&Math.round(I[i+1])==23;let t=0;for(let r=0;r<4;r++)if(y>=REIHEN[r]&&y<REIHEN[r]+RPX)t=y-REIHEN[r]+1;const c=f(x,y,t,pan,b[i+3]>0);if(c&&c[3]>0)for(let j=0;j<4;j++)q[i+j]=Math.round(c[j])}};
 const stufe=(a,x,y,L)=>{const n=L.length-1,s=Math.max(0,Math.min(n,Math.floor(a*n+bay(x,y))));return L[s]};
 // Staub: am Rand der Flaeche dicht, nach innen duenner, unten am Paneel mehr
 const staub=D=>malen((x,y,t,pan)=>{if(!pan)return;if(D=='E'&&x==95)return[147,157,165,255];const e={E:95-x,W:x,N:y-2,S:72-y}[D],w=D=='E'||D=='W'?26:22;if(e>w)return;const n=rausch(x/7,y/6,[999,999]);const a=(1-e/w)*.95+(n-.5)*.45+(t>9?.16:0)-.08;const al=stufe(Math.max(0,Math.min(1,a)),x,y,[0,58,100,138]);return al&&[156,146,122,al]});
 const russ=malen((x,y,t,pan,voll)=>{const n=rausch(x/8,y/7.5,[12,10]);if(!voll){const a=n>.45&&bay(x,y)<.5?46:0;return a&&[44,45,49,a]}if(!pan)return[52,53,57,90];const a=stufe(.35+n*.75,x,y,[96,122,150,172]);return[82,82,83,a]});
 const glanz=i=>malen((x,y,t,pan)=>{if(!pan||t<2)return;const r=REIHEN.findIndex(a=>y>=a&&y<a+RPX);const m=((x-(i*12+6)+(t-6)*.75+r*24)%96+96)%96,d=Math.min(m,96-m);const a=d<1.6?74:d<3.2?(bay(x,y)<.5?56:28):d<5?(bay(x,y)<.35?36:0):0;return a&&[196,214,224,a]});
 for(let a=0;a<3;a++)S(`modul_${a}`,3,3,.6,modul,{base:{art:a},clip:CLIP,noShadow:1,layers:a?[]:DIRS.map(D=>[`modul_schiene_${D}`,{art:0,[D]:1}]).concat(DIRS.map(D=>[`modul_rand_${D}`,{art:0},staub(D)]),[['modul_russ',{art:0},russ]],[...Array(8)].map((_,i)=>[`modul_glanz_${i}`,{art:0},glanz(i)]))});
 S('modul',3,3,.6,modul,{base:{art:0},clip:CLIP,ohneBild:1})
 // ---- Wechselrichter 3x3: flacher breiter Kasten. An jeder Seitenmitte eine Aufnahme aus zwei hellen Backen, darin rastet die Modulschiene ein.
 // Kupfer laeuft vom Kasten zu den acht Isolatoren. Hinten auf dem Dach vier Lueftungsklappen, vorn schraege Kuehlrippen
 const Y0=SCHIENE.y0,wr=(k,v)=>{const t=teile(k);if(!v.nur)k.box(1.5,0,1.5,2.94,Y0,2.94,'concrete','conc');
  const X0=.62,X1=2.38,Zh=.72,Zm=1.52,Zv=2.14; // Kasten hinten hoch, vorn schraeg
  // Kupferschienen
  if(!v.nur){k.O();const von=[[.72,.8],[1.04,.8],[2.28,.8],[.7,1.78],[2.3,1.78],[.8,2.05],[1.8,2.05],[2.2,2.05]];
  isolatoren3.forEach(([x,z],i)=>{const m=i==3||i==4,s=i==6;k.beam([von[i][0],Y0+.025,von[i][1]],[x,Y0+.025,z+(m?.16:0)],.075,.05,'copper','metal')});
  // Isolatoren. In den Seitenmitten stehen sie auf einer kleinen Bruecke ueber der Schiene
  isolatoren3.forEach(([x,z],i)=>{if(i==3||i==4||i==6){const q=i==6;k.O();if(q)k.box(x-.17,Y0,z,.08,.2,.2,'concreteD','conc');else k.box(x,Y0,z-.17,.2,.2,.08,'concreteD','conc');k.box(x-(q?.04:0),Y0+.19,z-(q?0:.04),q?.34:.2,.045,q?.2:.34,'concrete','conc');t.isolator(x,z,.64,Y0+.18)}else t.isolator(x,z,.89,Y0)});
  // Schienen vom Rand in den Kasten, Aufnahmen am Rand
  DIRS.forEach((D,d)=>{const p=(l,q,y)=>[1.5+DX[d]*l+DZ[d]*q,y,1.5+DZ[d]*l+DX[d]*q],innen=[.8,.58,.8,.7][d];
   schiene(k,[p(innen,0,0)[0],p(innen,0,0)[2]],[p(1.24,0,0)[0],p(1.24,0,0)[2]]);
   k.O();const a=p(1.355,0,0);k.box(a[0],Y0,a[2],d%2?.17:.23,.004,d%2?.23:.17,'dark','flat',{b:0});
   for(const s of[-1,1]){const vorn=d%2==0&&s*DX[d]>0,h=vorn?.07:.17,a=p(1.22,s*.125,Y0+.01+h/2),b=p(1.47,s*(vorn?.165:.14),Y0+.01+h/2);k.beam(a,b,.1,h,'stahl','schiene')} // vordere Backe bei E und W niedrig, sonst verdeckt sie den Schlitz
   if(v[D]){k.eigen(1);schiene(k,[p(1.2,0,0)[0],p(1.2,0,0)[2]],[p(1.7,0,0)[0],p(1.7,0,0)[2]]);k.eigen(0)}})}
  // Kasten
  const H=.56,w=X1-X0,c=1.5;k.O();k.box(c,Y0,(Zh+Zv)/2,w+.1,.07,Zv-Zh+.1,'steelD','metal');k.box(c,Y0+.07,(Zh+Zm)/2,w,H-.07,Zm-Zh,'gehause','flat');k.box(c,Y0+H,(Zh+Zm)/2,w+.06,.05,Zm-Zh+.06,'gehause','metal');
  // Kuehlrippen: vorn schraeg abfallend, dazwischen dunkel
  const h0=H-.06,h1=.16;k.part();k.quad([X0+.04,Y0+h0-.1,Zm],[X1-.04,Y0+h0-.1,Zm],[X1-.04,Y0+h1-.06,Zv],[X0+.04,Y0+h1-.06,Zv],'dark','flat');k.box(c,Y0+.07,Zv-.02,w-.04,h1-.1,.04,'steelD','metal');
  for(let i=0;i<14;i++){const x=X0+.05+i*(w-.1)/13;if(Math.abs(x-c)<.2)continue;k.part();const q=[[x,h0,Zm],[x,h1,Zv]];k.beam([x,Y0+h0-.05,Zm-.02],[x,Y0+h1-.05,Zv+.02],.065,.15,'gehause','metal',{same:1})}
  // Klemmkasten in der Mitte vorn: hier laeuft die vordere Schiene hinein
  k.O();k.box(c,Y0+.05,(Zm+Zv)/2+.02,.4,.4,Zv-Zm+.06,'gehause','flat');k.box(c,Y0+.45,(Zm+Zv)/2+.02,.44,.045,Zv-Zm+.1,'gehause','metal');k.box(c,Y0+.04,Zv+.055,.22,.17,.02,'dark','flat',{b:0});
  // Klappen
  for(let i=0;i<4;i++){const x=X0+.24+i*(w-.48)/3,zb=Zh+.1,zf=Zm-.08,y=Y0+H+.05,b=.34;k.O();for(const s of[-1,1])k.box(x+s*(b/2+.015),y,(zb+zf)/2,.035,.03,zf-zb+.06,'steelD','metal',{b:0});
   if(i<v.last){k.eigen(1);k.box(x,y+.031,(zb+zf)/2,b,.004,zf-zb,'dark','flat',{b:0});k.O();k.torus(x,y+.04,(zb+zf)/2+.02,.135,.02,'steel',1);k.cyl(x,y+.035,(zb+zf)/2+.02,.05,.05,.03,'steelD','metal',{seg:12});k.O();const L=zf-zb,q=1.05;k.beam([x,y+.02,zb],[x,y+.02+Math.sin(q)*L*.8,zb-Math.cos(q)*L*.12],b,.035,'klappe','metal');k.eigen(0)}
   else{k.box(x,y,(zb+zf)/2,b,.035,zf-zb,'klappe','metal');for(let j=1;j<4;j++)k.box(x,y+.035,zb+(zf-zb)*j/4,b-.08,.003,PX,'steelD','flat',{b:0})}}};
 const ohne={last:0};S('wechselrichter',3,3,3,wr,{clip:CLIP,schattenfrei:1,base:ohne,layers:[1,2,3,4].map(i=>[`wechselrichter_last_${i}`,{last:i},'kran']).concat(DIRS.map(D=>[`wechselrichter_schiene_${D}`,{...ohne,[D]:1}]))});
 const ISO=Object.fromEntries(['NW','N','NO','W','O','SW','S','SO'].map((D,i)=>[D,P(isolatoren3[i][0],.08+.72*.85,isolatoren3[i][1])]));
 pkt.wechselrichter={isolatoren:ISO};anschluss3(S,'wechselrichter');
 // ---- Sandspeicher 3x3: dicker gedaemmter Silo. Oben am Rand auf jeder Seite dieselbe Schieberklappe, vorn der Sichtschlitz, auf dem Dach das Turbinenrad
 const SP={R:.92,H:2.3,s0:.42,s1:1.74};
 const speicher=(k,v)=>{const t=teile(k),{R,H,s0,s1}=SP,c=1.5;if(!v.nur){k.box(c,0,c,2.94,.1,2.94,'concrete','conc');
  k.O();for(const[x,z]of isolatoren3){const g=[x-c,z-c],l=Math.hypot(...g);k.beam([c+g[0]/l*R*.9,.12,c+g[1]/l*R*.9],[x,.12,z],.075,.05,'copper','metal')}for(const[x,z]of isolatoren3)t.isolator(x,z,.85,.08)}
  // Mantel aus fuenf gepolsterten Ringen mit Spannbaendern
  k.O();k.cyl(c,.1,c,R+.03,R+.03,.1,'concreteD','conc',{seg:56});const n=5,h=(H-.2)/n;k.O();for(let i=0;i<n;i++){const y=.2+i*h;k.cyl(c,y,c,R-.05,R,h*.25,'mantel','flat',{seg:56});k.cyl(c,y+h*.25,c,R,R,h*.5,'mantel','flat',{seg:56,same:1});k.cyl(c,y+h*.75,c,R,R-.05,h*.25,'mantel','flat',{seg:56,same:1});
   if(i)k.cyl(c,y-.025,c,R-.02,R-.02,.05,'steelD','metal',{seg:56})}
  for(let j=0;j<8;j++){const a=(j+.5)*Math.PI/8;for(let i=0;i<n;i++){const y=.2+i*h;k.beam([c+Math.cos(a)*(R-.01),y+.07,c+Math.sin(a)*(R-.01)],[c+Math.cos(a)*(R-.01),y+h-.07,c+Math.sin(a)*(R-.01)],.03,.03,'mantelD','flat',{same:1})}}
  // Dach: heller Rand, flacher Kegel, Kragen mit Turbinenrad
  k.O();k.cyl(c,H,c,R+.03,R+.03,.09,'steel','metal',{seg:56});k.cyl(c,H+.09,c,R-.03,.6,.15,'blech','metal',{seg:56});
  const y=H+.24,r=.56;k.O();k.cyl(c,y,c,r+.04,r+.04,.1,'steel','metal',{seg:48});k.cyl(c,y+.1,c,r-.03,r-.03,.004,'dark','flat',{seg:44});
  const w=(v.dampf||0)*Math.PI/16;for(let i=0;i<8;i++){const a=w+i*Math.PI/4,q=(rr,b,e)=>[c+Math.cos(b)*rr,y+.115+e,c+Math.sin(b)*rr];k.quad(q(.13,a,.03),q(r-.05,a+.12,.0),q(r-.05,a+.44,.02),q(.13,a+.5,.05),i%2?'radD':'rad','metal')}
  k.O();k.cyl(c,y+.1,c,.17,.17,.12,'spuleD','metal',{seg:24});k.cyl(c,y+.22,c,.17,.13,.05,'spule','metal',{seg:24});k.cyl(c,y+.27,c,.06,.06,.03,'steel','metal',{seg:14});
  // Schieberklappen auf allen vier Seiten
  DIRS.forEach((D,d)=>{const p=(l,q)=>[c+DX[d]*l+DZ[d]*q,c+DZ[d]*l+DX[d]*q],B=(l,q,y,L,h,W,pal,ty)=>{const a=p(l,q);k.box(a[0],y,a[1],d%2?W:L,h,d%2?L:W,pal,ty)};const yk=H-.34;
   k.O();B(R+.04,0,yk,.24,.42,.46,'steelD','metal');for(const s of[-1,1])B(R+.165,s*.2,yk-.03,.06,.6,.07,'steel','metal');B(R+.165,0,yk+.5,.07,.07,.5,'steel','metal');B(R+.165,0,yk-.05,.09,.06,.5,'steel','metal');k.O();B(R+.175,0,yk+.02,.03,.36,.33,'turm','metal');B(R+.2,0,yk+.22,.03,.055,.18,'dark','metal')});
  // Sichtschlitz
  const zf=c+R,b=.31;k.O();for(const s of[-1,1]){k.box(c+s*(b/2+.065),s0-.08,zf-.02,.1,s1-s0+.16,.2,'steel','metal');k.box(c+s*(b/2+.012),s0,zf-.0,.03,s1-s0,.12,'dammung','flat',{b:0})}k.box(c,s1+.02,zf-.02,b+.26,.08,.22,'steel','metal');k.box(c,s0-.1,zf-.02,b+.26,.09,.22,'steel','metal');k.box(c,s0,zf+.02,b,s1-s0,.02,'dark','flat',{b:0});
  for(let i=1;i<6;i++)k.box(c+b/2+.075,s0+(s1-s0)*i/6-.02,zf+.085,.05,.04,.01,'steelD','flat',{b:0});
  if(v.stand){k.eigen(1);k.seed(31);const zl=10,ph=1/PY,m=Math.round((s1-s0)/ph),voll=Math.round(m*v.stand/6);for(let j=0;j<voll;j++)for(let i=0;i<zl;i++){const e=j/(m-1),q=Math.abs(i-4.5)/4.5;let g=.6+e*4.6-q*q*1.1+k.rr(-.55,.55);if(j>=voll-1)g+=.9;const s=Math.max(0,Math.min(5,Math.round(g)));k.quad([c-b/2+i*b/zl,s0+j*ph,zf+.035],[c-b/2+(i+1)*b/zl,s0+j*ph,zf+.035],[c-b/2+(i+1)*b/zl,s0+(j+1)*ph,zf+.035],[c-b/2+i*b/zl,s0+(j+1)*ph,zf+.035],'glut'+s,'fire',{same:1})}k.eigen(0)}
  // Leitung vom Isolator zum Kabel, vom Silo verdeckt, wo er davor steht
  if(v.an){const[d,f]=v.an,e=isolatoren3[amRand[d][f]],q=f+.5,a=[e[0],.7,e[1]],z=d%2==0?[1.5+DX[d]*1.52,.17,q]:[q,.17,1.5+DZ[d]*1.52],u=(s,y)=>[a[0]+(z[0]-a[0])*s,y,a[2]+(z[2]-a[2])*s];k.eigen(1);k.tube([a,u(.3,.5),u(.62,.27),u(.86,.18),z],.03,'cable','flat');k.eigen(0)}};
 const leer={stand:0,dampf:0};S('sandspeicher',3,3,4,speicher,{ext:5.6,links:70,leer:'anschluss_N',base:leer,layers:[1,2,3,4,5,6].map(i=>[`sandspeicher_stand_${i}`,{...leer,stand:i},'eigen']).concat([0,1,2,3].map(i=>[`sandspeicher_dampf_${i}`,{...leer,dampf:i},'satz']),DIRS.flatMap((D,d)=>[0,1,2].map(f=>[`sandspeicher_anschluss_${D}_${f}`,{...leer,an:[d,f]},'eigen'])))});
 pkt.sandspeicher={isolatoren:ISO,klappen:Object.fromEntries(DIRS.map((D,d)=>[D,P(1.5+DX[d]*(SP.R+.2),SP.H-.14,1.5+DZ[d]*(SP.R+.2))]))};
 // ---- Getragene Bauteile
 S('last_glasofen',1,1,.6,k=>{k.box(.5,0,.44,.44,.13,.26,'schamotte','flat');k.O();k.cyl(.5,.13,.38,.09,.09,.42,'schamotte','flat',{rz:HP,seg:16});for(const s of[-1,1])k.cyl(.5+s*.15,.13,.38,.1,.1,.04,'steelD','metal',{rz:HP,seg:16});k.box(.5,.131,.5,.34,.003,.09,'glut3','fire',{b:0});k.O();k.box(.5,0,.66,.42,.07,.14,'steel','metal');['glut4','glut2','glas','glas'].forEach((f,i)=>k.box(.35+i*.1,.071,.66,.1,.004,.09,f,i<2?'fire':'flat',{b:0,same:i>0}))},{noShadow:1});
 S('last_modulwerk',1,1,.6,k=>{k.box(.5,0,.42,.48,.17,.24,'wall2','flat');k.box(.5,.17,.42,.5,.03,.27,'zellR','flat');k.box(.5,.2,.42,.44,.004,.21,'zell','paneel',{b:0});for(const s of[-1,0,1])k.box(.5+s*.125,.205,.42,PX,.003,.21,'zellN','paneel',{b:0,same:s>-1});k.O();k.box(.5,.0,.66,.36,.08,.17,'zellR','flat');k.box(.5,.08,.66,.31,.004,.12,'zell','paneel',{b:0});k.box(.5,.085,.66,PX,.003,.12,'zellN','paneel',{b:0})},{noShadow:1});
 S('last_modul',1,1,.6,k=>{for(const z of[.3,.56]){k.O();const zb=z,zf=z+.2;bahn(k,.5-8*PX,1,zb,.24,zf,.08,{px:8,bw:16,zw:5});k.box(.5+8*PX-PX/2,.0,zf-.03,PX,.08,.03,'schieneD','flat',{b:0});k.box(.5-8*PX+PX/2,.0,zf-.03,PX,.08,.03,'schieneD','flat',{b:0})}},{noShadow:1});
 S('last_wechselrichter',1,1,.6,k=>{k.box(.5,0,.5,.46,.05,.34,'steelD','metal');k.box(.5,.05,.43,.42,.15,.17,'gehause','flat');k.box(.5,.2,.43,.42,.004,.14,'dark','flat',{b:0});for(const s of[-1,1])k.box(.5+s*.1,.2,.43,.17,.02,.13,'klappe','metal',{b:0});k.O();k.box(.5,.05,.6,.42,.06,.14,'dark','flat',{b:0});for(let i=0;i<5;i++)k.box(.34+i*.08,.05,.59,.035,.11,.16,'gehause','metal',{same:i>0});for(const s of[-1,1]){k.O();k.cyl(.5+s*.24,.04,.62,.035,.03,.17,'insul','flat',{seg:10});k.cyl(.5+s*.24,.21,.62,.028,.028,.04,'copper','metal',{seg:8})}},{noShadow:1});
 S('last_sandspeicher',1,1,.8,k=>{k.cyl(.5,0,.5,.19,.19,.42,'mantel','flat',{seg:24});for(const y of[.13,.27])k.cyl(.5,y,.5,.195,.195,.025,'steelD','metal',{seg:24,same:0});k.O();k.cyl(.5,.42,.5,.2,.2,.035,'steel','metal',{seg:24});k.cyl(.5,.455,.5,.17,.12,.03,'blech','metal',{seg:24});k.cyl(.5,.486,.5,.1,.1,.004,'dark','flat',{seg:18});k.cyl(.5,.49,.5,.045,.045,.025,'spule','metal',{seg:12});k.O();k.box(.5,.05,.685,.13,.3,.03,'steelD','metal');k.box(.5,.07,.702,.075,.26,.01,'dark','flat',{b:0});k.box(.5,.07,.71,.075,.08,.01,'glut2','fire',{b:0});k.box(.5,.15,.71,.075,.07,.01,'glut4','fire',{b:0})},{noShadow:1});
 // ---- Symbole
 S('symbol_glasofen',3,3,3,k=>glasofen(k,0,{sand:2,glut:2}),{T:12,noShadow:1});
 S('symbol_modulwerk',4,4,3,k=>modulwerk(k,1,{bau:5,hof:3,arm:0}),{T:9.5,noShadow:1});
 S('symbol_modul',3,3,.6,k=>{const p=1/12,py=12*.6242,pz=12*.78125,R=9;for(let r=0;r<3;r++){const a=1+r*11,hb=.55,hf=.12;bahn(k,0,3,(a+hb*py)/pz,hb,(a+R+hf*py)/pz,hf,{p,px:R,bw:12,zw:4});const zf=(a+R+hf*py)/pz;k.O();for(const x of[.25,1.5,2.75])k.box(x,0,zf-.06,p,hf,.05,'schieneD','flat',{b:0});for(const x of[0,3-p]){k.O();k.quad([x,hb+.01,(a+hb*py)/pz],[x+p,hb+.01,(a+hb*py)/pz],[x+p,hf+.01,zf],[x,hf+.01,zf],'zellR','paneel')}}},{T:12,noShadow:1});
 S('symbol_wechselrichter',3,3,3,k=>wr(k,{last:2,nur:1}),{T:19,noShadow:1});
 S('symbol_sandspeicher',3,3,4,k=>speicher(k,{stand:4,dampf:0,nur:1}),{T:15,noShadow:1,ext:5.6});
 S('symbol_quarz',1,1,.5,k=>{k.seed(9);sand(k,.47,0,.46,.29,.24,.25);brocken(k,.68,.64,.09,.3);brocken(k,.3,.7,.055,-.4)},{noShadow:1});
 S('symbol_glas',1,1,.5,k=>{scheibe(k,.5,0,.5,.56,.4,.04,.1);scheibe(k,.49,.06,.49,.54,.38,.04,-.05)},{noShadow:1});
}
