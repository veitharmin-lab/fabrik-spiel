// Welle 1: Erz, Stahl, Minen fuer Erz, Schmelzofen (3x3), Montagehalle (4x4), Windrad (2x2)
import {teile,DIRS,DX,DZ,P} from './teile.js';
const HP=Math.PI/2;
// ---- Windrad, auch fuer Montagehalle, Hof, Symbole
// Rotorblatt: a = Nabe, u = Richtung, n = flache Seite, L = Laenge, q = Breite
export const blatt=(k,a,u,n,L,q=1,o={})=>{const p=t=>[a[0]+u[0]*L*t,a[1]+u[1]*L*t,a[2]+u[2]*L*t];const S=[[0,.09],[.08,.1],[.22,.22],[.5,.18],[.8,.13],[1,.075]];
 for(let i=0;i<S.length-1;i++)k.platte(p(S[i][0]),p(S[i+1][0]),S[i][1]*q,S[i+1][1]*q,.045*q,n,o.pal||'blatt',o.type||(o.pal?'blatt':'fluegel'),{same:i>0||o.same})};
export const norm=v=>{const l=Math.hypot(...v);return v.map(x=>x/l)},kreuz=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
// Rotor in der Ebene senkrecht zu n um den Punkt c, w = Drehung
export const rotor=(k,c,n,L,w,q=1)=>{n=norm(n);const u1=norm(kreuz([0,1,0],n)),u2=kreuz(n,u1);k.O();for(let i=0;i<3;i++){const a=w+i*2*Math.PI/3,u=[0,1,2].map(j=>u2[j]*Math.cos(a)-u1[j]*Math.sin(a));blatt(k,c,u,n,L,q)}
 k.beam([0,1,2].map(j=>c[j]-n[j]*.09*q),[0,1,2].map(j=>c[j]+n[j]*.07*q),.1*q,.1*q,'turm','flat',{round:1});k.ball(...[0,1,2].map(j=>c[j]+n[j]*.08*q),.085*q,'turm','flat')};
export const WR={H:4.5,L:1.5,gier:-.42,kipp:.2,vor:.36}; // Hoehe der Nabe, Blattlaenge, Drehung zum Betrachter, Neigung
export const richtung=(gier,kipp)=>[Math.sin(gier)*Math.cos(kipp),Math.sin(kipp),Math.cos(gier)*Math.cos(kipp)];
export const nabe=(x,z,o=WR)=>[x+Math.sin(o.gier)*o.vor,o.H,z+Math.cos(o.gier)*o.vor];
export const dummy=()=>new Proxy({rr:(a,b)=>(a+b)/2},{get:(o,q)=>q in o?o[q]:()=>{}});
 // ---- Montagehalle 4x4: hinten Rolltore ueber alle vier Felder, in der Mitte offen mit dem Windrad auf dem Gestell, vorn der Hof
 // Alles liegt quer zur Richtung. A = Achse des Werkstuecks (0..4), T = Tiefe von hinten (0) nach vorn (4)
