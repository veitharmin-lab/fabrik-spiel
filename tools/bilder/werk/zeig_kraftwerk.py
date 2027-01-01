import zeig as z,sys
# Musterbild: je Richtung eine Zeile mit den sechs Stufen (mittlere Last, Bunker fast voll), darunter Stufe 1 und 6 von aus bis Volllast mit leerem bis vollem Bunker
# Proben: zeig_kraftwerk.py RICHTUNGEN STUFEN LAST FUELLUNG [VERGROESSERUNG]
z.lade('kraftwerk');a=sys.argv[1:];B,T=124,146
def haus(i,R,s,l,f,X,Y):
    for n in(f'kraftwerk_{R}_{s}_schatten',f'kraftwerk_{R}_{s}',f'kraftwerk_{R}_vorrat_{f}',f'kraftwerk_{R}_{s}_last_{l}'):
        if n in z.J:z.put(i,n,X,Y)
if a:
    i=z.bild(len(a[1])*B+16,len(a[0])*T+10)
    for r,R in enumerate(a[0]):
        for c,s in enumerate(a[1]):haus(i,R,s,a[2],a[3],16+c*B,70+r*T)
else:
    i=z.bild(6*B+16,6*T)
    for r,R in enumerate('ESWN'):
        for s in range(1,7):haus(i,R,s,2,3,16+(s-1)*B,68+r*T)
    for c in range(5):
        haus(i,'S',1,c-1,c,16+c*B,68+4*T);haus(i,'E',6,c-1,c,16+c*B,68+5*T)
z.sichern(i,'out/kraftwerk/zeig.png',int(a[4]) if len(a)>4 else 3)
