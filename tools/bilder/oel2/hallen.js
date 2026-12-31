// Gemeinsames fuer die neuen Werke: alles liegt quer zur Richtung. a = Achse entlang der Rueckseite (0..W), q = Tiefe von hinten (0) nach vorn (W)
import {teile} from './teile.js';
export const werk=(k,d,W=3)=>{const t=teile(k),quer=d%2==0,m=d<2?1:-1;
 const G=(a,y,q)=>quer?[m>0?q:W-q,y,a]:[a,y,m>0?q:W-q];
 // Kasten: Mitte a,q, Laenge la entlang der Rueckseite, Tiefe lq
 const kasten=(a,y,q,la,h,lq,pal,ty,o)=>{const p=G(a,y,q);k.box(p[0],y,p[2],quer?lq:la,h,quer?la:lq,pal,ty,o)};
 const rund=(a0,a1,y,q,r,pal,ty='metal')=>k.beam(G(a0,y,q),G(a1,y,q),r,1,pal,ty,{round:1});
 const platte=()=>k.box(W/2,0,W/2,W-.04,.08,W-.04,'concreteD','conc');
 // Eingang hinten ueber die ganze Breite: helle Backen, dahinter dunkler Spalt
 const eingang=(v0)=>{for(let i=0;i<W;i++){const p=G(i+.5,0,.5);t.jaws(d,p[0],p[2])}kasten(W/2,.081,(v0+.2)/2+.05,W-.2,.004,v0-.05,'dark','flat',{b:0})};
 // Vorhalle ueber dem Eingang mit flachem Blechdach, heller Sturz ueber dem Spalt
 const vorhalle=(v0,v1,h,o={})=>{const wand=o.wand||'brick',wt=o.wt||'brick',c=(v0+v1)/2,D=v1-v0,y=.06+h;k.O();kasten(W/2,.06,c,W-.14,h,D,wand,wt);kasten(W/2,y,c+.03,W-.06,.07,D-.02,o.dach||'roof2',o.dt||'flat');
  // Rippen auf dem Dach
  for(const i of o.luken||[...Array(W).keys()])kasten(i+.5,y+.07,c+.05,o.rippe||.46,.05,D-.24,o.luke||'glasD','flat',{b:0});
  k.O();kasten(W/2,y-.12,v0,W-.1,.17,.13,'chimBand','flat');for(let i=0;i<W;i++)rund(i+.12,i+.88,y-.02,v0-.09,.075,'steel');
  if(d==3){const z=W-v0;for(let i=0;i<W;i++){k.box(.5+i,.08,z+.07,.74,h-.1,.03,'chimBand','flat',{b:0});k.box(.5+i,.08,z+.085,.6,h-.17,.03,'dark','flat',{b:0})}}
  return y+.07};
 // Rutsche an der festen Ausgangsstelle, genau wie am Schmelzofen
 const X=x=>quer?(d==0?x:3-x):x;
 const rutsche=()=>{if(quer)t.rutsche([X(2.2),.42,2.5],[X(3.04),.24,2.5]);else if(d==1)t.rutsche([.5,.42,2.1],[.5,.24,3.04]);else t.rutsche([.5,.42,.88],[.5,.24,-.04])};
 // Fensterband an einer Suedwand
 const fenster=(x0,x1,y,h,z,n)=>{for(let i=0;i<n;i++){const L=(x1-x0)/n;k.box(x0+(i+.5)*L,y,z,L*.72,h,.03,'windowDark','winD',{b:0})}};
 return{t,quer,m,G,kasten,rund,platte,eingang,vorhalle,rutsche,X,fenster}};
export const RUTSCHE=[[[2.36,.44,2.5],[3.03,.3,2.5]],[[.5,.44,2.16],[.5,.3,3.03]],[[.64,.44,2.5],[-.03,.3,2.5]],[[.5,.44,.84],[.5,.3,-.03]]];
