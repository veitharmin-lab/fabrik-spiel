// Stromkabel 1 x 1, drei Ausbaustufen. Kabel liegen oben auf Hoehe .5, darunter Bock oder (ueber einem Band) Buegel.
// Lagen im Spiel: bock oder buegel_{EW|NS}, je verbundener Seite ein Arm, ab drei Armen klemme, bei hoechstens einem stecker. Stufe 2 und 3 heissen kabel2_, kabel3_, anschluss2_, anschluss3_
// Alle sichtbaren Bilder liegen punktgenau in der Ebene y = .5: Spalte 0 bis 31 im Feld, Zeile 0 = Feldoberkante am Boden, die Kabelmitte liegt dort auf Zeile 1, am Feldrand auf Zeile 2. Die Schatten kommen aus echten Koerpern.
import * as THREE from 'three';
import {DIRS,DX,DZ} from './teile.js';
export const N=96;
// K Kabel, H Glanzlinie, U Unterseite, T tot, TU tot unten, G gluehend, GH Glanzlinie gluehend, R Rand im Gluehen, n Dicke, h Zeile der Glanzlinie
const TYP=[{K:'#be602f',H:'#f8b551',U:'#9c4a2a',T:'#6b564c',TU:'#4f423d',G:'#e8742c',GH:'#ffe39a',R:'#5a2413',n:2,h:1,kappe:[13,-1,18,4]},
 {K:'#d7ad35',H:'#fff797',U:'#ad8228',T:'#746d50',TU:'#58533f',G:'#f2a02c',GH:'#fff3c8',R:'#5c3510',n:3,h:1,kappe:[13,-2,19,4]},
 {K:'#ae454c',H:'#ff9982',U:'#86353f',T:'#6d545a',TU:'#524148',G:'#e0503f',GH:'#ffd9a8',R:'#5c1a1c',n:4,h:2,kappe:[12,-3,19,4]}];
const KANTE='#10191c',STAHL='#677779',LICHT='#a2aaa0',VORN='#415057',SCHEIBE='#b9e8ee',STEIN='#6e6c61',PULS='#fff3c8';
export const FARBEN={kante:KANTE,stahl:STAHL,licht:LICHT,vorn:VORN,scheibe:SCHEIBE,stein:STEIN};
TYP.forEach((t,i)=>{for(const n of'KHUT')FARBEN[n+i]=t[n]});
export const UNTEN=3; // unterste Kabelzeile samt dunkler Kante, in allen Stufen gleich: das Kabel liegt auf dem Isolator
export const HANG=7; // die letzten Punkte vor dem Feldrand haengt das waagerechte Kabel einen Bildpunkt tiefer, der Feldrand liegt damit auf .50. 0 = ganz gerade
const ZUSTAND=['tot','spannung','wenig','mittel','viel','grenze'];
const G=h=>`vec3(${[1,3,5].map(i=>(parseInt(h.slice(i,i+2),16)/255).toFixed(4))})`;
// eigen1 malt den Arm: ii.z = Zustand + 10 * Stufe, ii.w = Seite + 10 * Lauf (0 still, 1 raus, 2 rein). eigen2 ist der leere Grund
export const SHADER=`
 if(t==22)pp.w=0.;
 if(t==21){int zs=int(ii.z+.5),sr=int(ii.w+.5),z=zs%10,T=zs/10,R=sr%10,F=sr/10;int sp=int(floor(pp.x*32.)),ze=int(floor(25.*pp.z-19.9744*pp.y));
  int n=T==0?${TYP[0].n}:T==1?${TYP[1].n}:${TYP[2].n},hl=T==0?${TYP[0].h}:T==1?${TYP[1].h}:${TYP[2].h};
  bool quer=R==0||R==2;int q=quer?ze-(${UNTEN}-n-1)-(sp<${HANG}||sp>=32-${HANG}?1:0):sp-(T==2?13:14);
  vec3 K=T==0?${G(TYP[0].K)}:T==1?${G(TYP[1].K)}:${G(TYP[2].K)},H=T==0?${G(TYP[0].H)}:T==1?${G(TYP[1].H)}:${G(TYP[2].H)},U=T==0?${G(TYP[0].U)}:T==1?${G(TYP[1].U)}:${G(TYP[2].U)},D=${G(KANTE)};
  if(z==0){K=T==0?${G(TYP[0].T)}:T==1?${G(TYP[1].T)}:${G(TYP[2].T)};U=T==0?${G(TYP[0].TU)}:T==1?${G(TYP[1].TU)}:${G(TYP[2].TU)};H=K;}
  if(z==5){U=K;K=T==0?${G(TYP[0].G)}:T==1?${G(TYP[1].G)}:${G(TYP[2].G)};H=T==0?${G(TYP[0].GH)}:T==1?${G(TYP[1].GH)}:${G(TYP[2].GH)};D=T==0?${G(TYP[0].R)}:T==1?${G(TYP[1].R)}:${G(TYP[2].R)};}
  c=q==hl?H:q==n&&n>2?U:K;if(q==hl+1&&(sp==${HANG}||sp==${31-HANG})&&quer&&q<=n&&${HANG}>0)c=mix(K,H,.55);if(q==0||q==n+1)c=D;
  // Impulse: Weg in ganzen Punkten ab Feldanfang in Stromrichtung, Bild 8 waere wieder Bild 0
  if(F>0&&q>0&&q<=n){int L=quer?32:25,w=quer?sp:ze+10;bool zurueck=(R>=2)==(F==1);if(zurueck)w=L-1-w;
   int m=z==2?1:z==3?2:3;for(int i=0;i<m;i++){int a=int(floor(float(L)*(float(i)/float(m)+time)+.5));int d=(w-a+4*L)%L;if(d<3&&q>=max(hl,T==1?2:1)&&q<=max(hl+1,T==1?3:2))c=z==5?vec3(1.,.985,.93):${G(PULS)};else if(T==1&&q==2&&z<5&&(d==3||d==L-1))c=U;}}
  bool da=quer?(R==0?sp>=16:sp<16):(R==1?ze>=2:ze<2);if(!da||q<0||q>n+1)pp.w=0.;ii.y=8.;}
`;

