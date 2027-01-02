# python3 einbau.py SATZ...: setzt die fertigen Saetze (out/SATZ/w.json) in den Atlas des Spiels ein und packt ihn neu.
# Alte Bilder, die ein Satz ersetzt (RAUS), fallen weg. Dazu kommen die Masse in game/pixel/werk.json und die Symbole im Baumenue.
import json,os,re,subprocess,sys
import numpy as np
from PIL import Image
import klein,zeig as z
G=z.G;HIER=z.HIER
RAUS={'mine':r'(mine|rad|halde|trichter|brocken)_','kraftwerk':r'kraftwerk_','band':r'(band|bandbruecke|splitter)\d?_','kabel':r'(kabel|anschluss)\d?_','kran':r'kran_',
'verarbeitung':r'(kohlemuehle|schmelzofen|elektroofen)_','fabriken':r'(generatorwerk|rotorwerk|montagehalle)_','oel':r'tiefpumpe_','labor':r'labor(_|$)','wasser':r'(grundwasserpumpe|uferpumpe|druckstation|wasseranschluss|wasserrohr)_|(rohr_glas_\d+|tank_glas)_wasser_','aufbereitung':r'(wasseraufbereitung|reinwasseranschluss|reinrohr)_|rohr_glas_\d+_reinwasser_|rohr_bruecke_[gwr]{2}$','bahnhof':r'(gueterbahnhof|gueterzug)_','kraft2':r'kraftwerk2_','kraft3':r'kraftwerk3_','wahrzeichen':r'rechenturm_',
'wind':r'(windrad2?(_rotor_.*|_schatten)?|batterie(_stand_\d|_schatten)?|strommast(_schatten)?|fernmast_.*)$'} # windrad_anschluss_* und batterie_anschluss_* bleiben, die Isolatoren stehen an derselben Stelle
saetze=sys.argv[1:];K=json.load(open(G+'atlas.json'));neu={}
for s in saetze:
    z.J.clear();z.lade(s)
    for n in list(K):
        if re.match(RAUS[s],n):del K[n]
    for n,b in z.J.items():K.pop(n,None);neu[n]=b
def fuellen(b):# Farbe unter die durchsichtigen Pixel am Rand ziehen, damit weiches Filtern keine dunklen Raender macht
    g=Image.new('RGBA',(b.width+2,b.height+2));g.paste(b,(1,1));a=np.array(g);src=a.copy();hole=a[...,3]==0
    for dy,dx in((0,1),(0,-1),(1,0),(-1,0),(1,1),(1,-1),(-1,1),(-1,-1)):
        s=np.roll(src,(dy,dx),(0,1));m=hole&(s[...,3]>0)&(a[...,:3].sum(2)==0);a[m,:3]=s[m,:3]
    return Image.fromarray(a)
alle={n:(z.A.crop((v[0],v[1],v[0]+v[2],v[1]+v[3])),v[4],v[5])for n,v in K.items()};alle.update(neu)
KUPFER=[(26,(72,30,20)),(45,(158,70,32)),(57,(205,92,36)),(83,(240,138,48)),(255,(243,191,85))] # alte braune Anschlussleitungen an Windrad, Batterie, Umspannwerk: Orange der neuen Kabel
def leitung(b):
    a=np.array(b);r=a[...,0].astype(int);alt=(a[...,3]>0)&(r>=a[...,2])&(r-a[...,2]<=90)&(a[...,2]<=70)
    if (a[...,0][a[...,3]>0]>150).sum()>3:return b
    o=a.copy();u=-1
    for g,f in KUPFER:o[alt&(r>u)&(r<=g),:3]=f;u=g
    return Image.fromarray(o)
if 'wind'in saetze:
    for n in alle:
        if re.search(r'(windrad2?|batterie|wechselrichter|sandspeicher|umspannwerk)_anschluss_[EWSN]_\d$',n)and n not in neu:alle[n]=(leitung(alle[n][0]),)+alle[n][1:]
