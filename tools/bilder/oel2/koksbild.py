from zeig import *;lade()
P=Image.new('RGBA',(32*8,25*3),(102,115,92,255))
for y,L in enumerate((['koks_0','koks_1','koks_2','koks_3','kohle_0','kohle_1','kohle_2','kohle_3'],['koks_0','kohle_0','koks_1','kohle_1','silizium_1','stahl_1','lithium_1','quarz_1'])):
    for x,n in enumerate(L):
        put(P,'band_E_0',(x*32,y*25+8))
        for m in(n+'_schatten',n):put(P,m,(x*32,y*25+4))
x=6
for n in('kolonne','motorenhalle','koker','einpresssonde'):put(P,'last_'+n,(x*1,50));x+=24
for n in('last_sandspeicher','last_mine'):put(P,n,(x,50));x+=24
P2=Image.new('RGBA',(270,70),(60,66,72,255));x=5
for n in('kolonne','motorenhalle','koker','einpresssonde','koks'):
    i,a,b=spr('symbol_'+n);P2.alpha_composite(i,(x,6));print(n,i.size);x+=i.width+10
P2.resize((270*6,70*6),0).save('out/s.png')
P.resize((P.width*7,P.height*7),0).save('out/k.png')
