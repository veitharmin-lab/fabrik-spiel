"""setzt Beschreibungen, Lautstärken und die fertigen MP3 in die Vergleichsseite"""
import json,re,shutil,os,sys
T=json.load(open('texte.json')); D={d:dict(T[d]['beschreibung']) for d in('werkstatt','klingend','pixel')}
for d in D:
    D[d]['bauen']=D[d]['bauen_1'].replace(' setzt auf, tiefer Holzton, Riegel rastet ein',' setzt auf, ein Riegel rastet ein')
    for i in'123': D[d].pop('bauen_'+i)
    D[d]={k:v[0].upper()+v[1:] for k,v in D[d].items()}
p='seite/index.html'; s=open(p).read()
s=re.sub(r'/\*TEXT\*/.*?/\*ENDE\*/',lambda m:'/*TEXT*/'+json.dumps(D,ensure_ascii=False,separators=(',',':'))+'/*ENDE*/',s,flags=re.S)
s=re.sub(r'const SCHLEIFEN=.*?;\n',lambda m:"const SCHLEIFEN={tag:['Wiese am Tag',24,[[0,0,1.25]]],nacht:['Wiese bei Nacht',24,[[0,0,1.25]]],mine:['Mine',8,[[-.55,0,.5],[-.38,2,.38],[-.5,10/3,.38]]],band:['Förderband',8,[[-.35,0,.8]]],kraftwerk:['Kraftwerk',8,[[-.1,0,.65]]],windrad:['Windrad',8,[[.12,0,.8]]],leitung:['Stromleitung',8,[[.25,0,1.3]]],stadt:['Stadt',24,[[.35,0,1.4]]],hacke:['Kohle abbauen',8,[[-.6,0,.55]]]};\n",s,flags=re.S)
s=s.replace("/70)**2*1.6","/70)**2*.5"); open(p,'w').write(s)
for d in D:
    for f in os.listdir(d):
        if f.endswith('.mp3'): shutil.copy(f'{d}/{f}',f'seite/klang/{d}/{f}')
