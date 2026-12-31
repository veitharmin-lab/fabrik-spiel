# python3 ablegen.py WELLE: schreibt die Bilder einer Welle aus out/w.json als PNG + bilder.json nach out/welle{n}/, bei solar1 nach out/solar1/
import json,base64,os,sys,shutil
from PIL import Image
w=sys.argv[1];Z=f'out/welle{w}' if w.isdigit() else f'out/{w}';shutil.rmtree(Z,ignore_errors=True);os.makedirs(Z+'/symbole');J={}
for s in json.load(open('out/w.json')):
    if str(s['welle'])!=w:continue
    i=Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d']));n=s['name']
    if n.startswith('symbol_'):i.save(f'{Z}/symbole/{n}.png');print(n,i.size);continue
    i.save(f'{Z}/{n}.png');J[n]=[s['w'],s['h'],s['ox'],s['oy']]
json.dump(dict(sorted(J.items())),open(Z+'/bilder.json','w'),indent=0,separators=(',',':'));print(len(J),'Bilder')
p=json.load(open('out/punkte.json'));halb=lambda q:[round(q[0]/2),round(q[1]/2)]
SOLAR=('glasofen','modulwerk','wechselrichter','sandspeicher')
def leitungen(namen,ziel):
    L={'dach':{}}
    for n,v in p.items():
        if n not in namen:continue
        for d in'ESWN':
            if d in v and 'dachisolator' in v[d]:L['dach'][f'{n}_{d}']=halb(v[d]['dachisolator'])
        if 'isolatoren' in v:L[n+'_isolatoren']=[halb(q) for q in v['isolatoren'].values()]
    L['rand3']={'E':[2,4,7],'S':[5,6,7],'W':[0,3,5],'N':[0,1,2]} # Gebaeude mit acht Isolatoren: Nummer je Seite und Feld
    json.dump(L,open(ziel,'w'),indent=1)
if w=='solar1':leitungen(SOLAR,'out/leitungen_solar1.json')
else:leitungen([n for n in p if n not in SOLAR],'out/leitungen_wind.json')
