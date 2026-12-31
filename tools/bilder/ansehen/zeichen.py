# Firmenzeichen 32 x 32: gross gezeichnet, verkleinert, in wenige Stufen gerastet
import json,math,sys
from PIL import Image,ImageDraw,ImageFilter
F=json.load(open('firmen.json'));Z=32;K=16;S=Z*K
hell,dunkel=(238,232,214),(30,33,42)
def rgb(h):return tuple(int(h[i:i+2],16)for i in(1,3,5))
u=lambda *p:[(x*K,y*K)for x,y in p]
def ng(n,r,cx=16,cy=16,w=0):return u(*[(cx+r*math.cos(w+i*2*math.pi/n),cy+r*math.sin(w+i*2*math.pi/n))for i in range(n)])
def kr(d,x,y,r,f=255,ry=None):ry=ry or r;d.ellipse([(x-r)*K,(y-ry)*K,(x+r)*K,(y+ry)*K],fill=f)
def li(d,p,w,f=255):
    q=u(*p);d.line(q,fill=f,width=int(w*K),joint='curve')
    for x,y in(q[0],q[-1]):d.ellipse([x-w*K/2,y-w*K/2,x+w*K/2,y+w*K/2],fill=f)
def pl(d,p,f=255):d.polygon(u(*p),fill=f)
def rr(d,x0,y0,x1,y1,r,f=255):d.rounded_rectangle([x0*K,y0*K,x1*K,y1*K],r*K,fill=f)
# Platten
def rund(d,i):kr(d,16,16,15.2-i)
def ecke(d,i):rr(d,1.5+i,1.5+i,30.5-i,30.5-i,4)
def wappen(d,i):d.polygon(u((2.5+i,1.5+i),(29.5-i,1.5+i),(29.5-i,17),(27-i*.8,23),(16,31-i*1.2),(5+i*.8,23),(2.5+i,17)),fill=255)
def sechs(d,i):d.polygon(ng(6,16.6-i*1.12,w=math.pi/6),fill=255)
def raute(d,i):d.polygon(u((16,0+i*1.35),(32-i*1.35,16),(16,32-i*1.35),(0+i*1.35,16)),fill=255)
def acht(d,i):d.polygon(ng(8,16.4-i*1.08,w=math.pi/8),fill=255)
def bogen(d,i):d.pieslice([(1.5+i)*K,(1+i)*K,(30.5-i)*K,(30+i)*K],180,360,fill=255);d.rectangle([(1.5+i)*K,15.5*K,(30.5-i)*K,(30.5-i)*K],fill=255)
# Zeichen: d zeichnet hell, g schneidet aus
def haferkamp(d):
    li(d,[(16,28),(16,9)],2);
    for y in(9,14,19):
        for s in(-1,1):d.polygon(u((16+s*.8,y+4.5),(16+s*3.2,y-.5),(16+s*7.6,y-3),(16+s*6.4,y+2)),fill=255)
    pl(d,[(16,3.5),(18.6,8),(16,12),(13.4,8)])
def luftikus(d):
    li(d,[(16,15),(16,28.5)],2)
    for i in range(4):
        a=i*math.pi/2-math.pi/4;r=lambda q,w:(16+q*math.cos(a+w),13.5+q*math.sin(a+w));pl(d,[(16,13.5),r(10,0),r(8.6,.85)])
    kr(d,16,13.5,1.7,0);kr(d,16,13.5,.9)
def stromamt(d):
    kr(d,16,8.6,3.8);pl(d,[(14.2,10),(17.8,10),(19.6,17),(12.4,17)]);rr(d,7.5,16.5,24.5,21,1.4);rr(d,7,23.5,25,26,.5)
def kolossal(d):
    for i in range(8):
        a=i*math.pi/4+.2;r=lambda q,w:(16+q*math.cos(a+w),16+q*math.sin(a+w));pl(d,[r(8,-.3),r(12,-.3),r(12.2,.12),r(8,.3)])
    kr(d,16,16,8.6);kr(d,16,16,5.4,0);kr(d,16,16,2.2)
    for i in range(4):a=i*math.pi/4;li(d,[(16-6*math.cos(a),16-6*math.sin(a)),(16+6*math.cos(a),16+6*math.sin(a))],1.2)
def blitzblank(d):
    pl(d,[(14,4.5),(21.5,16),(6.5,16)]);kr(d,14,18.6,7.9)
    kr(d,23,9.5,0.1);st=lambda x,y,r,f:pl(d,[(x,y-r),(x+r*.26,y-r*.26),(x+r,y),(x+r*.26,y+r*.26),(x,y+r),(x-r*.26,y+r*.26),(x-r,y),(x-r*.26,y-r*.26)],f)
    st(22.5,11.5,8.2,0);st(22.5,11.5,6.6,255);d.arc([9.2*K,13.6*K,19*K,23.4*K],100,170,fill=0,width=int(1.7*K))
def nordlicht(d):
    for i,(x,t) in enumerate(((8.6,9),(14,5.5),(19.4,5),(24.4,9))):li(d,[(x+1.3*math.sin(q*.55+i),t+q)for q in range(0,13 if 0<i<3 else 10)],2.4)
    pl(d,[(3,25.5),(10,19.5),(14,23),(19.5,18.5),(29,25.5)]);
