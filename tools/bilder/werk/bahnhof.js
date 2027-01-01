// Gueterbahnhof 5 x 5 und Gueterzug nach der Vorlage support/02. Masse, Gleis, Trog, Tunnel und Kranweg sind die aus tools/bilder/gueterbahnhof/gueter.js, denn danach richtet sich game/Freight.cs.
// Lagen: gueterbahnhof_{R}, _licht (mit Strom), _kisten_{1-4} (Lager der Firma), _portal (vor dem Zug), _kran_0; gueterzug_laengs, gueterzug_quer
// al = von hinten (0) nach vorn zum Gleis (5), t = laengs vom Prellbock (0) zum Tunnel (5). E, W: Tunnel oben im Bild. S, N: Tunnel rechts.
import {bau,DIRS,FARBEN as F,SHADER} from './bau.js';
export {SHADER};export const FARBEN={...F,rampe:'#66757a',blau:'#45689a'},N=340;
const G=(d,al,y,t)=>[[al,y,5-t],[t,y,al],[5-al,y,5-t],[t,y,5-al]][d];
export const GL=4,TU=3.9,TROG=[.42,1.38,.16,4.84],KRAN={weg:[.72,3.12]}; // Gleismitte, Tunnelmund, Trog innen, Weg des Krans (t)
const R=.62,W0=.68,HT=W0+R; // Tunnel: halbe Breite, Hoehe der Seitenwand, Scheitel innen
export const BETT={y:.4,al:[-.56,.56],t:[.5,2.46]}; // Ladeflaeche des Wagens, quer ab Gleismitte
const lage=(k,d)=>{const quer=d%2==0,g=(al,y,t)=>G(d,al,y,t);return{g,quer,
 B:(al,y,t,la,h,lt,pal,ty,o)=>{const p=g(al,y,t);k.box(p[0],y,p[2],quer?la:lt,h,quer?lt:la,pal,ty,o)},
 S:(a,b,w,h,pal,ty,o)=>k.beam(g(...a),g(...b),w,h,pal,ty,o),
 // Flaeche, deren Vorderseite von m weg zeigt
 F:(a,b,c,e,m,pal,ty,o)=>{const q=[a,b,c,e].map(p=>g(...p)),M=g(...m),u=q[1].map((v,i)=>v-q[0][i]),w=q[2].map((v,i)=>v-q[0][i]),n=[u[1]*w[2]-u[2]*w[1],u[2]*w[0]-u[0]*w[2],u[0]*w[1]-u[1]*w[0]],c0=q[0].map((v,i)=>v-M[i]);const s=n[0]*c0[0]+n[1]*c0[1]+n[2]*c0[2];s<0?k.quad(q[3],q[2],q[1],q[0],pal,ty,o):k.quad(...q,pal,ty,o)},
 Z:(al,y,t,r0,r1,h,pal,ty,o)=>{const p=g(al,y,t);k.cyl(p[0],y,p[2],r0,r1,h,pal,ty,o)}}};
