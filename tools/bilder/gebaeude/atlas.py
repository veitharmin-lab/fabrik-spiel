# packt alle Teile in einen Atlas + JSON
import json,glob,base64
from PIL import Image
S=[]
for f in sorted(glob.glob('out/kit_*.json')):S+=json.load(open(f))
S.sort(key=lambda s:(-s['h'],s['name']))
W=2048;x=y=1;row=0;pos=[]
for s in S:
    if x+s['w']+2>W:x=1;y+=row+2;row=0
    pos.append((x,y));x+=s['w']+2;row=max(row,s['h'])
A=Image.new('RGBA',(W,y+row+1));J={}
for s,(x,y) in zip(S,pos):
    A.paste(Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d'])),(x,y));J[s['name']]=[x,y,s['w'],s['h'],s['ox'],s['oy']]
A.save('out/atlas.png');json.dump(dict(sorted(J.items())),open('out/atlas.json','w'),indent=0,separators=(',',':'))
print(len(J),A.size)
# Rauch (6 Stufen) dazu, Farben unter durchsichtige Pixel ziehen, damit weiches Filtern keine dunklen Raender macht
import numpy as np,math
from PIL import ImageDraw
def puff(i):
    r=3.2+i*1.7;n=2*int(r+3)+1;im=Image.new('RGBA',(n,n));B=[0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5];al=[205,185,160,130,95,60][i]
    for y in range(n):
        for x in range(n):
            dx=(x-n//2)/r;dy=(y-n//2)/(r*.9);d=math.hypot(dx,dy)+.10*math.sin(math.atan2(dy,dx)*3+i*1.9);b=(B[(y%4)*4+x%4]+.5)/16-.5
            if d>1 or (d>.82+.02*i and b>.1-.05*i and i>1):continue
            l=.62-.5*(dx*.5+dy*.75)+b*.18;l=max(0,min(3,int(l*4)));im.putpixel((x,y),[(74,80,92),(104,108,116),(134,136,139),(160,160,158)][l]+(al,))
    return im
yy=A.height;B2=Image.new('RGBA',(W,yy+30));B2.paste(A,(0,0));xx=1
for i in range(6):
    p=puff(i);B2.paste(p,(xx,yy+1));J[f'rauch_{i}']=[xx,yy+1,p.width,p.height,-(p.width//2),-(p.height//2)];xx+=p.width+2
def schein(rx,ry): # weicher Lichtfleck am Boden in vier Stufen, weiss, Farbe und Staerke gibt der Code
    n=(2*rx+1,2*ry+1);im=Image.new('RGBA',n);B=[0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5]
    for y in range(n[1]):
        for x in range(n[0]):
            d=math.hypot((x-rx)/rx,(y-ry)/ry);b=(B[(y%4)*4+x%4]+.5)/16-.5;l=int(max(0,min(4,(1-d)*4.6+b*.9)))
            if l:im.putpixel((x,y),(255,255,255,[0,70,130,190,255][l]))
    return im
for n,rx,ry in(('klein',20,12),('gross',40,16)):
    p=schein(rx,ry)
    if xx+p.width+2>W or B2.height<yy+p.height+3:
        B3=Image.new('RGBA',(W,max(B2.height,yy+p.height+3)));B3.paste(B2,(0,0));B2=B3
    B2.paste(p,(xx,yy+1));J[f'lichtschein_{n}']=[xx,yy+1,p.width,p.height,-rx,-ry];xx+=p.width+2
a=np.array(B2);
for _ in range(1):
    hole=a[...,3]==0;src=a.copy()
    for dy,dx in((0,1),(0,-1),(1,0),(-1,0),(1,1),(1,-1),(-1,1),(-1,-1)):
        s=np.roll(src,(dy,dx),(0,1));m=hole&(s[...,3]>0)&(a[...,:3].sum(2)==0);a[m,:3]=s[m,:3]
Image.fromarray(a).save('out/atlas.png');json.dump(dict(sorted(J.items())),open('out/atlas.json','w'),indent=0,separators=(',',':'))
print('mit Rauch',len(J),B2.size)
