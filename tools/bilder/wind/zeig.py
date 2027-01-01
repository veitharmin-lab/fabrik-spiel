import json,base64,sys
from PIL import Image
G=__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'../../../game/pixel/')
A=Image.open(G+'atlas.png').convert('RGBA');J=json.load(open(G+'atlas.json'))
N={}
def lade(f='out/w.json'):
    for s in json.load(open(f)):N[s['name']]=(Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d'])),s['ox'],s['oy'])
def spr(n):
    if n in N:return N[n]
    x,y,w,h,a,b=J[n];return A.crop((x,y,x+w,y+h)),a,b
def put(P,n,o):
    s,a,b=spr(n);t=Image.new('RGBA',P.size);t.paste(s,(o[0]+a,o[1]+b));return Image.alpha_composite(P,t)
def bogen(cells,cw,ch,cols,out,z=3,o=(10,10),bg=(102,115,92,255)):
    rows=(len(cells)+cols-1)//cols;P=Image.new('RGBA',(cw*cols,ch*rows),bg) if not isinstance(bg,Image.Image) else bg.resize((cw*cols,ch*rows),0)
    for i,c in enumerate(cells):
        for n in c:
            q=(0,0)
            if isinstance(n,tuple):n,q=n
            P=put(P,n,((i%cols)*cw+o[0]+q[0],(i//cols)*ch+o[1]+q[1]))
    P=P.resize((P.width*z,P.height*z),0);P.save(out);print(out,P.size)
