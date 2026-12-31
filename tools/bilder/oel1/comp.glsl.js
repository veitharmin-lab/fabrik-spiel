export const COMP=`precision highp float;precision highp int;
uniform sampler2D P,N,I,L;uniform vec3 pal[NP];uniform vec4 smoke[22];uniform float tile,time,ismain;uniform vec2 res;uniform float sprite;uniform vec4 clip;out vec4 O;
float h1(vec2 p){vec3 q=fract(vec3(p.xyx)*.1031);q+=dot(q,q.yzx+33.33);return fract((q.x+q.y)*q.z);}
float vn(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h1(i),h1(i+vec2(1,0)),f.x),mix(h1(i+vec2(0,1)),h1(i+1.),f.x),f.y);}
float fbm(vec2 p){float a=.5,s=0.;for(int i=0;i<5;i++){s+=a*vn(p);p=mat2(1.6,1.2,-1.2,1.6)*p+3.1;a*=.5;}return s/.97;}
float seg(vec2 p,vec2 a,vec2 b){vec2 d=b-a;return length(p-a-d*clamp(dot(p-a,d)/dot(d,d),0.,1.));}
float road(vec2 p){p+=.12*(vec2(vn(p*1.3),vn(p*1.3+9.))-.5);float d=min(seg(p,vec2(18.,14.4),vec2(18.3,15.7)),seg(p,vec2(18.3,15.7),vec2(20.5,15.6)));d=min(d,seg(p,vec2(20.5,15.6),vec2(22.,12.6)));d=min(d,seg(p,vec2(22.,12.6),vec2(25.2,12.0)));d=min(d,seg(p,vec2(25.2,12.),vec2(31.,11.7)));d=min(d,seg(p,vec2(25.,12.),vec2(24.95,4.9)));d=min(d,seg(p,vec2(22.6,4.95),vec2(31.,5.)));d=min(d,seg(p,vec2(22.6,7.9),vec2(31.,7.95)));
 d=min(d,seg(p,vec2(27.4,12.),vec2(27.6,16.2))) ;d=min(d,seg(p,vec2(25.9,16.6),vec2(27.6,16.2)));d=min(d,seg(p,vec2(25.9,16.6),vec2(26.,19.2)));d=min(d,seg(p,vec2(23.6,21.2),vec2(26.,19.3)));d=min(d,seg(p,vec2(26.,19.3),vec2(31.,19.6)));return d;}
float river(vec2 p){return abs(p.y-(16.9+.42*p.x+.35*sin(p.x*.8)))*.92-.85+.25*(vn(p*1.5)-.5);}
// gibt Farbe zurueck, mark = Strichmarken (Stil B)
vec3 groundCol(vec2 p,out float mark,out float wet){mark=0.;wet=0.;float f=fbm(p*.33),m=fbm(p*1.3+7.),s=fbm(p*6.);vec3 g=pal[0];
#if STYLE==1
 g=mix(g,g*vec3(.955,.975,.93),smoothstep(.5,.52,f+.12*(m-.5)));
#elif STYLE==2
 g=mix(g*vec3(.9,.95,.93),g*vec3(1.09,1.06,1.),smoothstep(.35,.65,f));g*=.94+.12*step(.55,m)+.05*step(.62,s);
#else
 g=mix(g*vec3(.9,.94,.92),g*vec3(1.1,1.06,1.0),smoothstep(.3,.7,f));g*=.88+.24*m;g*=.93+.14*s;
#endif
 if(ismain<.5)return g;
 float nz=(m-.5)*1.1+(s-.5)*.4;
#if STYLE==1
 vec3 dirt=vec3(.80,.765,.66),soil=vec3(.665,.655,.62),pave=vec3(.815,.80,.74),water=vec3(.66,.735,.745);
#elif STYLE==2
 vec3 dirt=vec3(.46,.42,.35),soil=vec3(.27,.275,.285),pave=vec3(.47,.47,.45),water=vec3(.27,.38,.43);
#else
 vec3 dirt=vec3(.54,.49,.405),soil=vec3(.335,.325,.31),pave=vec3(.555,.545,.515),water=vec3(.38,.465,.48);
#endif
 dirt*=.9+.2*m;soil*=.86+.28*m;pave*=.94+.12*m;
 float w=STYLE==0?.35:.03;
 float cf=length((p-vec2(5.6,9.8))/vec2(5.5,6.))-1.+nz*.32;g=mix(g,dirt,smoothstep(.16+w*.3,.16-w*.3,cf));g=mix(g,soil,smoothstep(w*.5,-w*.5,cf+.04));
 float yd=max(abs(p.x-18.)-3.5,abs(p.y-12.2)-2.95)+nz*.5;yd=min(yd,max(abs(p.x-12.9)-1.9,abs(p.y-12.6)-1.7)+nz*.6);g=mix(g,dirt,smoothstep(w,-w,yd));
 float rd=road(p)-.36+nz*.14;g=mix(g,pave,smoothstep(w*.4,-w*.4,rd));
 float rv=river(p);{
 g=mix(g,dirt*.92,smoothstep(.34,.3-w*.4,rv+nz*.1));float wv=vn(vec2(p.x*1.1+p.y*.4+time*.3,(p.y-.42*p.x)*5.));vec3 wc=water*(STYLE==1?1.+.06*step(.72,wv):.93+.13*(STYLE==2?step(.6,wv):wv));wc=mix(wc*.86,wc,smoothstep(0.,-.35,rv));if(rv<0.){g=wc;wet=1.;}}
 return g;}
vec4 pp,nn,ii;vec3 lit;float mk;
vec3 albedo(ivec2 q){pp=texelFetch(P,q,0);nn=texelFetch(N,q,0);ii=texelFetch(I,q,0);vec3 p=pp.xyz,n=nn.xyz;int t=int(ii.y+.5);vec3 c=pal[int(ii.x+.5)];mk=0.;float h=abs(n.x)>.6?p.z:p.x;vec2 uv=n.y>.6?p.xz:vec2(h,p.y);float w=1./tile;
 float ns=fbm(uv*7.),nb=fbm(uv*1.7+3.);
 #if STYLE==0
 float A=1.;
 #else
 float A=.35;
 #endif
 if(t==4){float wt;c=groundCol(p.xz,mk,wt);return c;}
 if(t==0||t==15){c*=1.+A*(.16*(nb-.5)+.1*(ns-.5));if(n.y<.5)c*=1.-A*.16*smoothstep(.35,0.,p.y)*(.5+ns);}
 if(t==1){float per=STYLE==2?.125:.1;float s=fract(h/per+.25);
 #if STYLE==1
  float ww=w*.7/ .2;mk=.55*step(abs(fract(h/.2)-.5),ww);
 #elif STYLE==2
  c*=s<.5?1.07:.88;
 #else
  c*=.93+.14*sin(h/per*6.283);c*=1.+.14*(nb-.5)-.1*smoothstep(.4,0.,p.y)*ns;
 #endif
 }
 if(t==2){float ry=STYLE==2?.125:.085,rx=ry*2.4;float a=p.y/ry;vec2 cel=vec2(h/rx+.5*mod(floor(a),2.),a);vec2 fr=fract(cel);float r=h1(floor(cel)+3.);
 #if STYLE==1
  float e=min(fr.y*ry,fr.x*rx);mk=.42*step(e,w*1.3)*step(.72,vn(floor(cel)*.35+nb*2.));
 #elif STYLE==2
  c*=.93+.14*step(.5,r);c*=fr.y<.28?.86:1.;
 #else
  c*=.9+.18*r;float e=min(fr.y*ry,fr.x*rx);c=mix(c*1.12+.03,c,smoothstep(w*.7,w*1.9,e));c*=1.+.22*(nb-.5);c*=1.-.25*smoothstep(1.,0.,p.y)*ns;
 #endif
 }
 if(t==3){float ry=STYLE==2?.125:.09;float a=ii.z/ry+100.;float r=h1(vec2(floor(a),floor(ii.w/.12+.5*mod(floor(a),2.)+50.)));float fr=fract(a);
 #if STYLE==1
  mk=.5*step(abs(fract(ii.z/.13)-.5),w*.7/.13)*step(.36,vn(vec2(ii.w*3.,floor(a)*3.)));
 #elif STYLE==2
  c*=fr<.3?.82:1.;c*=.95+.1*step(.6,r);
 #else
  c*=.9+.2*r;c*=.8+.25*smoothstep(0.,.35,fr);
 #endif
 }
 // Solar: 20 = feiner Sand mit Umriss, 21 = feiner Sand ohne Umriss (Flecken im Quarzfeld), 22 = Glas, 23 = Solarpaneel (ruhige Flaeche ohne Punktmuster), 24 = matter Quarz mit weichem Umriss, 25 = Modulschiene (bleibt auch im Schatten hell)
 if(t==20||t==21){vec2 g=floor(vec2(p.x*32.,p.z*25.-p.y*19.974));float r=h1(g+17.);c*=r<.16?.9:r>.86?1.08:1.;}
 if(t==22){c+=vec3(.10,.10,.09)*step(fract(p.x*1.9+p.z*1.2),.16);}
 if(t==5){float r=h1(vec2(mod(nn.w,8192.),3.));c*=.85+.45*r;c+=vec3(.07,.08,.1)*smoothstep(.55,1.,dot(n,normalize(vec3(-.3,.85,.45))))*(STYLE==1?1.3:1.);}
 if(t==17){float r=h1(vec2(mod(nn.w,8192.),3.));c*=.86+.30*r;}
 // Oel: 40 = glatter, etwas fettiger Stahl mit schmalem Glanzstreifen (laeuft an geraden Rohren und Boegen gleich), 41 = ruhige matte Flaeche (Stoff im Schauglas)
 if(t==24){float r=h1(vec2(mod(nn.w,8192.),3.));c*=.93+.14*r;}
 if(t==18||t==19){c*=1.+.05*(nb-.5);}
 if(t==16){c*=.93+.14*step(.5,h1(floor(p.xz*32.)+7.));}
 if(t==6){c*=1.+(STYLE==0?1.:.4)*(.2*(nb-.5)+.12*(ns-.5));
 #if STYLE==0
  c*=1.-.12*smoothstep(.62,.72,fbm(uv*3.+11.));
 #endif
 }
 if(t==7){c*=.92+.16*vn(vec2(uv.x*22.,uv.y*2.));}
 if(t==8){float g=.9+.1*vn(uv*9.);c*=g;}
 if(t==9){c*=.85+.4*smoothstep(-.1,.5,fract(p.y*1.3+p.x*.6)-.35);}
 if(t==12){c*=.86+.28*vn(p.xz*5.+p.y*3.);}
 if(t==11){float v=ii.w,u=ii.z-time;float per=.25;float k=fract((u+abs(v)*.55)/per);
 #if STYLE==1
  mk=.5*step(abs(k-.5),w*.9/per);
 #elif STYLE==2
  c*=k<.3?1.17:1.;
 #else
  c*=1.+.42*smoothstep(.0,.08,k)*smoothstep(.3,.2,k);c*=.9+.2*ns;c*=1.-.12*smoothstep(.36,.2,abs(v));
 #endif
 }
 if(t==10&&ii.w>9.5){float s=ii.w-10.;c=s<.5?vec3(.36,.33,.33):(s<1.5?c*.78:(s>4.5?mix(c,vec3(.72,.27,.17),.6):c));if(s>1.5){float per=s<3.5?1.:.5,len=s<2.5?.28:s<3.5?.46:s<4.5?.56:.6;float k=fract((ii.z-time)/per);float pu=k<len?(k>len*.66?1.:k>len*.33?.66:.33):0.;c=mix(c,s>4.5?vec3(.93,.66,.45):vec3(.87,.70,.49),pu*.85);}}
 else if(t==10){float s=ii.w,u=ii.z;float per=s<1.5?3.2:(s<2.5?.95:.55);float k=fract(u/per-time);float pu=s<.5?0.:smoothstep(s<1.5?.66:.30,.95,k)*smoothstep(1.,.95,k);
  vec3 hi=mix(c,vec3(.90,.76,.55),.62);if(s<.5)c=mix(c,vec3(dot(c,vec3(.33))),.75)*(STYLE==1?1.05:.78);else if(s>2.5){c=mix(c,vec3(.62,.25,.18),.55);hi=vec3(.95,.72,.52);}
  #if STYLE!=0
  pu=.5*step(.3,pu)+.5*step(.72,pu);
  #endif
  c=mix(c,hi,pu);}
 return c;}
float lum(vec3 c){return dot(c,vec3(.3,.59,.11));}
vec2 edge(ivec2 q,int r){vec4 a=texelFetch(P,q,0),b=texelFetch(N,q,0);float o=0.,e=0.;float d0=a.y*.7813+a.z*.6242;ivec2 m=ivec2(res)-1;
 for(int i=0;i<8;i++){vec2 d=vec2(cos(float(i)*.7854),sin(float(i)*.7854))*float(r);ivec2 k=clamp(q+ivec2(round(d)),ivec2(0),m);vec4 A=texelFetch(P,k,0),B=texelFetch(N,k,0);float d1=A.y*.7813+A.z*.6242;
  if(A.w!=a.w&&(d1<d0-.03||A.w<.5))o=1.;if(d1<d0-.25)o=max(o,.99);if(A.w==a.w&&(B.w!=b.w||dot(B.xyz,b.xyz)<.8)&&d1<=d0+.002)e=1.;}
 return vec2(o,e);}
float bayer(ivec2 p){int x=p.x&3,y=p.y&3;int m[16]=int[16](0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5);return(float(m[y*4+x])+.5)/16.;}
float smk(vec2 f,out float lo){float d=1.;lo=.6;vec2 w=(vec2(fbm(f/tile*1.6+time),fbm(f/tile*1.6+40.))-.5)*tile*.75;for(int i=0;i<22;i++){vec4 s=smoke[i];vec2 r=(f+w*min(1.,s.z/tile)-s.xy)/s.z;float l=length(r);float a=s.w*smoothstep(1.,STYLE==0?.0:.75,l);if(a>0.){lo=mix(lo,.5+.5*dot(normalize(vec3(r,.8)),normalize(vec3(-.5,.7,.4))),a);}d*=1.-a;}return 1.-d;}
void main(){ivec2 q=ivec2(gl_FragCoord.xy);vec3 c=albedo(q);vec4 p=pp,n=nn;int t=int(ii.y+.5);float m=mk;vec2 L2=texelFetch(L,q,0).xy;float sky=L2.x,key=L2.y;float em=(t==8||t==13)?1.:0.;vec3 o;
#if STYLE==0
 // A: weiches Licht
 vec3 light=vec3(.80,.87,.93)*sky*.70+vec3(1.,.95,.85)*key*.68;
 light=mix(light,vec3(lum(light)),.15);
 o=pow(c,vec3(1.75))*light*1.08;o=pow(o,vec3(1./1.75));
 float cv=0.;ivec2 mm=ivec2(res)-1;for(int i=0;i<4;i++){ivec2 d=i==0?ivec2(2,0):i==1?ivec2(-2,0):i==2?ivec2(0,2):ivec2(0,-2);vec4 A=texelFetch(P,clamp(q+d,ivec2(0),mm),0),B=texelFetch(N,clamp(q+d,ivec2(0),mm),0);if(A.w==p.w&&distance(A.xyz,p.xyz)<.12)cv+=dot(B.xyz-n.xyz,A.xyz-p.xyz)/max(1e-4,distance(A.xyz,p.xyz));}
 if(t!=4&&t!=5&&t!=12)o*=1.+clamp(cv*.09,-.1,.16);
 if(em>.5)o=mix(o,c,.8);if(t==10)o=mix(o,c,.45);
 float lo;float s=smk(gl_FragCoord.xy,lo);o=mix(o,mix(vec3(.42,.43,.44),vec3(.72,.72,.70),lo),min(1.,s*1.05));
 vec2 v=gl_FragCoord.xy/res-.5;o*=1.-.22*dot(v,v)*ismain*1.4;o=mix(o,o*vec3(.97,1.,1.03),.6);
#elif STYLE==1
 // B: Tusche und Flaeche
 vec3 ink=vec3(.17,.20,.25);float f=n.y>.55?1.:(n.z>.5?.87:(n.x<-.3?.93:.79));if(t==4||t==12)f=1.;if(t==12)f=mix(.84,1.03,smoothstep(.2,.55,dot(n.xyz,normalize(vec3(-.55,.75,.35)))));
 bool sh=key<.12;o=c*f;if(sh)o*=vec3(.80,.835,.875);o*=mix(.86,1.,smoothstep(.12,.42,sky));
 vec2 gp=gl_FragCoord.xy/tile*64.;float wob=1.2*vn(gp*.05);
 if(sh&&t!=12){float hl=abs(fract((gp.x+gp.y+wob)/6.5)-.5)*6.5;o=mix(o,ink,.20*smoothstep(.95,.45,hl));}
 o=mix(o,ink,m*.75);
 if(em>.5)o=c;if(t==10)o=c;
 int R=int(max(1.,round(tile/128.*3.)));vec2 e=edge(q,R),e1=edge(q,max(1,R/2));if(t==4){float wt;}
 if(ismain>.5&&t==4){float rv=river(p.xz);o=mix(o,ink,.7*smoothstep(1.6,.8,abs(rv)*tile/2.));o=mix(o,ink,.35*smoothstep(1.4,.7,abs(rv+.22)*tile/2.)*step(.45,vn(p.xz*1.6)));}
 if(t==12&&n.y>.999)o=mix(o,ink,.25);else{ if(t==12){o=mix(o,ink,.78*max(e.x,0.));o=mix(o,ink*1.4,.34*e1.y*step(.5,vn(p.xz*6.)));}else if(t==10){o=mix(o,ink,.6*e1.x);}else if(t!=4){o=mix(o,ink,.55*e1.y);o=mix(o,ink,(p.w>1.?.92:0.)*e.x);}}
 float lo;float s=smk(gl_FragCoord.xy,lo);float s2=0.;for(int i=0;i<4;i++){vec2 d=i<2?vec2(i==0?2.5:-2.5,0):vec2(0,i==2?2.5:-2.5);float z;s2=max(s2,abs(smk(gl_FragCoord.xy+d,z)-s));}
 float a=smoothstep(.16,.20,s);o=mix(o,mix(vec3(.74,.75,.74),vec3(.90,.89,.85),step(.62,lo)),a*.9);o=mix(o,ink,.7*smoothstep(.13,.17,s)*smoothstep(.23,.19,s));
 float pg=fbm(gp*.6)*.6+vn(gp*1.1)*.4;o*=.965+.06*pg;o=mix(o,vec3(.95,.93,.87),.05);
#else
 // C: Pixel
 float b=bayer(q)-.5;float l=sky*.62+key*.5;l=l+b*.10*(t==4||t==12||t==6||t==16||t==21?1.:.5);if(t==18)l=mix(sky*.62+key*.5,.84,.42);if(t==24)l=mix(l,.95,.35);if(t==25)l=mix(sky*.62+key*.5,.98,.72);if(t==23)l=mix(sky*.62+key*.5,1.02,.8);if(t==19)l=mix(sky*.62+key*.5,.96,.6);if(t==41)l=mix(sky*.62+key*.5,.92,.75);float st=floor(clamp(l,0.,1.15)*6.+.5)/6.;
 vec3 tint=mix(vec3(.72,.78,.96),vec3(1.05,1.0,.90),smoothstep(.15,1.,st));o=c*(.26+.84*st)*tint;
 if(em>.5)o=c;if(t==10)o=mix(o,c,.75);
 if(t==40&&key>.25){float g=dot(n.xyz,vec3(-.3015,.9045,.3015));if(g>.885)o=mix(o,vec3(.60,.62,.62),.30);}
 vec2 e=edge(q,1);if(t!=4&&t!=12&&t!=10&&t!=21){ivec2 u=min(q+ivec2(0,1),ivec2(res)-1);vec4 A=texelFetch(P,u,0),B=texelFetch(N,u,0);if(e.x>.5)o*=(t==18||t==19||t==24)?vec3(.62,.65,.72):vec3(.46,.48,.58);else if(e.y>.5&&t!=5&&n.y>.6)o*=1.16;else if(e.y>.5)o*=.86;}
 if(t==12&&e.x>.98&&n.y<.999)o*=.72;
 float lo;float s=smk(gl_FragCoord.xy,lo);float sa=floor(clamp(s*1.15+b*.22,0.,1.)*4.)/4.;float sl=floor(lo*4.+b*.7+.5)/4.;o=mix(o,mix(vec3(.27,.30,.36),vec3(.66,.66,.65),sl),sa*.92);
 o=floor(o*40.+.5)/40.;
#endif
 O=vec4(o,1.);
#if STYLE==2
 if(sprite>.5){bool gr=p.w<.5;bool out_=clip.z>clip.x&&(p.x<clip.x||p.x>=clip.z||p.z<clip.y||p.z>=clip.w);
  if(sprite>3.5){O=n.w>8191.5?vec4(o,1.):vec4(0.);}
  else if(sprite<1.5){O=(gr||out_)?vec4(0.):vec4(o,1.);}
  else if(sprite>2.5){O=(gr&&key<.39)?vec4(.05,.07,.13,.30):vec4(0.);}
  else{float full=sky*.62+key*.5;float a=clamp((.99-full)*.75,0.,.6);a=floor(a*7.+.5+(bayer(q)-.5)*.6)/7.;O=(!gr||out_)?vec4(0.):vec4(.05,.07,.13,a<.1?0.:a);O.rgb*=O.a>0.?1.:0.;}}
#endif
}`;