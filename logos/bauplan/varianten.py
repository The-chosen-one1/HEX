FAR=lambda x,y: 90-60*abs(x-512)/600
def mitte(o): v=[p.co.x for p in o.data.vertices]; return sum(v)/len(v)
def V_oni():
    core(); H=[(226,176,110,84),(150,84,150,80),(62,-40,150,66),(20,-190,110,48),(66,-340,60,28),(160,-440,20,2)]; horns(H,"metall2",sides=8,sub=9,bevel=0)
    for t in (1,2,3):
        x,y,z,w=H[t]; x0,y0,z0,_=H[t-1]; x2,y2,z2,_=H[t+1]; d=((x2-x0)*.05,(y2-y0)*.05); horns([(x-d[0],y-d[1],z,w+3),(x+d[0],y+d[1],z,w+2)],"neon",sides=8,sub=1)
    horns([(372,900,240,30),(336,800,272,28),(352,650,280,2)],"chrom",sides=6); frame(1.46,512,290)
def V_ronin():
    core(); n=5
    for i in range(n):
        a0=math.radians(90+i*17+1.5); a1=math.radians(90+(i+1)*17-1.5); q=lambda a,r:(512+r*math.cos(a)*1.12,230-r*math.sin(a)); both([q(a0,150),q(a0,330),q(a1,330),q(a1,150)],"metall" if i%2 else "metall2",dep=lambda x,y:60,thick=60,bevel=6)
    back([(120,250),(200,40),(380,-90),(512,-110),(644,-90),(824,40),(904,250)],-40)
    horns([(470,150,250,30),(350,60,235,48),(190,-70,200,50),(110,-240,170,34),(150,-400,150,2)],"chrom",sides=4,flat=.35,sub=6); plate([(512,60),(566,120),(512,196),(458,120)],"blitz",zs=[290]*4,bevel=4)
    for i in range(3): y=420+i*150; w=70+i*36; both([(70+i*14,y),(-w,y-44),(-w-26,y+76),(84+i*22,y+118)],"metall2" if i%2 else "lila",dep=lambda x,y:-40,thick=36,bevel=7); both([(70+i*14,y+118),(-w-10,y+76),(-w-10,y+92),(74+i*22,y+134)],"neon",dep=lambda x,y:-60,thick=20,bevel=0)
    frame(1.56,512,290)
def V_fenrir():
    core(key=False,teeth=False,chin=False,rim=False); back([(190,150),(834,150),(960,300),(940,640),(800,860),(640,1000),(384,1000),(224,860),(84,640),(64,300)],-150)
    both([(60,330),(24,40),(70,-300),(238,-90),(352,150),(268,190),(112,110)],"metall",dep=lambda x,y:20,crease=(170,0,60),thick=80); both([(108,60),(100,-170),(210,-30),(280,120),(250,140)],"neon",dep=lambda x,y:106,thick=20,bevel=0)
    plate([(362,150),(512,60),(662,150),(700,206),(640,400),(512,480),(384,400),(324,206)],"metall",lift=20,crease=(512,270,80),bevel=6)
    for p in ([(96,330),(-110,520),(116,560)],[(104,566),(-80,800),(170,740)],[(160,752),(40,990),(280,870)]): both(p,"metall2",dep=lambda x,y:0,crease=(p[0][0]*.4+p[1][0]*.25+p[2][0]*.35,p[0][1]*.35+p[1][1]*.3+p[2][1]*.35,40),thick=50)
    plate([(376,700),(648,700),(640,900),(560,1010),(464,1010),(384,900)],"schwarz",zs=[60]*6,thick=20,bevel=0)
    plate([(430,628),(594,628),(610,662),(560,716),(512,736),(464,716),(414,662)],"schwarz",zs=[350]*7,thick=90,bevel=18)
    both([(398,690),(456,722),(504,752),(504,800),(452,822),(372,790)],"metall",lift=70,crease=(430,760,34),bevel=6)
    both([(372,800),(330,890),(440,1050),(512,1070),(512,1010),(456,990),(400,900)],"metall2",lift=30,bevel=6)
    horns([(408,800,262,28),(400,860,268,22),(420,940,255,2)],"chrom"); horns([(470,806,280,15),(470,836,280,11),(476,866,276,1)],"chrom"); horns([(446,1000,230,22),(440,950,240,17),(452,890,240,2)],"chrom")
    frame(1.44,512,390)