export const bahnhof=(k,d,v={})=>{const T=bau(k,{W:5}),{g,quer,B,S,F,Z}=lage(k,d);
 T.grund();
 // Eingang hinten, fuenf Felder
 for(let i=0;i<5;i++){const p=g(.5,0,i+.5);T.backen(d,p[0],p[2])}
 // Ladetrog: flach, heller Rand, geteilt durch Rippen, die zeigen, dass hier gestapelt wird
 const[a0,a1,t0,t1]=TROG,am=(a0+a1)/2,tm=(t0+t1)/2;k.O();B(am,.07,tm,a1-a0+.16,.04,t1-t0+.16,'mulde','werk',{b:0});
 for(const s of[a0-.05,a1+.05])B(s,.07,tm,.09,.2,t1-t0+.2,'grau','werk');for(const s of[t0-.05,t1+.05])B(am,.07,s,a1-a0+.1,.2,.09,'grau','werk');
 for(let i=0;i<9;i++)B(am,.1,t0+(i+.5)*(t1-t0)/9,a1-a0-.06,.02,.06,'grauD','werk',{b:0});
 // Laderampe mit heller Kante zum Gleis
 k.O();B(2.36,.07,2.0,1.62,.2,3.9,'rampe','werk');B(2.36,.07,4.44,1.62,.2,.9,'rampe','werk',{same:1});B(3.12,.27,2.45,.1,.02,4.86,'gold','werk',{b:0});for(const t of[.9,1.9,2.9])B(2.36,.271,t,1.5,.004,.03,'grauD','werk',{b:0});
 // Kranschienen
 for(const a of[1.62,4.84])B(a,a<2?.27:.07,1.95,.07,.05,3.75,'grau','werk',{b:0});
 // Schotterbett, Schwellen, Schienen
 k.O();B(GL,.07,2.2,1.5,.05,4.1,'gestein','flat',{b:0});k.seed(31);for(let i=0;i<150;i++){const al=GL+k.rr(-.72,.72),t=k.rr(.2,3.95),p=g(al,0,t);k.box(p[0],.11,p[2],k.rr(.04,.08),k.rr(.02,.045),k.rr(.04,.08),['hof','gestein','steelD','concreteD'][Math.floor(k.rr(0,4))],'flat',{b:0})}
 for(let i=0;i<14;i++){k.O();B(GL,.12,.36+i*.29,1.12,.05,.13,'ziegelD','werk',{b:0})}
 k.O();for(const s of[-1,1])B(GL+s*.34,.17,2.2,.065,.07,4.1,'grau','werk',{b:0});
 // Prellbock
 k.O();for(const s of[-1,1]){S([GL+s*.34,.2,.22],[GL+s*.34,.62,.22],.1,.1,'grauD','werk');S([GL+s*.34,.6,.22],[GL+s*.34,.2,.52],.08,.08,'grauD','werk')}B(GL,.42,.27,1.0,.2,.12,'ziegel','werk');for(const s of[-1,1])S([GL+s*.34,.52,.3],[GL+s*.34,.52,.42],.13,.13,'grau','werk',{round:1});
 // Container auf der Rampe: so voll ist das Lager der Firma. Eigene Lage, leer bleibt die Rampe leer
 for(let i=0;i<(v.kisten||0);i++){const c=['gruen','orange','blau','ziegel'][i],p=g(2.34,0,.62+i*.86),w=(quer?1.2:.72)*16,D=(quer?.52:1.0)*12.5,x=p[0]*32,z=p[2]*25;k.eigen(1);k.O();T.b(x-w,x+w,5.4,15.4,z-D,z+D,c);T.b(x-w+1,x+w-1,15.4,15.6,z-D+1,z+D-1,c);T.linie(x-w,x+w,14.4,15.4,z+D,z+D+.1,c=='orange'?'gold':'hell');
  for(let u=x-w+3;u<x+w-2;u+=3)T.linie(u,u+1,6.6,13.4,z+D,z+D+.1,'tief');for(const q of[-.5,.5])T.linie(x+w*q-1,x+w*q+1,5.4,15.4,z+D+.1,z+D+.2,c=='orange'?'creme':'gold');k.eigen(0)}
 // Schalthaus am Ende der Rampe, Dach mit Isolator
 k.O();B(2.3,.27,4.42,1.1,.62,.78,'wand','eigen2');B(2.3,.89,4.42,1.2,.07,.88,'rampe','werk');B(2.3,.96,4.42,1.0,.02,.68,'grauD','werk',{b:0});
 {const p=g(2.3,0,4.42),w=(quer?1.1:.78)*16,f=(p[2]+(quer?.39:.55))*25+.1,x=p[0]*32;T.fenster(x-w+2,x+w-2,11,4,f,quer?6:4,0);T.b(x-3,x+3,5.4,9,f,f+.2,'grauD');for(const s of[-1,1])T.linie(x+s*(w-.8)-.5,x+s*(w-.8)+.5,6,17.6,f,f+.2,'ziegelD');
  if(v.licht){k.eigen(1);const n=quer?6:4,L=(2*w-4)/n;for(let i=0;i<n;i++){const a=x-w+2+i*L;T.b(a+.5,a+L-.5,11,15,f+.5,f+.6,'licht2','win');T.b(a+.5,a+L-.5,12.6,15,f+.6,f+.7,'licht1','win')}k.eigen(0)}}
 {const p=g(2.3,0,4.42);T.isolator(p[0]*32,p[2]*25,19)}
 // Tunnel: dunkler Schacht, dann Portal und Gewoelbe, das nach hinten in den Boden taucht
 k.O();const n=12,ar=(r,w0,f=1)=>{const L=[[-r,.0]];for(let i=0;i<=n;i++){const a=Math.PI-i*Math.PI/n;L.push([Math.cos(a)*r,(w0+Math.sin(a)*r)*f])}L.push([r,0]);return L};
 {const I=ar(R,W0);for(let i=0;i<I.length-1;i++)S([GL+I[i][0],.07+I[i][1],TU+.42],[GL+I[i+1][0],.07+I[i+1][1],TU+.42],.02,.02,'tief','flat',{b:0});for(let i=0;i<9;i++){const x=(i-4)*.137;B(GL+x,.07,TU+.46,.14,W0+Math.sqrt(R*R-x*x)-.02,.04,'tief','flat',{b:0,same:1})}B(GL,.243,TU-.05,1.1,.004,.16,'tief','flat',{b:0});B(GL,.245,TU+.25,1.2,.005,.5,'tief','flat',{b:0})}
 if(v.portal)k.eigen(1);
 // Gewoelbe
 const A=ar(R+.14,W0),stufen=[[TU+.12,1],[TU+.44,1],[TU+.62,.86],[TU+.8,.58],[TU+.94,.3],[TU+1.04,.08]];k.O();for(let j=0;j<stufen.length-1;j++){const[ta,fa]=stufen[j],[tb,fb]=stufen[j+1];k.part();for(let i=0;i<A.length-1;i++){const p=(q,t,f)=>[GL+q[0]*(.86+.14*f),.07+q[1]*f,t];F(p(A[i],ta,fa),p(A[i+1],ta,fa),p(A[i+1],tb,fb),p(A[i],tb,fb),[GL,.2,ta-.1],j%2?'concreteD':'rampe','werk',{same:1})}}
 // Portalrahmen aus hellen Steinen
 k.O();const M=ar(R+.1,W0);for(let i=0;i<M.length-1;i++){const a=M[i],b=M[i+1];S([GL+a[0],.07+a[1],TU+.06],[GL+b[0],.07+b[1],TU+.06],.2,.2,i%2?'hell':'grau','werk')}
 // Stirnmauer neben dem Bogen
 for(const s of[-1,1])B(GL+s*.79,.07,TU+.1,.14,1.05,.24,'rampe','werk');
 if(v.portal)k.eigen(0);
 if(v.kran){k.eigen(1);const t=v.t,H=1.62,ai=1.62,aa=4.84;k.O();for(const[a,y]of[[ai,.31],[aa,.11]]){B(a,y,t,.16,.12,.62,'grauD','werk');for(const s of[-1,1])S([a,y+.1,t+s*.22],[a,H,t+s*.1],.09,.09,'orange','werk');}
  for(const s of[-1,1])B((.62+aa)/2+.03,H,t+s*.12,aa-.62+.14,.13,.08,'orange','werk');for(const a of[.6,2.2,3.5,aa+.05])B(a,H+.01,t,.08,.1,.24,'orange','werk',{b:0});
  k.O();B(2.85,H+.1,t,.34,.14,.36,'grauD','werk');B(2.85,H+.24,t,.2,.08,.2,'gold','werk');B(2.85,1.2,t,.035,H-1.2,.035,'grauD','werk',{b:0});B(2.85,1.08,t,.3,.1,.12,'orange','werk',{b:0});
  for(const q of[-1,1])B((.62+aa)/2+.03,H+.13,t+q*.12,aa-.62+.1,.01,.035,'gold','cable',{b:0,uv:()=>[0,1]});
  {const p=g(4.3,0,t),x=p[0]*32,z=p[2]*25;k.O();T.b(x-5,x+5,H*20-9,H*20+1,z-3,z+4,'orange');T.b(x-5.6,x+5.6,H*20+1,H*20+2,z-3.5,z+4.5,'grau');T.b(x-4,x+4,H*20-5.4,H*20-1.4,z+4,z+4.2,'tief');for(const q of[-1,1])T.linie(x+q*1.9-1.2,x+q*1.9+1.2,H*20-5,H*20-1.8,z+4.2,z+4.3,'licht1')}k.eigen(0)}};
