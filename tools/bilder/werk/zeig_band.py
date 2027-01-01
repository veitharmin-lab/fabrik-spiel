# Musterbild: je Typ eine Strecke, oben leer, unten mit Ware. python3 zeig_band.py [Vergroesserung] [Bild 0-7]
import zeig as z,sys
z.lade('band');Z=int(sys.argv[1])if len(sys.argv)>1 else 3;F=int(sys.argv[2])if len(sys.argv)>2 else 0
rise=lambda x:18/2*(lambda a:a*a*(3-2*a))(max(0,min(1,min(x,1-x)/.34)))
def strecke(i,X,Y,t,ware):# ein ganzer Aufbau von 10 x 6 Feldern
    a='' if t==1 else str(t)
    def p(n,x,y):
        if n in z.J or n in z.AJ:z.put(i,n,X+x*32,Y+y*25)
    def teil(n,x,y,h=0):
        z.put(i,n+'_schatten',X+(x-.5)*32,Y+(y-.5)*25-4.5-h);z.put(i,n,X+(x-.5)*32,Y+(y-.5)*25-4.5-h)
    def band(n,x,y,von=None,bis=None):
        p(f'band{a}_{n}_{F}',x,y)
        if von:p('band_anfang_'+von,x,y)
        if bis:p('band_ende_'+bis,x,y)
    # lange Bahn mit Zulauf von beiden Seiten, Splitter, zwei Kurven, Bruecke ueber die Bahn nach Sueden
    band('E',0,2,von='E');band('E_offen_l',1,2);band('E_offen_lr',2,2);band('E',3,2)
    band('S',1,1,von='S');band('S',2,0,von='S');band('S',2,1);band('N',2,3);band('W_nach_N',2,4);band('E',1,4,von='E')
    p(f'splitter{a}_E_7',4,2);p(f'splitter_teller_{F}',4,2)
    band('N',4,1);band('S_nach_E',4,0);band('W_nach_S',5,0);band('S',5,1,bis='S')
    band('S',4,3);band('N_nach_E',4,4);band('E',5,4,bis='E')
    band('E',5,2);band('E',6,2);band('S',7,1,von='S');band('S',7,2);band('S',7,3);band('N_nach_W',7,4);band('W',6,4,bis='W')
    p('bandbruecke_innen_frei',7,2);p(f'bandbruecke{a}_E_frei_{F}',7,2)
    band('E',8,2);band('W_nach_N',9,2);band('N',9,1);band('N',9,0,bis='N')
    p(f'splitter{a}_S_5',8,4);p(f'splitter_teller_{F}',8,4);band('S',8,3,von='S');band('S',8,5,bis='S');band('E',9,4,bis='E')
    if ware:
        for q in(.2,.7,1.2,1.7,2.2,2.7,3.2,3.7,5.3,5.8,6.3,6.8):teil('kohle_1',q,2.5)
        for q in(.3,.8,1.3,1.8,3.2,3.7,4.2):teil('eisenerz_1',2.5,q)
        for q in(1.2,1.6,3.15,3.6,4.1):teil('kupfererz_0',7.5,q)
        for q in(.1,.4,.9):teil('kohle_2',7+q,2.5,rise(q))
        for q in(.3,.9,1.4):teil('stahl_0',9.5,q);teil('lithium_1',4.5,q+.1)
        for q in(3.2,3.8):teil('lithium_0',4.5,q);teil('kohle_0',8.5,q)
i=z.bild(3*344+8,2*168+6)
for t in(1,2,3):
    strecke(i,16+(t-1)*344,14,t,0);strecke(i,16+(t-1)*344,182,t,1)
z.sichern(i,'out/band/zeig.png',Z)
