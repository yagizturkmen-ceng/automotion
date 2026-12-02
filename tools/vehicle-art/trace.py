import vtracer, subprocess, os, sys, numpy as np, glob
from PIL import Image, ImageFilter
import argparse
ap=argparse.ArgumentParser(); ap.add_argument('src', help='özgün PNG klasörü (Assets/Vehicles düzeninde)'); ap.add_argument('out', nargs='?', default='.')
A=ap.parse_args(); SRC=A.src; OUT=A.out
def clean(im):
    a=np.array(im).astype(float)
    al=a[...,3]
    # kenara yakın (alfa komşuluğunda boşluk olan) açık renkli/doygunluğu düşük pikselleri at: arka plan halesi
    mask=(al>0).astype(np.uint8)*255
    er=np.array(Image.fromarray(mask).filter(ImageFilter.MinFilter(5)))
    edge=(mask>0)&(er==0)
    rgb=a[...,:3]; mx=rgb.max(-1); mn=rgb.min(-1)
    halo=edge&(mx>200)&((mx-mn)<28)
    a[halo,3]=0
    return Image.fromarray(a.astype(np.uint8))
for f in sorted(glob.glob(f'{SRC}/*/*.png')):
    rel=os.path.relpath(f,SRC); name=os.path.basename(f)[:-4]
    im=clean(Image.open(f).convert('RGBA')); w,h=im.size
    up=f'/tmp/{name}_up.png'; im.resize((w*3,h*3),Image.LANCZOS).save(up)
    svg=f'{OUT}/svg/{name}.svg'; os.makedirs(f'{OUT}/svg',exist_ok=True)
    vtracer.Config(color_precision=8,layer_difference=5,filter_speckle=5,corner_threshold=60,length_threshold=4.0,splice_threshold=45,path_precision=1).convert_file(up,svg)
    # svg boyutunu orijinal piksel ölçüsüne indir (Figma'da 1:1 açılsın)
    s=open(svg).read()
    import re
    s=re.sub(r'<svg([^>]*?)width="\d+" height="\d+"',lambda m:f'<svg{m.group(1)}width="{w}" height="{h}" viewBox="0 0 {w*3} {h*3}"',s,count=1)
    open(svg,'w').write(s)
    os.makedirs(f'{OUT}/png/{os.path.dirname(rel)}',exist_ok=True)
    subprocess.run(['rsvg-convert','-w',str(w*2),'-h',str(h*2),svg,'-o',f'{OUT}/png/{rel}'],check=True)
    print(name,w,h,os.path.getsize(svg)//1024,'KB')
