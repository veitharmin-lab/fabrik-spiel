// Mine 2 x 2 mit Schaufelrad, sechs Ausbaustufen. Grundflaeche, Rutsche, Trichter, Haus und Halde stehen in jeder Stufe gleich, es waechst das Rad.
// Lagen im Spiel: mine_{R}_{Stufe}, mine_{R}_licht (mit Strom), halde_{Ware}_{R}, Ware in den Schaufeln (malt der Code), rad_{R}_{Stufe}_{Bild}, trichter_{Ware}_{R}_{Fuellung}, Ware auf der Rutsche.
// Masse fuer den Code: punkte(), landet mit einbau.py in game/pixel/werk.json
import * as THREE from 'three';
import {DIRS} from './teile.js';
const KY=1.6; // so viel hoeher als breit, damit das stehende Rad im schraegen Blick rund aussieht
export const N=230; // Kantenlaenge der Zeichenflaeche
export const BILDER=8; // Bilder je Schaufel, danach steht die naechste an ihrem Platz
export const RAD=[{r:.27,n:6},{r:.32,n:7},{r:.39,n:8},{r:.46,n:9},{r:.55,n:10},{r:.64,n:12}];
const KLEIN=[.25,.28,.32,.37,.47,.56]; // nach Norden geht die Rutsche hinten hinaus, das Rad darf sie nicht verdecken. Die beiden grossen ruecken dafuer etwas nach rechts
export const ORT={E:{nabe:[1.0,.66],trichter:[1.02,1.42],haus:[.40,1.52],motor:[1.62,1.06],halde:[1.54,.38],trommel:[.26,1.02]},
 W:{nabe:[1.0,.66],trichter:[.98,1.42],haus:[1.60,1.52],motor:[.38,1.06],halde:[.46,.38],trommel:[1.74,1.02]},
 S:{nabe:[1.06,.64],trichter:[.50,1.04],haus:[1.56,1.56],motor:[1.10,1.24],halde:[1.56,.38],trommel:[.24,.5]},
 N:{nabe:[1.40,.86],trichter:[.50,1.06],haus:[.52,1.66],motor:[1.20,1.52],halde:[1.56,.34],trommel:[1.80,1.84]}};
export const nabe=(R,s)=>{const[x,z]=ORT[R].nabe;return[x+(R=='N'?[0,0,0,0,.03,.06][s-1]:0),z]};
export const radius=(R,s)=>R=='N'?KLEIN[s-1]:RAD[s-1].r;
export const blatt=(R,s)=>.10+.10*radius(R,s);// Hoehe einer Schaufel
export const hoehe=(R,s)=>(radius(R,s)+.02)*KY+.34; // Mitte der Nabe
const WARE=['kohle','eisen','kupfer','lithium','quarz'];

