import html,subprocess,os
from PIL import Image
T=[("hex","HEX","Jede Farbe auf deiner Tastatur ist ein Hex-Code. Auf Englisch heißt Hex auch Fluch."),("oni","ONI","Der japanische Dämon. Genau das ist deine Maske schon immer gewesen."),
("ronin","RONIN","Samurai ohne Herrn. Deine App läuft ohne ASUS."),("reaper","REAPER","Der Sensenmann. Dunkel, mit Glut unter der Kapuze."),
("fenrir","FENRIR","Der Riesenwolf aus der nordischen Sage. Der wildeste von allen."),("kaiser","KAISER","Kurz, deutsch, größenwahnsinnig."),
("eclipse","ECLIPSE","Sonnenfinsternis: schwarze Taste, Licht drumherum."),("ravage","RAVAGE","Verwüstung. Drei Krallen quer durchs Gesicht."),
("volt","VOLT","Der Blitz von deiner Stirn, diesmal in groß."),("valkyr","VALKYR","Die Walküre. Flügel aus Metall.")]
E=r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"; H=os.path.dirname(os.path.abspath(__file__)).replace("\\","/")
for k in [t[0] for t in T]+["maske"]:
    im=Image.open(f"out/{k}.png").convert("RGBA"); 
    im.resize((640,640),Image.LANCZOS).save(f"out/{k}_640.png")
    b=im.getchannel("A").point(lambda v:255 if v>150 else 0).getbbox(); w=max(b[2]-b[0],b[3]-b[1]); cx,cy=(b[0]+b[2])//2,(b[1]+b[3])//2; q=im.crop((cx-w//2,cy-w//2,cx+w//2,cy+w//2)); q.resize((96,96),Image.LANCZOS).save(f"out/{k}_kl.png")
card=lambda i,k,n,t:f'<section><img class="g" src="out/{k}_640.png"><div class="z"><b>{i}</b><h2>{n}</h2><span><img src="out/{k}_kl.png" width="32"><img src="out/{k}_kl.png" width="20"></span></div><p>{html.escape(t)}</p></section>'
css='''*{box-sizing:border-box;margin:0}@font-face{font-family:B;src:url(file:///C:/Windows/Fonts/bahnschrift.ttf);font-weight:300 700;font-stretch:75% 100%}body{width:2000px;background:#0d0c11;color:#f4f1fa;font:19px/1.4 "Segoe UI Variable Text","Segoe UI";padding:44px 40px 50px}main{display:grid;grid-template-columns:repeat(5,1fr);gap:36px 20px}
section{padding:0 6px}.g{display:block;width:100%;aspect-ratio:1}.z{display:flex;align-items:center;gap:14px;margin-top:4px}.z b{font:600 22px B;color:#8f87a3;min-width:24px}h2{font:700 50px/1 B;font-stretch:75%;letter-spacing:3px;flex:1}.z span{display:flex;gap:10px;align-items:center}p{color:#b9b2c8;margin-top:12px;padding-left:38px;text-wrap:balance}'''
open("blatt.html","w",encoding="utf-8").write(f'<!doctype html><meta charset=utf-8><style>{css}</style><main>'+"".join(card(i+1,*t) for i,t in enumerate(T))+'</main>')
# Alle Namen neben der jetzigen Maske
m=''.join(f'<div><img src="out/maske_640.png" width="150"><h2>{t[1]}</h2></div>' for t in T)
open("namen.html","w",encoding="utf-8").write(f'<!doctype html><meta charset=utf-8><style>{css} body{{width:1500px}}main{{grid-template-columns:1fr 1fr;gap:8px 60px}}div{{display:flex;align-items:center;gap:20px}}h2{{font-size:88px;letter-spacing:5px}}</style><main>{m}</main>')
for f,w,h in (("blatt",2000,1090),("namen",1500,860)): subprocess.run([E,"--headless=new","--disable-gpu","--allow-file-access-from-files",f"--user-data-dir={H}/prof","--hide-scrollbars",f"--window-size={w},{h}",f"--screenshot={H}/{f}.png",f"file:///{H}/{f}.html"],capture_output=True)
