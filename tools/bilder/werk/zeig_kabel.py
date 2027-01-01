# Musterbild Kabel: je Stufe (Spalte) und Zustand (Zeile) eine Strecke mit Ecke, Abzweig, freien Enden und Kreuzung ueber ein Band.
# Aufruf: zeig_kabel.py [Bild 0-7] [Vergroesserung] [Zieldatei]
import zeig as z,sys
z.lade('kabel')
ZU=['tot','spannung','wenig','mittel','viel','grenze'];DIRS='ESWN';DX=dict(E=1,W=-1,S=0,N=0);DY=dict(E=0,W=0,S=1,N=-1)
# Felder der Strecke: Seite -> Stromrichtung (1 raus, 0 rein)
NETZ={(0,1):dict(E=1),(1,1):dict(W=0,E=1),(2,1):dict(W=0,E=1,S=1),(3,1):dict(W=0,E=1),(4,1):dict(W=0,S=1),(4,2):dict(N=0,S=1),(4,3):dict(N=0,W=1),(3,3):dict(E=0),(2,2):dict(N=0,S=1),(2,3):dict(N=0)}
BAND={(1,0):'band_S_0',(1,1):'band_S_0',(1,2):'band_S_nach_E_0',(2,2):'band_E_0',(3,2):'band_E_0',(4,2):'band_E_0'}
WARE=[((1,0),0,.1,'kohle_3'),((1,1),0,.05,'eisenerz_0'),((1,2),0,-.1,'kohle_3'),((2,2),-.3,0,'kohle_3'),((2,2),.3,0,'eisenerz_0'),((3,2),0,0,'kohle_3'),((4,2),-.2,0,'kohle_3'),((4,2),.35,0,'eisenerz_0')]
def strecke(i,X,Y,t,zu,bild):
    K='kabel'+['','2','3'][t];P=lambda p:(X+p[0]*32,Y+p[1]*25)
    for p,n in BAND.items():z.put(i,n,*P(p))
    for p,dx,dy,n in WARE:
        x,y=P(p)
        for m in(n+'_schatten',n):
            if m in z.J or m in z.AJ:z.put(i,m,x+dx*32,y+dy*25-3)
    for teil in('_schatten',''):
        for p in sorted(NETZ,key=lambda p:(p[1],p[0])):
            s=NETZ[p];o=P(p)
            fu='bock' if p not in BAND else 'buegel_'+('NS' if BAND[p]=='band_S_0' else 'EW')
            z.put(i,f'{K}_{fu}{teil}',*o)
            for d in DIRS:
                if d not in s:continue
                n=f'{K}_{zu}_{d}'
                if teil:n+='_schatten'
                elif zu not in ZU[:2]:n+=f"_{'raus' if s[d] else 'rein'}_{bild}"
                z.put(i,n,*o)
            if len(s)>2:z.put(i,f'{K}_klemme{teil}',*o)
            if len(s)<2:z.put(i,f'{K}_stecker{teil}',*o)
if __name__=='__main__':
    B=int(sys.argv[1]) if len(sys.argv)>1 else 2;ZOOM=int(sys.argv[2]) if len(sys.argv)>2 else 3
    BR,HO=180,122;i=z.bild(3*BR+4,6*HO+96)
    for a,zu in enumerate(ZU):
        for t in range(3):strecke(i,14+t*BR,20+a*HO,t,zu,B)
    # unten: Anschluss aller vier Seiten an ein Kreuz, daneben Bock, beide Buegel, Klemme und Stecker
    for t in range(3):
        K=['','2','3'][t];X,Y=14+t*BR,6*HO+36
        for dx,dy,d in((-1,0,'E'),(1,0,'W'),(0,-1,'S'),(0,1,'N')):z.put(i,f'anschluss{K}_{d}',X+32+dx*32,Y+dy*25)
        for s in('_schatten',''):
            z.put(i,f'kabel{K}_bock{s}',X+32,Y)
            for d in DIRS:z.put(i,f'kabel{K}_spannung_{d}{s}',X+32,Y)
            z.put(i,f'kabel{K}_klemme{s}',X+32,Y)
            for n,x,y in(('bock',78,-8),('klemme',78,22),('stecker',100,22),('buegel_EW',98,-8),('buegel_NS',128,-8)):z.put(i,f'kabel{K}_{n}{s}',X+x,Y+y)
    z.sichern(i,sys.argv[3] if len(sys.argv)>3 else 'out/kabel/zeig.png',ZOOM)
