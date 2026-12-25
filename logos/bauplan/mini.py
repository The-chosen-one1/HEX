# Einfache Mini-Fassungen fuer 16 bis 24 Pixel: dicke Kante, grosse Augen, ein Merkmal je Logo
import subprocess,os
E=r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"; H=os.path.dirname(os.path.abspath(__file__)).replace("\\","/")
mir=lambda p:"M"+"L".join(f"{1024-x} {y}" for x,y in p)+"Z"; P=lambda p:"M"+"L".join(f"{x} {y}" for x,y in p)+"Z"; two=lambda p:P(p)+mir(p)
OUT="M40 30L280 150H744L984 30L950 650L810 870L650 1000H374L214 870L74 650Z"; IN="M124 160L262 228H762L900 160L872 624L752 806L618 916H406L272 806L152 624Z"
eyes=two([(160,360),(470,570),(430,680),(262,640),(186,530)]); mouth="M452 770H572L660 872L600 872L512 822L424 872L364 872Z"
face=lambda edge="url(#n)":f'<path d="{OUT}" fill="{edge}"/><path d="{IN}" fill="#191022"/>'; look=f'<path d="{eyes}" fill="url(#e)"/><path d="{mouth}" fill="url(#n)"/>'
def sl(x0,x1,y0,y1,w): mx,my=(x0+x1)/2+30,(y0+y1)/2; return f'M{x0} {y0}L{mx+w} {my}L{x1} {y1}L{mx-w} {my}Z'
hx=lambda r:"M"+"L".join(f"{512+r*__import__('math').sin(a*1.0471976):.0f} {512-r*__import__('math').cos(a*1.0471976):.0f}" for a in range(6))+"Z"
L={"maske":("0 0 1024 1024",face()+look),
"hex":("0 0 1024 1024",f'<path d="{hx(510)}" fill="url(#n)"/><path d="{hx(424)}" fill="#191022"/><g transform="translate(0 -30)"><path d="{two([(196,390),(470,540),(440,650),(284,622),(214,530)])}" fill="url(#e)"/><path d="M452 740H572L650 836H590L512 790L434 836H374Z" fill="url(#n)"/></g>'),
"oni":("-90 -330 1204 1340",f'<path d="{two([(330,220),(150,230),(10,60),(-30,-130),(40,-330),(110,-130),(200,-20),(350,60)])}" fill="#D9CCFF"/>'+face()+look),
"kaiser":("-60 -200 1144 1220",f'{face()}<path d="M90 340L-20 -110L230 150L300 -190L436 150L512 -200L588 150L724 -190L794 150L1044 -110L934 340Z" fill="url(#g)"/><path d="{two([(170,440),(462,580),(430,690),(262,664),(190,580)])}" fill="url(#e)"/><path d="{mouth}" fill="url(#n)"/>'),
"reaper":("-110 -190 1244 1244",f'<path d="M512 -190L820 0L1010 300L1090 1040L800 960H224L-66 1040L14 300L204 0Z" fill="#8A7CB0"/><path d="M512 -60L740 90L890 340L920 900H104L134 340L284 90Z" fill="#FF5A4A"/><path d="M512 40L690 150L810 370L820 640L660 960H364L204 640L214 370L334 150Z" fill="#140C1A"/><path d="{eyes}" fill="url(#e)"/><path d="M390 760H450V880H390ZM482 760H542V910H482ZM574 760H634V880H574Z" fill="#FFB25A"/>'),
"ravage":("0 0 1024 1024",face()+look+''.join(f'<path d="{sl(a,b,c,d,w+34)}" fill="#191022"/><path d="{sl(a,b,c,d,w)}" fill="url(#h)"/>' for a,b,c,d,w in ((600,130,-20,900,50),(900,400,20,1020,54)))),
"volt":("-60 -40 1144 1144",f'<g transform="translate(-60 -30)">{face().replace("/>",f" clip-path=%22url(#l)%22/>".replace("%22",chr(34)))}<path d="{P([(150,400),(440,560),(410,672),(242,640),(170,548)])}" fill="url(#e)"/></g><g transform="translate(60 40)">{face().replace("/>",f" clip-path=%22url(#r)%22/>".replace("%22",chr(34)))}<path d="{mir([(150,400),(440,560),(410,672),(242,640),(170,548)])}" fill="url(#e)"/></g><path d="M640 -40L300 540H480L360 1104L780 430H580L830 -40Z" fill="#fff" stroke="#120B1A" stroke-width="70" paint-order="stroke"/>'),
"valkyr":("-330 -190 1684 1684",f'<path d="{two([(200,760),(120,300),(-30,-180),(-60,250),(-230,-60),(-160,370),(-330,180),(-210,500),(-330,470),(-110,730)])}" fill="#A98BFF"/>'+face()+look)}
D='<defs><linearGradient id="n" gradientUnits="userSpaceOnUse" x1="60" y1="60" x2="900" y2="960"><stop offset="0" stop-color="#6A45FF"/><stop offset=".5" stop-color="#C22BFF"/><stop offset="1" stop-color="#FF2F8D"/></linearGradient><linearGradient id="e" gradientUnits="userSpaceOnUse" x1="160" y1="0" x2="864" y2="0"><stop offset="0" stop-color="#F0DCFF"/><stop offset=".5" stop-color="#fff"/><stop offset="1" stop-color="#FFD6EA"/></linearGradient><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#FFE08A"/><stop offset="1" stop-color="#FF9A2E"/></linearGradient><linearGradient id="h" x1="1" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#FF5A5A"/><stop offset="1" stop-color="#FFC46A"/></linearGradient><clipPath id="l"><path d="M0 0H500L380 1024H0Z"/></clipPath><clipPath id="r"><path d="M640 0H1024V1024H520Z"/></clipPath></defs>'
if __name__=="__main__":
    b=''.join(f'<svg x="{i%4*480}" y="{i//4*480}" width="480" height="480" viewBox="{v}">{g}</svg>' for i,(k,(v,g)) in enumerate(L.items()))
    open("mini.html","w",encoding="utf-8").write(f'<!doctype html><style>body{{margin:0;background:transparent}}</style><svg width="1920" height="960" xmlns="http://www.w3.org/2000/svg">{D}{b}</svg>')
    subprocess.run([E,"--headless=new","--disable-gpu","--default-background-color=00000000",f"--user-data-dir={H}/prof","--hide-scrollbars","--window-size=1920,960",f"--screenshot={H}/mini/alle.png",f"file:///{H}/mini.html"],capture_output=True)
    from PIL import Image
    a=Image.open("mini/alle.png").convert("RGBA")
    for i,k in enumerate(L): a.crop((i%4*480,i//4*480,i%4*480+480,i//4*480+480)).save(f"mini/{k}.png")
