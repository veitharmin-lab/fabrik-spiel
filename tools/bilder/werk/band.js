// Foerderbaender in drei Typen, Splitter und Bandbruecke aus denselben Teilen. Feld bei 0..1, Laufflaeche auf Y, Gelaender von .4 bis .5 neben der Mitte.
// Namen: Typ 1 ohne Ziffer (band_, splitter_, bandbruecke_), Typ 2 und 3 mit Ziffer hinter dem Wort. Nur einmal fuer alle: band_anfang_, band_ende_, bandbruecke_innen_, splitter_teller_
import * as THREE from 'three';
import {DIRS,DX,DZ} from './teile.js';
const Y=.17,RAND=.07,H=.62,RAMPE=.34;
export const N=124; // Kantenlaenge der Zeichenflaeche
// Oberseiten werden im Licht gut ein Zehntel heller und waermer, deshalb hier dunkler angesetzt als auf dem Schirm gewollt
export const FARBEN={schiene:'#7c888d',wange:'#65757a',wangeD:'#4f5f65',halter:'#984a27',gelbgold:'#b98645',blech:'#4c5a60',kappe:'#b1552b'};
const v3=h=>'vec3('+[1,3,5].map(i=>(parseInt(h.slice(i,i+2),16)/255).toFixed(4)).join()+')';
// Band je Typ: Grund, Rippe, Schatten neben der Rippe
const GUMMI=[['#333939','#54636a','#232d32'],['#333939','#66767a','#202a2f'],['#333939','#a0a9a0','#1c262b']];
const wahl=i=>`(ty<.5?${v3(GUMMI[0][i])}:ty<1.5?${v3(GUMMI[1][i])}:${v3(GUMMI[2][i])})`;
// Oberflaeche eigen1: ii.z = Weg, ii.w = quer + 10 * (Lage + 10 * Typ). Lage: 0 laengs x, 1 laengs z, 2 bis 9 Kurve: 2 + Ecke des Felds + 4, wenn der Eintritt hinten oder vorn liegt.
// Die Rippe ist ueberall genau einen Bildpunkt breit: b = Anteil eines Bildpunkts am Rippenabstand. Leuchtet selbst (13), damit jedes Feld gleich hell anschliesst
export const SHADER=`if(t==21){float q=floor((ii.w+5.)/10.),v=ii.w-q*10.,ty=floor(q/10.),la=q-10.*ty,u=ii.z,b=la<.5?.125:.16,r=1.;
 if(la>1.5){float e=mod(la-2.,4.);vec2 m=abs(pp.xz-vec2(mod(e,2.),step(1.5,e)));r=length(m);u=atan(m.x,m.y)/1.5708;if(la>5.5)u=1.-u;b=min(max(m.y/32.,m.x/25.)/(r*r*.3927),.5);}
 float k=fract((u-time)/.25);c=${wahl(0)};if(r>.34&&abs(v)<.385){if(k<b)c=${wahl(1)};else if(k<2.*b)c=${wahl(2)};}ii.y=13.;}
 if(t==22){c*=n.y>.6?1.:n.z>.5?.58:n.x<-.5?.74:.5;ii.y=13.;}`; // eigen2: ganz ruhige Flaeche ohne Schattenmuster, fuer kleine Teile
const weich=t=>{t=Math.max(0,Math.min(1,t));return t*t*(3-2*t)};
// Hoehe der oberen Bahn. l, r = nach Westen, nach Osten geht es auf einer Bruecke weiter
export const hoehe=(x,l,r)=>{if(x<0)return l?H:Y;if(x>1)return r?H:Y;return Y+(H-Y)*Math.min(l?1:weich(x/RAMPE),r?1:weich((1-x)/RAMPE))};

