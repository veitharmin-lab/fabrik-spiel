import json,re
from PIL import Image
J=json.load(open('ebenen/out/ebenen.json'));A=Image.open('ebenen/out/ebenen.png');bad=[]
for k,(x,y,w,h,dx,dy) in J.items():
    if k.endswith('_schatten')or k.startswith('symbol_'):continue
    o=re.match('ort|heimat',k);land=k.startswith('land_')
    mw,mh=(104,95)if o else(60,60)if land else(44,50)
    if w>mw or h>mh:bad.append((k,w,h,dx,dy))
    if x+w>A.width or y+h>A.height:bad.append((k,'ausserhalb'))
    if not k.endswith('_licht')and re.sub(r'(?<=(?:wind|chen)_\d)_\d$','',k)+'_schatten'not in J:bad.append((k,'ohne Schatten'))
print(len(J),'Bilder, auffaellig:',bad)
