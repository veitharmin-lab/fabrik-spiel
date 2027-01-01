// Ebenen Land, Kontinent, Planet: Miniaturen. 1 Feld = 1 x 1, x rechts, z vorn, y oben. 1 Bildpunkt = 1/32 breit, 1/20 hoch.
import * as THREE from 'three';
import {sprites as fabrik} from './kit.js';
export const MUND={};// Austritt von Rauch und Dampf in Bildpunkten ab linker oberer Ecke des Felds
export function werkzeug(k,name,v){
 const lit=v&&v.lit;const q={an:lit};
 q.mund=(x,y,z,art='rauch')=>{const l=(MUND[name]??=[]);const p=[Math.round(x*32),Math.round(z*25-y*19.97),art];if(!l.some(o=>o[0]==p[0]&&o[1]==p[1]))l.push(p)};
 q.f=(x,y,z,w=.07,h=.1,an='window',aus='windowDark')=>{k.part();k.box(x,y,z,w,h,.012,lit?an:aus,lit?'win':'winD',{b:0,same:1})};
 q.platte=(w=1.2,d=.92,pal='platz',cx=.5,cz=.5)=>{k.O();k.box(cx,0,cz,w-.12,.012,d-.02,'platz','flat',{b:0});k.box(cx,0,cz,w-.02,.0115,d-.16,'platz','flat',{b:0,same:1})};
 q.haus=(x,z,w,d,h,wall='wall1',roof='roofBoiler',o={})=>{k.O();k.box(x,.02,z,w,h,d,wall,'flat');k.box(x,.02+h,z,w+.04,.035,d+.04,roof,'flat');if(o.f)for(let r=0;r<(o.r||1);r++)for(let i=0;i<o.f;i++)q.f(x+(i-(o.f-1)/2)*w/o.f,.08+r*.17,z+d/2+.004,Math.min(.09,w/o.f*.55),.09)};
 q.tonne=(x,z,w,d,h,wall='turbine',roof='turbineRoof')=>{k.O();k.box(x,.02,z,w,h,d,wall,'flat');k.barrel(x,.02+h,z,w+.03,d+.03,roof)};
 q.schlot=(x,z,h,r=.055,pal='chim',o={})=>{k.O();k.cyl(x,.02,z,r*1.35,r,h,pal,'flat',{seg:16});k.cyl(x,h*.62,z,r*1.2,r*1.2,.05,o.band||'chimBand','flat',{seg:16});k.cyl(x,.02+h,z,r*1.25,r*1.25,.05,o.kopf||'chimBand','flat',{seg:16});if(!o.zu){k.cyl(x,.071+h,z,r*.8,r*.8,.004,'dark','flat',{seg:12});q.mund(x,h+.09,z)}};
 q.kuehlturm=(x,z,R,h)=>{k.O();const n=9,r=t=>R*(.80+.62*(t-.72)*(t-.72)*1.1);k.part();for(let i=0;i<n;i++)k.cyl(x,.02+h*i/n,z,r(i/n),r((i+1)/n),h/n+.002,'beton','flat',{seg:26,same:1});k.cyl(x,.02,z,r(0)+.012,r(0)+.012,.06,'dark','flat',{seg:26});k.cyl(x,.02+h,z,r(1)+.008,r(1)+.008,.03,'chimBand','flat',{seg:26});k.cyl(x,.051+h,z,r(1)*.86,r(1)*.86,.004,'steelD','flat',{seg:22});q.mund(x,h+.06,z,'dampf')};
 q.kugel=(x,z,r,pal='weiss',y=.1)=>{k.O();for(const s of[-1,1])k.beam([x+s*r*.7,.02,z+r*.3],[x+s*r*.7,y+r*.7,z+r*.2],.035,.035,'steelD','flat');k.ball(x,y+r,z,r,pal,'flat')};
 q.kessel=(x,z,l,r,pal='weiss',y=.05)=>{k.O();k.cyl(x,y+r,z,r,r,l,pal,'flat',{rz:Math.PI/2,seg:18});for(const s of[-1,1]){k.ball(x+s*l/2,y+r,z,r*.98,pal,'flat',{s:[.45,1,1]});k.box(x+s*l*.3,.02,z,.04,y+r*.4,r*1.3,'steelD','flat')}};
 q.tank=(x,z,r,h,pal='blech',dach='wall2')=>{k.O();k.cyl(x,.02,z,r,r,h,pal,'flat',{seg:22});k.cyl(x,.02+h,z,r,r*.25,.05,dach,'flat',{seg:22})};
 q.rohr=(pts,r=.028,pal='steel')=>{k.O();for(let i=0;i<pts.length-1;i++){k.beam(pts[i],pts[i+1],r,r,pal,'flat',{round:1});if(i)k.ball(...pts[i],r*1.05,pal)}};
 q.trafo=(x,z)=>{k.O();k.box(x,.02,z,.13,.13,.1,'trafo','flat');for(const s of[-1,1]){k.cyl(x+s*.035,.15,z,.02,.02,.07,'insul','flat',{seg:8});}};
 q.portal=(x,z,w=.3,h=.34)=>{k.O();for(const s of[-1,1])k.beam([x+s*w/2,0,z],[x+s*w/2,h,z],.035,.035,'steel','flat');k.beam([x-w/2-.03,h,z],[x+w/2+.03,h,z],.035,.04,'steel','flat');for(let i=-1;i<2;i++)k.cyl(x+i*w*.3,h-.1,z,.02,.02,.09,'insul','flat',{seg:8})};
 q.busch=(x,z,r=.06,p='leaf2')=>{k.O();k.ball(x,r*.75,z,r,p,'leaf',{seg:9})};
 q.laub=(x,z,s=1,p=0)=>{k.O();const c='waldl'+(1+p%3);k.cyl(x,0,z,.018*s,.014*s,.12*s,'trunk','flat',{seg:6});k.ball(x,.2*s,z,.105*s,c,'leaf',{seg:10});k.ball(x-.035*s,.27*s,z+.01,.07*s,c,'leaf',{seg:9})};
 q.nadel=(x,z,s=1,p=0,schnee=0)=>{k.O();const c='waldt'+(1+p%3);k.cyl(x,0,z,.02*s,.015*s,.08*s,'trunk','flat',{seg:6});for(let i=0;i<3;i++){const r=(.1-.024*i)*s;k.cyl(x,(.05+i*.105)*s,z,r,r*.15,.17*s,c,'leaf',{seg:9});if(schnee)k.cyl(x,(.1+i*.105)*s,z,r*.72,r*.12,.125*s,'schnee','flat',{seg:9})}};
 q.palme=(x,z,s=1)=>{k.O();k.beam([x,0,z],[x+.04*s,.27*s,z],.018*s,.018*s,'trunk','flat',{round:1});for(let i=0;i<7;i++){const a=i*.9;k.beam([x+.04*s,.28*s,z],[x+.04*s+Math.cos(a)*.12*s,.24*s,z+Math.sin(a)*.1*s],.04*s,.02,i%2?'palme1':'palme2','flat')}};
 q.lumpen=(x,z,rx,rz,h,n,r=.035)=>{k.O();k.heap(x,.02,z,rx,rz,h,n,r)};
 // Hoehenfeld aus Facetten; fn(x,z) -> Hoehe, pal(x,y,z,steil) -> Farbe
 q.feld=(x0,z0,x1,z1,n,m,fn,pal,type='flat',min=.012)=>{k.O();k.part();const P=[];for(let j=0;j<=m;j++){P.push([]);for(let i=0;i<=n;i++){const x=x0+(x1-x0)*i/n,z=z0+(z1-z0)*j/m;P[j].push([x,Math.max(0,fn(x,z)),z])}}
  for(let j=0;j<m;j++)for(let i=0;i<n;i++){const a=P[j][i],b=P[j][i+1],c=P[j+1][i+1],d=P[j+1][i];const y=Math.max(a[1],b[1],c[1],d[1]);if(y<min)continue;const mx=(a[0]+c[0])/2,mz=(a[2]+c[2])/2,my=(a[1]+b[1]+c[1]+d[1])/4;k.quad(d,c,b,a,pal(mx,my,mz,y-Math.min(a[1],b[1],c[1],d[1])),type,{same:1})}};
 return q}
