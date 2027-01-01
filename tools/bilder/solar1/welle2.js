// Welle 2: Generatorwerk, Rotorwerk (3x3), Generator, Rotorblatt, grosses Windrad (3x3), grosse Windraeder auf dem Hof der Montagehalle
import {teile,DIRS,DX,DZ,P} from './teile.js';import {werk,RUTSCHE} from './hallen.js';
import {blatt,rotor,richtung,nabe,mast,halle,norm} from './welle1.js';
const HP=Math.PI/2;
// Liegende Kupferspule entlang x: Wicklung aus Ringen zwischen zwei Stahlscheiben, w = Drehung (dunkle Stege laufen mit)
export const spule=(k,x,y,z,L,r,w=0,o={})=>{const n=o.n||Math.round(L/.085),s=L/n;k.O();for(let i=0;i<n;i++)k.cyl(x-L/2+(i+.5)*s,y,z,r*(i%2?.95:1),r*(i%2?.95:1),s*1.01,i%2?'spuleD':'spule','metal',{rz:HP,seg:36,same:i>0});
 const st=o.stege??6;for(let i=0;i<st;i++){const a=w+i*2*Math.PI/st;k.beam([x-L/2,y+Math.sin(a)*(r-.02),z+Math.cos(a)*(r-.02)],[x+L/2,y+Math.sin(a)*(r-.02),z+Math.cos(a)*(r-.02)],.05,1,'steelD','metal',{round:1})}
 if(st){k.beam([x-L/2,y+.624*(r+.01),z-.781*(r+.01)],[x+L/2,y+.624*(r+.01),z-.781*(r+.01)],.05,1,'steel','metal',{round:1})} // feste Andruckrolle hinten oben
 for(const e of[-1,1]){k.cyl(x+e*(L/2+.03),y,z,r+.07,r+.07,.07,'steel','metal',{rz:HP,seg:36})}};
export const generator=(k,x,z,q=1,ry=0,y=0)=>k.at(x,y,z,ry,()=>{k.O();for(const s of[-1,1])k.box(s*.1*q,0,0,.07*q,.07*q,.24*q,'steelD','metal');for(let i=0;i<5;i++)k.cyl((i-2)*.052*q,.14*q,0,(i%2?.108:.118)*q,(i%2?.108:.118)*q,.053*q,i%2?'spuleD':'spule','metal',{rz:HP,seg:20});
 for(const s of[-1,1])k.cyl(s*.15*q,.14*q,0,.125*q,.125*q,.045*q,'steel','metal',{rz:HP,seg:20});k.beam([-.235*q,.14*q,0],[.235*q,.14*q,0],.045*q,.045*q,'steelD','metal',{round:1})});