// Weg ueber ein Feld: t = 0 Eintritt, 1 Austritt, davor und dahinter laufen die Nachbarn weiter, damit die Kanten stimmen
const weg=(from,to)=>{const F=[DX[from],DZ[from]],D=[DX[to],DZ[to]],gerade=(from+2)%4==to;
 const P=t=>{if(gerade)return[.5+D[0]*(t-.5),.5+D[1]*(t-.5),D[0],D[1]];if(t<0)return[.5+F[0]*(.5-t),.5+F[1]*(.5-t),-F[0],-F[1]];if(t>1)return[.5+D[0]*(t-.5),.5+D[1]*(t-.5),D[0],D[1]];
  const a=t*Math.PI/2,c=Math.cos(a),s=Math.sin(a);return[.5+(F[0]+D[0]-D[0]*c-F[0]*s)*.5,.5+(F[1]+D[1]-D[1]*c-F[1]*s)*.5,D[0]*s-F[0]*c,D[1]*s-F[1]*c]};
 return{P,gerade,innen:gerade?0:(from+1)%4==to?-1:1,lage:t=>!gerade&&t>0&&t<1?2+(F[0]+D[0]>0?1:0)+(F[1]+D[1]>0?2:0)+(F[1]?4:0):Math.abs(P(t)[3])>.5?1:0,pt:(t,o,y)=>{const p=P(t);return[p[0]-p[3]*o,y,p[1]+p[2]*o]}}};
const reihe=(a,b,n)=>[...Array(n+1)].map((_,i)=>a+(b-a)*i/n);
const oben=(k,a,b,c,d,pal,art,o)=>{const g=new THREE.BufferGeometry();g.setAttribute('position',new THREE.Float32BufferAttribute([...a,...b,...c,...a,...c,...d],3));g.setAttribute('normal',new THREE.Float32BufferAttribute([0,1,0,0,1,0,0,1,0,0,1,0,0,1,0,0,1,0],3));k.add(g,pal,art,o)};
// Bauteile einer Bahn. w = Weg, y(t) = Hoehe der Laufflaeche, dicht = Stuecke je Feld
const bahn=(k,typ,w,y,dicht)=>{const n=(a,b)=>w.gerade&&!dicht?1:Math.max(1,Math.ceil((b-a)*(dicht||12)));
 // Streifen liegen auch auf der Rampe im vollen Licht, sonst reisst dort die helle Kante ab
 const streifen=(a,b,o1,y1,o2,y2,pal,art='werk')=>{k.part();const ts=reihe(a,b,n(a,b));for(let i=0;i<ts.length-1;i++){const s=ts[i],t=ts[i+1],q=10*(w.lage((s+t)/2)+10*(typ-1));
   oben(k,w.pt(s,o1,y(s)+y1),w.pt(t,o1,y(t)+y1),w.pt(t,o2,y(t)+y2),w.pt(s,o2,y(s)+y2),pal,art,{same:1,uv:(_,j)=>[[s,t,t,s,t,s][j],[o1,o1,o2,o1,o2,o2][j]+q]})}};
 const wand=(a,b,o,y1,y2,pal)=>{const ts=reihe(a,b,n(a,b));k.side(ts.map(t=>w.pt(t,o,y1==null?0:Math.max(0,y(t)+y1))),ts.map(t=>w.pt(t,o,Math.max(.001,y(t)+y2))),Math.sign(o),pal,'werk')};
 const klotz=(t,o,l,b,y1,y2,pal,art='werk')=>{const A=w.pt(t-l/2,o,y(t)+(y1+y2)/2),B=w.pt(t+l/2,o,y(t)+(y1+y2)/2);k.beam(A,B,b,y2-y1,pal,art)};
 return{streifen,wand,klotz}};
