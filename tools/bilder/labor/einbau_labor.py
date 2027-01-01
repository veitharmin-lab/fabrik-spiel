# Haengt die Laborbilder unten an den Atlas des Spiels an und legt Symbole fuer die Oberflaeche an.
import json,base64,shutil,sys
from PIL import Image
import numpy as np
G=__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'../../../game/')
im=lambda s:Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d']))
S={s['name']:s for s in json.load(open('out/kit_0.json'))}
A=Image.open(G+'pixel/atlas.png').convert('RGBA');J=json.load(open(G+'pixel/atlas.json'))
names=['labor','labor_schatten','labor_licht','last_labor']
new=not all(n in J for n in names)
if new:
    y0=A.height;B=Image.new('RGBA',(A.width,y0+max(S[n]['h'] for n in names)+2));B.paste(A,(0,0))
else:
    y0=min(J[n][1] for n in names)-1;B=A
    B.paste((0,0,0,0),(0,y0,B.width,B.height))
strip=np.zeros((B.height-y0,B.width,4),np.uint8);x=1
for n in names:
    s=S[n];a=np.array(im(s))
    if n=='labor_licht':a[s['h']*0+10:35,:,3]=a[10:35,:,3]//2 # Glasdach nur halb so hell
    strip[1:1+s['h'],x:x+s['w']]=a;J[n]=[x,y0+1,s['w'],s['h'],s['ox'],s['oy']];x+=s['w']+2
src=strip.copy();hole=strip[...,3]==0
for dy,dx in((0,1),(0,-1),(1,0),(-1,0),(1,1),(1,-1),(-1,1),(-1,-1)):
    r=np.roll(src,(dy,dx),(0,1));m=hole&(r[...,3]>0)&(strip[...,:3].sum(2)==0);strip[m,:3]=r[m,:3]
C=np.array(B);C[y0:]=strip;Image.fromarray(C).save(G+'pixel/atlas.png')
json.dump(dict(sorted(J.items())),open(G+'pixel/atlas.json','w'),indent=0,separators=(',',':'))
def ui(n,i):
    i.save(G+f'ui/{n}.png');shutil.copy(G+'ui/symbol_mine.png.import',G+f'ui/{n}.png.import')
s=[s for s in json.load(open('out/s_labor.json')) if s['name']=='labor'][0];i=im(s);i=i.crop(i.getbbox());print('symbol',i.size);ui('symbol_labor',i)
T='/home/user/entwurf/teile/'
for a,b in(('f2','w_kraftwerk'),('f3','w_oel'),('a_gruen_klein','w_windrad')):ui('forschung_'+b[2:],Image.open(T+a+'.png').convert('RGBA'))
# Glaeser: dieselbe Form, jede Sorte mit eigenem Zeichen, damit man sie auch ohne Farbe unterscheidet
h=lambda c:tuple(int(c[k:k+2],16) for k in(1,3,5))+(255,)
def glas(f,z):
    i=Image.new('RGBA',(10,13));st=h('#8b98a1')
    R=lambda x,y,w,H,c:i.paste(c,(x,y,x+w,y+H))
    for q in((3,0,4,1),(3,1,1,3),(6,1,1,3),(2,4,1,1),(7,4,1,1),(1,5,1,7),(8,5,1,7),(2,12,6,1)):R(*q,st)
    R(2,6,6,6,h(f));R(2,5,6,1,h('#14181d'));d=tuple(int(a*.45+b*.55) for a,b in zip(h(f)[:3],h('#20262c')[:3]))+(255,)
    for q in z:R(*q,d)
    return i
for n,f,z in(('rot','#a55a4b',[(3,8,4,2)]),('gruen','#77935a',[(3,9,2,1),(5,7,2,1),(4,8,2,1)]),('blau','#6489a6',[(3,7,1,3),(6,7,1,3),(4,8,2,1)]),('weiss','#c9c3b0',[(3,7,4,1),(3,9,4,1)])):ui('probe_'+n,glas(f,z))
i=Image.new('RGBA',(12,13));R=lambda x,y,w,H,c:i.paste(h(c),(x,y,x+w,y+H))
for q in((4,0,4,1),(4,1,1,4),(7,1,1,4),(3,5,1,2),(8,5,1,2),(2,7,1,2),(9,7,1,2),(1,9,1,3),(10,9,1,3),(2,12,8,1)):R(*q,'#9aa6ad')
for q in((4,7,4,2),(3,9,6,3)):R(*q,'#e2dfd2')
ui('forschungspunkte',i)
P=Image.new('RGBA',(300,60),'#20262c');x=4
for n in('symbol_labor','forschung_oel','forschung_kraftwerk','forschung_windrad','probe_rot','probe_gruen','probe_blau','probe_weiss','forschungspunkte'):
    q=Image.open(G+f'ui/{n}.png');P.alpha_composite(q,(x,4));x+=q.width+6
P.resize((1200,240),0).save('sym.png');print(B.size)
