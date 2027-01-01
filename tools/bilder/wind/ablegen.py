# python3 ablegen.py WELLE: schreibt die Bilder einer Welle aus out/w.json als PNG + bilder.json nach out/welle{n}/
import json,base64,os,sys,shutil
from PIL import Image
w=int(sys.argv[1]);Z=f'out/welle{w}';shutil.rmtree(Z,ignore_errors=True);os.makedirs(Z+'/symbole');J={}
for s in json.load(open('out/w.json')):
    if s['welle']!=w:continue
    i=Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d']));n=s['name']
    if n.startswith('symbol_'):i.save(f'{Z}/symbole/{n}.png');print(n,i.size);continue
    i.save(f'{Z}/{n}.png');J[n]=[s['w'],s['h'],s['ox'],s['oy']]
json.dump(dict(sorted(J.items())),open(Z+'/bilder.json','w'),indent=0,separators=(',',':'));print(len(J),'Bilder')
p=json.load(open('out/punkte.json'));L={'dach':{},'windrad_isolatoren':[]}
halb=lambda q:[round(q[0]/2),round(q[1]/2)]
for n,v in p.items():
    for d in'ESWN':
        if d in v and 'dachisolator' in v[d]:L['dach'][f'{n}_{d}']=halb(v[d]['dachisolator'])
    if 'isolatoren' in v:L[n+'_isolatoren']=[halb(q) for q in v['isolatoren'].values()]
L['rand3']={'E':[2,4,7],'S':[5,6,7],'W':[0,3,5],'N':[0,1,2]} # windrad2 und batterie: Nummer des Isolators je Seite und Feld
json.dump(L,open('out/leitungen_wind.json','w'),indent=1)