// Gelaender auf Seite s (-1 links, 1 rechts) von a bis b. unten = Unterkante der Wand gegen die Laufflaeche, null = Boden
const gelaender=(k,typ,w,B,s,a,b,unten=null,takt=.1406,darf=()=>true)=>{const{streifen,wand,klotz}=B,zu=w.innen==s,seit=t=>w.gerade||Math.abs(w.P(t)[2])>.6,K=w.gerade?.44:.425; // in Kurven braucht die helle Kante etwas mehr, sonst reisst sie im Raster
 const je=(d,von,fn)=>{for(let i=Math.floor(a/d)-1;i<=b/d+1;i++){const t=i*d+von;if(t>=a-.001&&t<=b+.001&&!(zu&&t>0&&t<1))fn(t)}};
 if(typ==1){streifen(a,b,.5*s,RAND,K*s,RAND,'schiene');streifen(a,b,K*s,RAND,.4*s,RAND,'tief');wand(a,b,.485*s,unten,RAND,'grauD');je(.25,.1406,t=>seit(t)&&klotz(t,.485*s,.06,.02,-.09,-.03,'tief'))}
 if(typ==2){streifen(a,b,.5*s,RAND,K*s,RAND,'gelbgold');streifen(a,b,K*s,RAND,.4*s,RAND,'grauD');wand(a,b,.485*s,unten,RAND,'grauD');
  je(.25,.1406,t=>seit(t)&&klotz(t,.485*s,.03,.02,-.07,-.02,'creme','win'));je(.5,takt,t=>darf(t)&&klotz(t,.441*s,.1,.112,.02,RAND+.02,'halter'))}
 if(typ==3){for(const[u,v]of[[a,Math.min(b,0)],[Math.max(a,0),Math.min(b,1)],[Math.max(a,1),b]])if(v>u)streifen(u,v,.5*s,RAND+.02,(zu&&u>=0&&v<=1?.36:.38)*s,RAND+.02,'wange');wand(a,b,.485*s,unten,RAND+.02,'wangeD');wand(a,b,.49*s,unten,unten==null?-.06:unten+.05,'halter');
  je(.25,.1406,t=>seit(t)&&klotz(t,.485*s,.03,.02,-.06,-.01,'creme','win'));je(1,.5156,t=>klotz(t,.439*s,.1,.118,-.03,RAND+.025,'halter'))}};
const ECKE=[,'schiene','halter','halter'];

