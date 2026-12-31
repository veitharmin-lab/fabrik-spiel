// Gueterbahnhof (5x5) und Gueterzug. al = von hinten (0) nach vorn zum Gleis (5), t = laengs vom Prellbock (0) zum Tunnel (5).
// E, W: Tunnel oben im Bild. S, N: Tunnel rechts. o sammelt Punkte in Spieleinheiten.
import {teile,DIRS,P} from './teile.js';
const G=(d,al,y,t)=>[[al,y,5-t],[t,y,al],[5-al,y,5-t],[t,y,5-al]][d];
export const GL=4,TU=3.9,TROG=[.42,1.38,.16,4.84],KRAN={weg:[.72,3.12]}; // Gleismitte, Tunnelmund, Trog innen, Weg des Krans (t)
const R=.62,W0=.68,HT=W0+R; // Tunnel: halbe Breite, Hoehe der Seitenwand, Scheitel innen
export const BETT={y:.4,al:[-.56,.56],t:[.5,2.46]}; // Ladeflaeche des Wagens, quer ab Gleismitte
const bau=(k,d)=>{const quer=d%2==0,g=(al,y,t)=>G(d,al,y,t);return{g,quer,
 B:(al,y,t,la,h,lt,pal,ty,o)=>{const p=g(al,y,t);k.box(p[0],y,p[2],quer?la:lt,h,quer?lt:la,pal,ty,o)},
 S:(a,b,w,h,pal,ty,o)=>k.beam(g(...a),g(...b),w,h,pal,ty,o),
 // Flaeche, deren Vorderseite von m weg zeigt
 F:(a,b,c,e,m,pal,ty,o)=>{const q=[a,b,c,e].map(p=>g(...p)),M=g(...m),u=q[1].map((v,i)=>v-q[0][i]),w=q[2].map((v,i)=>v-q[0][i]),n=[u[1]*w[2]-u[2]*w[1],u[2]*w[0]-u[0]*w[2],u[0]*w[1]-u[1]*w[0]],c0=q[0].map((v,i)=>v-M[i]);const s=n[0]*c0[0]+n[1]*c0[1]+n[2]*c0[2];s<0?k.quad(q[3],q[2],q[1],q[0],pal,ty,o):k.quad(...q,pal,ty,o)},
 Z:(al,y,t,r0,r1,h,pal,ty,o)=>{const p=g(al,y,t);k.cyl(p[0],y,p[2],r0,r1,h,pal,ty,o)}}};
