// Fernleitung: Umspannwerk (5x5) und Fernmast (2x2). o sammelt Punkte in Spieleinheiten.
import {teile,DIRS,DX,DZ,P} from './teile.js';
const HP=Math.PI/2;
// ---- Umspannwerk. al = von hinten (0) nach vorn zum Portal (5), ac = quer
export const HOCH=3.05,PHASEN=[0,1,2,3,4,5].map(i=>1.08+i*.568);
const G=(d,al,y,ac)=>[[al,y,ac],[ac,y,al],[5-al,y,ac],[ac,y,5-al]][d];
// Isolatoren rundum an festen Stellen, unter dem Portal fehlen die drei mittleren
const R0=.34,R1=4.66;export const ring=[];for(const i of[0,1,2,3,4]){const q=[R0,1.5,2.5,3.5,R1][i];ring.push([q,R0,3,i],[q,R1,1,i]);if(i%4)ring.push([R0,q,2,i],[R1,q,0,i])}
const platz=(seite,i)=>{const q=[R0,1.5,2.5,3.5,R1][i];return seite%2?[q,seite==1?R1:R0]:[seite==0?R1:R0,q]};
export const spitze=(d,i)=>G(d,4.86,HOCH-.36,PHASEN[i]);
export const werk=(k,d,{klein=0}={})=>{const t=teile(k),g=(al,y,ac)=>G(d,al,y,ac),quer=d%2==0;
 const B=(al,y,ac,la,h,lc,pal,type,o)=>{const p=g(al,y,ac);k.box(p[0],p[1],p[2],quer?la:lc,h,quer?lc:la,pal,type,o)};
 const S=(a,b,w,h,pal,type,o)=>k.beam(g(...a),g(...b),w,h,pal,type,o);
 const Z=(al,y,ac,r0,r1,h,pal,type,o)=>{const p=g(al,y,ac);k.cyl(p[0],p[1],p[2],r0,r1,h,pal,type,o)};
 // Schotterplatz mit Betonrand, unter den Trafos eine Wanne
 k.O();k.box(2.5,0,2.5,4.94,.07,4.94,'concrete','conc');k.box(2.5,.07,2.5,4.62,.015,4.62,'hof','conc',{b:0});
 for(const c of[1.52,3.48]){B(1.95,.08,c,1.5,.03,1.62,'hofD','flat',{b:0})}
 B(3.35,.08,2.5,.5,.03,3.5,'concreteD','conc',{b:0});
 // Sammelschiene: Kupferrohre auf kurzen Stuetzen, von allen Isolatoren zu den Trafos
 k.O();const y=.55;S([.78,y,.6],[.78,y,4.4],.05,.05,'copper','metal',{round:1});for(const c of[.62,4.38])S([.6,y,c],[4.3,y,c],.05,.05,'copper','metal',{round:1});
 for(const[al,ac]of[[.78,1.0],[.78,2.5],[.78,4.0],[2.6,.62],[2.6,4.38],[4.2,.62],[4.2,4.38]]){B(al,.08,ac,.09,.3,.09,'steelD','metal',{b:0});Z(al,.36,ac,.06,.045,.17,'insul','flat',{seg:12})}
 for(const[x,z,s,i]of ring){if(s==d&&i%4)continue;const n=[[4.38,z],[x,4.38],[.62,z],[x,.62]][s];const m=s%2==(quer?0:1); // hinten sitzt die Schiene etwas weiter innen
  k.O();const e=s==(d+2)%4?[x+DX[d]*.42,z+DZ[d]*.42]:n;k.beam([x,.6,z],[e[0],y,e[1]],.04,.04,'copper','metal')}
 // zwei Trafos: Kessel mit Kuehlrippen, oben der Ausdehnungskessel, vorn drei hohe Durchfuehrungen
 for(const c of[1.52,3.48]){k.O();const h=.95;B(1.95,.1,c,.98,h,.92,'trafo','metal');B(1.95,.1+h,c,1.06,.07,1.0,'steelD','metal');
  for(const s of[-1,1])for(let i=0;i<5;i++)B(1.56+i*.195,.2,c+s*.56,.07,h-.24,.24,'trafo','metal',{b:.01});for(const s of[-1,1])for(const yy of[.26,.86])S([1.5,yy,c+s*.67],[2.4,yy,c+s*.67],.05,.05,'steelD','metal');
  k.O();{const a=g(1.62,1.5,c-.42),b=g(1.62,1.5,c+.42);k.beam(a,b,.17,.17,'trafo','metal',{round:1});for(const q of[-.25,.25])B(1.62,1.1,c+q,.07,.3,.07,'steelD','metal',{b:0})}
  // Niederspannung hinten: Schienen vom Rohr herauf
  for(let i=-1;i<2;i++){k.O();S([.78,y,c+i*.24],[1.44,.98,c+i*.24],.045,.045,'copper','metal');Z(1.4,.86,c+i*.24,.055,.04,.18,'insul','flat',{seg:10})}
  for(let i=-1;i<2;i++){k.O();const a=c+i*.29;for(let j=0;j<4;j++){const p=g(2.2+j*.035,1.17+j*.115,a);k.cyl(p[0],p[1],p[2],.085-.008*j,.055,.1,'insul','flat',{seg:14})}Z(2.34,1.62,a,.035,.035,.1,'copper','metal',{seg:10})}}
 // Schalter: je Leiter ein Bock mit stehendem Isolator, dazwischen Leiter vom Trafo und hinauf zum Portal
 PHASEN.forEach((c,i)=>{const a=(i<3?1.52:3.48)+(i%3-1)*.29;k.O();B(3.35,.1,c,.16,.62,.16,'steel','metal',{b:0});B(3.35,.7,c,.3,.06,.2,'steelD','metal',{b:0});for(const s of[-1,1])for(let j=0;j<3;j++)Z(3.35+s*.1,.76+j*.12,c,.068,.05,.1,'insul','flat',{seg:12});S([3.2,1.15,c],[3.5,1.15,c],.05,.05,'copper','metal');
  k.O();k.tube([g(2.34,1.72,a),g(2.7,1.42,(a+c)/2),g(3.22,1.17,c)],.024,'cable','flat');k.tube([g(3.48,1.17,c),g(3.95,1.42,c),g(4.6,2.1,c),g(4.84,HOCH-.38,c)],.024,'cable','flat')});
 // Portal: zwei Gitterstuetzen, darauf der Gittertraeger, an ihm sechs Abspannketten nach vorn
 k.O();for(const c of[.72,4.28]){B(4.42,.06,c,.7,.1,.34,'concrete','conc');const w=q=>.27*(1-q)+.09*q,H=HOCH-.16;for(const s of[-1,1])S([4.42+s*w(0),.14,c],[4.42+s*w(1),.14+H,c],.1,.1,'steel','metal');
  for(let i=0;i<5;i++){const a=i/5,b=(i+1)/5,s=i%2?1:-1;S([4.42+s*w(a),.14+H*a,c],[4.42-s*w(b),.14+H*b,c],.055,.055,'steel','metal')}Z(4.42,HOCH,c,.05,.02,.5,'steel','metal',{seg:8})}
 k.O();for(const q of[-1,1])for(const yy of[0,.24])S([4.42+q*.09,HOCH-.1+yy,.6],[4.42+q*.09,HOCH-.1+yy,4.4],.065,.065,'steel','metal');
 for(let i=0;i<10;i++){const a=.66+i*.37;S([4.51,HOCH-.1+(i%2?.24:0),a],[4.51,HOCH-.1+(i%2?0:.24),a+.37],.05,.05,'steel','metal')}
 PHASEN.forEach(c=>{k.O();for(let j=0;j<4;j++){const p=g(4.56+j*.075,HOCH-.14-j*.06,c);k.ball(p[0],p[1],p[2],.066,'insul','flat',{seg:12})}});
 // Isolatoren rundum
 for(const[x,z,s,i]of ring)if(!(s==d&&i%4))t.isolator(x,z,.86,.07)};
