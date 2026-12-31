# python3 ablegen.py WELLE: schreibt die Bilder einer Welle aus out/w.json als PNG + bilder.json nach out/welle{n}/
import json,base64,os,sys,shutil
from PIL import Image
w=int(sys.argv[1]);Z=f'out/welle{w}';shutil.rmtree(Z,ignore_errors=True);os.makedirs(Z+'/symbole');J={}
for s in json.load(open('out/w.json')):
    if s['welle']!=w:continue
    i=Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d']));n=s['name']
    if n=='symbol_fernmast':i=i.convert('RGBA');px=i.load();[px.__setitem__((x,y),tuple(min(255,round(c*1.55)) for c in px[x,y][:3])+(px[x,y][3],)) for x in range(i.width) for y in range(i.height) if sum(px[x,y][:3])>150] # duenne Teile brauchen auf dem Knopf mehr Helligkeit
    if n.startswith('symbol_'):i.save(f'{Z}/symbole/{n}.png');print(n,i.size);continue
    i.save(f'{Z}/{n}.png');J[n]=[s['w'],s['h'],s['ox'],s['oy']]
json.dump(dict(sorted(J.items())),open(Z+'/bilder.json','w'),indent=0,separators=(',',':'));print(len(J),'Bilder')
