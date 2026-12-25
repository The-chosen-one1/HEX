# blender -b -P maske.py -- <groesse> <samples> <name,name,...>
import bpy, bmesh, sys, math, os
import numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index("--")+1:]; SIZE=int(a[0]); SPP=int(a[1]); WANT=a[2].split(","); HERE=os.path.dirname(os.path.abspath(__file__))
S=1/512
def hexc(h): h=h.lstrip("#"); return tuple(((int(h[i:i+2],16)/255)/12.92 if int(h[i:i+2],16)/255<=.04045 else ((int(h[i:i+2],16)/255+.055)/1.055)**2.4) for i in (0,2,4))+(1,)
def depth(x,y): u=abs(x-512)/470; return 230*(1-u**1.7)-40*((y-430)/500)**2
M={}; EMIT=[]
def metal(name,col,rough,metallic=1.0,coat=0.0,noise=.12):
    m=bpy.data.materials.new(name); m.use_nodes=True; t=m.node_tree; b=t.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value=hexc(col); b.inputs["Metallic"].default_value=metallic; b.inputs["Roughness"].default_value=rough; b.inputs["Coat Weight"].default_value=coat; b.inputs["Coat Roughness"].default_value=.08
    tc=t.nodes.new("ShaderNodeTexCoord"); mp=t.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value=(3,3,60); mp.inputs["Rotation"].default_value=(0,.5,0); n=t.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value=6; n.inputs["Detail"].default_value=6
    r=t.nodes.new("ShaderNodeMapRange"); r.inputs["To Min"].default_value=max(.03,rough-noise); r.inputs["To Max"].default_value=rough+noise; t.links.new(tc.outputs["Object"],mp.inputs[0]); t.links.new(mp.outputs[0],n.inputs["Vector"]); t.links.new(n.outputs[0],r.inputs[0]); t.links.new(r.outputs[0],b.inputs["Roughness"]); M[name]=m; return m
def glow(name,stops,strength,axis=(1,0,-1)):
    m=bpy.data.materials.new(name); m.use_nodes=True; t=m.node_tree; t.nodes.clear(); o=t.nodes.new("ShaderNodeOutputMaterial"); e=t.nodes.new("ShaderNodeEmission"); e.inputs["Strength"].default_value=strength
    tc=t.nodes.new("ShaderNodeTexCoord"); d=t.nodes.new("ShaderNodeVectorMath"); d.operation="DOT_PRODUCT"; d.inputs[1].default_value=axis; mr=t.nodes.new("ShaderNodeMapRange"); mr.inputs["From Min"].default_value=-1.5; mr.inputs["From Max"].default_value=1.5; c=t.nodes.new("ShaderNodeValToRGB"); el=c.color_ramp.elements
    while len(el)<len(stops): el.new(.5)
    for i,(p,h) in enumerate(stops): el[i].position=p; el[i].color=hexc(h)
    t.links.new(tc.outputs["Object"],d.inputs[0]); t.links.new(d.outputs["Value"],mr.inputs[0]); t.links.new(mr.outputs[0],c.inputs[0]); t.links.new(c.outputs[0],e.inputs[0]); t.links.new(e.outputs[0],o.inputs[0]); M[name]=m; EMIT.append(name); return m
def glass(name,col):
    m=bpy.data.materials.new(name); m.use_nodes=True; b=m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value=hexc(col); b.inputs["Transmission Weight"].default_value=1; b.inputs["Roughness"].default_value=.04; b.inputs["IOR"].default_value=1.6; M[name]=m
def obj(name,bm,mat,bevel=0,seg=2,smooth=False):
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces); me=bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(o); me.materials.append(M[mat])
    if smooth:
        for p in me.polygons: p.use_smooth=True
    if bevel: b=o.modifiers.new("b","BEVEL"); b.width=bevel*S; b.segments=seg; b.limit_method="ANGLE"; b.angle_limit=.35; b.harden_normals=False
    return o
