# Vorschau Solar Stufe 2 und 3 auf Wiese im echten Feldraster: oben Mittag, unten rechts Nacht. python3 vorschau_solar2.py
# Bilder aus Stufe 1 (Sandspeicher, Modul, Quarz, Glas) kommen aus out/s1.json, falls vorhanden. Fehlen sie, bleiben ihre Plaetze leer
import json,math,os,re
from vorschau import *
from vorschau import Szene as Basis
if os.path.exists('out/s1.json'):
    eigene=dict(N);lade('out/s1.json');N.update(eigene)
def da(n):return n in N or n in J
LEUCHTET=re.compile(r'_glut_|_kopf_[1-5]|_sand_|_rutsche_|_stand_|_stab_')
class Szene(Basis):
    def bild(s,z,out=None,seed=3,farbe=None):
        P=Image.new('RGBA',(s.w*32,s.h*25),(102,115,92,255));L=[]
        random.seed(seed)
        for _ in range(s.w*s.h//9):L.append((f'gras_{random.randrange(6)}',random.randrange(s.w),random.randrange(s.h)))
        L+=s.boden
        for w,x,y in s.stueck:L+=[(w+'_schatten',x,y,0,-4),(w,x,y,0,-4)]
        L+=s.schatten
        for _,x,y,ns in sorted(s.bau,key=lambda b:(b[0],b[1])):L+=[(n,x,y) for n in ns]
        L+=s.oben
        linien=getattr(s,'linien',[])
        if farbe:P=self_mal(P,farbe)
        for e in L:
            n,x,y=e[:3];ax,ay=(e[3:5] if len(e)>4 else (0,0))
            if isinstance(n,tuple):n,ax,ay=n
            if not da(n):continue
            i,a,b=spr(n)
            if farbe and not LEUCHTET.search(n):i=self_mal(i,farbe)
            q=(int(x*32)+a+ax,int(y*25)+b+ay);P.alpha_composite(i,(max(q[0],0),max(q[1],0)),(max(-q[0],0),max(-q[1],0)))
        for (x0,y0),(x1,y1) in linien: # duenne Leitung mit leichtem Durchhang
            n=max(abs(x1-x0),abs(y1-y0));c=tuple(int(v*k) for v,k in zip((46,40,40),farbe or(1,1,1)))+(255,)
            for k in range(n+1):t=k/n;P.putpixel((round(x0+(x1-x0)*t),round(y0+(y1-y0)*t+5*4*t*(1-t))),c)
        return P if z==1 else P.resize((P.width*z,P.height*z),0)
def self_mal(i,f):
    b=i.split();return Image.merge('RGBA',[c.point(lambda v,k=k:int(v*k)) for c,k in zip(b[:3],f)]+[b[3]])
# ---- Stellung eines Spiegels, gleiche Rechnung steht in anleitung_solar2.md
def norm(v):l=math.sqrt(sum(x*x for x in v));return[x/l for x in v]
def sonne(t):  # t = Anteil des hellen Tages: 0 Osten, 0,5 Sueden, 1 Westen
    a=math.pi*t;h=math.radians(55)*math.sin(a);return[math.cos(a)*math.cos(h),math.sin(h),math.sin(a)*math.cos(h)]
def stellung(mx,my,tx,ty,t):
    z=norm([tx-mx,4.8,ty-my]);s=sonne(t);n=norm([z[i]+s[i] for i in range(3)])
    return round(math.atan2(n[2],n[0])/(math.pi/8))%16,0 if n[1]<.636 else 1
def plaetze(tx,ty,n,von=197,bis=343):
    L=[];belegt=set();r=7
    while len(L)<n:
        a=von+(0 if int(r/3)%2 else 112/r)
        while a<=bis and len(L)<n:
            x=round(tx+math.cos(math.radians(a))*r-1);y=round(ty+math.sin(math.radians(a))*r-1);c={(x+i,y+j) for i in(0,1) for j in(0,1)}
            if not c&belegt:L.append((x,y));belegt|=c
            a+=math.degrees(2.55/r)
        r+=2.9
    return L
def turm(S,x,y,t,n,kopf=5,stand=(4,2),speicher=('E','S')):
    for mx,my in plaetze(x+2,y+2,n):
        q='spiegel_nacht' if t is None else 'spiegel_%d_%d'%stellung(mx+1,my+1,x+2,y+2,t);S.bau_([q],mx,my,2,q+'_schatten')
    ns=['sonnenturm','sonnenturm_kopf_%d'%(0 if t is None else kopf)]+([] if t is None else ['sonnenturm_sand_1','sonnenturm_lauf_1'])
    P_={'E':(x+4,y+1),'W':(x-3,y+1),'S':(x,y+4),'N':(x,y-3)}
    for D_,st in zip(speicher,stand):
        a,b=P_[D_];S.bau_(['sandspeicher',f'sandspeicher_stand_{st}','sandspeicher_dampf_0'],a,b,3,'sandspeicher_schatten')
        if t is not None:
            if D_ in'EW':S.bau.append((y+4.05,x,y,[f'sonnenturm_rutsche_{D_}']))
            else:ns.append(f'sonnenturm_rutsche_{D_}')
    S.bau_(ns,x,y,4,'sonnenturm_schatten')
p=json.load(open('out/punkte.json'))
def mast(S,x,y,ziel,z_xy):
    # Strommast mit duenner Leitung zum Dachisolator, wie im Spiel
    S.bau_(['strommast'],x,y,1,'strommast_schatten');q=ziel;g=(round(q[0]/2),round(q[1]/2));S.bau.append((99,z_xy[0],z_xy[1],[('dachisolator',*g)]))
    if not hasattr(S,'linien'):S.linien=[]
    i,a,b=spr('strommast');S.linien.append(((round(x*32)+a+2,round(y*25)+b+7),(z_xy[0]*32+g[0],z_xy[1]*25+g[1]-6)))
def alles():
    A={n:{d:(p[n][d]['rutsche_anfang'],p[n][d]['rutsche_ende']) for d in D} for n in('siliziumofen','kristallzieher')}
    S=Szene(44,64)
    turm(S,20,20,.46,60);mast(S,25.5,19,p['sonnenturm']['dachisolator'],(20,20))
    # Kabel am Speicher
    if da('sandspeicher'):
        S.bau_(['sandspeicher_anschluss_E_1'],24,21,3.1);S.bau_(['sandspeicher_anschluss_S_1'],20,24,3.1)
        S.boden+=[(f'kabel_viel_{d}_raus_0',27+k,22) for d in 'EW' for k in range(4)]+[(f'kabel_viel_{d}_raus_0',21,27+k) for d in 'NS' for k in range(2)]
    Y=32
    for r,(n,ein,raus,lagen) in enumerate((('spiegelwerk',['glas_0','glas_1','kupfererz_3'],None,[['lauf_0','hof_3'],['lauf_1','hof_4'],['lauf_2','hof_1'],['lauf_3','hof_2']]),
          ('siliziumofen',['quarz_3','quarz_1','kohle_3'],'silizium_0',[['quarz_2','kohle_2','glut_1'],['quarz_2','kohle_1','glut_2'],['quarz_1','kohle_2','glut_3'],['quarz_2','kohle_2']]),
          ('kristallzieher',['silizium_1',None,'silizium_3'],'kristall_0',[['stab_2','lauf_1'],['stab_5','lauf_2'],['stab_0','lauf_3'],['stab_ab']]))):
        for i,d in enumerate(D):
            x=4+11*i;w=[(k if da(k) else 'lithium_1') if k else None for k in ein]
            werk(S,n,x,Y+r*8+(1 if r==2 else 0),3,d,lagen[i],w,raus,raus and raus.replace('0',str(i%(2 if r==2 else 4))),A[n][d] if raus and i%2 else None)
    # Kristallmodule neben alten Modulen, Schiene laeuft durch
    Y=57
    for i in range(5):
        for j in range(2):
            alt=i>2;m='modul' if alt else 'kristallmodul';x,y=1+3*i,Y+3*j-1;L=[f'{m}_{(i*2+j)%3}']
            if i==0:L.append(f'{m}_rand_W')
            if i==4:L.append(f'{m}_rand_E')
            L.append(f'{m}_rand_N' if j==0 else f'{m}_rand_S')
            if i>0:L.append(f'{m}_schiene_W')
            if i<4:L.append(f'{m}_schiene_E')
            if i==1:L.append(f'{m}_schiene_S' if j==0 else f'{m}_schiene_N')
            if i in(1,2) and j==0:L.append(f'{m}_glanz_3')
            for n in L:S.boden.append((n,x,y))
    # Stuecke, getragene Bauteile, Symbole
    for i,n in enumerate(['silizium_0','silizium_1','silizium_2','silizium_3','kristall_0','kristall_1']):S.band(18+i,Y-1,'E',n)
    for i,n in enumerate(('spiegelwerk','spiegel','sonnenturm','siliziumofen','kristallzieher','kristallmodul')):S.bau_(['last_'+n],18+1.1*i,Y+1.6)
    x=18
    for i,n in enumerate(('spiegelwerk','spiegel','sonnenturm','siliziumofen')):S.oben.append((('symbol_'+n,0,0),18+1.6*i,Y+3.4))
    P=S.bild(3).convert('RGB')
    # Nacht, kleiner: Spiegel nach unten geklappt, Kopf aus, nur die Speicher gluehen
    M=Szene(66,27);turm(M,31,19,None,60,stand=(5,3));mast(M,36.5,18,p['sonnenturm']['dachisolator'],(31,19))
    if da('sandspeicher'):
        M.bau_(['sandspeicher_anschluss_E_1'],35,20,3.1);M.boden+=[(f'kabel_viel_{d}_raus_0',38+k,21) for d in 'EW' for k in range(28)]
    werk(M,'siliziumofen',5,9,3,'E',['quarz_2','kohle_2','glut_2'],[k if da(k) else None for k in('quarz_3','quarz_1')]+['kohle_3'],'silizium_2')
    werk(M,'spiegelwerk',6,20,3,'S',['hof_3'],[None]*3)
    werk(M,'kristallzieher',58,9,3,'S',['stab_4','lauf_1'],['silizium_1',None,'silizium_3'],'kristall_0')
    Q=M.bild(2,farbe=(.56,.62,.82)).convert('RGB');G=Image.new('RGB',(P.width,P.height+Q.height),(40,44,48));G.paste(P,(0,0));G.paste(Q,(0,P.height))
    G.save('out/vorschau_solar2.png');print('out/vorschau_solar2.png',G.size)
if __name__=='__main__':alles()
