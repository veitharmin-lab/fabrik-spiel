// Spielgrafiken im Pixel-Stil. Einheit: 1 Feld = 1. x nach rechts, z nach vorn, y nach oben. Ursprung = linke hintere Ecke des Gebaeudes.
import * as THREE from 'three';
import {kitApi} from './scene.js';import {kohle2} from './kit2.js';import {stadt} from './kit3.js';import {labor} from './kit4.js';
export const DIRS=['E','S','W','N'];
const CORN=[[.45,.5],[6.55,.5],[.45,6.45],[6.55,6.45]];
const DX=[1,0,-1,0],DZ=[0,1,0,-1];
export function sprites(){
 const L=[];const add=(name,o)=>L.push({name,...o});
 const S=(name,w,d,h,build,o={})=>add(name,{w,d,h,build,...o});
 // ---- Band. open: Seiten ohne Gelaender (relativ: l=links, r=rechts)
 const beltGeo=(k,from,to,open)=>{ // Feld bei 0..1, Nachbarn mitgebaut, damit Licht an den Kanten stimmt
  const Y=.17,RY=.24;const c=[.5,.5];const F=[DX[from],DZ[from]],D=[DX[to],DZ[to]];const straight=(from+2)%4==to;
  const P=t=>{ if(straight){return[c[0]+D[0]*(t-.5),c[1]+D[1]*(t-.5),D[0],D[1]]}
   if(t<0)return[c[0]+F[0]*(.5-t),c[1]+F[1]*(.5-t),-F[0],-F[1]]; if(t>1)return[c[0]+D[0]*(t-.5),c[1]+D[1]*(t-.5),D[0],D[1]];
   const a=t*Math.PI/2;const x=(F[0]+D[0]-D[0]*Math.cos(a)-F[0]*Math.sin(a))*.5,z=(F[1]+D[1]-D[1]*Math.cos(a)-F[1]*Math.sin(a))*.5;const tx=D[0]*Math.sin(a)-F[0]*Math.cos(a),tz=D[1]*Math.sin(a)-F[1]*Math.cos(a);return[c[0]+x,c[1]+z,tx,tz]};
  const n=straight?3:36,t0=straight?-1:-1,t1=2;const ts=[];for(let i=0;i<=n;i++)ts.push(t0+(t1-t0)*i/n);
  const pt=(t,o,y)=>{const p=P(t);return[p[0]-p[3]*o,y,p[1]+p[2]*o]};
  const strip=(o1,y1,o2,y2,pal,type,skip)=>{k.part();for(let i=0;i<n;i++){const a=ts[i],b=ts[i+1];k.quad(pt(a,o1,y1),pt(b,o1,y1),pt(b,o2,y2),pt(a,o2,y2),pal,type,{same:1,uv:(q,j)=>[[a,b,b,a,b,a][j],[o1,o1,o2,o1,o2,o2][j]]})}};
  strip(-.46,Y,.46,Y,'rubber','belt');
  for(const s of[-1,1]){const op=open.includes(s<0?'l':'r');strip(.5*s,op?Y:RY,.4*s,op?Y:RY,op?'rubber':'rail',op?'belt':'metal');k.side(ts.map(t=>pt(t,.499*s,0)),ts.map(t=>pt(t,.499*s,op?Y:RY)),s,'steelD','metal')}
 };
 for(let d=0;d<4;d++){for(const op of['','l','r','lr'])S(`band_${DIRS[d]}${op?'_offen_'+op:''}`,1,1,.4,k=>beltGeo(k,(d+2)%4,d,op),{clip:1,frames:8,per:.25,noShadow:1});
  for(const f of[(d+1)%4,(d+3)%4])S(`band_${DIRS[f]}_nach_${DIRS[d]}`,1,1,.4,k=>beltGeo(k,f,d,''),{clip:1,frames:8,per:.25,noShadow:1});
  const horiz=d%2==0;
  S(`band_ende_${DIRS[d]}`,1,1,.4,k=>{const x=.5+DX[d]*.42,z=.5+DZ[d]*.42;k.cyl(x,.15,z,.1,.1,.96,'steel','metal',horiz?{rx:Math.PI/2,seg:16}:{rz:Math.PI/2,seg:16})},{noShadow:1});
  S(`band_anfang_${DIRS[d]}`,1,1,.4,k=>{const x=.5-DX[d]*.45,z=.5-DZ[d]*.45;k.box(x,0,z,horiz?.1:1,.24,horiz?1:.1,'rail','metal')},{noShadow:1});}
 for(let i=0;i<4;i++)S(`kohle_${i}`,1,1,.4,k=>{k.seed(11+i*77);k.lump(.5,.05,.5,.12+.012*i)},{});
 for(let i=0;i<8;i++)S(`kohlefeld_${i}`,1,1,.4,k=>{k.seed(101+i*37);for(let j=0;j<5+i%3;j++){const x=k.rr(.12,.88),z=k.rr(.14,.88);const s=k.rr(.07,.17);k.O();k.lump(x,s*.2,z,s);if(s>.1)for(let q=0;q<2;q++)k.lump(x+k.rr(-.16,.16),.02,z+k.rr(-.12,.12),k.rr(.04,.07))}},{});
 // ---- Mine 2x2
 const mine=(k,d,fr)=>{const mx=d==2?-1:1;k.box(1,0,1,1.94,.12,1.94,'concrete','conc');
  k.at(1,0,1,0,()=>{
   let px,pz;if(d==1){px=.42;pz=-.18}else if(d==3){px=.42;pz=.3}else{px=.36*mx;pz=-.36}
   for(const s of[-1,1]){k.box(px+s*.48,.1,pz,.1,.2,1.0,'steelD','metal');k.box(px,.1,pz+s*.46,1.06,.2,.1,'steelD','metal')}
   k.quad([px-.45,.125,pz-.45],[px+.45,.125,pz-.45],[px+.45,.125,pz+.45],[px-.45,.125,pz+.45],'dark','flat');k.seed(5);k.heap(px,.12,pz,.38,.38,.16,26,.09);
   const h=1.65;for(const sx of[-1,1])for(const sz of[-1,1])k.beam([px+sx*.46,.28,pz+sz*.44],[px+sx*.16,h,pz+sz*.14],.095,.095,'mineBody','metal');
   for(const t of[.4,.74]){const w=.46-.3*t,D=.44-.3*t,y=.28+(h-.28)*t;for(const s of[-1,1]){k.beam([px-w,y,pz+s*D],[px+w,y,pz+s*D],.065,.065,'mineBody','metal');k.beam([px+s*w,y,pz-D],[px+s*w,y,pz+D],.065,.065,'mineBody','metal')}}
   k.box(px,h,pz,.5,.08,.46,'mineBody','metal');
   k.torus(px,h+.36,pz,.31,.05,'steel');for(let i=0;i<3;i++){const a=i*Math.PI/3+fr*Math.PI/18;k.beam([px-Math.cos(a)*.3,h+.36-Math.sin(a)*.3,pz],[px+Math.cos(a)*.3,h+.36+Math.sin(a)*.3,pz],.05,.05,i==0?'chimBand':'steelD','metal')}
   const chute=(a,b,w=.4)=>{k.beam(a,b,w,.05,'steelD','metal');const dx=b[0]-a[0],dz=b[2]-a[2],l=Math.hypot(dx,dz),nx=-dz/l*w*.56,nz=dx/l*w*.56;for(const s of[-1,1])k.beam([a[0]+nx*s,a[1]+.06,a[2]+nz*s],[b[0]+nx*s,b[1]+.06,b[2]+nz*s],.075,.17,'chimBand','metal')};
   if(d==1){chute([-.0,.5,-.1],[-.5,.44,-.1],.4);chute([-.5,.42,.1],[-.5,.24,1.04]);house(-.56,-.62,.72,.5,.5);k.box(.42,.12,.72,.3,.18,.3,'wood','wood')}
   else if(d==3){chute([-.0,.5,-.0],[-.5,.44,-.0],.4);chute([-.5,.42,-.12],[-.5,.24,-1.04]);house(-.54,.6,.74,.55,.56)}
   else{const m=mx;chute([.36*m,.46,.12],[.36*m,.42,.5],.4);chute([.2*m,.42,.5],[1.04*m,.24,.5]);house(-.6*m,-.32,.62,.62,1.0);k.box(-.45*m,.12,.62,.3,.18,.3,'wood','wood')}
   function house(x,z,w,h,D){k.box(x,.12,z,w,h,D,'mineRoof','corr');k.box(x,.12+h,z,w+.1,.07,D+.12,'mineBody','flat');k.box(x,.3,z+D/2+.01,w*.42,.2,.02,'windowDark','winD');k.box(x+.05,.18+h,z-.05,.16,.13,.16,'steelD','metal')}
  })};
 for(let d=0;d<4;d++)S(`mine_${DIRS[d]}`,2,2,2.4,(k,v,f)=>mine(k,d,f),{geoFrames:6});
 // ---- Isolator mit Anschluss am Feldrand
 const terminal=(k,x,z,d)=>{k.O();k.box(x,0,z,.26,.14,.26,'concrete','conc');k.beam([x,.12,z],[x,.4,z],.09,.09,'steelD','metal');for(let i=0;i<3;i++)k.cyl(x,.36+i*.11,z,.125-.012*i,.085,.085,'insul','flat',{seg:16});k.cyl(x,.68,z,.07,.07,.07,'copper','metal',{seg:12})};
 for(let d=0;d<4;d++)S(`anschluss_${DIRS[d]}`,1,1,1.2,k=>{const x=.5+DX[d]*.22,z=.5+DZ[d]*.22;k.tube([[x,.72,z],[x+DX[d]*.12,.62,z+DZ[d]*.12],[x+DX[d]*.2,.28,z+DZ[d]*.2],[x+DX[d]*.28,.17,z+DZ[d]*.28]],.05,'cable','flat')},{noShadow:1});
 // ---- Kraftwerk 3x3. v: fill 0..4, glow 0..3
 const plant=(k,d,v)=>{
  k.box(1.5,0,1.5,2.96,.08,2.96,'concreteD','conc');
  const glow=(x,z,w,y=.1)=>{k.box(x,y,z,w,.4,.12,'steelD','metal');const n=Math.round(w/.3);for(let i=0;i<n;i++){const X=x+(i-(n-1)/2)*w/n;k.box(X,y+.08,z+.07,.17,.24,.02,v.glow?'fire'+v.glow:'dark',v.glow?'fire':'flat')}};
  const jaws=(cx,cz)=>{const i=[-DX[d],-DZ[d]];for(const s of[-1,1]){const p=(al,ac)=>[cx+i[0]*al+i[1]*ac,.28,cz+i[1]*al+i[0]*ac];const a=p(.5,.46*s),b=p(.17,.3*s);k.beam([a[0],.2,a[2]],[b[0],.3,b[2]],.12,.34,'steel','metal')}
   const q=(al,ac)=>[cx+i[0]*al+i[1]*ac,.17-(.5-al)*.12,cz+i[1]*al+i[0]*ac];k.quad(q(.5,-.4),q(.5,.4),q(.17,.28),q(.17,-.28),'dark','flat')};
  const bunker=(x,z,w,D,h)=>{const t=.11;k.O();k.box(x-w/2+t/2,.06,z,t,h,D,'concrete','conc');k.box(x+w/2-t/2,.06,z,t,h,D,'concrete','conc');k.box(x,.06,z-D/2+t/2,w,h,t,'concrete','conc');k.box(x,.06,z+D/2-t/2,w,h,t,'concrete','conc');k.quad([x-w/2+t,.1,z-D/2+t],[x+w/2-t,.1,z-D/2+t],[x+w/2-t,.1,z+D/2-t],[x-w/2+t,.1,z+D/2-t],'dark','flat');
   if(v.fill){k.seed(9);const n=[0,34,70,110,150][v.fill],lv=[0,.1,.2,.3,.42][v.fill];for(let i=0;i<n;i++)k.lump(x+k.rr(-1,1)*(w/2-t-.05),lv+k.rr(-.03,.05),z+k.rr(-1,1)*(D/2-t-.05),k.rr(.07,.11))}};
  const boiler=(x,z,w,D,h)=>{k.O();k.box(x,.06,z,w,h,D,'brick','brick');for(const s of[-1,0,1])k.box(x+s*(w/2-.05),.06,z+D/2+.02,.11,h,.08,'brickD','brick');k.box(x,.06+h,z,w+.1,.1,D+.12,'concrete','conc');k.box(x,.14+h,z,w-.12,.05,D-.12,'roofBoiler','flat')};
  const chim=(x,z,h)=>{k.O();k.box(x,.06,z,.62,.4,.62,'brickD','brick');k.cyl(x,.44,z,.26,.19,h,'chim','brick',{seg:28});for(const t of[.3,.65])k.cyl(x,.44+h*t,z,.265-.07*t,.262-.07*t,.07,'steelD','metal',{seg:28});k.cyl(x,.44+h,z,.24,.24,.14,'chimBand','flat',{seg:28});k.cyl(x,.585+h,z,.15,.15,.004,'dark','flat',{seg:20})};
  const barrel=(x,z,w,D,h)=>{k.O();k.box(x,.06,z,w,h,D,'turbine','flat');const n=Math.max(2,Math.round(w/.42));for(let i=0;i<n;i++)k.box(x+(i-(n-1)/2)*w/n,.2,z+D/2+.01,w/n*.6,h*.5,.02,'windowDark','winD');k.barrel(x,.06+h,z,w+.1,D+.08,'turbineRoof');k.cyl(x-w*.25,.2+h+D*.22,z,.08,.08,.1,'steelD','metal',{seg:14})};
  // Sammelschiene: Kupfer vom Generator zu den drei Isolatoren
  if(d%2==0){const m=d==0?1:-1,X=x=>1.5+m*(x-1.5);
   for(let i=0;i<3;i++)jaws(X(.5),i+.5);bunker(X(.68),1.5,.72,2.8,.5);
   boiler(X(1.62),.88,1.08,1.2,1.3);chim(X(1.98),.62,2.2);
   k.O();k.beam([X(.75),.5,1.0],[X(1.3),1.62,1.0],.4,.1,'steelD','metal');for(const s of[-1,1])k.beam([X(.75),.6,1.0+s*.21],[X(1.3),1.72,1.0+s*.21],.07,.16,'steel','metal');k.box(X(1.42),1.45,1.0,.42,.4,.56,'steel','corr');k.box(X(1.42),1.85,1.0,.5,.06,.64,'roofBoiler','flat');
   glow(X(1.78),1.5,.64,.84);
   barrel(X(1.66),2.24,1.0,.92,.5);k.O();k.tube([[X(1.36),1.0,1.5],[X(1.36),1.02,1.85],[X(1.36),.95,2.05],[X(1.36),.6,2.1]],.1,'copper','metal');
   k.cyl(X(2.28),.36,2.24,.28,.28,.3,'steel','metal',{rz:Math.PI/2,seg:24});k.cyl(X(2.3),.36,2.24,.3,.3,.08,'copper','metal',{rz:Math.PI/2,seg:24});
   k.O();k.box(X(2.6),.06,1.5,.1,.16,2.5,'trafo','flat');k.beam([X(2.6),.27,.4],[X(2.6),.27,2.6],.07,.07,'copper','metal');k.beam([X(2.42),.36,2.24],[X(2.6),.27,2.24],.07,.07,'copper','metal');
   for(let i=0;i<3;i++)terminal(k,X(2.72),i+.5);
  }else{const f=d==1,Z=z=>f?z:3-z;
   if(f){for(let i=0;i<3;i++)jaws(i+.5,.5);bunker(1.5,.62,2.8,.66,.42);boiler(.86,1.55,1.3,.95,.85);chim(2.62,1.3,1.9);
    k.O();k.beam([1.2,.42,.62],[1.2,1.05,1.2],.4,.08,'steelD','metal');for(const s of[-1,1])k.beam([1.2+s*.21,.5,.62],[1.2+s*.21,1.13,1.2],.07,.14,'steel','metal');
    glow(.86,2.07,.95);barrel(2.05,1.85,.98,.72,.4);k.O();k.tube([[1.45,.7,1.7],[1.62,.78,1.75],[1.8,.75,1.8],[1.82,.5,1.85]],.1,'copper','metal');
    k.O();k.box(1.5,.06,2.42,2.5,.16,.1,'trafo','flat');k.beam([.4,.27,2.42],[2.6,.27,2.42],.07,.07,'copper','metal');k.beam([2.05,.3,2.25],[2.05,.27,2.42],.12,.07,'copper','metal');for(let i=0;i<3;i++)terminal(k,i+.5,2.72)}
   else{for(let i=0;i<3;i++)terminal(k,i+.5,.28);k.O();k.box(1.5,.06,.58,2.5,.16,.1,'trafo','flat');k.beam([.4,.27,.58],[2.6,.27,.58],.07,.07,'copper','metal');
    barrel(2.1,1.25,1.0,.76,.4);boiler(.76,1.35,1.12,.9,.8);chim(2.0,1.75,1.7);glow(.76,1.85,.8);k.O();k.tube([[1.3,.66,1.15],[1.55,.76,1.2],[1.85,.7,1.25],[1.88,.5,1.25]],.1,'copper','metal');k.beam([2.1,.3,.85],[2.1,.27,.58],.12,.07,'copper','metal');
    for(let i=0;i<3;i++)jaws(i+.5,2.5);bunker(1.5,2.34,2.8,.7,.42);k.O();k.beam([.98,.42,2.3],[.98,.98,1.7],.38,.08,'steelD','metal');for(const s of[-1,1])k.beam([.98+s*.2,.5,2.3],[.98+s*.2,1.06,1.7],.07,.14,'steel','metal')}
  }};
 for(let d=0;d<4;d++){const n=`kraftwerk_${DIRS[d]}`;S(n,3,3,3.4,(k,v)=>plant(k,d,v),{base:{fill:0,glow:0},layers:[1,2,3,4].map(f=>[`${n}_vorrat_${f}`,{fill:f,glow:0}]).concat([1,2,3].map(g=>[`${n}_glut_${g}`,{fill:0,glow:g}]))})}
 // ---- Firmensitz 3x3: Annahmeluke mit Tresen und Waage vorn rechts
 S('firma',3,3,2.4,k=>{k.box(1.5,0,1.5,2.9,.08,2.9,'concreteD','conc');k.O();k.box(1.5,.06,1.35,2.6,1.0,2.0,'wall1','brick');for(const x of[.24,1.18,2.76])k.box(x,.06,2.37,.12,1.0,.08,'concrete','conc');k.box(1.5,1.06,1.35,2.74,.1,2.14,'concrete','conc');
  k.box(1.5,1.14,1.25,2.2,.5,1.2,'turbineRoof','corr');k.box(1.5,1.64,1.25,2.32,.07,1.32,'roofBoiler','flat');k.box(1.5,1.2,1.88,1.5,.32,.05,'dark','flat');k.box(1.5,1.23,1.91,1.42,.26,.03,'wall1','flat');
  for(const x of[.5,.86]){k.box(x,.42,2.36,.26,.34,.03,'white','flat');k.box(x,.45,2.375,.2,.28,.03,'window','win')}
  k.box(1.95,.14,2.36,1.12,.62,.04,'dark','flat');k.box(1.95,.76,2.5,1.24,.07,.34,'mineBody','metal');for(const s of[-1,1])k.box(1.95+s*.58,.06,2.38,.08,.76,.1,'steel','metal');
  k.O();k.box(1.95,.06,2.62,1.1,.26,.3,'wood','wood');k.cyl(1.95,.32,2.62,.26,.26,.04,'steel','metal',{seg:20});k.seed(3);k.heap(1.95,.36,2.62,.15,.1,.1,8,.08);k.box(.62,.08,2.62,.34,.24,.26,'wood','wood')},{});
 // ---- Stadt
 S('stadt_boden',7,7,.3,k=>{k.box(3.5,0,3.5,5.7,.03,5.7,'pave','conc');for(let i=1;i<6;i++)for(let j=1;j<6;j++)k.box(i+.5,.03,j+.5,.86,.03,.84,'paveL','conc')},{noShadow:1});
 for(let d=0;d<4;d++)S(`stadt_anschluss_${DIRS[d]}`,7,7,1.2,k=>{const v=d%2==0;const c=3.5+DX[d]*3.0+0,e=3.5+DZ[d]*3.0;k.O();k.box(v?c-DX[d]*.12:3.5,0,v?3.5:e-DZ[d]*.12,v?.3:2.7,.3,v?2.7:.3,'trafo','flat');k.box(v?c-DX[d]*.12:3.5,.3,v?3.5:e-DZ[d]*.12,v?.36:2.76,.05,v?2.76:.36,'roofBoiler','flat');for(let i=2;i<5;i++)terminal(k,v?c+DX[d]*.22:i+.5,v?i+.5:e+DZ[d]*.22)},{});
 for(let t=0;t<4;t++)for(let f=1;f<=4;f++)S(`haus_${t}_${f}`,1,1,2.2,(k,v)=>house(k,t,f,v.lit),{base:{lit:0},layers:[[`haus_${t}_${f}_licht`,{lit:1}]]});
 // Baugeruest: waechst vor dem Haus nach oben. st 0..3. Bei f==1 wachsen dahinter die Rohbauwaende.
 for(let t=0;t<4;t++)for(let f=1;f<=4;f++)for(let st=0;st<4;st++)S(`geruest_${t}_${f}_${st}`,1,1,2.2,k=>scaffold(k,t,f,st),{noShadow:f>1});
 function scaffold(k,t,f,st){const wall=['wall1','wall3','wall2','brick'][t],w=t==2?.78:.74,D=.58,z0=.5+D/2+.06,z1=z0+.05,X=[.08,.5,.92];
  const H=[.45,.65,.85,1][st]*(.3*f+.22);k.O();
  if(f==1){k.box(.5,0,.5,w+.06,.07,D+.06,'concrete','conc');k.box(.5,.07,.5,w-.1,.02,D-.1,'concreteD','conc');const h=[0,.1,.2,.31][st];
   if(h){const ty=t==3?'brick':'flat';k.box(.5,.05,.5-D/2+.03,w,h,.06,wall,ty);for(const s of[-1,1])k.box(.5+s*(w/2-.03),.05,.5,.06,h,D,wall,ty);for(const x of[-.36,0,.36])k.box(.5+x*w*1.02,.05,.5+D/2-.03,.17,h,.06,wall,ty)}}
  const lv=[];for(let y=.27;y<H-.12;y+=.3)lv.push(y);lv.push(H-.1);
  for(const x of X)k.beam([x,0,z1],[x,H+.06,z1],.062,.05,'chimBand','flat');
  for(const x of[X[0],X[2]]){k.beam([x,0,.25],[x,H+.06,.25],.062,.05,'chimBand','flat')}
  for(const y of lv)k.box(.5,y,z0,.92,.04,.07,'wood','flat',{b:0});
  if(st<3){const y=lv.at(-1)+.04,x=st==1?.72:.28;k.box(x,y,z0,.17,.1,.09,'brick','flat')}}
 // Fertige Stadt: gepflasterter Platz bis zum Rand, dazu Baeume, Hecken und Laternen an den Ecken
 S('stadt_boden_fertig',7,7,.3,k=>{k.box(3.5,0,3.5,6.94,.05,6.94,'concrete','conc');k.box(3.5,.02,3.5,6.78,.035,6.78,'pave','conc');
  // Platten auf ganze Bildpunkte gelegt: 10 x 8
  for(let i=0;i<22;i++)for(let j=0;j<21;j++){const x=(2+i*10+5)/32,z=(3.5+j*8+4)/25;const rim=i<3||i>18||j<3||j>17;k.box(x,.05,z,.28,.006,.28,rim&&(i*5+j*3)%7<2?'concrete':'paveL','flat',{b:0})}
  for(const[x,z]of CORN)k.box(x,.05,z,.62,.05,.62,'concrete','conc'),k.box(x,.09,z,.5,.02,.5,'leaf2','flat')},{noShadow:1});
 S('stadt_fertig',7,7,2,k=>{let i=0;for(const[x,z]of CORN){k.O();k.seed(40+i);i++;k.cyl(x,.08,z,.05,.04,.4,'trunk','flat',{seg:10});const p='leaf'+(i%3+1);k.ball(x,.66,z,.27,p,'leaf',{s:[1,.95,1]});k.ball(x-.09,.83,z+.03,.17,p,'leaf')}
  const hedge=(x,z,w,d)=>{k.O();k.box(x,.06,z,w+.06,.05,d+.06,'concrete','conc');k.box(x,.1,z,w,.2,d,'leaf2','leaf',{b:.06})};
  for(const x of[1.28,5.72])hedge(x,6.62,.62,.2);
  const lamp=(x,z)=>{k.O();k.cyl(x,.05,z,.07,.06,.08,'steelD','metal',{seg:12});k.cyl(x,.1,z,.032,.026,.72,'steelD','metal',{seg:10});k.box(x,.78,z,.16,.26,.1,'window','win',{b:0});k.box(x,1.04,z,.2,.04,.1,'steelD','metal',{b:0})};
  for(const[x,z]of[[.42,5.72],[6.58,5.72],[1.85,6.55],[5.15,6.55],[.42,1.6],[6.58,1.6]])lamp(x,z)},{});
 S('grundstueck',1,1,.5,k=>{for(const s of[-1,1])for(let i=0;i<3;i++){k.box(.18+i*.32,0,.5+s*.32,.05,.16,.05,'wood','wood')}k.beam([.18,.13,.82],[.82,.13,.82],.03,.03,'chimBand','flat');k.beam([.18,.13,.18],[.82,.13,.18],.03,.03,'chimBand','flat')},{});
 function house(k,t,f,lit){const wall=['wall1','wall3','wall2','brick'][t],roof=['roof1','roof2','roof3','roof1'][t];const w=t==2?.78:.74,D=.58,h=.3*f+.06,cx=.5,cz=.5;k.O();k.box(cx,0,cz,w+.06,.07,D+.06,'concrete','conc');k.box(cx,.04,cz,w,h,D,wall,t==3?'brick':'flat');
  if(t==2){k.box(cx,.04+h,cz,w+.08,.07,D+.08,'concrete','conc');k.box(cx,.09+h,cz,w-.06,.04,D-.06,roof,'flat');k.box(cx+.16,.1+h,cz-.08,.2,.16,.2,'steelD','metal')}
  else k.gable(cx,.04+h,cz,w,D,t==1,wall,roof);
  for(let r=0;r<f;r++){const y=.12+.3*r;for(let i=0;i<3;i++){const x=cx+(i-1)*w*.3;if(r==0&&i==1){k.box(x,.05,cz+D/2+.01,.13,.22,.03,'wood','wood');continue}const on=lit;k.box(x,y,cz+D/2+.012,.13,.16,.03,on?'window':'windowDark',on?'win':'winD')}}
  if(t!=2)k.box(cx+.2,h+.12,cz-.12,.11,.3,.11,'brickD','brick')}
 // ---- Kabel: je Feldseite ein Arm von der Mitte zum Rand
 S('kabel_bock',1,1,.5,k=>{k.box(.5,0,.5,.3,.05,.22,'concrete','conc');k.box(.5,.04,.5,.16,.07,.14,'insul','flat')},{});
 const LV=[['tot',.045,0],['spannung',.05,1],['wenig',.05,2],['mittel',.064,3],['viel',.08,4],['grenze',.098,5]];
 for(let d=0;d<4;d++)for(const[n,r,lv]of LV)for(const fl of lv<2?['']:['_raus','_rein'])S(`kabel_${n}_${DIRS[d]}${fl}`,1,1,.6,k=>{const pts=[],N=12;for(let i=0;i<=N+4;i++){const t=i/N;const m=Math.min(t,1);const y=lv==0?.12*(1-m)**2*.9+.045:lv==5?.17:.10+.07*(1+Math.cos(m*Math.PI))/2;const lat=lv==0?.07*Math.sin(m*Math.PI*2)*(1):0;pts.push([.5+DX[d]*t*.5-DZ[d]*lat,y,.5+DZ[d]*t*.5+DX[d]*lat])}
   const len=.5*(N+4)/N;k.tube(pts,r,'cable','cable',f=>[fl=='_rein'?.5-f*len:.5+f*len,10+lv]);k.ball(.5,pts[0][1],.5,r*1.05,'cable','cable',{uv:()=>[.5,10+lv]})},{clip:1,frames:lv<2?1:8,per:1,cableShadow:1});
 // Klemme am Knoten: Stahlblock mit vier Schrauben und Kupferschiene
 S('kabel_klemme',1,1,.6,k=>{k.box(.5,.06,.5,.31,.2,.2,'steel','metal',{b:.02});k.box(.5,.26,.5,.07,.02,.18,'copper','flat',{b:0});for(const x of[-1,1])for(const z of[-1,1])k.cyl(.5+x*.105,.26,.5+z*.055,.024,.024,.025,'dark','flat',{seg:8})},{});
 S('kabel_stecker',1,1,.6,k=>{k.cyl(.5,.1,.5,.12,.12,.1,'steelD','metal',{seg:16});k.cyl(.5,.2,.5,.085,.085,.05,'copper','metal',{seg:16})},{});
 // ---- Figur
 const PO=[['steht',1],['geht',6],['hackt',4]],FI=['leer','halb','voll'];
 const RI={R:.62,L:-.62,S:0,SE:Math.PI/4,E:Math.PI/2,NE:Math.PI*.75,N:Math.PI,NW:-Math.PI*.75,W:-Math.PI/2,SW:-Math.PI/4};
 for(const side in RI)for(const[po,n]of PO)for(let fi=0;fi<3;fi++)S(`figur_${po}_${FI[fi]}_${side}`,2,1,1.7,(k,v,f)=>fig(k,RI[side],po,f,fi),{geoFrames:n,center:[1,.5],cast:.55,castBuild:k=>fig(k,RI[side],'steht',0,fi)});
 function fig(k,ry,po,f,fill){const m=ry<0?-1:1;k.at(1,0,.5,ry,()=>{const w=po=='geht'?Math.sin((f+.5)/6*6.283):0,b=po=='geht'?Math.abs(Math.cos((f+.5)/6*6.283))*.035:0;
  for(const s of[-1,1]){const sw=w*s*.2;k.beam([s*.09,.1,sw],[s*.075,.44+b,0],.08,.08,'pants','flat',{round:1});k.ball(s*.09,.065+Math.max(0,sw)*.2,sw+.035,.092,'dark','flat',{s:[.95,.75,1.45]})}
  k.capsule(0,.62+b,0,.165,.2,'coat');k.cyl(0,.5+b,0,.18,.18,.05,'pack','flat');
  const hack=po=='hackt'?[-1.0,-.3,.5,.1][f]:0;
  const arm=(s,h)=>{k.beam([s*.17,.74+b,0],h,.066,.066,'coat','flat',{round:1});k.ball(...h,.065,'pack')};
  if(po=='hackt'){const a=hack,c=Math.cos(a),q=Math.sin(a);const H=[.06*m,.66-q*.16,.3];const tip=[H[0]+.0,H[1]-q*.42+.05,H[2]+c*.42];arm(1,[H[0]+.08,H[1],H[2]]);arm(-1,[H[0]-.1,H[1]+.02,H[2]-.06]);k.beam([H[0],H[1]+q*.12,H[2]-c*.12],tip,.03,.03,'wood','wood',{round:1});k.beam([tip[0],tip[1]+c*.24,tip[2]+q*.24],[tip[0],tip[1]-c*.24,tip[2]-q*.24],.07,.07,'white','metal')}
  else{arm(1,[.24,.48+b,.06-w*.17]);arm(-1,[-.24,.48+b,.06+w*.17])}
  k.box(0,.48+b,-.22,.3,.32,.18,'pack','flat');k.cyl(0,.84+b,-.22,.05,.05,.3,'wood','wood',{rz:Math.PI/2,seg:12});
  if(fill){k.seed(4);for(let i=0;i<fill*7;i++)k.lump(k.rr(-.12,.12),.84+b+k.rr(0,.06*fill),-.22+k.rr(-.08,.08),.07)}
  k.ball(0,.95+b,.045,.145,'skin');k.ball(0,1.05+b,-.03,.16,'helmet','flat',{s:[1,.8,1]});k.cyl(0,1.03+b,-.01,.185,.175,.03,'helmet','flat');k.box(0,1.06+b,.12,.08,.06,.05,'chimBand','flat')})}
 // ---- Gehilfen, Mittelpunkt schwebt ueber dem Feldmittelpunkt
 for(let l=1;l<=3;l++)S(`gehilfe_${l}`,2,1,1.0,(k,v,f)=>k.at(1,.45,.5,.2,()=>{const hull=['drone','drone2','drone3'][l-1],s=.2+.015*l;k.ball(0,0,0,s,hull,'flat',{s:[1.15,.75,1]});k.cyl(0,-.03,0,s*1.18,s*1.18,.04,'droneD','metal');k.ball(.02,0,s*.86,.075,'dark');k.box(.02,-.005,s*.86+.06,.05,.03,.03,'glass','metal');
   const R=l==1?[[0,.2,0,.27]]:l==2?[[-.34,.1,0,.19],[.34,.1,0,.19]]:[[-.32,.1,-.22,.15],[.32,.1,-.22,.15],[-.32,.1,.22,.15],[.32,.1,.22,.15]];
   for(const[x,y,z,r]of R){k.beam([x*.4,.03,z*.4],[x,y,z],.045,.045,'droneD','metal');k.torus(x,y+.04,z,r,.02,'steel',1);const a=f*Math.PI/4+.3;k.beam([x-Math.cos(a)*r,y+.045,z-Math.sin(a)*r],[x+Math.cos(a)*r,y+.045,z+Math.sin(a)*r],.045,.015,'steel','metal')}
   for(const q of[-1,1]){k.beam([q*.1,-.12,.05],[q*.17,-.24,.05],.03,.03,'droneD','metal');k.beam([q*.17,-.24,.05],[q*.12,-.36,.05],.03,.03,'droneD','metal')}}),{geoFrames:4,center:[1,.5],noShadow:1});
 S('gehilfe',2,1,1,k=>k.ball(1,.9,.5,.24,'drone'),{onlyShadow:1,center:[1,.5],cast:1});
 // Bauteile zum Tragen
 S('last_band',1,1,.5,k=>{k.box(.5,0,.5,.44,.12,.3,'rail','metal');k.box(.5,.12,.5,.44,.01,.2,'rubber','flat')},{noShadow:1});
 S('last_kabel',1,1,.5,k=>{k.cyl(.5,.0,.5,.17,.17,.2,'cable','flat',{seg:20});k.cyl(.5,.2,.5,.2,.2,.03,'wood','wood',{seg:20});k.cyl(.5,.0,.5,.2,.2,.03,'wood','wood',{seg:20})},{noShadow:1});
 S('last_mine',1,1,.5,k=>{k.box(.5,0,.5,.36,.22,.28,'mineBody','metal');k.box(.5,.09,.5,.38,.04,.3,'steelD','metal')},{noShadow:1});
 S('last_kraftwerk',1,1,.5,k=>{k.box(.5,0,.5,.36,.24,.28,'brick','brick');k.cyl(.58,.24,.45,.06,.05,.18,'chim','flat',{seg:10})},{noShadow:1});
 // ---- Umgebung
 for(let i=0;i<6;i++)S(`gras_${i}`,1,1,.5,k=>{k.seed(31+i*91);for(let j=0;j<1+i%3;j++)k.tuft(k.rr(.25,.75),k.rr(.3,.75),k.rr(1.2,1.7))},{noShadow:1});
 for(let i=0;i<3;i++)S(`stein_${i}`,1,1,.5,k=>k.rock(.5,.5,[.12,.17,.23][i]),{});
 for(let i=0;i<4;i++)S(`baum_${i}`,2,2,2.6,k=>{k.seed(55+i*13);k.tree(1,1,[1.1,.85,1.15,.9][i],i>1)},{center:[1,1]});
 // ---- Biome: dichter Wald, Waldrand (niedrig, verdeckt nichts dahinter), Bewuchs, Steine
 const TA=['tanne1','tanne2','tanne3'],LB=['leaf1','leaf2','leaf3'];
 const B=(n,h,f)=>S(n,3,2,h,f,{center:[1.5,1]});
 [[1.25,0],[1.4,0],[1.15,0],[1.32,0],[1.25,1],[1.4,1]].forEach(([s,q],i)=>B(`wald_wiese_${i}`,3,k=>{k.seed(201+i*17);k.tree(1.5,1,s,q,LB)}));
 [1.35,1.6,1.2,1.5,1.75,1.05].forEach((s,i)=>B(`wald_bergland_${i}`,3.4,k=>{k.seed(301+i*17);k.tree(1.5,1,s,1,TA)}));
 for(let i=0;i<3;i++){B(`waldrand_wiese_${i}`,1.4,k=>{k.seed(401+i*7);k.at(1.5,-.34,1,0,()=>{k.tree(-.14,0,.72,0,LB);k.tree(.24,.12,.55,0,LB)})});
  B(`waldrand_bergland_${i}`,1.6,k=>{k.seed(431+i*7);k.tree(1.42+.06*i,1,[.6,.52,.66][i],1,TA);if(i!=1)k.tree(1.86,1.12,.4,1,TA)});
  B(`waldrand_wueste_${i}`,1.2,k=>{k.seed(461+i*7);for(let j=0;j<26;j++){const a=k.rr(0,6.28),r=k.rr(.05,.3);k.tuft(1.5+Math.cos(a)*r,1+Math.sin(a)*r*.7,k.rr(1.6,2.7),'palme1','oliv1')}})}
 const palm=(k,s,lean)=>{k.O();const P=t=>[1.5+lean*t*t,1.75*s*t,1];for(let i=0;i<7;i++)k.beam(P(i/7),P((i+1)/7),.075-.03*i/7,.07,'trunk','flat',{round:1});const c=P(1);k.ball(c[0],c[1]-.05,c[2],.1,'dorn');
  const n=11;for(let i=0;i<n;i++){const a=i/n*6.283+k.rr(-.2,.2),L=k.rr(.62,.8)*s,up=k.rr(.16,.4);let q=c;k.part();for(let j=1;j<=5;j++){const t=j/5,p=[c[0]+Math.cos(a)*L*t,c[1]+up*Math.sin(t*2.2)-.46*t*t*t,c[2]+Math.sin(a)*L*t];k.beam(q,p,.17*(1.05-t*.75),.03,i%2?'palme1':'palme2','leaf',{same:1});q=p}}};
 [[1,.25],[1.2,-.3],[.85,.12],[1.1,.4]].forEach(([s,l],i)=>B(`wald_wueste_${i}`,3,k=>{k.seed(501+i*9);palm(k,s,l)}));
 for(let i=4;i<6;i++)B(`wald_wueste_${i}`,2,k=>{k.seed(541+i*9);k.O();k.beam([1.5,0,1],[1.42,.45,1],.05,.05,'dorn','flat',{round:1});for(const[x,z]of[[-.35,-.1],[.35,0],[0,.15]])k.beam([1.42,.42,1],[1.5+x,.86,1+z],.035,.035,'dorn','flat',{round:1});for(let j=0;j<60;j++){const a=k.rr(0,6.28),r=Math.sqrt(k.rr(0,1))*.6;k.ball(1.5+Math.cos(a)*r,.93+.13*(1-r)+k.rr(-.03,.03),1+Math.sin(a)*r*.8,k.rr(.08,.13),i%2?'oliv1':'oliv2','leaf',{seg:7,s:[1,.7,1],same:j>0})}});
 for(let i=0;i<3;i++)B(`kaktus_${i}`,1.6,k=>{k.O();const h=[1.0,.72,.5][i],C='kaktus';k.beam([1.5,0,1],[1.5,h,1],.1,.1,C,'flat',{round:1});k.ball(1.5,h,1,.1,C);const arm=(s,y,l)=>{k.beam([1.5,y,1],[1.5+s*.24,y+.03,1.02],.065,.065,C,'flat',{round:1});k.ball(1.5+s*.24,y+.03,1.02,.068,C);k.beam([1.5+s*.24,y+.03,1.02],[1.5+s*.24,y+l,1.02],.065,.065,C,'flat',{round:1});k.ball(1.5+s*.24,y+l,1.02,.066,C)};if(i<2){arm(1,h*.42,.3)}if(i<1)arm(-1,h*.56,.24);if(i==2)k.ball(1.72,.1,1.08,.13,C,'flat',{s:[1,.9,1]})});
 for(let i=0;i<3;i++)S(`dornbusch_${i}`,1,1,.6,k=>{k.seed(601+i*5);for(let j=0;j<5+i*2;j++)k.tuft(.5+k.rr(-.1,.1)*(1+i*.5),.5+k.rr(-.06,.06),k.rr(1.5,2.3),'dorn','duerr2')},{});
 for(let i=0;i<6;i++){S(`gras_wueste_${i}`,1,1,.5,k=>{k.seed(631+i*11);for(let j=0;j<1+i%2;j++)k.tuft(k.rr(.25,.75),k.rr(.3,.75),k.rr(1.0,1.6),'duerr1','duerr2')},{noShadow:1});
  S(`gras_bergland_${i}`,1,1,.5,k=>{k.seed(661+i*11);for(let j=0;j<1+i%3;j++)k.tuft(k.rr(.25,.75),k.rr(.3,.75),k.rr(1.0,1.5),'berggras1','berggras2')},{noShadow:1})}
 for(let i=0;i<3;i++)for(const[b,p]of[['wueste','sandfels'],['bergland','bergfels']])S(`stein_${b}_${i}`,1,1,.6,k=>{k.rock(.46,.5,[.13,.19,.27][i],p);if(i)k.rock(.76,.62,.09+.03*i,p);if(i>1)k.rock(.24,.68,.08,p)},{});
 for(let i=0;i<3;i++)S(`schilf_${i}`,1,1,.8,k=>{k.seed(701+i*13);for(let j=0;j<7+i*3;j++){const x=k.rr(.2,.8),z=k.rr(.35,.7);k.tuft(x,z,k.rr(2,3),'schilf1','schilf2');if(j%3==0)k.ball(x,k.rr(.5,.62),z,.035,'dorn','flat',{s:[1,1.7,1]})}},{noShadow:1});
 // ---- Holzbruecke je Feld. EW: man laeuft nach rechts und links, NS: nach oben und unten
 // Nachbarbohlen mitgebaut und abgeschnitten, damit an den Feldgrenzen keine Kante entsteht
 for(let i=0;i<3;i++){S(`bruecke_EW_${i}`,1,1,.3,k=>{k.seed(801+i);k.box(.5,0,.5,3,.01,3,'bohleD','flat',{b:0});for(let j=-2;j<7;j++)k.box(j*.2+.1,0,.5,.17,.02,3,k.rr(0,1)<.5?'bohle1':'bohle2','wood',{b:0})},{noShadow:1,clip:1});
  S(`bruecke_NS_${i}`,1,1,.3,k=>{k.seed(821+i);k.box(.5,0,.5,3,.01,3,'bohleD','flat',{b:0});for(let j=-2;j<6;j++)k.box(.5,0,j*.25+.125,3,.02,.205,k.rr(0,1)<.5?'bohle1':'bohle2','wood',{b:0})},{noShadow:1,clip:1})}
 const rail=(k,a,b)=>{k.O();const m=[(a[0]+b[0])/2,(a[1]+b[1])/2];for(const p of[[a[0]*.75+b[0]*.25,a[1]*.75+b[1]*.25],[a[0]*.25+b[0]*.75,a[1]*.25+b[1]*.75]])k.box(p[0],0,p[1],.09,.3,.09,'bohleD','flat',{b:0});k.beam([a[0],.28,a[1]],[b[0],.28,b[1]],.11,.07,'bohle1','flat')};
 S('bruecke_EW_rand_N',1,1,.6,k=>rail(k,[0,.05],[1,.05]),{});
 S('bruecke_EW_rand_S',1,1,.6,k=>{k.box(.5,0,1.07,1,.012,.15,'bohleD','wood',{b:0});for(const x of[.25,.75])k.box(x,0,1.14,.12,.014,.3,'dorn','flat',{b:0});rail(k,[0,.95],[1,.95])},{});
 S('bruecke_NS_rand_W',1,1,.6,k=>rail(k,[.05,0],[.05,1]),{});S('bruecke_NS_rand_E',1,1,.6,k=>rail(k,[.95,0],[.95,1]),{});
 // Auffahrt: liegt auf dem Nachbarfeld an Land und deckt den unregelmaessigen Uferrand ab. Ursprung bleibt das Brueckenfeld
 for(let d=0;d<4;d++)S(`bruecke_ende_${DIRS[d]}`,3,3,.3,k=>{const v=d%2==0;k.box(1.5+DX[d]*.7,0,1.5+DZ[d]*.7,v?.4:1,.008,v?1:.4,'bohleD','flat',{b:0});for(let j=0;j<2;j++){const o=.5+.1+j*.2;k.box(1.5+DX[d]*o,0,1.5+DZ[d]*o,v?.18:1,.018-.006*j,v?1:.18,j?'bohle2':'bohle1','wood',{b:0})}},{noShadow:1,center:[1,1]});
 // ---- Strommast: verteilt Strom im Umkreis. Schlank und hoch, damit man ihn nicht mit den niedrigen Kabelboecken verwechselt.
 // Isolatoren links, rechts und oben, Verteilerkasten am Mast, unten der Stutzen fuer das dicke Kabel. Ursprung: Fusspunkt
 S('strommast',3,2,3,k=>{const X=1.5,Z=1,H=1.95;k.O();k.box(X,0,Z,.4,.1,.36,'concrete','conc');
  k.beam([X,.08,Z],[X,H,Z],.075,.075,'dorn','wood',{round:1});k.box(X,.3,Z,.17,.05,.17,'steelD','metal');
  k.box(X,.62,Z+.12,.3,.42,.2,'trafo','flat');k.box(X,1.04,Z+.12,.36,.05,.26,'roofBoiler','flat');k.box(X,.74,Z+.225,.2,.03,.02,'steelD','metal');k.box(X,.86,Z+.225,.2,.03,.02,'steelD','metal');
  k.O();k.beam([X-.52,1.62,Z],[X+.52,1.62,Z],.085,.085,'bohle2','wood');k.beam([X-.34,1.6,Z],[X,1.3,Z],.045,.045,'steelD','metal');k.beam([X+.34,1.6,Z],[X,1.3,Z],.045,.045,'steelD','metal');
  const iso=(x,y,z)=>{k.O();for(let i=0;i<2;i++)k.cyl(x,y+i*.085,z,.1-.012*i,.07,.07,'insul','flat',{seg:14});k.cyl(x,y+.165,z,.05,.05,.06,'copper','metal',{seg:10})};
  iso(X-.46,1.67,Z);iso(X+.46,1.67,Z);iso(X,H-.02,Z);
  k.O();k.cyl(X-.17,.1,Z+.1,.085,.07,.12,'insul','flat',{seg:14});k.tube([[X-.17,.22,Z+.1],[X-.2,.42,Z+.12],[X-.15,.6,Z+.14]],.032,'cable','flat')},{center:[1.5,1]});
 // Dachanschluss auf versorgten Gebaeuden, Ursprung: Fusspunkt auf dem Dach
 S('dachisolator',1,1,.6,k=>{k.O();k.box(.5,0,.5,.2,.04,.18,'steelD','metal');for(let i=0;i<2;i++)k.cyl(.5,.04+i*.085,.5,.1-.012*i,.07,.07,'insul','flat',{seg:14});k.cyl(.5,.205,.5,.05,.05,.06,'copper','metal',{seg:10})},{noShadow:1,center:[.5,.5]});
 labor({S});kohle2({S,DIRS,DX,DZ,terminal});stadt({S:(n,...a)=>{if(!L.some(q=>q.name==n))S(n,...a)},DIRS,DX,DZ,terminal});
 return L}
