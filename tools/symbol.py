# Zeichnet das Programmsymbol (Strommast im Abendrot, Wahl von Veith am 31.12.2026) nach game/symbol.png und game/symbol.ico.
# Aufruf: python3 tools/symbol.py   Braucht nur Pillow. Danach neu bauen, das Symbol steckt in der fertigen .exe.
# Gezeichnet wird auf 64, 32, 24 und 16 Bildpunkten, 48, 128 und 256 entstehen durch glattes Vergrößern (2- und 4-mal). Farben aus Startbild und Atlas.
import math, struct, io
from pathlib import Path
from PIL import Image, ImageDraw
B=[[0,8,2,10],[12,4,14,6],[3,11,1,9],[15,7,13,5]]
ABEND=[(30,36,62),(44,48,80),(74,66,96),(122,86,98),(176,112,92),(222,150,92),(246,190,112)]
DUNKEL=(24,20,28); KUPFER=(232,140,74); CREME=(238,232,216); FENSTER=(255,212,120)

def himmel(n,bis,muster):
    """Abendhimmel in Stufen; muster mischt die Übergänge mit dem Punktraster des Spiels, ganz klein nur Streifen."""
    im=Image.new('RGB',(n,n)); p=im.load()
    for y in range(n):
        for x in range(n):
            t=min(.999,y/bis)*(len(ABEND)-1); i=int(t); f=(t-i-.5)*2.2+.5 if muster else (1 if t-i>.5 else 0)
            p[x,y]=ABEND[min(len(ABEND)-1,i+(1 if f>(B[y%4][x%4]+.5)/16 else 0))]
    return im

def rahmen(im):
    """Kachel mit runden Ecken und Stahlrand wie die Fenster im Spiel."""
    n=im.size[0]; r=n*.14; m=Image.new('L',(n*8,n*8)); ImageDraw.Draw(m).rounded_rectangle((0,0,n*8-1,n*8-1),r*8,fill=255)
    m=m.resize((n,n),Image.BOX).point(lambda v:255 if v>127 else 0); out=Image.new('RGBA',(n,n)); out.paste(im,(0,0),m)
    p=out.load(); rest={(x,y) for y in range(n) for x in range(n) if p[x,y][3]}
    for k in range({16:1,24:1,32:2}.get(n,3)):
        s=[(x,y) for x,y in rest if any((x+a,y+b) not in rest for a in(-1,0,1) for b in(-1,0,1))]
        for x,y in s: p[x,y]=((20,24,34) if k==0 else (92,108,126) if x+y<n else (54,64,80))+(255,)
        rest-=set(s)
    return out

class Stift:
    def __init__(s,im): s.d=ImageDraw.Draw(im)
    def r(s,x0,y0,x1,y1,c): s.d.rectangle((x0,y0,x1,y1),fill=c)
    def e(s,x0,y0,x1,y1,c): s.d.ellipse((x0,y0,x1,y1),fill=c)
    def g(s,p,c): s.d.polygon(p,fill=c)
    def l(s,p,c,w=1): s.d.line(p,fill=c,width=w)

def glocke(z,x,y):
    """Isolator, x Mitte, y Unterkante: weiße Glocken, Spitze aus Kupfer, wie an den Masten im Spiel."""
    z.r(x-4,y-10,x+4,y,DUNKEL); z.r(x-3,y-3,x+3,y-1,CREME); z.r(x-2,y-4,x+2,y-4,(150,148,152)); z.r(x-3,y-7,x+3,y-5,CREME)
    z.r(x+2,y-7,x+3,y-5,(178,174,174)); z.r(x+2,y-3,x+3,y-1,(178,174,174)); z.r(x-2,y-9,x+2,y-8,KUPFER); z.r(x-2,y-9,x-1,y-9,(255,186,120))

