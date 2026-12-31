# Himmel, Wolken, ferne Berge malen und alles zusammensetzen
import numpy as np,json,sys,os
from PIL import Image
W,H,HOR=1280,600,265;F=json.load(open('start/farben.json'))
hx=lambda s:np.array([int(s[i:i+2],16)for i in(1,3,5)],float)/255
B=np.array([[0,8,2,10],[12,4,14,6],[3,11,1,9],[15,7,13,5]])/16.-.47
bay=np.tile(B,(H//4+1,W//4+1))[:H,:W]
def h1(x,y):
    s=np.sin(x*127.1+y*311.7)*43758.5453;return s-np.floor(s)
def vn(x,y,per=None):
    i,j=np.floor(x),np.floor(y);u,v=x-i,y-j;u=u*u*(3-2*u);v=v*v*(3-2*v);m=(lambda a:np.mod(a,per))if per else(lambda a:a)
    return(h1(m(i),j)*(1-u)+h1(m(i+1),j)*u)*(1-v)+(h1(m(i),j+1)*(1-u)+h1(m(i+1),j+1)*u)*v
def fbm(x,y,n=5,per=None):
    a,s,t=.5,0,0
    for k in range(n):s=s+a*vn(x+k*0,y+k*17.3,per);t+=a;a*=.5;x=x*2;y=y*2;per=per and per*2
    return s/t
yy,xx=np.mgrid[0:H,0:W].astype(float)
q=lambda c:np.floor(np.clip(c,0,1)*44+.5)/44
def himmel(n):
    P=np.array([hx(c)for c in F[n]['himmel']]);sx=720;g=np.exp(-((xx-sx)/420)**2)
    t=np.clip(yy/(HOR+4),0,1)**1.25;t=t*(.84+.16*g)+.10*g*t**3
    l=np.clip(t,0,1)*(len(P)-1);K=5;l=np.clip(np.floor(l*K+bay*1.0+.5)/K,0,len(P)-1);i=np.minimum(l.astype(int),len(P)-2);f=(l-i)[...,None];c=P[i]*(1-f)+P[i+1]*f
    r=np.random.default_rng(4)
    for _ in range(70):
        x,y=r.integers(0,W),int(r.random()**1.6*150);c[y,x]=c[y,x]*.35+np.array([.86,.86,.88])*(.65*(1-y/190))+c[y,x]*.65*y/190
    return q(c)
def wolken(n):# laeuft waagerecht endlos: Breite W
    P=[hx(c)for c in F[n]['himmel']];X=xx/W*8;d=np.zeros((H,W))
    v=(yy-20)/215;a=fbm(X,yy/34.+3,5,8)*.72+fbm(X*4,yy/11.,3,32)*.28
    s=a-.565+.05*np.sin(v*9)-.35*np.clip(.0-v,0,1)-.9*np.clip(v-.86,0,1)
    o=np.zeros((H,W,4));up=np.roll(s,-4,0)
    k=s+bay*.02;hell=np.clip(v,0,1)[...,None]
    dun=P[1]*(1-hell)+P[2]*hell;mid=P[2]*(1-hell)+P[3]*hell;li=P[3]*(1-hell)+P[5]*hell
    kante=(np.roll(s,-3,0)<s-.012)
    c=np.where((s+bay*.03<.035)[...,None],mid,dun);c=np.where((kante&(s<.085))[...,None],li,c)
    o[...,:3]=q(c);o[...,3]=(k>0)&(yy<HOR);return o
def berge(n):
    o=np.zeros((H,W,4));f=np.array(F[n]['fogc']);P=[hx(c)for c in F[n]['himmel']];x=xx[0]
    for e in range(3):
        if n=='wiese':h=[34,24,13][e]*(.35+1.1*fbm(x/[210,150,110][e]+e*7,x*0+e,4));
        elif n=='wueste':
            m=fbm(x/[150,190,130][e]+e*5+2,x*0+e,3);h=[62,34,14][e]*np.clip((m-.48)*9,0,1)*(.8+.2*vn(x/60+e,x*0))+6+6*m
            if e==2:h=10+10*fbm(x/200,x*0,3)
        else:
            s=[95,70,34][e];p=[190,140,90][e];r=1-np.abs(2*fbm(x/p+e*3.7+1,x*0+e*2,5)-1);h=s*(.15+1.25*np.clip(r-.45,0,1)/.55*(.6+.5*vn(x/260+e*2,x*0+5)))
        top=HOR+3-h;m=(yy>=top)&(yy<HOR+40);t=[.0,.34,.68][e];base=P[3]*.45+P[2]*.55
        c=(P[2]*.35+P[3]*.65)*(1-t)+(f*.80)*t if n!='bergland' else (P[2]*.5+P[3]*.5)*(1-t)+f*.72*t
        C=np.broadcast_to(c,(H,W,3)).copy();v=(yy-top)/np.maximum(h,1)
        if n=='bergland':
            # Grate laufen von den Gipfeln schraeg nach unten, links hell, rechts dunkel
            dx=np.gradient(h);yr=yy-top;z=fbm(xx/34+e*9,yy/30.,4)-.5;sch=xx+yr*.55*np.sign(np.sin(xx/37+e))+z*46;fa=np.abs(((sch/([44,34,22][e]))%2)-1);lit=(fa-.5)+.5*np.clip(dx*1.2,-.6,.6)[None]*np.clip(1-yr/40,0,1)+z*.5+bay*.10
            C*=np.where(lit>.12,1.13,np.where(lit>-.22,1.0,.89))[...,None]
            if e<2:lim=s*[.52,.60][e];sn=(HOR+3-yy)>lim+z*46+(fa-.5)*16;C=np.where(sn[...,None],np.where((lit>0)[...,None],np.array([.84,.75,.74]),np.array([.56,.57,.67])),C)
        elif n=='wueste' and e<2:
            st=np.floor(yy/4+2*vn(xx/40,yy/9))%3;C*=np.where(st==0,.94,1.)[...,None];C*=np.where(np.roll(h,3)[None]<h[None]-3,1.12,1.)[...,None]
        else:C*=(1-.05*(fbm(xx/9,yy/5,2)+bay*.3>.55))[...,None]
        hz=np.clip((yy-(HOR-22))/30,0,1)*(.55-.12*e);hz=np.floor(hz*8+bay+.5)/8;C=C*(1-hz[...,None])+f*hz[...,None]
        o[m,:3]=q(C)[m];o[m,3]=1
    return o
def sv(a,p):
    a=np.asarray(a);Image.fromarray((np.clip(a,0,1)*255+.5).astype('uint8')).save(p)
raw=lambda n,k:np.frombuffer(open(f'start/{n}_{k}.raw','rb').read(),'uint8').reshape(H,W,4)
def ueber(a,b):m=b[...,3:]>.5;return np.where(m,b[...,:3],a)
os.makedirs('start/out',exist_ok=True)
for n in(sys.argv[1]if len(sys.argv)>1 else'wiese,wueste,bergland').split(','):
    hi,wo,be=himmel(n),wolken(n),berge(n);sv(hi,f'start/out/{n}_himmel.png');sv(wo,f'start/out/{n}_wolken.png');sv(be,f'start/out/{n}_berge.png')
    L={k:raw(n,k)/255. for k in('mitte','licht','gruppe','vorn')}
    # licht: nur wo sich etwas aendert
    li=L['licht'].copy();ch=np.abs(li[...,:3]-L['mitte'][...,:3]).max(-1)>.02;li[~ch]=0;gr=L['gruppe'];li[...,3]=np.where(ch,np.where(gr[...,3]>.5,gr[...,0],.97),0)
    sv(L['mitte'],f'start/out/{n}_mitte.png');sv(li,f'start/out/{n}_licht.png');sv(L['vorn'],f'start/out/{n}_vorn.png')
    fe=li.copy();hh=li[...,3];fe[...,3]=np.where((hh>.95)|((hh>0)&(np.floor(hh*777)%10>3)),1,0);c=ueber(ueber(ueber(ueber(hi,wo),be),L['mitte']),fe);c=ueber(c,L['vorn']);sv(c,f'start/{n}.png')