export const halle=(k,d,v)=>{const t=teile(k);k.box(2,0,2,3.96,.08,3.96,'concreteD','conc');const quer=d%2==0,m=d==0||d==1?1:-1;
  const G=(a,y,q)=>quer?[m>0?q:4-q,y,a]:[a,y,m>0?q:4-q]; // Punkt aus Achse, Hoehe, Tiefe
  const kasten=(a,y,q,la,h,lq,pal,ty,o)=>{const p=G(a,y,q);k.box(p[0],y,p[2],quer?lq:la,h,quer?la:lq,pal,ty,o)};
  const rohr=(a0,a1,y,q,r0,r1,pal,o={})=>{const p=G((a0+a1)/2,y,q);const A=G(a0,y,q),B=G(a1,y,q);k.O();const n=6;k.beam(A,B,(r0+r1)/2,1,pal,'flat',{round:1,...o})};
  // Turm liegend, vorn dicker als hinten: aus Stuecken mit Flanschen
  const turm=(a0,a1,y,q,r0,r1,n,luecke=0,bis=n)=>{for(let i=0;i<bis;i++){const f=j=>a0+(a1-a0)*j/n,r=j=>r0+(r1-r0)*j/n;const l=luecke*(a1>a0?1:-1);k.beam(G(f(i)+l/2,y,q),G(f(i+1)-l/2,y,q),(r(i)+r(i+1))/2,1,'rohr','blatt',{round:1});for(const e of luecke?[f(i)+l/2,f(i+1)-l/2]:[f(i+1)])k.beam(G(e-.025,y,q),G(e+.025,y,q),r(i+.5)+.022,1,'steel','metal',{round:1})}};
  // Tiefen: hinten Tor und Vorhalle, Mitte Montage, vorn Hof
  const Z=quer?{v0:.45,v1:1.15,b0:1.2,b1:2.8,wm:2.02,h:[3.07,3.41,3.75],vh:.66}:d==1?{v0:.82,v1:1.36,b0:1.42,b1:2.84,wm:2.2,h:[3.12,3.43,3.74],vh:.44}:{v0:.8,v1:1.36,b0:1.42,b1:2.86,wm:2.16,h:[3.12,3.43,3.74],vh:.42};
  const vm=(Z.v0+Z.v1)/2,vt=Z.v1-Z.v0,bm=(Z.b0+Z.b1)/2,bt=Z.b1-Z.b0;
  for(let i=0;i<4;i++){const p=G(i+.5,0,.5);t.jaws(d,p[0],p[2])}
  kasten(2,.081,(Z.v0+.2)/2+.05,3.8,.004,Z.v0-.05,'dark','flat',{b:0});
  // Boden der Halle dunkel, Hof hell
  k.O();kasten(2,.08,bm,3.84,.015,bt,'hofD','flat',{b:0});kasten(2,.08,(Z.b1+3.94)/2,3.84,.02,3.94-Z.b1-.04,'concrete','conc',{b:0});
  for(const a of[.95,2.75])kasten(a,.1,Z.h[1],.12,.045,1.0,'bohle1','wood');
  for(const q of[Z.b0+.1,Z.b1-.09])kasten(2,.095,q,3.8,.02,.045,'steel','metal',{b:0});
  // Vorhalle mit Sheddach, Oberlichter zum Betrachter
  k.O();kasten(2,.06,vm,3.86,Z.vh,vt,'brick','brick');const y0=.06+Z.vh;
  const glas=(x0,x1,z,ya,yb)=>{k.box((x0+x1)/2,ya,z,x1-x0,yb-ya,.03,'glasD','flat',{b:0});const n=Math.max(1,Math.round((x1-x0)/.42));for(let i=0;i<=n;i++)k.box(x0+(x1-x0)*i/n,ya,z+.02,.045,yb-ya,.03,'steel','metal',{b:0});k.box((x0+x1)/2,yb-.02,z+.01,x1-x0+.06,.06,.08,'chimBand','flat',{b:0})};
  if(quer){const xc=G(0,0,vm)[0],n=5,L=3.86/n;for(let i=0;i<n;i++){const z0=.07+i*L,z1=z0+L;k.part();k.quad([xc-vt/2-.04,y0,z0],[xc+vt/2+.04,y0,z0],[xc+vt/2+.04,y0+.24,z1],[xc-vt/2-.04,y0+.24,z1],'roof2','flat');glas(xc-vt/2,xc+vt/2,z1-.01,y0-.02,y0+.24)}
   const xe=G(0,0,Z.v0)[0];k.O();k.box(xe,y0-.12,2,.13,.17,3.9,'chimBand','flat');for(let i=0;i<4;i++)k.beam([xe-m*.09,y0-.02,i+.12],[xe-m*.09,y0-.02,i+.88],.075,1,'steel','metal',{round:1})}
  else if(d==1){k.part();k.quad([.05,y0,Z.v0-.05],[3.95,y0,Z.v0-.05],[3.95,y0+.24,Z.v1],[.05,y0+.24,Z.v1],'roof2','flat');glas(.08,3.92,Z.v1,y0-.02,y0+.24);k.O();k.box(2,y0-.1,Z.v0-.03,3.9,.14,.12,'chimBand','flat');for(let i=0;i<4;i++)k.beam([i+.12,y0+.02,Z.v0-.1],[i+.88,y0+.02,Z.v0-.1],.07,1,'steel','metal',{round:1});
   k.O();for(let i=0;i<4;i++)k.box(.5+i,.09,Z.v1+.01,.62,Z.vh-.1,.03,'dark','flat',{b:0})}
  else{const zb=4-Z.v0,zf=4-Z.v1;k.part();k.quad([.05,y0+.2,zf-.03],[3.95,y0+.2,zf-.03],[3.95,y0+.02,zb+.05],[.05,y0+.02,zb+.05],'roof2','flat');for(let i=0;i<4;i++)k.quad([.2+i,y0+.185,zf+.07],[.8+i,y0+.185,zf+.07],[.8+i,y0+.09,zf+.36],[.2+i,y0+.09,zf+.36],'glasD','flat');k.box(2,y0+.19,zf-.02,3.92,.05,.07,'chimBand','flat',{b:0});
   k.O();for(let i=0;i<4;i++){k.box(.5+i,.08,zb+.01,.74,Z.vh-.04,.03,'chimBand','flat',{b:0});k.box(.5+i,.08,zb+.03,.6,Z.vh-.12,.03,'dark','flat',{b:0});k.box(.5+i,Z.vh-.07,zb+.05,.62,.09,.05,'steel','metal',{b:0})}k.box(2,y0-.03,zb+.02,3.9,.05,.07,'chimBand','flat',{b:0})}
  // Stirnwaende der Montage: hinten im Bild hoch, vorn im Bild niedrig
  k.O();if(quer){const xc=G(0,0,bm)[0];k.box(xc,.06,.12,bt,.86,.1,'brick','brick');k.box(xc,.92,.12,bt+.04,.06,.16,'concrete','conc');for(const s of[-1,1])k.box(xc+s*.36,.42,.18,.42,.3,.02,'windowDark','winD',{b:0});k.box(xc,.06,3.88,bt,.14,.1,'brick','brick');k.box(xc,.2,3.88,bt+.04,.04,.14,'concrete','conc')}
  else{const zc=G(0,0,bm)[2];for(const x of[.12,3.88]){k.box(x,.06,zc,.1,.46,bt,'brick','brick');k.box(x,.52,zc,.16,.06,bt+.04,'concrete','conc')}}
  // Gestell und Windrad in Arbeit
  const y=.4,q=Z.wm,rv=quer||d==3?1:1,a0=.42,a1=2.72; // Fuss bei a0, Gondel bei a1
  if(v.bau){k.eigen(1);k.O();for(const a of[.62,1.42,2.2]){kasten(a,.09,q,.1,.09,.62,'bohle1','wood');for(const s of[-1,1])kasten(a,.09,q+s*.24,.1,.24,.1,'bohle1','wood')}
   if(v.bau==2){k.O();turm(a0,a1,y,q,.175,.115,3,.16,2)}
   if(v.bau>2){k.O();turm(a0,a1,y,q,.175,.115,3)}
   if(v.bau>3){k.O();kasten(a1+.12,y-.13,q,.4,.27,.3,'steel','metal');kasten(a1+.12,y+.14,q,.34,.05,.24,'rohr','flat');k.cyl(G(a1+.14,0,q)[0],y+.18,G(a1+.14,0,q)[2],.1,.1,.1,'steelD','metal',{seg:16})}
   if(v.bau>4){const c=G(a1+.14,y+.32,q);k.O();for(let i=0;i<3;i++){const w=i*2*Math.PI/3,u=G(Math.cos(w),0,Math.sin(w)),o=G(0,0,0);blatt(k,c,[u[0]-o[0],0,u[2]-o[2]],[0,1,0],.82,1.05,{pal:'blattL'})}k.cyl(c[0],c[1]-.04,c[2],.1,.09,.1,'turm','flat',{seg:16})}k.eigen(0)}
  // Hof: je Windrad ein Buendel aus Turmrohr und drei Blaettern, zwei Spannbaender
  k.eigen(1);for(let i=0;i<v.hof;i++){const Q=Z.h[i];
   // grosses Windrad: dickeres, laengeres Rohr, Gondel mit Kupferwicklung, lange breite Blaetter
   if(v.gross){k.O();turm(.22,2.96,.29,Q,.16,.12,4);kasten(3.44,.1,Q,.76,.09,.2,'steelD','metal');for(let j=0;j<4;j++)k.beam(G(3.12+j*.09,.36,Q),G(3.21+j*.09,.36,Q),j%2?.15:.165,1,j%2?'spuleD':'spule','metal',{round:1});k.beam(G(3.48,.36,Q),G(3.74,.36,Q),.155,1,'turm','blatt',{round:1});for(const a of[3.1,3.48])k.beam(G(a-.02,.36,Q),G(a+.02,.36,Q),.18,1,'steel','metal',{round:1});
    for(let j=0;j<3;j++){const A=G(.3+j*.2,.47+j*.035,Q+[-.05,0,.05][j]),B=G(.31+j*.2,.47+j*.035,Q+[-.05,0,.05][j]),u=norm([B[0]-A[0],0,B[2]-A[2]]);blatt(k,A,u,[0,1,0],2.2,1.05,{pal:'blattL'})}
    for(const a of[.8,1.7,2.6])kasten(a,.15,Q,.07,.44,.3,'steelD','metal');continue}
   k.O();turm(.42,3.0,.26,Q,.125,.09,3);kasten(3.2,.15,Q,.26,.2,.2,'steel','metal');
   for(let j=0;j<3;j++){const s=[-.05,0,.05][j],A=G(.62+j*.3,.4+j*.035,Q+s),B=G(.63+j*.3,.4+j*.035,Q+s),u=norm([B[0]-A[0],0,B[2]-A[2]]);blatt(k,A,u,[0,1,0],1.55,.85,{pal:'blattL'})}
   for(const a of[.95,2.45])kasten(a,.15,Q,.07,.36,.27,'steelD','metal')}
  k.eigen(0);
  // Portalkran
  if(v.kran){k.eigen(1);k.O();const a=.75+(v.kran-1)*.42,q0=Z.b0+.1,q1=Z.b1-.09,H=1.0;for(const q of[q0,q1]){kasten(a,.115,q,.36,.09,.1,'steelD','metal');kasten(a,.18,q,.1,H-.18,.09,'mineBody','metal')}
   kasten(a,H,(q0+q1)/2,.14,.13,q1-q0+.2,'mineBody','metal');const qm=Z.wm;kasten(a,H+.1,qm,.24,.12,.26,'steelD','metal');kasten(a,.76,qm,.035,H-.76,.035,'steelD','metal',{b:0});kasten(a,.68,qm,.12,.1,.12,'mineBody','metal',{b:0});k.eigen(0)}};
 // Je Eckfeld ein Isolator in der Ecke, er bedient beide Seiten dieses Felds
