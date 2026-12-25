import sys; from PIL import Image
import glob,os
names=sys.argv[2].split(','); ds=sys.argv[3].split(',') if len(sys.argv)>3 else ['werkstatt','klingend','pixel']
W=[[Image.open(f'{d}/bild_{n}.png') for d in ds] for n in names]; w,h=W[0][0].size; o=Image.new('RGB',(w*len(ds),h*len(names)))
for j,r in enumerate(W):
    for i,im in enumerate(r): o.paste(im.convert('RGB').resize((w,h)),(i*w,j*h))
o.save(sys.argv[1])
