"""Zeichnet die beiden Bilder für das Forschungsfenster, die es im Atlas nicht gibt: Kamera am Mast und Rauchfilter. Aufruf: python3 mal.py [ORDNER], sonst nach game/ui."""
import os
import sys
from PIL import Image

ziel = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../game/ui")
C=dict(k='14181c',K='23292f',d='39434b',g='56636b',m='7f8d93',l='a9b3b1',w='d5d6c9',b='8fc0cf',B='2c4a5a',r='7a4232',R='5a2f26',s='a5654c',e='c08a66',y='6d654f',Y='8a8063',t='4a4638')
def rgb(h,a=255): return (int(h[:2],16),int(h[2:4],16),int(h[4:],16),a)
class P:
    def __init__(s,w,h): s.i=Image.new('RGBA',(w,h),(0,0,0,0))
    def r(s,x0,y0,x1,y1,c,a=255):
        for y in range(y0,y1+1):
            for x in range(x0,x1+1):
                if 0<=x<s.i.width and 0<=y<s.i.height: s.i.putpixel((x,y),rgb(C[c],a))
    def art(s,x,y,rows):
        for j,row in enumerate(rows):
            for i,ch in enumerate(row):
                if ch!=' ' and ch!='.': s.i.putpixel((x+i,y+j),rgb(C[ch]))
# Kamera am Mast
p=P(32,32)
p.art(0,0,[
"................................",
"......kkkkkkkkkkkkkkkkk.........",
"....kkwwwwwwwwwwwwwwwwwkk.......",
"...kwwllllllllllllllllllmk......",
"...kllmmmmmmmmmmmmmmmmmmgk......",
"...kkkkkkkkkkkkkkkkkkkkkkk......",
"....kBBkmmmmmmmmmmmmmggk........",
"...kBbBkmllmmmmmmmdmdggk........",
"...kBbbkmmmmmmmmmmdmdggk........",
"...kBBBkgmmmmmmmmmdmdgdk........",
"....kBBkgggggggggggggddk........",
".....kkkkkkkkkkkkkkkkkkk........",
".............kdgk..kkk..........",
"..............kdgkkdgk..........",
"...............kdggdgkk.........",
"................kkkdgmk.........",
"..................kdgmk.........",
"..................kdlmk.........",
"..................kgkmk.........",
"..................kdgmk.........",
"..................kdlmk.........",
"..................kgkmk.........",
"..................kdgmk.........",
"..................kdlmk.........",
"..................kgkmk.........",
"..................kdgmk.........",
"................kkkkkkkkk.......",
"...............kgmmmmmmmgk......",
"...............kdggggggggk......",
"..............tYYYYYYYYYYYt.....",
"...............ttttttttttt......",
"................................",
])
p.i.crop((2,1,28,31)).save(os.path.join(ziel, 'forschung_kameras.png'))
# Schornstein mit Filter
q=P(32,34)
q.art(0,0,[
".............ww.................",
"............wwwl................",
"............wwwl................",
".............ll....w............",
"..................ww............",
"...............ww..l............",
"..............wwwl..............",
"..............wwwl..............",
"...............ll...............",
"................................",
"...........kkkkkkkkkk...........",
"..........keesssssrrRk..........",
"...........kkkkkkkkkk...........",
"...........kessssrrRk...........",
".......kkkkkkkkkkkkkkkkkk.......",
"......kwwllllllllllllllmmk......",
"......klkkgkkgkkgkkgkkgkgk......",
"......klkdmkdmkdmkdmkdmkgk......",
"......klkdmkdmkdmkdmkdmkgk......",
"......klkdmkdmkdmkdmkdmkgk......",
"......klkkgkkgkkgkkgkkgkgk......",
"......kmggggggggggggggggdk......",
".......kkkkkkkkkkkkkkkkkk.......",
"...........kesssrsrrRk..........",
"...........kssrssrrRRk..........",
"...........kesssrsrrRk..........",
"...........krrrrrrRRRk..........",
"...........kesssrsrrRk..........",
"...........kssrssrrRRk..........",
"...........kesssrsrrRk..........",
".........kkkkkkkkkkkkkkk........",
"........kgmmmmmmmmmmmmggk.......",
".......tYYYYYYYYYYYYYYYYYt......",
"........tttttttttttttttt........",
])
q.i.crop((5,0,28,34)).save(os.path.join(ziel, 'forschung_rauchfilter.png'))
