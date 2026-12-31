# Vorschau Oel Teil 2 auf Wiese im echten Feldraster (32 x 25 Bildpunkte je Feld), unten dasselbe bei Nacht. python3 vorschau_oel2.py
# Rohre, Tank und Pumpe kommen aus Teil 1 (Ordner oel1 mit PNG und bilder.json). Fehlen sie, bleiben ihre Plaetze leer
import json,os,random,re
from zeig import *;lade()
D='ESWN';DX=dict(E=1,S=0,W=-1,N=0);DZ=dict(E=0,S=1,W=0,N=-1);BIT=dict(E=1,S=2,W=4,N=8);GEGEN=dict(E='W',W='E',S='N',N='S')
for z in(os.environ.get('OEL1',''),'../oel1','/home/user/bilder/o1/out/oel1','/mnt/project-files/ui/oel/oel1'):
    if z and os.path.exists(z+'/bilder.json'):
        for n,(b,h,ox,oy) in json.load(open(z+'/bilder.json')).items():
            if n not in N:N[n]=(z+'/'+n+'.png',ox,oy)
        break
def hol(n):
    if n in N and isinstance(N[n][0],str):N[n]=(Image.open(N[n][0]).convert('RGBA'),*N[n][1:])
    return spr(n) if n in N or n in J else None
PKT=json.load(open('out/punkte.json'))
# Flansche bei Blick nach Osten: Feld x, y und Seite. Gleiche Liste wie im Modell
FL={'kolonne':(3,{'roh':(0,1,'W'),'schwer':(2,2,'E'),'diesel':(2,0,'E'),'gas':(1,2,'S')}),'motorenhalle':(3,{'diesel':(0,1,'W')}),
    'koker':(4,{'schwer':(0,1,'W'),'diesel':(3,1,'E'),'gas':(1,3,'S')}),'einpresssonde':(2,{'gas':(0,1,'W')})}
def flansch(name,d,stoff):
    W,F=FL[name];x,y,s=F[stoff]
    for _ in range(D.index(d)):x,y,s=W-1-y,x,D[(D.index(s)+1)%4]
    return x,y,s
def faerben(i,f):
    b=i.split();return Image.merge('RGBA',[c.point(lambda v,k=k:int(v*k)) for c,k in zip(b[:3],f)]+[b[3]])
