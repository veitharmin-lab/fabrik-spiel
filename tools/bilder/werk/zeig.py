# Musterbilder: legt gezeichnete Bilder aus out/SATZ/w.json und den Atlas des Spiels so uebereinander wie das Spiel
import json,base64,os
from PIL import Image
HIER=os.path.dirname(os.path.abspath(__file__));G=HIER+'/../../../game/pixel/'
A=Image.open(G+'atlas.png').convert('RGBA');AJ=json.load(open(G+'atlas.json'));J={}
def lade(*saetze):
    for z in saetze:
        for s in json.load(open(f'{HIER}/out/{z}/w.json')):J[s['name']]=(Image.frombytes('RGBA',(s['w'],s['h']),base64.b64decode(s['d'])),s['ox'],s['oy'])
def hol(n):
    if n not in J:
        x,y,b,h,ox,oy=map(int,AJ[n]);J[n]=(A.crop((x,y,x+b,y+h)),ox,oy)
    return J[n]
def bild(w,h,farbe=(102,115,92,255)):return Image.new('RGBA',(w,h),farbe)
def put(i,n,X,Y):# X, Y in Bildpunkten, linke obere Ecke von Feld oder Gebaeude
    b,ox,oy=hol(n);x,y=round(X+ox),round(Y+oy);sx,sy=max(0,-x),max(0,-y)
    if sx<b.width and sy<b.height:i.alpha_composite(b.crop((sx,sy,b.width,b.height)),(max(0,x),max(0,y)))
def sichern(i,pfad,z=3):i.resize((i.width*z,i.height*z),0).convert('RGB').save(pfad);print(pfad,i.width*z,i.height*z)
