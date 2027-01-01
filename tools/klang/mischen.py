import sys, numpy as np, soundfile as sf, lib
from scipy import signal
G={'tag':[(0,0,1.25)],'mine':[(-.55,0,.5),(-.38,2,.38),(-.5,10/3,.38)],'band':[(-.35,0,.8)],'kraftwerk':[(-.1,0,.65)],'windrad':[(.12,0,.8)],'leitung':[(.25,0,1.3)],'stadt':[(.35,0,1.4)],'hacke':[(-.6,0,.55)]}
for a in sys.argv[1:]:
    if '=' in a: k,v=a.split('='); G[k]=[(p,o,g*float(v)) for p,o,g in G[k]]
def lay(d,k):
    x,_=sf.read(f'{d}/{k}.wav'); x=x if x.ndim>1 else np.stack([x,x],1); x=np.concatenate([x]*(24*48000//len(x))); y=np.zeros_like(x)
    for p,o,g in G[k]: s=np.roll(x,-int(o*48000),0); a=(p+1)*np.pi/4; y+=g*s*np.array([np.cos(a),np.sin(a)])*(1 if k in('tag','stadt') else 1)
    return y
edges=[100,200,300,400,510,630,770,920,1080,1270,1480,1720,2000,2320,2700,3150,3700,4400,5300,6400,7700]
def bands(m):
    f,t,Z=signal.stft(m,48000,nperseg=2048,noverlap=1024); P=np.abs(Z)**2; return np.array([P[(f>=a)&(f<b)].sum(0) for a,b in zip(edges,edges[1:])])
for d in ['werkstatt','klingend','pixel']:
    L={k:lay(d,k) for k in G}; M=sum(L.values()); print(f'{d}: Summe {lib.lufs(M,True):.1f} LUFS, Spitze {20*np.log10(np.abs(M).max()):.1f} dB'); B={k:bands(v.mean(1)) for k,v in L.items()}; T=sum(B.values())
    P=signal.welch(M.mean(1),48000,nperseg=8192); print('  Bässe <300 Hz Anteil roh %.0f%%'%(P[1][P[0]<300].sum()/P[1].sum()*100))
    for k in G:
        r=10*np.log10(B[k]/(T-B[k]+1e-14)+1e-9); aud=(r>-4)&(10*np.log10(B[k]+1e-14)>-85); print(f'   {k:10s} {lib.lufs(L[k],True):6.1f} LUFS  hörbar in {100*(aud.sum(0)>=1).mean():3.0f}% der Zeit, vorn in {100*((r>3).sum(0)>=2).mean():3.0f}%')
