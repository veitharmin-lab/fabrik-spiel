import json,base64,sys
from PIL import Image
import os
G=(os.environ.get('ATLAS') or 'atlas').rstrip('/')+'/' # Ordner mit atlas.png und atlas.json des Spiels (Kopie aus game/pixel/)
A=Image.open(G+'atlas.png').convert('RGBA');J=json.load(open(G+'atlas.json'))
N={}
def lade(f='out/w.json'):
    for s in json.load(open(f)):N[s['name']]=(Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d'])),s['ox'],s['oy'])
def spr(n):
    if n not in N and n not in J and n.endswith('_schatten'):return Image.new('RGBA',(1,1)),0,0
    if n in N:return N[n]
    x,y,w,h,a,b=J[n];return A.crop((x,y,x+w,y+h)),a,b
def put(P,n,o):
    s,a,b=spr(n);X,Y=o[0]+a,o[1]+b;u,w=max(0,-X),max(0,-Y)
    if u<s.width and w<s.height and X<P.width and Y<P.height:P.alpha_composite(s,(X+u,Y+w),(u,w))
    return P
def bogen(cells,cw,ch,cols,out,z=3,o=(10,10),bg=(102,115,92,255)):
    rows=(len(cells)+cols-1)//cols;P=Image.new('RGBA',(cw*cols,ch*rows),bg) if not isinstance(bg,Image.Image) else bg.resize((cw*cols,ch*rows),0)
    for i,c in enumerate(cells):
        for n in c:
            q=(0,0)
            if isinstance(n,tuple):n,q=n
            P=put(P,n,((i%cols)*cw+o[0]+q[0],(i//cols)*ch+o[1]+q[1]))
    P=P.resize((P.width*z,P.height*z),0);P.save(out);print(out,P.size)
