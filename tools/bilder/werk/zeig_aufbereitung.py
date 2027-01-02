# python3 zeig_aufbereitung.py [BOGEN.png ROHRE.png]: zwei Musterbilder aus dem Atlas, so zusammengesetzt wie im Spiel (vorher einbau.py aufbereitung).
# Bogen: Wasseraufbereitung in vier Richtungen neben Druckstation und Kraftwerk 1. Rohre: rohes und aufbereitetes Rohr, Kurven, Glaeser, alle neun Bruecken.
import os,sys,zeig as z
AUS=sys.argv[1:]or[z.HIER+'/out/aufbereitung/'+n for n in('zeig.png','zeig_rohre.png')]
ART={'g':'rohr','w':'wasserrohr','r':'reinrohr'};STOFF={'g':'roh','w':'wasser','r':'reinwasser'};SEITE={'':0,'E':1,'S':2,'W':4,'N':8}
class Karte: # Masse in Feldern
    def __init__(s,w,h):s.b=z.bild(w*32,h*25);s.netz={};s.haus=[]
    def rohr(s,art,vor,nach,*ecken): # Weg durch diese Felder. vor, nach = Seite, an der es am Anfang und am Ende weitergeht
        p=[ecken[0]]
        for x,y in ecken[1:]:
            while p[-1]!=(x,y):a,b=p[-1];p.append((a+(x>a)-(x<a),b+(y>b)-(y<b)))
        for i,(x,y)in enumerate(p):
            m=(SEITE[vor]if i==0 else 0)|(SEITE[nach]if i==len(p)-1 else 0)
            for a,b in p[max(0,i-1):i]+p[i+1:i+2]:m|={(1,0):1,(0,1):2,(-1,0):4,(0,-1):8}[a-x,b-y]
            s.netz[x,y]=(art,s.netz.get((x,y),(0,0))[1]|m)
    def bruecke(s,x,y,uo):s.netz[x,y]=(uo,None)
    def bau(s,x,y,*lagen):s.haus.append((y,x,lagen)) # eine Lage kann (Name, Feld x, Feld y) sein
    def malen(s,ziel,gross):
        P=lambda n,x,y:z.put(s.b,n,x*32,y*25);F=sorted(s.netz.items(),key=lambda e:e[0][::-1]);form=lambda x,y,m:f'{m}b'if m in(5,10)and(x+y)%4==1 else m
        for(x,y),(a,m)in F:P('rohr_bruecke_schatten'if m is None else f'rohr_{form(x,y,m)}_schatten',x,y)
        for(x,y),(a,m)in F:
            if m is None:P('rohr_bruecke_'+a,x,y);continue
            P(f'{ART[a]}_{form(x,y,m)}',x,y)
            if m in(5,10)and(x+y)%8==3:P(f'rohr_glas_{m}',x,y);P(f'rohr_glas_{m}_{STOFF[a]}_{2+x%2}',x,y)
        H=sorted(s.haus,key=lambda e:e[:2])
        for y,x,l in H:P(l[0]+'_schatten',x,y)
        for y,x,l in H:
            for n in l:P(*n)if isinstance(n,tuple)else P(n,x,y)
        os.makedirs(os.path.dirname(ziel)or'.',exist_ok=True);z.sichern(s.b,ziel,gross)
def werk(R,i=0):return f'wasseraufbereitung_{R}',f'wasseraufbereitung_{R}_lauf_{i}'
def druck(R):return f'druckstation_{R}',f'druckstation_{R}_lauf_0',f'druckstation_{R}_druck_4'
k=Karte(21,13)
for i,R in enumerate('ESWN'):k.bau(1+i*4,3.5,*werk(R,i));k.bau(1.5+i*4,9.5,*druck(R))
k.bau(17,3.5,'kraftwerk_E_1','kraftwerk_E_1_last_1');k.bau(17,8.7,'kraftwerk_S_1','kraftwerk_S_1_last_1');k.malen(AUS[0],3)
k=Karte(25,25)
# rohes Wasser, Aufbereitung nach Osten, reines Wasser um drei Ecken zum Kraftwerk
k.bau(1,3,'grundwasserpumpe_E','grundwasserpumpe_E_lauf_0');k.rohr('w','W','E',(3,4),(7,4));k.bau(8,3,*werk('E'));k.rohr('r','W','N',(11,4),(15,4),(15,7),(19,7),(19,6));k.bau(18,3,'kraftwerk_E_1','kraftwerk_E_1_last_1',('reinwasseranschluss_S',19,5))
# nach Sueden, nach Norden, nach Westen
k.rohr('w','','S',(1,8),(3,8),(3,9));k.bau(2,10,*werk('S',2),('reinrohr_anschluss_S',3,12));k.rohr('r','N','',(3,13),(3,14),(6,14))
k.rohr('w','','N',(12,14),(9,14),(9,13));k.bau(8,10,*werk('N',4),('wasserrohr_anschluss_S',9,12));k.rohr('r','S','',(9,9),(9,8),(12,8))
k.rohr('w','','E',(23,14),(23,11),(20,11));k.bau(17,10,*werk('W',1));k.rohr('r','E','',(16,11),(14,11),(14,14),(17,14))
# je Farbe ein Ring mit Abzweig
for i,a in enumerate('gwr'):x=1+i*3;k.rohr(a,'N','',(x+1,16),(x+1,17));k.rohr(a,'','',(x+1,17),(x+2,17),(x+2,20),(x,20),(x,17),(x+1,17));k.rohr(a,'','S',(x+1,20),(x+1,23))
# neun Bruecken: unten von Ost nach West, der Bogen von Nord nach Sued, je grau, blau, hell
for i,u in enumerate('gwr'):
    for a,c in((11,12),(14,16),(18,20),(22,23)):k.rohr(u,'W','E',(a,18+i*2),(c,18+i*2))
for j,o in enumerate('gwr'):
    for a,c in((16,17),(19,19),(21,21),(23,24)):k.rohr(o,'N','S',(13+j*4,a),(13+j*4,c))
    for i,u in enumerate('gwr'):k.bruecke(13+j*4,18+i*2,u+o)
k.malen(AUS[1],2)