HELL=re.compile(r'_glut_|_fackel_')
class Szene:
    def __init__(s,w,h):s.w,s.h=w,h;s.rohr={};s.glas=[];s.baender=[];s.stueck=[];s.kabel=[];s.schatten=[];s.bau=[];s.oben=[];s.frei=set()
    def zug(s,p,anfang=None,ende=None):  # Rohr ueber Feldecken p, anfang/ende = Seite, an der ein Flansch liegt
        F=[p[0]]
        for (a,b),(c,e) in zip(p,p[1:]):
            while (a,b)!=(c,e):a+=(c>a)-(c<a);b+=(e>b)-(e<b);F.append((a,b))
        for i,f in enumerate(F):
            n=s.rohr.get(f,0)
            for g in(F[i-1] if i else None,F[i+1] if i+1<len(F) else None):
                if g:n|=[BIT[d] for d in D if (f[0]+DX[d],f[1]+DZ[d])==g][0]
            if i==0 and anfang:n|=BIT[anfang]
            if i==len(F)-1 and ende:n|=BIT[ende]
            s.rohr[f]=n
        for f,d in((F[0],anfang),(F[-1],ende)):
            if d=='N':s.bau.append((f[1]+.02,f[0],f[1]-1,['rohr_anschluss_S']))
        return F
    def haus(s,n,x,y,d,lagen=(),rohre=2,mit=True):
        g=FL[n][0];s.schatten.append((f'{n}_{d}_schatten',x,y));s.bau.append((y+g,x,y,[f'{n}_{d}']+[l if isinstance(l,tuple) else f'{n}_{d}_{l}' for l in lagen]))
        if mit:
            for st in FL[n][1]:
                a,b,c=flansch(n,d,st);p=(x+a+DX[c],y+b+DZ[c]);q=(p[0]+DX[c]*(rohre-1),p[1]+DZ[c]*(rohre-1));s.zug([p,q],anfang=GEGEN[c])
                if rohre>1:s.glas.append((p,st,2))
    def band(s,x,y,d,n,was=(),f=0):
        for i in range(n):
            a,b=x+DX[d]*i,y+DZ[d]*i;s.baender.append((f'band_{d}_{f}',a,b))
            if was:s.stueck.append((was[i%len(was)],a,b))
    def strom(s,x,y,d,n):  # Isolator im Feld x,y, Kabel n Felder weit nach d
        s.bau.append((y+4,x,y,[f'anschluss_{d}']))
        for i in range(1,n+1):
            for e in(d,GEGEN[d]):s.kabel.append((f'kabel_viel_{e}_{"raus" if e==d else "rein"}_0',x+DX[d]*i,y+DZ[d]*i))
    def bild(s,z,farbe=None):
        P=Image.new('RGBA',(s.w*32,s.h*25),(102,115,92,255));L=[];random.seed(4)
        belegt=set(s.rohr)|{(x,y) for _,x,y in s.baender+s.kabel}|s.frei
        for _ in range(s.w*s.h//9):
            g=(f'gras_{random.randrange(6)}',random.randrange(s.w),random.randrange(s.h))
            if g[1:] not in belegt:L.append(g)
        R=[(f'rohr_{n}'+('b' if n in(5,10) and (x*3+y)%4==0 else ''),x,y) for (x,y),n in sorted(s.rohr.items(),key=lambda e:(e[0][1],e[0][0]))]
        L+=s.kabel+[(n+'_schatten',x,y) for n,x,y in R]
        for n,x,y in R:
            L.append((n,x,y))
            for (a,b),st,f in s.glas:
                if (a,b)==(x,y) and s.rohr[(x,y)] in(5,10):k=s.rohr[(x,y)];L+=[(f'rohr_glas_{k}',x,y),(f'rohr_glas_{k}_{st}_{f}',x,y)]
        L+=s.baender
        for w,x,y in s.stueck:L+=[((w+'_schatten',0,-4),x,y),((w,0,-4),x,y)]
        L+=s.schatten
        for _,x,y,ns in sorted(s.bau,key=lambda b:(b[0],b[1])):L+=[(n,x,y) for n in ns]
        L+=s.oben
        if farbe:P=faerben(P,farbe)
        for n,x,y in L:
            ax=ay=0
            if isinstance(n,tuple):n,ax,ay=n
            e=hol(n)
            if not e:continue
            i,a,b=e
            if farbe and not HELL.search(n):i=faerben(i,farbe)
            X,Y=int(x*32)+a+ax,int(y*25)+b+ay;u,w=max(0,-X),max(0,-Y)
            if u<i.width and w<i.height and X<P.width and Y<P.height:P.alpha_composite(i,(X+u,Y+w),(u,w))
        return P.resize((P.width*z,P.height*z),0).convert('RGB')
def rauch(d,t=0):  # Abgas an den beiden Auspuffoeffnungen
    r=[]
    for k,(x,y) in enumerate(PKT['motorenhalle'][d]['auspuff']):
        for j in range(3):r.append((f'rauch_{j}',round(x/2)+j*3+k,round(y/2)-j*7-3))
    return r
def wartend(n,d,was):
    (a,b),(c,e)=PKT[n][d]['rutsche_anfang'],PKT[n][d]['rutsche_ende'];return[(was[i%len(was)],round((a+(c-a)*t)/2)-16,round((b+(e-b)*t)/2)-12) for i,t in enumerate((1,.5,0))]
KOKS=['koks_0','koks_2','koks_1','koks_3']
def werksbild(w=41,h=23,t=0):
    S=Szene(w,h)
    # Kolonne: Rohoel von links, Diesel oben rechts, Schweroel unten rechts, Gas nach vorn
    S.haus('kolonne',9,7,'E',['glut_1',f'fackel_{t}'],mit=False)
    if hol('tank'):S.schatten.append(('tank_schatten',2,7));S.bau.append((9,2,7,['tank','tank_dach_3','tank_glas_roh_3']));S.zug([(4,8),(8,8)],'W','E')
    else:S.zug([(2,8),(8,8)],None,'E')
    S.glas+=[((6,8),'roh',2)]
    S.zug([(12,7),(18,7)],'W','E');S.glas.append(((15,7),'diesel',2));S.haus('motorenhalle',19,6,'E',[f'lauf_{t}']+rauch('E'),mit=False);S.strom(21,7,'E',18)
    S.zug([(12,9),(14,9),(14,14),(18,14)],'W','E');S.glas+=[((14,11),'schwer',3),((16,14),'schwer',3)]
    S.haus('koker',19,13,'E',['koks_2','glut_2',f'bohrer_{t}']+wartend('koker','E',KOKS)[:0],mit=False);S.band(23,16,'E',9,KOKS)
    S.zug([(23,14),(29,14)],'W','E');S.glas.append(((26,14),'diesel',2));S.haus('motorenhalle',30,13,'E',[f'lauf_{(t+2)%4}']+rauch('E'),mit=False);S.strom(32,14,'E',5)
    # Gas aus Kolonne und Koker laeuft zusammen in die Einpresssonde
    S.zug([(10,10),(10,20),(20,20)],'N');S.zug([(20,17),(20,20)],'N');S.zug([(20,20),(27,20)],None,'E');S.glas+=[((10,14),'gas',2),((24,20),'gas',3)]
    S.haus('einpresssonde',28,19,'E',['lauf_2'],mit=False)
    # Zum Groessenvergleich
    S.schatten.append(('kraftwerk_E_schatten',35,2));S.bau+=[(5,35,2,['kraftwerk_E','kraftwerk_E_vorrat_3','kraftwerk_E_glut_2'])];S.band(32,2,'E',3,['kohle_3']);S.band(32,4,'E',3,['kohle_2'])
    S.schatten.append(('figur_geht_leer_E_schatten',17,11));S.bau.append((11,17,11,['figur_geht_leer_E_1']))
    return S
def alle():
    S=Szene(44,42);L={'kolonne':[['glut_1','fackel_0'],['glut_2','fackel_1'],['glut_3','fackel_2'],['fackel_3']],'motorenhalle':[['lauf_0'],['lauf_1'],['lauf_2'],['lauf_3']],
     'koker':[['koks_1','glut_1','bohrer_0'],['koks_2','glut_2','bohrer_1'],['koks_3','glut_3','bohrer_2'],['koks_2','bohrer_3']],'einpresssonde':[[f'lauf_{i}'] for i in range(4)]}
    for i,d in enumerate(D):
        S.haus('kolonne',4+11*i,6,d,L['kolonne'][i]);S.haus('motorenhalle',4+11*i,16,d,L['motorenhalle'][i]+rauch(d))
        dx={'E':(2,1),'S':(1,2),'W':(0,1),'N':(1,0)}[d];S.strom(4+11*i+dx[0],16+dx[1],d,2)
        x,y=3+11*i,26;S.haus('koker',x,y,d,L['koker'][i]+wartend('koker',d,KOKS));a,b=dict(E=(4,3),S=(0,4),W=(-1,3),N=(0,-1))[d];S.band(x+a,y+b,d,2,KOKS[i:]+KOKS[:i])
        S.haus('einpresssonde',4+11*i,34,d,L['einpresssonde'][i])
    S.band(2,39,'E',10,['koks_0','kohle_0','koks_1','kohle_1','koks_2','kohle_2','koks_3','kohle_3','silizium_0','stahl_0'])
    for i,n in enumerate(FL):S.bau.append((44,14+1.4*i,38.7,['last_'+n]))
    # Symbole mittig in gleich grossen Kaestchen, wie im Baumenue
    for i,n in enumerate((*FL,'koks')):
        if 'kasten' not in N:N['kasten']=(Image.new('RGBA',(46,46),(52,56,60,255)),0,0)
        b,ox,oy=hol('symbol_'+n);x,y=i*50,-20;S.oben+=[(('kasten',x,y),21.5,39),(('symbol_'+n,x+(46-b.width)//2-ox,y+(46-b.height)//2-oy),21.5,39)]
    S.frei={(x,y) for x in range(13,31) for y in range(37,41)}
    return S
if __name__=='__main__':
    A=werksbild();P=[A.bild(3),alle().bild(3),werksbild(t=2).bild(3,(.56,.62,.82))];B=max(p.width for p in P);G=Image.new('RGB',(B,sum(p.height for p in P)+24),(40,44,48));y=0
    for p in P:G.paste(p,((B-p.width)//2,y));y+=p.height+12
    G.save('out/vorschau_oel2.png');P[0].save('out/v1.png');P[1].save('out/v2.png');P[2].save('out/v3.png');print('out/vorschau_oel2.png',G.size)