BLAU=[(0,(12,20,34)),(25,(16,28,48)),(48,(26,62,106)),(76,(43,102,163)),(105,(72,142,201)),(150,(124,192,228)),(205,(202,230,238)),(255,(236,246,246))] # Helligkeit eines grauen Rohrs: Farbe des Wasserrohrs
REIN=[(0,(14,26,32)),(25,(24,46,54)),(48,(62,104,114)),(76,(104,160,167)),(105,(146,200,204)),(150,(178,217,217)),(205,(216,234,231)),(255,(238,246,244))] # dasselbe fuer aufbereitetes Wasser: helles Cyan, auch ohne Farbensehen deutlich heller als Blau und Grau
def blau(b,farben=BLAU):
    a=np.array(b);f=a[...,:3].astype(int);hell=(f*(30,59,11)).sum(2)/100;grau=(a[...,3]>0)&(f.max(2)-f.min(2)<40)
    for c in range(3):a[...,c][grau]=np.interp(hell[grau],[g for g,_ in farben],[x[c]for _,x in farben])
    return Image.fromarray(a)
def wasser(b,innen=(66,140,200),oben=(150,212,238)): # Inhalt hinter Glas: einfarbig, oben ein heller Strich
    a=np.array(b);o=a[...,3]>0;a[o,:3]=innen;z=np.argmax(o.any(1));a[z][o[z],:3]=oben;return Image.fromarray(a)
if 'wasser'in saetze:
    for n in[n for n in alle if re.match(r'rohr_(\d+b?|anschluss_S|bruecke)$',n)]:b,ox,oy=alle[n];alle['wasser'+n]=(blau(b),ox,oy)
    g,b=alle['rohr_bruecke'],alle['wasserrohr_bruecke'] # unten von Ost nach West, der Bogen darueber: jeder Strang mit seiner eigenen Farbe
    for n,u,o in(('wasserrohr_bruecke_unten',b,g),('wasserrohr_bruecke_oben',g,b)):i=u[0].copy();x=11-u[1];i.paste(o[0].crop((x,0,x+11,i.height)),(x,0));alle[n]=(i,)+u[1:]
    for n in[n for n in alle if re.match(r'(rohr_glas_\d+|tank_glas)_roh_',n)]:b,ox,oy=alle[n];alle[n.replace('_roh_','_wasser_')]=(wasser(b),ox,oy)
if 'aufbereitung'in saetze: # steht hinter 'wasser', weil die Bruecken das blaue Rohr brauchen
    for n in[n for n in alle if re.match(r'rohr_(\d+b?|anschluss_S|bruecke)$',n)]:b,ox,oy=alle[n];alle['rein'+n]=(blau(b,REIN),ox,oy)
    farbe={'g':'rohr_bruecke','w':'wasserrohr_bruecke','r':'reinrohr_bruecke'}
    for u in farbe: # rohr_bruecke_{u}{o}: u = unten von Ost nach West, o = der Bogen darueber von Nord nach Sued. g grau, w Wasser, r aufbereitet
        for o in farbe:b,ox,oy=alle[farbe[u]];i=b.copy();x=11-ox;i.paste(alle[farbe[o]][0].crop((x,0,x+11,i.height)),(x,0));alle[f'rohr_bruecke_{u}{o}']=(i,ox,oy)
    for n in[n for n in alle if re.match(r'rohr_glas_\d+_roh_',n)]:b,ox,oy=alle[n];alle[n.replace('_roh_','_reinwasser_')]=(wasser(b,(158,206,209),(214,234,232)),ox,oy)
alle.update(klein.bilder({n:(b.width,b.height,ox,oy)for n,(b,ox,oy)in alle.items()}))
W=z.A.width;x=y=row=0;orte={};schon={}
for n in sorted(alle,key=lambda n:(-alle[n][0].height,n)):
    b=alle[n][0];k=(b.size,b.tobytes())
    if k in schon:orte[n]=orte[schon[k]];continue # gleiche Bilder liegen nur einmal im Atlas
    schon[k]=n
    if x+b.width+2>W:x=0;y+=row;row=0
    orte[n]=(x,y);x+=b.width+2;row=max(row,b.height+2)
