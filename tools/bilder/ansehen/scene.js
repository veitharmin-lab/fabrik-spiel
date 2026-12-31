import * as THREE from 'three';
import {RoundedBoxGeometry} from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
export const PAL=['ground','concrete','concreteD','steel','steelD','mineBody','mineRoof','coal','rubber','rail','brick','brickD','roofBoiler','turbine','turbineRoof','glass','window','windowDark','fire','cable','insul','copper','wood','wall1','wall2','wall3','roof1','roof2','roof3','leaf1','leaf2','leaf3','trunk','rock','grassA','grassB','coat','pants','skin','helmet','pack','drone','droneD','dark','trafo','chim','chimBand','white','pave','paveL','fire1','fire2','fire3','drone2','drone3','tanne1','tanne2','tanne3','palme1','palme2','duerr1','duerr2','kaktus','sandfels','bergfels','schilf1','schilf2','berggras1','berggras2','oliv1','oliv2','bohle1','bohle2','bohleD','dorn','staub','staubrohr','putz','putz2','rotdach','kuppel','markise','blech','blechD','asphalt','gehweg','strich','hof','hofD','glasD','serverlicht','rost','becken','erde','bluete1','bluete2','eisen','gestein','kupfererz','malachit','stahl','turm','blatt','glutkern','hofW','salz','lithium','zelle','kessel','mastix','rohr','blattL','spule','spuleD','salzD','f_haferkamp','f_luftikus','f_stromamt','f_kolossal','f_blitzblank','f_nordlicht','f_tiefgang','f_sternwerk','f_urgestein','f_sonnenhof','f_konsortium','see','seehell','schnee','weiss','solar','solar2','sandputz','rotholz','rotholzD','oel','feld1','feld2','gold','wiese','sandh','glasb','kork'];
export const T={flat:0,corr:1,brick:2,shingle:3,ground:4,coal:5,conc:6,wood:7,win:8,winD:9,cable:10,belt:11,leaf:12,fire:13,grate:14,metal:15,staub:16,erz:17,blatt:18,fluegel:19};
const V=(x,y,z)=>new THREE.Vector3(x,y,z);
export function kitApi(){return build({bevel:0,scene:'kit',tufts:0,tuftS:1})}
export function build(opt){
 const bev=opt.bevel, pos=[],nor=[],dat=[],uvs=[];
 let part=0,obj=0,eigen=0; const st=[new THREE.Matrix4()];
 let seed=7; const R=()=>{seed=(seed*16807)%2147483647;return seed/2147483647}; const rr=(a,b)=>a+(b-a)*R();
 const top=()=>st[st.length-1];
 const at=(x,y,z,ry,fn,s=1)=>{const m=new THREE.Matrix4().compose(V(x,y,z),new THREE.Quaternion().setFromEuler(new THREE.Euler(0,ry,0)),V(s,s,s));st.push(top().clone().multiply(m));fn();st.pop()};
 const O=()=>{obj++};
 function add(g,pal,type,o={}){ if(!o.same)part++; let m=top().clone(); if(o.m)m.multiply(o.m);
  const gg=g.index?g.toNonIndexed():g; const p=gg.attributes.position,n=gg.attributes.normal,uv=o.uv; const nm=new THREE.Matrix3().getNormalMatrix(m); const v=V(),w=V();
  const pi=PAL.indexOf(pal); if(pi<0)throw pal;
  for(let i=0;i<p.count;i++){v.fromBufferAttribute(p,i).applyMatrix4(m);w.fromBufferAttribute(n,i).applyMatrix3(nm).normalize();pos.push(v.x,v.y,v.z);nor.push(w.x,w.y,w.z);dat.push(pi,T[type],part%4096+eigen,obj);
   if(uv){const q=uv(gg.attributes.position,i,gg.attributes.uv);uvs.push(q[0],q[1])}else uvs.push(0,0)} }
 const box=(x,y,z,w,h,d,pal,type='flat',o={})=>{ const b=Math.min(o.b??.03,w/3,h/3,d/3);
  const g=bev&&b>.004?new RoundedBoxGeometry(w,h,d,2,b):new THREE.BoxGeometry(w,h,d); g.translate(x,y+h/2,z); add(g,pal,type,o)};
 const cyl=(x,y,z,r0,r1,h,pal,type='flat',o={})=>{const g=new THREE.CylinderGeometry(r1,r0,h,o.seg||28);if(o.rx)g.rotateX(o.rx);if(o.rz)g.rotateZ(o.rz);g.translate(x,y+((o.rx||o.rz)?0:h/2),z);add(g,pal,type,o)};
 const ball=(x,y,z,r,pal,type='flat',o={})=>{const g=new THREE.SphereGeometry(r,o.seg||18,o.seg?Math.ceil(o.seg*.7):12);if(o.s)g.scale(...o.s);g.translate(x,y,z);add(g,pal,type,o)};
 const beam=(a,b,w,h,pal,type='flat',o={})=>{const A=V(...a),B=V(...b),d=B.clone().sub(A),L=d.length();const z=d.clone().normalize();let up=Math.abs(z.y)>.98?V(0,0,1):V(0,1,0);const x=up.clone().cross(z).normalize();const y=z.clone().cross(x);const m=new THREE.Matrix4().makeBasis(x,y,z).setPosition(A.add(B).multiplyScalar(.5));
  const g=o.round?new THREE.CylinderGeometry(w,w,L,14).rotateX(Math.PI/2):(bev&&Math.min(w,h)>.05?new RoundedBoxGeometry(w,h,L,1,Math.min(w,h)*.2):new THREE.BoxGeometry(w,h,L)); add(g,pal,type,{...o,m})};
 // coal lump
 const lump=(x,y,z,r,o={})=>{const g=new THREE.IcosahedronGeometry(r,0);g.scale(rr(.8,1.25),rr(.6,.9),rr(.8,1.2));g.rotateY(rr(0,6));g.rotateX(rr(-.4,.4));g.translate(x,y,z);add(g,o.pal||'coal',o.type||'coal',o)};
 const heap=(x,y,z,rx,rz,h,n,r=.085)=>{for(let i=0;i<n;i++){const a=R()*6.283,q=Math.sqrt(R());lump(x+Math.cos(a)*q*rx,y+h*(1-q)*rr(.75,1.05),z+Math.sin(a)*q*rz,r*rr(.7,1.3))}};
 const quad=(a,b,c,d,pal,type,o={})=>{const g=new THREE.BufferGeometry();g.setAttribute('position',new THREE.Float32BufferAttribute([...a,...b,...c,...a,...c,...d],3));g.computeVertexNormals();const n=g.attributes.normal;if(n.getY(0)<0)for(let i=0;i<6;i++)n.setXYZ(i,-n.getX(i),-n.getY(i),-n.getZ(i));add(g,pal,type,o)};
 // ---------- belt path
 function belt(pts){O(); const P=[];let L=0;
  for(let i=0;i<pts.length;i++){const p=pts[i]; if(i==0||i==pts.length-1){P.push(p);continue}
   const a=pts[i-1],b=pts[i+1],r=.5; const da=[Math.sign(a[0]-p[0]),Math.sign(a[1]-p[1])],db=[Math.sign(b[0]-p[0]),Math.sign(b[1]-p[1])];
   const cx=p[0]+(da[0]+db[0])*r,cz=p[1]+(da[1]+db[1])*r; for(let k=0;k<=10;k++){const t=k/10*Math.PI/2; P.push([cx-da[0]*r*Math.sin(t)-db[0]*r*Math.cos(t), cz-da[1]*r*Math.sin(t)-db[1]*r*Math.cos(t)])}}
  const N=P.map((p,i)=>{const a=P[Math.max(0,i-1)],b=P[Math.min(P.length-1,i+1)];const dx=b[0]-a[0],dz=b[1]-a[1],l=Math.hypot(dx,dz);return[-dz/l,dx/l]});
  const D=[0];for(let i=1;i<P.length;i++)D.push(D[i-1]+Math.hypot(P[i][0]-P[i-1][0],P[i][1]-P[i-1][1]));
  const off=(i,o,y)=>[P[i][0]+N[i][0]*o,y,P[i][1]+N[i][1]*o];
  const strip=(o1,y1,o2,y2,pal,type,uvb)=>{part++;for(let i=0;i<P.length-1;i++)quad(off(i,o1,y1),off(i+1,o1,y1),off(i+1,o2,y2),off(i,o2,y2),pal,type,{same:1,uv:uvb?(q,k)=>{const kk=[0,1,2,0,2,3][k];return[(kk==1||kk==2)?D[i+1]:D[i],(kk>=2)?o2:o1]}:null})};
  const sideS=(o,y1,y2,pal)=>{part++;for(let i=0;i<P.length-1;i++){const a=off(i,o,y1),b=off(i+1,o,y1),c=off(i+1,o,y2),d=off(i,o,y2);const g=new THREE.BufferGeometry();g.setAttribute('position',new THREE.Float32BufferAttribute([...a,...b,...c,...a,...c,...d],3));const s=Math.sign(o);const nn=[];for(let k=0;k<6;k++){const j=[i,i+1,i+1,i,i+1,i][k];nn.push(N[j][0]*s,0,N[j][1]*s)}g.setAttribute('normal',new THREE.Float32BufferAttribute(nn,3));add(g,pal,'metal',{same:1})}};
  strip(-.36,.2,.36,.2,'rubber','belt',true);
  for(const s of[-1,1]){strip(.36*s,.27,.45*s,.27,'rail','metal');sideS(.45*s,.27,.1,'rail');sideS(.36*s*.999,.2,.27,'steelD')}
  // legs + roller stubs
  for(let d=.35;d<D.at(-1);d+=.5){let i=D.findIndex(v=>v>d)-1;if(i<0)i=0;const f=(d-D[i])/(D[i+1]-D[i]);const x=P[i][0]+(P[i+1][0]-P[i][0])*f,z=P[i][1]+(P[i+1][1]-P[i][1])*f;for(const s of[-1,1]){box(x+N[i][0]*.42*s,0,z+N[i][1]*.42*s,.07,.14,.07,'steelD','metal',{b:.0})}}
  return{at:d=>{let i=D.findIndex(v=>v>d)-1;if(i<0)i=0;const f=(d-D[i])/(D[i+1]-D[i]);return[P[i][0]+(P[i+1][0]-P[i][0])*f,P[i][1]+(P[i+1][1]-P[i][1])*f,N[i]]},len:D.at(-1)}}
 function coalOn(b,from,to,step){for(let d=from;d<to;d+=step*rr(.8,1.25)){const[x,z,n]=b.at(d);const o=rr(-.2,.2);lump(x+n[0]*o,.25,z+n[1]*o,rr(.075,.12))}}
 // ---------- mine 2x2, Ausgabe nach +z
 function mine(x,z,flip){O();at(x,0,z,0,()=>{
  box(0,0,0,1.96,.14,1.96,'concrete','conc');
  const px=flip?.4:.34,pz=flip?.3:-.2;
  for(const s of[-1,1]){box(px+s*.52,.12,pz,.1,.2,1.14,'steelD','metal');box(px,.12,pz+s*.52,1.14,.2,.1,'steelD','metal')}
  quad([px-.48,.145,pz-.48],[px+.48,.145,pz-.48],[px+.48,.145,pz+.48],[px-.48,.145,pz+.48],'dark','flat');
  heap(px,.13,pz,.42,.42,.16,34,.09);
  const h=1.95; for(const sx of[-1,1])for(const sz of[-1,1])beam([px+sx*.5,.3,pz+sz*.5],[px+sx*.17,h,pz+sz*.15],.085,.085,'mineBody','metal');
  for(const t of[.33,.66]){const w=.5-(.33*t),d=.5-(.35*t),y=.3+(h-.3)*t;for(const s of[-1,1]){beam([px-w,y,pz+s*d],[px+w,y,pz+s*d],.055,.055,'mineBody','metal');beam([px+s*w,y,pz-d],[px+s*w,y,pz+d],.055,.055,'mineBody','metal')}}
  {const y0=.3+(h-.3)*.33,y1=.3+(h-.3)*.66;for(const s of[-1,1]){beam([px-.39*s,y0,pz+.385],[px+.27*s,y1,pz+.27],.035,.035,'mineBody','metal')}}
  box(px,h,pz,.5,.07,.46,'mineBody','metal');
  for(const s of[-1,1])beam([px+s*.0,h+.05,pz+s*.13],[px,h+.36,pz+s*.13],.09,.05,'mineBody','metal');
  {const g=new THREE.TorusGeometry(.31,.04,8,32);g.translate(px,h+.36,pz);add(g,'steelD','metal');for(let i=0;i<3;i++){const a=i*Math.PI/3+.3;beam([px-Math.cos(a)*.3,h+.36-Math.sin(a)*.3,pz],[px+Math.cos(a)*.3,h+.36+Math.sin(a)*.3,pz],.03,.03,'steelD','metal')}cyl(px,h+.36,pz,.06,.06,.34,'steelD','metal',{rx:Math.PI/2,seg:14})}
  beam([px+.0,h,pz],[px+.0,.3,pz],.02,.02,'steelD','metal',{round:1});
  // Seil zur Winde
  beam([px-.31,h+.36,pz],flip?[-.52,.85,.6]:[-.62,.95,-.35],.013,.013,'steelD','metal',{round:1});
  // Windenhaus
  if(flip){box(-.55,.13,.58,.72,.6,.62,'mineRoof','corr');{const g=new THREE.BoxGeometry(.84,.06,.74);add(g,'mineBody','flat',{m:new THREE.Matrix4().makeRotationZ(.1).setPosition(-.55,.78,.58)})}
   box(-.55,.27,.895,.26,.26,.02,'windowDark','winD',{b:0});box(-.52,.76,.5,.15,.14,.15,'steelD','metal');
   beam([-.02,.5,-.02],[-.62,.44,-.02],.44,.05,'steelD','metal');beam([.0,.56,.2],[-.68,.5,.2],.05,.2,'mineBody','metal');beam([-.7,.5,.2],[-.7,.5,-.26],.05,.2,'mineBody','metal');beam([.0,.56,-.26],[-.18,.54,-.26],.05,.2,'mineBody','metal');
   beam([-.44,.43,-.2],[-.44,.28,-1.1],.5,.05,'steelD','metal');for(const s of[-1,1])beam([-.44+s*.26,.5,-.22],[-.44+s*.26,.36,-1.12],.05,.2,'mineBody','metal');
   for(let i=0;i<8;i++)lump(-.02-i*.065,.56-i*.008,rr(-.18,.12),rr(.07,.11));for(let i=0;i<14;i++){const t=i/14;lump(-.44+rr(-.17,.17),.5-.14*t,-.15-.95*t,rr(.07,.11))}return}
  box(-.63,.13,-.3,.58,.72,1.2,'mineRoof','corr'); 
  {const g=new THREE.BoxGeometry(.7,.06,1.32);const m=new THREE.Matrix4().makeRotationZ(.14).setPosition(-.63,.92,-.3);add(g,'mineBody','flat',{m})}
  box(-.63,.3,.305,.26,.3,.02,'windowDark','winD',{b:0});box(-.63,.9,-.55,.16,.16,.16,'steelD','metal');
  // Schuette
  const A=[px,.40,.28],B=[px,.27,1.1];beam(A,B,.5,.05,'steelD','metal');
  for(const s of[-1,1])beam([px+s*.26,.49,.28],[px+s*.26,.36,1.12],.055,.2,'mineBody','metal');
  for(let i=0;i<13;i++){const t=i/13+rr(-.03,.03);lump(px+rr(-.17,.17),.46-.13*t,.3+.8*t,rr(.07,.11))}
  // Kisten/Ablage
  box(-.72,.13,.68,.3,.2,.34,'wood','wood');box(-.36,.13,.74,.22,.14,.24,'steel','metal');
 })}
 const insul=(x,y,z,h=.3,r=.07)=>{for(let i=0;i<4;i++)cyl(x,y+i*h/4,z,r,r*.72,h/4*.72,'insul','flat',{seg:16});cyl(x,y,z,r*.4,r*.4,h,'steelD','metal',{seg:10})};
 // ---------- Kabel mit Durchhang. state 0 tot 1 wenig 2 voll 3 ueberlast
 function cable(a,b,sag,state,rad=.05,u0=0){O();const n=Math.max(16,Math.round(Math.hypot(b[0]-a[0],b[2]-a[2])*8));const pts=[];for(let i=0;i<=n;i++){const t=i/n;pts.push(V(a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t-sag*4*t*(1-t),a[2]+(b[2]-a[2])*t))}
  const c=new THREE.CatmullRomCurve3(pts);const L=c.getLength();const g=new THREE.TubeGeometry(c,n*2,rad,8,false);add(g,'cable','cable',{uv:(p,i,uv)=>[u0+uv.getX(i)*L,state]});return u0+L}
 function mast(x,z,h=2.1,ry=0){O();at(x,0,z,ry,()=>{box(0,0,0,.5,.12,.5,'concrete','conc');beam([-.13,.1,0],[-.045,h,0],.075,.075,'steel','metal');beam([.13,.1,0],[.045,h,0],.075,.075,'steel','metal');
  for(let i=0;i<4;i++){const t0=i/4,t1=(i+1)/4;const s=i%2?1:-1;const w=t=>.13-.085*t;beam([s*w(t0),.1+(h-.1)*t0,0],[-s*w(t1),.1+(h-.1)*t1,0],.03,.03,'steel','metal')}
  box(0,h-.02,0,.24,.07,.16,'steel','metal');insul(0,h+.04,0,.3,.08)});return[x,h+.38,z]}
 function pole(x,z,h=1.25){O();cyl(x,0,z,.05,.035,h,'wood','wood',{seg:10});box(x,h-.1,z,.3,.05,.05,'wood','wood');insul(x,h,z,.14,.045);return[x,h+.17,z]}
 // ---------- Kraftwerk 6x5
 function plant(x,z){O();at(x,0,z,0,()=>{
  box(3,0,2.5,5.96,.1,4.96,'concreteD','conc');
  // Kohlebunker offen
  const bx=.95,bz=3.9;for(const s of[-1,1])box(bx+.05,.08,bz+s*.66,1.62,.62,.16,'concrete','conc');box(bx+.8,.08,bz,.16,.62,1.44,'concrete','conc');
  quad([.2,.11,bz-.58],[bx+.72,.11,bz-.58],[bx+.72,.11,bz+.58],[.2,.11,bz+.58],'dark','flat');
  // Einlaufbacken: weiten sich zum Band
  for(const s of[-1,1])beam([-.12,.36,bz+s*.56],[.3,.5,bz+s*.66],.13,.5,'steelD','metal');
  cyl(.12,.24,bz,.1,.1,.78,'steel','metal',{rx:Math.PI/2,seg:16});
  heap(bx+.15,.12,bz,.62,.55,.42,95,.1);
  // Kesselhaus
  box(1.75,.08,1.35,2.7,2.55,1.9,'brick','brick');
  for(const px of[.42,1.32,2.2,3.08])box(px,.08,2.3,.15,2.6,.12,'brickD','brick',{b:.015});
  box(1.75,2.6,1.35,2.86,.13,2.06,'concrete','conc');box(1.75,2.72,1.25,2.5,.05,1.65,'roofBoiler','flat');
  box(1.95,2.75,1.15,1.6,.42,.72,'roofBoiler','corr');box(1.95,3.16,1.15,1.72,.06,.86,'steelD','metal');
  for(const vx of[1.45,1.95,2.45])box(vx,2.86,1.52,.34,.18,.02,'windowDark','winD',{b:0});
  for(const wx of[1.77,2.65])for(const k of[-1,1])box(wx+k*.17,1.45,2.305,.2,.8,.02,'windowDark','winD',{b:0});
  // Feuerung
  box(2.2,.1,2.36,1.5,.72,.16,'steelD','metal');for(const fx of[1.77,2.2,2.63]){box(fx,.24,2.45,.3,.34,.03,'dark','flat',{b:0});box(fx,.3,2.468,.2,.16,.01,'fire','fire',{b:0})}
  // Schraegaufzug vom Bunker aufs Kesselhaus
  {const a=[.95,.62,3.35],b=[.95,2.86,2.15];beam(a,b,.62,.12,'steelD','metal');for(const s of[-1,1])beam([.95+s*.31,.72,3.38],[.95+s*.31,2.98,2.17],.08,.24,'steel','metal');
   for(let i=0;i<24;i++){const t=i/24;lump(.95+rr(-.17,.17),.74+2.24*t,3.35-1.2*t,rr(.06,.1))}
   box(.95,2.72,1.75,.86,.62,.8,'steel','corr');{const g=new THREE.BoxGeometry(.98,.06,.96);add(g,'roofBoiler','flat',{m:new THREE.Matrix4().makeRotationX(.16).setPosition(.95,3.38,1.75)})}
   box(.95,2.8,2.155,.62,.34,.02,'dark','flat',{b:0}); for(const s of[-1,1]){beam([.95+s*.3,.1,2.95],[.95+s*.3,1.3,2.95],.07,.07,'steelD','metal')}}
  // Schornstein
  box(4.05,.08,1.0,1.15,.5,1.15,'brickD','brick');cyl(4.05,.55,1.0,.44,.29,5.0,'chim','brick',{seg:40});for(const y of[1.6,2.9,4.2])cyl(4.05,y,1.0,.44-.03*(y-.55)+.025,.44-.03*(y-.55)+.02,.07,'steelD','metal',{seg:40});cyl(4.05,5.42,1.0,.36,.36,.2,'chimBand','brick',{seg:40});cyl(4.05,5.63,1.0,.24,.24,.004,'dark','flat',{seg:30});
  beam([3.0,1.0,1.0],[3.8,1.0,1.0],.42,.42,'steelD','metal');
  // Dampfrohr Kessel -> Turbine
  {const c=new THREE.CatmullRomCurve3([V(3.0,1.95,1.95),V(3.35,1.95,1.95),V(3.5,1.95,2.0),V(3.56,1.95,2.15),V(3.56,1.95,2.75),V(3.56,1.88,2.95),V(3.56,1.7,3.0),V(3.56,1.2,3.0)],false,'catmullrom',.2);add(new THREE.TubeGeometry(c,60,.14,18,false),'copper','metal');
   for(const p of[[3.12,1.95,1.95]])cyl(p[0],p[1],p[2],.18,.18,.07,'steel','metal',{rz:Math.PI/2});cyl(3.56,1.32,3.0,.2,.2,.08,'steel','metal');cyl(3.56,1.95,2.45,.18,.18,.07,'steel','metal',{rx:Math.PI/2})}
  // Turbinenhalle
  box(3.35,.08,3.35,2.6,.95,1.5,'turbine','flat');for(let i=0;i<5;i++)box(2.12+i*.615,.08,4.1,.1,.98,.08,'concrete','conc',{b:.01});
  for(let i=0;i<4;i++)box(2.43+i*.615,.3,4.105,.36,.5,.02,'windowDark','winD',{b:0});
  {const g=new THREE.CylinderGeometry(.95,.95,2.72,40,1,false,Math.PI/2-.93,1.86);g.rotateZ(Math.PI/2);g.rotateX(0);const g2=new THREE.CylinderGeometry(.98,.98,2.74,48,1,false,0,Math.PI*2);g2.rotateZ(Math.PI/2);g2.scale(1,.5,.82);g2.translate(3.35,.98,3.35);add(g2,'turbineRoof','corr')}
  for(const sx of[2.55,4.25])cyl(sx,1.42,3.35,.12,.12,.16,'steelD','metal',{seg:18});
  // Generator: rundes Gehaeuse mit Kupferring zwischen Halle und Trafo
  cyl(4.88,.55,3.35,.42,.42,.55,'steel','metal',{rz:Math.PI/2,seg:36});cyl(4.82,.55,3.35,.45,.45,.09,'copper','metal',{rz:Math.PI/2,seg:36});cyl(5.0,.55,3.35,.45,.45,.09,'copper','metal',{rz:Math.PI/2,seg:36});box(4.88,.08,3.35,.6,.2,.8,'concrete','conc');
  // Trafo mit Kuehlrippen
  box(5.52,.1,3.4,.5,.72,.72,'trafo','flat');for(let i=0;i<6;i++)box(5.31+i*.085,.18,3.83,.035,.56,.16,'trafo','flat',{b:.008});cyl(5.52,1.0,3.12,.11,.11,.56,'trafo','flat',{rz:Math.PI/2,seg:18});
  for(let i=0;i<3;i++)insul(5.36+i*.16,.82,3.5,.3,.055);
  // Portal
  for(const s of[-1,1]){beam([5.55+s*.34,.1,4.42],[5.55+s*.3,1.95,4.42],.08,.08,'steel','metal');box(5.55+s*.34,.08,4.42,.2,.12,.2,'concrete','conc')}
  box(5.55,1.92,4.42,.86,.09,.13,'steel','metal');insul(5.55,2.0,4.42,.32,.09);
 });
  for(let i=0;i<3;i++)cable([x+5.36+i*.16,1.13,z+3.5],[x+5.55+(i-1)*.02,2.32,z+4.42],.06,2,.022);
  return[x+5.55,2.36,z+4.42]}
 // ---------- Haeuser
 function house(x,z,w,d,h,ridgeZ,wall,roof,lit){O();at(x,0,z,0,()=>{const rh=(ridgeZ?w:d)*.42;
  box(0,0,0,w+.08,.09,d+.08,'concrete','conc');box(0,.05,0,w,h,d,wall,'flat',{b:.012});
  const W=ridgeZ?w:d,Ln=ridgeZ?d:w;const s=new THREE.Shape([new THREE.Vector2(-W/2,0),new THREE.Vector2(W/2,0),new THREE.Vector2(0,rh)]);const g=new THREE.ExtrudeGeometry(s,{depth:Ln-.02,bevelEnabled:false});g.translate(0,0,-Ln/2+.01);if(!ridgeZ)g.rotateY(Math.PI/2);g.translate(0,h+.05,0);add(g,wall,'flat');
  const sl=Math.hypot(W/2,rh)+.13,ang=Math.atan2(rh,W/2);for(const k of[-1,1]){const b=new THREE.BoxGeometry(sl,.06,Ln+.2);const m=new THREE.Matrix4().makeRotationZ(-k*ang).setPosition(k*(W/4+.045),h+.05+rh/2-.02,0);const mm=ridgeZ?m:new THREE.Matrix4().makeRotationY(Math.PI/2).multiply(m);add(b,roof,'shingle',{m:mm,uv:(p,i)=>[p.getX(i),p.getZ(i)]})}
  const wt=lit?['window','win']:['windowDark','winD'];const nW=Math.max(1,Math.round(w/.42));const door=Math.floor(nW/2);
  for(let i=0;i<nW;i++){const wx=(i-(nW-1)/2)*(w/nW);if(i==door&&h<1.1){box(wx,.08,d/2+.01,.19,.38,.03,'wood','wood',{b:0});continue}
   const on=lit&&R()<.78;box(wx,h*.42,d/2+.004,.2,.25,.02,'white','flat',{b:0});box(wx,h*.42+.025,d/2+.012,.15,.2,.02,on?wt[0]:'windowDark',on?wt[1]:'winD',{b:0});if(h>1.1)box(wx,.16,d/2+.012,i==door?.2:.15,i==door?.36:.2,.02,i==door?'wood':(on?wt[0]:'windowDark'),i==door?'wood':(on?wt[1]:'winD'),{b:0})}
  if(ridgeZ&&w>.95)box(0,h+.13,d/2+.0,.15,.18,.02,lit?wt[0]:'windowDark',lit?wt[1]:'winD',{b:0});
  const cx=ridgeZ?w*.2:w*.27,cz=ridgeZ?-d*.2:-d*.12;box(cx,h+rh*.35,cz,.14,rh*.65+.25,.14,'brickD','brick',{b:.01});box(cx,h+rh+.24,cz,.18,.04,.18,'concrete','conc',{b:0})})}
 function substation(x,z){O();at(x,0,z,0,()=>{box(0,0,0,.95,.1,.95,'concrete','conc');box(0,.08,0,.72,1.5,.72,'wall1','brick');box(0,1.5,0,.82,.08,.82,'concrete','conc');const g=new THREE.ConeGeometry(.66,.5,4);g.rotateY(Math.PI/4);g.translate(0,1.82,0);const g1=g.toNonIndexed();g1.computeVertexNormals();add(g1,'roof2','shingle',{uv:(p,i)=>[p.getY(i),p.getX(i)]});box(0,.1,.37,.3,.6,.02,'steelD','metal',{b:0});for(let i=0;i<4;i++)box(0,.2+i*.11,.385,.22,.03,.02,'steel','metal',{b:0});box(0,1.0,.37,.34,.2,.02,'steelD','grate',{b:0});
   box(-.52,1.42,0,.34,.07,.12,'steel','metal');insul(-.6,1.48,0,.3,.075);box(.52,1.32,0,.34,.06,.1,'steel','metal');insul(.6,1.37,0,.18,.05);box(0,1.3,.46,.1,.06,.3,'steel','metal');insul(0,1.35,.56,.18,.05)});
  return{in:[x-.6,1.82,z],e:[x+.6,1.58,z],s:[x,1.56,z+.56]}}
 function tree(x,z,s,kind,pals=['leaf1','leaf2','leaf3']){O();at(x,0,z,rr(0,6),()=>{const pal=pals[Math.floor(R()*3)];cyl(0,0,0,.07,.05,.7,'trunk','wood',{seg:8});part++;
  if(kind){const g=new THREE.ConeGeometry(.43,1.45,14);g.translate(0,1.02,0);add(g,pal,'leaf',{same:1})}else ball(0,.95,0,.47,pal,'leaf',{same:1,s:[1,.84,1]});
  const G=(X,Y,Z,r)=>{const g=new THREE.IcosahedronGeometry(r,1);g.scale(1,.8,1);const n=g.attributes.normal,p=g.attributes.position;g.translate(X,Y,Z);for(let i=0;i<p.count;i++){const v=V(p.getX(i),(p.getY(i)-.75)*1.0,p.getZ(i)).normalize().multiplyScalar(.75).add(V(n.getX(i),n.getY(i),n.getZ(i)).multiplyScalar(.45)).normalize();n.setXYZ(i,v.x,v.y,v.z)}add(g,pal,'leaf',{same:1})};
  if(kind){for(let l=0;l<7;l++){const y=.35+l*.2,rad=.5*(1-l/7.4);const n=Math.ceil(rad*26)+3;for(let i=0;i<n;i++){const a=i/n*6.283+l;G(Math.cos(a)*rad*rr(.8,1.05),y-rr(0,.05),Math.sin(a)*rad*rr(.8,1.05),.105)}}G(0,1.75,0,.07)}
  else for(let i=0;i<170;i++){const y=1-1.5*(i/170),r=Math.sqrt(Math.max(0,1-y*y)),a=i*2.4;G(Math.cos(a)*r*.5*rr(.85,1.1),.98+y*.42*rr(.9,1.1),Math.sin(a)*r*.5*rr(.85,1.1),rr(.07,.125))}},s)}
 function rock(x,z,s,pal='rock'){O();const g=new THREE.IcosahedronGeometry(s,1);const p=g.attributes.position;for(let i=0;i<p.count;i++){const h=Math.sin(p.getX(i)*9+x)*Math.cos(p.getZ(i)*8+z)*.12+1;p.setXYZ(i,p.getX(i)*h,p.getY(i)*.6*h,p.getZ(i)*h)}g.computeVertexNormals();g.translate(x,s*.15,z);add(g,pal,'conc')}
 // ---------- Figur (Blick nach vorn-rechts), ca. 1.15 hoch
 function figure(x,z,ry){O();at(x,0,z,ry,()=>{
  for(const s of[-1,1]){beam([s*.085,.1,s*.03],[s*.075,.42,0],.075,.075,'pants','flat',{round:1});ball(s*.085,.06,s*.03+.035,.085,'dark','flat',{s:[.95,.75,1.45]})}
  {const g=new THREE.CapsuleGeometry(.155,.2,6,20);g.scale(1.08,1,.82);g.translate(0,.6,0);add(g,'coat','flat')}cyl(0,.43,0,.185,.165,.1,'coat','flat');
  cyl(0,.5,0,.172,.172,.045,'pack','flat');
  beam([-.17,.7,0],[-.24,.46,.08],.058,.058,'coat','flat',{round:1});ball(-.245,.43,.09,.058,'pack');
  beam([.17,.7,0],[.27,.55,.17],.058,.058,'coat','flat',{round:1});ball(.285,.54,.2,.058,'pack');
  // Werkzeug: Hacke
  beam([.29,.24,.2],[.29,.98,.22],.02,.02,'wood','wood',{round:1});beam([.1,.95,.22],[.29,1.0,.22],.05,.04,'steel','metal');beam([.29,1.0,.22],[.46,.94,.22],.05,.04,'steel','metal');
  box(0,.48,-.2,.27,.33,.16,'pack','flat',{b:.05});cyl(0,.84,-.2,.05,.05,.3,'wood','wood',{rz:Math.PI/2,seg:12});
  ball(0,.9,.045,.135,'skin','flat');for(const s of[-1,1])ball(s*.05,.915,.172,.017,'dark','flat',{seg:8});ball(0,1.0,-.03,.148,'helmet','flat',{s:[1,.78,1]});cyl(0,.985,-.02,.165,.158,.022,'helmet','flat');box(0,1.02,.105,.07,.05,.04,'steel','metal',{b:.01});
 },1.05)}
 function drone(x,y,z){O();at(x,y,z,.2,()=>{ball(0,0,0,.21,'drone','flat',{s:[1.15,.72,1]});cyl(0,-.03,0,.247,.247,.035,'droneD','metal');for(const sx of[-1,1])for(const sz of[-1,1]){beam([sx*.14,.05,sz*.12],[sx*.34,.12,sz*.26],.03,.03,'droneD','metal');const g=new THREE.TorusGeometry(.13,.018,6,26);g.rotateX(Math.PI/2);g.translate(sx*.36,.14,sz*.28);add(g,'droneD','metal');beam([sx*.36-.11,.145,sz*.28-.04],[sx*.36+.11,.145,sz*.28+.04],.022,.008,'steel','metal')}
   ball(.02,.0,.175,.07,'dark','flat');ball(.02,.0,.2,.045,'glass','metal');
   for(const s of[-1,1]){beam([s*.1,-.1,.03],[s*.13,-.3,.03],.022,.022,'droneD','metal');}
   box(0,-.42,.03,.42,.14,.3,'rail','metal',{b:.01});box(0,-.285,.03,.42,.01,.2,'rubber','flat',{b:0});})}
 const tuft=(x,z,s,pa='grassA',pb='grassB')=>{const pal=R()<.5?pa:pb;part++;const n=4+Math.floor(R()*3);const g=new THREE.BufferGeometry(),a=[],nn=[];for(let i=0;i<n;i++){const an=rr(-1.1,1.1),h=s*rr(.12,.24),bx=x+rr(-.07,.07)*s,bz=z+rr(-.04,.04)*s,w=.016*s+.004;a.push(bx-w,0,bz,bx+w,0,bz,bx+Math.sin(an)*h*.7,h,bz+rr(-.03,.03));for(let k=0;k<3;k++)nn.push(0,1,0)}g.setAttribute('position',new THREE.Float32BufferAttribute(a,3));g.setAttribute('normal',new THREE.Float32BufferAttribute(nn,3));add(g,pal,'leaf',{same:1})};
 const ground=(x0,z0,x1,z1)=>quad([x0,0,z0],[x1,0,z0],[x1,0,z1],[x0,0,z1],'ground','ground');
 if(opt.scene=='kit'){
  const k={P:V,add,eigen:v=>{eigen=v?8192:0},
   // Platte von a nach b, Breite wa->wb, Dicke t, n = Richtung der flachen Seite
   platte:(a,b,wa,wb,t,n,pal,type='flat',o={})=>{const A=V(...a),B=V(...b),d=B.clone().sub(A).normalize(),N=V(...n).normalize(),q=d.clone().cross(N).normalize();const c=(P,w,s,h)=>P.clone().addScaledVector(q,s*w/2).addScaledVector(N,h*t/2);const pts=[c(A,wa,-1,-1),c(A,wa,1,-1),c(A,wa,1,1),c(A,wa,-1,1),c(B,wb,-1,-1),c(B,wb,1,-1),c(B,wb,1,1),c(B,wb,-1,1)];const M=A.clone().add(B).multiplyScalar(.5);const F=[[0,1,2,3],[4,5,6,7],[0,1,5,4],[1,2,6,5],[2,3,7,6],[3,0,4,7]];const pp=[],nn=[];for(const f of F){const[p0,p1,p2,p3]=f.map(i=>pts[i]);const m=p1.clone().sub(p0).cross(p2.clone().sub(p0));if(m.length()<1e-9)continue;m.normalize();if(m.dot(p0.clone().add(p2).multiplyScalar(.5).sub(M))<0)m.negate();for(const p of[p0,p1,p2,p0,p2,p3]){pp.push(p.x,p.y,p.z);nn.push(m.x,m.y,m.z)}}const g=new THREE.BufferGeometry();g.setAttribute('position',new THREE.Float32BufferAttribute(pp,3));g.setAttribute('normal',new THREE.Float32BufferAttribute(nn,3));add(g,pal,type,o)},
   // Pyramidenstumpf mit flachen Seiten, unten w0 x d0, oben w1 x d1, oben um ox,oz versetzt
   stumpf:(x,y,z,w0,d0,w1,d1,h,pal,type='flat',ox=0,oz=0)=>{const q=(sx,sz,t)=>[x+(t?ox:0)+sx*(t?w1:w0)/2,y+(t?h:0),z+(t?oz:0)+sz*(t?d1:d0)/2];const C=[[-1,-1],[1,-1],[1,1],[-1,1]];part++;for(let i=0;i<4;i++){const a=C[i],b=C[(i+1)%4];const p=[q(...a,0),q(...b,0),q(...b,1),q(...a,1)].map(v=>V(...v));const n=p[1].clone().sub(p[0]).cross(p[2].clone().sub(p[0])).normalize();const o=p[0].clone().add(p[1]).multiplyScalar(.5).sub(V(x,y,z));if(n.x*o.x+n.z*o.z<0)n.negate();const g=new THREE.BufferGeometry();g.setAttribute('position',new THREE.Float32BufferAttribute([0,1,2,0,2,3].flatMap(j=>[p[j].x,p[j].y,p[j].z]),3));g.setAttribute('normal',new THREE.Float32BufferAttribute([0,1,2,3,4,5].flatMap(()=>[n.x,n.y,n.z]),3));add(g,pal,type)}quad(q(-1,-1,1),q(1,-1,1),q(1,1,1),q(-1,1,1),pal,type)},
   // Flache Scholle: beliebiges konvexes Vieleck (Punkte [x,z]), Hoehe h, oben um f kleiner
   scholle:(pts,h,f,pal,type)=>{const n=pts.length,cx=pts.reduce((s,p)=>s+p[0],0)/n,cz=pts.reduce((s,p)=>s+p[1],0)/n,o=pts.map(p=>[cx+(p[0]-cx)*f,cz+(p[1]-cz)*f]),pp=[],nn=[];for(let i=0;i<n;i++){const j=(i+1)%n;for(const p of[[cx,cz],o[i],o[j]]){pp.push(p[0],h,p[1]);nn.push(0,1,0)}const a=pts[i],b=pts[j];let q=[b[1]-a[1],a[0]-b[0]];const l=Math.hypot(...q)||1;q=q.map(v=>v/l);if(q[0]*(a[0]-cx)+q[1]*(a[1]-cz)<0)q=q.map(v=>-v);for(const[p,y]of[[a,0],[b,0],[o[j],h],[a,0],[o[j],h],[o[i],h]]){pp.push(p[0],y,p[1]);nn.push(q[0]*.9,.44,q[1]*.9)}}const g=new THREE.BufferGeometry();g.setAttribute('position',new THREE.Float32BufferAttribute(pp,3));g.setAttribute('normal',new THREE.Float32BufferAttribute(nn,3));add(g,pal,type)},
   box,cyl,ball,beam,lump,heap,quad,at,O,rr,rock,tuft,tree,part:()=>part++,seed:v=>{seed=v*7919%2147483647},
   torus:(x,y,z,r,t,pal,flat)=>{const g=new THREE.TorusGeometry(r,t,8,30);if(flat)g.rotateX(Math.PI/2);g.translate(x,y,z);add(g,pal,'metal')},
   capsule:(x,y,z,r,l,pal)=>{const g=new THREE.CapsuleGeometry(r,l,6,20);g.scale(1.08,1,.82);g.translate(x,y,z);add(g,pal,'flat')},
   tube:(pts,r,pal,type,uvf)=>{const c=new THREE.CatmullRomCurve3(pts.map(p=>V(...p)));const g=new THREE.TubeGeometry(c,Math.max(24,pts.length*4),r,10,false);add(g,pal,type,uvf?{uv:(p,i,uv)=>uvf(uv.getX(i))}:{})},
   barrel:(x,y,z,w,D,pal)=>{const g=new THREE.CylinderGeometry(D/2,D/2,w,36,1,false);g.rotateZ(Math.PI/2);g.scale(1,.62,1);g.translate(x,y,z);add(g,pal,'corr')},
   side:(lo,hi,s,pal,type)=>{part++;for(let i=0;i<lo.length-1;i++){const a=lo[i],b=lo[i+1],c=hi[i+1],d=hi[i];const g=new THREE.BufferGeometry();g.setAttribute('position',new THREE.Float32BufferAttribute([...a,...b,...c,...a,...c,...d],3));const dx=b[0]-a[0],dz=b[2]-a[2],l=Math.hypot(dx,dz)||1;const n=[-dz/l*s,0,dx/l*s];g.setAttribute('normal',new THREE.Float32BufferAttribute([...n,...n,...n,...n,...n,...n],3));add(g,pal,type,{same:1})}},
   gable:(x,y,z,w,D,rz,wall,roof)=>{const W=rz?w:D,Ln=rz?D:w,rh=W*.42;const s=new THREE.Shape([new THREE.Vector2(-W/2,0),new THREE.Vector2(W/2,0),new THREE.Vector2(0,rh)]);const g=new THREE.ExtrudeGeometry(s,{depth:Ln-.02,bevelEnabled:false});g.translate(0,0,-Ln/2+.01);if(!rz)g.rotateY(Math.PI/2);g.translate(x,y,z);add(g,wall,'flat');const sl=Math.hypot(W/2,rh)+.08,an=Math.atan2(rh,W/2);for(const q of[-1,1]){const b=new THREE.BoxGeometry(sl,.06,Ln+.1);const m=new THREE.Matrix4().makeRotationZ(-q*an).setPosition(q*(W/4+.03),rh/2,0);const mm=new THREE.Matrix4().makeTranslation(x,y,z).multiply(rz?m:new THREE.Matrix4().makeRotationY(Math.PI/2).multiply(m));add(b,roof,'shingle',{m:mm,uv:(p,i)=>[p.getX(i),p.getZ(i)]})}},
   ground:()=>{const o=obj;obj=0;quad([-16,0,-16],[24,0,-16],[24,0,24],[-16,0,24],'ground','ground');obj=o},
   done:()=>({pos:new Float32Array(pos),nor:new Float32Array(nor),dat:new Float32Array(dat),uv:new Float32Array(uvs)})};
  obj=1;k.ground();return k}
 const res={smoke:[]};
 ground(-6,-6,38,34);obj=1;
 if(opt.scene=='main'){
  const b=belt([[1.4,10.5],[12.1,10.5],[12.1,13.5],[15.35,13.5]]);
  for(const x of[3,5.6,8.2])mine(x,8.95,false);for(const x of[4.3,7])mine(x,12.05,true);
  coalOn(b,1.9,3,.5);coalOn(b,3,6,.3);coalOn(b,6,b.len-.25,.19);
  const out=plant(15.2,9.6);
  const m1=mast(23.1,15.6,2.1);const sub=substation(25.4,13.6);
  let u=cable(out,m1,.32,2,.058);cable(m1,sub.in,.3,2,.058,u);
  const ZO=[];const H=(...a)=>{house(...a);ZO.push([a[0],a[1],Math.max(a[2],a[3])*.5+.35])};
  // Viertel mit Strom
  H(23.6,3.6,1.5,1.0,.85,0,'wall1','roof1',1);H(25.9,3.3,1.0,1.3,.8,1,'wall2','roof2',1);H(28.1,3.7,1.7,1.1,1.25,0,'wall3','roof1',1);
  H(23.3,6.4,1.0,1.3,.85,1,'wall3','roof2',1);H(25.7,6.3,1.9,1.1,1.3,0,'wall2','roof3',1);H(28.4,6.6,1.1,1.4,.85,1,'wall1','roof1',1);
  H(23.9,9.4,1.6,1.0,.85,0,'wall2','roof1',1);H(26.6,9.5,1.05,1.3,.9,1,'wall1','roof3',1);H(28.8,9.6,1.4,1.05,.85,0,'wall3','roof2',1);
  // Viertel ohne Strom
  H(26.6,17.9,1.5,1.0,.85,0,'wall3','roof2',0);H(28.9,18.2,1.0,1.35,.85,1,'wall1','roof1',0);H(24.6,19.9,1.05,1.25,.85,1,'wall2','roof1',0);H(27.4,20.6,1.6,1.05,.85,0,'wall1','roof3',0);
  const p1=pole(27.7,11.5),p2=pole(27.4,8.0),p3=pole(24.7,8.0),p4=pole(27.2,4.9),p5=pole(24.6,4.9);
  let q=cable(sub.e,p1,.12,1,.036);q=cable(p1,p2,.14,1,.036,q);cable(p2,p3,.12,1,.036,q);q=cable(p2,p4,.14,1,.036,q);cable(p4,p5,.12,1,.036,q);
  const d1=pole(25.3,16.7),d2=pole(28.0,16.5);cable(sub.s,d1,.34,0,.034);cable(d1,d2,.55,0,.034);
  figure(10.0,16.3,.45);drone(12.9,1.15,17.0);
  O();heap(8.9,0,16.5,.36,.28,.22,30,.085);heap(8.9,.04,16.5,.16,.12,.16,12,.09);
  // Kohle im Boden
  for(let i=0;i<520;i++){const a=R()*6.283,q=Math.sqrt(R());const x=5.6+Math.cos(a)*q*5.4,z=9.2+Math.sin(a)*q*6.2;if(Math.abs(z-10.5)<.6||(z>7.8&&z<13.2&&x>1.8&&x<9.4))continue;if(R()<q*.6)continue;obj++;const s=rr(.05,.17);lump(x,s*.15,z,s);if(s>.12)for(let k=0;k<3;k++)lump(x+rr(-.25,.25),.01,z+rr(-.2,.2),rr(.04,.08))}
  const trees=[[12.2,2.2,1.25,0],[13.4,3.1,1,0],[11.2,3.4,.9,0],[14.8,1.8,1.15,0],[19.9,3.0,1.2,0],[21.2,4.2,1,0],[20.6,6.2,.85,0],[18.4,2.2,1,1],[17.3,3.0,1.2,1],[16.4,2.0,.95,1],[.9,3.1,1.2,1],[2.0,2.1,1,1],[.4,4.6,.9,1],[15.6,20.2,1.2,0],[17.0,21.0,1.1,0],[14.3,21.3,1,0],[18.7,20.1,.9,0],[20.9,21.2,1.2,1],[22.0,20.3,1,1],[29.6,1.9,1.1,0],[22.0,2.0,1.1,0],[29.7,13.0,1,0],[29.0,15.2,.9,0],[1.0,16.2,1.1,0],[2.2,17.0,.9,0],[21.9,8.2,.75,0],[8.2,2.0,1,0],[25.2,11.3,.62,0],[29.9,21.4,1,1],[10.4,21.0,1,0],[24.9,1.7,.7,0],[21.6,11.4,.7,0]];
  for(const t of trees)tree(...t);
  for(const r of[[13.7,6.2,.35],[14.2,6.5,.2],[21.5,18.4,.3],[7.0,18.6,.32],[7.5,18.9,.18],[1.2,20.0,.0],[19.5,17.9,.22],[10.9,6.4,.22]])if(r[2])rock(...r);
  const river=(x,z)=>Math.abs(z-(16.9+.42*x+.35*Math.sin(x*.8)))<1.25&&x<16;
  let c=0;obj++;while(c<opt.tufts){const x=rr(-.3,30.3),z=rr(0,22);if(river(x,z)||Math.hypot((x-5.6)/5.8,(z-9.8)/6.4)<1||(x>14.9&&x<21.5&&z>9.3&&z<14.9)||Math.abs(z-15.6+.0*x)<.5&&x>17||(x>11.4&&x<15&&z>9.9&&z<14.2)||ZO.some(o=>Math.hypot(o[0]-x,o[1]-z)<o[2]*1.25))continue;if(Math.sin(x*1.1+z*.7)+Math.sin(z*1.7-x*.6)+rr(-1,1)<-.2)continue;tuft(x,z,rr(.7,1.3)*opt.tuftS);c++}
  // Rauch: Weltposition, Radius, Deckkraft
  for(let i=0;i<22;i++){const t=i/21;res.smoke.push([19.25+t*t*3.6+t*.5+Math.sin(i*1.7)*.12*t*3,5.75+t*4.0,10.6-t*1.2,.2+t*.62,.62*(1-t)**.9])}
 }else if(opt.scene=='cable'){
  const S=[0,1,2,3],sag=[.95,.42,.36,.03],rad=[.05,.05,.056,.066];
  for(let i=0;i<4;i++){const x=1.1+i*4.35;const a=mast(x,3.4,2.0),b=mast(x+3.0,3.4,2.0);cable([a[0]-.0,a[1],a[2]],b,sag[i],S[i],rad[i]);}
  obj++;for(let i=0;i<90*opt.tuftS;i++)tuft(rr(0,17.5),rr(1.5,5),rr(.7,1.2)*opt.tuftS);
 }
 return{pos:new Float32Array(pos),nor:new Float32Array(nor),dat:new Float32Array(dat),uv:new Float32Array(uvs),...res};
}