def mast(n):
    if n==64:
        im=himmel(n,50,True); z=Stift(im); z.e(16,28,48,60,(250,200,120)); z.e(19,31,45,57,(255,228,162))
        z.g([(0,46),(12,43),(24,46),(40,43),(52,45),(64,41),(64,64),(0,64)],(98,74,86))
        for x,w,h in((4,6,9),(11,4,6),(16,6,12),(42,5,8),(48,5,13),(54,6,7)):
            z.r(x,50-h,x+w-1,52,(46,42,60))
            for i,yy in enumerate(range(52-h,51,3)):
                for j,xx in enumerate(range(x+1,x+w-1,2)):
                    if (i*3+j*5+x)%7: z.r(xx,yy,xx,yy,FENSTER)
        z.g([(0,52),(20,50),(44,51),(64,49),(64,64),(0,64)],(54,62,52)); z.g([(0,58),(26,55),(64,57),(64,64),(0,64)],(40,48,42))
        for x0,y0,x1,y1,s in((14,18,-8,13,3),(50,18,72,13,3)):
            q=[(x0+(x1-x0)*i/20,y0+(y1-y0)*i/20+math.sin(i/20*math.pi)*s) for i in range(21)]; z.l(q,(54,30,34),2)
            z.l([(a,b-.6) for a,b in q],(206,122,70))
        z.r(28,14,36,61,DUNKEL); z.r(29,15,35,60,(96,62,48)); z.r(29,15,30,60,(164,108,70)); z.r(34,15,35,60,(62,42,40))
        for y in(36,45,53): z.r(31,y,33,y,(74,48,42))
        for a in(-1,1):
            for k in(0,1,2): z.l((32+a*(14+k),29,32+a*(4+k),39),DUNKEL if k!=1 else (92,108,126))
        z.r(8,23,56,29,DUNKEL); z.r(9,24,55,28,(120,78,56)); z.r(9,24,55,25,(200,136,86)); z.r(9,28,55,28,(78,50,44))
        for x,y in((14,23),(50,23),(32,14)): glocke(z,x,y)
        z.r(28,23,36,29,DUNKEL); z.r(29,24,35,28,(92,108,126)); z.r(29,24,35,24,(150,166,180)); z.r(31,26,33,26,(40,48,60))
    elif n==32:
        im=himmel(n,25,False); z=Stift(im); z.e(8,14,24,30,(255,220,150)); z.r(0,25,31,31,(50,58,50))
        for x,w,h in((3,3,5),(7,3,7),(22,3,8),(26,3,4)): z.r(x,25-h,x+w-1,25,(46,42,60)); [z.r(x+1,y,x+1,y,FENSTER) for y in range(26-h,25,2)]
        z.l((0,8,5,10),(206,122,70)); z.l((26,10,31,8),(206,122,70))
        z.r(13,7,18,30,DUNKEL); z.r(14,8,17,30,(110,72,54)); z.r(14,8,14,30,(176,116,74))
        z.l((9,15,13,19),DUNKEL); z.l((22,15,18,19),DUNKEL)
        z.r(3,11,28,15,DUNKEL); z.r(4,12,27,14,(130,84,58)); z.r(4,12,27,12,(206,142,90))
        for x,y in((6,11),(25,11),(15,7)): z.r(x-2,y-5,x+(3 if x==15 else 2),y,DUNKEL); z.r(x-1,y-3,x+(2 if x==15 else 1),y-1,CREME); z.r(x-1,y-4,x+(2 if x==15 else 1),y-4,KUPFER)
    elif n==24:
        im=himmel(n,19,False); z=Stift(im); z.e(6,11,17,22,(255,220,150)); z.r(0,19,23,23,(50,58,50))
        for x,h in((2,4),(5,6),(17,6),(20,3)): z.r(x,19-h,x+1,19,(46,42,60)); z.r(x,20-h,x,20-h,FENSTER); z.r(x+1,18,x+1,18,FENSTER)
        z.r(10,5,13,22,DUNKEL); z.r(11,6,12,22,(150,98,66)); z.r(2,8,21,11,DUNKEL); z.r(3,9,20,10,(186,124,78)); z.r(3,10,20,10,(120,78,56))
        for a,b,y in((3,5,8),(18,20,8),(10,13,5)): z.r(a-(a!=10),y-4,b+(a!=10),y-1,DUNKEL); z.r(a+(a==10),y-2,b-(a==10),y-1,CREME); z.r(a+(a==10),y-3,b-(a==10),y-3,KUPFER)
    else:
        im=himmel(n,13,False); z=Stift(im); z.e(4,7,11,14,(255,220,150)); z.r(0,13,15,15,(50,58,50)); z.r(2,10,3,12,(46,42,60)); z.r(12,9,13,12,(46,42,60)); z.r(2,11,2,11,FENSTER); z.r(13,10,13,10,FENSTER)
        z.r(7,3,8,14,(70,44,38)); z.r(7,3,7,14,(120,78,56)); z.r(2,6,13,7,(70,44,38)); z.r(2,6,13,6,(206,142,90))
        for x in(2,12,7): y=5 if x!=7 else 3; z.r(x,y-(x!=7),x+1,y,CREME); z.r(x,y-(2 if x!=7 else 1),x+1,y-(2 if x!=7 else 1),KUPFER)
    return rahmen(im)

def groessen(f):
    a={n:f(n) for n in(16,24,32,64)}; a[48]=a[24].resize((48,48),0); a[128]=a[64].resize((128,128),0); a[256]=a[64].resize((256,256),0); return dict(sorted(a.items()))
def ico(bilder,ziel):
    """Jede Größe als eigenes Bild. Pillow würde sonst alle aus einem einzigen verkleinern."""
    teile=[]
    for n,b in bilder.items(): s=io.BytesIO(); b.save(s,'PNG'); teile.append((n,s.getvalue()))
    kopf=struct.pack('<HHH',0,1,len(teile)); ab=6+16*len(teile); liste=b''
    for n,t in teile: liste+=struct.pack('<BBBBHHII',n%256,n%256,0,0,1,32,len(t),ab); ab+=len(t)
    open(ziel,'wb').write(kopf+liste+b''.join(t for _,t in teile))
if __name__=='__main__':
    ziel=Path(__file__).resolve().parent.parent/'game'; bilder=groessen(mast)
    ico(bilder,ziel/'symbol.ico'); bilder[256].save(ziel/'symbol.png')