B=Image.new('RGBA',(W,y+row));J={}
for n in schon.values():B.paste(fuellen(alle[n][0]),orte[n])
for n,(x,y)in orte.items():b,ox,oy=alle[n];J[n]=[x+1,y+1,b.width,b.height,ox,oy]
B.save(G+'atlas.png',optimize=True);json.dump(dict(sorted(J.items())),open(G+'atlas.json','w'),indent=0,separators=(',',':'))
subprocess.run(['node','punkte.mjs',G+'werk.json'],cwd=HIER,check=True)
def symbol(n,*lagen,stufe=None):
    i=Image.new('RGBA',(330,300));[z.put(i,l,60,90)for l in lagen];i=i.crop(i.getbbox());f=min(1,44/max(i.size))
    if f<1:i=i.resize((round(i.width*f),round(i.height*f)),Image.BOX)
    i.save(f'{HIER}/../../../game/ui/symbol_{n}.png')
z.J.clear();z.J.update(alle)
if 'mine'in saetze:symbol('mine','mine_E_1','mine_E_licht','halde_kohle_E','rad_E_1_0')
if 'kraftwerk'in saetze:symbol('kraftwerk','kraftwerk_E_1')
if 'band'in saetze:symbol('band','band_E_0');symbol('splitter','splitter_E_7','splitter_teller_0');symbol('bandbruecke','band_S_0','bandbruecke_innen_frei','bandbruecke_E_frei_0');klein.schnell(alle['band_E_0'][0]).save(f'{HIER}/../../../game/ui/upgrade_baender.png')
def strang(n,*felder): # Symbol aus mehreren Feldern: (Feld, Lage, Lage...)
    i=Image.new('RGBA',(300,200))
    for f,*l in felder:[z.put(i,e,60+32*f,90)for e in l]
    i.crop(i.getbbox()).save(f'{HIER}/../../../game/ui/{n}.png')
if 'kabel'in saetze or 'wind'in saetze:strang('symbol_kabel',(0,'kabel_spannung_E','kabel_bock','kabel_klemme'),(1,'kabel_spannung_W','kabel_bock','kabel_klemme'));strang('upgrade_kabel',(0,'kabel3_spannung_E','kabel3_bock','kabel3_klemme'),(1,'kabel3_spannung_W','kabel3_bock','kabel3_klemme'))
def von(satz,*paare): # Symbol je Gebaeude: Name im Baumenue und die Lagen, die uebereinander liegen
    if satz in saetze:
        for n,*l in paare:symbol(n,*l)
von('verarbeitung',('kohlemuehle','kohlemuehle_E_0'),('schmelzofen','schmelzofen_E','schmelzofen_E_glut_2'),('elektroofen','elektroofen_E','elektroofen_E_glut_2'))
von('fabriken',('generatorwerk','generatorwerk_E','generatorwerk_E_lauf_0'),('rotorwerk','rotorwerk_E','rotorwerk_E_lauf_0','rotorwerk_E_glut_1'),('montagehalle','montagehalle_E','montagehalle_E_bau_4'))
von('wind',('windrad','windrad','windrad_rotor_0'),('windrad2','windrad2','windrad2_rotor_0'),('batterie','batterie','batterie_stand_6'),('mast','strommast'),('fernmast','fernmast_0'))
von('oel',('tiefpumpe','tiefpumpe_E','tiefpumpe_E_nick_0'));von('labor',('labor','labor','labor_licht'))
von('wasser',('grundwasserpumpe','grundwasserpumpe_E','grundwasserpumpe_E_lauf_0'),('uferpumpe','uferpumpe_E','uferpumpe_E_lauf_0'),('druckstation','druckstation_E','druckstation_E_lauf_0','druckstation_E_druck_3'))
von('aufbereitung',('wasseraufbereitung','wasseraufbereitung_E','wasseraufbereitung_E_lauf_0'))
von('bahnhof',('gueterbahnhof','gueterbahnhof_S','gueterbahnhof_S_licht','gueterbahnhof_S_kisten_2','gueterbahnhof_S_portal','gueterbahnhof_S_kran_0'));von('kraft2',('kraftwerk2','kraftwerk2_E_1','kraftwerk2_E_1_glut_2'));von('kraft3',('kraftwerk3','kraftwerk3_E_1','kraftwerk3_E_1_glut_2'))
print(len(neu),'neue Bilder, Atlas',B.size,len(J),'Namen,',len(schon),'verschiedene Bilder')