P3=lambda x,y,z: Vector(((x-512)*S,-z*S,-(y-512)*S))
# Platte: Vieleck in Logo-Koordinaten, liegt als ebene Flaeche auf der gewoelbten Maske
def plate(pts,mat,lift=0,thick=46,bevel=7,zs=None,crease=None,dep=depth):
    P=np.array(pts,float); z=np.array([dep(x,y) for x,y in pts]) if zs is None else np.array(zs,float); A=np.c_[P,np.ones(len(P))]; k,*_=np.linalg.lstsq(A,z,rcond=None); z=A@k+lift
    bm=bmesh.new()
    if crease:   # Grat: Spitzen in der Mitte hochgezogen
        cx,cy,h=crease; top=bm.verts.new(P3(cx,cy,float(np.dot(k,(cx,cy,1)))+lift+h)); f=[bm.verts.new(P3(x,y,q)) for (x,y),q in zip(pts,z)]; b=[bm.verts.new(P3(x,y,q-thick)) for (x,y),q in zip(pts,z)]; n=len(f)
        for i in range(n): bm.faces.new((f[i],f[(i+1)%n],top)); bm.faces.new((f[i],b[i],b[(i+1)%n],f[(i+1)%n]))
        bm.faces.new(b)
    else:
        f=[bm.verts.new(P3(x,y,q)) for (x,y),q in zip(pts,z)]; b=[bm.verts.new(P3(x,y,q-thick)) for (x,y),q in zip(pts,z)]; n=len(f); bm.faces.new(f); bm.faces.new(b)
        for i in range(n): bm.faces.new((f[i],b[i],b[(i+1)%n],f[(i+1)%n]))
    return obj("p",bm,mat,bevel)
mir=lambda pts:[(1024-x,y) for x,y in pts][::-1]
def both(pts,mat,**k):
    k2=dict(k)
    if k.get("crease"): c=k["crease"]; k2["crease"]=(1024-c[0],c[1],c[2])
    if k.get("zs"): k2["zs"]=k["zs"][::-1]
    return [plate(pts,mat,**k),plate(mir(pts),mat,**k2)]
# Horn / Zahn: Kegel entlang einer Linie, kantig
def horn(path,mat,sides=6,flat=1.0,rings=0,bevel=0,sub=5):
    pts=[]; n=len(path)
    for i in range(n-1):
        p0,p1,p2,p3=[np.array(path[max(0,min(n-1,j))],float) for j in (i-1,i,i+1,i+2)]
        for s in range(sub): t=s/sub; pts.append(.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t**3))
    pts.append(np.array(path[-1],float)); bm=bmesh.new(); prev=None; m=len(pts); last=None
    for i,q in enumerate(pts):
        d=pts[min(m-1,i+1)]-pts[max(0,i-1)]; T=Vector((d[0],-d[1],d[2])).normalized(); U=T.cross(Vector((0,0,1))); U.normalize(); W=U.cross(T); r=max(q[3],.8)*(1+(.12 if rings and i%2 else 0)); ring=[]
        for s in range(sides): an=2*math.pi*(s+.5)/sides; o=U*math.cos(an)*r+W*math.sin(an)*r*flat; ring.append(bm.verts.new(P3(q[0]+o.x,q[1]-o.y,q[2]+o.z)))
        if prev:
            for s in range(sides): bm.faces.new((prev[s],prev[(s+1)%sides],ring[(s+1)%sides],ring[s]))
        else: bm.faces.new(ring)
        prev=ring
    bm.faces.new(prev); return obj("h",bm,mat,bevel)
def horns(path,mat,**k): horn(path,mat,**k); horn([(1024-x,y,z,r) for x,y,z,r in path],mat,**k)
def offset(pts,d):
    n=len(pts); A=sum(pts[i][0]*pts[(i+1)%n][1]-pts[(i+1)%n][0]*pts[i][1] for i in range(n)); sg=1 if A>0 else -1; out=[]
    for i in range(n):
        p,q,t=np.array(pts[i-1],float),np.array(pts[i],float),np.array(pts[(i+1)%n],float); a=(q-p)/np.linalg.norm(q-p); b=(t-q)/np.linalg.norm(t-q); na=np.array((a[1],-a[0]))*sg; nb=np.array((b[1],-b[0]))*sg; m=na+nb; m/=max(np.dot(m,na),.35)
        out.append(tuple(q+m*d))
    return out
def back(pts,z,mat="neon",thick=20): return plate(pts,mat,zs=[z]*len(pts),thick=thick,bevel=0)