export function bilder(){const L=[];const S=(name,build,o={})=>L.push({name,w:1,d:1,h:1,build,...o});
 // Flaeche in Bildpunkten, Ecken eingeschlossen. Spaetere liegen obenauf
 let lage=0;const flaeche=(k,a,b,c,d,pal,type,uv)=>{const y=.5+.0004*lage++,z=r=>(r+19.9744*y)/25;const g=new THREE.BufferGeometry();const p=[[a/32,y,z(b)],[c/32+1/32,y,z(b)],[c/32+1/32,y,z(d+1)],[a/32,y,z(d+1)]];g.setAttribute('position',new THREE.Float32BufferAttribute([0,1,2,0,2,3].flatMap(i=>p[i]),3));g.setAttribute('normal',new THREE.Float32BufferAttribute(Array(6).fill([0,1,0]).flat(),3));k.add(g,pal,type,uv?{uv:()=>uv}:{})};
 const F=(k,a,b,c,d,pal)=>flaeche(k,a,b,c,d,pal,'win');
 const grund=k=>{lage=0;flaeche(k,-28,-34,60,40,'kante','eigen2')};
 // Kasten mit dunkler Kante, Ecken abgerundet wenn rund
 const kasten=(k,a,b,c,d,pal,rund)=>{if(rund){F(k,a+1,b,c-1,d,'kante');F(k,a,b+1,c,d-1,'kante')}else F(k,a,b,c,d,'kante');F(k,a+1,b+1,c-1,d-1,pal)};
 const SC=(k,t)=>{const b=t?1:0;for(let i=0;i<=t;i++){F(k,11-b,5+2*i,20+b,6+2*i,'kante');F(k,12-b,5+2*i,19+b,5+2*i,'scheibe')}};
 const kappe=(k,t)=>{const[a,b,c,d]=TYP[t].kappe;kasten(k,a,b,c,d,'stahl');F(k,a+1,b+1,c-1,b+1,'licht');F(k,a+1,d-1,c-1,d-1,'vorn')};
 const fuss=(k,a,b,c,d)=>{kasten(k,a,b,c,d,'stein');F(k,a+1,d-2,c-1,d-2,'licht');F(k,a+1,d-1,c-1,d-1,'vorn')};
 for(let t=0;t<3;t++){const z=t?t+1:'',K=`kabel${z}`,r=[.055,.06,.064][t];
  // Arme
  for(let R=0;R<4;R++)for(let s=0;s<6;s++){const n=`${K}_${ZUSTAND[s]}_${DIRS[R]}`;
   for(const[f,l]of s<2?[['',0]]:[['_raus',1],['_rein',2]])S(n+f,k=>{grund(k);flaeche(k,-8,-18,40,24,'kante','eigen1',[s+10*t,R+10*l]);kappe(k,t)},{clip:1,noShadow:1,frames:s<2?1:8,per:1});
   S(n,k=>{k.beam([.5,.5,.5],[.5+DX[R],.5,.5+DZ[R]],r,.015,'stahl')},{clip:1,nurSchatten:1})}
  // Bock: Steinsockel, grauer Staender, je Stufe eine Scheibe
  S(`${K}_bock`,k=>{grund(k);fuss(k,9,8,22,16);F(k,13,3,18,12,'kante');F(k,14,3,17,12,'stahl');F(k,17,3,17,12,'vorn');F(k,14,13,17,13,'kante');SC(k,t)},{noShadow:1});
  S(`${K}_bock`,k=>{k.box(.5,0,.5,.4,.1,.28,'stahl');k.box(.5,.1,.5,.16,.32,.1,'stahl')},{nurSchatten:1});
  // Buegel ueber dem Band
  S(`${K}_buegel_EW`,k=>{grund(k);fuss(k,10,-2,21,3);fuss(k,10,20,21,26);F(k,13,-8,18,24,'kante');F(k,14,-7,17,15,'stahl');F(k,14,-7,14,15,'licht');F(k,14,16,17,23,'vorn');SC(k,t)},{noShadow:1});
  S(`${K}_buegel_EW`,k=>{for(const q of[.03,.97])k.box(.5,0,q,.14,.42,.06,'stahl');k.box(.5,.38,.5,.16,.06,1,'stahl')},{nurSchatten:1});
  S(`${K}_buegel_NS`,k=>{grund(k);for(const x of[-1,29]){fuss(k,x-1,13,x+4,18);F(k,x,7,x+3,16,'kante');F(k,x+1,8,x+2,15,'stahl');F(k,x+2,8,x+2,15,'vorn')}F(k,-1,7,32,11,'kante');F(k,0,8,31,10,'stahl');F(k,0,8,31,8,'licht');F(k,0,10,31,10,'vorn');SC(k,t)},{noShadow:1});
  S(`${K}_buegel_NS`,k=>{for(const q of[.03,.97])k.box(q,0,.6,.08,.42,.1,'stahl');k.box(.5,.38,.6,1,.06,.12,'stahl')},{nurSchatten:1});
  // Klemme: Stahlblock mit vier Schrauben und blanker Schiene. Stecker: loses Ende mit blankem Stift
  {const[a,b,c,d]=TYP[t].kappe;const A=a-2,B=b-1,C=c+2,D=d+1;
   S(`${K}_klemme`,k=>{grund(k);kasten(k,A,B,C,D,'stahl',1);F(k,A+1,B+1,C-1,B+1,'licht');F(k,A+1,D-1,C-1,D-1,'vorn');for(const x of[A+2,C-2])for(const y of[B+2,D-3])F(k,x,y,x,y,'kante');F(k,A+4,B+2,C-4,D-2,'U'+t);F(k,A+4,B+2,C-4,B+2,'K'+t)},{noShadow:1});
   S(`${K}_klemme`,k=>{k.box(.5,.48,.5,(C-A)/64,.02,.13,'stahl')},{nurSchatten:1});
   S(`${K}_stecker`,k=>{grund(k);kasten(k,a-1,b-1,c+1,d+1,'stahl',1);F(k,a,b,c,b,'licht');F(k,a,d,c,d,'scheibe');F(k,a+1,b+1,c-1,d-1,'kante');F(k,15,[1,0,0][t],[16,17,16][t],[2,2,1][t],'K'+t)},{noShadow:1});
   S(`${K}_stecker`,k=>{k.box(.5,.48,.5,(c-a)/64,.02,.1,'stahl')},{nurSchatten:1})}
  // Anschluss: vom Isolator des Gebaeudes (.28 vor dem Feldrand, Hoehe .72) hinunter zum Kabel am Feldrand
  for(let R=0;R<4;R++)S(`anschluss${z}_${DIRS[R]}`,k=>{grund(k);const n=TYP[t].n,h=TYP[t].h;
   const zelle=(x,y,w,hh,q)=>F(k,x,y,x+w-1,y+hh-1,q==0||q==n+1?'kante':q==h?'H'+t:q==n&&n>2?'U'+t:'K'+t);
   if(R%2==0){const tief=[-4,-4,-4,-3,-2,-1,-1,0,0,0];tief.forEach((o,i)=>{const x=R==0?22+i:9-i;for(let q=0;q<n+2;q++)zelle(x,UNTEN+(HANG?1:0)-n-1+q+o,1,1,i?q:0)})}
   else{const x0=t==2?13:14,[a,b]=R==1?[3,14]:[-10,-7];for(let q=0;q<n+2;q++)zelle(x0+q,a,1,b-a+1,q);F(k,x0,R==1?a:b,x0+n+1,R==1?a:b,'kante')}},{clip:1,noShadow:1});
 }
 return L}
