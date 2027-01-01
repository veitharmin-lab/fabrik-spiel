// Kraftwerk 2 (4 x 4) im Stil des Kraftwerks: zwei Kammern (Kohle, Kohlenstaub), Backsteinhaus mit Rost fuer Kohle und drei runden Brennern fuer Staub, zwei Schornsteine, Maschinenhalle
// Lagen: kraftwerk2_{R}, _kohle_{1-4}, _staub_{1-4}, _glut_{1-3} (Rost), _brenner_{1-3} (Brenner). Nicht in der Galerie, deshalb nach dem Kraftwerk der Galerie gezeichnet
import {bau,DIRS,FARBEN as F,SHADER} from './bau.js';
export {SHADER};export const FARBEN={...F,mehl:'#5d5450',mehlL:'#776b64'},N=340;
const ORT={E:{x0:41,x1:87,z0:13,z1:44,H:30,G:12,sch:[[95,15.5],[109,24]],SH:57,halle:[44,88,65,89,13],gen:[93,84],kohle:[10,35,3,48,10],staub:[10,35,51.5,97,10],schiene:[112,116,8,90]},
 S:{x0:14,x1:60,z0:46,z1:66,H:18,G:9,sch:[[105.6,45],[119,45]],SH:42,halle:[76,120,57,76,9],gen:[67,80],kohle:[3,63,7,25,8],staub:[65,125,7,25,8],schiene:[12,116,83,87]},
 N:{x0:16,x1:60,z0:33,z1:56,H:20,G:9,sch:[[69,46],[82,46]],SH:40,halle:[90,124,31,55,10],gen:[74,31],kohle:[3,63,75,93,8],staub:[65,125,75,93,8],schiene:[12,116,12.5,16.5]}};
