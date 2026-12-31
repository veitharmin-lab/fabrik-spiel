# Kachelbares Rauschen fuer gelaende.gdshader, 512 x 512. R grob, G fein, B Risse (0 = Riss), A Ton je Gesteinsscholle
import numpy as np
from PIL import Image
N=512;rg=np.random.default_rng(11)
def vn(f):
    g=rg.random((f,f));c=np.arange(N)*f/N;i=c.astype(int);t=c-i;t=t*t*(3-2*t);j=(i+1)%f
    a=g[np.ix_(i,i)]*(1-t)+g[np.ix_(i,j)]*t;b=g[np.ix_(j,i)]*(1-t)+g[np.ix_(j,j)]*t;return a*(1-t[:,None])+b*t[:,None]
def fbm(f,o):
    s=0;w=.5;W=0
    for k in range(o):s=s+w*vn(f<<k);W+=w;w*=.5
    s=s/W;r=s.ravel().argsort().argsort().reshape(N,N)/(N*N-1);return r # gleichverteilt
R=fbm(8,4);G=fbm(40,3)
yy,xx=np.mgrid[0:N,0:N]
def schollen(z,sx,sy,verzug,seed):
    # Voronoi: Abstand zur Kante und schraeg beleuchtete Flaeche je Scholle
    r=np.random.default_rng(seed);P=r.random((z,2))*N;hell=r.random(z);w=r.random(z)*6.283
    wx=(vn(20)-.5)*verzug;wy=(vn(20)-.5)*verzug;d1=np.full((N,N),1e9);d2=d1.copy();T=np.zeros((N,N))
    for i,(px,py) in enumerate(P):
        dx=(xx+wx-px+N/2)%N-N/2;dy=(yy+wy-py+N/2)%N-N/2;d=np.hypot(dx*sx,dy*sy);n=d<d1
        d2=np.where(n,d1,np.minimum(d2,d));T=np.where(n,hell[i]+(np.cos(w[i])*dx*sx+np.sin(w[i])*dy*sy)*.022,T);d1=np.where(n,d,d1)
    return d2-d1,T
e1,t1=schollen(230,.62,1.3,30,5);e2,t2=schollen(1300,.75,1.25,12,6)
bruch=vn(12) # Risse laufen nicht ueberall durch
B=np.minimum(np.clip(e1/7,0,1)+np.clip(bruch-.62,0,1)*2,np.clip(e2/5,0,1)+np.clip(bruch-.30,0,1)*3);B=np.clip(B,0,1)
A=.62*t1+.38*t2;A=np.clip((A-A.mean())/A.std()*.22+.5,0,1)
Image.fromarray((np.dstack([R,G,B,A])*255).astype(np.uint8),'RGBA').save('rauschen.png')
