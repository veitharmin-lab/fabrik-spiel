# Uebersicht: alle Bilder mit Schatten auf Boden, vergroessert. Aufruf: muster breite_feld hoehe_feld spalten zoom datei [nacht]
import json,sys,re
from PIL import Image,ImageDraw
A=Image.open('ebenen/out/ebenen.png');J=json.load(open('ebenen/out/ebenen.json'))
rx,fw,fh,n,z,out=sys.argv[1],*map(int,sys.argv[2:6]),sys.argv[6];nacht=len(sys.argv)>7
N=[k for k in J if re.search(rx,k)and not k.endswith(('_schatten','_licht'))and not re.search(r'^((wind|drachen)_.*|rakete)_[1-9]$',k)]
N.sort(key=lambda k:(re.sub(r'_\d.*','',k),k));R=-(-len(N)//n);I=Image.new('RGBA',(n*fw,R*fh),(102,115,92,255));d=[]
def put(I,k,x,y):
    if k in J:
        a,b,w,h,ox,oy=J[k];s=A.crop((a,b,a+w,b+h));I.alpha_composite(s,(max(0,x+ox),max(0,y+oy)))
for i,k in enumerate(N):
    x=i%n*fw+(fw-(96 if re.match('ort|heimat',k)else 32))//2;y=i//n*fh+fh-(75 if re.match('ort|heimat',k)else 25)-6
    b=re.sub(r'_0$','',k) if k.startswith(('wind','drachen','rakete')) else k
    put(I,b+'_schatten',x,y);put(I,k,x,y)
if nacht:
    I=Image.blend(I,Image.new('RGBA',I.size,(20,28,60,255)),.0);r,g,b,a=I.split();I=Image.merge('RGBA',(r.point(lambda v:int(v*.56)),g.point(lambda v:int(v*.62)),b.point(lambda v:int(v*.82)),a))
    for i,k in enumerate(N):
        x=i%n*fw+(fw-(96 if re.match('ort|heimat',k)else 32))//2;y=i//n*fh+fh-(75 if re.match('ort|heimat',k)else 25)-6;put(I,k+'_licht',x,y)
I=I.resize((I.width*z,I.height*z),0).convert('RGB');I.save(out);print(len(N),I.size)
