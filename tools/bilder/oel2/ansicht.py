# Ansichten zum Probieren: python3 ansicht.py ART
import sys
from zeig import *;lade()
W=(102,115,92,255);D=(150,133,99,255)
def flaeche(P,ox,oy,karte,russ=None,glanz=None,wr=None):
    # karte: Zeilen aus M (Modul), W (Wechselrichter), . (leer)
    H=len(karte);B=len(karte[0]);g=lambda x,y:karte[y][x] if 0<=x<B and 0<=y<H else '.'
    o=lambda x,y:(ox+96*x,oy+75*y);DD=dict(E=(1,0),S=(0,1),W=(-1,0),N=(0,-1))
    for y in range(H):
        for x in range(B):
            if g(x,y)=='M':P=put(P,'modul_schatten',o(x,y))
    for y in range(H):
        for x in range(B):
            if g(x,y)=='M':
                P=put(P,f'modul_{(x*7+y*5+x*y)%3}',o(x,y))
                for d,(a,b) in DD.items():P=put(P,f'modul_{"rand" if g(x+a,y+b)==".." [0] else "schiene"}_{d}',o(x,y))
                if russ and russ(x,y):P=put(P,'modul_russ',o(x,y))
                if glanz is not None:P=put(P,f'modul_glanz_{glanz}',o(x,y))
    for y in range(H):
        for x in range(B):
            if g(x,y)=='W':
                P=put(P,'wechselrichter_schatten',o(x,y));P=put(P,'wechselrichter',o(x,y))
                if wr:P=put(P,f'wechselrichter_last_{wr}',o(x,y))
                for d,(a,b) in DD.items():
                    if g(x+a,y+b)!='.':P=put(P,f'wechselrichter_schiene_{d}',o(x,y))
    return P
if sys.argv[1]=='modul':
    for nm,bg in(('w',W),('d',D)):
        P=Image.new('RGBA',(96*4+40,75*3+40),bg);P=flaeche(P,20,20,['MMM.','MMMM','.MMM'],lambda x,y:x==3,3)
        P=put(P,'figur_geht_leer_S_schatten',(150,130));P=put(P,'figur_geht_leer_S_0',(150,130))
        P.resize((P.width*4,P.height*4),0).save(f'out/a_modul_{nm}.png')
if sys.argv[1]=='quarz':
    P=Image.new('RGBA',(32*12,25*8),W);
    for i,c in enumerate(((.61,.585,.52),(.46,.455,.44))):
        P.paste(tuple(int(v*255) for v in c)+(255,),(16+i*180,10,16+i*180+160,85))
        for x in range(5):
            for y in range(3):
                n=('quarzfeld','lithiumfeld')[i];q=(x*3+y*5)%8;o=(16+i*180+x*32,10+y*25);P=put(P,f'{n}_{q}_schatten',o);P=put(P,f'{n}_{q}',o)
    for i,n in enumerate(['quarz_0','quarz_1','quarz_2','quarz_3','glas_0','glas_1','lithium_3','stahl_1']):
        o=(16+i*32,100);P=put(P,'band_E_0',o);P=put(P,n+'_schatten',(o[0],o[1]-4));P=put(P,n,(o[0],o[1]-4))
    for i,d in enumerate('ESWN'):
        o=(16+i*80,142);P=put(P,f'mine_{d}_schatten',o);P=put(P,f'mine_quarz_{d}_0',o)
    P.resize((P.width*4,P.height*4),0).save('out/a_quarz.png')

if sys.argv[1]=='wr':
    P=Image.new('RGBA',(96*3+60,75*3+20),W)
    for x,y,n in((0,0,0),(1,0,2),(2,0,4)):
        o=(10+x*114,20+y*100);P=put(P,'wechselrichter_schatten',o);P=put(P,'wechselrichter',o)
        if n:P=put(P,f'wechselrichter_last_{n}',o)
        if n==2:
            for d in 'ESWN':P=put(P,f'wechselrichter_schiene_{d}',o)
        if n==4:
            for d in 'ESWN':
                for f in range(3):P=put(P,f'wechselrichter_anschluss_{d}_{f}',o)
    P=flaeche(P,20,110,['MWM','MM.'],None,None,3)
    P.resize((P.width*4,P.height*4),0).save('out/a_wr.png')
