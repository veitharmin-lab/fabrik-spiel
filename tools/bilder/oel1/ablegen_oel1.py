# python3 ablegen_oel1.py: schreibt alle Bilder von Oel Teil 1 aus out/w.json als PNG + bilder.json nach out/oel1/, dazu out/leitungen_oel1.json (Bildpunkte)
import json,base64,os,shutil
from PIL import Image
Z='out/oel1';shutil.rmtree(Z,ignore_errors=True);os.makedirs(Z+'/symbole');J={}
for s in json.load(open('out/w.json')):
    if s['welle']!='oel1':continue
    i=Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d']));n=s['name']
    if n.startswith('symbol_'):i.save(f'{Z}/symbole/{n}.png',optimize=True);print(n,i.size);continue
    i.save(f'{Z}/{n}.png',optimize=True);J[n]=[s['w'],s['h'],s['ox'],s['oy']]
json.dump(dict(sorted(J.items())),open(Z+'/bilder.json','w'),indent=0,separators=(',',':'));print(len(J),'Bilder,',sum(v[0]*v[1] for v in J.values()),'Bildpunkte')
p=json.load(open('out/punkte.json'));halb=lambda q:[round(q[0]/2),round(q[1]/2)];L={'dach':{}}
for d in'ESWN':
    if 'tiefpumpe' in p:L['dach'][f'tiefpumpe_{d}']=halb(p['tiefpumpe'][d]['dachisolator'])
if 'oelkraftwerk' in p:L['oelkraftwerk_isolatoren']={d:[halb(p['oelkraftwerk'][d]['isolator'])] for d in'ESWN'};L['oelkraftwerk_rauch']={d:halb(p['oelkraftwerk'][d]['rauch']) for d in'ESWN'}
json.dump(L,open('out/leitungen_oel1.json','w'),indent=1)