export function bilder(){const L=[];const S=(name,build,o={})=>L.push({name,w:1,d:1,h:1,build,noShadow:1,...o});const lauf={clip:1,frames:8,per:.25};
 const band=(k,typ,from,to,offen)=>{const w=weg(from,to),B=bahn(k,typ,w,()=>Y);B.streifen(-1,2,offen.includes('l')?-1.2:-.48,0,offen.includes('r')?1.2:.48,0,'gummi','eigen1');
  for(const s of[-1,1]){if(!offen.includes(s<0?'l':'r')){gelaender(k,typ,w,B,s,-1,2);continue}
   // offene Seite: Gelaender nur als kurzer Ansatz an den Ecken, dazwischen Laufflaeche bis zur Kante und weiter zum Nachbarn
   for(const[a,b]of[[-1,.1],[.9,2]])gelaender(k,typ,w,B,s,a,b);for(const t of[.06,.94])B.klotz(t,.441*s,.118,.112,-.1,RAND+(typ==3?.03:.02),ECKE[typ])}};
 // Im Spiel liegt das Deck immer quer, deshalb nur E und W. Unten hindurch laeuft das gewoehnliche Band
 const bruecke=(k,typ,d,l,r)=>{const w=weg((d+2)%4,d),y=t=>hoehe(d==0?t:1-t,l,r),B=bahn(k,typ,w,y,24);
  B.streifen(-1,2,-.48,0,.48,0,'gummi','eigen1');for(const s of[-1,1])gelaender(k,typ,w,B,s,-1,2,-.11,.0156,t=>t>.2&&t<.8||(t<.5==(d==0)?l:r)); // Halter am Feldrand nur, wo das Deck weitergeht
  const pal=typ==1?'grauD':'ziegel',lager=(a,b)=>{const v=reihe(a,b,8);k.O();k.side(v.map(x=>[x,0,.985]),v.map(x=>[x,Math.max(.02,hoehe(x,l,r)-.11),.985]),1,pal,'werk')};
  if(l)lager(-.09,.09);else lager(-1,.17);if(r)lager(.91,1.09);else lager(.83,2)};
 // Schatten auf der unteren Bahn: Umriss der Bruecke, davor ein Blech in Blickrichtung (auf dem Bild nur ein Strich, es haelt das Licht ab). Der Rest des Bodens ist abgedeckt, damit der Schatten im Feld bleibt
 const innen=(k,l,r)=>{const v=reihe(-1,2,72),h=x=>hoehe(x,l,r);for(let i=0;i<72;i++)oben(k,[v[i],h(v[i])+RAND,0],[v[i+1],h(v[i+1])+RAND,0],[v[i+1],h(v[i+1])+RAND,1],[v[i],h(v[i])+RAND,1],'tief','flat');
  k.side(v.map(x=>[x,Math.max(0,h(x)-.11),1]),v.map(x=>[x,h(x)+RAND,1]),1,'tief','flat');for(const[a,b]of[[-1,l?.09:.17],[r?.91:.83,2]])k.side([[a,0,.985],[b,0,.985]],[[a,.3,.985],[b,.3,.985]],1,'tief','flat');
  const u=.34;k.quad([-1,H-.11,1],[2,H-.11,1],[2,H-.11+.7813*u,1+.6242*u],[-1,H-.11+.7813*u,1+.6242*u],'tief','flat');
  for(const[a,b,c,d]of[[-3,-3,0,4],[1,-3,4,4],[0,1,1,4],[0,-3,1,0]])k.quad([a,.002,b],[c,.002,b],[c,.002,d],[a,.002,d],'tief','flat')};
 // ---- Splitter. offen: Bit 1 = geradeaus, 2 = rechts, 4 = links
 const splitter=(k,typ,d,offen,dreh)=>{const e=[DX[d],DZ[d]],q=[-DZ[d],DX[d]],p=(al,ac,y)=>[.5+e[0]*al+q[0]*ac,y,.5+e[1]*al+q[1]*ac];
  const quer=(s,al,ac,y)=>s==0?p(al,ac,y):s==3?p(-al,-ac,y):s==1?p(-ac,al,y):p(ac,-al,y); // Seite s: 0 vorn, 1 rechts, 2 links, 3 hinten. al nach aussen, ac quer dazu
  const rand=['','schiene','gelbgold','wange'][typ],block=['','grauD','grauD','wangeD'][typ],hW=.27,hE=typ==3?.31:.29,vorn=[1,0,2,3][d],R=s=>s==vorn?.498:.52; // vorn: Seite, die zum Betrachter zeigt
  const platte=(s,a0,a1,c,y,pal)=>k.quad(quer(s,a0,-c,y),quer(s,a0,c,y),quer(s,a1,c,y),quer(s,a1,-c,y),pal,'werk');
  const riegel=(s,a0,a1,c,y0,y1,pal)=>{const A=quer(s,(a0+a1)/2,-c,(y0+y1)/2),B=quer(s,(a0+a1)/2,c,(y0+y1)/2);k.beam(A,B,a1-a0,y1-y0,pal,'werk')};
  const hinten=(a,b)=>e[0]*a+e[1]*b<0; // Ecken am Eingang, dort sitzen die Backen
  // Saeule mit beliebigem Grundriss
  const saeule=(pts,y0,y1,pal)=>{const g=new THREE.ExtrudeGeometry(new THREE.Shape(pts.map(v=>new THREE.Vector2(v[0],-v[1]))),{depth:y1-y0,bevelEnabled:false});g.rotateX(-Math.PI/2);g.translate(0,y0,0);k.add(g,pal,'eigen2')};
  k.O();k.box(.5,0,.5,.996,.15,.996,'wangeD','werk');
  // Nachbarbaender, werden abgeschnitten: So laufen Gelaender und Flaeche ohne dunklen Strich weiter. Zum Betrachter hin bleibt die Vorderseite stehen, ein Band davor deckt sie zu
  for(const s of[0,1,2,3]){if(s<3&&!(offen&(1<<s))||s==vorn)continue;const D=[d,(d+1)%4,(d+3)%4,d][s],w=weg((D+2)%4,D),B=bahn(k,typ,w,()=>Y),[a,b]=s==3?[-1,-.002]:[1.002,2];B.streifen(a,b,-.48,0,.48,0,'gummi','eigen1');for(const q of[-1,1])gelaender(k,typ,w,B,q,a,b)}
  for(const s of[0,1,2]){if(offen&(1<<s)){platte(s,R(s),.2,.4,.16,'blech');platte(s,R(s),.44,.36,.162,'schiene')} // offen: blankes Blech mit heller Kante
   else{riegel(s,.37,.49,.4,0,hW,block);riegel(s,typ==3?.37:.45,.5,.4,hW-.01,hW+.01,rand)}} // zu: Wand wie ein Gelaender, nur hoeher
  // Eingang: dunkle Oeffnung, davor laufen zwei helle Backen zusammen
  platte(3,R(3),.14,.4,.155,'tief');
  for(const a of[-1,1])for(const b of[-1,1]){if(hinten(a,b))continue;const x=.5+a*.43,z=.5+b*.43;k.box(x,0,z,.136,hE,.136,block,'werk');k.box(x,hE,z,.11,.012,.11,typ==1?'hell':'kappe','eigen2')}
  // Drehteller: steht im Bild splitter_teller_, hier nur die Ruhelage
  k.cyl(.5,.1,.5,.3,.3,.066,'grau','eigen2',{seg:32});k.cyl(.5,.166,.5,.255,.255,.004,'tief','eigen2',{seg:32});
  for(let i=0;i<2;i++){const a=(i+dreh/8)*Math.PI/2,c=Math.cos(a)*.25,s=Math.sin(a)*.25;k.beam([.5-c,.172,.5-s],[.5+c,.172,.5+s],.075,.01,'hell','eigen2',{same:1})}k.cyl(.5,.177,.5,.06,.06,.004,'kappe','eigen2',{seg:16,same:1});
  for(const t of[-1,1])saeule([[R(3),.498*t],[R(3),.35*t],[.25,.23*t],[.25,.35*t],[.36,.498*t]].map(([a,c])=>{const v=quer(3,a,c,0);return[v[0],v[2]]}),.14,.27,'hell')};
 for(const typ of[1,2,3]){const z=typ>1?typ:'';
  for(let d=0;d<4;d++){for(const o of['','l','r','lr'])S(`band${z}_${DIRS[d]}${o?'_offen_'+o:''}`,k=>band(k,typ,(d+2)%4,d,o),lauf);
   for(const f of[(d+1)%4,(d+3)%4])S(`band${z}_${DIRS[f]}_nach_${DIRS[d]}`,k=>band(k,typ,f,d,''),lauf)}
  for(const d of[0,2])for(const m of[0,1,2,3]){const o=['','l','r','lr'][m]||'frei';S(`bandbruecke${z}_${DIRS[d]}_${o}`,(k,v)=>v.innen?innen(k,m&1,m&2):bruecke(k,typ,d,m&1,m&2),{...lauf,layers:typ==1&&d==0?[['bandbruecke_innen_'+o,{innen:1},'schatten']]:[]})}
  for(let d=0;d<4;d++)for(let o=0;o<8;o++)S(`splitter${z}_${DIRS[d]}_${o}`,(k,v)=>splitter(k,typ,d,o,v.t||0),{clip:1,layers:typ==1&&o==7&&d==0?[...Array(8)].map((_,i)=>['splitter_teller_'+i,{t:i},'satz']):[]});
 }
 // Anfang und Ende liegen ueber jedem Typ, deshalb nur Stahl. Anfang: Querbalken. Ende: helle Platten der Umlenkrolle zwischen zwei Pfosten
 for(let d=0;d<4;d++){const e=[DX[d],DZ[d]],kiste=(k,al,ac,y0,y1,la,lc,pal,art='werk',o)=>k.box(.5+e[0]*al-e[1]*ac,y0,.5+e[1]*al+e[0]*ac,e[0]?la:lc,y1-y0,e[0]?lc:la,pal,art,o);
  S('band_anfang_'+DIRS[d],k=>{kiste(k,-.44,0,0,.24,.12,1,'grauD');kiste(k,-.44,0,.24,.245,.05,.94,'schiene')});
  S('band_ende_'+DIRS[d],k=>{kiste(k,.43,0,0,.18,.14,.9,'tief');for(let i=0;i<5;i++)kiste(k,.436,(i-2)*.16,.05,.2,.14,.125,'hell','eigen2',{same:1});for(const s of[-1,1])kiste(k,.43,.45*s,0,.25,.14,.1,'grauD')})}
 return L}
