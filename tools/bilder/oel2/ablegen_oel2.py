# python3 ablegen_oel2.py: schreibt alle Bilder von Oel Teil 2 aus out/w.json als PNG + bilder.json nach out/oel2/, dazu out/leitungen_oel2.json (Bildpixel)
import json,base64,os,shutil
from PIL import Image
Z='out/oel2';shutil.rmtree(Z,ignore_errors=True);os.makedirs(Z+'/symbole');J={}
for s in json.load(open('out/w.json')):
    if s['welle']!='oel2':continue
    i=Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d']));n=s['name']
    if n.startswith('symbol_'):i.save(f'{Z}/symbole/{n}.png');print(n,i.size);continue
    i.save(f'{Z}/{n}.png');J[n]=[s['w'],s['h'],s['ox'],s['oy']]
json.dump(dict(sorted(J.items())),open(Z+'/bilder.json','w'),indent=0,separators=(',',':'));print(len(J),'Bilder,',sum(v[0]*v[1] for v in J.values()),'Bildpunkte')
p=json.load(open('out/punkte.json'));halb=lambda q:[round(q[0]/2),round(q[1]/2)];L={'dach':{}}
for n in('kolonne','koker','einpresssonde'):
    for d in'ESWN':
        if d in p.get(n,{}):L['dach'][f'{n}_{d}']=halb(p[n][d]['dachisolator'])
L['motorenhalle_isolatoren']={d:[halb(p['motorenhalle'][d]['isolator'])] for d in'ESWN'} # ein Isolator, vorn in der Mitte
L['motorenhalle_rauch']={d:[halb(q) for q in p['motorenhalle'][d]['auspuff']] for d in'ESWN'} # zwei Auspuffrohre
L['kolonne_fackel']={d:halb(p['kolonne'][d]['fackel']) for d in'ESWN'}
json.dump(L,open('out/leitungen_oel2.json','w'),indent=1)
