#!/usr/bin/env python3
"""Setzt die Bilder fuer Solar in einen Atlas ein. Gleicher Ablauf wie einbau_wind.py.

  python3 einbau_solar.py ATLASORDNER BILDERORDNER [BILDERORDNER ...]

ATLASORDNER enthaelt atlas.png und atlas.json, ein BILDERORDNER bilder.json und die PNG (z. B. .../ui/solar/solar1).
Bestehende Bilder behalten Name, Platz und Pixel. Eigene aeltere Fassungen gleicher Groesse werden an Ort und Stelle ersetzt,
bei anderer Groesse wird der alte Platz frei und wieder benutzt. Beliebig oft wiederholbar.
Die Oberflaechensymbole unter symbole/ gehoeren nicht in den Atlas, die kopiert man nach game/ui/.
"""
import json,os,sys
import numpy as np
from PIL import Image
GRENZE=4096
def saum(a,maske):
    """Zieht Farbe einen Bildpunkt weit unter die durchsichtigen Raender (nur RGB, Deckkraft bleibt 0), damit weiches Filtern keine dunklen Kanten macht."""
    aus=a.copy();leer=(a[...,3]==0)&maske;offen=leer.copy()
    for dy,dx in((0,1),(0,-1),(1,0),(-1,0),(1,1),(1,-1),(-1,1),(-1,-1)):
        q=np.zeros_like(a);y0,y1=max(dy,0),a.shape[0]+min(dy,0);x0,x1=max(dx,0),a.shape[1]+min(dx,0)
        q[y0:y1,x0:x1]=a[y0-dy:y1-dy,x0-dx:x1-dx];m=offen&(q[...,3]>0);aus[m,:3]=q[m,:3];offen&=~m
    aus[offen]=0;return aus
def main(ordner,wellen):
    pj,pp=os.path.join(ordner,'atlas.json'),os.path.join(ordner,'atlas.png')
    J=json.load(open(pj));A=np.array(Image.open(pp).convert('RGBA'));B=A.shape[1];alt=A.copy();altJ={n:list(v) for n,v in J.items()}
    neu={}
    for w in wellen:
        for n,(b,h,ox,oy) in json.load(open(os.path.join(w,'bilder.json'))).items():
            i=Image.open(os.path.join(w,n+'.png')).convert('RGBA');assert i.size==(b,h),f'{n}: PNG {i.size} passt nicht zu bilder.json {(b,h)}';neu[n]=(np.array(i),ox,oy)
    suchen=[]
    for n,(i,ox,oy) in neu.items():
        h,b=i.shape[:2]
        if n in J and J[n][2:4]==[b,h]:J[n][4:6]=[ox,oy]
        else:J.pop(n,None);suchen.append(n)
    # Belegung mit einem Punkt Rand um jedes Bild
    H=A.shape[0];frei=np.ones((max(H,GRENZE),B),bool)
    for x,y,b,h,*_ in J.values():frei[max(y-1,0):y+h+1,max(x-1,0):x+b+1]=False
    fremd=[v for n,v in J.items() if n not in neu];start=0
    fest=max((v[1]+v[3]+1 for v in fremd),default=0)
    eigen=[altJ[n][1]-1 for n in neu if n in altJ];start=min(eigen+[fest]) # nur im eigenen Bereich suchen, nicht zwischen den alten Bildern
    suchen.sort(key=lambda n:(-neu[n][0].shape[0],-neu[n][0].shape[1],n))
    for n in suchen:
        i,ox,oy=neu[n];h,b=i.shape[:2];S=np.zeros((frei.shape[0]-start+1,B+1),np.int32);S[1:,1:]=np.cumsum(np.cumsum(~frei[start:],0,dtype=np.int32),1,dtype=np.int32)
        bb,hh=b+2,h+2;s=S[hh:,bb:]-S[:-hh,bb:]-S[hh:,:-bb]+S[:-hh,:-bb];t=np.argwhere(s==0)
        if not len(t):sys.exit(f'Kein Platz mehr fuer {n}: der Atlas waere hoeher als {GRENZE}')
        y,x=t[0];y=int(y)+start+1;x=int(x)+1;J[n]=[x,y,b,h,ox,oy];frei[y-1:y+h+1,x-1:x+b+1]=False
    hoehe=max(v[1]+v[3]+1 for v in J.values());hoehe=max(hoehe,1)
    if H>fest and not eigen:hoehe=max(hoehe,H) # fremder Atlas mit Rest unten: nicht kuerzen
    C=np.zeros((hoehe,B,4),np.uint8);m=min(hoehe,H);C[:m]=A[:m]
    for n in neu: # alte Plaetze leeren
        if n in altJ:x,y,b,h=altJ[n][:4];C[max(y-1,0):y+h+1,max(x-1,0):x+b+1]=0
    for n,(i,ox,oy) in neu.items():
        x,y=J[n][:2];h,b=i.shape[:2];k=np.zeros((h+2,b+2,4),np.uint8);k[1:-1,1:-1]=i;k=saum(k,np.ones(k.shape[:2],bool))
        y0,x0=y-1,x-1;ys=slice(max(0,-y0),min(h+2,hoehe-y0));xs=slice(max(0,-x0),min(b+2,B-x0));C[y0+ys.start:y0+ys.stop,x0+xs.start:x0+xs.stop]=k[ys,xs]
    for n,v in altJ.items(): # Gegenprobe: nichts Fremdes veraendert
        if n not in neu:
            x,y,b,h=v[:4];assert J[n]==v and (C[y:y+h,x:x+b]==alt[y:y+h,x:x+b]).all(),f'{n} waere veraendert worden'
    assert B<=GRENZE and hoehe<=GRENZE
    Image.fromarray(C).save(pp);json.dump(dict(sorted(J.items())),open(pj,'w'),indent=0,separators=(',',':'))
    print(f'{len(neu)} Bilder eingesetzt, davon {len(suchen)} auf neuem Platz. Atlas {B} x {H} -> {B} x {hoehe}, {len(J)} Namen')
if __name__=='__main__':
    if len(sys.argv)<3:sys.exit(__doc__)
    main(sys.argv[1],sys.argv[2:])
