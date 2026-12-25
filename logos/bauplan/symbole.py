import io,struct
from PIL import Image,ImageFilter,ImageEnhance,ImageChops
N="maske volt kaiser ravage oni reaper valkyr hex".split()
def small(im,s):
    # vormultipliziert verkleinern, sonst gibt es dunkle Raender
    return im.convert("RGBa").resize((s,s),Image.LANCZOS if s>=32 else Image.BOX).convert("RGBA")
for k in N:
    im=Image.open(f"out/{k}.png").convert("RGBA"); ir=Image.open(f"out/{k}_iris.png").convert("RGB").convert("L"); sol=Image.open(f"out/{k}_a.png").convert("RGBA").getchannel("A").point(lambda v:255 if v>128 else 0)
    b=sol.getbbox(); w=int(max(b[2]-b[0],b[3]-b[1])*1.05); x,y=(b[0]+b[2])//2-w//2,(b[1]+b[3])//2-w//2
    cut=lambda i:i.transform((w,w),Image.AFFINE,(1,0,x,0,1,y)); big=cut(im); m=cut(ir).resize((256,256),Image.LANCZOS)
    mi=Image.open(f"mini/{k}.png"); out=[]
    for s in (16,20,24,32,40,48,64,128,256):
        if s<32: f=small(mi,s)
        else:
            f=small(big,s)
            if s<=64: r,g,b_,a=f.split(); c=ImageEnhance.Brightness(Image.merge("RGB",(r,g,b_)).filter(ImageFilter.UnsharpMask(.8,70,0))).enhance(1.12); f=Image.merge("RGBA",(*c.split(),a))
        o=io.BytesIO(); f.save(o,"PNG",optimize=True); out.append((s,o.getvalue()))
    off=6+16*len(out); h=struct.pack("<HHH",0,1,len(out)); d=b""
    for s,p in out: h+=struct.pack("<BBBBHHII",s%256,s%256,0,0,1,32,len(p),off+len(d)); d+=p
    open(f"ico/logo-{k}.ico","wb").write(h+d); z=Image.new("RGBA",(256,256),(255,255,255,0)); z.putalpha(m); z.quantize(64).save(f"ico/augen-{k}.png",optimize=True); print(k,len(h+d))
W=Image.new("RGB",(1900,1180),(28,28,30)); W.paste((240,240,242),(950,0,1900,1180))
for i,k in enumerate(N):
    ic=Image.open(f"ico/logo-{k}.ico")
    for side in (0,1):
        X=10+side*950; Y=i*146+6
        for s,z in ((16,8),(24,5),(32,4),(48,2),(16,1),(24,1),(32,1),(40,1)):
            f=ic.ico.getimage((s,s)).convert("RGBA"); f=f.resize((s*z,s*z),0); W.paste(f,(X,Y),f); X+=f.width+12
W.save("ico/probe.png")
