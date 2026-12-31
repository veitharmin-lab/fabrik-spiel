// Gemeinsame Bauteile fuer die Gebaeude der Windkraft. Gleiche Regeln wie in kit.js: Eingang hinten (helle Backen vor dunkler Oeffnung), Ausgang vorn (offene Rutsche mit hellen Kanten).
export const DIRS=['E','S','W','N'],DX=[1,0,-1,0],DZ=[0,1,0,-1];
const HP=Math.PI/2;
// Glatter Sandkegel aus Ringen, oben rund, dazu n matte Quarzbrocken. Fuer Haufen auf Band, in Kiste, Schacht und Trog
export const sand=(k,x,y,z,rx,rz,h,n=0,o={})=>{const S=[[1,0],[.86,.2],[.62,.55],[.36,.86],[.14,.99],[0,1]],seg=20;k.part();for(let i=0;i<S.length-1;i++){const[a,p]=S[i],[b,q]=S[i+1];for(let j=0;j<seg;j++){const u=j*2*Math.PI/seg,v=(j+1)*2*Math.PI/seg,P=(r,w,e)=>[x+Math.cos(w)*rx*r,y+h*e,z+Math.sin(w)*rz*r];k.quad(P(a,u,p),P(a,v,p),P(b,v,q),P(b,u,q),o.pal||'quarzsand',o.type||'sand',{same:1})}}
 for(let i=0;i<n;i++){const a=k.rr(0,6.283),q=k.rr(.35,.85);k.lump(x+Math.cos(a)*q*rx,y+h*(1-q)*.9,z+Math.sin(a)*q*rz,k.rr(.05,.075),{pal:i%3?'quarz':'quarzD',type:'quarz'})}};
// Sand im Trog: ebene Schicht mit flachen Kegeln, wo er vom Band faellt. a, b = halbe Innenmasse
export const sandbett=(k,x,y,z,a,b,quer)=>{k.box(x,y-.06,z,2*a,.06,2*b,'quarzsand','sand',{b:0});const L=quer?a:b,n=Math.max(1,Math.round(L*2));for(let i=0;i<n;i++){const s=-L+(i+.5)*2*L/n;sand(k,x+(quer?s:0),y-.005,z+(quer?0:s),quer?Math.min(.46,L/n*.95):a*.86,quer?b*.86:Math.min(.46,L/n*.95),.13)}
 k.seed(9);for(let i=0;i<n*3;i++)k.lump(x+k.rr(-1,1)*(a-.06),y+.015,z+k.rr(-1,1)*(b-.06),k.rr(.045,.07),{pal:i%3?'quarz':'quarzD',type:'quarz'})};