export function bilder(){const L=[];const S=(name,build,o={})=>L.push({name,w:2,d:2,h:3,build,...o});
 // Vieleck in der Ebene des Rads, nach vorn ausgezogen
 const form=(k,cx,cy,cz,pts,z0,z1,pal,type='werk',o={})=>{const s=new THREE.Shape(pts.map(p=>new THREE.Vector2(p[0],p[1])));const g=new THREE.ExtrudeGeometry(s,{depth:z1-z0,bevelEnabled:false});g.translate(0,0,z0);g.scale(1,KY,1);g.computeVertexNormals();g.translate(cx,cy,cz);k.add(g,pal,type,o)};
 const ring=(k,cx,cy,cz,ra,ri,z0,z1,pal)=>{const s=new THREE.Shape();s.absarc(0,0,ra,0,Math.PI*2);const h=new THREE.Path();h.absarc(0,0,ri,0,Math.PI*2);s.holes.push(h);const g=new THREE.ExtrudeGeometry(s,{depth:z1-z0,bevelEnabled:false,curveSegments:40});g.translate(0,0,z0);g.scale(1,KY,1);g.translate(cx,cy,cz);k.add(g,pal,'werk')};
 const scheibe=(k,cx,cy,cz,r,z0,z1,pal)=>{const s=new THREE.Shape();s.absarc(0,0,r,0,Math.PI*2);const g=new THREE.ExtrudeGeometry(s,{depth:z1-z0,bevelEnabled:false,curveSegments:24});g.translate(0,0,z0);g.scale(1,KY,1);g.translate(cx,cy,cz);k.add(g,pal,'werk')};
 const rad=(k,R,s,f)=>{const[cx,cz]=nabe(R,s),cy=hoehe(R,s),r=radius(R,s),n=RAD[s-1].n,pitch=Math.PI*2/n;
  // rechts geht es hinauf aus der Halde, links hinunter in den Trichter. Nach Westen liegt die Halde links, dort laeuft es gespiegelt
  const dreh=f/BILDER*pitch;const m=R=='W'?-1:1,P=(a,q)=>[m*Math.cos(a)*q,Math.sin(a)*q];const bh=blatt(R,s),z0=-.09,z1=.09;
  k.O();ring(k,cx,cy,cz,r+.01,r-.04,z0+.02,z1-.03,'grauD');ring(k,cx,cy,cz,r-.03,r-.062,z1-.06,z1-.03,'gold');
  // Speichen sitzen an den Schaufeln, dann passt Bild 0 genau hinter das letzte Bild
  const sp=n==12?6:n==10?10:n;for(let i=0;i<sp;i++){const a=i*Math.PI*2/sp+dreh,q=.026+.004*s;const[c,d]=[m*Math.cos(a),Math.sin(a)];form(k,cx,cy,cz,[[-d*q,c*q],[d*q,-c*q],[c*(r-.04)+d*q,d*(r-.04)-c*q],[c*(r-.04)-d*q,d*(r-.04)+c*q]],-.02,.03,'hell','werk')}
  if(s>=5)ring(k,cx,cy,cz,r*.47,r*.35,-.04,.06,'grau');
  const nb=.05+.02*s;scheibe(k,cx,cy,cz,nb+.04,-.08,.09,'grauD');scheibe(k,cx,cy,cz,nb+.012,.09,.11,'orange');scheibe(k,cx,cy,cz,nb*.66,.11,.125,'tief');scheibe(k,cx,cy,cz,nb*.5,.125,.14,'creme');
  for(let i=0;i<n;i++){const a=i*pitch+dreh,g=pitch*.5;k.O();
   // Schaufel: orange Mulde mit dunklem Boden, hinten grauer Ruecken, vorn helle Schneide
   form(k,cx,cy,cz,[P(a-g*.62,r-.035),P(a+g*.56,r-.035),P(a+g*.74,r+bh*.84),P(a-g*.40,r+bh*.92)],z0,z1,'orange','werk');
   form(k,cx,cy,cz,[P(a-g*.62,r-.01),P(a-g*.36,r+bh*.97),P(a-g*.70,r+bh*.86),P(a-g*.94,r+.02)],z0,z1-.02,'grau','werk');
   form(k,cx,cy,cz,[P(a+g*.74,r+bh*.78),P(a+g*.76,r+bh*1.0),P(a-g*.36,r+bh*1.12),P(a-g*.40,r+bh*.86)],z1-.05,z1+.015,'creme','werk')}
 };
 const brocken=(k,w,x,y,z,r)=>{const q=k.rr(0,1);const[p,t]=w=='eisen'?[q<.7?'eisen':'gestein','erz']:w=='kupfer'?[q<.55?'kupfererz':'malachit','erz']:w=='lithium'?[q<.8?'lithium':'gestein','erz']:w=='quarz'?[q<.8?'creme':'gestein','erz']:[q<.8?'kohle':'kohleL','coal'];k.lump(x,y,z,r,{pal:p,type:t})};
 const halde=(k,R,w)=>{const[x,z]=ORT[R].halde;k.seed(23);for(const[n,rx,rz,y,r]of[[30,.36,.30,.08,.12],[20,.29,.22,.30,.12],[13,.22,.15,.52,.115],[7,.13,.09,.72,.11],[3,.05,.04,.90,.10]])for(let i=0;i<n;i++){const a=k.rr(0,6.283),q=Math.sqrt(k.rr(.2,1));k.O();brocken(k,w,x+Math.cos(a)*q*rx,y+k.rr(-.03,.04),z+Math.sin(a)*q*rz,r*k.rr(.8,1.25))}};
 const TB=.35,TH=.62; // halbe Breite und Oberkante des Trichters
 const trichter=(k,R,w,f)=>{const[x,z]=ORT[R].trichter;k.seed(5);const n=[0,9,18,34][f],lv=[0,.0,.01,.04][f],br=[0,.5,.8,1][f];for(let i=0;i<n;i++){const u=k.rr(-1,1)*br,v=k.rr(-1,1)*br;brocken(k,w,x+u*(TB-.10),TH+lv+.07*f*(1-Math.max(Math.abs(u),Math.abs(v)))*.6,z-.03+v*.085,k.rr(.055,.085))}};
 const grund=(k,R,s,licht)=>{const o=ORT[R];
  k.box(1,0,1,1.95,.12,1.95,'sockelD','werk');k.box(1,.12,1,1.89,.005,1.89,'sockel','conc');for(const[x,z,w,d]of[[1,1.96,1.95,.03]])k.box(x,.1,z,w,.03,d,'hell','werk');
  // Rutsche: gleiche Lage wie seit der ersten Version, dort liegt die wartende Ware
  const bahn=(a,b,w=.4)=>{k.O();k.beam(a,b,w,.05,'gummi','werk');const dx=b[0]-a[0],dz=b[2]-a[2],l=Math.hypot(dx,dz),nx=-dz/l*w*.56,nz=dx/l*w*.56;const P=t=>[a[0]+dx*t,a[1]+(b[1]-a[1])*t+.028,a[2]+dz*t];for(let t=.06;t<1;t+=.125/l){const p=P(t);k.beam([p[0]-nx*.85,p[1],p[2]-nz*.85],[p[0]+nx*.85,p[1],p[2]+nz*.85],.045,.02,'rille','werk')}for(const q of[-1,1])k.beam([a[0]+nx*q,a[1]+.05,a[2]+nz*q],[b[0]+nx*q,b[1]+.05,b[2]+nz*q],.06,.13,q*(dz?-dz:dx)>0?'gold':'hell','werk')};
  if(R=='S')bahn([.5,.42,1.1],[.5,.24,2.04]);else if(R=='N')bahn([.5,.42,.88],[.5,.24,-.04]);else{const m=R=='E'?1:-1;bahn([1+.2*m,.42,1.5],[1+1.04*m,.24,1.5])}
  // Trichter: Ziegel, oben offene dunkle Mulde mit goldener Kante
  {const[x,z]=o.trichter;k.O();k.stumpf(x,.1,z,.46,.3,2*TB,.38,TH-.1,'ziegel','werk');for(const q of[-1,0,1])k.box(x+q*.18,.34,z+.185,.09,.13,.03,'tief','flat');
   k.quad([x-TB+.04,TH+.005,z-.15],[x+TB-.04,TH+.005,z-.15],[x+TB-.04,TH+.005,z+.15],[x-TB+.04,TH+.005,z+.15],'tief','flat');
   k.O();k.box(x,TH-.05,z+.19,2*TB+.05,.11,.035,'gold','werk');k.box(x,TH-.03,z-.185,2*TB+.05,.06,.035,'orangeD','werk');for(const q of[-1,1])k.box(x+q*TB,TH-.03,z,.04,.06,.37,'orange','werk')}
  // Haus der Steuerung: Ziegel, drei helle Fenster, flaches Dach mit goldener Kante
  {const[x,z]=o.haus;k.O();k.box(x,.11,z,.64,.5,.34,'ziegel','werk');k.box(x,.11,z+.172,.64,.07,.01,'ziegelD','werk');k.box(x,.61,z,.72,.07,.42,'grauD','werk');k.box(x,.685,z-.01,.6,.02,.3,'grau','werk');k.box(x,.61,z+.2,.74,.06,.03,'gold','werk');for(const q of[-1,0,1]){if(licht){k.box(x+q*.19,.28,z+.175,.14,.24,.02,'licht2','win');k.box(x+q*.19,.36,z+.18,.14,.16,.02,'licht1','win')}else k.box(x+q*.19,.28,z+.175,.14,.24,.02,'tief','win')}}
  // Motor mit Strebe zur Nabe
  {const[x,z]=o.motor,[nx,nz]=nabe(R,s),ny=hoehe(R,s);k.O();k.box(x,.11,z,.44,.36,.28,'grauD','werk');k.box(x,.47,z,.48,.05,.32,'grau','werk');scheibe(k,x,.29,z+.14,.1,0,.03,'tief');scheibe(k,x,.29,z+.17,.065,0,.02,'orange');
   k.O();const r=radius(R,s);k.beam([x,.46,z],[nx+Math.sign(x-nx)*(R=='S'?0:r*.5),ny-r*KY*(R=='S'?.97:.84),nz-.06],.08+.01*s,.08,'hell','werk')}
  // Bock hinter dem Rad
  {const[nx,nz]=nabe(R,s),ny=hoehe(R,s);k.O();for(const q of[-1,1])k.beam([nx+q*.34,.1,nz-.3],[nx,ny,nz-.22],.08,.07,'grauD','werk')}
  // Seiltrommeln: eine ab Stufe 3, zwei ab Stufe 5
  {const[x,z]=o.trommel;const tr=(y)=>{k.O();scheibe(k,x,y,z,.17,-.05,.05,'grau');scheibe(k,x,y,z,.12,.05,.07,'grauD');scheibe(k,x,y,z,.05,.07,.09,'orange')};if(s>=3){k.box(x,.1,z,.08,.55,.08,'grau','werk');tr(.72)}if(s>=5){k.box(x,.6,z,.08,.7,.08,'grau','werk');tr(1.28)}if(s>=3){const[nx,nz]=nabe(R,s);k.O();k.beam([x,s>=5?1.28:.72,z],[nx,hoehe(R,s),nz-.16],.05,.05,'grau','werk')}}
 };
 for(const w of WARE)S('brocken_'+w,k=>{k.seed(31);k.O();brocken(k,w,.5,.5,.5,.1);brocken(k,w,.44,.46,.5,.07)},{w:1,d:1,center:[.5,.5-.5*.6242/.78125],noShadow:1});
 for(const R of DIRS)for(let s=1;s<=6;s++){
  // v.rad: Bild des Rads, v.halde: Ware der Halde, v.voll: Trichter, v.licht: Fenster hell
  const lagen=[];for(let f=0;f<BILDER;f++)lagen.push([`rad_${R}_${s}_${f}`,{rad:f},'eigen']);
  if(s==1){lagen.push([`mine_${R}_licht`,{licht:1}]);for(const w of WARE){lagen.push([`halde_${w}_${R}`,{halde:w},'eigen']);for(const f of[1,2,3])lagen.push([`trichter_${w}_${R}_${f}`,{voll:f,w},'eigen'])}}
  S(`mine_${R}_${s}`,(k,v)=>{grund(k,R,s,v.licht);k.eigen(1);if(v.rad!=null)rad(k,R,s,v.rad);if(v.halde)halde(k,R,v.halde);if(v.voll)trichter(k,R,v.w,v.voll);k.eigen(0)},{layers:lagen,noShadow:1});
  S(`mine_${R}_${s}`,k=>{grund(k,R,s);rad(k,R,s,0);halde(k,R,'kohle')},{nurSchatten:1});
 }
 return L}
// Bildpunkte ab der linken oberen Ecke der Grundflaeche
const px=(x,y,z)=>[32*x,25*z-20*y].map(v=>Math.round(v*10)/10);
export function punkte(){const je=f=>Object.fromEntries(DIRS.map(R=>[R,f(R)]));return{mine:{bilder:BILDER,schaufeln:RAD.map(r=>r.n),
 nabe:je(R=>RAD.map((_,i)=>px(nabe(R,i+1)[0],hoehe(R,i+1),nabe(R,i+1)[1]))),
 radius:je(R=>RAD.map((_,i)=>Math.round(320*(radius(R,i+1)+blatt(R,i+1)))/10)),
 dach:je(R=>px(ORT[R].haus[0],.7,ORT[R].haus[1]))}}}
