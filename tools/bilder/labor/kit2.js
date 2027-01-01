// Kohlemuehle (2x2), Kraftwerk 2 (4x4) und Kohlenstaub. Gleiche Regeln wie in kit.js: Eingang hinten (helle Backen vor dunkler Oeffnung), Ausgang vorn.
export function kohle2({S,DIRS,DX,DZ,terminal}){
 // Eingang am Randfeld mit Mitte cx,cz, d = Richtung des Gebaeudes
 const jaws=(k,d,cx,cz)=>{const i=[-DX[d],-DZ[d]];const p=(al,ac,y)=>[cx+i[0]*al+i[1]*ac,y,cz+i[1]*al+i[0]*ac];for(const s of[-1,1])k.beam(p(.5,.46*s,.2),p(.17,.3*s,.3),.12,.34,'steel','metal');
  const q=(al,ac)=>p(al,ac,.17-(.5-al)*.12);k.quad(q(.5,-.4),q(.5,.4),q(.17,.28),q(.17,-.28),'dark','flat')};
 // Glatter Haufen aus Staub: rund und weich, keine Brocken
 const mound=(k,x,y,z,r,h=.55,same=0)=>k.ball(x,y,z,r,'staub','staub',{s:[1,h,.85],same});
 // Offene Kammer. what: kohle = Brocken, staub = glatte Flaeche
 const tub=(k,x,z,w,D,h,wall,what,f,n=4)=>{const t=.1;k.O();const ty=wall=='concrete'?'conc':'metal';for(const s of[-1,1]){k.box(x+s*(w/2-t/2),.06,z,t,h,D,wall,ty);k.box(x,.06,z+s*(D/2-t/2),w,h,t,wall,ty)}
  const a=w/2-t,b=D/2-t;k.quad([x-a,.1,z-b],[x+a,.1,z-b],[x+a,.1,z+b],[x-a,.1,z+b],'dark','flat');if(!f)return;const lv=.06+(h-.12)*f/n;k.seed(9);
  if(what=='kohle'){const c=Math.round(75*w*D*(.35+.65*f/n));for(let i=0;i<c;i++)k.lump(x+k.rr(-1,1)*(a-.05),lv+k.rr(-.03,.05),z+k.rr(-1,1)*(b-.05),k.rr(.07,.11))}
  else{const g=.2+.8*Math.min(1,f/n*1.25);k.box(x,.1,z,2*a*g,Math.max(.02,lv-.1),2*b*g,'staub','staub');const m=Math.max(1,Math.round(Math.max(a,b)/.35));for(let i=0;i<m;i++){const o=(i-(m-1)/2)*2/m*g;mound(k,x+(a>b?o*a:0),lv-.03,z+(a>b?0:o*b),Math.min(a,b)*g*.95,.32,i)}}};
 // Schraegfoerderer fuer Kohle, offen
 const lift=(k,a,b,w=.4)=>{k.O();k.beam(a,b,w,.1,'steelD','metal');const l=Math.hypot(b[0]-a[0],b[2]-a[2]),nx=-(b[2]-a[2])/l*w*.52,nz=(b[0]-a[0])/l*w*.52;for(const s of[-1,1])k.beam([a[0]+nx*s,a[1]+.1,a[2]+nz*s],[b[0]+nx*s,b[1]+.1,b[2]+nz*s],.07,.16,'steel','metal')};
 const flange=(k,x,y,z,r,ax)=>k.cyl(x,y,z,r,r,.06,'chimBand','metal',ax=='x'?{rz:Math.PI/2,seg:14}:ax=='z'?{rx:Math.PI/2,seg:14}:{seg:14});

 // ---- Kohlenstaub: gleicher Platz wie kohle_*, aber flacher, breiter, weicher Haufen
 for(let i=0;i<4;i++)S(`kohlenstaub_${i}`,1,1,.4,k=>{k.seed(17+i*31);mound(k,.5,0,.5,.185+.006*i,.64);mound(k,.5+[-.06,.07,.05,-.04][i],0,.54,.135,.6,1);k.ball(.5+[.13,-.13,-.14,.13][i],0,.56,.035,'staub','staub',{s:[1,.5,1],same:1})},{});

 // ---- Kohlemuehle: Trog hinten, drehende Trommel, Zyklon laesst den Staub auf die Rutsche fallen
 const mill=(k,d,v,fr)=>{k.box(1,0,1,1.94,.12,1.94,'concrete','conc');const M=d==2?x=>2-x:x=>x,m=d==2?-1:1;
  const drum=(x,z,L,y=.54,r=.35)=>{k.O();for(const s of[-1,1])k.box(x+s*L*.33,.1,z,.13,.3,.66,'steelD','metal');
   k.cyl(x,y,z,r,r,L,'steel','metal',{rz:Math.PI/2,seg:30});for(const s of[-1,1]){k.cyl(x+s*L*.5,y,z,r+.05,r+.05,.07,'steelD','metal',{rz:Math.PI/2,seg:30});k.cyl(x+s*(L*.5+.06),y,z,.15,.15,.14,'steelD','metal',{rz:Math.PI/2,seg:16})}
   k.cyl(x+m*L*.24,y,z,r+.075,r+.075,.11,'mineBody','metal',{rz:Math.PI/2,seg:30});
   for(let i=0;i<9;i++){const a=(i+fr/6)*2*Math.PI/9;k.beam([x-L*.47,y+Math.sin(a)*(r+.012),z+Math.cos(a)*(r+.012)],[x+L*.47,y+Math.sin(a)*(r+.012),z+Math.cos(a)*(r+.012)],.075,.05,'roofBoiler','flat')}};
  const cyc=(x,z,y=.45,q=.22)=>{k.O();for(const s of[-1,1])k.beam([x+s*q*.9,.1,z-.08],[x+s*q*.9,y+.4,z-.08],.05,.05,'steelD','metal');k.cyl(x,y,z,.07,q,.32,'turbineRoof','flat',{seg:22});k.cyl(x,y+.32,z,q,q,.26,'turbineRoof','flat',{seg:22});k.cyl(x,y+.3,z,q+.02,q+.02,.05,'chimBand','metal',{seg:22});k.cyl(x,y+.58,z,q+.02,q+.02,.05,'roofBoiler','flat',{seg:22});k.cyl(x,y+.63,z,.08,.08,.1,'steelD','metal',{seg:14})};
  const chute=(a,b,w=.4)=>{k.O();k.beam(a,b,w,.05,'steelD','metal');const l=Math.hypot(b[0]-a[0],b[2]-a[2]),nx=-(b[2]-a[2])/l*w*.56,nz=(b[0]-a[0])/l*w*.56;for(const s of[-1,1])k.beam([a[0]+nx*s,a[1]+.06,a[2]+nz*s],[b[0]+nx*s,b[1]+.06,b[2]+nz*s],.075,.17,'chimBand','metal')};
  const cabin=(x,z,w=.5,D=.42,h=.46)=>{k.O();k.box(x,.12,z,w,h,D,'mineRoof','corr');k.box(x,.12+h,z,w+.08,.06,D+.08,'mineBody','flat');k.box(x,.28,z+D/2+.01,w*.45,.17,.02,'windowDark','winD')};
  const duct=pts=>k.tube(pts,.085,'steel','metal');
  if(d%2==0){for(let i=0;i<2;i++)jaws(k,d,M(.5),i+.5);tub(k,M(.5),1,.5,1.84,.42,'concrete','kohle',v.fill,3);
   drum(M(1.1),.7,.64);k.O();k.beam([M(.6),.62,.62],[M(.86),.6,.62],.26,.2,'steelD','metal');duct([[M(1.46),.56,.7],[M(1.68),.62,.72],[M(1.74),.85,.85],[M(1.74),.9,1.15]]);
   chute([M(1.2),.42,1.5],[M(2.04),.24,1.5]);cyc(M(1.74),1.3);cabin(M(.93),1.62,.32,.34,.34)}
  else if(d==1){for(let i=0;i<2;i++)jaws(k,d,i+.5,.5);tub(k,1,.46,1.84,.6,.32,'concrete','kohle',v.fill,3);
   drum(1.34,1.34,.8,.47,.32);k.O();k.beam([1.72,.4,.6],[1.72,.55,1.1],.22,.12,'steelD','metal');duct([[.88,.5,1.34],[.76,.7,1.34],[.62,.88,1.34]]);
   chute([.5,.42,1.1],[.5,.24,2.04]);cyc(.5,1.36,.42);cabin(1.62,1.78,.42,.24,.2)}
  else{for(let i=0;i<2;i++)jaws(k,d,i+.5,1.5);tub(k,1,1.5,1.84,.5,.36,'concrete','kohle',v.fill,3);
   chute([.5,.42,.88],[.5,.24,-.04]);drum(1.56,.86,.56);k.O();k.beam([1.7,.5,1.36],[1.7,.62,1.08],.24,.12,'steelD','metal');k.O();k.beam([.98,.5,.98],[.52,.42,.8],.2,.14,'steelD','metal');cyc(.98,1.0,.42,.2);cabin(1.5,.27,.6,.32,.5)}
 };
 for(let d=0;d<4;d++){const n=`kohlemuehle_${DIRS[d]}`;S(n,2,2,2,(k,v,f)=>mill(k,d,v,f),{geoFrames:6,base:{fill:0},layers:[1,2,3].map(f=>[`${n}_vorrat_${f}`,{fill:f}])})}

 // ---- Kraftwerk 2: hohes Kesselhaus in Blech, zwei Schornsteine, zwei Kammern, zwei Reihen Feuer. v: kohle, staub 0..4, glut, brenner 0..3
 const plant2=(k,d,v)=>{k.box(2,0,2,3.96,.08,3.96,'concreteD','conc');
  const boiler=(x,z,w,D,h)=>{k.O();k.box(x,.06,z,w,.42,D,'brick','brick');k.box(x,.48,z,w-.06,h-.42,D-.06,'wall2','corr');const n=Math.round(w/.5);for(let i=0;i<=n;i++)k.box(x+(i/n-.5)*(w-.1),.06,z+D/2+.01,.1,h,.07,'concrete','conc');k.box(x,.06+h,z,w+.1,.1,D+.12,'concrete','conc');k.box(x,.14+h,z,w-.14,.05,D-.14,'roofBoiler','flat');k.box(x,.19+h,z-.05,w*.55,.18,D*.35,'turbineRoof','corr');k.box(x,.37+h,z-.05,w*.6,.05,D*.42,'steelD','metal')};
  // unten Rost fuer Kohle, darueber runde Brenner fuer Staub mit eigener Leitung
  const front=(x,z,w,y)=>{k.O();k.box(x,.1,z,w,.36,.1,'steelD','metal');const n=Math.round(w/.3);for(let i=0;i<n;i++)k.box(x+(i-(n-1)/2)*w/n,.16,z+.06,.17,.22,.02,v.glut?'fire'+v.glut:'dark',v.glut?'fire':'flat');
   for(let i=0;i<3;i++){const X=x+(i-1)*w/3;k.cyl(X,y,z,.155,.155,.14,'steel','metal',{rx:Math.PI/2,seg:18});k.cyl(X,y,z+.075,.11,.11,.02,v.brenner?'fire'+v.brenner:'dark',v.brenner?'fire':'flat',{rx:Math.PI/2,seg:14})}};
  const header=(x,z,w,y,pts)=>{k.O();k.beam([x-w/3-.08,y,z],[x+w/3+.08,y,z],.06,.06,'staubrohr','metal',{round:1});for(let i=0;i<3;i++)k.beam([x+(i-1)*w/3,y,z],[x+(i-1)*w/3,y-.2,z],.045,.045,'staubrohr','metal',{round:1});k.tube(pts,.085,'staubrohr','metal')};
  const chim=(x,z,h)=>{k.O();k.box(x,.06,z,.5,.34,.5,'concrete','conc');k.cyl(x,.4,z,.2,.15,h,'wall1','flat',{seg:26});for(const t of[.25,.55,.85])k.cyl(x,.4+h*t,z,.205-.05*t,.202-.05*t,.09,t>.8?'chim':'steelD','flat',{seg:26});k.cyl(x,.4+h,z,.19,.19,.1,'chimBand','flat',{seg:26});k.cyl(x,.505+h,z,.12,.12,.004,'dark','flat',{seg:18})};
  const hall=(x,z,w,D,h)=>{k.O();k.box(x,.06,z,w,h,D,'turbine','flat');const n=Math.max(2,Math.round(w/.36));for(let i=0;i<n;i++)k.box(x+(i-(n-1)/2)*w/n,.18,z+D/2+.01,w/n*.6,h*.55,.02,'windowDark','winD');k.barrel(x,.06+h,z,w+.1,D+.08,'turbineRoof');for(const s of[-1,1])k.cyl(x+s*w*.27,.2+h+D*.22,z,.08,.08,.1,'steelD','metal',{seg:14})};
  const gen=(x,z,m,r=.3)=>{k.O();k.cyl(x,.4,z,r,r,.42,'steel','metal',{rz:Math.PI/2,seg:26});for(const s of[-1,1])k.cyl(x+s*.13,.4,z,r+.03,r+.03,.08,'copper','metal',{rz:Math.PI/2,seg:26})};
  if(d%2==0){const m=d==0?1:-1,X=x=>2+m*(x-2);
   for(let i=0;i<4;i++)jaws(k,d,X(.5),i+.5);tub(k,X(.7),1.03,.76,1.86,.5,'concrete','kohle',v.kohle);tub(k,X(.7),2.97,.76,1.86,.5,'steel','staub',v.staub);
   boiler(X(2.0),1.1,1.44,1.3,1.75);chim(X(2.98),.62,2.35);chim(X(3.4),.95,2.35);
   lift(k,[X(.78),.5,.9],[X(1.36),2.0,.9]);k.box(X(1.46),1.78,.9,.42,.42,.56,'steel','corr');k.box(X(1.46),2.2,.9,.5,.06,.64,'roofBoiler','flat');
   front(X(2.05),1.79,1.0,.9);header(X(2.05),1.86,1.0,1.26,[[X(.8),.2,2.4],[X(.86),.75,2.36],[X(1.08),1.16,2.15],[X(1.3),1.24,1.92],[X(1.66),1.24,1.86]]);flange(k,X(1.42),1.24,1.88,.12,'x');
   hall(X(2.05),3.05,1.4,1.05,.52);k.O();k.tube([[X(2.62),.72,1.8],[X(2.84),.74,1.95],[X(2.84),.74,2.3],[X(2.7),.86,2.62]],.1,'copper','metal');gen(X(3.0),3.05,m);
   k.O();k.box(X(3.6),.06,2,.1,.16,3.5,'trafo','flat');k.beam([X(3.6),.27,.4],[X(3.6),.27,3.6],.07,.07,'copper','metal');k.beam([X(3.2),.36,3.05],[X(3.6),.27,3.05],.07,.07,'copper','metal');
   for(let i=0;i<4;i++)terminal(k,X(3.72),i+.5);
  }else if(d==1){for(let i=0;i<4;i++)jaws(k,d,i+.5,.5);tub(k,1.03,.64,1.86,.7,.42,'concrete','kohle',v.kohle);tub(k,2.97,.64,1.86,.7,.42,'steel','staub',v.staub);
   boiler(1.3,2.1,1.9,.95,1.05);chim(3.3,1.8,1.6);chim(3.72,1.8,1.6);
   lift(k,[.75,.44,.75],[.75,1.24,1.62]);k.box(.75,1.0,1.76,.5,.38,.3,'steel','corr');k.box(.75,1.38,1.76,.58,.06,.38,'roofBoiler','flat');
   front(1.3,2.61,1.3,.68);header(1.3,2.68,1.3,.98,[[2.3,.2,.86],[2.36,.75,1.0],[2.38,.95,1.4],[2.38,.98,2.3],[2.3,.98,2.62],[1.8,.98,2.68]]);flange(k,2.38,.98,2.0,.12,'z');
   hall(3.0,2.62,1.25,.8,.38);k.O();k.box(2,.06,3.42,3.5,.16,.1,'trafo','flat');k.beam([.4,.27,3.42],[3.6,.27,3.42],.07,.07,'copper','metal');gen(2.1,3.12,1,.2);k.beam([2.1,.3,3.2],[2.1,.27,3.42],.12,.07,'copper','metal');for(let i=0;i<4;i++)terminal(k,i+.5,3.72);
  }else{for(let i=0;i<4;i++)terminal(k,i+.5,.28);k.O();k.box(2,.06,.58,3.5,.16,.1,'trafo','flat');k.beam([.4,.27,.58],[3.6,.27,.58],.07,.07,'copper','metal');
   hall(3.2,1.7,1.05,.95,.4);gen(2.5,1.2,1,.2);k.beam([2.5,.3,1.1],[2.5,.27,.58],.12,.07,'copper','metal');boiler(1.05,1.72,1.6,.95,1.0);chim(2.1,1.9,1.5);chim(2.5,1.9,1.5);
   front(1.1,2.23,1.1,.68);
   for(let i=0;i<4;i++)jaws(k,d,i+.5,3.5);tub(k,1.03,3.34,1.86,.7,.42,'concrete','kohle',v.kohle);tub(k,2.97,3.34,1.86,.7,.42,'steel','staub',v.staub);
   lift(k,[.3,.42,3.2],[.3,1.1,2.3],.3);header(1.1,2.3,1.1,.98,[[2.3,.2,3.1],[2.3,.6,2.98],[2.24,.8,2.7],[2.05,.96,2.42],[1.6,.98,2.3]]);flange(k,2.29,.68,2.88,.12,'z')}
 };
 for(let d=0;d<4;d++){const n=`kraftwerk2_${DIRS[d]}`,o={kohle:0,staub:0,glut:0,brenner:0};S(n,4,4,3.4,(k,v)=>plant2(k,d,v),{base:o,layers:[['kohle',4],['staub',4],['glut',3],['brenner',3]].flatMap(([q,c])=>[...Array(c)].map((_,i)=>[`${n}_${q}_${i+1}`,{...o,[q]:i+1}]))})}
 // Getragene Bauteile
 S('last_kohlemuehle',1,1,.5,k=>{k.box(.5,0,.5,.4,.06,.28,'steelD','metal');k.cyl(.5,.17,.5,.12,.12,.32,'steel','metal',{rz:Math.PI/2,seg:18});k.cyl(.55,.17,.5,.145,.145,.06,'mineBody','metal',{rz:Math.PI/2,seg:18})},{noShadow:1});
 S('last_kraftwerk2',1,1,.5,k=>{k.box(.5,0,.5,.38,.08,.3,'brick','brick');k.box(.5,.08,.5,.36,.18,.28,'turbine','flat');for(const x of[.54,.64])k.cyl(x,.26,.45,.04,.035,.17,'concrete','flat',{seg:10})},{noShadow:1});
}