export function teile(k){
 // Eingang am Randfeld mit Mitte cx,cz, d = Richtung des Gebaeudes. Wie an Kraftwerk und Muehle
 const jaws=(d,cx,cz)=>{const i=[-DX[d],-DZ[d]];const p=(al,ac,y)=>[cx+i[0]*al+i[1]*ac,y,cz+i[1]*al+i[0]*ac];for(const s of[-1,1])k.beam(p(.5,.46*s,.2),p(.17,.3*s,.3),.12,.34,'steel','metal');
  const q=(al,ac)=>p(al,ac,.17-(.5-al)*.12);k.quad(q(.5,-.4),q(.5,.4),q(.17,.28),q(.17,-.28),'dark','flat')};
 // Brocken aus Erz: Eisen = runde, rostige Knollen in grauem Gestein, Kupfer = kantige graubraune Splitter mit heller Patina
 const brocken=(was,x,y,z,r,o={})=>{if(was=='quarz')return k.lump(x,y,z,r*.8,{...o,pal:k.rr(0,1)<.7?'quarz':'quarzD',type:'quarz'});if(was=='kohle')return k.lump(x,y,z,r,o);const q=k.rr(0,1);
  if(was=='eisen')k.lump(x,y,z,r,{...o,pal:q<.7?'eisen':'gestein',type:'erz'});
  else if(was=='kupfer')k.lump(x,y,z,r,{...o,pal:q<.55?'kupfererz':'malachit',type:'erz'});
  else k.lump(x,y,z,r,{...o,pal:q<.8?'lithium':'gestein',type:'erz'})};
 const haufen=(was,x,y,z,rx,rz,h,n,r=.085)=>{if(was=='quarz')return sand(k,x,y,z,rx*1.05,rz*1.05,h*1.15,Math.min(7,n/4|0));for(let i=0;i<n;i++){const a=k.rr(0,6.283),q=Math.sqrt(k.rr(0,1));brocken(was,x+Math.cos(a)*q*rx,y+h*(1-q)*k.rr(.75,1.05),z+Math.sin(a)*q*rz,r*k.rr(.7,1.3))}};
 // Offener Trog. f von n = Fuellung
 const trog=(x,z,w,D,h,wall,what,f,n=2)=>{const t=.1;k.O();const ty=wall=='concrete'?'conc':'metal';for(const s of[-1,1]){k.box(x+s*(w/2-t/2),.06,z,t,h,D,wall,ty);k.box(x,.06,z+s*(D/2-t/2),w,h,t,wall,ty)}
  const a=w/2-t,b=D/2-t;k.quad([x-a,.1,z-b],[x+a,.1,z-b],[x+a,.1,z+b],[x-a,.1,z+b],'dark','flat');if(!f)return;k.eigen(1);const lv=.06+(h-.12)*f/n;k.seed(9);
  if(what=='quarz'){sandbett(k,x,lv,z,a,b,w>D);k.eigen(0);return}
  const c=Math.round(75*w*D*(.35+.65*f/n));for(let i=0;i<c;i++)brocken(what,x+k.rr(-1,1)*(a-.05),lv+k.rr(-.03,.05),z+k.rr(-1,1)*(b-.05),k.rr(.07,.11));k.eigen(0)};
 // Schraegfoerderer, offen
 const lift=(a,b,w=.4)=>{k.O();k.beam(a,b,w,.1,'steelD','metal');const l=Math.hypot(b[0]-a[0],b[2]-a[2]),nx=-(b[2]-a[2])/l*w*.52,nz=(b[0]-a[0])/l*w*.52;for(const s of[-1,1])k.beam([a[0]+nx*s,a[1]+.1,a[2]+nz*s],[b[0]+nx*s,b[1]+.1,b[2]+nz*s],.07,.16,'steel','metal')};
 // Rutsche wie an Mine und Muehle
 const rutsche=(a,b,w=.4,rand='chimBand')=>{k.O();k.beam(a,b,w,.05,'steelD','metal');const l=Math.hypot(b[0]-a[0],b[2]-a[2]),nx=-(b[2]-a[2])/l*w*.56,nz=(b[0]-a[0])/l*w*.56;for(const s of[-1,1])k.beam([a[0]+nx*s,a[1]+.06,a[2]+nz*s],[b[0]+nx*s,b[1]+.06,b[2]+nz*s],.075,.17,rand,'metal')};
 // Isolator am Gebaeuderand, q = Groesse
 const isolator=(x,z,q=1,y=0)=>{k.O();k.box(x,y,z,.26*q,.14*q,.26*q,'concrete','conc');k.beam([x,y+.12*q,z],[x,y+.4*q,z],.09*q,.09*q,'steelD','metal');for(let i=0;i<3;i++)k.cyl(x,y+(.36+i*.11)*q,z,(.125-.012*i)*q,.085*q,.085*q,'insul','flat',{seg:16});k.cyl(x,y+.68*q,z,.07*q,.07*q,.07*q,'copper','metal',{seg:12})};
 return{jaws,brocken,haufen,trog,lift,rutsche,isolator}}
// Punkt im Raum -> Spieleinheiten ab Ursprung (1 Feld = 64 x 50)
export const P=(x,y,z)=>[Math.round(x*64),Math.round((z*.78125-y*.6242)*64)];
