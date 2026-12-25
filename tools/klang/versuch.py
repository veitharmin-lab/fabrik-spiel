import sys,os; sys.path.insert(0,'.'); sys.path.insert(0,'werkstatt')
import numpy as np, lib, ohr, soundfile as sf
import importlib.util
def mod(d):
    sp=importlib.util.spec_from_file_location(d,f'{d}/machen.py'); m=importlib.util.module_from_spec(sp); sys.path.insert(0,d); sp.loader.exec_module(m); return m
def hoer(x,name=''):
    x=x/np.abs(x).max()*.3; x=np.concatenate([x,np.zeros((max(0,48000-len(x)),)+x.shape[1:])]); f='/tmp/_v%d.wav'%os.getpid(); sf.write(f,x,48000); r=ohr.measure(f); print(f"{name:22s}",{k:v for k,v in list(r['klingt_wie'].items())[:5]},'|',{k:v for k,v in list(r['staerkste_stelle'].items())[:5]})
