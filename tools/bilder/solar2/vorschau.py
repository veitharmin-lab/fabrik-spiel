# Vorschau auf Wiese im echten Feldraster (32 x 25 Bildpunkte je Feld), mit Baendern an Ein- und Ausgang. python3 vorschau.py WELLE
import sys,random
from zeig import *;lade()
D='ESWN';DX=dict(E=1,S=0,W=-1,N=0);DZ=dict(E=0,S=1,W=0,N=-1);OPP=dict(E='W',W='E',S='N',N='S')
class Szene:
    def __init__(s,w,h):s.w,s.h=w,h;s.grund=[];s.boden=[];s.stueck=[];s.schatten=[];s.bau=[];s.oben=[]
    def band(s,x,y,d,was=None,f=0):s.boden.append((f'band_{d}_{f}',x,y));was and s.stueck.append((was,x,y))
    def bau_(s,namen,x,y,g=1,schatten=None):
        if schatten:s.schatten.append((schatten,x,y))
        s.bau.append((y+g,x,y,namen))
    def bild(s,z,out,seed=3):
        P=Image.new('RGBA',(s.w*32,s.h*25),(102,115,92,255));L=[]
        for (x,y,w,h),c in s.grund:P.paste(tuple(int(v*255) for v in c)+(255,),(x*32,y*25,(x+w)*32,(y+h)*25))
        random.seed(seed);belegt={(int(x),int(y)) for _,x,y in s.boden}
        for _ in range(s.w*s.h//9):L.append((f'gras_{random.randrange(6)}',random.randrange(s.w),random.randrange(s.h)))
        L+=s.boden
        for w,x,y in s.stueck:L+=[(w+'_schatten',x,y,0,-4),(w,x,y,0,-4)]
        L+=s.schatten
        for _,x,y,ns in sorted(s.bau,key=lambda b:(b[0],b[1])):L+=[(n,x,y)+((0,0) if not isinstance(n,tuple) else ()) for n in ns]
        for e in L:
            n,x,y=e[:3];ax,ay=(e[3:5] if len(e)>4 else (0,0))
            if isinstance(n,tuple):n,ax,ay=n
            i,a,b=spr(n);t=Image.new('RGBA',P.size);t.paste(i,(int(x*32)+a+ax,int(y*25)+b+ay));P=Image.alpha_composite(P,t)
        P=P.resize((P.width*z,P.height*z),0).convert('RGB');P.save(out);print(out,P.size)
def aus(x,y,g,d):return dict(E=(x+g,y+g-1),W=(x-1,y+g-1),S=(x,y+g),N=(x,y-1))[d]
def rein(x,y,g,d):return {'E':[(x-1,y+i) for i in range(g)],'W':[(x+g,y+i) for i in range(g)],'S':[(x+i,y-1) for i in range(g)],'N':[(x+i,y+g) for i in range(g)]}[d]
def werk(S,name,x,y,g,d,lagen=(),ein=(),raus=None,wart=None,anf=None):
    for (bx,by),was in zip(rein(x,y,g,d),ein):
        if was is None:continue
        for k in range(1,-1,-1):S.band(bx-DX[d]*k,by-DZ[d]*k,d,was)
    if raus:
        ax,ay=aus(x,y,g,d)
        for k in range(2):S.band(ax+DX[d]*k,ay+DZ[d]*k,d,raus)
    ns=[f'{name}_{d}']+[f'{name}_{d}_{l}' for l in lagen]
    if name.startswith('mine') or name=='kohlemuehle':ns=[f'{name}_{d}_0']+[f'{name}_{d}_{l}' for l in lagen]
    sch={'mine_eisen':'mine','mine_kupfer':'mine','mine_lithium':'mine'}.get(name,name)
    if wart and anf:
        (a,b),(c,e)=anf
        for t in (1,.66,.33,0):ns.append((wart,round((a+(c-a)*t)/2)-16,round((b+(e-b)*t)/2)-12))
    S.bau_(ns,x,y,g,f'{sch}_{d}_schatten')
def welle1():
    p=json.load(open('out/punkte.json'));S=Szene(36,45)
    werk(S,'mine',2,2,2,'E',raus='kohle_3');werk(S,'kohlemuehle',8,2,2,'E',['vorrat_2'],['kohle_3','kohle_3'],'kohlenstaub_3')
    werk(S,'kraftwerk',14,2,3,'E',['vorrat_3','glut_2'],['kohle_3',None,'kohle_3']);S.bau_(['strommast'],19.5,3.5,1,None);S.schatten.append(('strommast_schatten',19.5,3.5))
    for i,(x,r) in enumerate(((22,0),(27,5),(32,9))):
        S.bau_(['windrad',f'windrad_rotor_{r}'],x,4,2,'windrad_schatten');S.schatten.append((f'windrad_rotor_{r}_schatten',x,4))
    S.bau_(['windrad_anschluss_W_1'],22,4,3);S.boden+=[('kabel_viel_E_raus_0',21,5),('kabel_viel_W_raus_0',21,5)]
    A={d:(p['schmelzofen'][d]['rutsche_anfang'],p['schmelzofen'][d]['rutsche_ende']) for d in D}
    for i,d in enumerate(D):
        x=3+9*i;werk(S,'schmelzofen',x,11,3,d,['erz_2','kohle_2','glut_%d'%(i%3+1)],['eisenerz_3','eisenerz_3','kohle_3'],'stahl_%d'%i)
        werk(S,'schmelzofen',x,19,3,d,['erz_1','kohle_1'],wart='stahl_3',anf=A[d])
    st=[(5,3,1),(4,1,3),(3,2,2),(5,2,4)]
    for i,d in enumerate(D):
        b,h,kr=st[i];werk(S,'montagehalle',3+9*i,28,4,d,['bau_%d'%(b-1),'hof_%d'%h,'kran_%d'%(kr-1)],['stahl_3',None,None,'kupfererz_3'])
    for i,d in enumerate(D):
        werk(S,'mine_eisen',2+4*i+(i>0),37,2,d,raus='eisenerz_3');werk(S,'mine_kupfer',20+4*i,37,2,d,raus='kupfererz_3')
    for r,c in enumerate(((.27,.275,.285),(.36,.335,.32),(.33,.345,.34))):S.grund.append(((2+r*8,42,6,2),c))
    for r,n in enumerate(('kohlefeld','eisenfeld','kupferfeld')):
        for x in range(6):
            for y in range(2):q=(x*3+y*5+r)%8;S.boden+=[(f'{n}_{q}_schatten',2+x+r*8,42+y),(f'{n}_{q}',2+x+r*8,42+y)]
    for i,n in enumerate(('last_mine','last_kraftwerk2','last_schmelzofen','last_montagehalle','last_windrad')):S.bau_([n],27+1.5*i,42.5)
    S.bild(3,'out/vorschau_welle1.png')
def netz(S,x,y,b=3,name='windrad2',felder=((0,1),),art='kabel_viel'):
    # Kabel, die genau an den Feldern d,f der Seite ankommen
    for d,f in felder:
        dd=D[d];S.bau_([f'{name}_anschluss_{dd}_{f}'],x,y,b+.1)
        kx,ky={'E':(x+b,y+f),'W':(x-1,y+f),'S':(x+f,y+b),'N':(x+f,y-1)}[dd]
        for k in range(2):
            fx,fy=kx+DX[dd]*k,ky+DZ[dd]*k;S.boden+=[(f'{art}_{dd}_raus_0',fx,fy),(f'{art}_{OPP[dd]}_raus_0',fx,fy)]
def welle2():
    p=json.load(open('out/punkte.json'));S=Szene(38,43)
    for i,(x,r) in enumerate(((3,0),(13,5),(23,8))):
        S.bau_(['windrad2',f'windrad2_rotor_{r}'],x,7,3);S.schatten+=[('windrad2_schatten',x,7),(f'windrad2_rotor_{r}_schatten',x,7)]
        netz(S,x,7,felder=[((0,1),(1,1),(2,2)),((0,0),(3,1),(1,0)),((0,2),(3,0),(3,2),(1,2),(2,1))][i])
    S.bau_(['windrad','windrad_rotor_3'],32,8,2);S.schatten+=[('windrad_schatten',32,8),('windrad_rotor_3_schatten',32,8)];S.bau_(['windrad_anschluss_E_0'],32,8,2.1);S.boden+=[('kabel_viel_E_raus_0',34,8),('kabel_viel_W_raus_0',34,8)]
    A={n:{d:(p[n][d]['rutsche_anfang'],p[n][d]['rutsche_ende']) for d in D} for n in('generatorwerk','rotorwerk')}
    for r,(n,ein,raus) in enumerate((('generatorwerk',['kupfererz_3','stahl_1','stahl_3'],'generator_0'),('rotorwerk',['zelle_0' if 0 else 'stahl_2','stahl_1',None],'blatt_0'))):
        for i,d in enumerate(D):
            x=3+9*i;werk(S,n,x,15+r*8,3,d,['lauf_%d'%i],ein,raus,raus.replace('0',str(i%2)),A[n][d] if i%2 else None)
    for i,d in enumerate(D):
        werk(S,'montagehalle',3+9*i,33,4,d,['bau_%d'%(i+1),'hofgross_%d'%((3,2,1,3)[i])],['generator_0',None,'blatt_1','stahl_3'])
    for i,n in enumerate(('last_generatorwerk','last_rotorwerk','last_windrad2')):S.bau_([n],3+1.5*i,40.5)
    S.bild(3,'out/vorschau_welle2.png')
def welle3():
    p=json.load(open('out/punkte.json'));S=Szene(38,47)
    for i in range(7):
        x=2+5*i;S.bau_(['batterie']+([f'batterie_stand_{i}'] if i else []),x,2,3);S.schatten.append(('batterie_schatten',x,2))
        if i<6:S.bau_(['batterie_anschluss_E_1'],x,2,3.1);S.bau_(['batterie_anschluss_W_1'],x+5,2,3.1);S.boden+=[(f'kabel_viel_{d}_raus_0',x+k,3) for d in 'EW' for k in(3,4)]
    netz(S,7,2,name='batterie',felder=((1,1),));netz(S,17,2,name='batterie',felder=((1,0),(1,2)));netz(S,27,2,name='batterie',felder=((3,1),))
    A={n:{d:(p[n][d]['rutsche_anfang'],p[n][d]['rutsche_ende']) for d in D} for n in('elektroofen','zellenwerk')}
    for r,(n,ein,raus) in enumerate((('elektroofen',['eisenerz_3','eisenerz_1','eisenerz_2'],'stahl_0'),('zellenwerk',['lithium_3','kupfererz_1',None],'zelle_0'))):
        for i,d in enumerate(D):
            x=3+9*i;l=['vorrat_2','glut_%d'%(i%3+1)] if r==0 else ['lauf_%d'%i]
            if r==0 and i==3:l=['vorrat_1']
            werk(S,n,x,11+r*8,3,d,l,ein,raus,raus.replace('0',str(i%2)),A[n][d] if i%2 else None)
    for i,d in enumerate(D):
        werk(S,'batteriewerk',3+9*i,28,4,d,['bau_%d'%((4,2,1,3)[i]),'hof_%d'%((3,2,1,3)[i])],['zelle_0','zelle_1',None,'stahl_3'])
    for i,d in enumerate(D):werk(S,'mine_lithium',2+4*i+(i>0),37,2,d,raus='lithium_3')
    werk(S,'schmelzofen',22,37,3,'E',['vorrat_2','glut_1'],['eisenerz_3',None,'kohle_3'],'stahl_1');S.bau_(['windrad2','windrad2_rotor_4'],32,39,3);S.schatten+=[('windrad2_schatten',32,39),('windrad2_rotor_4_schatten',32,39)]
    for r,c in enumerate(((.27,.275,.285),(.36,.335,.32),(.4,.4,.385),(.33,.345,.34))):
        if c:S.grund.append(((2+r*7,43,6,3),c))
    for r,n in enumerate(('kohlefeld','eisenfeld','lithiumfeld','kupferfeld')):
        for x in range(6):
            for y in range(3):q=(x*3+y*5+r)%8;S.boden+=[(f'{n}_{q}_schatten',2+x+r*7,43+y),(f'{n}_{q}',2+x+r*7,43+y)]
    for i,n in enumerate(('last_elektroofen','last_zellenwerk','last_batteriewerk','last_batterie')):S.bau_([n],31+1.4*i,44)
    S.bild(3,'out/vorschau_welle3.png')
if __name__=='__main__':globals()['welle'+(sys.argv[1] if len(sys.argv)>1 else '1')]()