// Zug, Gleismitte bei 1 quer. Wagen t .4 bis 2.56, Lok 2.68 bis 3.8
export const zug=(k,quer)=>{const g=(al,y,t)=>quer?[t,y,1+al]:[1+al,y,5-t];const B=(al,y,t,la,h,lt,pal,ty,o)=>{const p=g(al,y,t);k.box(p[0],y,p[2],quer?lt:la,h,quer?la:lt,pal,ty,o)},S=(a,b,w,h,p,ty,o)=>k.beam(g(...a),g(...b),w,h,p,ty,o);
 const rad=t=>{for(const s of[-1,1]){S([s*.3,.36,t],[s*.4,.36,t],.13,1,'grauD','werk',{round:1})}};
 k.O();for(const t of[.75,1.05,1.9,2.2])rad(t);B(0,.3,1.48,.7,.1,2.1,'grauD','werk');
 const[b0,b1]=BETT.t,m=(b0+b1)/2;k.O();for(let i=0;i<8;i++)B(0,BETT.y-.03,b0+(i+.5)*(b1-b0)/8,1.12,.03,(b1-b0)/8-.012,i%2?'grauD':'schieferD','werk',{b:0});
 k.O();for(const s of[-1,1]){B(s*.59,BETT.y-.07,m,.07,.12,b1-b0+.14,'grau','werk');B(0,BETT.y-.07,s<0?b0-.05:b1+.05,1.22,.12,.07,'grau','werk')}
 for(const s of[-1,1])for(const t of[b0-.04,m,b1+.04])B(s*.59,BETT.y-.05,t,.08,.26,.08,'grauD','werk',{b:0});
 S([0,.38,2.5],[0,.38,2.78],.07,.07,'grauD','werk');
 // Lok: Fuehrerhaus in der Mitte, zwei Vorbauten, Batteriekasten mit Kupferschiene
 k.O();for(const t of[2.98,3.5])rad(t);B(0,.32,3.24,.92,.12,1.12,'grauD','werk');B(0,.44,2.9,.74,.3,.36,'gruen','werk');B(0,.44,3.62,.74,.3,.32,'gruen','werk');for(const t of[2.9,3.62])B(0,.74,t,.5,.025,.2,'grauD','werk',{b:0});
 k.O();B(0,.44,3.27,.86,.54,.4,'orange','werk');B(0,.98,3.27,.94,.06,.48,'grau','werk');B(0,1.04,3.27,.7,.05,.1,'gold','werk',{b:0});B(0,1.04,3.27,.3,.07,.22,'grauD','werk',{b:0});for(const s of[-1,1])for(const t of[2.76,3.76])B(s*.26,.6,t,.12,.1,.03,'licht1','werk',{b:0});
 {const p=g(0,0,3.27),w=quer?.4:.86,D=quer?.86:.4;k.box(p[0],.68,p[2]+D/2+.01,w*.72,.2,.02,'tief','werk',{b:0})}
 for(const s of[-1,1])for(const t of[2.7,3.8])S([s*.26,.4,t],[s*.26,.4,t+(t<3?-.05:.05)],.09,1,'grau','werk',{round:1})};
export function bilder(){const L=[];for(let d=0;d<4;d++){const n='gueterbahnhof_'+DIRS[d],t=KRAN.weg[d%2==0?1:0];L.push({name:n,w:5,d:5,h:3,links:60,ext:5.6,base:{},build:(k,v)=>bahnhof(k,d,v),layers:[[n+'_portal',{portal:1},'eigen'],[n+'_licht',{licht:1},'eigen'],...[1,2,3,4].map(i=>[`${n}_kisten_${i}`,{kisten:i},'eigen']),[n+'_kran_0',{kran:1,t},'kran']]})}
 L.push({name:'gueterzug_laengs',w:2,d:5,h:1.2,links:60,build:k=>zug(k,0)},{name:'gueterzug_quer',w:5,d:2,h:1.2,links:60,build:k=>zug(k,1)});return L}
