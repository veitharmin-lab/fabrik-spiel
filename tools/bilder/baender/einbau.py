# python3 einbau.py REPO: haengt die Bilder unten an den Atlas des Spiels an (oder ersetzt sie an ihrem Platz) und schreibt die beiden Symbole.
# Erst "bash los.sh" laufen lassen, das zeichnet alles nach out/w.json.
import json,os,sys
import numpy as np
from PIL import Image
import zeig
R=sys.argv[1];G=R+'/game/pixel/';J=zeig.J
neu=[n for n in J if n.startswith(('bandbruecke_','splitter_','last_splitter','last_bandbruecke'))]
A=Image.open(G+'atlas.png').convert('RGBA');text=open(G+'atlas.json').read();K=json.loads(text)
def fuellen(b):# Farbe unter die durchsichtigen Pixel am Rand ziehen, damit weiches Filtern keine dunklen Raender macht
    g=Image.new('RGBA',(b.width+2,b.height+2));g.paste(b,(1,1));a=np.array(g);src=a.copy();hole=a[...,3]==0
    for dy,dx in((0,1),(0,-1),(1,0),(-1,0),(1,1),(1,-1),(-1,1),(-1,-1)):
        s=np.roll(src,(dy,dx),(0,1));m=hole&(s[...,3]>0)&(a[...,:3].sum(2)==0);a[m,:3]=s[m,:3]
    return Image.fromarray(a)
if all(n in K and tuple(K[n][2:4])==J[n][0].size for n in neu):
    for n in neu:A.paste(fuellen(J[n][0]),(K[n][0]-1,K[n][1]-1));K[n][4:]=J[n][1:]
else:
    for n in neu:assert n not in K,n+' hat eine andere Groesse als im Atlas'
    W=A.width;x=0;y=A.height;row=0;orte={}
    for n in sorted(neu,key=lambda n:(-J[n][0].height,n)):
        b=J[n][0]
        if x+b.width+2>W:x=0;y+=row;row=0
        orte[n]=(x,y);x+=b.width+2;row=max(row,b.height+2)
    B=Image.new('RGBA',(W,y+row));B.paste(A,(0,0));A=B
    for n,(x,y)in orte.items():
        b,ox,oy=J[n];A.paste(fuellen(b),(x,y));K[n]=[x+1,y+1,b.width,b.height,ox,oy]
A.save(G+'atlas.png',optimize=True)
json.dump(dict(sorted(K.items())),open(G+'atlas.json','w'),indent=0,separators=(',',':'))
# Symbole
def symbol(n,b):
    b=b.crop(b.getbbox());b.save(f'{R}/game/ui/symbol_{n}.png');open(f'{R}/game/ui/symbol_{n}.png.import','w').write('[remap]\n\nimporter="keep"\n');print(n,b.size)
i=Image.new('RGBA',(40,40));zeig.put(i,'splitter_E_7',4,10);zeig.put(i,'splitter_teller_0',4,10);symbol('splitter',i)
i=Image.new('RGBA',(96,90));[zeig.put(i,'band_S_0',32,y)for y in(15,40,65)];[zeig.put(i,'band_E_0',x,40)for x in(0,64)]
zeig.put(i,'bandbruecke_innen_frei',32,40);zeig.put(i,'bandbruecke_E_frei_0',32,40)
b=i.crop((27,25,69,66));symbol('bandbruecke',b)
print(len(neu),'Bilder, Atlas',A.size)
