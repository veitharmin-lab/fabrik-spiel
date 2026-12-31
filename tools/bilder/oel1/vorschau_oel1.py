# Vorschau Oel Teil 1 auf Wiese im echten Feldraster (32 x 25 Bildpunkte je Feld): oben Tag, unten dieselben Szenen bei Nacht. python3 vorschau_oel1.py
import json,math,random,re
from zeig import *;lade()
D='ESWN';DX=dict(E=1,S=0,W=-1,N=0);DZ=dict(E=0,S=1,W=0,N=-1);OPP=dict(E='W',W='E',S='N',N='S');BIT=dict(E=1,S=2,W=4,N=8)
NACHT=(.56,.62,.82);LEUCHTET=re.compile('_glut_') # Tagesfarbe bei Nacht aus nacht.json, nur das Feuer bleibt hell
OELBODEN=(.385,.33,.26)
p=json.load(open('out/punkte.json'));halb=lambda q:(round(q[0]/2),round(q[1]/2))
def mal(i,f):
    b=i.split();return Image.merge('RGBA',[c.point(lambda v,k=k:int(v*k)) for c,k in zip(b[:3],f)]+[b[3]])
def setz(P,i,q):
    if q[0]<P.width and q[1]<P.height and q[0]+i.width>0 and q[1]+i.height>0:P.alpha_composite(i,(max(q[0],0),max(q[1],0)),(max(-q[0],0),max(-q[1],0)))