if sys.argv[1]=='sp':
    P=Image.new('RGBA',(108*4+10,120*2),W)
    for i in range(8):
        o=(8+(i%4)*108,40+(i//4)*118);P=put(P,'sandspeicher_schatten',o);P=put(P,'sandspeicher',o)
        P=put(P,f'sandspeicher_dampf_{i%4}',o)
        if 0<i<7:P=put(P,f'sandspeicher_stand_{i}',o)
        if i==7:
            for d in 'ESWN':
                for f in range(3):
                    if f'sandspeicher_anschluss_{d}_{f}' in N:P=put(P,f'sandspeicher_anschluss_{d}_{f}',o)
    P.resize((P.width*4,P.height*4),0).save('out/a_sp.png')

if sys.argv[1]=='go':
    P=Image.new('RGBA',(130*4,125*2+10),W)
    for i,d in enumerate('ESWN'):
        for j in range(2):
            o=(18+i*130,38+j*125);P=put(P,f'glasofen_{d}_schatten',o)
            fx,fy={'E':(96,50),'W':(-32,50),'S':(0,75),'N':(0,-25)}[d];P=put(P,f'band_{d}_0',(o[0]+fx,o[1]+fy));P=put(P,f'glasofen_{d}',o)
            if j==0:P=put(put(P,f'glasofen_{d}_vorrat_2',o),f'glasofen_{d}_glut_{i%3+1}',o)
            elif i%2:P=put(P,f'glasofen_{d}_vorrat_1',o)
            if j==0:P=put(P,'glas_0',(o[0]+fx,o[1]+fy-4))
    P.resize((P.width*4,P.height*4),0).save('out/a_go.png')

if sys.argv[1]=='mw':
    P=Image.new('RGBA',(150*4,135*2+10),W)
    for i,d in enumerate('ESWN'):
        for j in range(2):
            o=(14+i*150,20+j*135);P=put(P,f'modulwerk_{d}_schatten',o);P=put(P,f'modulwerk_{d}',o)
            b=(i+j*3)%5;h=(3,2,1,3,1,3,2,0)[i+4*j]
            l=[f'bau_{b}',f'arm_{i}']+([f'hof_{h}'] if h else [])
            if d=='N':l.sort(reverse=True)
            for q in (l if d!='N' else [x for x in l if 'hof' in x]+[f'bau_{b}',f'arm_{i}']):P=put(P,f'modulwerk_{d}_{q}',o)
    P.resize((P.width*4,P.height*4),0).save('out/a_mw.png')

if sys.argv[1]=='sy':
    P=Image.new('RGBA',(60*7,130),W)
    for i,n in enumerate(['glasofen','modulwerk','modul','wechselrichter','sandspeicher','quarz','glas']):
        P=put(P,f'symbol_{n}',(10+i*58,30));
        if n not in('quarz','glas'):P=put(P,f'last_{n}',(10+i*40,85))
    for i,n in enumerate(['last_batterie','last_zellenwerk','last_batteriewerk','last_windrad2']):P=put(P,n,(220+i*40,85))
    for i,n in enumerate(['symbol_batterie','symbol_zellenwerk','symbol_lithium']):
        if n in N:P=put(P,n,(10+i*58,150))
    P.resize((P.width*4,P.height*4),0).save('out/a_sy.png')
if sys.argv[1]=='dach':
    L=json.load(open('out/leitungen_solar1.json'))['dach'];P=Image.new('RGBA',(150*4,250),W)
    for j,n in enumerate(('glasofen','modulwerk')):
        for i,d in enumerate('ESWN'):
            o=(14+i*150,30+j*110);P=put(P,f'{n}_{d}',o);a=L[f'{n}_{d}'];P=put(P,'dachisolator',(o[0]+a[0],o[1]+a[1]))
    P.resize((P.width*3,P.height*3),0).save('out/a_dach.png')
if sys.argv[1]=='wr2':
    P=Image.new('RGBA',(106*4,85*2+10),W)
    for i in range(5):
        o=(6+(i%4)*106,10+(i//4)*85);P=put(P,'wechselrichter_schatten',o);P=put(P,'wechselrichter',o)
        if i:P=put(P,f'wechselrichter_last_{i}',o)
    for i in range(3):
        o=(112+i*106,95);P=put(P,'modul_schatten',o);P=put(P,'modul_0',o)
        if i==1:P=put(P,'modul_russ',o)
        if i!=1:P=put(P,f'modul_glanz_{i*3+1}',o)
        for d in 'ESWN':P=put(P,f'modul_{"rand" if i==0 else "schiene"}_{d}',o)
    P.resize((P.width*4,P.height*4),0).save('out/a_wr2.png')