# ---------- die Maske (gleiche Formen wie das jetzige Logo) ----------
OUT=[(60,40),(270,150),(754,150),(964,40),(936,640),(800,860),(640,984),(384,984),(224,860),(88,640)]
KEY=[(330,206),(694,206),(646,388),(512,466),(378,388)]; BOLT=[(570,222),(438,346),(504,346),(456,446),(592,318),(526,318)]
EYE=[(158,384),(458,546),(424,616),(272,594),(192,506)]
def eyes(mat="auge",shape=EYE,sink=-34):
    n=len(shape); X=sum(p[0] for p in shape)/n+18; Y=sum(p[1] for p in shape)/n+6; both(shape,"iris" if mat=="auge" else mat,lift=sink,thick=14,bevel=0)
    both([(X+(x-X)*.66,Y+(y-Y)*.5) for x,y in shape],"kern",lift=sink+10,thick=8,bevel=0)
def core(m1="metall",m2="metall2",key=True,teeth=True,brow=True,rim=True,chin=True,eye=EYE,eyemat="auge",cheek=True):
    if rim: back([(x+(512-x)*.035,y+(512-y)*.03) for x,y in OUT],-150); rimp=[(60,40),(270,150),(276,176),(100,92),(124,632),(250,842),(396,956),(384,984),(224,860),(88,640)]; both(rimp,"rand",lift=0,thick=60,bevel=5); plate([(384,984),(640,984),(628,957),(396,957)],"rand",lift=0,thick=40,bevel=4)
    if brow: both([(108,108),(262,190),(314,204),(362,398),(474,464),(462,528),(146,358),(118,300)],m1,crease=(300,330,34),bevel=6)
    if key:
        plate(KEY,"taste",lift=36,thick=70,bevel=16); plate(BOLT,"blitz",lift=52,thick=18,bevel=2)
    plate([(512,486),(550,474),(564,544),(600,634),(566,694),(512,706),(458,694),(424,634),(460,544),(474,474)],m2,lift=16,thick=60,crease=(512,590,46),bevel=5)
    if cheek:
        both([(122,384),(148,380),(180,514),(262,612),(410,634),(446,698),(398,706),(338,692),(130,622)],m1,crease=(250,640,26),bevel=6)
        both([(134,640),(334,708),(386,722),(388,836),(396,938),(258,828)],m2,crease=(300,790,30),bevel=6)
    if teeth:
        plate([(396,706),(628,706),(628,850),(512,890),(396,850)],"schwarz",lift=-60,thick=30,bevel=0)
        both([(404,720),(454,714),(454,792),(434,828),(404,828)],"zahn",lift=-6,bevel=7,thick=40); plate([(470,714),(554,714),(554,818),(512,862),(470,818)],"zahn",lift=4,bevel=8,thick=50)
    if chin: plate([(404,846),(442,844),(466,834),(512,880),(558,834),(582,844),(620,846),(628,944),(396,944)],m1,lift=6,crease=(512,916,30),bevel=5)
    eyes(eyemat,eye)
def frame(k=1.0,cx=512,cy=512): global CAM; CAM=(k,cx,cy)
def V_maske(): core(); frame(1.08)
exec(open(os.path.join(HERE,"varianten.py"),encoding="utf-8").read()) if os.path.exists(os.path.join(HERE,"varianten.py")) else None

