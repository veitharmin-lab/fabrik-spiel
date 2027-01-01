#!/usr/bin/env python3
# at.py ein.json aus.json x y [geld] : setzt die Figur an eine andere Stelle
import json,sys
a=sys.argv; d=json.load(open(a[1],encoding='utf8')); d['Player']['X']=float(a[3]); d['Player']['Y']=float(a[4])
for i,h in enumerate(d['Helpers']): h[0]=float(a[3])+[-1.5,1.6,0.2,2.2,-2][i%5]; h[1]=float(a[4])+[0.4,0.3,-1.4,-1.2,-1][i%5]; h[2]=-1
if len(a)>5: d['Money']=int(a[5])
json.dump(d,open(a[2],'w',encoding='utf8'))