// ---- Fernmast: vier Beine, unten ein breiter und oben ein schmaler Querarm, Ketten haengen daran. Arme zeigen in Richtung w
export const M={u:3.85,o:4.75,top:5.55,la:1.38,li:.76,lo:.86,kette:.42};
export const haken=[[-M.la,M.u],[-M.li,M.u],[-M.lo,M.o],[M.lo,M.o],[M.li,M.u],[M.la,M.u]];
const MF='rohr';
export const mast=(k,w,cx=1,cz=1)=>{k.at(cx,0,cz,-w,()=>{
 const b=y=>y<M.u?.6+(.17-.6)*(y/M.u):.17+(.09-.17)*((y-M.u)/(M.o-M.u));const C=[[-1,-1],[1,-1],[1,1],[-1,1]];
 k.O();for(const[a,c]of C)k.stumpf(a*.62,0,c*.62,.3,.3,.2,.2,.16,'concrete','conc');
 const L=[.1,1.6,2.8,M.u,M.o];
 for(const[a,c]of C)for(const[p,q]of[[.1,M.u],[M.u,M.o]])k.beam([a*b(p),p,c*b(p)],[a*b(q),q,c*b(q)],.085,.085,MF,'metal');
 for(let l=0;l<L.length-1;l++)for(let f=0;f<4;f++){const A=C[f],B=C[(f+1)%4],y0=L[l],y1=L[l+1],ww=.05;
  const nz=Math.sin(w)*(A[0]+B[0])/2+Math.cos(w)*(A[1]+B[1])/2;const vorn=nz>.3; // was hinten liegt, nur mit einer Strebe, sonst wird es ein dunkler Knaeuel
  if(!vorn){if(l%2)continue;k.beam([B[0]*b(y0),y0,B[1]*b(y0)],[A[0]*b(y1),y1,A[1]*b(y1)],ww,ww,'steelD','metal');continue}
  k.beam([A[0]*b(y0),y0,A[1]*b(y0)],[B[0]*b(y1),y1,B[1]*b(y1)],ww,ww,MF,'metal');k.beam([B[0]*b(y0),y0,B[1]*b(y0)],[A[0]*b(y1),y1,A[1]*b(y1)],ww,ww,MF,'metal');if(l)k.beam([A[0]*b(y0),y0,A[1]*b(y0)],[B[0]*b(y0),y0,B[1]*b(y0)],ww,ww,MF,'metal')}
 for(const[a,c]of C)k.beam([a*b(M.o),M.o,c*b(M.o)],[0,M.top,0],.06,.06,MF,'metal');
 k.O();for(const[y,l]of[[M.u,M.la+.1],[M.o,M.lo+.1]])for(const s of[-1,1]){const q=b(y);for(const c of[-1,1]){k.beam([0,y,c*q],[s*l,y,0],.065,.065,MF,'metal');k.beam([s*q*.8,y+.36,c*q*.7],[s*l,y+.03,0],.055,.055,MF,'metal')}for(const t of[.35,.65])k.beam([s*l*t,y,q*(1-t)],[s*l*(t+.12),y+.3*(1-t-.12),0],.045,.045,MF,'metal')}
 for(const[x,y]of haken){k.O();for(let j=0;j<3;j++)k.cyl(x,y-.13-j*.115,0,.075,.055,.09,'insul','flat',{seg:12});k.cyl(x,y-M.kette-.02,0,.035,.035,.08,'copper','metal',{seg:8})}
 k.O();k.box(0,1.15,b(1.15)+.02,.24,.16,.02,'mineBody','flat',{b:0})})};