export const hs=(x,y)=>{const s=Math.sin(x*127.1+y*311.7)*43758.5453;return s-Math.floor(s)};
export const vn=(x,y)=>{const i=Math.floor(x),j=Math.floor(y);let u=x-i,v=y-j;u=u*u*(3-2*u);v=v*v*(3-2*v);return(hs(i,j)*(1-u)+hs(i+1,j)*u)*(1-v)+(hs(i,j+1)*(1-u)+hs(i+1,j+1)*u)*v};
const FAB={},SYM={umspannwerk:1,raumhafen:1,wind:1,bauplan:1,drachen:1,empfang:1,polarlicht:1};
export function fab(k,n,x,z,s,v={},f=0){if(!FAB.a)FAB.a=Object.fromEntries(fabrik().map(q=>[q.name,q]));const q=FAB.a[n];if(!q)throw n;k.at(x,.02,z,0,()=>q.build(k,{...(q.base||{}),...v},f),s)}
export function sprites(){const L=[];
 // bau(k,q,stufe,bild,licht)
 const W=(id,st,bau,o={})=>{for(let s=1;s<=st;s++){const n=`${id}_${s}`;L.push({name:n,w:1,d:1,h:2.4,build:(k,v,b)=>bau(k,werkzeug(k,n,v),s,b||0,v.lit),base:{lit:0},layers:o.dunkel?[]:[[n+'_licht',{lit:1}]],...o})}};
 const E=(n,bau,o={})=>L.push({name:n,w:1,d:1,h:2.4,build:(k,v,b)=>bau(k,werkzeug(k,n,v),b||0,v.lit),base:{lit:0},layers:o.licht?[[n+'_licht',{lit:1}]]:[],...o});
 // ---------------- Werke, Land
 W('kohle',3,(k,q,s,b,an)=>{q.platte(1.24,.94);
  const cx=.56,w=[.42,.56,.66][s-1];if(s>2)q.kuehlturm(1.0,.26,.2,.62);
  for(let i=0;i<s;i++)q.schlot(cx-w/2+.1+i*.2,.2,[1.25,1.35,1.38][s-1]-i*.08,.052);
  k.O();k.box(cx,.02,.42,w,[.5,.56,.62][s-1],.32,'brick','flat');k.box(cx,.02+[.5,.56,.62][s-1],.42,w+.05,.04,.37,'concrete','flat');k.box(cx,.06+[.5,.56,.62][s-1],.42,w*.6,.09,.18,'roofBoiler','flat');
  for(let i=0;i<s+1;i++)q.f(cx+(i-s/2)*w/(s+1),.32,.585,.07,.13);
  for(let i=0;i<s;i++)q.f(cx+(i-(s-1)/2)*.17,.06,.587,.1,.13,'fire3','fire1');
  q.tonne(.9,.68,.36,.2,.12);
  // Kohlehalde vorn links mit Schraegband ins Kesselhaus
  q.lumpen(.1,.74,.19,.15,.17,60,.04);k.O();k.beam([.12,.14,.66],[cx-w/2+.04,.5,.46],.075,.05,'steelD','flat');k.beam([.12,.17,.66],[cx-w/2+.04,.53,.46],.04,.03,'coal','flat')});
 W('gas',3,(k,q,s)=>{q.platte(1.2,.9,'concrete');const n=s;for(let i=0;i<n;i++){const x=n==1?.56:n==2?.36+i*.42:.24+i*.35;
   // je Block: hoher heller Lufteinlass, liegende Turbine, kurzer Edelstahlkamin
   q.schlot(x+.07,.2,.62,.05,'steel',{band:'steelD',kopf:'steelD'});k.O();k.box(x,.02,.32,.24,.4,.2,'wall2','flat');k.box(x,.42,.32,.27,.035,.23,'steelD','flat');for(let j=0;j<3;j++)k.box(x-.01,.12+j*.09,.424,.17,.03,.01,'windowDark','flat',{b:0});
   k.O();k.cyl(x,.15,.56,.1,.085,.26,'turbineRoof','flat',{rx:Math.PI/2,seg:18});k.cyl(x,.15,.5,.108,.108,.05,'copper','flat',{rx:Math.PI/2,seg:18});k.box(x,.02,.56,.17,.07,.26,'steelD','flat');q.f(x,.09,.697,.09,.08,'fire3','dark')}
  q.rohr([[-.12,.06,.82],[1.06,.06,.82]],.034,'mineBody');for(let i=0;i<n;i++){const x=n==1?.56:n==2?.36+i*.42:.24+i*.35;q.rohr([[x,.06,.82],[x,.08,.68]],.028,'mineBody')}
  k.O();k.cyl(.06,.1,.82,.05,.05,.02,'rotdach','flat',{seg:10});if(s>1)q.trafo(1.0,.62)});
 W('gasbohrung',3,(k,q,s,b,an)=>{q.platte(1.08,.86,'hof');
  const turm=(x,z,h)=>{k.O();for(const a of[-1,1])for(const c of[-1,1])k.beam([x+a*.13,.02,z+c*.11],[x+a*.035,h,z+c*.03],.03,.03,'mineBody','flat');for(const t of[.3,.6]){const w=.13-.095*t,d=.11-.08*t;k.beam([x-w,h*t,z+d],[x+w,h*t,z+d],.026,.026,'mineBody','flat');k.beam([x+w,h*t,z-d],[x+w,h*t,z+d],.026,.026,'mineBody','flat')}k.box(x,h,z,.11,.06,.1,'steelD','flat');k.beam([x,.05,z],[x,h,z],.02,.02,'steel','flat',{round:1})};
  turm(.36,.4,.95);if(s>2)turm(.74,.3,.8);
  // Bohrlochkreuz mit Ventilraedern
  k.O();k.cyl(.36,.02,.68,.045,.045,.2,'steel','flat',{seg:12});k.beam([.26,.15,.68],[.46,.15,.68],.04,.04,'steel','flat');for(const x of[.25,.47])k.cyl(x,.15,.7,.05,.05,.025,'rotdach','flat',{rx:Math.PI/2,seg:12});
  if(s>1)for(let i=0;i<s;i++)q.kessel(.78,.5+i*.13,.24,.05,'blech');
  q.rohr([[.47,.06,.72],[.62,.06,.84],[1.12,.06,.84]],.034,'mineBody');
  // Fackel
  q.schlot(.98,.2,.7,.022,'steelD',{zu:1,band:'steel',kopf:'steel'});k.O();const F=an?'fire3':'fire2';k.ball(.98,.84,.2,.055,F,'fire',{s:[.9,1.5,.9],seg:8})});
 const RAD=(k,x,z,h,r,b,ph=0)=>{k.O();k.cyl(x,0,z,.05,.05,.03,'concrete','flat',{seg:10});k.cyl(x,.02,z,.03,.022,h,'weiss','flat',{seg:10});k.O();k.box(x,h,z-.01,.05,.055,.1,'weiss','flat');k.ball(x,h+.028,z+.055,.026,'steel','flat',{seg:8});for(let i=0;i<3;i++){const a=(b/6+i+ph)*2*Math.PI/3+.3,c=Math.cos(a),q=Math.sin(a);k.part();k.beam([x+c*.02,h+.028+q*.03,z+.055],[x+c*r*.55,h+.028+q*r*.55*1.25,z+.055],.06,.012,'weiss','flat',{same:1});k.beam([x+c*r*.55,h+.028+q*r*.55*1.25,z+.055],[x+c*r,h+.028+q*r*1.25,z+.055],.042,.012,'weiss','flat',{same:1})}};
 W('wind',3,(k,q,s,b)=>{const P=[[[.5,.3,.95],[.2,.72,.8],[.84,.76,.8]],[[.3,.16,1.05],[.78,.2,1.05],[.04,.58,.9],[.54,.6,.95],[1.0,.72,.85]],[[.1,.08,1.2],[.56,.06,1.25],[1.0,.12,1.2],[.32,.44,1.1],[.8,.46,1.1],[.06,.82,.95],[.58,.84,1.0]]][s-1];
  k.O();for(const p of P)k.box(p[0],0,p[1]+.01,.16,.02,.12,'hof','flat',{b:0});P.forEach((p,i)=>RAD(k,p[0],p[1],p[2]*.78,.205+.005*s,b,i*.37));k.O();q.haus(.5,.92,.14,.09,.08,'wall1','rotdach')},{geoFrames:6,dunkel:1});
 W('solar',3,(k,q,s)=>{const n=[2,3,4][s-1],w=[.96,1.08,1.2][s-1];for(let j=0;j<n;j++){const z=.5+(j-(n-1)/2)*[.34,.27,.225][s-1],c=[5,6,7][s-1];k.O();for(const x of[-.35,.35])k.box(.5+x*w,0,z,.03,.1,.03,'steelD','flat',{b:0});k.O();for(let i=0;i<c;i++){const x=.5+(i-(c-1)/2)*w/c;k.part();const a=w/c/2-.012,D=[.09,.058,.042][s-1];k.quad([x-a,.17,z-D],[x+a,.17,z-D],[x+a,.05,z+D],[x-a,.05,z+D],i%3==1?'solar2':'solar','flat',{});}
    k.beam([.5-w/2,.176,z-[.09,.058,.042][s-1]],[.5+w/2,.176,z-[.09,.058,.042][s-1]],.022,.022,'chimBand','flat')}
  if(s>1)q.haus(1.02,.98,.12,.08,.1,'wall1','steelD',{f:1})},{});
 // Staudamm: Fluss kommt von hinten, See hinter der Mauer, unten das Krafthaus. dreh: Fluss von links nach rechts
 const damm=(k,q,s,ew)=>{const H=[.42,.54,.66][s-1],w=[1.04,1.14,1.21][s-1];
  if(!ew){k.O();k.box(.5,0,.2,w-.1,H*.8,.42,'see','flat',{b:0});k.box(.5,H*.8,.16,w*.4,.003,.03,'seehell','flat',{b:0});k.box(.32,H*.8,.27,w*.25,.003,.025,'seehell','flat',{b:0});
   for(const sx of[-1,1])q.feld(.5+sx*(w/2-.04)-.12,-.06,.5+sx*(w/2-.04)+.12,.62,6,9,(x,z)=>H*1.08*Math.max(0,1-Math.abs(x-.5-sx*(w/2-.04))/.13)*Math.min(1,(.64-z)*4)*(.8+.3*vn(x*9,z*9)),(x,y)=>y>H*.7?'grasmatte':'bergfels');
   k.O();const n=11;for(let i=0;i<n;i++){const t=(i-(n-1)/2)/((n-1)/2),x=.5+t*(w/2-.09),z=.42+.075*(1-t*t);k.part();k.beam([x,0,z+.05],[x,H,z],w/n+.012,.07,'beton','flat',{same:i>0});k.box(x,H,z,w/n+.01,.035,.085,'chimBand','flat',{same:1})}
   const g=s+1;for(let i=0;i<g;i++){const x=.5+(i-(g-1)/2)*.15;k.O();k.beam([x,H*.88,.55],[x,.03,.7],.075,.04,'gischt','flat');k.box(x,H-.04,.52,.085,.07,.05,'steelD','flat')}
   k.O();k.box(.5,0,.84,.52,.015,.3,'see','flat',{b:0});for(let i=0;i<g;i++)k.ball(.5+(i-(g-1)/2)*.15,.02,.74,.05,'gischt','flat',{s:[1,.5,.6],seg:8});
   q.haus(.5+w*.33,.72,.24+.03*s,.15,.17,'wall1','turbineRoof',{f:2+(s>1)})}
  else{k.O();k.box(.16,0,.5,.52,H*.8,.72,'see','flat',{b:0});k.box(.1,H*.8,.36,.2,.003,.03,'seehell','flat',{b:0});k.box(.2,H*.8,.62,.16,.003,.03,'seehell','flat',{b:0});
   q.feld(-.12,-.02,.62,.24,10,5,(x,z)=>H*1.1*Math.max(0,1-Math.abs(z-.1)/.14)*Math.min(1,(.64-x)*5)*(.8+.3*vn(x*9,z*9)),(x,y)=>y>H*.7?'grasmatte':'bergfels');
   q.feld(-.12,.78,.62,1.02,10,5,(x,z)=>H*.95*Math.max(0,1-Math.abs(z-.9)/.13)*Math.min(1,(.64-x)*5)*(.8+.3*vn(x*9,z*9)),(x,y)=>y>H*.6?'grasmatte':'bergfels');
   k.O();const n=9;for(let i=0;i<n;i++){const t=(i-4)/4,z=.5+t*.36,x=.44+.07*(1-t*t);k.part();k.beam([x+.14,0,z],[x,H,z],.09,.09,'beton','flat',{same:i>0});k.box(x,H,z,.085,.035,.09,'chimBand','flat',{same:1})}
   const g=s+1;for(let i=0;i<g;i++){const z=.52+(i-(g-1)/2)*.15;k.O();k.beam([.55,H*.86,z],[.72,.03,z],.075,.03,'gischt','flat');k.ball(.76,.02,z,.05,'gischt','flat',{s:[.7,.5,1],seg:8})}k.box(.9,0,.52,.34,.012,.46,'see','flat',{b:0});q.haus(.86,.2,.26,.15,.17,'wall1','turbineRoof',{f:2+(s>1)})}};
 W('wasser',3,(k,q,s)=>damm(k,q,s,0));W('wasser_quer',3,(k,q,s)=>damm(k,q,s,1));
 W('erdwaerme',3,(k,q,s)=>{q.platte(1.18,.9,'hof');
  // Bohrkoepfe hinten und seitlich, silberne Rohrschleifen laufen zur Halle, Kuehler mit Lueftern
  const B=[[.08,.28],[.1,.78],[.42,.14]].slice(0,s);for(const[x,z]of B){k.O();k.cyl(x,.02,z,.085,.065,.09,'schwefel','flat',{seg:14});k.cyl(x,.1,z,.035,.035,.12,'steel','flat',{seg:10});k.cyl(x,.2,z,.05,.05,.025,'rotdach','flat',{seg:10});q.mund(x,.24,z,'dampf')}
  for(const[x,z]of B)q.rohr([[x+.03,.14,z],[x+.14,.14,z],[x+.14,.26,z],[x+.22,.26,z],[x+.22,.14,z],[.55,.14,.46]],.03,'chimBand');
  q.tonne(.74,.44,.44,.26,.2,'putz2','chim');for(let i=0;i<3;i++)q.f(.61+i*.13,.08,.574,.07,.1);
  for(let i=0;i<s+1;i++){const x=.4+i*.19;k.O();k.box(x,.02,.78,.165,.15,.17,'blech','flat');k.cyl(x,.17,.78,.066,.066,.03,'steel','flat',{seg:14});k.cyl(x,.2,.78,.05,.05,.004,'dark','flat',{seg:12});q.mund(x,.22,.78,'dampf')}});
 W('muell',3,(k,q,s)=>{q.platte(1.16,.9,'hof');q.schlot(.92,.2,1.15+.07*s,.045,'wall1',{band:'leaf1'});if(s>2)q.schlot(1.05,.24,1.2,.04,'wall1',{band:'leaf1'});
  k.O();const w=.38+.06*s;k.box(.92-w/2+.08,.02,.38,w,.4+.05*s,.32,'wall3','flat');k.box(.92-w/2+.08,.42+.05*s,.38,w+.04,.04,.36,'trafo','flat');for(let i=0;i<2+s;i++)q.f(.92-w/2+.08+(i-(1+s)/2)*w/(2+s),.24,.545,.06,.12);q.f(.86,.05,.547,.1,.1,'fire3','fire1');
  // offener Muellbunker mit bunter Halde und Greifer
  const C=['rotdach','leaf3','wall2','mineBody','see','putz','weiss'];k.O();const bx=.2,bw=.36+.03*s;for(const[a,z,ww,d]of[[bx,.5,bw,.04],[bx,.86,bw,.04]])k.box(a,.02,z,ww,.13,d,'concrete','flat');for(const a of[-1,1])k.box(bx+a*bw/2,.02,.68,.04,.13,.4,'concrete','flat');
  k.seed(5);for(let i=0;i<60+18*s;i++){const a=k.rr(-1,1),c=k.rr(-1,1);k.O();k.box(bx+a*(bw/2-.05),.03+(1-Math.max(Math.abs(a),Math.abs(c)))*(.1+.04*s)*k.rr(.7,1.3)+.03,.68+c*.14,.06,.055,.055,C[Math.floor(k.rr(0,7))],'flat',{b:0})}
  k.O();for(const z of[.48,.88])k.beam([bx-bw/2-.02,.02,z],[bx-bw/2-.02,.42,z],.03,.03,'mineBody','flat');for(const z of[.48,.88])k.beam([bx+bw/2+.02,.02,z],[bx+bw/2+.02,.42,z],.03,.03,'mineBody','flat');for(const z of[.48,.88])k.beam([bx-bw/2-.03,.42,z],[bx+bw/2+.03,.42,z],.035,.035,'mineBody','flat');k.beam([bx+.03,.45,.46],[bx+.03,.45,.9],.05,.04,'steelD','flat');k.beam([bx+.03,.45,.68],[bx+.03,.3,.68],.012,.012,'dark','flat');k.ball(bx+.03,.28,.68,.045,'steelD','flat',{seg:8})});
 W('atom',3,(k,q,s)=>{q.platte(1.28,.96,'concrete');const T=s>2?[[.06,.3],[.42,.16]]:[[.06,.28]];for(const[x,z]of T)q.kuehlturm(x,z,s>1?.24:.23,s>1?.8:.72);
  const R=s>1?[[.62,.5],[.98,.42]]:[[.78,.42]];for(const[x,z]of R){k.O();const r=.15;k.cyl(x,.02,z,r,r,.34,'putz','flat',{seg:26});k.ball(x,.36,z,r,'weiss','flat',{s:[1,.85,1],seg:22});k.cyl(x,.33,z,r+.012,r+.012,.035,'steel','flat',{seg:26})}
  q.tonne(.8,.74,.5+.06*s,.2,.15,'wall2','turbineRoof');for(let i=0;i<4+s;i++)q.f(.8+(i-(3+s)/2)*.085,.07,.845,.045,.08);
  q.schlot(1.1,.6,.7,.02,'chimBand',{zu:1,band:'rotdach',kopf:'steelD'});q.trafo(.34,.8);if(s>1)q.trafo(.18,.82)});
 W('batterie',3,(k,q,s)=>{q.platte(1.14,.9,'hof');const R=[2,3,4][s-1],C=[2,2,3][s-1];for(let j=0;j<R;j++)for(let i=0;i<C;i++){const w=C==2?.4:.29,x=.42+(i-(C-1)/2)*(w+.05),z=.5+(j-(R-1)/2)*[.3,.25,.21][s-1];k.O();k.box(x,.035,z,w,.17,.12,'weiss','flat');k.box(x,.2,z,w,.02,.12,'chimBand','flat');for(let a=0;a<4;a++)k.box(x+(a-1.5)*w/4.4,.06,z+.062,w/7,.1,.008,'blechD','flat',{b:0});q.f(x+w/2-.035,.16,z+.064,.035,.05,'serverlicht','windowDark')}
  // Kupferschiene sammelt rechts ein
  k.O();k.beam([.99-.04*(C==3?-1:0),.1,.16],[.99,.1,.8],.03,.03,'copper','flat');q.trafo(1.03,.78);q.trafo(1.03,.5);if(s>1)q.trafo(1.03,.24)});
 W('pumpspeicher',3,(k,q,s)=>{const H=.6+.12*s,r=.2+.025*s;
  q.feld(-.12,-.1,1.12,.8,26,20,(x,z)=>{const d=Math.hypot((x-.4)/1,(z-.24)/.8);return H*Math.min(1,Math.max(0,(r+.33-d)/.33))*(d<r?1:.9+.2*vn(x*8,z*8))},(x,y,z,st)=>y>H*.93?'grasmatte':st>.055&&vn(x*14,z*14+3)>.55?'bergfels':'huegelgruen');
  k.O();k.cyl(.4,H-.03,.24,r*.98,r*.98,.075,'beton','flat',{seg:28});k.cyl(.4,H+.046,.24,r*.84,r*.84,.004,'see','flat',{seg:28});k.box(.36,H+.052,.22,.13,.003,.02,'seehell','flat',{b:0});
  for(let i=0;i<s;i++){const x=.42+i*.075;q.rohr([[x,H*.95,.4],[x+.09,H*.5,.55],[x+.16,.1,.76]],.026,'chimBand')}
  k.O();k.cyl(.3,0,.85,.24,.24,.02,'beton','flat',{seg:24,});k.cyl(.3,.02,.85,.21,.21,.004,'see','flat',{seg:24});q.haus(.7,.84,.26+.03*s,.15,.17,'wall1','turbineRoof',{f:1+s});q.trafo(1.0,.84)});
 W('wasserstoff',3,(k,q,s)=>{q.platte(1.18,.92,'concrete');const K=[[.86,.3,.17],[.5,.24,.16],[.16,.3,.15]].slice(0,s);for(const[x,z,r]of K)q.kugel(x,z,r,'weiss',.1);
  // Zellen: Reihe dicker Platten mit Kupferenden, zwei Rohre (Wasser rein, Gas raus)
  k.O();for(let i=0;i<4+2*s;i++){const x=.14+i*.07;k.box(x,.05,.7,.045,.17,.17,i%2?'gletscher':'steel','flat',{b:0})}k.box(.14+(3+2*s)*.035,.02,.7,(4+2*s)*.07+.04,.035,.21,'steelD','flat');k.box(.085,.05,.7,.025,.2,.2,'copper','flat',{b:0});k.box(.14+(4+2*s)*.07-.015,.05,.7,.025,.2,.2,'copper','flat',{b:0});
  q.rohr([[.14+(4+2*s)*.07,.16,.7],[.98,.16,.7],[.98,.16,.45],[.88,.16,.4]],.026,'gletscher');q.haus(1.0,.8,.18,.13,.18,'wall1','steelD',{f:2});if(s>1)q.kessel(.55,.5,.4,.05,'weiss')});
 W('waermespeicher',3,(k,q,s)=>{q.platte(1.24,.94);
  // altes Kohlewerk: Backstein, Schornstein mit Deckel und Efeu, davor gedaemmte Speicher mit Glutband
  q.schlot(.2,.2,1.05,.055,'chim',{zu:1,kopf:'steelD'});k.O();k.box(.36,.02,.36,.5,.46,.3,'brick','flat');k.box(.36,.48,.36,.55,.04,.35,'concrete','flat');for(let i=0;i<4;i++)q.f(.18+i*.12,.28,.514,.06,.12);
  k.O();for(const[x,y]of[[.14,.05],[.18,.14],[.13,.2],[.22,.06],[.52,.05]])k.ball(x,y,.52,.05,'leaf2','leaf',{s:[1,1,.4],seg:7});
  const S=[[.86,.34,.17,.56],[.98,.68,.15,.46],[.62,.72,.15,.42]].slice(0,s);for(const[x,z,r,h]of S){k.O();k.cyl(x,.02,z,r,r,h,'blech','flat',{seg:26});k.cyl(x,.02+h,z,r,r*.4,.07,'steelD','flat',{seg:26});for(const t of[.3,.6]){k.cyl(x,h*t,z,r+.008,r+.008,.055,an(q)?'fire3':'fire2','fire',{seg:26})}}
  function an(){return q.an}q.rohr([[.6,.3,.42],[.72,.3,.42]],.035,'copper');if(s<3)q.lumpen(.3,.8,.1,.06,.04,8,.03)});
 W('umspannwerk',1,(k,q)=>{q.platte(1.14,.92,'hof');q.portal(.26,.2,.42,.62);q.portal(.76,.2,.42,.62);q.portal(.26,.55,.42,.5);q.portal(.76,.55,.42,.5);k.O();for(const x of[.12,.26,.4,.62,.76,.9])k.beam([x,.5,.2],[x,.4,.55],.012,.012,'cable','flat');for(const x of[.2,.5,.8])q.trafo(x,.8);q.haus(1.0,.82,.15,.12,.16,'wall1','rotdach',{f:1});k.O();k.beam([.14,.1,.68],[.86,.1,.68],.03,.03,'copper','flat')});
 W('institut',3,(k,q,s)=>{q.platte(1.18,.9,'gehweg');
  // Sternwartenkuppel mit Spalt, heller Bau, Glasfront, Antennenschuessel
  k.O();k.box(.5,.02,.42,.5+.04*s,.26+.07*s,.3,'putz','flat');k.box(.5,.28+.07*s,.42,.55+.04*s,.035,.35,'weiss','flat');for(let r=0;r<(s>1?2:1);r++)for(let i=0;i<5;i++)q.f(.5+(i-2)*.105,.08+r*.18,.574,.065,.12);
  const y=.31+.07*s,r=.12+.02*s;k.O();k.cyl(.5,y,.42,r,r,.07,'weiss','flat',{seg:22});k.ball(.5,y+.07,.42,r,'kuppel','flat',{seg:20});k.O();k.beam([.5,y+.08,.42+r*.98],[.5,y+.07+r*.93,.42+r*.35],.045,.03,'dark','flat');
  if(s>1){q.haus(1.0,.5,.26,.26,.24,'glasD','weiss');for(let i=0;i<3;i++)q.f(.92+i*.08,.07,.634,.055,.14)}
  if(s>2){q.haus(.04,.5,.24,.26,.3,'putz','weiss',{f:2})}
  const dx=s>1?1.0:.98,dz=s>1?.5:.36,dy=s>1?.28:.02;k.O();k.cyl(dx,dy,dz,.03,.02,.12,'steelD','flat',{seg:8});k.cyl(dx,dy+.2,dz+.02,.03,.13,.05,'weiss','flat',{seg:18,rx:.9});k.beam([dx,dy+.2,dz+.02],[dx,dy+.27,dz+.13],.014,.014,'steelD','flat');
  for(const x of[.16,.84,.3,.7])q.busch(x,.82,.055,'leaf'+(x>.5?1:2))});
 W('bauplan',2,(k,q,s,b,an)=>{q.platte(1.26,.94,'hof');fab(k,'mine_E',-.1,.12,.21);fab(k,'kraftwerk_E',.5,.1,.215,{fill:4,glow:an?3:0});k.O();k.beam([.3,.05,.4],[.52,.05,.4],.12,.05,'rubber','flat');q.mund(.5+1.98*.215,2.78*.215+.02,.1+.62*.215);if(s>1){fab(k,'mine_E',-.1,.54,.19);k.O();k.beam([.28,.05,.8],[.42,.05,.8],.1,.05,'rubber','flat');q.haus(.6,.84,.26,.16,.2,'brick','turbineRoof',{f:3});q.haus(.96,.86,.16,.12,.14,'wall1','rotdach',{f:2})}else{q.haus(.2,.84,.14,.1,.12,'wall1','rotdach',{f:1});q.haus(.42,.86,.14,.1,.12,'wall3','roof2',{f:1})}});

 // ---------------- Kontinent
 const gischt=(k,x,z,r)=>{k.O();k.cyl(x,0,z,r,r,.004,'gischt','flat',{seg:12,b:0})};
 W('oel',3,(k,q,s)=>{q.platte(1.24,.94);
  // runde Tanks mit Treppe, dunkles Kesselhaus, Rohrbruecke zum Anleger vorn
  const T=[[.06,.3,.17],[.08,.68,.15],[.4,.2,.14]].slice(0,s);for(const[x,z,r]of T){q.tank(x,z,r,.2,'wall2','weiss');k.O();for(let i=0;i<5;i++)k.box(x-r*.7+i*r*.3,.03+i*.035,z+r*(.72+.06*(2-Math.abs(i-2))),.05,.02,.03,'steelD','flat',{b:0})}
  for(let i=0;i<s;i++)q.schlot(.62+i*.2,.2,1.1-i*.06,.05,'wall1',{band:'rotdach',kopf:'dark'});
  k.O();k.box(.8,.02,.44,.46+.05*s,.36+.04*s,.3,'turbine','flat');k.box(.8,.38+.04*s,.44,.5+.05*s,.035,.34,'roofBoiler','flat');for(let i=0;i<4;i++)q.f(.8+(i-1.5)*.12,.22,.594,.06,.12);q.f(.72,.05,.596,.1,.1,'fire3','fire1');q.tonne(.96,.74,.34,.16,.1);
  q.rohr([[.24,.1,.5],[.44,.1,.5],[.44,.1,.9],[.44,.1,1.06]],.035,'oel');q.rohr([[.44,.1,.62],[.6,.1,.62]],.03,'oel')});
 W('bohrinsel',3,(k,q,s,b,an)=>{const w=.62+.1*s,d=.5+.05*s;for(const x of[-1,1])for(const z of[-1,1]){gischt(k,.5+x*w*.4,.5+z*d*.38,.075);k.cyl(.5+x*w*.4,0,.5+z*d*.38,.05,.045,.36,'mineBody','flat',{seg:10})}k.O();for(const z of[-1,1]){k.beam([.5-w*.4,.05,.5+z*d*.38],[.5+w*.4,.32,.5+z*d*.38],.025,.025,'steel','flat');k.beam([.5+w*.4,.05,.5+z*d*.38],[.5-w*.4,.32,.5+z*d*.38],.025,.025,'steel','flat')}
  k.O();k.box(.5,.36,.5,w,.07,d,'steelD','flat');k.box(.5,.43,.5,w-.06,.01,d-.06,'concrete','flat',{b:0});
  const T=(x,z,h)=>{k.O();for(const a of[-1,1])for(const c of[-1,1])k.beam([x+a*.1,.43,z+c*.08],[x+a*.03,.43+h,z+c*.025],.028,.028,'rotdach','flat');for(const t of[.3,.62]){const v=.1-.07*t;k.beam([x-v,.43+h*t,z+v*.8],[x+v,.43+h*t,z+v*.8],.022,.022,'rotdach','flat')}k.box(x,.43+h,z,.09,.05,.08,'steelD','flat')};T(.44,.4,.85);if(s>2)T(.68,.38,.7);
  k.O();k.box(.5+w*.3,.43,.62,.2,.16,.16,'weiss','flat');k.box(.5+w*.3,.59,.62,.23,.02,.19,'chimBand','flat');for(let i=-1;i<2;i++)q.f(.5+w*.3+i*.06,.48,.704,.04,.06);if(s>1){k.O();k.cyl(.5-w*.36,.52,.68,.13,.13,.025,'platz','flat',{seg:18});k.box(.5-w*.36,.546,.68,.1,.003,.025,'weiss','flat',{b:0});k.cyl(.5-w*.36,.43,.68,.03,.03,.1,'steel','flat')}
  k.O();k.beam([.5+w*.44,.45,.4],[.5+w*.44+.16,.8,.34],.03,.03,'steelD','flat');k.ball(.5+w*.44+.17,.86,.34,.05,an?'fire3':'fire2','fire',{s:[.9,1.5,.9],seg:8})});
 W('algen',3,(k,q,s)=>{// ovale Becken mit Mittelsteg und Schaufelrad, stehende gruene Glasrohre
  const n=[2,3,3][s-1],w=[.86,.98,1.12][s-1];for(let j=0;j<n;j++){const z=.6+(j-(n-1)/2)*(n>2?.27:.34),h=.12;k.O();for(const[p,y,g]of[['beton',.035,0],[j%2?'alge2':'alge1',.036,.028]]){k.box(.44,0,z,w-h*2-.0,y,(h-g)*2,p,'flat',{b:0});for(const a of[-1,1])k.cyl(.44+a*(w/2-h),0,z,h-g,h-g,y,p,'flat',{seg:18,b:0})}k.box(.44,.03,z,w-h*2-.04,.04,.025,'beton','flat');k.O();k.cyl(.44-w*.22,.06,z+.05,.045,.045,.05,'steel','flat',{rx:Math.PI/2,seg:8});if(j<n-1||n==2)k.box(.44+w*.2,.037,z-.05,.14,.002,.02,'alge1','flat',{b:0})}
  k.O();const m=4+2*s;for(let i=0;i<m;i++){const x=.44+(i-(m-1)/2)*.125;k.cyl(x,.02,.1,.042,.042,.3,'alge2','flat',{seg:12});k.cyl(x,.32,.1,.045,.045,.03,'chimBand','flat',{seg:12});k.cyl(x,.0,.1,.045,.045,.03,'steelD','flat',{seg:12})}k.beam([.44-m*.06,.35,.1],[.44+m*.06,.35,.1],.025,.025,'steel','flat');if(s>1)q.haus(1.02,.98,.18,.1,.13,'wall1','glasdach',{f:2})});
 W('gezeiten',3,(k,q,s)=>{const w=[.98,1.12,1.24][s-1],n=2+s;// Sperrmauer mit Toren, davor schaeumt das Wasser aus den Turbinen
  k.O();for(let i=0;i<=n;i++){const x=.5-w/2+i*w/n;k.box(x,0,.5,.075,.4,.34,'beton','flat');k.box(x,.4,.5,.095,.03,.37,'chimBand','flat')}k.O();k.box(.5,.3,.42,w,.07,.14,'concrete','flat');k.box(.5,.372,.42,w,.006,.06,'asphalt','flat',{b:0});
  for(let i=0;i<n;i++){const x=.5-w/2+(i+.5)*w/n,o=i%2?.1:.17;k.O();k.box(x,o,.52,w/n-.08,.18,.04,i%2?'turbineRoof':'turbine','flat');k.cyl(x,.07,.6,.06,.06,.05,'steel','flat',{rx:Math.PI/2,seg:12});k.beam([x-.045,.07,.632],[x+.045,.07,.632],.022,.01,'dark','flat');k.beam([x,.02,.632],[x,.13,.632],.022,.01,'dark','flat');k.ball(x,.0,.74,.06,'gischt','flat',{s:[1,.35,.9],seg:9});k.ball(x+.03,.0,.85,.035,'gischt','flat',{s:[1.2,.3,.7],seg:8})}
  q.haus(.5+w*.36,.4,.2,.17,.62,'wall1','turbineRoof',{});for(let i=-1;i<2;i++)q.f(.5+w*.36+i*.055,.48,.49,.035,.07)});
 W('aufwind',3,(k,q,s)=>{const R=[.5,.55,.6][s-1],h=[1.2,1.42,1.6][s-1],z=.52;// flaches rundes Glasdach, aussen offen, in der Mitte der hohe Schlot
  k.O();k.cyl(.5,0,z,R*.97,R*.97,.012,'dark','flat',{seg:30});for(let i=0;i<20;i++){const a=i*Math.PI/10;k.box(.5+Math.cos(a)*R*.97,0,z+Math.sin(a)*R*.97*.98,.02,.07,.02,'steel','flat',{b:0})}k.O();const N=20;for(let i=0;i<N;i++)for(let r=0;r<3;r++){const P=(a,t)=>[.5+Math.cos(a)*R*t,.07+(1-t)*.17,z+Math.sin(a)*R*t],a=i*2*Math.PI/N,b=(i+(i%2?1:.86))*2*Math.PI/N,t0=[.14,.5,.76][r],t1=[.5,.76,1][r];k.part();k.quad(P(a,t0),P(b,t0),P(b,t1),P(a,t1),r==1?'glasdach2':'glasdach','flat',{same:1})}
  k.O();k.cyl(.5,.16,z,.13,.075,.14,'beton','flat',{seg:20});k.cyl(.5,.2,z,.075,.065,h-.2,'beton','flat',{seg:18});for(const t of[.45,.72])k.cyl(.5,h*t,z,.077,.077,.025,'steel','flat',{seg:18});k.cyl(.5,h,z,.08,.08,.04,'chimBand','flat',{seg:18});k.cyl(.5,h+.041,z,.06,.06,.004,'dark','flat',{seg:14});q.f(.5,.09,z+R+.0,.09,.07);if(s>1)q.haus(1.02,.98,.14,.09,.1,'wall1','rotdach',{f:1})});
 W('drachen',3,(k,q,s,b)=>{// Winde am Boden, Seil, Lenkdrachen fliegt eine liegende Acht
  const S=[[.5,.6,1.75,0],[.2,.82,1.35,2],[.8,.86,1.45,1]].slice(0,s);for(const[x,z,h,ph]of S){const a=(b+ph)/4*2*Math.PI,dx=Math.sin(a)*.13+.1*(x<.4?-1:x>.7?1:.9),dy=Math.sin(2*a)*.07,X=x+dx,Y=h+dy,t=Math.cos(a)*.35;k.O();k.cyl(x,0,z,.1,.1,.02,'platz','flat',{seg:14,b:0});k.box(x,.02,z,.13,.07,.11,'mineBody','flat');k.cyl(x,.12,z,.05,.05,.13,'steelD','flat',{rz:Math.PI/2,seg:12});for(const v of[-1,1])k.cyl(x+v*.065,.12,z,.065,.065,.015,'steel','flat',{rz:Math.PI/2,seg:12});
   k.O();k.beam([x,.14,z],[X,Y-.1,z],.011,.011,'steelD','flat');for(const v of[-1,1])k.beam([X,Y-.1,z],[X+v*.12,Y+v*t*.12,z],.008,.008,'steelD','flat');
   k.O();let p=null;for(let i=0;i<=6;i++){const u=(i-3)/3,c=[X+u*.2,Y+.08*(1-u*u)*1.6+u*t*.2,z];if(p){k.part();k.beam(p,c,(.1-.035*Math.abs(u)),.05,(i==3||i==4)?'segel2':'segel1','flat',{same:1})}p=c}}
  q.haus(.5,.96,.16,.09,.09,'wall1','rotdach')},{geoFrames:4,dunkel:1});
 W('blitz',3,(k,q,s,b,an)=>{q.platte(1.06,.86,'hof');const M=[[.42,.36,1.62],[.14,.5,1.3],[.74,.44,1.42]].slice(0,s);
  for(const[x,z,h]of M){k.O();k.cyl(x,.013,z,.15,.15,.012,'copper','flat',{seg:20});k.cyl(x,.02,z,.1,.09,.05,'beton','flat',{seg:16});for(let i=0;i<3;i++)k.cyl(x,.08+i*.065,z,.062,.062,.035,'insul','flat',{seg:14});k.cyl(x,.27,z,.035,.014,h-.27,'steel','flat',{seg:10});for(const t of[.45,.7])k.cyl(x,h*t,z,.06,.06,.02,'copper','flat',{seg:12});k.O();for(let i=0;i<6;i++){const a=i*Math.PI/3+.3;k.beam([x,h-.03,z],[x+Math.cos(a)*.1,h+.05,z+Math.sin(a)*.08],.016,.016,'steel','flat')}k.beam([x,h-.1,z],[x,h+.14,z],.018,.018,an?'serverlicht':'weiss',an?'win':'flat')}
  // Stossspeicher
  k.O();for(let i=0;i<2+s;i++){const x=.2+i*.17;k.cyl(x,.02,.8,.062,.062,.15,'trafo','flat',{seg:14});k.cyl(x,.17,.8,.03,.03,.05,'insul','flat',{seg:10})}k.beam([.2,.235,.8],[.2+(1+s)*.17,.235,.8],.022,.022,'copper','flat');k.beam([.42,.08,.4],[.42,.08,.78],.03,.03,'copper','flat')});
 // ---------------- Planet
 W('meereswaerme',3,(k,q,s)=>{const r=.36+.04*s;// runde schwimmende Plattform, dickes Kaltwasserrohr taucht vorn ab, warme und kalte Seite
  k.O();k.cyl(.5,0,.46,r+.05,r+.05,.004,'gischt','flat',{seg:26,b:0});k.cyl(.5,0,.46,r,r+.02,.12,'mineBody','flat',{seg:26});k.cyl(.5,.12,.46,r+.02,r+.02,.03,'concrete','flat',{seg:26});
  k.O();for(let i=0;i<1+s;i++)k.cyl(.5+(i-s/2)*.17,.15,.34,.075,.075,.34,i%2?'weiss':'blech','flat',{seg:16}),k.ball(.5+(i-s/2)*.17,.49,.34,.074,i%2?'weiss':'blech','flat',{s:[1,.5,1],seg:14});
  q.rohr([[.5-r*.75,.26,.5],[.5-r*.75,.42,.36],[.5-.05,.42,.42]],.04,'rotdach');q.rohr([[.5+.1,.3,.44],[.5+r*.35,.3,.6],[.5+r*.35,.2,.46+r*.98],[.5+r*.35,-.05,.46+r*1.28]],.062,'see');gischt(k,.5+r*.35,.46+r*1.36,.08);
  k.O();k.box(.42,.15,.62,.24,.13,.13,'wall1','flat');k.box(.42,.28,.62,.27,.025,.16,'turbineRoof','flat');for(let i=-1;i<2;i++)q.f(.42+i*.07,.19,.688,.04,.06)});
 W('polarlicht',3,(k,q,s,b,an)=>{// Kranz hoher Masten, dazwischen ein Kupfernetz wie ein Schleier, in der Mitte der Sammler
  const n=[5,6,7][s-1],R=[.42,.48,.54][s-1],h=[.9,1.08,1.22][s-1],z=.54,P=[];for(let i=0;i<n;i++){const a=Math.PI/2+.45+i*2*Math.PI/n;P.push([.5+Math.cos(a)*R,z+Math.sin(a)*R*.85])}
  P.sort((a,b)=>a[1]-b[1]);k.O();k.cyl(.5,0,z,.15,.13,.05,'beton','flat',{seg:18});k.cyl(.5,.05,z,.09,.09,.16,'copper','flat',{seg:16});k.ball(.5,.25,z,.085,an?'nordlicht':'kuppel',an?'win':'flat',{seg:16});
  for(const[x,y]of P){k.O();k.cyl(x,0,y,.045,.045,.03,'beton','flat',{seg:10});k.cyl(x,.02,y,.026,.014,h,'steel','flat',{seg:8});k.ball(x,h+.04,y,.035,an?'nordlicht':'insul',an?'win':'flat',{seg:8});k.beam([x,h-.02,y],[.5,.32,z],.012,.012,'copper','flat');}
  k.O();for(let i=0;i<n;i++)for(let j=i+1;j<n;j++){const d=Math.hypot(P[i][0]-P[j][0],(P[i][1]-P[j][1])/.85);if(d<2*R*Math.sin(Math.PI/n)*1.05){k.beam([P[i][0],h-.05,P[i][1]],[P[j][0],h-.05,P[j][1]],.012,.012,'copper','flat');for(const u of[.5])k.beam([P[i][0]*(1-u)+.5*u,(h-.02)*(1-u)+.32*u,P[i][1]*(1-u)+z*u],[P[j][0]*(1-u)+.5*u,(h-.02)*(1-u)+.32*u,P[j][1]*(1-u)+z*u],.01,.01,'copper','flat')}}});
 W('fusion',3,(k,q,s,b,an)=>{q.platte(1.28,.98,'concrete');// der Ring liegt offen: dicker Reifen mit Spulen, Glut im Spalt
  const R=.2+.035*s,x=.44,z=.4,y=.3;k.O();k.cyl(x,.02,z,R+.13,R+.1,.14,'wall2','flat',{seg:28});const N=27;for(let i=0;i<N;i++){const a=i*2*Math.PI/N,c=(i+1)*2*Math.PI/N,f=i%3==0;k.part();k.beam([x+Math.cos(a)*R,y,z+Math.sin(a)*R],[x+Math.cos(c)*R,y,z+Math.sin(c)*R],f?.2:.15,f?.2:.15,f?'copper':'blech','flat',{round:1,same:i>0})}
  k.O();k.cyl(x,.1,z,.09,.07,.42,'steel','flat',{seg:16});k.cyl(x,.52,z,.1,.1,.035,'chimBand','flat',{seg:16});k.cyl(x,.17,z,R-.09,R-.09,.004,an?'fire3':'fire2',an?'fire':'fire',{seg:22});
  for(let i=0;i<s;i++)q.kessel(.98,.2+i*.14,.24,.055,'weiss');q.tonne(.86,.78,.46,.2,.16,'wall1','turbineRoof');for(let i=0;i<5;i++)q.f(.86+(i-2)*.085,.08,.884,.045,.08);
  // Kondensatoren fuer den Zuendstoss
  k.O();for(let i=0;i<3+s;i++)k.box(.02+i*.085,.02,.84,.06,.15,.13,'trafo','flat');k.beam([-.0,.185,.84],[.02+(2+s)*.085,.185,.84],.022,.022,'copper','flat')});
 const turm=(k,h)=>{k.O();for(const a of[-1,1])for(const c of[-1,1])k.beam([.8+a*.06,.03,.44+c*.05],[.8+a*.06,h,.44+c*.05],.026,.026,'rotdach','flat');for(let t=.12;t<h-.05;t+=.2){k.beam([.74,t,.49],[.86,t+.16,.49],.018,.018,'rotdach','flat');k.beam([.74,t+.18,.49],[.86,t+.18,.49],.02,.02,'steelD','flat')}k.box(.8,h,.44,.16,.04,.14,'steelD','flat')};
 W('raumhafen',1,(k,q)=>{q.platte(1.28,.98,'concrete');k.O();k.cyl(.5,.012,.54,.26,.26,.03,'beton','flat',{seg:24});k.cyl(.5,.042,.54,.15,.15,.004,'dark','flat',{seg:20});k.beam([.5,.045,.6],[.5,.03,1.0],.13,.012,'asphalt','flat');turm(k,1.35);for(const y of[.62,1.02])k.beam([.76,y,.46],[.62,y,.5],.035,.03,'steelD','flat');q.kugel(.02,.3,.12,'weiss',.08);q.kugel(.0,.58,.1,'weiss',.08);q.rohr([[.1,.06,.44],[.3,.06,.5]],.03,'gletscher');q.haus(.98,.84,.3,.2,.22,'putz','weiss',{f:4});k.O();k.box(.1,.02,.86,.26,.3,.18,'wall2','flat');k.box(.1,.32,.86,.29,.03,.21,'turbineRoof','flat');k.box(.1,.02,.952,.14,.24,.01,'steelD','flat')});
 W('empfang',3,(k,q,s,b,an)=>{// riesiges ovales Netz flach auf Stelzen, darunter Gras, Sammelschiene zum Haus
  const Rx=[.46,.54,.6][s-1],Rz=[.36,.41,.45][s-1],z=.46,st=.125;k.O();for(let i=-6;i<=6;i++)for(let j=-5;j<=5;j++){const x=i*st,y=j*.12;if((x/Rx)**2+(y/Rz)**2>.93)continue;k.part();k.quad([.5+x-.048,.17,z+y-.04],[.5+x+.048,.17,z+y-.04],[.5+x+.048,.11,z+y+.04],[.5+x-.048,.11,z+y+.04],'concrete','flat',{same:1});}
  k.O();const N=26;for(let i=0;i<N;i++){const a=i*2*Math.PI/N,c=(i+1)*2*Math.PI/N;k.part();k.beam([.5+Math.cos(a)*Rx*1.03,.15,z+Math.sin(a)*Rz*1.05],[.5+Math.cos(c)*Rx*1.03,.15,z+Math.sin(c)*Rz*1.05],.03,.025,'copper','flat',{same:i>0});if(i%2)k.box(.5+Math.cos(a)*Rx*1.03,0,z+Math.sin(a)*Rz*1.05,.022,.15,.022,'steelD','flat',{b:0})}
  for(const[a,c]of[[-.7,-.75],[.7,-.75],[-.7,.75],[.7,.75]]){k.O();k.cyl(.5+a*Rx,.0,z+c*Rz,.018,.018,.27,'weiss','flat',{seg:8});k.ball(.5+a*Rx,.29,z+c*Rz,.024,an?'serverlicht':'rotdach',an?'win':'flat',{seg:8})}q.haus(.92,.92,.2,.12,.14,'wall1','rotdach',{f:2})});
 const rak=(flug)=>(k,q,b,an)=>{// stehend passt sie auf die Startplatte des raumhafens; im Flug flackert die Flamme in 4 Bildern
  const y=flug?.6:.1;k.O();k.cyl(.5,y,.54,.075,.075,.78,'schnee','flat',{seg:18});k.cyl(.5,y+.78,.54,.075,.045,.12,'schnee','flat',{seg:18});k.cyl(.5,y+.9,.54,.045,.004,.12,'rotdach','flat',{seg:18});k.cyl(.5,y+.5,.54,.078,.078,.05,'steelD','flat',{seg:18});for(const s of[-1,1]){k.cyl(.5+s*.1,y,.55,.042,.042,.46,'schnee','flat',{seg:12});k.cyl(.5+s*.1,y+.46,.55,.042,.004,.09,'rotdach','flat',{seg:12})}k.cyl(.5,y-.05,.54,.06,.04,.05,'dark','flat',{seg:12});
  if(!flug)return;const l=[.34,.44,.38,.5][b],w=[.075,.065,.08,.068][b];k.O();k.cyl(.5,y-.05-l,.54,.008,w,l,'fire3','fire',{seg:10});for(const s of[-1,1])k.cyl(.5+s*.1,y-l*.6,.56,.006,w*.65,l*.6,'fire2','fire',{seg:8})};E('rakete',rak(1),{geoFrames:4,noShadow:1});E('rakete_steht',rak(0),{noShadow:1});
 E('satellit',(k,q)=>{const y=.5,z=.5;k.O();k.box(.5,y,z,.13,.17,.12,'schwefel2','flat');k.box(.5,y+.17,z,.09,.03,.09,'steel','flat');for(const s of[-1,1]){k.O();k.beam([.5+s*.06,y+.09,z],[.5+s*.18,y+.09,z],.022,.022,'steel','flat');for(let i=0;i<2;i++){const x=.5+s*(.27+i*.17);k.part();k.quad([x-.075,y+.2,z-.06],[x+.075,y+.2,z-.06],[x+.075,y-.0,z+.06],[x-.075,y-.0,z+.06],i?'solar':'solar2','flat',{});k.beam([x-.075,y+.1,z+.012],[x+.075,y+.1,z+.012],.012,.012,'chimBand','flat')}}k.O();k.cyl(.5,y-.1,z+.05,.03,.1,.05,'weiss','flat',{seg:16,rx:Math.PI});k.beam([.5,y-.02,z+.05],[.5,y-.17,z+.05],.014,.014,'steelD','flat')},{noShadow:1});
 for(const b of L.filter(b=>/_\d$/.test(b.name))){const id=b.name.replace(/_\d$/,'');if(b.name!=id+'_'+(SYM[id]||2)||id=='wasser_quer')continue;L.push({name:'symbol_'+id,w:1,d:1,h:2.4,noShadow:1,layers:[],base:{lit:0},build:(k,v)=>k.at(.12,0,.1,0,()=>b.build(k,v,0),['empfang','umspannwerk','polarlicht'].includes(id)?1:.84)})}
 orte(L);gruben(E);E('land_mast',(k)=>mast(k,.5,.6,.9),{});
 return L}
