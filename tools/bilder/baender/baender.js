// Splitter und Bandbruecke. Feld bei 0..1, Bandhoehe .17, Gelaender .24 wie in kit.js
import {DIRS,DX,DZ} from './teile.js';
const Y0=.17,RAND=.07,H=.62,RAMPE=.34;
const weich=t=>{t=Math.max(0,Math.min(1,t));return t*t*(3-2*t)};
// Hoehe der oberen Bahn. l, r = nach Westen, nach Osten geht es auf einer Bruecke weiter
export const hoehe=(x,l,r)=>{if(x<0)return l?H:Y0;if(x>1)return r?H:Y0;return Y0+(H-Y0)*Math.min(l?1:weich(x/RAMPE),r?1:weich((1-x)/RAMPE))};
export function baender(){const L=[];const S=(name,build,o={})=>L.push({name,w:1,d:1,h:1,build,noShadow:1,...o});
 const bruecke=(k,d,l,r)=>{const f=d==0?1:-1,n=72,xs=[...Array(n+1)].map((_,i)=>-1+3*i/n),y=x=>hoehe(x,l,r);
  const strip=(z1,z2,dy,pal,type,uv)=>{k.part();for(let i=0;i<n;i++){const a=xs[i],b=xs[i+1];k.quad([a,y(a)+dy,z1],[b,y(b)+dy,z1],[b,y(b)+dy,z2],[a,y(a)+dy,z2],pal,type,{same:1,uv:uv?(q,j)=>[[a,b,b,a,b,a][j]*f,[z1,z1,z2,z1,z2,z2][j]-.5]:undefined})}};
  k.O();strip(.06,.94,0,'rubber','belt',1);
  for(const s of[0,1]){strip(s?.9:0,s?1:.1,RAND,'rail','metal')}
  // vorn: Traeger unter dem Gelaender
  k.O();k.side(xs.map(x=>[x,Math.max(0,y(x)-.11),.999]),xs.map(x=>[x,y(x)+RAND,.999]),1,'steel','metal');
  // Widerlager: vorn sichtbar, dazwischen ist die Oeffnung
  const lager=(x0,x1)=>{const m=8,v=[...Array(m+1)].map((_,i)=>x0+(x1-x0)*i/m);k.O();k.side(v.map(x=>[x,0,.96]),v.map(x=>[x,Math.max(.02,y(x)-.11),.96]),1,'concrete','conc')};
  if(l)lager(-.09,.09);else lager(-1,.17);if(r)lager(.91,1.09);else lager(.83,2);
 };
 for(const d of[0,2])for(const m of[0,1,2,3])S(`bandbruecke_${DIRS[d]}_${['','l','r','lr'][m]||'frei'}`,k=>bruecke(k,d,m&1,m&2),{clip:1,frames:8,per:.25});
 // ---- Splitter. offen: Bit 1 = geradeaus, 2 = rechts, 4 = links
 const BLOCK='rail';const splitter=(k,d,offen,dreh)=>{const e=[DX[d],DZ[d]],q=[-DZ[d],DX[d]];const p=(al,ac,y)=>[.5+e[0]*al+q[0]*ac,y,.5+e[1]*al+q[1]*ac];
  const quer=(s,al,ac,y)=>{ // Seite s: 0 vorn, 1 rechts, 2 links, 3 hinten. al nach aussen, ac quer dazu
   return s==0?p(al,ac,y):s==3?p(-al,-ac,y):s==1?p(-ac,al,y):p(ac,-al,y)};
  k.O();k.box(.5,0,.5,.98,.1,.98,'steelD','metal');
  k.quad([.04,.105,.04],[.96,.105,.04],[.96,.105,.96],[.04,.105,.96],'steelD','flat');
  for(const s of[0,1,2,3]){const auf=s==3||offen&(1<<s);
   if(auf){k.O();const Y=s==3?.12:.135,w=s==3?.4:.3;k.quad(quer(s,.5,-w,Y),quer(s,.5,w,Y),quer(s,.2,w,Y),quer(s,.2,-w,Y),s==3?'dark':'steel',s==3?'flat':'metal');
    if(s!=3)for(const t of[-1,1])k.beam(quer(s,.49,.315*t,.2),quer(s,.26,.315*t,.2),.07,.14,'chimBand','metal')}
   else{k.O();const a=quer(s,.42,-.33,.0),b=quer(s,.42,.33,.0);k.beam([a[0],.19,a[2]],[b[0],.19,b[2]],.14,.22,'steel','corr')}}
  // Eingang: helle Backen vor dunkler Oeffnung
  k.O();for(const t of[-1,1])k.beam(quer(3,.5,.44*t,.2),quer(3,.2,.3*t,.24),.12,.3,'steel','metal');
  k.O();for(const t of[-1,1]){const c=quer(0,.41,.41*t,0);k.box(c[0],0,c[2],.18,.32,.18,BLOCK,'metal')}
  k.O();k.cyl(.5,.1,.5,.3,.3,.05,'rail','metal',{seg:32});k.cyl(.5,.15,.5,.265,.265,.01,'steelD','metal',{seg:32});
  for(let i=0;i<2;i++){const a=(i+dreh/8)*Math.PI/2,c=Math.cos(a)*.25,s=Math.sin(a)*.25;k.beam([.5-c,.165,.5-s],[.5+c,.165,.5+s],.06,.02,'rail','metal')}
 };
 for(let d=0;d<4;d++)for(let o=0;o<8;o++)S(`splitter_${DIRS[d]}_${o}`,(k,v)=>splitter(k,d,o,v.t||0),{layers:o==7&&d==0?[...Array(8)].map((_,i)=>[`splitter_teller_${i}`,{t:i},'satz']):[]});
 // getragene Bauteile
 S('last_splitter',k=>{k.box(.5,0,.5,.4,.12,.32,'steel','metal');k.O();for(const a of[-1,1])for(const b of[-1,1])k.box(.5+a*.18,0,.5+b*.14,.09,.17,.08,'rail','metal');k.O();k.cyl(.5,.12,.5,.13,.13,.03,'steelD','metal',{seg:20});k.box(.5,.15,.5,.2,.015,.05,'rail','metal');k.box(.5,.15,.5,.05,.015,.2,'rail','metal')});
 S('last_bandbruecke',k=>{const P=[[.24,.04],[.38,.2],[.62,.2],[.76,.04]];for(let i=0;i<3;i++){const[a,b]=[P[i],P[i+1]];k.O();k.beam([a[0],a[1],.5],[b[0],b[1],.5],.2,.05,'rubber','flat');for(const s of[-1,1])k.beam([a[0],a[1]+.02,.5+s*.13],[b[0],b[1]+.02,.5+s*.13],.05,.08,'rail','metal')}for(const x of[.38,.62])k.box(x,0,.6,.05,.17,.05,'steelD','metal')});
 return L}
