# titel.py NAME(mit | als Umbruch) ZIEL.png [GROESSE] : Titelbild 630x500 aus der Startbild-Landschaft
import sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
name,ziel=sys.argv[1].split('|'),sys.argv[2]; g=int(sys.argv[3]) if len(sys.argv)>3 else 46
W,H=630,500
im=Image.open('out/w_1280x600.png').convert('RGB').crop((577,72,1077,469)).resize((2000,1588),Image.NEAREST).resize((W,H),Image.BOX)
# Himmel hinter der Schrift etwas ruhiger und dunkler
d=Image.new('L',(1,H)); [d.putpixel((0,y),int(150*max(0,1-y/235))) for y in range(H)]
im=Image.composite(Image.new('RGB',(W,H),(27,33,52)),im,d.resize((W,H)))
# Schrift auf dem groben Raster (2 Punkte je Bildpunkt), damit sie zur Pixelgrafik passt
f=ImageFont.truetype('Barlow-SemiBold.ttf',g)
m=Image.new('L',(W//2,H//2)); z=ImageDraw.Draw(m); z.fontmode='1'
y=-3
for t in name: z.text((15,y),t,font=f,fill=255); y+=int(g*0.92)
print(name,'Breite',m.getbbox())
def gross(a): return a.resize((W,H),Image.NEAREST)
rand=m.filter(ImageFilter.MaxFilter(3)); s=Image.new('L',m.size); s.paste(rand,(0,1)); s=Image.composite(Image.new('L',m.size,255),rand,s)
im.paste((24,26,38),(0,0),gross(s))
im.paste((168,128,92),(0,2),gross(m))
im.paste((242,231,206),(0,0),gross(m))
im.save(ziel)