export const ecken=W=>[[.3,.32],[W-.3,.32],[.3,W-.3],[W-.3,W-.3]];
export const sockel=(k,W)=>{const t=teile(k),c=W/2;k.box(c,0,c,W-.06,.1,W-.06,'concrete','conc');
  k.O();for(const[x,z]of ecken(W)){const g=[x-c,z-c],l=Math.hypot(...g);k.beam([c+g[0]/l*.36,.12,c+g[1]/l*.36],[x,.12,z],.075,.05,'copper','metal')}for(const[x,z]of ecken(W))t.isolator(x,z,.85,.08)};
export const mast=(k,c,H,r0,r1,n)=>{k.O();k.cyl(c,.08,c,r0+.22,r0+.2,.12,'concreteD','conc',{seg:8});k.cyl(c,.2,c,r0+.07,r0+.07,.06,'steel','metal',{seg:24});for(let i=0;i<n;i++){const a=i/n,b=(i+1)/n,R=q=>r0+(r1-r0)*q;k.cyl(c,.2+(H-.34)*a,c,R(a),R(b),(H-.34)/n,'turm','blatt',{seg:26,same:0});if(i)k.cyl(c,.2+(H-.34)*a-.02,c,R(a)+.018,R(a)+.018,.045,'steel','metal',{seg:26})}
  k.box(c,.26,c+r0+.0,.15,.3,.05,'steelD','metal',{b:0});k.box(c,.28,c+r0+.02,.1,.24,.04,'dark','flat',{b:0})};