def V_reaper():
    core("chrom","metall2",key=False,rim=False,teeth=False); back([(x+(512-x)*.06,y+(512-y)*.05) for x,y in OUT],-150,"heiss")
    plate([(330,190),(694,190),(660,360),(512,470),(364,360)],"chrom",lift=20,crease=(512,300,40),bevel=6)
    for i in range(5): x=404+i*44; plate([(x,716),(x+38,716),(x+38,800+(26 if i in(1,3) else 0)+(40 if i==2 else 0)),(x+19,826+(26 if i in(1,3) else 0)+(40 if i==2 else 0)),(x,800+(26 if i in(1,3) else 0)+(40 if i==2 else 0))],"chrom",lift=4,bevel=8)
    h=lambda x,y:210-.35*abs(y-300)*.4
    both([(512,-300),(330,-170),(120,60),(200,130),(360,20),(512,-60)],"schwarz",dep=h,crease=(300,-40,60),bevel=8); back([(512,-240),(300,-110),(130,80),(0,330),(-20,620),(90,980),(934,980),(1044,620),(1024,330),(894,80),(724,-110)],-190,"matt"); both([(112,72),(-30,330),(-60,600),(50,620),(80,350),(190,146)],"metall2",dep=lambda x,y:120,crease=(50,350,60),bevel=8); both([(-60,616),(-90,880),(-190,1130),(40,1050),(110,1190),(250,1040),(420,1130),(300,930),(140,820),(50,636)],"schwarz",dep=lambda x,y:90,crease=(70,930,60),bevel=8)
    both([(200,136),(362,28),(512,-52),(512,-24),(372,52),(216,160)],"heiss",dep=lambda x,y:150,thick=16,bevel=0); both([(84,356),(196,152),(214,166),(108,362),(78,622),(52,620)],"heiss",dep=lambda x,y:70,thick=16,bevel=0); frame(1.62,512,440)
def V_valkyr():
    core(); ox,oy=230,840
    for i,(a,L,w) in enumerate(((111,1090,8.5),(121,1060,9),(132,960,10),(145,820,11),(160,640,12))):
        q=lambda r,d:(ox+r*math.cos(math.radians(a+d)),oy-r*math.sin(math.radians(a+d))); both([q(120,-w*.5),q(L*.84,-w*.56),q(L,-w*.2),q(L*.86,w*.44),q(120,w*.4)],"lila" if i%2 else "metall",dep=lambda x,y:-60+.12*(x-100)-i*6,thick=50,crease=(*q(L*.6,0),44),bevel=6)
        both([q(110,-w*.5),q(L*.8,-w*.62),q(L*.8,w*.6),q(110,w*.5)],"neon",dep=lambda x,y:-150,thick=16,bevel=0)
    frame(1.98,512,440)
def V_eclipse():
    core(); disc=lambda R,x,y,z,m:plate([(x+R*math.cos(2*math.pi*i/160),y+R*math.sin(2*math.pi*i/160)) for i in range(160)],m,zs=[z]*160,thick=10,bevel=0)
    disc(706,512,512,-300,"neon"); disc(690,498,490,-270,"matt"); ring=lambda R,r,m,z:(bpy.ops.mesh.primitive_torus_add(major_radius=R*S,minor_radius=r*S,major_segments=160,minor_segments=6,location=P3(512,512,z),rotation=(math.pi/2,0,0)),bpy.context.object.data.materials.append(M[m]))
    ring(640,20,"metall",-230); ring(604,5,"neon",-230)
    for i in range(4):
        a=math.pi/2*i; p=lambda rr,da:(512+rr*math.sin(a+da),512-rr*math.cos(a+da)); plate([p(600,0),p(690,-.085),p(900,0),p(690,.085)],"metall",zs=[-190]*4,thick=40,crease=(*p(700,0),40),bevel=4)
    frame(1.72,512,512)
