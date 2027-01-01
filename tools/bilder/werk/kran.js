// Turmdrehkran und Baugerueste fuer wachsende Staedte, dazu die einfachen Wohnhaeuser.
// Lagen im Spiel: kran_mast_{Hoehe} (hinter dem Haus), kran_arm_{0-15} am Drehpunkt (ueber allem), Seil als Linie, kran_last_{Art}. Haus: haus_{Typ}_{Stock}, _licht, geruest_{Typ}_{Stock}_{Bauzustand}
import * as THREE from 'three';
export const N=150;
export const FARBEN={
 wandA:'#596e76',wandB:'#a5a392',wandC:'#687f80',wandD:'#958d7e',fussA:'#2a373e',fussB:'#4b4c48',fussC:'#323f45',fussD:'#45423f',
 dachA:'#a4572f',dachB:'#9c5230',dachC:'#8f5136',dachD:'#a86034',schattA:'#67332a',schattB:'#62332a',schattC:'#58342c',schattD:'#6c3a2b',
 traufe:'#a2aaa0',sims:'#868c80',rahmen:'#10191c',scheibe:'#243036',tuer:'#6b412f',estrich:'#566164',krone:'#7f877c',mauer:'#a04a35',mauerD:'#5c2f29',
 goldL:'#f8b551',goldM:'#d6933e',goldX:'#9a672d',seil:'#e3d8b8',last:'#be602f',lastD:'#8e4427',beton:'#a2aaa0',blei:'#677779',bleiD:'#415057'};
// eigen1: Dach und Gittermast, Licht wie 'werk'. eigen2: reine Farbe ohne Kanten, fuer alles, was auf den Bildpunkt genau sitzt
export const SHADER=`if(t==21){
 if(ii.w>.5){ivec2 a=ivec2(gl_FragCoord.xy);int s=a.x-40,r=a.y&3;if(n.z>.5){c*=s==3?1.02:s==2?(r==0?.5:1.18):1.28;}}
 else{float s=abs(n.x)>.3?floor(p.x*32.):floor(gl_FragCoord.y);c*=mod(s,4.)<1.?.90:1.;}
 ii.y=20.;}
if(t==22)ii.y=ii.z>.5?13.:10.;
`;
const SE=.78125,CE=.6242;
export const FUSS=[2.5/32,.12],ARM=.95,GEGEN=.3; // Mastmitte im Feld, Laengen in Feldern
export const kopfY=f=>1.15+.33*f;
const KOPF=f=>[2,Math.round(25*FUSS[1]-20*kopfY(f))]; // Drehpunkt in Bildpunkten, ganzzahlig
// Punkte fuer das Spiel, in Bildpunkten ab linker oberer Feldecke, Auslegerspitzen ab Drehpunkt
const PUNKTE={fuss:[2,3],kopf:Object.fromEntries([1,2,3,4,5].map(f=>[f,KOPF(f)])),spitze:[...Array(16)].map((_,i)=>{const a=i*Math.PI/8;return[Math.round(32*ARM*Math.cos(a)),-Math.round(25*ARM*Math.sin(a))]})};
export const punkte=()=>({kran:PUNKTE});