// ---- Mine mit anderem Material: genau die Mine aus kit.js, nur Brocken im Schacht und eine Kiste voll Erz statt der leeren
export const mine=(k,d,fr,was)=>{const t=teile(k),mx=d==2?-1:1;k.box(1,0,1,1.94,.12,1.94,'concrete','conc');
  k.at(1,0,1,0,()=>{let px,pz;if(d==1){px=.42;pz=-.18}else if(d==3){px=.42;pz=.3}else{px=.36*mx;pz=-.36}
   for(const s of[-1,1]){k.box(px+s*.48,.1,pz,.1,.2,1.0,'steelD','metal');k.box(px,.1,pz+s*.46,1.06,.2,.1,'steelD','metal')}
   k.quad([px-.45,.125,pz-.45],[px+.45,.125,pz-.45],[px+.45,.125,pz+.45],[px-.45,.125,pz+.45],'dark','flat');k.seed(5);t.haufen(was,px,.13,pz+.05,.38,.36,.2,34,.1);
   const h=1.65;for(const sx of[-1,1])for(const sz of[-1,1])k.beam([px+sx*.46,.28,pz+sz*.44],[px+sx*.16,h,pz+sz*.14],.095,.095,'mineBody','metal');
   for(const t of[.4,.74]){const w=.46-.3*t,D=.44-.3*t,y=.28+(h-.28)*t;for(const s of[-1,1]){k.beam([px-w,y,pz+s*D],[px+w,y,pz+s*D],.065,.065,'mineBody','metal');k.beam([px+s*w,y,pz-D],[px+s*w,y,pz+D],.065,.065,'mineBody','metal')}}
   k.box(px,h,pz,.5,.08,.46,'mineBody','metal');
   k.torus(px,h+.36,pz,.31,.05,'steel');for(let i=0;i<3;i++){const a=i*Math.PI/3+fr*Math.PI/18;k.beam([px-Math.cos(a)*.3,h+.36-Math.sin(a)*.3,pz],[px+Math.cos(a)*.3,h+.36+Math.sin(a)*.3,pz],.05,.05,i==0?'chimBand':'steelD','metal')}
   const chute=(a,b,w=.4)=>{k.beam(a,b,w,.05,'steelD','metal');const dx=b[0]-a[0],dz=b[2]-a[2],l=Math.hypot(dx,dz),nx=-dz/l*w*.56,nz=dx/l*w*.56;for(const s of[-1,1])k.beam([a[0]+nx*s,a[1]+.06,a[2]+nz*s],[b[0]+nx*s,b[1]+.06,b[2]+nz*s],.075,.17,'chimBand','metal')};
   const kiste=(x,z)=>{k.box(x,.12,z,.36,.16,.34,'wood','wood');k.box(x,.281,z,.27,.004,.25,'dark','flat',{b:0});k.seed(3);k.O();t.haufen(was,x,.29,z,.12,.11,.09,12,.085)};
   if(d==1){chute([-.0,.5,-.1],[-.5,.44,-.1],.4);chute([-.5,.42,.1],[-.5,.24,1.04]);house(-.56,-.62,.72,.5,.5);kiste(.42,.7)}
   else if(d==3){chute([-.0,.5,-.0],[-.5,.44,-.0],.4);chute([-.5,.42,-.12],[-.5,.24,-1.04]);house(-.54,.6,.74,.55,.56)}
   else{const m=mx;chute([.36*m,.46,.12],[.36*m,.42,.5],.4);chute([.2*m,.42,.5],[1.04*m,.24,.5]);house(-.6*m,-.32,.62,.62,1.0);kiste(-.45*m,.66)}
   function house(x,z,w,h,D){k.box(x,.12,z,w,h,D,'mineRoof','corr');k.box(x,.12+h,z,w+.1,.07,D+.12,'mineBody','flat');k.box(x,.3,z+D/2+.01,w*.42,.2,.02,'windowDark','winD');k.box(x+.05,.18+h,z-.05,.16,.13,.16,'steelD','metal')}})};