// ---------------- Orte
const KL={wiese:{w:['wall1','wall3','putz','wall2'],r:['rotdach','roof1','roof2','roof1'],g:'gehweg'},wueste:{w:['sandputz','sandputz2','putz2','wall3'],r:['sandputz2','putz2','sandputz','chim'],g:'sandweg',flach:1},bergland:{w:['putz','bohle1','wall2','bohle2'],r:['roof3','roofBoiler','bohle2','roof2'],g:'gehweg',steil:1},kueste:{w:['weiss','putz','weiss','wall1'],r:['turbineRoof','kuppel','rotdach','turbineRoof'],g:'gehweg'},eis:{w:['wall2','rotdach','trafo','wall1'],r:['schnee','schnee','schnee','schnee'],g:'eisweg',steil:1}};
function orte(L){for(const kl in KL)for(let s=1;s<=5;s++){const n=`ort_${kl}_${s}`;L.push({name:n,w:3,d:3,h:2.4,base:{lit:0},layers:[[n+'_licht',{lit:1}]],build:(k,v)=>ort(k,werkzeug(k,n,v),kl,s)})}
 L.push({name:'heimat',w:3,d:3,h:2.4,base:{lit:0},layers:[['heimat_licht',{lit:1}]],build:(k,v)=>heimat(k,werkzeug(k,'heimat',v),v.lit)})}
