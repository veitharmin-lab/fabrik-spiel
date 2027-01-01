# python3 schau.py SATZ ZIEL.png ZEILE...: Musterbogen. Eine Zeile ist BILD,LAGE,LAGE;BILD,... Je Bild eine Kachel
import sys,zeig as z
from PIL import ImageDraw
z.lade(*sys.argv[1].split('+'));Z=[r.split(';')for r in sys.argv[3:]];W,H=int(z.os.environ.get('KB',150)),int(z.os.environ.get('KH',140));OX,OY=int(z.os.environ.get('OX',24)),int(z.os.environ.get('OY',50))
i=z.bild(W*max(map(len,Z)),H*len(Z))
for r,zeile in enumerate(Z):
    for c,f in enumerate(zeile):
        for n in f.split(','):
            if n in z.J or n in z.AJ:z.put(i,n,c*W+OX,r*H+OY)
            elif n:print('fehlt',n)
z.sichern(i,sys.argv[2],int(z.os.environ.get('Z',2)))
