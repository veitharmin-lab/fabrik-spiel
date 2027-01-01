import zeig as z,sys
z.lade('mine');i=z.bild(6*84+20,4*118+10)
for a,R in enumerate('ESWN'):
    for s in range(1,7):
        if f'mine_{R}_{s}' not in z.J:continue
        X,Y=20+(s-1)*84,58+a*118
        for n in(f'mine_{R}_{s}_ganz_schatten',f'mine_{R}_{s}',f'halde_{["kohle","eisen","kupfer","lithium","quarz","kohle"][s-1] if a==2 else "kohle"}_{R}',f'rad_{R}_{s}_0',f'trichter_kohle_{R}_{max(2,min(3,s-1))}'):
            if n in z.J:z.put(i,n,X,Y)
z.sichern(i,'out/mine/zeig.png',3)