function ort(k,q,kl,s){const C=KL[kl],R=[.62,.86,1.08,1.28,1.46][s-1],sd={wiese:3,wueste:11,bergland:23,kueste:37,eis:51}[kl]+s*7;k.seed(sd);
 const nx=11,nz=9,X=i=>1.5+(i-5)*.262,Z=j=>1.56+(j-4)*.3,in_=(x,z)=>Math.hypot((x-1.5),(z-1.56)*1.02)/R+(vn(x*1.7+sd,z*1.7)-.5)*.7;
 // Boden: Wege als Raster unter den Haeusern, Rand unregelmaessig
 k.O();const drin=[];for(let j=0;j<nz;j++)for(let i=0;i<nx;i++)if(in_(X(i),Z(j))<.98)drin.push([i,j]);
 for(const[i,j]of drin){const d=in_(X(i),Z(j));if(d<.55)k.box(X(i),0,Z(j),.275,.012,.312,C.g,'flat',{b:0});else if(d<.86)for(let a=0;a<3;a++){k.part();k.cyl(X(i)+k.rr(-.08,.08),0,Z(j)+k.rr(-.09,.09),.12,.11,.0118,C.g,'flat',{seg:9,b:0,same:1})}}k.O();for(const[i,j]of drin){if(in_(X(i),Z(j))>.86)continue;if(j%3==1)k.box(X(i),.012,Z(j)+.15,.275,.006,.075,'asphalt','flat',{b:0});if(i%4==1)k.box(X(i)+.131,.012,Z(j),.07,.006,.312,'asphalt','flat',{b:0})}
 const mitte=[5,4];
 for(const[i,j]of drin){const x=X(i)-(i%4==1?.03:i%4==2?-.03:0),z=Z(j)-(j%3==1?.03:0),d=in_(X(i),Z(j)),a=k.rr(0,1),w=C.w[Math.floor(k.rr(0,4))],r=C.r[Math.floor(k.rr(0,4))];
  if(i==5&&j==4){wahrzeichen(k,q,kl,s,X(i),Z(j)-.02);continue}
  if(Math.abs(i-5)<=1&&j==5&&s>1){if(i==5){k.O();k.cyl(X(i),.012,Z(j),.07,.07,.03,'concrete','flat',{seg:14});k.cyl(X(i),.043,Z(j),.05,.05,.003,'see','flat',{seg:12})}else baum(k,q,kl,X(i),Z(j)+.02,.8,i);continue}
  if(a<.13+.12*(d>.7)){baum(k,q,kl,x-.03,z,k.rr(.7,1),i+j);if(a<.08)baum(k,q,kl,x+.07,z+.07,.65,i);continue}
  const hoch=(1-d)*[.2,.45,.85,1.3,1.9][s-1]*k.rr(.5,1.25);
  if(hoch>.62){const h=Math.min(1.15,.26+hoch*.42),b=.2,t=.19;k.O();const ww=kl=='wueste'?w:['wall2','wall1','putz','blech'][Math.floor(k.rr(0,4))];k.box(x,.01,z,b,h,t,ww,'flat');k.box(x,.01+h,z,b+.02,.03,t+.02,kl=='eis'?'schnee':['gehweg','concrete','wall2','roof3'][Math.floor(k.rr(0,4))],'flat');if(hoch>1.1)k.box(x+.03,.04+h,z-.02,.08,.07,.08,ww,'flat');for(let y=.07;y<h-.06;y+=.13)for(const o of[-1,0,1])if(k.rr(0,1)<.78)q.f(x+o*.062,y,z+t/2+.004,.036,.07)}
  else{const h=C.flach?k.rr(.11,.22):k.rr(.09,.17),b=k.rr(.16,.205),t=k.rr(.13,.165),dr=k.rr(0,1)<.45;k.O();if(C.flach){k.box(x,.01,z,b,h,t,w,'flat');k.box(x,.01+h,z,b+.012,.022,t+.012,w=='sandputz'?'putz':'sandputz2','flat');k.box(x,.034+h,z,b-.05,.004,t-.05,r,'flat',{b:0});if(k.rr(0,1)<.25)k.box(x+.03,.03+h,z-.02,.07,.07,.07,w,'flat')}else dach(k,x,.01,z,b,t,h,dr,w,r,C.steil?1.15:.75);q.f(x-.04,.045,z+t/2+.005,.036,.07);q.f(x+.04,.045,z+t/2+.005,.036,.07)}}
 // Umland
 k.seed(sd+90);for(let i=0;i<10+s*4;i++){const a=k.rr(0,6.28),d=R*k.rr(1.0,1.22),x=1.5+Math.cos(a)*d,z=1.56+Math.sin(a)*d*.95;if(x<.06||x>2.94||z<.12||z>2.95||in_(x,z)<1.02)continue;baum(k,q,kl,x,z,k.rr(.7,1.05),i)}
 if(s>1&&s<5||kl=='wueste')for(let i=0;i<(s>3?2:3);i++){const a=.5+i*2.2+sd,x=1.5+Math.cos(a)*(R+.12),z=1.56+Math.sin(a)*(R+.05);if(x<.25||x>2.75||z<.25||z>2.8||kl=='eis'||kl=='bergland'&&i)continue;k.O();for(let j=0;j<4;j++)k.box(x,0,z+(j-1.5)*.062,.32,.008,.05,(kl=='wueste'?['duerr2','leaf3']:['leaf3','duerr1'])[j%2],'flat',{b:0})}}
