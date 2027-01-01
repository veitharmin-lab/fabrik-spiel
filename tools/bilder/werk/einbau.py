# python3 einbau.py SATZ...: setzt die fertigen Saetze (out/SATZ/w.json) in den Atlas des Spiels ein und packt ihn neu.
# Alte Bilder, die ein Satz ersetzt (RAUS), fallen weg. Dazu kommen die Masse in game/pixel/werk.json und die Symbole im Baumenue.
import json,os,re,subprocess,sys
import numpy as np
from PIL import Image
import klein,zeig as z
G=z.G;HIER=z.HIER
RAUS={'mine':r'(mine|rad|halde|trichter|brocken)_','kraftwerk':r'kraftwerk_','band':r'(band|bandbruecke|splitter)\d?_','kabel':r'(kabel|anschluss)\d?_','kran':r'kran_'}
saetze=sys.argv[1:];K=json.load(open(G+'atlas.json'));neu={}
for s in saetze:
    z.J.clear();z.lade(s)
    for n in list(K):
        if re.match(RAUS[s],n):del K[n]
    for n,b in z.J.items():K.pop(n,None);neu[n]=b
def fuellen(b):# Farbe unter die durchsichtigen Pixel am Rand ziehen, damit weiches Filtern keine dunklen Raender macht
    g=Image.new('RGBA',(b.width+2,b.height+2));g.paste(b,(1,1));a=np.array(g);src=a.copy();hole=a[...,3]==0
    for dy,dx in((0,1),(0,-1),(1,0),(-1,0),(1,1),(1,-1),(-1,1),(-1,-1)):
        s=np.roll(src,(dy,dx),(0,1));m=hole&(s[...,3]>0)&(a[...,:3].sum(2)==0);a[m,:3]=s[m,:3]
    return Image.fromarray(a)
alle={n:(z.A.crop((v[0],v[1],v[0]+v[2],v[1]+v[3])),v[4],v[5])for n,v in K.items()};alle.update(neu)
alle.update(klein.bilder({n:(b.width,b.height,ox,oy)for n,(b,ox,oy)in alle.items()}))
W=z.A.width;x=y=row=0;orte={};schon={}
for n in sorted(alle,key=lambda n:(-alle[n][0].height,n)):
    b=alle[n][0];k=(b.size,b.tobytes())
    if k in schon:orte[n]=orte[schon[k]];continue # gleiche Bilder liegen nur einmal im Atlas
    schon[k]=n
    if x+b.width+2>W:x=0;y+=row;row=0
    orte[n]=(x,y);x+=b.width+2;row=max(row,b.height+2)
B=Image.new('RGBA',(W,y+row));J={}
for n in schon.values():B.paste(fuellen(alle[n][0]),orte[n])
for n,(x,y)in orte.items():b,ox,oy=alle[n];J[n]=[x+1,y+1,b.width,b.height,ox,oy]
B.save(G+'atlas.png',optimize=True);json.dump(dict(sorted(J.items())),open(G+'atlas.json','w'),indent=0,separators=(',',':'))
subprocess.run(['node','punkte.mjs',G+'werk.json'],cwd=HIER,check=True)
def symbol(n,*lagen,stufe=None):
    i=Image.new('RGBA',(200,200));[z.put(i,l,60,90)for l in lagen];i=i.crop(i.getbbox());f=min(1,44/max(i.size))
    if f<1:i=i.resize((round(i.width*f),round(i.height*f)),Image.BOX)
    i.save(f'{HIER}/../../../game/ui/symbol_{n}.png')
z.J.clear();z.J.update(alle)
if 'mine'in saetze:symbol('mine','mine_E_1','mine_E_licht','halde_kohle_E','rad_E_1_0')
if 'kraftwerk'in saetze:symbol('kraftwerk','kraftwerk_E_1')
if 'band'in saetze:symbol('band','band_E_0');symbol('splitter','splitter_E_7','splitter_teller_0');symbol('bandbruecke','band_S_0','bandbruecke_innen_frei','bandbruecke_E_frei_0');klein.schnell(alle['band_E_0'][0]).save(f'{HIER}/../../../game/ui/upgrade_baender.png')
print(len(neu),'neue Bilder, Atlas',B.size,len(J),'Namen,',len(schon),'verschiedene Bilder')