class Szene:
    def __init__(s,w,h):s.w,s.h=w,h;s.grund=[];s.feld=[];s.rohre={};s.quer={};s.glas=[];s.boden=[];s.stueck=[];s.schatten=[];s.bau=[];s.linien=[];s.rauch=[]
    # ---- Rohre: Arme sammeln. punkte = Eckpunkte, von/nach = Seite, an der es am Anfang und am Ende weitergeht (Flansch oder nichts)
    def rohr(s,punkte,von=None,nach=None):
        F=[]
        for (a,b),(c,e) in zip(punkte,punkte[1:]):
            n=max(abs(c-a),abs(e-b));F+=[(a+(c-a)*i//n,b+(e-b)*i//n) for i in range(n)]
        F.append(punkte[-1]);R={(DX[k],DZ[k]):k for k in D};neu={}
        for i,(x,y) in enumerate(F):
            arme=0
            for q,rand in ((i-1,von),(i+1,nach)):
                k=R[(F[q][0]-x,F[q][1]-y)] if 0<=q<len(F) else rand
                if k:arme|=BIT[k]
            neu[(x,y)]=arme
        for f,a in neu.items():
            if f in s.quer:continue
            s.rohre[f]=s.rohre.get(f,0)|a
    def bruecke(s,x,y):s.quer[(x,y)]=1;s.rohre.pop((x,y),None) # Feld, auf dem sich zwei Rohre kreuzen, ohne sich zu beruehren
    def band(s,x,y,d,was=None,f=0):
        s.boden.append((f'band_{d}_{f}',x,y))
        if was:s.stueck.append((was,x,y))
    def bau_(s,namen,x,y,g=1,schatten=None):
        if schatten:s.schatten.append((schatten,x,y))
        s.bau.append((y+g,x,y,namen))
    def kabel(s,punkte,von,nach,art='kabel_viel'):
        F=[]
        for (a,b),(c,e) in zip(punkte,punkte[1:]):
            n=max(abs(c-a),abs(e-b));F+=[(a+(c-a)*i//n,b+(e-b)*i//n) for i in range(n)]
        F.append(punkte[-1]);R={(DX[k],DZ[k]):k for k in D}
        for i,(x,y) in enumerate(F):
            a=von if i==0 else R[(F[i-1][0]-x,F[i-1][1]-y)];b=nach if i==len(F)-1 else R[(F[i+1][0]-x,F[i+1][1]-y)]
            s.boden+=[('kabel_bock',x,y),(f'{art}_{a}_rein_0',x,y),(f'{art}_{b}_raus_0',x,y)]
    # ---- Gebaeude mit dem Feld, an dem ihr Rohr beginnt
    def anschluss(s,x,y,g):s.bau.append((y+g+.01,x,y,['rohr_anschluss_S'])) # x,y = Randfeld des Gebaeudes, ueber dem Blindflansch
    def pumpe(s,x,y,d,nick,rohr=True):
        s.bau_([f'tiefpumpe_{d}',f'tiefpumpe_{d}_nick_{nick}'],x,y,2,f'tiefpumpe_{d}_schatten')
        q={'E':(x+2,y+1),'S':(x,y+2),'W':(x-1,y),'N':(x+1,y-1)}[d]
        if d=='S' and rohr:s.bau.append((y+2.01,x,y+1,['rohr_anschluss_S']))
        return q
    def tank(s,x,y,stoff,stand,sued=()):
        s.bau_(['tank',f'tank_dach_{stand}']+([f'tank_glas_{stoff}_{stand}'] if stand else []),x,y,2,'tank_schatten')
        for i in sued:s.bau.append((y+2.01,x+i,y+1,['rohr_anschluss_S']))
    def werk(s,x,y,d,glut,stand,rauch=True,rohr=True,kabel=True):
        n=f'oelkraftwerk_{d}';s.bau_([n]+([f'{n}_glut_{glut}'] if glut else [])+([f'{n}_stand_{stand}'] if stand else []),x,y,3,n+'_schatten')
        q=halb(p['oelkraftwerk'][d]['rauch'])
        if rauch and glut:s.rauch.append((x*32+q[0],y*25+q[1],y+3))
        if d=='N' and rohr:s.bau.append((y+3.01,x+1,y+2,['rohr_anschluss_S']))
        e={'E':(x+2,y+1),'S':(x+1,y+2),'W':(x,y+1),'N':(x+1,y)}[d]
        if kabel:s.bau.append((y+3.02,*e,['anschluss_'+d]))
        return {'E':(x-1,y+1),'S':(x+1,y-1),'W':(x+3,y+1),'N':(x+1,y+3)}[d],(e[0]+DX[d],e[1]+DZ[d])
    def mast(s,x,y,ziele):
        s.bau_(['strommast'],x,y,1,'strommast_schatten')
        for i,(d,bx,by) in enumerate(ziele):
            q=halb(p['tiefpumpe'][d]['dachisolator']);s.bau.append((by+2.02,bx,by,[('dachisolator',*q)]))
            t=[(-15,-39),(14,-39),(0,-43)][i%3];i_,a,b=spr('strommast');s.linien.append(((round(x*32)+16+t[0],round(y*25)+12+t[1]+8),(bx*32+q[0],by*25+q[1]-6)))
    def runter(s,n): # alles um n Felder nach unten, damit oben Platz fuer Schornstein und Rauch ist
        s.h+=n;s.feld=[(x,y+n) for x,y in s.feld];s.rohre={(x,y+n):a for (x,y),a in s.rohre.items()};s.quer={(x,y+n):1 for x,y in s.quer};s.glas=[(x,y+n,w,j) for x,y,w,j in s.glas]
        s.grund=[((x,y+n,b,h),c) for (x,y,b,h),c in s.grund];s.bau=[(k+n,x,y+n,q) for k,x,y,q in s.bau];s.rauch=[(x,y+25*n,k) for x,y,k in s.rauch];s.linien=[tuple((x,y+25*n) for x,y in l) for l in s.linien]
        for L in(s.boden,s.stueck,s.schatten):L[:]=[(e[0],e[1],e[2]+n) for e in L]
        return s
    def bild(s,z,seed=3,farbe=None):
        P=Image.new('RGBA',(s.w*32,s.h*25),(102,115,92,255));L=[]
        for (x,y,w,h),c in s.grund:P.paste(tuple(int(v*255) for v in c)+(255,),(x*32,y*25,(x+w)*32,(y+h)*25))
        if s.feld: # Oelboden mit weichem, ausgefranstem Rand, so wie ihn der Boden-Shader zeichnet
            F=set(s.feld);r=random.Random(5);G={}
            for y in range(s.h*25):
                for x in range(s.w*32):
                    u,v=x/32-.5,y/25-.5;a,b=math.floor(u),math.floor(v);m,n=u-a,v-b;w=sum(((1-m) if i==0 else m)*((1-n) if j==0 else n)*((a+i,b+j) in F) for i in(0,1) for j in(0,1))
                    if w>0:
                        g=(x//5,y//4);G.setdefault(g,r.random());w+=(G[g]-.5)*.22+(r.random()-.5)*.16
                        if w>.5:k=.97+.06*(r.random()<.5);P.putpixel((x,y),tuple(int(c*255*k) for c in OELBODEN)+(255,))
        belegt={(int(x),int(y)) for _,x,y in s.boden}|set(s.rohre)|set(s.quer)|set(s.feld)|{(int(x)+i,int(y)+j) for _,x,y,n in s.bau for i in range(3) for j in range(3)};random.seed(seed)
        for _ in range(s.w*s.h//8):
            g=(f'gras_{random.randrange(6)}',random.randrange(s.w),random.randrange(s.h))
            if g[1:] not in belegt and not any(a<=g[1]<a+b and c<=g[2]<c+e for (a,c,b,e),_ in s.grund):L.append(g)
        for x,y in s.feld:q=(x*73856093^y*19349663)//7%8;L+=[(f'oelfeld_{q}_schatten',x,y),(f'oelfeld_{q}',x,y)]
        namen=[]
        for (x,y),a in sorted(s.rohre.items(),key=lambda e:(e[0][1],e[0][0])):
            n=f'rohr_{a}'+('b' if a in(5,10) and (x+y)%4==1 and not any(g[0]==x and g[1]==y for g in s.glas) else '');namen.append((n,x,y))
        namen+=[('rohr_bruecke',x,y) for x,y in s.quer];L+=[(n+'_schatten',x,y) for n,x,y in namen]+namen
        for x,y,stoff,st in s.glas:n=f'rohr_glas_{s.rohre[(x,y)]}';L+=[(n,x,y),(f'{n}_{stoff}_{st}',x,y)]
        L+=s.boden
        for w,x,y in s.stueck:L+=[(w+'_schatten',x,y,0,-4),(w,x,y,0,-4)]
        L+=s.schatten
        for _,x,y,ns in sorted(s.bau,key=lambda b:(b[0],b[1])):L+=[(n,x,y) for n in ns]
        if farbe:P=mal(P,farbe)
        for e in L:
            n,x,y=e[:3];ax,ay=(e[3:5] if len(e)>4 else (0,0))
            if isinstance(n,tuple):n,ax,ay=n
            i,a,b=spr(n)
            if farbe and not LEUCHTET.search(n):i=mal(i,farbe)
            q=(int(x*32)+a+ax,int(y*25)+b+ay)
            setz(P,i,q)
        for x,y,_ in s.rauch: # wie DrawSmoke im Spiel
            for j in range(6):
                t=(j+.4)/6;i,a,b=spr(f'rauch_{int(t*6)}');i=i.copy();i.putalpha(i.getchannel('A').point(lambda v:int(v*min(1,(1-t)*2.5))));i=mal(i,farbe) if farbe else i
                q=(int(x+t*30)+a,int(y-2-t*(37+20*t))+b);setz(P,i,q)
        for (x0,y0),(x1,y1) in s.linien: # duenne Leitung mit leichtem Durchhang
            n=max(abs(x1-x0),abs(y1-y0));c=tuple(int(v*k) for v,k in zip((46,40,40),farbe or(1,1,1)))+(255,)
            for k in range(n+1):t=k/n;P.putpixel((round(x0+(x1-x0)*t),round(y0+(y1-y0)*t+4*4*t*(1-t))),c)
        return P.resize((P.width*z,P.height*z),0)
def anlage():
    # Oelquelle mit drei Pumpen -> Sammelrohr -> Tank -> zwei Oelkraftwerke
    S=Szene(44,19)
    S.feld=[(x,y) for x in range(1,14) for y in range(2,13) if ((x-6.6)/6.4)**2+((y-6.9)/5.2)**2+.28*math.sin(x*1.7+y)+.2*math.sin(y*2.1-x*.6)<.95]
    a=S.pumpe(3,3,'E',5);b=S.pumpe(3,8,'E',1);c=S.pumpe(9,4,'S',3)
    S.rohr([a,(7,4),(7,9)],'W');S.rohr([b,(16,9)],'W','E');S.rohr([c,(9,9)],'N');S.mast(1.4,6.4,[('E',3,3),('E',3,8),('S',9,4)])
    S.tank(17,8,'roh',4)
    for y in range(4,16):S.band(12,y,'S','kohle_%d'%(y%4) if y%2 else None)
    S.bruecke(21,11)
    f,k=S.werk(26,2,'E',2,3);S.rohr([(19,8),(21,8),(21,3),f],'W','E');S.kabel([k,(35,3),(35,18)],'W','S')
    f2,k2=S.werk(26,13,'E',3,4);S.rohr([(19,9),(21,9),(21,14),f2],'W','E');S.kabel([k2,(35,14)],'W','S')
    # Zweite Leitung mit Diesel, das Rohoel steigt bei Feld 21 darueber
    S.tank(37,10,'diesel',3);S.rohr([(16,11),(36,11)],None,'E')
    S.glas=[(10,9,'roh',2),(23,3,'roh',2),(23,14,'roh',3),(28,11,'diesel',2)]
    S.schatten.append(('figur_geht_leer_E_schatten',14.7,12.2));S.bau.append((12.4,14.7,12.2,['figur_geht_leer_E_2']))
    return S.runter(2)
def richtungen():
    # Alle Gebaeude in allen Richtungen, jedes mit Rohr, dazu Tanks in allen Fuellstaenden
    S=Szene(44,30)
    for i,d in enumerate(D):
        x=4+11*i;S.pumpe(x,3,d,(5,3,1,6)[i]);q={'E':[(x+2,4),(x+4,4),(x+4,6)],'S':[(x,5),(x,6),(x+3,6)],'W':[(x-1,3),(x-3,3),(x-3,5)],'N':[(x+1,2),(x+1,1),(x+4,1)]}[d];S.rohr(q,OPP[d])
        y=10 if d!='S' else 11;f,k=S.werk(x,y,d,(1,2,3,2)[i],(1,2,3,4)[i])
        e={'E':[f,(x-3,y+1),(x-3,y+3)],'S':[f,(x+1,y-2),(x-2,y-2)],'W':[f,(x+5,y+1),(x+5,y+3)],'N':[f,(x+1,y+4),(x+4,y+4)]}[d];S.rohr(e,d)
        S.kabel([k,(k[0]+3*DX[d],k[1]+2*DZ[d])],OPP[d],d)
    # Tanks: 0 bis 5, alle acht Flansche angeschlossen, durch Rohre verbunden
    st=['roh','roh','schwer','diesel','gas','roh']
    for i in range(6):
        x=2+7*i;y=20;S.tank(x,y,st[i],i,(0,1))
        if i<5:S.rohr([(x+2,y),(x+6,y)],'W','E');S.rohr([(x+2,y+1),(x+6,y+1)],'W','E')
        S.rohr([(x,y-1),(x,y-2),(x+1,y-2),(x+1,y-1)],'S','S');S.rohr([(x,y+2),(x,y+3)],'N');S.rohr([(x+1,y+2),(x+1,y+3),(x+3,y+3)],'N')
        if i<5:S.glas.append((x+4,y,st[i+1],min(3,(i+3)//2)))
    # Netz mit allen sechzehn Formen
    N=[(2,26,5,29),(5,26,8,29)]
    S.rohr([(1,26),(7,26),(7,28),(1,28),(1,26)]);S.rohr([(4,26),(4,28)]);S.rohr([(1,27),(7,27)]);S.rohr([(9,28)]);S.rohr([(9,26),(10,26)]);S.rohr([(12,26),(12,28)])
    S.rohre[(1,26)]=3
    # Schauglas: vier Stoffe, drei Fuellstaende, waagerecht und senkrecht
    for i,w in enumerate(('roh','schwer','diesel','gas')):
        for j in (1,2,3):S.rohre[(14+4*i+j-1,26)]=5;S.glas.append((14+4*i+j-1,26,w,j));S.rohre[(14+4*i+j-1,28)]=10;S.glas.append((14+4*i+j-1,28,w,j))
    # Boden: Oel neben Kohle und Quarz
    S.feld=[(x,y) for x in range(31,35) for y in range(26,29)];S.grund+=[((36,26,3,3),(.27,.275,.285)),((40,26,3,3),(.61,.585,.52))]
    for x0,n in ((36,'kohlefeld'),(40,'quarzfeld')):
        for x in range(3):
            for y in range(3):q=(x*3+y*5)%8;S.boden+=[(f'{n}_{q}_schatten',x0+x,26+y),(f'{n}_{q}',x0+x,26+y)]
    return S
def stuecke():
    # Getragene Bauteile und Symbole, Symbole auf dem dunklen Grund der Oberflaeche
    P=Image.new('RGBA',(44*32,60),(102,115,92,255));P.paste((60,66,72,255),(230,0,P.width,60));x=16
    for n in('rohr','tiefpumpe','tank','oelkraftwerk'):put(P,'last_'+n,(x,18));x+=48
    x=260
    for n in('rohr','tiefpumpe','tank','oelkraftwerk',None,'rohoel','schweroel','diesel','gas'):
        if not n:x+=40;continue
        s=spr('symbol_'+n)[0];P.alpha_composite(s,(x,30-s.height//2));x+=s.width+22
    x+=60
    for n in('rohoel','schweroel','diesel','gas'): # dieselben auf 24 Bildpunkte Hoehe gebracht
        s=spr('symbol_'+n)[0];P.alpha_composite(s,(x,30-s.height//2));x+=s.width+6
    return P.resize((P.width*3,P.height*3),0)
if __name__=='__main__':
    T=[anlage().bild(3),richtungen().bild(3),stuecke(),anlage().bild(3,farbe=NACHT),richtungen().bild(3,farbe=NACHT)]
    G=Image.new('RGB',(T[0].width,sum(t.height for t in T)));y=0
    for t in T:G.paste(t.convert('RGB'),(0,y));y+=t.height
    G=G.quantize(255,method=Image.Quantize.MEDIANCUT,dither=Image.Dither.NONE) if False else G
    G.save('out/vorschau_oel1.png',optimize=True);print('out/vorschau_oel1.png',G.size)
