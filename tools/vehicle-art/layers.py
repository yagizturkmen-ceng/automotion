import json, os, numpy as np
from PIL import Image, ImageDraw, ImageFilter
J=json.load(open('wheels.json'))
C=135; U=112.5
FG={  # (araç, tekerlek): kırpma pikseli cinsinden ön plan çokgenleri (merkez 135, R=112.5)
 ('motorcycle_sport',1):[[(0,95),(60,30),(115,15),(170,25),(175,60),(150,135),(105,150),(45,150),(0,120)]],
 ('motorcycle_race',1):[[(0,40),(60,30),(140,25),(165,20),(185,40),(180,80),(140,120),(110,150),(40,150),(0,120)]],
 ('motorcycle_race',0):[[(55,25),(170,15),(165,60),(150,140),(115,150),(100,110),(60,70)]],
 ('motorcycle_sport',0):[[(140,30),(175,20),(185,60),(160,140),(130,140),(140,90)],[(120,0),(270,0),(270,40),(200,45),(160,30)]],
 ('tractor_farm',1):[[(0,0),(270,0),(270,60),(200,40),(135,32),(70,40),(0,62)]],
}
os.makedirs('final',exist_ok=True)
for key,ws in J.items():
    t=key.split('_')[0]; os.makedirs(f'final/{t}',exist_ok=True)
    im=Image.open(f'png/{t}/{key}.png').convert('RGBA'); W,H=im.size
    im.save(f'final/{t}/{key}.png')
    fgmask=Image.new('L',(W,H),0); dfg=ImageDraw.Draw(fgmask)
    for i,(cx,cy,r) in enumerate(ws):
        X,Y,R=cx*W,cy*H,r*H
        polys=FG.get((key,i),[])
        for p in polys:
            dfg.polygon([(X+(x-C)/U*R,Y+(y-C)/U*R) for x,y in p],fill=255)
        # tekerlek görseli: 2R kare, daire maskeli; ön plan altında kalanlar radyal medyanla doldurulur
        n=int(round(2*R)); x0,y0=int(round(X-R)),int(round(Y-R))
        crop=np.array(im.crop((x0,y0,x0+n,y0+n))).astype(float)
        yy,xx=np.mgrid[0:n,0:n]; cxl,cyl=X-x0,Y-y0
        rad=np.hypot(xx+0.5-cxl,yy+0.5-cyl)
        fm=np.array(fgmask.crop((x0,y0,x0+n,y0+n)))>0
        if fm.any():
            fm=np.array(Image.fromarray((fm*255).astype(np.uint8)).filter(ImageFilter.MaxFilter(5)))>0
            ang=np.arctan2(yy+0.5-cyl,xx+0.5-cxl)
            rb=np.clip(rad.astype(int),0,n)
            for rv in np.unique(rb[fm]):
                ring=(rb==rv)
                good=ring&~fm
                if good.sum()<3: good=(abs(rb-rv)<=2)&~fm
                if good.sum()==0: continue
                med=np.median(crop[good],axis=0)
                crop[ring&fm]=med
        alpha=np.clip(R+0.5-rad,0,1)
        crop[...,3]=np.where(alpha>0,np.maximum(crop[...,3],255*(rad<R*0.97)),0)*alpha
        Image.fromarray(crop.astype(np.uint8)).save(f'final/{t}/{key}_w{i}.png')
    if np.array(fgmask).any():
        m=fgmask.filter(ImageFilter.GaussianBlur(0.8))
        fg=im.copy(); a=np.array(fg); a[...,3]=(a[...,3].astype(float)*np.array(m)/255).astype(np.uint8)
        Image.fromarray(a).save(f'final/{t}/{key}_fg.png')
print(sorted(os.listdir('final/motorcycle')))