function dach(k,x,y,z,b,t,h,dr,w,r,st){k.box(x,y,z,b,h,t,w,'flat');const W=(dr?b:t)/2+.018,L=(dr?t:b)/2+.018,H=W*2*st*.62,y1=y+h;k.part();const P=(a,yy,l)=>dr?[x+a,yy,z+l]:[x+l,yy,z+a];for(const s of[-1,1]){k.part();k.quad(P(s*W,y1-.012,-L),P(s*W,y1-.012,L),P(0,y1+H,L),P(0,y1+H,-L),r,'flat')}
 // Giebel
 const e=L-.02;for(const s of[-1,1]){const g=[P(-W+.02,y1,s*e),P(W-.02,y1,s*e),P(0,y1+H-.01,s*e)];const m=[(g[0][0]+g[1][0])/2,g[0][1],(g[0][2]+g[1][2])/2];k.beam(m,[g[2][0],g[2][1],g[2][2]],dr?b*.5:.012,dr?.012:t*.5,w,'flat')}}
function baum(k,q,kl,x,z,s,i){if(kl=='wueste')q.palme(x-.02,z,s*.95);else if(kl=='bergland')q.nadel(x,z,s*.95,i);else if(kl=='eis')q.nadel(x,z,s*.9,i,1);else q.laub(x,z,s*.85,i)}
function wahrzeichen(k,q,kl,s,x,z){const g=.85+.13*s;k.O();
 if(kl=='wiese'){k.box(x,.01,z-.03,.17*g,.17*g,.15*g,'putz','flat');dach(k,x,.01,z-.03,.17*g,.2*g,.17*g,true,'putz','rotdach',1);k.O();k.box(x,.01,z+.09,.095,.42*g,.095,'putz','flat');k.cyl(x,.01+.42*g,z+.09,.085,.006,.24*g,'turbineRoof','flat',{seg:4});q.f(x,.3*g,z+.14,.04,.07)}
 else if(kl=='wueste'){k.box(x,.01,z,.24*g,.2*g,.2*g,'putz','flat');k.cyl(x,.01+.2*g,z,.085*g,.085*g,.05,'putz2','flat',{seg:18});k.ball(x,.06+.2*g,z,.088*g,'kuppel','flat',{seg:16});q.f(x-.05,.05,z+.1*g+.004,.04,.09);q.f(x+.05,.05,z+.1*g+.004,.04,.09);k.O();k.cyl(x+.15*g,.01,z+.03,.035,.028,.5*g,'putz','flat',{seg:12});k.ball(x+.15*g,.02+.5*g,z+.03,.035,'kuppel','flat')}
 else if(kl=='bergland'){dach(k,x,.01,z-.02,.17*g,.2*g,.18*g,true,'bohle2','roof2',1.3);k.O();k.box(x,.01,z+.1,.09,.36*g,.09,'putz','flat');k.cyl(x,.01+.36*g,z+.1,.08,.004,.36*g,'roof2','flat',{seg:4});q.f(x,.25*g,z+.15,.04,.07)}
 else if(kl=='kueste'){k.cyl(x,.01,z,.075,.05,.6*g,'weiss','flat',{seg:16});for(const t of[.18,.5])k.cyl(x,.6*g*t,z,.077-.02*t,.074-.02*t,.09*g,'rotdach','flat',{seg:16});k.cyl(x,.01+.6*g,z,.07,.07,.02,'steelD','flat',{seg:14});q.f(x,.03+.6*g,z+.03,.07,.09);k.cyl(x,.12+.6*g,z,.055,.005,.08,'rotdach','flat',{seg:14});q.haus(x+.12,z+.04,.1,.12,.1,'weiss','turbineRoof')}
 else{k.ball(x,.02,z,.15*g,'weiss','flat',{s:[1,.95,1],seg:18});k.O();for(let i=-1;i<2;i++)q.f(x+i*.06,.06,z+.135*g+.01,.04,.08);k.O();k.cyl(x+.17,.01,z+.05,.02,.014,.5*g,'rotdach','flat',{seg:8});k.box(x+.17,.4*g,z+.05,.03,.05,.03,'weiss','flat')}}