def scene():
    bpy.ops.wm.read_factory_settings(use_empty=True); M.clear(); EMIT.clear(); sc=bpy.context.scene; sc.render.engine="CYCLES"
    pr=bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type="OPTIX"; pr.get_devices()
    for d in pr.devices: d.use=d.type=="OPTIX"
    c=sc.cycles; c.device="GPU"; c.samples=SPP; c.use_denoising=True; c.denoiser="OPTIX"; c.max_bounces=8; c.sample_clamp_indirect=6; sc.render.film_transparent=True; sc.render.resolution_x=sc.render.resolution_y=SIZE; sc.render.image_settings.file_format="PNG"; sc.render.image_settings.color_mode="RGBA"; sc.render.image_settings.color_depth="16"
    sc.view_settings.view_transform="Standard"; sc.view_settings.look="None"
    metal("metall","#5A4E7A",.30); metal("metall2","#3A3054",.26); metal("taste","#15121C",.34,metallic=.6,coat=.6,noise=.05); metal("chrom","#A79FC6",.27,noise=.02); metal("lila","#7A1BFF",.24); metal("pink","#E0208C",.24); metal("gold","#F0A03A",.24,noise=.04); metal("matt","#08070B",.75,metallic=0,noise=.05); metal("schwarz","#0B0910",.3,metallic=.5,coat=.4)
    N=[(0,"#4B1BFF"),(.5,"#9A1BFF"),(.72,"#D81BE8"),(1,"#FF1F7D")]; glow("neon",N,1.25); glow("rand",N,.85); glow("zahn",[(0,"#C87BFF"),(1,"#FF9AD0")],1.0); glow("auge",[(0,"#E9C8FF"),(.4,"#F4E4FF"),(1,"#FFD0E6")],1.15); glow("iris",[(0,"#A43BFF"),(.5,"#C44BFF"),(1,"#FF4FB0")],1.25); glow("kern",[(0,"#F6E8FF"),(1,"#FFFFFF")],1.05); glow("blitz",[(0,"#D9A6FF"),(1,"#FFFFFF")],1.1); glow("heiss",[(0,"#FF1F7D"),(.6,"#FF6A3D"),(1,"#FFD08A")],1.4); glass("glas","#A24BFF")
    w=bpy.data.worlds.new("w"); sc.world=w; w.use_nodes=True; w.node_tree.nodes["Background"].inputs[0].default_value=hexc("#2A2140"); w.node_tree.nodes["Background"].inputs[1].default_value=.35
    def area(loc,size,power,col,look=(0,0,0)):
        l=bpy.data.lights.new("l","AREA"); l.shape="RECTANGLE"; l.size,l.size_y=size; l.energy=power; l.color=hexc(col)[:3]; o=bpy.data.objects.new("l",l); bpy.context.collection.objects.link(o); o.location=loc; o.rotation_euler=(Vector(look)-Vector(loc)).to_track_quat("-Z","Y").to_euler()
    area((-1.8,-3.2,3.0),(2.6,1.0),420,"#F1EAFF"); area((3.2,-1.6,1.0),(.6,3),260,"#FF4FA8"); area((-3.2,-1.2,-.4),(.6,3),260,"#6A3BFF"); area((.6,-3.6,-2.6),(3,.5),130,"#B58CFF"); area((1.4,-4,1.2),(.35,2.2),110,"#FFFFFF")
for n in WANT:
    scene(); CAM=(1.08,512,512); globals()["V_"+n](); sc=bpy.context.scene; k,kx,ky=CAM
    cam=bpy.data.cameras.new("c"); co=bpy.data.objects.new("c",cam); bpy.context.collection.objects.link(co); sc.camera=co; cam.lens=110; cam.sensor_width=36; dist=2*k*110/36; t=P3(kx,ky,0); co.location=(t.x,-dist-.2,t.z); co.rotation_euler=(math.pi/2,0,0)
    if os.environ.get("AUGEN"):
        # nur die Augen, weiss auf schwarz: damit faerbt die App sie live in der Farbe der Tastatur
        def flat(nm,v):
            m=bpy.data.materials.new(nm); m.use_nodes=True; t=m.node_tree; e=t.nodes.new("ShaderNodeEmission"); e.inputs[0].default_value=(v,v,v,1); t.links.new(e.outputs[0],t.nodes["Material Output"].inputs[0]); return m
        W,K=flat("w",1),flat("k",0)
        for o in bpy.data.objects:
            if o.type=="MESH": o.data.materials[0]=W if o.data.materials[0].name=="iris" else K
            if o.type=="LIGHT": o.hide_render=True
        sc.world.node_tree.nodes["Background"].inputs[1].default_value=0; sc.cycles.samples=32; sc.cycles.use_denoising=False; sc.cycles.max_bounces=0; sc.render.filepath=os.path.join(HERE,"out",n+"_iris.png"); bpy.ops.render.render(write_still=True); print("FERTIG",n); continue
    sc.render.filepath=os.path.join(HERE,"out",n+"_a.png"); bpy.ops.render.render(write_still=True)
    # zweites Bild: nur was leuchtet, fuer den Lichtschein
    blk=bpy.data.materials.new("blk"); blk.use_nodes=True; b=blk.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value=(0,0,0,1); b.inputs["Specular IOR Level"].default_value=0
    for o in bpy.data.objects:
        if o.type=="MESH" and o.data.materials[0].name not in EMIT: o.data.materials[0]=blk
        if o.type=="LIGHT": o.hide_render=True
    sc.world.node_tree.nodes["Background"].inputs[1].default_value=0; sc.cycles.samples=max(16,SPP//8); sc.cycles.max_bounces=0; sc.render.filepath=os.path.join(HERE,"out",n+"_g.png"); bpy.ops.render.render(write_still=True); print("FERTIG",n)
