import zeig as z,json,math,re
from PIL import Image,ImageDraw
z.lade('kran');UNLIT=(.72,.76,.86)
# Punkte wie in kran.js: Mastfuss, Drehpunkt je Mast, Spitze des Auslegers
KOPF={f:(2,round(3-20*(1.15+.33*f))) for f in range(1,6)};SPITZE=[(round(30.4*math.cos(a*math.pi/8)),-round(23.75*math.sin(a*math.pi/8))) for a in range(16)]
def dunkel(n):# Haus ganz ohne Strom, so faerbt es das Spiel
    b,x,y=z.hol(n);r,g,bl,a=b.split();z.J[n+'_aus']=(Image.merge('RGBA',[c.point(lambda v,q=q:int(v*q)) for c,q in zip((r,g,bl),UNLIT)]+[a]),x,y);return n+'_aus'
def teillicht(n,weg):# nur die unteren Stockwerke, je Stockwerk 6 Zeilen
    b,x,y=z.hol(n);z.J[f'{n}_{weg}']=(b.crop((0,6*weg,b.width,b.height)),x,y+6*weg);return f'{n}_{weg}'
HAUS=[(1,0,1,2),(2,0,0,3),(4,0,2,3),(1,2,3,2),(2,2,0,1),(4,2,1,1)] # x, z, Typ, Stockwerke
# Baustelle: x, z, Typ, fertige Stockwerke, Bauzustand, Armstellung, Last, Seillaenge
BAU=[(5,2,0,0,2,0,0,13),(3,0,3,1,3,15,1,14),(0,2,2,2,1,1,2,16)]
def gruppe(i,X,Y,licht,bau):
    d=ImageDraw.Draw(i);d.rectangle((X-6,Y-4,X+197,Y+84),fill='#45564c',outline='#10191c')
    d.rectangle((X+4,Y+32,X+187,Y+40),fill='#677779');d.rectangle((X+106,Y+41,X+114,Y+76),fill='#415057')
    O=lambda x,y:(X+x*32,Y+y*25);teile=[]
    for n,(x,y,t,f) in enumerate(HAUS):teile.append((y+.85,f'haus_{t}_{f}',O(x,y),licht[n],f))
    for x,y,t,f,s,a,l,h in bau:
        if f:teile.append((y+.85,f'haus_{t}_{f}',O(x,y),f,f))
        else:z.put(i,f'geruest_{t}_1_{s}_schatten',*O(x,y))
        z.put(i,f'kran_mast_{f+1}_schatten',*O(x,y));teile+=[(y+.2,f'kran_mast_{f+1}',O(x,y),None,0),(y+.86,f'geruest_{t}_{f+1}_{s}',O(x,y),None,0)]
    for _,n,o,l,f in teile:
        if l is not None:z.put(i,n+'_schatten',*o)
    for _,n,o,l,f in sorted(teile,key=lambda e:e[0]):
        z.put(i,dunkel(n) if l==0 else n,*o)
        if l:z.put(i,teillicht(n+'_licht',f-l),*o)
    for x,y,t,f,s,a,l,h in bau:
        kx,ky=KOPF[f+1];kx+=X+x*32;ky+=Y+y*25;sx,sy=(round(q*.8) for q in SPITZE[a])
        d.line((kx+sx,ky+sy+2,kx+sx,ky+sy+h),fill='#e3d8b8');z.put(i,f'kran_last_{l}',kx+sx,ky+sy+h);z.put(i,f'kran_arm_{a}',kx,ky)
voll=[f for _,_,_,f in HAUS]
i=z.bild(2*216+8,2*152+8)
gruppe(i,16,58,[2,1,0,0,1,0],[])
gruppe(i,232,58,voll,[])
gruppe(i,16,214,voll,BAU[:1])
gruppe(i,232,214,voll,BAU)
z.sichern(i,'out/kran/zeig.png',3)
# Uebersicht aller Teile
i=z.bild(16*36+20,520)
for t in range(4):
    for f in range(1,5):
        X,Y=8+((f-1)*4+t)*36,40;n=f'haus_{t}_{f}';z.put(i,n+'_schatten',X,Y);z.put(i,n,X,Y)
        if t%2:z.put(i,n+'_licht',X,Y)
        for s in range(4):
            X,Y=8+((f-1)*4+s)*36,92+t*52+(0 if f>1 else 0)
            if f>1:z.put(i,f'haus_{t}_{f-1}',X,Y)
            z.put(i,f'geruest_{t}_{f}_{s}',X,Y)
for a in range(16):X,Y=36+(a%8)*72,312+(a//8)*68;z.put(i,'kran_mast_1',X-2,Y+27);z.put(i,f'kran_arm_{a}',X,Y)
for f in range(1,6):X=20+f*50;z.put(i,f'kran_mast_{f}_schatten',X,484);z.put(i,f'kran_mast_{f}',X,484)
for l in range(3):z.put(i,f'kran_last_{l}',340+l*30,470)
z.sichern(i,'out/kran/teile.png',3)
