# Musterbild: vier Richtungen mit Baendern, Zug und Ladung. Ladung wird wie im Spiel aus punkte.json gelegt
import json,base64,sys
from PIL import Image
PF='/mnt/project-files/';J={}
for s in json.load(open('out/w.json')):J[s['name']]=(Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d'])),s['ox'],s['oy'])
Q=json.load(open('out/punkte.json'))['gueterbahnhof']
A=Image.open(PF+'pixelstil/atlas.png').convert('RGBA');AJ=json.load(open(PF+'pixelstil/atlas.json'))
for n in AJ:
    if n.startswith(('band_','figur_S_0','kohlemuehle_E','gras')):x,y,b,h,ox,oy=map(int,AJ[n]);J.setdefault(n,(A.crop((x,y,x+b,y+h)),ox,oy))
for w in(1,2,3):
    B=json.load(open(PF+f'ui/wind/welle{w}/bilder.json'))
    for n in B:
        if n.startswith(('stahl_','blatt_','generator_','zelle_','montagehalle_S')):J.setdefault(n,(Image.open(PF+f'ui/wind/welle{w}/{n}.png').convert('RGBA'),*B[n][2:]))
def bild(w,h):return Image.new('RGBA',(w*32,h*25),(102,115,92,255))
def put(i,n,X,Y,clip=None):# X, Y in Bildpunkten
    if n not in J:return
    b,ox,oy=J[n];x,y=X+ox,Y+oy
    if clip:
        c=clip[1]
        if clip[0]=='y':k=max(0,c-y);b=b.crop((0,k,b.width,b.height));y+=k
        else:b=b.crop((0,0,max(1,min(b.width,c-x)),b.height))
    if b.width<1 or b.height<1:return
    sx,sy=max(0,-x),max(0,-y);i.alpha_composite(b.crop((sx,sy,b.width,b.height)),(max(0,x),max(0,y)))
WAS=['stahl_0','blatt_0','generator_0','zelle_0']
def legen(i,r,X,Y,nx,ny,f,dx=0,dy=0,clip=None):
    (x0,y0),(x1,y1)=r
    for b in range(ny):
        for a in range(nx):
            if b*nx+a>=f:return
            n=f(a,b) if callable(f) else WAS[(a+b)%4]
            mx=(x0+(x1-x0)*(a+.5)/nx)/2-16;my=(y0+(y1-y0)*(b+.5)/ny)/2-12.5
            for s in('_schatten',''):put(i,n+s,round(X+mx+dx),round(Y+my+dy),clip)
def bahnhof(i,d,fx,fy,fahrt=0,kran=.5,voll=1,zug=1):
    X,Y=fx*32,fy*25;q=Q[d];n='gueterbahnhof_'+d;put(i,n+'_schatten',X,Y);put(i,n,X,Y)
    qu=d in'EW'
    if voll:legen(i,q['trog'],X,Y,2 if qu else 9,9 if qu else 2,13)
    if zug:
        z='gueterzug_'+('laengs'if qu else'quer');dx,dy=(0,-fahrt)if qu else(fahrt,0);cl=('y',Y+q['tunnel']['y']//2)if qu else('x',X+q['tunnel']['x']//2);zx,zy=X+q['zug'][0]//2+dx,Y+q['zug'][1]//2+dy
        put(i,z+'_schatten',zx,zy,cl);put(i,z,zx,zy,cl)
        if voll:legen(i,q['wagen'],X,Y,3 if qu else 4,4 if qu else 3,12,dx,dy,cl)
    put(i,n+'_portal',X,Y);k=q['kran'];put(i,n+'_kran_0',X+(0 if qu else round(k['x'][1]*kran/2)),Y+(round(k['y'][1]*kran/2)if qu else 0))
if __name__=='__main__':
    i=bild(32,30)
    def baender(d,fx,fy):
        for a in range(5):
            if a in(1,3)and d in'EN':continue
            for l in range(2):
                x,y={'E':(fx-1-l,fy+a),'W':(fx+5+l,fy+a),'S':(fx+a,fy-1-l),'N':(fx+a,fy+5+l)}[d];put(i,f'band_{d}_0',x*32,y*25);put(i,WAS[a%4]+'_schatten',x*32,y*25);put(i,WAS[a%4],x*32,y*25)
    for d,x,y in(('E',3,3),('S',11,3),('W',18,3),('N',26,2)):baender(d,x,y);bahnhof(i,d,x,y,kran={'E':.6,'W':.2}.get(d,.45))
    for d,x,y in(('E',3,13),('S',11,13),('W',18,13),('N',26,13)):bahnhof(i,d,x,y,voll=0,zug=0,kran=.9)
    for d,x,y in(('E',3,22),('S',11,22),('W',18,22),('N',26,22)):bahnhof(i,d,x,y,fahrt=34,kran=.1)
    for a,n in enumerate(('last_gueterbahnhof','symbol_gueterbahnhof','figur_S_0','stahl_0','blatt_0','generator_0','zelle_0')):put(i,n,(3+a*3)*32,28*25)
    i=i.resize((i.width*2,i.height*2),0).convert('RGB');i.save('out/zeig.png');print(i.size)