const kraftwerk2=(k,R,v)=>{const B=bau(k,{W:4,m:R=='W'}),o=ORT[R=='W'?'E':R],{b,linie,rund}=B,{x0,x1,z0,z1,H,G}=o,c=(x0+x1)/2,w=(x1-x0)/2,an=v.glut||v.brenner||0;B.grund();B.eingang(R);
 B.kasten(...o.kohle,'kohle',v.kohle,4);B.kasten(...o.staub,'kohle',0,4,{rand:'creme'});
 // Staub liegt glatt: eine Flaeche mit weichen Huegeln
 if(v.staub){k.eigen(1);const[a,e,f,g,h]=o.staub,lv=h*(.18+.7*v.staub/4),q=.45+.55*v.staub/4,X=(a+e)/2,Z=(f+g)/2,wx=(e-a)/2-3.4,wz=(g-f)/2-3;k.O();b(X-wx*q,X+wx*q,2,lv,Z-wz*q,Z+wz*q,'mehl','staub');const lang=e-a>g-f,m=lang?5:4;for(let i=0;i<m;i++){const u=(i-(m-1)/2)*2/m*q;k.ball(B.sx(X+(lang?u*wx:0))/32,(lv-.6)/20,(Z+(lang?0:u*wz))/25,Math.min(wx/32,wz/25)*.9*q,i%2?'mehl':'mehlL','staub',{s:[1,.25,.8],same:i})}k.eigen(0)}
 // Schornsteine: hell und orange gestreift wie beim Kraftwerk, bleibende Hoehe fuer den Rauch
 for(const[x,z]of o.sch){k.O();let y=0;const n=7,t=(o.SH-3-8)/(n-1);for(let i=0;i<n;i++){const e=i?y+t:8;rund(x,z,5.2,y,e,i%2?'orange':'hell');y=e}rund(x,z,6.6,o.SH-3,o.SH,'grauD');rund(x,z,5,o.SH,o.SH+.1,'tief',{type:'flat'})}
 // Haus mit Giebel
 k.O();b(x0,x1,0,2+H,z0,z1,'wand','eigen2');const f=(u0,u1,y0,y1,pal,type='werk',q=.3)=>b(c+u0,c+u1,2+y0,2+y1,z1-.1,z1+q,pal,type,{same:1});
 f(-w,w,0,2,'ziegelD');f(-w,w,H-1,H,'tief','werk',.5);B.vieleck([[c-w,2+H],[c+w,2+H],[c,2+H+G]],z0,z1,'giebel');
 const e=w+2,yE=2+H-1.2,yF=2+H+G+1;for(const s of[-1,1]){const V=[[c+s*e,yE],[c,yF],[c,yF+2],[c+s*e,yE+2]];B.vieleck(V,z0-1,z1+1,s*(R=='W'?-1:1)<0?'dachL':'dachR','eigen2',{uv:(p,i)=>[p.getX(i)*32-B.sx(c),0]});B.vieleck([[c+s*e,yE-.6],[c,yF-.6],[c,yF+2.2],[c+s*e,yE+2.2]],z1+1,z1+1.8,'gold')}
 b(c-1,c+1,yF+1,yF+2.4,z0-1,z1+1,'hell');
 const gy=2+H+G*.42;B.scheibe(c,gy,3,z1,z1+.3,'grau');B.scheibe(c,gy,2,z1+.3,z1+.4,an?'licht1':'tief',an?'win':'werk');
 // unten der Rost fuer Kohle, darueber drei runde Brenner fuer Staub
 const rh=Math.round(H*.36),by=2+rh+3+(H>25?7:4.2),br=H>25?4.6:3.4;f(-w*.62-2,w*.62+2,0,rh+2,'grau');f(-w*.62-1,w*.62+1,0,rh+1,'tief','werk',.35);const n=6,L=w*1.24/n;
 for(let i=0;i<n;i++){const u=-w*.62+i*L;f(u+.7,u+L-.7,1,rh,'mulde','werk',.4);if(v.glut){const hh=(rh-1)*[0,.4,.7,1][v.glut]*(i%2?1:.82);f(u+.7,u+L-.7,1,1+hh,v.glut>1?'glut2':'glut1','fire',.45);f(u+.7,u+L-.7,1,1+hh*.6,v.glut>1?'glut3':'glut2','fire',.5);if(v.glut>2)f(u+.7,u+L-.7,1,1+hh*.35,'glut4','fire',.55)}}
 for(let i=-1;i<2;i++){const X=c+i*w*.6;B.scheibe(X,by,br+1,z1,z1+.6,'tief');B.ring(X,by,br,br-1.3,z1+.6,z1+1.6,'grau');B.scheibe(X,by,br-1.2,z1+.6,z1+.8,'mulde');if(v.brenner){B.scheibe(X,by,br-1.2,z1+.9,z1+1,v.brenner>1?'glut2':'glut1','fire');B.scheibe(X,by,(br-1.2)*.68,z1+1.1,z1+1.2,v.brenner>1?'glut3':'glut2','fire');if(v.brenner>2)B.scheibe(X,by,(br-1.2)*.36,z1+1.3,z1+1.4,'glut4','fire')}}
 if(H>25)for(const s of[-1,1]){const u=s*w*.82;f(u-2.5,u+2.5,3,10,'tief','werk',.35);for(let i=0;i<2;i++)f(u-1.5,u+1.5,4+i*3,6+i*3,an?(i?'licht1':'licht2'):'schieferD',an?'win':'werk',.4)}
 // Staubleitung: creme, von der Staubkammer zu den Brennern. Dampfleitung: orange, vom Haus zur Halle
 const zl=z1+5.5,yl=by+br+6.5,xr=c+w*.6;for(let i=-1;i<2;i++)b(c+i*w*.6-1.5,c+i*w*.6+1.5,yl-5,yl,zl-1.5,zl,'hell');
 if(R=='E'||R=='W'){B.rohr(zl,[[30,5],[30,yl],[xr,yl]],'creme');B.steig([24,10,20],[43,31,20]);k.O();b(37,45,26,37,12,28,'kasten');b(36,46,37,38.6,11,29,'grauD');B.rohr(41,[[86,23],[95,23],[95,3]],'orange',6);B.balken([95,3,41],[95,3,70],6,6,'orange');linie(93,94,6,6.2,42,70,'gold')}
 else if(R=='S'){k.O();B.balken([66,4,25],[66,4,zl],5,5,'hell');linie(64.5,65.5,6.5,6.7,26,zl,'creme');B.rohr(zl,[[66,3],[66,yl],[c-w*.6,yl]],'creme');B.steig([22,8,20],[22,20,48],11)}
 else{B.rohr(zl,[[67,3],[67,yl],[c-w*.6,yl]],'creme');k.O();B.balken([67,3,zl],[72,3,78],5,5,'hell');B.steig([9,8,80],[9,22,50],10);k.O();b(3.5,15,14,26,38,50,'kasten');b(2.5,16,26,27.6,37,51,'grauD')}
 // Maschinenhalle und Generator
 const[a0,a1,t0,t1,hh]=o.halle;B.halle(a0,a1,t0,t1,hh,{wand:'gruenD',dach:'grauD'});B.fenster(a0+5,a1-5,3,Math.min(6,hh-5),t1,7,an);for(const q of[.25,.5,.75]){const X=a0+(a1-a0)*q,Z=(t0+t1)/2;k.O();rund(X,Z,3.6,hh+2.4,hh+5,'grau',{type:'werk'});rund(X,Z,2.4,hh+5,hh+5.2,'tief',{type:'werk'})}
 {const[x,z]=o.gen,r=R=='E'||R=='W'?8:6;B.trommel(x,r+2,z,r,[R=='S'?8:11,1.5,4],4,'grau','orange')}
 // Stromschiene und Isolatoren, hell je nach Last
 const[s0,s1,u0,u1]=o.schiene;k.O();b(s0,s1,0,4,u0,u1,'grauD');const q=s1-s0>u1-u0;linie(s0+1,s1-1,4,4.1,u0+1,u1-1,['gummi','orangeD','orange','gold'][an]);if(an>1)q?linie(s0+1,s1-1,4.1,4.2,u0+1,u0+2,an>2?'creme':'gold'):linie(s0+1,s0+2,4.1,4.2,u0+1,u1-1,an>2?'creme':'gold');
 for(let i=0;i<4;i++)R=='S'?B.isolator(i*32+16,93):R=='N'?B.isolator(i*32+16,7):B.isolator(119.04,i*25+12.5)};
export function bilder(){const o={kohle:0,staub:0,glut:0,brenner:0},L=[];for(const R of DIRS){const n='kraftwerk2_'+R;L.push({name:n,w:4,d:4,h:3.4,links:60,ext:5.6,base:o,build:(k,v)=>kraftwerk2(k,R,v),layers:[...[['kohle',4],['staub',4]].flatMap(([q,c])=>[...Array(c)].map((_,i)=>[`${n}_${q}_${i+1}`,{...o,[q]:i+1},'eigen'])),...['glut','brenner'].flatMap(q=>[1,2,3].map(i=>[`${n}_${q}_${i}`,{...o,[q]:i}]))]})}return L}
