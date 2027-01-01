# packt alle Teile in einen Atlas + JSON
import json,glob,base64
from PIL import Image
S=[]
for f in sorted(glob.glob('ebenen/out/kit_*.json')):S+=json.load(open(f))
S.sort(key=lambda s:(-s['h'],s['name']))
W=1024;x=y=1;row=0;pos=[]
for s in S:
    if x+s['w']+2>W:x=1;y+=row+2;row=0
    pos.append((x,y));x+=s['w']+2;row=max(row,s['h'])
A=Image.new('RGBA',(W,y+row+1));J={}
for s,(x,y) in zip(S,pos):
    A.paste(Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d'])),(x,y));J[s['name']]=[x,y,s['w'],s['h'],s['ox'],s['oy']]
A.save('ebenen/out/ebenen.png');json.dump(dict(sorted(J.items())),open('ebenen/out/ebenen.json','w'),indent=0,separators=(',',':'))
print(len(J),A.size)

import numpy as np,os
os.makedirs('ebenen/symbole',exist_ok=True)
for k in[k for k in J if k.startswith('symbol_')]:
    x,y,w,h,_,_=J.pop(k);s=A.crop((x,y,x+w,y+h));s=s.crop(s.getbbox());assert s.width<=40 and s.height<=42,(k,s.size);s.save(f'ebenen/symbole/{k}.png');A.paste((0,0,0,0),(x,y,x+w,y+h))
a=np.array(A);hole=a[...,3]==0;src=a.copy()
for dy,dx in((0,1),(0,-1),(1,0),(-1,0),(1,1),(1,-1),(-1,1),(-1,-1)):
    s=np.roll(src,(dy,dx),(0,1));m=hole&(s[...,3]>0)&(a[...,:3].sum(2)==0);a[m,:3]=s[m,:3]
Image.fromarray(a).save('ebenen/out/ebenen.png')
M={}
for f in sorted(glob.glob('ebenen/out/mund_*.json')):M.update(json.load(open(f)))
json.dump(dict(sorted(M.items())),open('ebenen/out/rauch.json','w'),separators=(',',':'))
