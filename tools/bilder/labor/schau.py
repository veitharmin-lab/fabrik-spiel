import json,base64
from PIL import Image
S={s['name']:s for s in json.load(open('out/kit_0.json'))}
im=lambda s:Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d']))
P=Image.new('RGBA',(330,170),(102,115,92,255));O=(25,70)
atl=Image.open(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'../../../game/pixel/atlas.png'));J=json.load(open(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'../../../game/pixel/atlas.json')))
def put(n,o):
    if n in S:s=S[n];P.alpha_composite(im(s),(o[0]+s['ox'],o[1]+s['oy']))
    else:x,y,w,h,a,b=J[n];P.alpha_composite(atl.crop((x,y,x+w,y+h)),(o[0]+a,o[1]+b))
for i,l in enumerate([[],['labor_licht']]):
    o=(O[0]+i*108,O[1])
    for n in['labor_schatten','labor']+l:put(n,o)
for n in['kraftwerk_E_schatten','kraftwerk_E']:put(n,(O[0]+212,O[1]))
put('last_labor',(5,130))
P.resize((1320,680),0).save('schau.png');print({n:(s['w'],s['h'],s['ox'],s['oy']) for n,s in S.items()})
