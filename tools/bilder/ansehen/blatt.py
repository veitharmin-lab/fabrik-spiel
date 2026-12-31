import json,base64,sys,os
from PIL import Image
S=json.load(open('out/w.json'));J={s['name']:Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d']))for s in S}
for w in('gruppe','firma'):
    N=[n for n in J if n.startswith(w)and n.endswith('_gross')]
    if not N:continue
    I=Image.new('RGBA',(4*250,-(-len(N)//4)*150),(33,38,46,255))
    for i,n in enumerate(N):
        x,y=i%4*250,i//4*150;a=J[n];I.alpha_composite(a,(x+2+(160-a.width)//2,y+146-a.height));b=J[n[:-6]];I.alpha_composite(b,(x+168,y+146-b.height))
    I=I.resize((I.width*2,I.height*2),0).convert('RGB');I.save(f'out/{w}.png')
for n in J:
    a=J[n];J[n].save(f'out/{n}.png');m=(160,144)if n.endswith('_gross')else(72,64)
    if a.width>m[0]or a.height>m[1]:print('ZU GROSS',n,a.size)