function heimat(k,q,an){
 // die eigene Region: Kohlefeld mit Mine, Baender ins Kraftwerk, Labor, Gehilfe, erste Stadt daneben
 k.O();k.box(1.36,0,1.02,2.36,.014,1.44,'platz','flat',{b:0});k.box(1.36,0,1.02,2.5,.0135,1.2,'platz','flat',{b:0,same:1});k.box(1.3,0,1.02,2.1,.013,1.56,'platz','flat',{b:0,same:1});
 k.seed(4);for(let i=0;i<46;i++){k.O();k.lump(k.rr(.06,1.0),.03,k.rr(.3,1.9),k.rr(.025,.055))}
 const g=.27;fab(k,'mine_E',.16,.36,g);fab(k,'mine_E',.16,1.0,g);fab(k,'kohlemuehle_E',.86,1.0,g*.98,{fill:3});fab(k,'kraftwerk2_E',1.54,.3,g*1.02,{kohle:4,staub:3,glut:an?3:0,brenner:an?3:0});
 for(const[a,b,z]of[[.7,1.54,.78],[.7,.86,1.42],[1.38,1.54,1.42]]){k.O();k.beam([a,.055,z-.02],[b,.055,z-.02],.2,.07,'rail','flat');k.beam([a,.1,z-.02],[b,.1,z-.02],.13,.012,'rubber','flat');for(let x=a+.05;x<b;x+=.1)k.lump(x,.11,z-.02,.034)}
 q.mund(1.54+2.98*g*1.02,2.95*g,.3+.62*g);q.mund(1.54+3.4*g*1.02,2.95*g,.3+.95*g);
 // kleine Stadt vorn rechts, Masten dorthin
 k.O();k.box(2.02,0,2.3,1.5,.012,.86,'gehweg','flat',{b:0});k.box(2.02,.012,2.34,1.5,.006,.09,'asphalt','flat',{b:0});k.seed(12);for(let j=0;j<2;j++)for(let i=0;i<6;i++){const x=1.4+i*.25,z=j?2.6:2.08;if(j==0&&i==2){wahrzeichen(k,q,'wiese',3,x,z);continue}k.O();const h=k.rr(.12,.2);dach(k,x,.01,z,.19,.16,h,i%2==0,KL.wiese.w[(i+j)%4],KL.wiese.r[(i*3+j)%4],.75);for(const o of[-.045,.045])q.f(x+o,.05,z+.085,.036,.07)}
 // Labor mit Kuppel vorn links
 q.haus(.62,2.26,.5,.32,.26,'putz','weiss',{f:4});k.O();k.ball(.72,.3,2.24,.13,'kuppel','flat',{seg:18});mast(k,.98,2.0,.75);mast(k,2.76,1.86,.75);
 for(const[x,z,p]of[[.2,2.4,0],[.12,2.62,1],[1.1,2.74,2],[2.9,2.72,0],[2.88,.4,1],[.3,2.78,2]])q.laub(x,z,1,p)}