export const bahnhof=(k,d,v={})=>{const T=teile(k),{g,quer,B,S,F,Z}=bau(k,d);
 k.box(2.5,0,2.5,4.94,.07,4.94,'concreteD','conc');
 // Eingang hinten, fuenf Felder
 for(let i=0;i<5;i++){const p=g(.5,0,i+.5);T.jaws(d,p[0],p[2])}
 // Ladetrog: flach, heller Rand, geteilt durch Rippen, die zeigen, dass hier gestapelt wird
 const[a0,a1,t0,t1]=TROG,am=(a0+a1)/2,tm=(t0+t1)/2;k.O();B(am,.07,tm,a1-a0+.16,.03,t1-t0+.16,'hofD','flat',{b:0});
 for(const s of[a0-.05,a1+.05])B(s,.07,tm,.09,.2,t1-t0+.2,'steel','metal');for(const s of[t0-.05,t1+.05])B(am,.07,s,a1-a0+.1,.2,.09,'steel','metal');
 for(let i=0;i<9;i++)B(am,.1,t0+(i+.5)*(t1-t0)/9,a1-a0-.06,.02,.06,'steelD','metal',{b:0});
 // Laderampe mit heller Kante zum Gleis
 k.O();B(2.36,.07,2.0,1.62,.2,3.9,'concrete','conc');B(2.36,.07,4.44,1.62,.2,.9,'concrete','conc',{same:1});B(3.12,.27,2.45,.1,.02,4.86,'chimBand','flat',{b:0});for(const t of[.9,1.9,2.9])B(2.36,.271,t,1.5,.004,.03,'concreteD','flat',{b:0});
 // Kranschienen
 for(const a of[1.62,4.84])B(a,a<2?.27:.07,1.95,.07,.05,3.75,'steel','metal',{b:0});
 // Schotterbett, Schwellen, Schienen
 k.O();B(GL,.07,2.2,1.5,.05,4.1,'gestein','flat',{b:0});k.seed(31);for(let i=0;i<150;i++){const al=GL+k.rr(-.72,.72),t=k.rr(.2,3.95),p=g(al,0,t);k.box(p[0],.11,p[2],k.rr(.04,.08),k.rr(.02,.045),k.rr(.04,.08),['hof','gestein','steelD','concreteD'][Math.floor(k.rr(0,4))],'flat',{b:0})}
 for(let i=0;i<14;i++){k.O();B(GL,.12,.36+i*.29,1.12,.05,.13,'bohleD','wood',{b:0})}
 k.O();for(const s of[-1,1])B(GL+s*.34,.17,2.2,.065,.07,4.1,'steel','metal',{b:0});
 // Prellbock
 k.O();for(const s of[-1,1]){S([GL+s*.34,.2,.22],[GL+s*.34,.62,.22],.1,.1,'steelD','metal');S([GL+s*.34,.6,.22],[GL+s*.34,.2,.52],.08,.08,'steelD','metal')}B(GL,.42,.27,1.0,.2,.12,'bohle1','wood');for(const s of[-1,1])S([GL+s*.34,.52,.3],[GL+s*.34,.52,.42],.13,.13,'steel','metal',{round:1});
 // Schalthaus am Ende der Rampe, Dach mit Isolator
 k.O();B(2.3,.27,4.42,1.1,.62,.78,'brick','brick');B(2.3,.89,4.42,1.2,.07,.88,'concrete','conc');B(2.3,.96,4.42,1.0,.02,.68,'roof2','flat',{b:0});
 {const p=g(2.3,0,4.42),w=quer?1.1:.78,D=quer?.78:1.1;k.box(p[0]-w*.22,.27,p[2]+D/2+.01,.2,.42,.03,'steelD','metal',{b:0});k.box(p[0]+w*.2,.5,p[2]+D/2+.01,w*.32,.22,.03,'windowDark','winD',{b:0})}
 {const p=g(2.3,0,4.42);T.isolator(p[0],p[2],.95,.97)}
 // Tunnel: dunkler Schacht, dann Portal und Gewoelbe, das nach hinten in den Boden taucht
 k.O();const n=12,ar=(r,w0,f=1)=>{const L=[[-r,.0]];for(let i=0;i<=n;i++){const a=Math.PI-i*Math.PI/n;L.push([Math.cos(a)*r,(w0+Math.sin(a)*r)*f])}L.push([r,0]);return L};
 {const I=ar(R,W0);for(let i=0;i<I.length-1;i++)S([GL+I[i][0],.07+I[i][1],TU+.42],[GL+I[i+1][0],.07+I[i+1][1],TU+.42],.02,.02,'dark','flat',{b:0});for(let i=0;i<9;i++){const x=(i-4)*.137;B(GL+x,.07,TU+.46,.14,W0+Math.sqrt(R*R-x*x)-.02,.04,'dark','flat',{b:0,same:1})}B(GL,.243,TU-.05,1.1,.004,.16,'dark','flat',{b:0});B(GL,.245,TU+.25,1.2,.005,.5,'dark','flat',{b:0})}
 if(v.portal)k.eigen(1);
 // Gewoelbe
 const A=ar(R+.14,W0),stufen=[[TU+.12,1],[TU+.44,1],[TU+.62,.86],[TU+.8,.58],[TU+.94,.3],[TU+1.04,.08]];k.O();for(let j=0;j<stufen.length-1;j++){const[ta,fa]=stufen[j],[tb,fb]=stufen[j+1];k.part();for(let i=0;i<A.length-1;i++){const p=(q,t,f)=>[GL+q[0]*(.86+.14*f),.07+q[1]*f,t];F(p(A[i],ta,fa),p(A[i+1],ta,fa),p(A[i+1],tb,fb),p(A[i],tb,fb),[GL,.2,ta-.1],j%2?'concreteD':'concrete','conc',{same:1})}}
 // Portalrahmen aus hellen Steinen
 k.O();const M=ar(R+.1,W0);for(let i=0;i<M.length-1;i++){const a=M[i],b=M[i+1];S([GL+a[0],.07+a[1],TU+.06],[GL+b[0],.07+b[1],TU+.06],.2,.2,i%2?'chimBand':'rail','conc')}
 // Stirnmauer neben dem Bogen
 for(const s of[-1,1])B(GL+s*.79,.07,TU+.1,.14,1.05,.24,'concrete','conc');
 if(v.portal)k.eigen(0);
 if(v.kran){k.eigen(1);const t=v.t,H=1.62,ai=1.62,aa=4.84;k.O();for(const[a,y]of[[ai,.31],[aa,.11]]){B(a,y,t,.16,.12,.62,'steelD','metal');for(const s of[-1,1])S([a,y+.1,t+s*.22],[a,H,t+s*.1],.09,.09,'mineBody','metal');}
  for(const s of[-1,1])B((.62+aa)/2+.03,H,t+s*.12,aa-.62+.14,.13,.08,'mineBody','metal');for(const a of[.6,2.2,3.5,aa+.05])B(a,H+.01,t,.08,.1,.24,'mineBody','metal',{b:0});
  k.O();B(2.85,H+.1,t,.34,.14,.36,'steelD','metal');B(2.85,H+.24,t,.2,.08,.2,'copper','metal');B(2.85,1.2,t,.035,H-1.2,.035,'steelD','metal',{b:0});B(2.85,1.08,t,.3,.1,.12,'mineBody','metal',{b:0});k.eigen(0)}};
