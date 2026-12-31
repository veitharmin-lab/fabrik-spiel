import json,base64,sys
from PIL import Image,ImageDraw
J={}
for s in json.load(open('out/w.json')):J[s['name']]=(Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d'])),s['ox'],s['oy'])
P=json.load(open('out/punkte.json'))
def bild(w,h):
    i=Image.new('RGBA',(w*32,h*25),(74,84,72,255));d=ImageDraw.Draw(i)
    for x in range(w):
        for y in range(h):
            if (x+y)%2:d.rectangle([x*32,y*25,x*32+31,y*25+24],fill=(78,88,75,255))
    return i
def put(i,n,x,y):
    if n in J:b,ox,oy=J[n];i.alpha_composite(b,(max(0,x*32+ox),max(0,y*25+oy)),(max(0,-(x*32+ox)),max(0,-(y*25+oy))))
A=Image.open(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'../../../game/pixel/atlas.png')).convert('RGBA');AJ=json.load(open(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'../../../game/pixel/atlas.json')))
for n in ['strommast','strommast_schatten','windrad2','windrad2_schatten','windrad2_rotor_0','kraftwerk2_E','kraftwerk2_E_schatten','batterie','batterie_schatten']:
    x,y,b,h,ox,oy=map(int,AJ[n]);J[n]=(A.crop((x,y,x+b,y+h)),ox,oy)
if __name__=='__main__':
    a=bild(28,16)
    for k,d in enumerate('ESWN'):
        put(a,'umspannwerk_'+d+'_schatten',1+k*7,4)
        put(a,'umspannwerk_'+d,1+k*7,4)
    for k in range(8):
        put(a,f'fernmast_{k}_schatten',2+k*3,13);
    for k in range(8):put(a,f'fernmast_{k}',2+k*3,13)
    for n,x in [('windrad2',26),('strommast',25),('batterie',23)]:put(a,n+'_schatten',x,12);put(a,n,x,12)
    a=a.resize((a.width*2,a.height*2),0);a.save('out/zeig.png');print(a.size)