const dreh=(x,w)=>[1+Math.cos(w)*x,1+Math.sin(w)*x];
export function fern(o={}){const L=[];const S=(name,W,d,h,build,q={})=>L.push({name,w:W,d,h,build,welle:1,...q});
 o.umspannwerk={};for(let d=0;d<4;d++){S('umspannwerk_'+DIRS[d],5,5,3.6,k=>werk(k,d),{ext:6.4});o.umspannwerk[DIRS[d]]=[0,1,2,3,4,5].map(i=>P(...spitze(d,i)))}
 for(let s=0;s<4;s++)for(let i=0;i<5;i++)S(`umspannwerk_anschluss_${DIRS[s]}_${i}`,5,5,1.2,k=>{const e=platz(s,i),q=i+.5,a=[e[0],.68,e[1]],b=s%2==0?[2.5+DX[s]*2.52,.17,q]:[q,.17,2.5+DZ[s]*2.52];const w=(t,y)=>[a[0]+(b[0]-a[0])*t,y,a[2]+(b[2]-a[2])*t];k.tube([a,w(.3,.5),w(.62,.27),w(.86,.18),b],.045,'cable','flat')},{noShadow:1});
 o.fernmast=[];for(let i=0;i<8;i++){const w=i*Math.PI/8;S('fernmast_'+i,2,2,6,k=>mast(k,w),{ext:7,links:80});const q=haken.map(([x,y])=>{const[a,b]=dreh(x,w);return P(a,y-M.kette,b)});q.push(P(1,M.top,1));o.fernmast.push(q)}
 S('last_umspannwerk',1,1,.6,k=>{k.box(.5,0,.5,.46,.05,.34,'steelD','metal');k.box(.5,.05,.5,.32,.2,.22,'trafo','metal');for(const s of[-1,1])for(let i=0;i<3;i++)k.box(.4+i*.1,.07,.5+s*.14,.04,.15,.07,'trafo','metal',{b:0});for(let i=0;i<3;i++){k.O();k.cyl(.4+i*.1,.25,.5,.035,.025,.14,'insul','flat',{seg:10})}},{noShadow:1});
 S('last_fernmast',1,1,.6,k=>{k.at(.5,.04,.5,.12,()=>{for(const[a,c]of[[-1,-1],[1,-1],[1,1],[-1,1]])k.beam([-.34,.1+a*.09,c*.09],[.36,.1+a*.04,c*.04],.035,.035,'steel','metal');for(let i=0;i<4;i++){const s=i%2?1:-1;k.beam([-.34+i*.17,.1-s*.08,.08],[-.17+i*.17,.1+s*.07,.07],.028,.028,'steel','metal')}for(const z of[-.02,.14]){k.O();k.cyl(.1+z,.2,.06,.045,.045,.1,'insul','flat',{seg:10})}})},{noShadow:1});
 // Symbole: dieselben Dinge mit weniger und dickeren Teilen
 S('symbol_umspannwerk',4,3,3,k=>{k.box(2,0,1.5,3.9,.1,2.9,'concrete','conc');k.box(2,.1,1.5,3.6,.02,2.6,'hof','flat',{b:0});
  k.O();for(const x of[.5,3.5])k.box(x,.1,.6,.2,3.0,.2,'rohr','metal');k.box(2,2.95,.6,3.5,.3,.24,'rohr','metal');
  k.O();k.box(2,.1,1.75,1.9,1.05,1.0,'trafo','metal');k.box(2,1.15,1.75,2.0,.1,1.1,'steel','metal');for(let i=0;i<5;i++)k.box(1.24+i*.38,.2,2.32,.16,.8,.22,'trafo','metal');
  for(const i of[-1,0,1]){const x=2+i*.6;k.O();for(let j=0;j<3;j++)k.cyl(x,1.25+j*.24,1.6,.19-.03*j,.13,.2,'insul','flat',{seg:14});k.O();k.beam([x,2.0,1.55],[x,2.95,.75],.1,.1,'copper','metal')}},{T:10,noShadow:1});
 S('symbol_fernmast',3,2,5,k=>{const y1=3.1,y2=4.2,t=5.2,q='white',o={round:1},B=(a,b,r,p=q)=>k.beam(a,b,r,r,p,'flat',o);k.O();for(const s of[-1,1]){k.box(1.5+s*1.0,0,1,.55,.2,.6,'concrete','conc');B([1.5+s*1.0,.1,1],[1.5+s*.2,y1,1],.13);B([1.5+s*.2,y1,1],[1.5,t,1],.12)}
  for(const[a,b,s]of[[.2,1.5,1],[1.5,2.5,-1]]){const w=y=>1.0-.8*y/y1;B([1.5-s*w(a),a,1],[1.5+s*w(b),b,1],.09,'turm')}
  for(const[y,l]of[[y1,1.5],[y2,1.0]])for(const s of[-1,1]){k.O();B([1.5,y,1.05],[1.5+s*l,y,1.05],.11);k.O();k.cyl(1.5+s*(l-.12),y-.56,1.05,.12,.12,.44,'insul','flat',{seg:12});k.O();k.cyl(1.5+s*(l-.12),y-.76,1.05,.12,.12,.2,'copper','metal',{seg:12})}},{T:11,noShadow:1,links:60});
 return L}