// Zug, Gleismitte bei 1 quer. Wagen t .4 bis 2.56, Lok 2.68 bis 3.8
export const zug=(k,quer)=>{const g=(al,y,t)=>quer?[t,y,1+al]:[1+al,y,5-t];const B=(al,y,t,la,h,lt,pal,ty,o)=>{const p=g(al,y,t);k.box(p[0],y,p[2],quer?lt:la,h,quer?la:lt,pal,ty,o)},S=(a,b,w,h,p,ty,o)=>k.beam(g(...a),g(...b),w,h,p,ty,o);
 const rad=t=>{for(const s of[-1,1]){S([s*.3,.36,t],[s*.4,.36,t],.13,1,'steelD','metal',{round:1})}};
 k.O();for(const t of[.75,1.05,1.9,2.2])rad(t);B(0,.3,1.48,.7,.1,2.1,'steelD','metal');
 const[b0,b1]=BETT.t,m=(b0+b1)/2;k.O();for(let i=0;i<8;i++)B(0,BETT.y-.03,b0+(i+.5)*(b1-b0)/8,1.12,.03,(b1-b0)/8-.012,i%2?'bohle1':'bohle2','wood',{b:0});
 k.O();for(const s of[-1,1]){B(s*.59,BETT.y-.07,m,.07,.12,b1-b0+.14,'steel','metal');B(0,BETT.y-.07,s<0?b0-.05:b1+.05,1.22,.12,.07,'steel','metal')}
 for(const s of[-1,1])for(const t of[b0-.04,m,b1+.04])B(s*.59,BETT.y-.05,t,.08,.26,.08,'steelD','metal',{b:0});
 S([0,.38,2.5],[0,.38,2.78],.07,.07,'steelD','metal');
 // Lok: Fuehrerhaus in der Mitte, zwei Vorbauten, Batteriekasten mit Kupferschiene
 k.O();for(const t of[2.98,3.5])rad(t);B(0,.32,3.24,.92,.12,1.12,'steelD','metal');B(0,.44,2.9,.74,.3,.36,'trafo','metal');B(0,.44,3.62,.74,.3,.32,'trafo','metal');for(const t of[2.9,3.62])B(0,.74,t,.5,.025,.2,'steelD','metal',{b:0});
 k.O();B(0,.44,3.27,.86,.54,.4,'mineBody','metal');B(0,.98,3.27,.94,.06,.48,'steel','metal');B(0,1.04,3.27,.7,.05,.1,'copper','metal',{b:0});B(0,1.04,3.27,.3,.07,.22,'steelD','metal',{b:0});for(const s of[-1,1])for(const t of[2.76,3.76])B(s*.26,.6,t,.12,.1,.03,'glass','flat',{b:0});
 {const p=g(0,0,3.27),w=quer?.4:.86,D=quer?.86:.4;k.box(p[0],.68,p[2]+D/2+.01,w*.72,.2,.02,'windowDark','winD',{b:0})}
 for(const s of[-1,1])for(const t of[2.7,3.8])S([s*.26,.4,t],[s*.26,.4,t+(t<3?-.05:.05)],.09,1,'steel','metal',{round:1})};
