# kleine Bilder fuer die vier Landschaftsknoepfe: 132 x 72, im Spiel in Originalgroesse zeigen
from PIL import Image
import sys
A={'wiese':(330,215),'wueste':(165,190),'bergland':(300,140)};D=sys.argv[1];Q={}
for n,(x,y) in A.items():
    Q[n]=Image.open(f'start/{n}.png').convert('RGB').crop((x,y,x+264,y+144)).resize((132,72),Image.BOX);Q[n].save(f'{D}/karte_{n}.png')
z=Image.new('RGB',(132,72))
for y in range(72):
    for x in range(132):
        k=x+(y-36)*.5;g=[44,88];n='wiese' if k<g[0] else 'wueste' if k<g[1] else 'bergland';z.putpixel((x,y),(29,34,42) if min(abs(k-q)for q in g)<1.5 else Q[n].getpixel((x,y)))
z.save(f'{D}/karte_zufall.png')
