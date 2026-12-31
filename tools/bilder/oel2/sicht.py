# Schnelle Ansicht: python3 sicht.py AUS ZOOM BREITE HOEHE SPALTEN X Y name[+lage+lage] ...   {n} im Namen = Grundname
import sys
from zeig import *;lade()
a,z,b,h,c,x,y=sys.argv[1:8]
C=[]
for w in sys.argv[8:]:
    t=w.split('+');C.append([t[0]+'_schatten',t[0]]+[f'{t[0]}_{l}' for l in t[1:]])
bogen(C,int(b),int(h),int(c),a,z=int(z),o=(int(x),int(y)))