export function mast(k,x,z,h){k.O();for(const s of[-1,1])k.beam([x+s*.075,0,z],[x+s*.012,h,z],.024,.024,'steel','flat');for(const t of[.2,.42])k.beam([x-.075+.06*t,h*t,z],[x+.06-.05*t,h*(t+.18),z],.018,.018,'steel','flat');for(const[t,w]of[[.7,.17],[.9,.12]]){k.beam([x-w,h*t,z],[x+w,h*t,z],.026,.026,'steel','flat');for(const s of[-1,1])k.cyl(x+s*w,h*t-.075,z,.018,.018,.07,'insul','flat',{seg:8})}}
// ---------------- Landschaft
function landschaft(E){
 for(let i=0;i<8;i++)E(`land_wald_${i}`,(k,q)=>{k.seed(20+i*7);const P=[];for(let t=0;t<90&&P.length<9+i%3;t++){const x=k.rr(.02,.98),z=k.rr(.12,.98);if(P.every(p=>Math.hypot(p[0]-x,(p[1]-z)*1.1)>.215))P.push([x,z])}P.sort((a,b)=>a[1]-b[1]).forEach(([x,z],j)=>i<4?q.laub(x,z,k.rr(1.05,1.4),j+i):q.nadel(x,z,k.rr(1.05,1.45),j+i))});
 for(let i=0;i<6;i++)E(`land_huegel_${i}`,(k,q)=>{const G=[[.34,.42,.46,.26],[.76,.66,.4,.2],[.45,.88,.32,.11]].slice(0,2+i%2).map((g,j)=>[g[0]+(hs(i,j)-.5)*.2,g[1]+(hs(i,j+5)-.5)*.14,g[2],g[3]*(.8+.5*hs(i,j+9))]);q.feld(-.25,-.12,1.25,1.15,36,28,(x,z)=>Math.max(...G.map(g=>{const d=Math.hypot(x-g[0],(z-g[1])*1.15)/g[2];return d<1?g[3]*(1-d*d)**1.3:0})),(x,y,z)=>vn(x*7+i*5,z*7)>.62?'grasmatte':'huegelgruen');k.seed(60+i);for(let j=0;j<3;j++)q.busch(k.rr(.1,.9),k.rr(.8,.98),k.rr(.035,.05),'leaf'+(1+j))});
 for(let i=0;i<8;i++)E(`land_berg_${i}`,(k,q)=>{const sn=i>3,H=[.85,1.0,.75,.95,1.1,1.25,.95,1.15][i],a=.42+(hs(i,1)-.5)*.2,c=.45+(hs(i,2)-.5)*.12;const G=[[a,c,.6,H],[a+(i%2?.36:-.3),c+.18,.4,H*.6],[a+(i%2?-.32:.36),c+.26,.34,H*.42]];
   q.feld(-.15,-.15,1.15,1.08,26,24,(x,z)=>{const h=Math.max(...G.map((g,j)=>{const wx=x+(vn(x*5+i*3,z*5)-.5)*.16,wz=z+(vn(x*5+9,z*5+i*3)-.5)*.16;const an=Math.atan2(wz-g[1],wx-g[0]);const d=Math.hypot(wx-g[0],(wz-g[1])*1.1)/g[2]*(1+.16*Math.sin(an*3+i*2+j)+.08*Math.sin(an*7+i));return g[3]*Math.max(0,1-d)**1.12}));return h*(.92+.16*vn(x*13,z*13))},(x,y,z,st)=>{const n=vn(x*9+i,z*9);return sn&&y>H*(.36+.3*(n-.5))?(st>.24&&n>.7?'bergfels':'schnee'):y<.12&&n>.5?'berggras2':n>.72?'bergfels2':'bergfels'})});
 for(let i=0;i<4;i++)E(`land_duene_${i}`,(k,q)=>{const G=[[.4,.34,.42,.2],[.62,.7,.4,.17],[.2,.86,.28,.1]].slice(0,2+i%2).map((g,j)=>[g[0]+(hs(i,j+20)-.5)*.3,g[1]+(hs(i,j+25)-.5)*.1,g[2],g[3]*(.85+.4*hs(i,j))]);
   // Kamm geschwungen, Luvseite flach, Leeseite steil
   q.feld(-.1,-.02,1.1,1.05,34,28,(x,z)=>Math.max(...G.map((g,j)=>{const u=(x-g[0])/g[2],kz=g[1]+.09*Math.cos(u*2.2+i+j);if(Math.abs(u)>1)return 0;const h=g[3]*(1-u*u),v=z-kz;return v<0?h*Math.max(0,1+v/.26):h*Math.max(0,1-v/.12)})),(x,y,z)=>vn(x*4+i,z*22)>.6?'duene2':'duene1')});
 for(let i=0;i<4;i++)E(`land_eis_${i}`,(k,q)=>{// Presseis: schraeg stehende Schollen, dazwischen Risse
   k.seed(80+i*5);k.O();for(let j=0;j<5;j++){let x=k.rr(0,1),z=k.rr(.15,1);for(let a=0;a<3;a++){const X=x+k.rr(-.2,.2),Z=z+k.rr(-.14,.14);k.beam([x,.004,z],[X,.004,Z],.03,.004,'gletscher','flat');x=X;z=Z}}
   for(let j=0;j<6+i;j++){const x=k.rr(.1,.9),z=k.rr(.2,.95),w=k.rr(.1,.2),h=k.rr(.08,.24),l=k.rr(-.1,.1);k.O();k.beam([x,0,z],[x+l,h,z-.05],w,.07,'gletscher','flat');k.beam([x+l*1.02,h,z-.05],[x+l*1.15,h+.03,z-.055],w,.08,'schnee','flat')}});
 for(let i=0;i<4;i++)E(`land_kohle_${i}`,(k,q)=>{// flacher Fleck, groesser als das Feld: Nachbarfelder wachsen zu einem Revier zusammen
   k.seed(90+i*5);const cx=.5+(hs(i,40)-.5)*.3,cz=.52+(hs(i,41)-.5)*.2,sx=.62+.14*hs(i,42),sz=.5+.14*hs(i,43);q.feld(-.35,-.2,1.35,1.25,46,36,(x,z)=>{const d=Math.hypot((x-cx)/sx,(z-cz)/sz)+(vn(x*4+i*7,z*4)-.5)*.75+(vn(x*11+i*3,z*11)-.5)*.3;return d<1?.03+.05*(1-d)+.05*vn(x*6+i*9,z*7)*(1-d):0},(x,y,z)=>{const m=vn(x*5+i*11,z*13);return m>.36?'coal':m>.27?'grubeD':'erdeD'});for(let j=0;j<9;j++){k.O();const x=cx+k.rr(-.34,.34),z=cz+k.rr(-.26,.28);for(let a=0;a<4;a++)k.lump(x+k.rr(-.07,.07),.07,z+k.rr(-.04,.04),k.rr(.03,.06))}});
 for(let i=0;i<4;i++)E(`land_grube_${i}`,(k,q)=>{// ausgebaggert: Stufen, die nach innen dunkler werden, Rampe und Pfuetze
   const cx=.5+(hs(i,50)-.5)*.12,cz=.54,w=(x,z)=>Math.hypot((x-cx)/.5,(z-cz)/.42)+(vn(x*4+i*7,z*4)-.5)*.34;q.feld(-.06,.02,1.06,1.04,44,38,(x,z)=>{const d=w(x,z);return d<1.0&&d>.84?.09*(1-Math.abs(d-.92)/.08)+.03:d<=.84?.022:0},(x,y,z)=>{const d=w(x,z);return d>.8?'erde':d>.62?'erdeD':d>.58?'dark':d>.4?'grubeD':d>.36?'dark':'coal'});
   k.O();k.cyl(cx+.07,.026,cz+.04,.085,.085,.004,'see','flat',{seg:12});k.beam([cx-.34,.04,cz+.2],[cx-.02,.03,cz+.08],.07,.01,'erde','flat')});
 for(let i=0;i<4;i++)E(`land_gas_${i}`,(k,q,b,an)=>{k.seed(100+i*5);const P=[[.5,.5],[.3,.72],[.72,.7]].slice(0,1+i%3);k.O();for(const[x,z]of P){k.O();k.cyl(x,0,z,.14,.1,.03,'erde','flat',{seg:11});k.cyl(x,.03,z,.06,.06,.004,'dark','flat',{seg:10});for(let j=0;j<5;j++)k.rock(x+Math.cos(j*1.3+i)*.12,z+Math.sin(j*1.3+i)*.1,.028);k.O();k.ball(x,.11,z,.055,'fire3','fire',{s:[.95,1.6,.95],seg:8});k.ball(x+.02,.23,z,.03,an?'fire3':'fire2','fire',{s:[.8,1.6,.8],seg:6})}},{licht:1});
 for(let i=0;i<4;i++)E(`land_oel_${i}`,(k,q)=>{k.seed(110+i*5);const N=3+i%2;for(let j=0;j<N;j++){const x=.5+(hs(i,j+60)-.5)*.6,z=.55+(hs(i,j+66)-.5)*.5,r=.1+.09*hs(i,j+70);k.O();k.cyl(x,0,z,r*1.25,r*1.2,.01,'erdeD','flat',{seg:13});k.cyl(x,.01,z,r,r,.005,'oel','flat',{seg:13});k.box(x-r*.3,.016,z-r*.3,r*.6,.002,.022,'oelglanz','flat',{b:0});if(j==0){k.ball(x,.015,z,.045,'oel','flat',{s:[1,.8,1],seg:9})}}for(let j=0;j<4;j++)k.rock(k.rr(.1,.9),k.rr(.25,.95),.03)});
 for(let i=0;i<4;i++)E(`land_waerme_${i}`,(k,q)=>{const n='land_waerme_'+i,cx=.45+(hs(i,80)-.5)*.3,cz=.45+(hs(i,82)-.5)*.2;k.O();const r=[.31,.2,.26,.16][i];for(const[t,p,y]of[[1.3,'schwefel',.012],[1.08,'schwefel2',.03],[.92,'becken',.036],[.6,'thermal',.038]])k.cyl(cx,p[0]=='s'?0:.03,cz,r*t,r*t*.97,p[0]=='s'?y:y-.03,p,'flat',{seg:13});q.mund(cx,.08,cz,'dampf');k.O();const x=cx+[.36,-.3,.34,.28][i],z=[.8,.85,.2,.82][i];k.cyl(x,0,z,.11,.045,.1,'schwefel','flat',{seg:12});k.cyl(x,.101,z,.03,.03,.004,'becken','flat',{seg:9});q.mund(x,.12,z,'dampf');k.seed(120+i);for(let j=0;j<4;j++)k.rock(k.rr(.05,.95),k.rr(.15,.95),.03)});
}
function gruben(E){// 1 halb leer: eine Wand noch voll Kohle, Bagger. 2 leer: nackte Stufen. 3 voll Wasser: See mit gruenem Rand
 for(const i of[1,2,3])E(`grube_${i}`,(k,q)=>{k.seed(130+i);const cx=.5,cz=.53,w=(x,z)=>Math.hypot((x-cx)/.6,(z-cz)/.5)+(vn(x*3+4,z*3)-.5)*.42;
  q.feld(-.2,-.1,1.2,1.16,54,44,(x,z)=>{const d=w(x,z);return d<1&&d>.84?.09*(1-Math.abs(d-.92)/.08)+.03:d<=.84?.022:0},(x,y,z)=>{const d=w(x,z);if(i==3)return d>.8?(vn(x*9,z*9)>.4?'grasmatte':'erde'):d>.7?'erde':d>.62?'seehell':'see';const dunkel=i==1&&(x+z*.4<.62||d<.36);return d>.8?'erde':d>.62?(dunkel?'grubeD':'erdeD'):d>.58?'dark':d>.4?(dunkel?'coal':'grubeD'):d>.36?'dark':dunkel?'coal':'erdeD'});
  if(i<3){k.O();k.beam([cx+.44,.05,cz+.2],[cx+.06,.03,cz+.1],.08,.012,'erde','flat')}
  if(i==1){for(let j=0;j<16;j++)k.lump(k.rr(.12,.45),.03,k.rr(.35,.72),k.rr(.03,.06));k.O();k.box(.62,.03,.5,.13,.06,.09,'dark','flat');k.box(.62,.09,.5,.12,.09,.09,'mineBody','flat');k.beam([.57,.14,.52],[.45,.27,.53],.035,.035,'mineBody','flat');k.beam([.45,.27,.53],[.38,.1,.55],.03,.03,'mineBody','flat');k.box(.37,.06,.55,.07,.06,.06,'steelD','flat')}
  if(i==2){k.O();k.cyl(cx-.06,.026,cz+.06,.11,.11,.004,'see','flat',{seg:12});for(let j=0;j<4;j++)k.rock(k.rr(.2,.8),k.rr(.35,.75),.03)}
  if(i==3){k.O();k.box(.42,.03,.44,.2,.003,.025,'seehell','flat',{b:0});k.box(.6,.03,.6,.14,.003,.025,'seehell','flat',{b:0});for(const[x,z]of[[.02,.3],[.95,.75],[.12,.92]])q.laub(x,z,.8,1)}})}
