# Musterbild aus out/w.json und dem Atlas des Spiels
import json,base64,sys
from PIL import Image
G=__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'../../../game/pixel/')
J={}
A=Image.open(G+'atlas.png').convert('RGBA');AJ=json.load(open(G+'atlas.json'))
def hol(n):
    if n not in J:
        x,y,b,h,ox,oy=map(int,AJ[n]);J[n]=(A.crop((x,y,x+b,y+h)),ox,oy)
    return J[n]
for s in json.load(open('out/w.json')):J[s['name']]=(Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d'])),s['ox'],s['oy'])
B=[0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5]
def innen(art):# Schatten in der Oeffnung unter der Bruecke
    im=Image.new('RGBA',(32,25));b,ox,oy=J[f'bandbruecke_E_{art}_0']
    for x in range(32):
        unten=[y for y in range(25) if 0<=y-oy<b.height and 0<=x-ox<b.width and b.getpixel((x-ox,y-oy))[3]]
        if not unten:continue
        t=max(unten)+1
        for y in range(t,25):
            f=1-(y-t)/9+(B[(y%4)*4+x%4]/16-.5)*.18
            if f>0:im.putpixel((x,y),(13,18,33,[60,100,140,170][max(0,min(3,int(f*4)))]))
    return im,0,0
for a in('frei','l','r','lr'):J['bandbruecke_innen_'+a]=innen(a)
def bild(w,h):return Image.new('RGBA',(w*32,h*25),(102,115,92,255))
def put(i,n,X,Y):
    b,ox,oy=hol(n);x,y=round(X+ox),round(Y+oy);sx,sy=max(0,-x),max(0,-y)
    if sx<b.width and sy<b.height:i.alpha_composite(b.crop((sx,sy,b.width,b.height)),(max(0,x),max(0,y)))
def y_(x,l,r):
    w=lambda t:(lambda t:t*t*(3-2*t))(max(0,min(1,t)));return .17+.45*min(1 if l else w(x/.34),1 if r else w((1-x)/.34))
def teil(i,n,fx,fy,x,z,h=.17):
    X=(fx+x-.5)*32;Y=(fy+z-.5)*25-(h-.17)*20-4.5
    put(i,n+'_schatten',X,Y);put(i,n,X,Y)
if __name__=='__main__':
    i=bild(30,15)
    def band(d,x,y,f=0,o=''):put(i,f'band_{d}{o}_{f}',x*32,y*25)
    def bruecke(x,y,d,u,l=0,r=0,ware=1,f=0):
        band(u,x,y,f)
        if ware:
            for t in(.06,.31,.8):teil(i,'eisenerz_1',x,y,.5,t if u=='S' else 1-t)
        put(i,f"bandbruecke_innen_{['frei','l','r','lr'][l+2*r]}",x*32,y*25);put(i,f"bandbruecke_{d}_{['frei','l','r','lr'][l+2*r]}_{f}",x*32,y*25)
        if ware:
            for t in(.12,.37,.62,.87):teil(i,'kohle_1',x,y,t,.5,y_(t,l,r))
    # einzelne Bruecken
    for k,(d,u)in enumerate((('E','S'),('W','N'))):
        x=2+k*6
        for a in(-2,-1,1,2):band(d,x+a,2);[teil(i,'kohle_1',x+a,2,t,.5)for t in(.12,.37,.62,.87)]
        for a in(-1,1,2):band(u,x,2+a);[teil(i,'eisenerz_1',x,2+a,.5,t)for t in(.2,.7)]
        bruecke(x,2,d,u)
    # drei nebeneinander, leer
    for a in(0,4):band('E',13+a,2)
    for a in(1,2,3):
        for b in(1,3,4):band('S'if a!=2 else'N',13+a,b)
        bruecke(13+a,2,'E','S'if a!=2 else'N',a>1,a<3,ware=0)
    band('E',19,2);bruecke(20,2,'E','S',ware=0);band('E',21,2);band('S',20,1);band('S',20,3)
    # Splitter: alle Richtungen
    D='ESWN';DX=[1,0,-1,0];DZ=[0,1,0,-1]
    def splitter(x,y,d,o,ware=1,t=0):
        if ware is not None:
            band(D[d],x-DX[d],y-DZ[d]);band(D[d],x-2*DX[d],y-2*DZ[d])
            for b,q in((1,d),(2,(d+1)%4),(4,(d+3)%4)):
                if o&b:band(D[q],x+DX[q],y+DZ[q]);band(D[q],x+2*DX[q],y+2*DZ[q])
        put(i,f'splitter_{D[d]}_{o}',x*32,y*25);put(i,f'splitter_teller_{t}',x*32,y*25)
        if ware:
            for t in(-1.4,-.9,-.4,.35,.9,1.5):
                for b,q in((1,d),(2,(d+1)%4),(4,(d+3)%4)):
                    if t<0:teil(i,'kohle_1',x,y,.5+DX[d]*t,.5+DZ[d]*t);break
                    if o&b:teil(i,'kohle_1',x,y,.5+DX[q]*t,.5+DZ[q]*t)
    for d in range(4):splitter(3+d*6,8,d,7,0,d);splitter(3+d*6,12,d,[3,6,5,1][d],1,d*2)
    for o in range(4):splitter(25+o,2,o,7,None,o)
    for o in range(4):splitter(25+o,4,0,o*2,None,o)
    put(i,'last_splitter',25*32,6*25);put(i,'last_bandbruecke',26*32,6*25);put(i,'last_band',27*32,6*25);put(i,'last_mine',28*32,6*25)
    z=int(sys.argv[1])if len(sys.argv)>1 else 3
    i=i.resize((i.width*z,i.height*z),0).convert('RGB');i.save('out/zeig.png');print(i.size)
