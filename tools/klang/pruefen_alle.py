import sys, numpy as np, soundfile as sf, lib, json, os
from scipy import signal
from multiprocessing import Pool
Z={'tag':(24,-27),'nacht':(24,-28),'mine':(8,-23),'band':(8,-29),'kraftwerk':(8,-22),'windrad':(8,-25),'leitung':(8,-30),'stadt':(24,-27),'hacke':(8,-22),'bauen_1':((.3,.8),-19),'bauen_2':((.3,.8),-19),'bauen_3':((.3,.8),-19),'abreissen':((.5,1),-20),'geht_nicht':((.15,.35),-23),'klick':((.03,.12),-26),'vertrag':((1,2.2),-19),'stufe':((1.5,3),-18),'forschung':((1.5,2.5),-19),'strom_weg':((2,3.5),-18),'strom_da':((2,3),-18)}
def env(m,w=.01): k=int(48000*w); return np.sqrt(np.convolve(m**2,np.ones(k)/k,'same'))[::240]
def one(a):
    d,k=a; x,sr=sf.read(f'{d}/{k}.wav'); m=x.mean(1) if x.ndim>1 else x; L,T=Z[k]; loop=not isinstance(L,tuple); msg=[]
    dur=len(m)/sr; ok=abs(dur-L)<1e-3 if loop else L[0]-.05<=dur<=L[1]*1.35
    if not ok: msg.append(f'Länge {dur:.2f}')
    l=lib.lufs(x,True) if loop else lib.loud(x)
    if abs(l-T)>1: msg.append(f'Lautheit {l:.1f} statt {T}')
    pk=20*np.log10(np.abs(x).max()); 
    if pk>-1: msg.append(f'Spitze {pk:.1f}')
    if loop:
        y=np.concatenate([m[-4800:],m[:4800]]); hf=signal.sosfiltfilt(signal.butter(4,6000,'high',fs=sr,output='sos'),y); e=np.abs(hf); r=e[4790:4811].max()/(np.percentile(e,99.5)+1e-9)
        if r>2.5: msg.append(f'Naht {r:.1f}')
    else:
        e=env(m,.002); s=np.argmax(e>.05*e.max())*5
        if s>15: msg.append(f'Stille vorn {s} ms')
    f,P=signal.welch(m,sr,nperseg=16384 if len(m)>32768 else 4096); D=10*np.log10(P+1e-18); med=signal.medfilt(D,101); j=[(int(f[i]),int(D[i]-med[i])) for i in np.argsort(-(D-med)) if f[i]>1500 and D[i]>D.max()-45][:2]
    if j and j[0][1]>20 and loop: msg.append(f'Linie {j[0]}')
    A=f[:]; w=(12194**2*A**4)/((A**2+20.6**2)*np.sqrt((A**2+107.7**2)*(A**2+737.9**2))*(A**2+12194**2)); W=P*w**2; sh=W[(f>2000)&(f<5000)].sum()/W.sum()*100
    if sh>15: msg.append(f'scharf {sh:.0f}%')
    fl=np.exp(np.mean(np.log(P[(f>100)&(f<4000)]+1e-18)))/np.mean(P[(f>100)&(f<4000)])
    extra=''
    if k in('mine','hacke','windrad'):
        if k=='windrad':
            e=env(m,.15); n=len(e); pks=[]
            for c in (.3,2.3,4.3,6.3):
                i=int(c*200); seg=np.take(e,range(i-150,i+150),mode='wrap'); pks.append(round((np.argmax(seg)-150)*5))
            extra=f'Gipfel-Abweichung ms {pks}, Hub {20*np.log10(e.max()/e.min()):.0f} dB'
        else:
            h=signal.sosfiltfilt(signal.butter(2,300,'high',fs=sr,output='sos'),m); e=env(h,.004); o=np.maximum(0,np.diff(20*np.log10(e+1e-4),prepend=0)); T0=[.1+.4*q for q in range(20)] if k=='hacke' else [q*2/3 for q in range(12)]
            dev=[]; 
            for c in T0: i=int(c*200); seg=np.take(o,range(i-16,i+17),mode='wrap'); dev.append((np.argmax(seg)-16)*5)
            extra=f'Einsatz-Abweichung ms {dev}'
    return d,k,f'{d:10s}{k:11s}{dur:6.2f}s {l:6.1f} LU pk{pk:5.1f} scharf{sh:4.0f}% rauschig {fl:.2f} {extra}  '+('!! '+'; '.join(msg) if msg else 'ok')
if __name__=='__main__':
    with Pool(4) as p:
        for d,k,s in p.imap(one,[(d,k) for d in sys.argv[1:] or ['werkstatt','klingend','pixel'] for k in Z]): print(s)