export const W2={H:6.4,L:2.3,gier:-.42,kipp:.2,vor:.62};
export const isolatoren3=[[.3,.32],[1.04,.32],[2.7,.32],[.3,1.5],[2.7,1.5],[.3,2.7],[1.5,2.7],[2.7,2.7]];
// Isolator je Seite und Feld (0 = oben bzw. links)
export const amRand=[[2,4,7],[5,6,7],[0,3,5],[0,1,2]];
// Platte mit Kupferschienen und acht Isolatoren, gleich fuer grosses Windrad und Batterie. r = Abstand der Schienen von der Mitte
export const sockel3=(k,r=.5,innen)=>{const t=teile(k);k.box(1.5,0,1.5,2.94,.1,2.94,'concrete','conc');k.O();for(const[x,z]of isolatoren3){const g=[x-1.5,z-1.5],l=Math.hypot(...g),a=innen?innen(x,z):[1.5+g[0]/l*r,1.5+g[1]/l*r];k.beam([a[0],.12,a[1]],[x,.12,z],.075,.05,'copper','metal')}for(const[x,z]of isolatoren3)t.isolator(x,z,.85,.08)};
export const anschluss3=(S,name)=>{for(let d=0;d<4;d++)for(let f=0;f<3;f++)S(`${name}_anschluss_${DIRS[d]}_${f}`,3,3,1.2,k=>{const e=isolatoren3[amRand[d][f]],q=f+.5,a=[e[0],.7,e[1]],b=d%2==0?[1.5+DX[d]*1.52,.17,q]:[q,.17,1.5+DZ[d]*1.52];const w=(s,y)=>[a[0]+(b[0]-a[0])*s,y,a[2]+(b[2]-a[2])*s];k.tube([a,w(.3,.5),w(.62,.27),w(.86,.18),b],.03,'cable','flat')},{noShadow:1})};
export function welle2(S,pkt){
 const each=f=>{for(let d=0;d<4;d++)f(d,DIRS[d])};
 // ---- Generatorwerk: Ziegelhalle, auf dem Dach dreht sich die grosse Kupferspule zwischen zwei Lagerboecken
 const genwerk=(k,d,v)=>{const w=werk(k,d),{t,X,quer}=w;w.platte();
  const w0=(v.lauf||0)*Math.PI/12+.2;
  const lager=(x0,x1,y,z,c,r)=>{for(const x of[x0,x1]){k.O();k.stumpf(x,y,z,.16,.7,.14,.26,c-y+.08,'mineBody','metal');k.cyl(x,c,z,.12,.12,.2,'steel','metal',{rz:HP,seg:18})}k.O();k.beam([x0-.12,c,z],[x1+.12,c,z],.07,.07,'steelD','metal',{round:1})};
  const block=(x0,x1,z0,z1,h)=>{const x=(x0+x1)/2,z=(z0+z1)/2;k.O();k.box(x,.06,z,x1-x0,h,z1-z0,'brick','brick');k.box(x,.06+h,z,x1-x0+.08,.08,z1-z0+.08,'concrete','conc');k.box(x,.14+h,z,x1-x0-.1,.012,z1-z0-.1,'steelD','metal',{b:0});return .15+h};
  if(quer){const s=a=>d==0?a:3-a;w.eingang(.45);w.vorhalle(.45,1.1,.5);
   const a=Math.min(s(1.16),s(2.88)),b=Math.max(s(1.16),s(2.88));const y=block(a,b,.2,1.92,.72);w.fenster(a+.12,b-.12,.42,.24,1.94,3);
   lager(a+.17,b-.17,y,1.05,y+.56,.44);spule(k,(a+b)/2,y+.56,1.05,1.06,.45,w0);
   // Anbau, aus dem die fertigen Generatoren kommen
   const c=Math.min(s(1.16),s(2.1)),e=Math.max(s(1.16),s(2.1));k.O();k.box((c+e)/2,.06,2.5,e-c,.5,.8,'steelD','corr');k.box((c+e)/2,.56,2.5,e-c+.06,.07,.88,'turbineRoof','corr');k.box((c+e)/2,.63,2.5,.4,.08,.3,'steelD','metal');k.box((c+e)/2,.13,2.91,.42,.34,.03,'windowDark','winD',{b:0})}
  else if(d==1){w.eingang(.8);w.vorhalle(.8,1.3,.42,{luken:[0]});const y=block(1.16,2.9,1.4,2.82,.56);w.fenster(1.3,2.8,.26,.24,2.84,3);lager(1.32,2.74,y,2.12,y+.52,.4);spule(k,2.03,y+.52,2.12,1.08,.42,w0);
   k.O();k.box(.55,.06,1.72,.96,.5,.72,'steelD','corr');k.box(.55,.56,1.72,1.02,.07,.8,'turbineRoof','corr');k.box(.5,.1,2.09,.56,.4,.03,'dark','flat',{b:0});k.box(.5,.5,2.1,.66,.06,.05,'chimBand','flat',{b:0})}
  else{w.eingang(.75);w.vorhalle(.75,1.2,.42);const y=block(1.16,2.9,.22,1.6,.72);w.fenster(1.3,2.8,.5,.2,1.62,3);lager(1.32,2.74,y,.95,y+.54,.4);spule(k,2.03,y+.54,.95,1.08,.43,w0);
   k.O();k.box(.55,.06,1.44,.96,.42,.5,'steelD','corr');k.box(.55,.48,1.44,1.02,.07,.56,'turbineRoof','corr')}
  w.rutsche()};
 // ---- Rotorwerk: in der Mitte liegt ein langes helles Rotorblatt in der Presse, die Spitze ragt aus dem Bett heraus
 const rotwerk=(k,d,v)=>{const w=werk(k,d),{t,quer,G,kasten}=w;w.platte();const hub=[.16,.08,0,.08][v.lauf||0];
  const Z=quer?{v0:.45,v1:1.02,b:1.55,bt:.78}:d==1?{v0:.8,v1:1.26,b:1.74,bt:.7}:{v0:.75,v1:1.2,b:1.66,bt:.7};
  w.eingang(Z.v0);w.vorhalle(Z.v0,Z.v1,quer?.5:.42,{luke:'steelD'});
  // Bett
  k.O();kasten(1.4,.08,Z.b,2.62,.2,Z.bt,'steelD','metal');kasten(1.4,.28,Z.b,2.52,.012,Z.bt-.12,'dark','flat',{b:0});
  k.O();{const A=G(.12,.34,Z.b),B=G(2.97,.34,Z.b),u=norm([B[0]-A[0],0,B[2]-A[2]]);blatt(k,A,u,[0,1,0],Math.hypot(B[0]-A[0],B[2]-A[2]),1.85,{pal:'blattL',type:'fluegel'})}
  // Pressen: Joch ueber dem Blatt, Stempel geht auf und ab
  for(const a of quer?[.34,2.02]:[1.22,2.24]){k.O();for(const s of[-1,1])kasten(a,.08,Z.b+s*(Z.bt/2+.02),.17,.74,.1,'mineBody','metal');kasten(a,.78,Z.b,.2,.15,Z.bt+.2,'mineBody','metal');kasten(a,.93,Z.b,.12,.1,.24,'steelD','metal');
   kasten(a,.42+hub,Z.b,quer?.3:.46,.09,Z.bt-.2,'steel','metal');kasten(a,.5+hub,Z.b,.07,.3-hub,.07,'steelD','metal',{b:0})}
  if(quer){const x=Math.min(...[2.05,2.9].map(q=>G(0,0,q)[0])),X1=Math.max(...[2.05,2.9].map(q=>G(0,0,q)[0]));k.O();k.box((x+X1)/2,.06,1.02,X1-x,.6,1.75,'brick','brick');k.box((x+X1)/2,.66,1.02,X1-x+.08,.08,1.83,'roof2','flat');for(let i=0;i<3;i++)k.box((x+X1)/2,.74,.42+i*.6,.46,.05,.3,'glasD','flat',{b:0});k.box((x+X1)/2,.16,1.91,.5,.4,.03,'dark','flat',{b:0});k.box((x+X1)/2,.56,1.92,.6,.06,.05,'chimBand','flat',{b:0})}
  else if(d==1){k.O();k.box(2.02,.06,2.56,1.72,.34,.66,'brick','brick');k.box(2.02,.4,2.56,1.8,.07,.74,'roof2','flat');for(let i=0;i<3;i++)k.box(1.46+i*.56,.47,2.54,.34,.05,.34,'glasD','flat',{b:0});w.fenster(1.24,2.8,.14,.18,2.9,3)}
  else{k.O();k.box(2.02,.06,.62,1.72,.62,.8,'brick','brick');k.box(2.02,.68,.62,1.8,.07,.88,'roof2','flat');for(let i=0;i<3;i++)k.box(1.46+i*.56,.75,.6,.34,.05,.4,'glasD','flat',{b:0})}
  w.rutsche()};
 for(const[n,f]of[['generatorwerk',genwerk],['rotorwerk',rotwerk]]){pkt[n]={};each((d,D)=>{S(`${n}_${D}`,3,3,3,(k,v)=>f(k,d,v),{base:{lauf:0},layers:[0,1,2,3].map(i=>[`${n}_${D}_lauf_${i}`,{lauf:i},'satz'])});
  pkt[n][D]={rutsche_anfang:P(...RUTSCHE[d][0]),rutsche_ende:P(...RUTSCHE[d][1]),dachisolator:P(...[[.8,.63,1],[n=='rotorwerk'?1.98:1,.55,1.06],[2.2,.63,1],[1,.55,2.02]][d])}})}
 // ---- Stuecke
 for(let i=0;i<2;i++){S(`generator_${i}`,1,1,.4,k=>generator(k,.5,.5,1.08,[.12,-.2][i]),{});
  S(`blatt_${i}`,1,1,.4,k=>k.at(.5,0,.5,[.16,-.22][i],()=>{k.O();const p=[[-.24,.03,.05],[-.12,.07,.0],[.02,.085,-.025],[.15,.07,-.02],[.25,.04,.015]],b=[.13,.17,.165,.13,.07];for(let j=0;j<4;j++)k.platte(p[j],p[j+1],b[j],b[j+1],.05,[0,1,0],'blattL','fluegel',{same:j>0})}),{})}
 // ---- Grosses Windrad
 const windrad2=(k,v)=>{sockel3(k);mast(k,1.5,W2.H,.29,.17,5);k.O();k.at(1.5,W2.H,1.5,W2.gier,()=>{k.beam([0,.03,-.46],[0,.03,-.2],.27,.27,'turm','blatt',{round:1});k.cyl(0,.03,-.53,.27,.17,.16,'turm','blatt',{rx:-HP,seg:22});
   for(let i=0;i<5;i++)k.cyl(0,.03,-.17+i*.085,i%2?.27:.29,i%2?.27:.29,.086,i%2?'spuleD':'spule','metal',{rx:HP,seg:26});
   for(const z of[-.22,.27])k.cyl(0,.03,z,.315,.315,.06,'steel','metal',{rx:HP,seg:26});k.box(0,-.3,0,.3,.12,.4,'steel','metal');k.beam([0,.03,.28],[0,.08,.6],.19,.19,'steelD','metal',{round:1})});
  if(v.rotor){k.eigen(1);const c=nabe(1.5,1.5,W2);rotor(k,c,richtung(W2.gier,W2.kipp),W2.L,-(v.rotor-1)*Math.PI/18,1.5);k.eigen(0)}};
 const O2={links:100,ext:9.5};
 S('windrad2',3,3,8,windrad2,{...O2,base:{rotor:0},layers:[...Array(12)].map((_,i)=>[`windrad2_rotor_${i}`,{rotor:i+1},'eigen'])});
 S('windrad2_rotor',3,3,8,(k,v)=>{const c=nabe(1.5,1.5,W2);rotor(k,c,richtung(W2.gier,W2.kipp),W2.L,-v.i*Math.PI/18,1.5)},{...O2,ohneBild:1,noShadow:1,base:{i:0},layers:[...Array(12)].map((_,i)=>[`windrad2_rotor_${i}_schatten`,{i},'schatten'])});
 pkt.windrad2={nabe:P(...nabe(1.5,1.5,W2)),isolatoren:Object.fromEntries(['NW','N','NO','W','O','SW','S','SO'].map((D,i)=>[D,P(isolatoren3[i][0],.08+.72*.85,isolatoren3[i][1])]))};
 anschluss3(S,'windrad2');
 // ---- Montagehalle: grosse Windraeder auf dem Hof
 each((d,D)=>{const o={bau:0,hof:0,kran:0};S(`montagehalle_${D}`,4,4,3,(k,v)=>halle(k,d,v),{base:o,ohneBild:1,noShadow:1,layers:[1,2,3].map(b=>[`montagehalle_${D}_hofgross_${b}`,{...o,hof:b,gross:1},'kran'])})});
 // ---- Getragene Bauteile
 S('last_generatorwerk',1,1,.6,k=>{k.box(.5,0,.5,.42,.13,.3,'brick','brick');k.box(.5,.13,.5,.45,.025,.33,'concrete','conc');k.box(.5,.02,.655,.2,.08,.01,'dark','flat',{b:0});spule(k,.5,.27,.5,.26,.1,.3,{n:4,stege:0})},{noShadow:1});
 S('last_rotorwerk',1,1,.6,k=>{k.box(.5,0,.5,.46,.1,.3,'steelD','metal');k.O();blatt(k,[.24,.13,.52],[1,0,0],[0,1,0],.56,1.0,{pal:'blatt'});for(const x of[.38,.6]){k.O();for(const s of[-1,1])k.box(x,0,.5+s*.15,.06,.24,.05,'mineBody','metal');k.box(x,.22,.5,.07,.05,.36,'mineBody','metal')}},{noShadow:1});
 S('last_windrad2',1,1,1,k=>{k.box(.5,0,.5,.34,.08,.28,'concrete','conc');k.cyl(.5,.07,.5,.075,.05,.56,'turm','blatt',{seg:14});k.O();k.cyl(.5,.67,.5,.085,.085,.12,'spule','metal',{rx:HP,seg:14});rotor(k,[.48,.68,.62],richtung(-.2,.45),.36,.35,.9)},{noShadow:1});
 // ---- Symbole
 S('symbol_generatorwerk',3,3,3,k=>genwerk(k,0,{lauf:0}),{T:12,noShadow:1});
 S('symbol_rotorwerk',3,3,3,k=>rotwerk(k,1,{lauf:0}),{T:12,noShadow:1});
 S('symbol_windrad2',2,2,4,k=>{k.box(1,0,1,1.7,.16,1.5,'concrete','conc');k.O();k.cyl(1,.12,1,.28,.18,2.5,'turm','blatt',{seg:20});k.at(1,2.65,1,-.3,()=>{k.O();k.beam([0,.0,-.42],[0,.0,-.2],.28,.1,'turm','blatt',{round:1});for(let i=0;i<4;i++)k.cyl(0,0,-.14+i*.11,.28,.28,.11,i%2?'spuleD':'spule','metal',{rx:HP,seg:20});k.beam([0,0,.28],[0,.04,.5],.2,.1,'steelD','metal',{round:1})});rotor(k,[.84,2.72,1.56],richtung(-.3,.25),1.45,.25,1.7)},{T:14,links:40,noShadow:1,ext:5});
 S('symbol_generator',1,1,.5,k=>generator(k,.5,.5,1.45,.2),{noShadow:1});
 S('symbol_blatt',1,1,.5,k=>k.at(.5,0,.5,.3,()=>{k.O();blatt(k,[-.36,.06,.0],[1,0,0],[0,1,0],.74,1.15)}),{noShadow:1});
}
