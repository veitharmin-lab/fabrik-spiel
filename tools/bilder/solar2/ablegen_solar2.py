# python3 ablegen_solar2.py: schreibt alle Bilder von Solar Stufe 2 und 3 aus out/w.json als PNG + bilder.json nach out/solar2/, dazu out/leitungen_solar2.json
import json,base64,os,shutil
from PIL import Image
Z='out/solar2';shutil.rmtree(Z,ignore_errors=True);os.makedirs(Z+'/symbole');J={}
for s in json.load(open('out/w.json')):
    if s['welle']!='solar2':continue
    i=Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d']));n=s['name']
    if n.startswith('symbol_'):i.save(f'{Z}/symbole/{n}.png');print(n,i.size);continue
    i.save(f'{Z}/{n}.png');J[n]=[s['w'],s['h'],s['ox'],s['oy']]
json.dump(dict(sorted(J.items())),open(Z+'/bilder.json','w'),indent=0,separators=(',',':'));print(len(J),'Bilder')
p=json.load(open('out/punkte.json'));halb=lambda q:[round(q[0]/2),round(q[1]/2)];L={'dach':{}}
for n in('spiegelwerk','sonnenturm','siliziumofen','kristallzieher'):
    v=p.get(n,{})
    if 'dachisolator' in v:L['dach'][n]=halb(v['dachisolator'])
    for d in'ESWN':
        if d in v:L['dach'][f'{n}_{d}']=halb(v[d]['dachisolator'])
json.dump(L,open('out/leitungen_solar2.json','w'),indent=1)