def tiefgang(d):
    kr(d,16,7.2,3.2);kr(d,16,7.2,1.3,0);li(d,[(16,10.5),(16,26)],2.4);li(d,[(11,13.6),(21,13.6)],2.2);d.arc([6.2*K,8.6*K,25.8*K,27.6*K],15,165,fill=255,width=int(2.5*K));pl(d,[(4.2,21),(6.4,15.5),(10.8,19.6)]);pl(d,[(27.8,21),(25.6,15.5),(21.2,19.6)])
def sternwerk(d):
    P=[]
    for i in range(10):r=11.2 if i%2==0 else 4.9;a=-math.pi/2+i*math.pi/5;P.append((16+r*math.cos(a),16.6+r*math.sin(a)))
    pl(d,P)
def urgestein(d):
    P=[]
    for i in range(0,150):
        t=i/149;a=-.4+t*4.6*math.pi;r=1+10.4*t**1.15;P.append((16+r*math.cos(a),16.2+r*math.sin(a),1.1+2.3*t))
    for x,y,w in P:kr(d,x,y,w/2+.35)
def sonnenhof(d):
    d.pieslice([9.2*K,8.6*K,22.8*K,22.2*K],180,360,fill=255)
    for i in range(7):a=math.pi+i*math.pi/6;li(d,[(16+9*math.cos(a),15.4+9*math.sin(a)),(16+11.8*math.cos(a),15.4+11.8*math.sin(a))],1.9)
    for y,b in((18.6,9.5),(22.2,11),(25.8,11)):pl(d,[(16-b,y-1),(16+b,y-1),(16+b+.5,y+1.1),(16-b-.5,y+1.1)]);[li(d,[(x,y-1.4),(x,y+1.4)],.5,0)for x in(12.6,19.4)]
def konsortium(d):
    kr(d,16,16,3.1)
    for i in range(6):a=i*math.pi/3+math.pi/6;kr(d,16+8.4*math.cos(a),16+8.4*math.sin(a),3.1);li(d,[(16+3.6*math.cos(a),16+3.6*math.sin(a)),(16+5*math.cos(a),16+5*math.sin(a))],1)
PL=dict(haferkamp=ecke,luftikus=rund,stromamt=wappen,kolossal=acht,blitzblank=ecke,nordlicht=bogen,tiefgang=rund,sternwerk=raute,urgestein=rund,sonnenhof=ecke,konsortium=sechs)
def stufe(m,n=3):m=m.resize((Z,Z),Image.BOX);return Image.eval(m,lambda v:round(v/255*n)*255//n)
def zeichen(n):
    mi=lambda a,b,t:tuple(int(x*(1-t)+y*t)for x,y in zip(a,b));c=rgb(F[n]);I=Image.new('RGBA',(Z,Z));fr={'haferkamp','sonnenhof'}
    def platte(i,f,oben=None):
        g=Image.new('L',(S,S));PL[n](ImageDraw.Draw(g),i);g=Image.eval(g.resize((Z,Z),Image.BOX),lambda v:255 if v>=128 else 0);L=Image.new('RGBA',(Z,Z),f+(255,));I.paste(L,mask=g);return g
    platte(0,mi(c,dunkel,.72));a=platte(1.1,mi(c,dunkel,.28));from PIL import ImageChops
    b=ImageChops.multiply(a,ImageChops.offset(a,0,-1));h=ImageChops.subtract(a,ImageChops.offset(a,0,1));I.paste(Image.new('RGBA',(Z,Z),c+(255,)),mask=b);I.paste(Image.new('RGBA',(Z,Z),mi(c,(255,255,250),.35)+(255,)),mask=h)
    g=Image.new('L',(S,S));d=ImageDraw.Draw(g);d._image=g;globals()[n](d)
    if n=='sternwerk':g=g.resize((int(S*.8),)*2).copy();q=Image.new('L',(S,S));q.paste(g,(int(S*.1),int(S*.1)));g=q
    m=stufe(g);sch=ImageChops.multiply(ImageChops.offset(m,0,1),b)
    if n not in fr:I.paste(Image.new('RGBA',(Z,Z),mi(c,dunkel,.5)+(255,)),mask=sch)
    I.paste(Image.new('RGBA',(Z,Z),(mi(c,dunkel,.86) if n in fr else hell)+(255,)),mask=m);return I
if __name__=='__main__':
    for n in F:zeichen(n).save(f'out/firma_{n}.png')
    B=Image.new('RGB',(11*150,360),(33,38,46))
    for y0,f in((240,(102,115,92)),):B.paste(f,(0,y0,1650,360))
    for i,n in enumerate(F):
        a=Image.open(f'out/firma_{n}.png');g=a.resize((128,128),0);B.paste(g,(11+i*150,10),g);k=a.resize((16,16),Image.BOX).resize((48,48),0);B.paste(k,(51+i*150,160),k);B.paste(k,(20+i*150,276),k);B.paste(a,(90+i*150,285),a)
    B.save('out/zeichen.png')