export function welle1(S,pkt){
 const each=f=>{for(let d=0;d<4;d++)f(d,DIRS[d])};
 // ---- Erzfelder: Eisen = niedrige, dicht gepackte Haufen aus runden rostigen Knollen, darunter graues Gestein. Kupfer = einzelne kantige Bloecke mit heller Patina an einer Ecke
 for(let i=0;i<8;i++)S(`eisenfeld_${i}`,1,1,.4,k=>{k.seed(211+i*37);const n=4+i%2;for(let j=0;j<n;j++){const x=k.rr(.14,.86),z=.14+.74*(j+.5)/n+k.rr(-.05,.05),s=j==i%4?k.rr(.15,.18):k.rr(.085,.125);k.O();const a=k.rr(0,6.28);
   for(let q=0;q<2;q++)k.lump(x+Math.cos(a+q*.9)*s*1.05,.0,z+Math.sin(a+q*.9)*s*.8,s*k.rr(.55,.75),{pal:'gestein',type:'erz'});
   k.lump(x,s*.25,z,s,{pal:'eisen',type:'erz'});if(s>.1)k.lump(x-Math.cos(a)*s*1.0,s*.15,z-Math.sin(a)*s*.7,s*.62,{pal:'eisen',type:'erz'})}},{});
 const kupfer=(k,x,z,s,w)=>{k.O();k.at(x,0,z,w,()=>{k.box(0,0,0,s*1.9,s*1.15,s*1.5,'kupfererz','erz');k.box(-s*.5,s*.7,-s*.05,s*.95,s*.66,s*1.15,'kupfererz','erz');k.box(s*.5,s*.55,s*.12,s*1.0,s*.72,s*1.0,'malachit','erz')})};
 for(let i=0;i<8;i++)S(`kupferfeld_${i}`,1,1,.4,k=>{k.seed(307+i*41);const n=3+i%2,g=i%2;for(let j=0;j<n;j++){const c=(j+g*.5)%2;kupfer(k,.26+.48*c+k.rr(-.1,.1),(n==3?.24+.27*j:.2+.21*j)+k.rr(-.04,.04),j==1?.15:k.rr(.085,.125),k.rr(-.7,.7))}
   for(let q=0;q<2;q++){const x=k.rr(.1,.9),z=k.rr(.12,.9),s=k.rr(.06,.085);k.O();k.at(x,0,z,k.rr(0,2),()=>k.box(0,0,0,s,s*.7,s,'kupfererz','erz'))}},{});
 // ---- Stuecke auf dem Band, Platz wie kohle_*
 for(let i=0;i<4;i++){const s=.12+.012*i;
  S(`eisenerz_${i}`,1,1,.4,k=>{k.seed(23+i*77);k.lump(.5,.05,.5,s,{pal:'eisen',type:'erz'});k.ball(.5+[.08,-.08,.07,-.09][i],.07,.53,.062,'gestein','erz',{seg:7,same:0})},{});
  S(`kupfererz_${i}`,1,1,.4,k=>kupfer(k,.5,.5,s*.88,[.35,-.5,.7,-.2][i]),{});
  S(`stahl_${i}`,1,1,.4,k=>{k.at(.5,0,.5,[.1,-.14,.24,-.04][i],()=>{k.box(0,0,0,.36,.115,.15,'stahl','metal');for(const q of[-1,1])k.box(q*.181,.012,0,.012,.09,.12,'steelD','metal')})},{})}
 for(const was of['eisen','kupfer'])each((d,D)=>S(`mine_${was}_${D}`,2,2,2.4,(k,v,f)=>mine(k,d,f,was),{geoFrames:6,noShadow:1}));

 // ---- Schmelzofen 3x3: hinten zwei Troege (breit = Erz, schmal = Kohle), Ofen aus Ziegeln in Stahlbandagen, vorn die Giessrinne
 const ofen=(k,d,v)=>{const t=teile(k);k.box(1.5,0,1.5,2.96,.08,2.96,'concreteD','conc');
  const herd=(x,z,w,D,h,hh,ch,mx)=>{k.O();k.box(x,.06,z,w+.14,.1,D+.14,'concrete','conc');k.box(x,.1,z,w,h,D,'brick','brick');const f=z+D/2;
   for(const s of[-1,1])k.box(x+s*(w/2-.05),.1,f+.02,.1,h,.07,'steelD','metal');k.box(x,.1+h*.76,f+.02,w+.05,.08,.07,'steelD','metal');
   k.box(x,.1+h,z,w+.08,.06,D+.08,'brickD','brick');k.box(x,.16+h,z,w-.22,.06,D-.2,'steelD','metal');const y=.2+h+hh;k.stumpf(x,.2+h,z,w-.3,D-.26,.5,.46,hh,'roofBoiler','metal');for(const a of[-1,1])for(const b of[-1,1])k.beam([x+a*(w-.3)/2,.2+h,z+b*(D-.26)/2],[x+a*.25,y,z+b*.23],.06,.05,'steel','metal');k.box(x,y-.03,z,.56,.08,.52,'steelD','metal');
   k.O();k.cyl(x,y+.04,z,.215,.185,ch,'chim','brick',{seg:26});k.cyl(x,y+.04+ch*.45,z,.215,.21,.06,'steelD','metal',{seg:26});k.cyl(x,y+.04+ch,z,.235,.235,.12,'chimBand','flat',{seg:28});k.cyl(x,y+.165+ch,z,.145,.145,.004,'dark','flat',{seg:20});
   // Ofenmaul mit Rundbogen
   k.O();const X=x+mx,Y=.3;k.box(X,.1,f+.03,.66,Y-.08,.08,'steel','metal');k.cyl(X,Y,f+.03,.33,.33,.08,'steel','metal',{rx:HP,seg:26});k.box(X,.13,f+.075,.48,Y-.1,.02,'dark','flat',{b:0});k.cyl(X,Y,f+.075,.24,.24,.02,'dark','flat',{rx:HP,seg:24});
   if(v.glut){k.eigen(1);const g=v.glut-1;k.box(X,.13,f+.09,.44,.1,.02,'fire2','fire',{b:0});const H=[[.17,.3,.22,.34,.16],[.26,.2,.36,.22,.24],[.14,.33,.26,.27,.3]][g];for(let i=0;i<5;i++){k.box(X+(i-2)*.085,.13,f+.1,.086,H[i],.02,'fire2','fire',{b:0});k.box(X+(i-2)*.085,.13,f+.115,.086,H[i]*.62,.02,'fire3','fire',{b:0});if((i+g)%2==0)k.box(X+(i-2)*.085,.13,f+.13,.086,H[i]*.3,.02,'glutkern','fire',{b:0})}k.eigen(0)}
   return[x,y+.17+ch,z]};
  // Giessrinne vom Abstich zur Rutsche, bei Glut laeuft Stahl darin
  const rinne=(a,b)=>{t.rutsche(a,b,.26,'steel');if(v.glut){k.eigen(1);const w=(j,s)=>a[j]+(b[j]-a[j])*s;for(let i=0;i<4;i++)k.beam([w(0,i/4),w(1,i/4)+.045,w(2,i/4)],[w(0,(i+1)/4),w(1,(i+1)/4)+.045,w(2,(i+1)/4)],.13,.03,(i+v.glut)%3?'fire3':'fire2','fire',{b:0});k.eigen(0)}};
  // Kokille: hier wird der Stahl zum Knueppel, dunkler Kasten am Anfang der Rutsche
  const pfanne=(x,z)=>{k.O();k.cyl(x,.08,z,.13,.17,.24,'steelD','metal',{seg:20});k.cyl(x,.321,z,.12,.12,.004,'dark','flat',{seg:18});for(const s of[-1,1])k.box(x+s*.19,.2,z,.07,.06,.09,'steel','metal')};
  let M;
  if(d%2==0){const m=d==0?1:-1,X=x=>1.5+m*(x-1.5);for(let i=0;i<3;i++)t.jaws(d,X(.5),i+.5);
   t.trog(X(.7),1.02,.74,1.84,.46,'steel','eisen',v.erz);t.trog(X(.7),2.47,.74,.92,.46,'concrete','kohle',v.kohle);
   M=herd(X(2.02),1.16,1.42,1.1,.78,.4,.5,m*-.28);
   t.lift([X(.8),.5,1.0],[X(1.62),1.34,1.0],.36);t.lift([X(.86),.48,2.3],[X(1.34),.62,1.6],.24);
   rinne([X(2.42),.52,1.72],[X(2.42),.46,2.42]);t.rutsche([X(2.2),.42,2.5],[X(3.04),.24,2.5]);pfanne(X(1.62),2.5)}
  else if(d==1){for(let i=0;i<3;i++)t.jaws(d,i+.5,.5);t.trog(1.02,.62,1.84,.7,.42,'steel','eisen',v.erz);t.trog(2.47,.62,.92,.7,.42,'concrete','kohle',v.kohle);
   M=herd(2.0,1.92,1.42,.86,.58,.32,.4,.1);t.lift([1.5,.46,.8],[1.62,.98,1.66],.34);t.lift([2.56,.44,.8],[2.5,.62,1.5],.24);
   rinne([1.32,.52,1.98],[.5,.46,1.98]);t.rutsche([.5,.42,2.1],[.5,.24,3.04]);pfanne(1.5,2.72)}
  else{for(let i=0;i<3;i++)t.jaws(d,i+.5,2.5);M=herd(2.0,1.04,1.42,.9,.66,.36,.46,.02);
   rinne([1.32,.52,.96],[.5,.46,.96]);t.rutsche([.5,.42,.88],[.5,.24,-.04]);
   t.trog(1.02,2.34,1.84,.68,.38,'steel','eisen',v.erz);t.trog(2.47,2.34,.92,.68,.38,'concrete','kohle',v.kohle);
   t.lift([1.46,.42,2.14],[1.46,.86,1.44],.32);t.lift([2.66,.42,2.14],[2.58,.6,1.52],.22);pfanne(.5,1.6)}
  return M};
 pkt.schmelzofen={};each((d,D)=>{const n=`schmelzofen_${D}`,o={erz:0,kohle:0,glut:0};S(n,3,3,3,(k,v)=>ofen(k,d,v),{base:o,layers:[1,2].map(f=>[`${n}_vorrat_${f}`,{...o,erz:f,kohle:f},'kran']).concat([1,2].map(f=>[`${n}_erz_${f}`,{...o,erz:f},'kran']),[1,2].map(f=>[`${n}_kohle_${f}`,{...o,kohle:f},'kran']),[1,2,3].map(g=>[`${n}_glut_${g}`,{...o,glut:g},'kran']))});
  const M=ofen(dummy(),d,o);const R={0:[[2.36,.44,2.5],[3.03,.3,2.5]],1:[[.5,.44,2.16],[.5,.3,3.03]],2:[[.64,.44,2.5],[-.03,.3,2.5]],3:[[.5,.44,.84],[.5,.3,-.03]]}[d];
  pkt.schmelzofen[D]={schornstein:P(...M),rutsche_anfang:P(...R[0]),rutsche_ende:P(...R[1]),dachisolator:P(...[[2.62,.94,1.62],[2.62,.74,2.26],[.38,.94,1.62],[2.62,.82,1.4]][d])}});

 each((d,D)=>{const n=`montagehalle_${D}`,o={bau:0,hof:0,kran:0};S(n,4,4,3,(k,v)=>halle(k,d,v),{base:o,layers:[1,2,3,4,5].map(b=>[`${n}_bau_${b-1}`,{...o,bau:b},'kran']).concat([1,2,3].map(b=>[`${n}_hof_${b}`,{...o,hof:b},'kran']),[1,2,3,4].map(b=>[`${n}_kran_${b-1}`,{...o,kran:b},'kran']))});
  (pkt.montagehalle??={})[D]={dachisolator:P(...[[2,.98,.12],[3.62,.62,1.1],[2,.98,.12],[3,.62,2.86]][d])}});

 // ---- Windrad 2x2
 const windrad=(k,v)=>{sockel(k,2);mast(k,1,WR.H,.19,.105,4);k.O();k.at(1,WR.H,1,WR.gier,()=>{k.beam([0,.02,-.2],[0,.02,.2],.165,.165,'turm','blatt',{round:1});k.cyl(0,.02,-.26,.165,.11,.12,'turm','blatt',{rx:-HP,seg:18});k.box(0,-.2,0,.2,.1,.24,'steel','metal');k.beam([0,.02,.18],[0,.05,.34],.12,.12,'steelD','metal',{round:1})});
  if(v.rotor){k.eigen(1);const c=nabe(1,1);rotor(k,c,richtung(WR.gier,WR.kipp),WR.L,-(v.rotor-1)*Math.PI/18);k.eigen(0)}};
 S('windrad',2,2,6,windrad,{links:70,ext:6.5,base:{rotor:0},layers:[...Array(12)].map((_,i)=>[`windrad_rotor_${i}`,{rotor:i+1},'eigen'])});
 S('windrad_rotor',2,2,6,(k,v)=>{const c=nabe(1,1);rotor(k,c,richtung(WR.gier,WR.kipp),WR.L,-v.i*Math.PI/18)},{links:70,ext:6.5,ohneBild:1,noShadow:1,base:{i:0},layers:[...Array(12)].map((_,i)=>[`windrad_rotor_${i}_schatten`,{i},'schatten'])});
 pkt.windrad={nabe:P(...nabe(1,1)),isolatoren:Object.fromEntries(['NW','NO','SW','SO'].map((D,i)=>[D,P(ecken(2)[i][0],.08+.72*.85,ecken(2)[i][1])]))};
 // Kurze Leitung vom Isolator zum Kabel an einem der beiden Felder dieser Seite
 for(let d=0;d<4;d++)for(let f=0;f<2;f++)S(`windrad_anschluss_${DIRS[d]}_${f}`,2,2,1.2,k=>{const e=ecken(2)[[f*2+1,2+f,f*2,f][d]],q=f?1.5:.5,a=[e[0],.68,e[1]],b=d%2==0?[1+DX[d]*1.02,.17,q]:[q,.17,1+DZ[d]*1.02];const w=(s,y)=>[a[0]+(b[0]-a[0])*s,y,a[2]+(b[2]-a[2])*s];k.tube([a,w(.3,.5),w(.62,.27),w(.86,.18),b],.05,'cable','flat')},{noShadow:1});
 // ---- Getragene Bauteile
 S('last_schmelzofen',1,1,.6,k=>{k.box(.5,0,.5,.36,.15,.28,'brick','brick');k.box(.5,.02,.645,.14,.1,.01,'dark','flat',{b:0});k.stumpf(.5,.15,.5,.25,.18,.14,.12,.09,'roofBoiler','metal');k.cyl(.5,.23,.5,.05,.05,.12,'chim','flat',{seg:10});k.cyl(.5,.34,.5,.06,.06,.03,'chimBand','flat',{seg:10})},{noShadow:1});
 S('last_montagehalle',1,1,.6,k=>{k.box(.5,0,.5,.42,.13,.3,'brick','brick');k.box(.5,0,.655,.26,.1,.01,'dark','flat',{b:0});for(let i=0;i<2;i++){const z=.35+i*.15;k.quad([.29,.14,z],[.71,.14,z],[.71,.22,z+.15],[.29,.22,z+.15],'roof2','flat');k.box(.5,.13,z+.145,.42,.09,.02,'glasD','flat',{b:0});k.box(.5,.2,z+.15,.44,.03,.03,'chimBand','flat',{b:0})}},{noShadow:1});
 S('last_windrad',1,1,.9,k=>{k.box(.5,0,.5,.24,.07,.2,'concrete','conc');k.cyl(.5,.06,.5,.05,.035,.46,'turm','blatt',{seg:12});rotor(k,[.48,.56,.58],richtung(-.2,.45),.27,.35,.62)},{noShadow:1});
 // ---- Symbole der Oberflaeche. T = Bildpixel je Feld, gleiche Modelle nur kleiner
 S('symbol_schmelzofen',3,3,3,k=>ofen(k,0,{erz:2,kohle:2,glut:2}),{T:12,noShadow:1});
 S('symbol_montagehalle',4,4,3,k=>halle(k,1,{bau:5,hof:2,kran:0}),{T:9.5,noShadow:1});
 S('symbol_windrad',2,2,4,k=>{k.box(1,0,1,1.3,.14,1.2,'concrete','conc');k.O();k.cyl(1,.12,1,.2,.13,2.4,'turm','blatt',{seg:20});k.at(1,2.5,1,-.3,()=>k.beam([0,.0,-.24],[0,.04,.24],.19,.1,'turm','blatt',{round:1}));rotor(k,[.92,2.56,1.34],richtung(-.3,.25),1.25,.25,1.35)},{T:15,links:40,noShadow:1,ext:5});
 S('symbol_eisenerz',1,1,.4,k=>{k.seed(23+3*77);k.lump(.5,.05,.5,.158,{pal:'eisen',type:'erz'});k.ball(.41,.07,.53,.066,'gestein','erz',{seg:7})},{noShadow:1});
 S('symbol_kupfererz',1,1,.4,k=>kupfer(k,.5,.5,.14,-.2),{noShadow:1});
 S('symbol_stahl',1,1,.5,k=>{k.at(.5,0,.5,.22,()=>{for(const[x,y]of[[-.09,0],[.09,0],[0,.115]]){k.O();k.box(0,y,x,.36,.115,.15,'stahl','metal')}})},{noShadow:1});
}
