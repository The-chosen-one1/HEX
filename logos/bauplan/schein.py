import sys,cv2,numpy as np
# Bild + Lichtschein, durchsichtiger Hintergrund bleibt
for n in sys.argv[2].split(","):
    a=cv2.imread(f"out/{n}_a.png",-1).astype(np.float32)/65535; g=cv2.imread(f"out/{n}_g.png",-1).astype(np.float32)/65535; s=a.shape[0]; e=(g[...,:3]*g[...,3:])**2.2
    b=sum(w*cv2.GaussianBlur(e,(0,0),s*r) for r,w in ((.006,.35),(.02,.38),(.055,.42)))*float(sys.argv[1]); x=np.minimum(np.arange(s),np.arange(s)[::-1])/(s*.13); f=np.clip(x,0,1); f=f*f*(3-2*f); b*=np.minimum.outer(f,f)[...,None]; rgb=(a[...,:3]*1.0)**2.2*a[...,3:]+b; al=np.clip(np.maximum(a[...,3],np.clip(b.max(2)**(1/2.2)*1.0,0,1)),1e-4,1)
    out=np.clip(np.clip(rgb,0,1)**(1/2.2)/al[...,None],0,1); cv2.imwrite(f"out/{n}.png",(np.dstack([out,al])*255+.5).astype(np.uint8))
    bg=np.array([20,18,18],np.float32)/255; o=out*al[...,None]+bg*(1-al[...,None]); cv2.imwrite(f"out/{n}_v.png",(o*255).astype(np.uint8))