def V_kaiser():
    core(); g=lambda x,y:200-110*((x-512)/470)**2
    plate([(512,-400),(596,-120),(606,96),(418,96),(428,-120)],"gold",lift=70,dep=g,crease=(512,-40,50),bevel=6)
    both([(298,-260),(398,-90),(400,100),(256,126),(256,-60)],"gold",lift=50,dep=g,crease=(322,0,46),bevel=6); both([(70,-190),(236,-40),(238,130),(150,120),(100,60)],"gold",lift=20,dep=g,crease=(170,40,40),bevel=6)
    both([(104,120),(256,152),(506,122),(506,196),(262,214),(116,150)],"gold",lift=84,dep=g,bevel=8)
    for x,y in ((512,0),(330,30),(694,30)): plate([(x,y-54),(x+32,y),(x,y+54),(x-32,y)],"neon",zs=[330 if x==512 else 290]*4,thick=30,bevel=6)
    frame(1.44,512,300)
def V_volt():
    core(key=True); 
    for o in list(bpy.data.objects):
        if o.type!="MESH": continue
        c=mitte(o)
        if o.data.materials[0].name=="blitz": bpy.data.objects.remove(o); continue
        if c<-.02: o.location.x-=.12; o.location.z+=.10; o.rotation_euler[1]=-.05
        elif c>.02: o.location.x+=.12; o.location.z-=.10; o.rotation_euler[1]=-.05
        else: bpy.data.objects.remove(o)
    B=[(670,-200),(330,470),(500,470),(350,1190),(724,380),(552,380),(800,-200)]; plate(offset(B,34),"metall2",zs=[250]*7,thick=90,bevel=12); plate(offset(B,8),"iris",zs=[262]*7,thick=30,bevel=0); plate(offset(B,-12),"kern",zs=[272]*7,thick=20,bevel=0); frame(1.56,540,495)
def V_ravage():
    core(rim=True); cut=[]
    for i,(x0,x1) in enumerate(((560,210),(740,390),(920,570))):
        y0,y1=(-40,900) if i==0 else (0,1010) if i==1 else (110,960); pts=[]
        for t,wd in ((0,2),(.2,20),(.5,31),(.8,21),(1,2)): bow=46*math.sin(math.pi*t); pts.append((x0+(x1-x0)*t+bow,y0+(y1-y0)*t,wd))
        poly=[(x-w,y-w*.3) for x,y,w in pts]+[(x+w,y+w*.3) for x,y,w in pts[::-1]]; c=plate(poly,"heiss",zs=[700]*10,thick=1000,bevel=0); c.hide_render=True; c.display_type="WIRE"; cut.append(c); plate([(x-w*1.3,y) for x,y,w in pts]+[(x+w*1.3,y) for x,y,w in pts[::-1]],"heiss",zs=[-40]*10,thick=16,bevel=0).name="keep"; plate([(x-w*.45,y+(500-y)*.12) for x,y,w in pts]+[(x+w*.45,y+(500-y)*.12) for x,y,w in pts[::-1]],"kern",zs=[-24]*10,thick=8,bevel=0).name="keep"
    for o in [o for o in bpy.data.objects if o.type=="MESH" and o not in cut and not o.name.startswith("keep")]:
        for c in cut: m=o.modifiers.new("c","BOOLEAN"); m.object=c; m.operation="DIFFERENCE"; m.solver="EXACT"
        if "b" in o.modifiers: o.modifiers.move(o.modifiers.find("b"),len(o.modifiers)-1)
    frame(1.12,512,500)
def V_hex():
    core("lila","metall"); 
    for o in list(bpy.data.objects):
        if o.type=="MESH" and o.data.materials[0].name=="blitz": bpy.data.objects.remove(o)
    for p in ([(462,234),(492,234),(470,410),(440,410)],[(544,234),(574,234),(552,410),(522,410)],[(420,276),(604,276),(600,304),(416,304)],[(412,340),(596,340),(592,368),(408,368)]): plate(p,"blitz",lift=52,thick=18,bevel=2)
    q=lambda r,a:(512+r*math.sin(math.radians(a)),512-r*math.cos(math.radians(a)))
    for i in range(6): a=i*60; plate([q(820,a+2.2),q(820,a+57.8),q(670,a+57.2),q(670,a+2.8)],"metall2" if i%2 else "metall",zs=[-60]*4,thick=90,bevel=14)
    for R0,R1,z in ((662,640,-80),(850,832,-100)):
        for i in range(6): a=i*60; plate([q(R0,a),q(R0,a+60),q(R1,a+60),q(R1,a)],"neon",zs=[z]*4,thick=16,bevel=0)
    back([q(800,i*60) for i in range(6)],-190,"matt"); frame(1.72,512,512)
