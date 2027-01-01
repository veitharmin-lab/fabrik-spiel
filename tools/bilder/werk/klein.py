# Was Figur und Gehilfen auf dem Ruecken tragen, von Hand gesetzt: bei 14 Punkten Breite wird jede Verkleinerung Matsch. einbau.py nimmt es mit auf.
from PIL import Image
FARBE={'.':None,'k':'10191c','d':'2f3b3d','r':'5a8582','s':'677779','l':'a2aaa0','v':'415057','c':'efe3c2','o':'d9602b','g':'8b9795','b':'8a3f2b','w':'5c2a22','y':'f3bf55','x':'20272c','z':'39434a','f':'ffb23c'}
BILD={
'last_band':"""kkkkkkkkkkkkkk
kssssssssssssk
kddrddrddrdddk
kddrddrddrdddk
kddrddrddrdddk
kddrddrddrdddk
kllllllllllllk
kvvkvvvkvvvkvk
kvvvvvvvvvvvvk
.kkkkkkkkkkkk.""",
'last_bandbruecke':"""....kkkkkkkkkk....
...kssssssssssk...
..ksdrddrddrddsk..
.ksddrddrddrddrsk.
ksdrddrddrddrddrsk
ksdrddrddrddrddrsk
kllllllllllllllllk
kvvvkkkkkkkkkkvvvk
kvvkdddrdddrddkvvk
kvvkdddrdddrddkvvk
kvvkdddrdddrddkvvk
kkkk..........kkkk""",
'last_splitter':"""kkkkkkkkkkkkkk
kllllllllllllk
kssskkkkkksssk
ksskddccddkssk
ksskddccddkssk
ksskccoocckssk
ksskccoocckssk
ksskddccddkssk
kssskkkkkksssk
kllllllllllllk
kvvvvvvvvvvvvk
kkkkkkkkkkkkkk""",
'last_mine':"""......kkkkkk..
.....kocooock.
....kookkkkook
....kokdggdkck
....kckdggdkok
kkkkkookkkkook
kssssskocooock
klllllkkkkkkk.
kywywykbbbbbk.
kbbbbbkbbbbbk.
kllllllllllllk
.kkkkkkkkkkkk.""",
'last_kraftwerk':""".........kkkk.
.........kook.
.........kcck.
.........kook.
kkkkk.kkkkcck.
kxzxkkllllook.
kzxxkllllllllk
kxxzkssssssssk
kxzxkyyyyyyyyk
kzxxkbbbbbbbbk
kxxzkbwkkkkwbk
kxzxkbwkffkwbk
kssskbbkffkbbk
kkkkkkkkkkkkkk"""}
def bilder(alt): # alt: {Name: (Breite, Hoehe, ox, oy)} der bisherigen Bilder, Mitte und Unterkante bleiben
    for n,t in BILD.items():
        z=t.split('\n');assert len({len(r)for r in z})==1,n
        i=Image.new('RGBA',(len(z[0]),len(z)))
        for y,r in enumerate(z):
            for x,c in enumerate(r):
                if FARBE[c]:i.putpixel((x,y),tuple(bytes.fromhex(FARBE[c]))+(255,))
        b,h,ox,oy=alt[n];yield n,(i,ox+(b-i.width)//2,oy+h-i.height)
    yield 'weiss',(Image.new('RGBA',(4,4),(255,)*4),0,0) # fuer einfarbige Flaechen, siehe Atlas.Fill
def schnell(band): # Zeichen fuer das Upgrade der Baender: ein Stueck Band, zwei Brocken Kohle mit Fahrtstrichen
    i=band.crop((1,1,31,27)).copy()
    for x,y in((12,7),(22,7),(17,14)):
        for a in range(-2,3):
            for b in range(-2,3):
                if abs(a)+abs(b)<4:i.putpixel((x+a,y+b),(16,25,28,255) if abs(a)+abs(b)==3 or max(abs(a),abs(b))==2 else (69,80,88,255) if b<0 else (38,45,57,255))
        for a in range(-8,-3):i.putpixel((x+a,y),(239,227,194,255))
    return i
