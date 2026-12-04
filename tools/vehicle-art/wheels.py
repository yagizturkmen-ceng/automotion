import cv2, numpy as np, json, re, subprocess
from PIL import Image, ImageDraw
import sys, os
# başlangıç tahmini için mevcut WheelSpec değerleri (yol argüman olarak verilebilir)
src=open(sys.argv[1] if len(sys.argv)>1 else os.path.join(os.path.dirname(__file__),'..','..','src','AutoMotion','Models','VehicleVisuals.cs'),encoding='utf-8-sig').read()
specs={}
for m in re.finditer(r'Register\("(\w+)", "(\w+)", "[^"]*", [\d.]+ / [\d.]+,[^\n]*\n\s*(new WheelSpec[^;]*)\);',src):
    specs[f"{m.group(1)}_{m.group(2)}"]=[tuple(map(float,w)) for w in re.findall(r'WheelSpec\(([\d.]+), ([\d.]+), ([\d.]+)\)',m.group(3))]
for m in re.finditer(r'Register\("(\w+)", "/Assets/Vehicles/trailer/trailer_\w+\.png", [\d.]+ / [\d.]+,[^\n]*\n\s*(.*?)\)(?:, hitchOnRight: true)?;',src):
    specs[f"trailer_{m.group(1)}"]=[tuple(map(float,w)) for w in re.findall(r'WheelSpec\(([\d.]+), ([\d.]+), ([\d.]+)\)',m.group(2))]
res={}
for key,ws in specs.items():
    t=key.split('_')[0]
    im=Image.open(f'png/{t}/{key}.png').convert('RGBA'); W,H=im.size
    a=np.array(im); g=cv2.cvtColor(a[...,:3],cv2.COLOR_RGB2GRAY); g[a[...,3]<40]=255
    g=cv2.GaussianBlur(g,(5,5),1.5)
    out=[]
    for cx,cy,r in ws:
        X,Y,R=cx*W,cy*H,r*H
        best=None
        for p2 in (40,30,22,16):
            c=cv2.HoughCircles(g,cv2.HOUGH_GRADIENT,dp=1,minDist=R*0.5,param1=90,param2=p2,minRadius=int(R*0.8),maxRadius=int(R*1.25))
            if c is None: continue
            for x,y,rr in c[0]:
                d=np.hypot(x-X,y-Y)
                if d<R*0.35:
                    sc=d+abs(rr-R)*0.5
                    if best is None or sc<best[0]: best=(sc,x,y,rr)
            if best: break
        out.append((best[1],best[2],best[3]) if best else (X,Y,R))
    # aynı aks çifti: ortak yarıçap ve ortak zemin (traktör hariç)
    if t!='tractor':
        rm=float(np.mean([o[2] for o in out])); gnd=float(np.mean([o[1]+o[2] for o in out]))
        out=[(x,gnd-rm,rm) for x,y,_ in out]
    res[key]=[[round(float(x)/W,4),round(float(y)/H,4),round(float(rr)/H,4)] for x,y,rr in out]
    d=ImageDraw.Draw(im)
    for x,y,rr in out: d.ellipse([x-rr,y-rr,x+rr,y+rr],outline=(255,0,255,255),width=3)
    im.save(f'/tmp/w_{key}.png')
json.dump(res,open('wheels.json','w'),indent=1)
for k in res: print(k,specs[k],'->',res[k])