export function gueter(o={}){const L=[],S=(name,W,d,h,build,q={})=>L.push({name,w:W,d,h,build,welle:1,...q});
 o.gueterbahnhof={};for(let d=0;d<4;d++){const D=DIRS[d],n='gueterbahnhof_'+D,quer=d%2==0,t=KRAN.weg[quer?1:0];S(n,5,5,3,(k,v)=>bahnhof(k,d,v),{ext:5.6,base:{},layers:[[n+'_portal',{portal:1},'eigen'],[n+'_kran_0',{kran:1,t},'kran']]});
  const eck=(y,al,tt)=>{const a=al.flatMap(x=>tt.map(z=>P(...G(d,x,y,z)))),X=a.map(p=>p[0]),Y=a.map(p=>p[1]);return[[Math.min(...X),Math.min(...Y)],[Math.max(...X),Math.max(...Y)]]};
  const ur=quer?[(d==0?GL-1:5-GL-1)*64,0]:[0,((d==1?GL:5-GL)-1)*50];const w=KRAN.weg[1]-KRAN.weg[0];
  o.gueterbahnhof[D]={dachisolator:P(...G(d,2.3,.97+.72*.95,4.42)),zug:ur,wagen:eck(BETT.y,BETT.al.map(a=>GL+a),BETT.t),trog:eck(.12,TROG.slice(0,2),TROG.slice(2)),
   tunnel:quer?{y:P(...G(d,GL,.07+HT-.06,TU))[1]}:{x:Math.round((TU+.4)*64)},kran:quer?{y:[0,Math.round(w*50)]}:{x:[0,Math.round(w*64)]}}}
 S('gueterzug_laengs',2,5,1.2,k=>zug(k,0));S('gueterzug_quer',5,2,1.2,k=>zug(k,1));
 S('last_gueterbahnhof',1,1,.6,k=>{k.box(.5,0,.5,.5,.05,.34,'gestein','flat');for(let i=0;i<4;i++)k.box(.32+i*.12,.05,.5,.05,.03,.26,'bohleD','flat',{b:0});for(const s of[-1,1])k.box(.5,.08,.5+s*.08,.48,.03,.035,'steel','metal',{b:0});k.O();k.box(.42,.1,.5,.24,.05,.22,'bohle1','flat');k.box(.63,.1,.5,.13,.18,.2,'mineBody','metal');k.box(.63,.28,.5,.15,.03,.22,'chimBand','flat')},{noShadow:1});
 S('symbol_gueterbahnhof',4,3,3,k=>{k.box(2,0,1.6,3.9,.08,2.5,'concreteD','conc');k.box(2,.08,.85,3.7,.3,.9,'concrete','conc');k.O();k.box(1.6,.08,2.1,3.0,.05,1.2,'gestein','flat',{b:0});for(let i=0;i<7;i++)k.box(.3+i*.42,.13,2.1,.16,.06,1.1,'bohleD','flat',{b:0});for(const s of[-1,1])k.box(1.6,.19,2.1+s*.34,3.0,.08,.1,'steel','metal',{b:0});
  k.O();k.box(1.0,.3,2.1,1.6,.14,.95,'bohle1','flat');k.box(1.25,.44,2.1,.75,.34,.6,'stahl','metal');k.O();k.box(2.3,.3,2.1,.75,.65,.85,'trafo','metal');k.box(2.3,.95,2.1,.85,.12,.95,'chimBand','flat');k.box(2.3,.55,2.54,.45,.26,.03,'windowDark','flat',{b:0});
  k.O();k.beam([2.95,.75,2.1],[3.85,.75,2.1],.78,1,'concrete','conc',{round:1});k.box(3.4,.08,2.1,.9,.7,1.56,'concrete','conc');k.beam([2.85,.75,2.1],[3.05,.75,2.1],.85,1,'chimBand','flat',{round:1});
  k.O();for(const z of[.75,2.85])for(const s of[-1,1])k.beam([.5+s*.25,.1,z],[.5+s*.1,2.2,z],.17,.17,'mineBody','metal');k.box(.5,2.2,1.6,.34,.24,2.9,'mineBody','metal');k.box(.5,2.4,1.7,.5,.22,.5,'steelD','metal')},{T:10,noShadow:1});
 return L}