export function bilder(){const L=[];const S=(name,build,o={})=>L.push({name,w:1,d:1,h:3,build,...o});
 const rein={uv:()=>[0,1],same:1},leucht={uv:()=>[1,1],same:1};
 // ---- Zeichnen auf den Bildpunkt genau: eine Karte aus Punkten wird zu kleinen Plaettchen quer zum Blick, M = Ort von Punkt 0,0
 const karte=()=>{const m=new Map();const p=(x,y,f)=>m.set(x+','+y,[x,y,f]);return{m,p,
  rect:(x,y,w,h,f)=>{for(let j=0;j<h;j++)for(let i=0;i<w;i++)p(x+i,y+j,f)},
  linie:(x0,y0,x1,y1,f)=>{const n=Math.max(Math.abs(x1-x0),Math.abs(y1-y0))||1;for(let i=0;i<=n;i++)p(Math.round(x0+(x1-x0)*i/n),Math.round(y0+(y1-y0)*i/n),f)},
  // dunkle Kante um alles, was bisher steht
  rand:(f='rahmen')=>{for(const[x,y]of[...m.values()])for(const[a,b]of[[1,0],[-1,0],[0,1],[0,-1]])if(!m.has((x+a)+','+(y+b)))m.set((x+a)+','+(y+b),[x+a,y+b,f])},
  ueber:k2=>{for(const[q,v]of k2.m)m.set(q,v)}}};
 const malen=(k,kt,M)=>{const pt=(x,y)=>[M[0]+x/32,M[1]-y/32*CE,M[2]+y/32*SE];for(const[x,y,f]of kt.m.values())k.quad(pt(x,y),pt(x+1,y),pt(x+1,y+1),pt(x,y+1),f,'eigen2',rein)};
 const MITTE=[.5,1.6,1.2],C=[.5,1.2-1.6*CE/SE]; // Ort des Ursprungs fuer Arm und Last

 // ---- Mast: Gitter aus Gold auf kleinem Betonsockel
 for(let f=1;f<=5;f++)S(`kran_mast_${f}`,k=>{const[x,z]=FUSS,yo=(25*(z+.05)-KOPF(f)[1]-2)/(32*CE);k.O();k.box(x,0,z,7/32,.09,.24,'estrich','werk');k.box(x,.09,z,7/32-.06,.02,.18,'krone','werk');
  k.O();k.box(x,.08,z,5/32,yo-.08,.1,'goldL','eigen1',{uv:()=>[0,1]})});

 // ---- Ausleger in 16 Stellungen, alles ab Drehpunkt
 for(let i=0;i<16;i++)S(`kran_arm_${i}`,k=>{const a=i*Math.PI/8,c=Math.cos(a),s=-Math.sin(a),P=r=>[32*r*c,25*r*s];const B=karte();
  const flach=Math.abs(32*c)>=Math.abs(25*s);
  // Traeger: zwei Punkte stark, unten beziehungsweise rechts die dunklere Seite mit Gitter
  const traeger=(q,r0,r1)=>{const[x0,y0]=P(r0).map(Math.round),[x1,y1]=P(r1).map(Math.round),n=Math.max(Math.abs(x1-x0),Math.abs(y1-y0));for(let j=0;j<=n;j++){const x=Math.round(x0+(x1-x0)*j/n),y=Math.round(y0+(y1-y0)*j/n);if(flach){q.p(x,y-1,'goldL');q.p(x,y,j%4==2?'goldX':'goldM')}else{q.p(x-1,y,'goldL');q.p(x,y,j%4==2?'goldX':'goldM')}}};
  traeger(B,-GEGEN,ARM);B.rand();
  // Gegengewicht haengt am kurzen Ende
  const W=karte();{const[x,y]=P(-GEGEN*.86).map(Math.round);W.rect(x-2,y-1,4,1,'beton');W.rect(x-2,y,4,3,'blei');W.rect(x-2,y+3,4,1,'bleiD');W.rand()}
  // Turmspitze und Abspannung
  const T=karte();T.rect(-1,-9,2,8,'goldL');for(let y=-8;y<-1;y++)T.p(0,y,'goldM');T.rand();
  const seile=q=>{const[x,y]=P(ARM*.9).map(Math.round),[u,v]=P(-GEGEN*.9).map(Math.round);q.linie(0,-10,x,y-2,'goldL');q.linie(-1,-10,u,v-2,'goldL')};
  // Kanzel unter dem Drehkranz
  const D=karte();D.rect(-3,1,6,2,'bleiD');D.rand();
  const A=karte();const vorn=s>.1; // Ausleger zeigt zum Betrachter
  A.ueber(D);if(vorn){A.ueber(W);A.ueber(T);A.ueber(B)}else{A.ueber(B);A.ueber(W);A.ueber(T)}if(i%8!=4)seile(A);
  malen(k,A,MITTE)},{noShadow:1,center:C});

 // ---- Lasten, Ursprung ist der Haken oben in der Mitte
 const last=[q=>{q.rect(-5,5,10,1,'goldL');q.rect(-5,6,10,3,'last');for(const x of[-3,0,3])q.p(x,7,'lastD');q.rect(-5,8,10,1,'lastD');q.rand()},
  q=>{q.rect(-8,5,16,1,'beton');q.rect(-8,6,16,1,'bleiD');q.rect(-8,7,16,1,'blei');q.rand()},
  q=>{q.rect(-4,5,8,1,'goldL');q.rect(-3,6,6,2,'beton');q.rect(-3,8,6,1,'blei');q.rect(-2,9,4,1,'blei');q.rect(-1,10,2,1,'bleiD');q.rand()}];
 for(let i=0;i<3;i++)S(`kran_last_${i}`,k=>{const q=karte();last[i](q);const r=[4,5,3][i];q.linie(-1,1,-r-1,4,'seil');q.linie(0,1,r,4,'seil');q.rect(-1,0,2,2,'goldM');malen(k,q,MITTE)},{noShadow:1,center:C});

 // ---- Haeuser. Masse wie seit der ersten Version, Fenster und Traufe sitzen auf ganzen Bildpunkten, ein Stockwerk ist 6 hoch
 const V='ABCD';
 const reihe=(r,z)=>(25*z-r)/(32*CE); // Hoehe y, bei der in der Ebene z die Bildzeile r beginnt
 const tafel=(k,x,r,w,h,z,f,o=leucht)=>k.box((x+w/2)/32,reihe(r+h,z),z,w/32,h/(32*CE),.004,f,'eigen2',o);
 const platte=(k,a,b,br,f,n)=>k.platte(a,b,br,br,.05,n,f,'eigen1',{uv:()=>[0,0]});
 function haus(k,t,f,lit){const w=t==2?.78:.74,D=.58,h=.3*f+.06,c=.5,zf=c+D/2,v=V[t],dach='dach'+v,sch='schatt'+v,o=6*(f-1),yo=.04+h;
  k.O();k.box(c,0,c,w+.06,.07,D+.06,'estrich','werk');k.box(c,.04,c,w,h,D,'wand'+v,'werk');const l=t==2?4:5,b=32-2*l;
  k.part();tafel(k,l,18,b,1,zf+.033,'fuss'+v);
  if(t==2){k.box(c,yo,c,w+.08,.07,D+.08,'sims','werk');k.box(c,.05+yo,c,w-.04,.04,D-.04,dach,'eigen1',{uv:()=>[0,0]});tafel(k,l-1,12-o,b+2,1,zf+.045,'rahmen');tafel(k,l,13-o,b,1,zf+.003,'traufe',rein);k.O();k.box(c+.16,.06+yo,c-.08,.2,.16,.2,'blei','werk')}
  else{const rz=t==1,W=rz?w:D,Ln=rz?D:w,rh=W*.42;tafel(k,l,13-o,b,1,zf+.003,'traufe',rein);
   if(rz){const s=new THREE.Shape([new THREE.Vector2(-W/2,0),new THREE.Vector2(W/2,0),new THREE.Vector2(0,rh)]);const g=new THREE.ExtrudeGeometry(s,{depth:Ln,bevelEnabled:false});g.translate(c,yo,c-Ln/2);k.add(g,sch,'werk')}
   k.O();const an=Math.atan2(rh,W/2),ca=Math.cos(an),sa=Math.sin(an);
   for(const q of rz?[1,-1]:[-1,1]){const e=rz?W/2+.055:W/2+.035,ye=rh-e*Math.tan(an),A=[0,rh],E=[q*e,ye],nn=[q*sa,ca],m=(p,d=.005)=>rz?[c+p[0]+nn[0]*d,yo+p[1]+nn[1]*d,c]:[c,yo+p[1]+nn[1]*d,c+p[0]+nn[0]*d];
    platte(k,m(A),m(E),Ln+.1,q==(rz?1:-1)?sch:dach,rz?[nn[0],nn[1],0]:[0,nn[1],nn[0]])}
   k.O();k.box(c+.2,h+.12,c-.12,.09,.3,.08,'mauer','werk');k.part();const x=20,r=-(rz?7:5)-o,z=c+.02;tafel(k,x,r,5,7,z,'rahmen');tafel(k,x+1,r+1,3,1,z+.004,'blei');tafel(k,x+1,r+2,3,4,z+.004,'mauer');tafel(k,x+3,r+2,1,4,z+.004,'mauerD')}
  // Fenster: dunkler Rahmen, Scheibe 4 x 3
  const X=t==2?[6,14,22]:[7,14,21];
  for(let r=0;r<f;r++)for(let i=0;i<3;i++){const x=X[i],y=15-6*r;if(!r&&i==1){tafel(k,x-1,y-1,6,5,zf+.006,'rahmen');tafel(k,x,y,4,4,zf+.011,'tuer');continue}
   tafel(k,x-1,y-1,6,5,zf+.006,'rahmen');if(lit){tafel(k,x,y,4,2,zf+.011,'licht1');tafel(k,x,y+2,4,1,zf+.011,'licht2')}else tafel(k,x,y,4,3,zf+.011,'scheibe')}}
 for(let t=0;t<4;t++)for(let f=1;f<=4;f++)S(`haus_${t}_${f}`,(k,v)=>haus(k,t,f,v.lit),{base:{lit:0},layers:[[`haus_${t}_${f}_licht`,{lit:1}]]});

 // ---- Baugeruest: waechst vor dem Haus nach oben, beim ersten Stockwerk dahinter der Rohbau
 function geruest(k,t,f,st){const w=t==2?.78:.74,D=.58,z0=.5+D/2+.06,z1=z0+.05,X=[.08,.5,.92],H=[.45,.65,.85,1][st]*(.3*f+.22);
  if(f==1){k.O();k.box(.5,0,.5,w+.06,.07,D+.06,'estrich','werk');k.box(.5,.07,.5,w-.1,.02,D-.1,'fussC','werk');const h=[0,.1,.2,.31][st];
   if(h){const wand=(x,z,b,d)=>{k.box(x,.05,z,b,h,d,'mauer','werk');k.box(x,.05+h,z,b,.012,d,'krone','werk');if(d>.3)k.box(x-Math.sign(x-.5)/64,.062+h,z,1/32,.004,d,'traufe','eigen2',rein)};
    wand(.5,.5-D/2+.03,w,.06);for(const s of[-1,1])wand(.5+s*(w/2-.03),.5,.06,D);for(const x of[-.36,0,.36])wand(.5+x*w*1.02,.5+D/2-.03,.17,.06)}}
  const lv=[];for(let y=.27;y<H-.12;y+=.3)lv.push(y);lv.push(H-.1);
  k.O();for(const x of[X[0],X[2]])k.beam([x,0,.25],[x,H+.06,.25],.062,.05,'rahmen','werk');
  for(const x of X)k.beam([x,0,z1],[x,H+.06,z1],.062,.05,'rahmen','werk');
  const zeile=y=>Math.round(25*z0-32*CE*(y+.04)-2); // Bretter auf ganze Zeilen, zwischen den Fensterreihen
  lv.forEach(y=>{const r=zeile(y);k.box(.5,reihe(r+1.8,z0),z0,.92,1.6/20,.03,'rahmen','werk');tafel(k,1,r,30,1,z1+.03,'goldM',rein);tafel(k,1,r+1,30,1,z1+.03,'last',rein)});
  if(st<3){const r=zeile(lv.at(-1)),x=st==1?20:6;tafel(k,x-1,r-4,7,4,z1+.031,'rahmen');tafel(k,x,r-3,5,1,z1+.035,'goldL',rein);tafel(k,x,r-2,5,2,z1+.035,'last',rein)}}
 for(let t=0;t<4;t++)for(let f=1;f<=4;f++)for(let st=0;st<4;st++)S(`geruest_${t}_${f}_${st}`,k=>geruest(k,t,f,st),{noShadow:f>1});
 return L}
