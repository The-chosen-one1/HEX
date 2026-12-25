// Die eckige Schrift der Tastenkappen, nachgezeichnet von Fotos der echten Tastatur. Jedes Zeichen besteht aus Linien.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Cockpit
{
    public static class KeyFont
    {
        // Zeichen, dann Linienzuege: Punkte „x,y“, neue Linie mit „;“. Grossbuchstaben gehen von 0 (oben) bis 10 (unten)
        const string Raw = @"A 0,10 0,1.6 1.6,0 9,0 9,10;0,6 9,6|B 0,0 7.4,0 8.4,1 8.4,4 7.4,5 9,6 9,9 8,10 0,10 0,-1;0,5 7.4,5|C 9,0 1.8,0 0,1.8 0,10 9,10|D 0,0 6.4,0 9,2.6 9,7.6 6.8,10 0,10 0,-1|E 9,0 0,0 0,10 9,10;0,5 8.2,5|F 9,0 0,0 0,10;0,5.2 8,5.2|G 9,0 1.6,0 0,1.6 0,10 9,10 9,5 4.8,5|H 0,-0.8 0,10.8;9,-0.8 9,10.8;0,5 9,5|I 0,-0.8 0,10.8|J 8,-0.8 8,8.2 6.4,10 0,10|K 0,-0.8 0,10.8;8.6,-0.6 3,5 8.6,10.6;0,5 3,5|L 0,-0.8 0,10 8.4,10|M 0,10.8 0,0 5.2,5.4 10.4,0 10.4,10.8|N 0,10.8 0,0 9,10 9,-0.8|O 0,0 9,0 9,10 2.4,10 0,7.6 0,-1|P 0,10.8 0,0 9,0 9,6 0,6|Q 0,0 9,0 9,10 0,10 0,-1;5.4,6.4 10.4,11.6|R 0,10.8 0,0 9,0 9,5.4 0,5.4;4.4,5.4 9,10.8|S 9,0 0,0 0,5 9,5 9,10 0,10|T -0.4,0 9.8,0;4.7,0 4.7,10.8|U 0,-0.8 0,10 9,10 9,-0.8|V -0.4,-0.6 4.8,10 10,-0.6|W -0.4,-0.6 2.9,10 5.8,2.6 8.7,10 12,-0.6|X 0,-0.6 9,10.6;9,-0.6 0,10.6|Y -0.2,-0.6 4.7,5 9.6,-0.6;4.7,5 4.7,10.8|Z 0,0 9,0 0,10 9,10|Ä 0,10 0,1.6 1.6,0 9,0 9,10;0,6 9,6;2,-3 4,-3;5.6,-3 7.6,-3|Ö 0,0 9,0 9,10 2.4,10 0,7.6 0,-1;1.6,-3 3.6,-3;5.6,-3 7.6,-3|Ü 0,-0.8 0,10 9,10 9,-0.8;2.6,-1.6 2.6,0.6;6.4,-1.6 6.4,0.6
|0 1.2,0 7.8,0 9,1.2 9,8.8 7.8,10 1.2,10 0,8.8 0,1.2 1.2,0 2,0|1 0,0 2.6,0 2.6,10.8|2 0,0 9,0 9,5 0,5 0,10 9,10|3 0,0 9,0 9,10 0,10;1.6,5 9,5|4 2.6,-0.8 0,6.6 9.4,6.6;7,3 7,10.8|5 9,0 0,0 0,4.6 9,4.6 9,10 0,10|6 8.4,0 0,0 0,10 9,10 9,4.8 0,4.8|7 0,0 9,0 4.4,10.6|8 1.8,0 7.4,0 8.4,1 8.4,4 7.4,5 9,6.4 9,9 8,10 1,10 0,9 0,6.4 1.6,5 0.6,4 0.6,1 1.8,0 2.4,0;1.6,5 7.4,5|9 9,5.2 0,5.2 0,0 9,0 9,10 0.6,10|ß 0,10.8 0,1.4 1.4,0 7.2,0 7.2,4 9,5.4 9,10 3.2,10;3,4.6 7.6,4.6
|a 0.6,3 8,3 8,10 0,10 0,6.4 8,6.4|c 7.4,3 0,3 0,10 7.4,10|d 8,-0.8 8,10 0,10 0,3 8,3|e 7.8,10 0,10 0,3 8,3 8,6.6 0,6.6|f 5,0 1.6,0 1.6,10.8;0,4 4.8,4|g 8,10 0,10 0,3 8,3 8,13 0.8,13|h 0,-0.8 0,10.8;0,3 8,3 8,10.8|i 0,2.2 0,10.8;0,-1 0,0.8|k 0,-0.8 0,10.8;7,2.4 2.4,6.5 7,10.6;0,6.5 2.4,6.5|l 0,-0.8 0,10.8|m 0,10.8 0,3 10.4,3 10.4,10.8;5.2,3 5.2,10.8|n 0,10.8 0,3 8,3 8,10.8|o 0,3 8,3 8,10 0,10 0,2.2|p 0,13.6 0,3 8,3 8,10 0,10|r 0,10.8 0,3 5,3|s 7.8,3 0,3 0,6.5 7.8,6.5 7.8,10 0,10|t 1.6,0 1.6,10 5.2,10;0,3 5,3|u 0,2.2 0,10 8,10 8,2.2
|< 7,1.4 0.6,5 7,8.6|> 0,1.4 6.4,5 0,8.6|^ 0,6.4 4,1 8,6.4|v 0,2.6 4,8.4 8,2.6|+ 0,5 8,5;4,1 4,9|* 0,5 9.6,5;2.4,0.8 7.2,9.2;7.2,0.8 2.4,9.2|# 0,3.2 9,3.2;0,7 9,7;2.8,0 2.2,10.2;7,0 6.4,10.2|/ 0,10.4 6,-0.4|\ 0,-0.4 6,10.4|- 0,5 7,5|_ 0,10 7.6,10|~ 0,6 0,4.4 3.6,4.4 3.6,6 7.2,6 7.2,4.4|' 0,-0.6 0,2.4|´ 0,2 1.6,-0.6|` 1.6,2 0,-0.6|, 1.1,8.4 0,11.6|; 1.1,8.4 0,11.6;0.2,4 2.2,4|. 0,9.6 2,9.6|: 0,9.6 2,9.6;0,4 2,4|° 0,0 4.6,0 4.6,4.4 0,4.4 0,-1|? 0,0 7,0 7,5 3.6,5 3.6,7;3.6,8.8 3.6,10.8|• 0,0.8 2.2,0.8|| 0,-0.8 0,11|! 0,-0.8 0,6.6;0,8.8 0,10.8|ᛒ 0,2 6,7.6 3,10.6 3,-0.6 6,2.4 0,8|≡ 0,0 8.6,0 8.6,10 0,10 0,-1;2.4,3 6.2,3;2.4,5.2 6.2,5.2;2.4,7.4 6.2,7.4";
        class Sign { public List<Point[]> Lines; public double W; }
        static readonly Dictionary<char, Sign> signs = Read();
        static Dictionary<char, Sign> Read()
        {
            var d = new Dictionary<char, Sign>(); var ci = CultureInfo.InvariantCulture; string raw = Raw.Replace("\r", "").Replace("\n", "");
            for (int i = 0; i < raw.Length; )
            {
                char c = raw[i]; int e = raw.IndexOf('|', i + 1); if (e < 0) e = raw.Length;
                var l = raw.Substring(i + 2, e - i - 2).Split(';').Select(z => z.Split(' ').Select(p => { var q = p.Split(','); return new Point(double.Parse(q[0], ci), double.Parse(q[1], ci)); }).ToArray()).ToList();
                d[c] = new Sign { Lines = l, W = l.SelectMany(z => z).Max(p => p.X) }; i = e + 1;
            }
            return d;
        }
        public static bool Has(string s) { return s.All(c => c == ' ' || signs.ContainsKey(c)); }
        const double Gap = 3.4, Space = 4.4;
        // cap = Hoehe eines Grossbuchstabens, weight = Strichstaerke, beides in Pixeln. Die Mitte der Grossbuchstaben liegt auf cx, cy
        public static Geometry Text(string s, double cap, double cx, double cy, double weight, double wide = 1)
        {
            double z = cap / 10, w = 0; foreach (char c in s) w += c == ' ' ? Space : signs[c].W + Gap; w -= Gap; double x = cx - w * z * wide / 2, y = cy - cap / 2; var g = new StreamGeometry();
            using (var o = g.Open()) foreach (char c in s)
            {
                if (c == ' ') { x += Space * z * wide; continue; }
                foreach (var l in signs[c].Lines) { o.BeginFigure(new Point(x + l[0].X * z * wide, y + l[0].Y * z), false, false); for (int i = 1; i < l.Length; i++) o.LineTo(new Point(x + l[i].X * z * wide, y + l[i].Y * z), true, false); }
                x += (signs[c].W + Gap) * z * wide;
            }
            var r = g.GetWidenedPathGeometry(new Pen(Brushes.White, weight) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Miter, MiterLimit = 2.2 }); r.FillRule = FillRule.Nonzero; r.Freeze(); return r;
        }

        // Leertaste: jeder der 261 Leuchtstriche vom Foto. Vier Zeichen je Strich: Lage quer (zwei), Hoehe, Neigung
        const string Code = "_i&AG&&jZG&G[;&F]0&E^'&D^w&BE='lM)'^O`'XR<&UWq'KYS'HB`'oCR'nDG'mF.'jNk'YPS'WX_'JMu'[QF'V0l(.1_(/_h-BF.-kZD-I[:-H^%-FCR.oV).Q]0-G^u-DDA.nMs.]Ni.ZU4.RWn.LX].KYR.J1V./Ag.rE3.mK:.dL/.bOZ.YPN.XBT.qL}._Vy.N2P.08x/(8'/'^q4GYN4L^#4HU34SZB4K[94J]/4ICP4pDB4oE54n2@50BZ5r3;51@o5vAe5tIQ5hJD5gT<5UV%5R1V50K65eLy5aMn5_L*5cNb5]8o6(9j6(:`6(]z:J^n:IYK;O]*;LZ@;MSD;X[6;MCH<r2E<23;<24.<3@q<wA_<uBT<sD6<qHZ<kIO<iLz<bRO<YK4<fQY<Z>5<#?)<}?r<zL'<d=2=$9e=):Y=);K=(<@=&J9=h]'ANXUBS[3BO]xBLYIBR4$B3Z?BP2?B334B34xC4BTCtOpC_PdC^AZCv>*C%@hCyIICk:ND);ED(<7D'=<C%>xC#?sC|J;CiK1ChHQDlFhDpGYDn9bD*]%IPXRIVYGIT[1IQ6XI5WgIWZ<IR4rI54%J433J45mJ5?$J%?tJ}={K'@_J{ARJxG[KoHPKnJ7Kk;@K*<;K)=7K(IAKl:XK*ElKtFeKq5^P66QP57EP5]#PRXOPXZ:PU[.PSWcQYYCPW4rQ6?`R%GURq>#R)>{R'DzRxEmRvFaRsHGRp;ES,<>S+=2S*D.Sz:RS-[}WT6PW67DW68;W5[,WUYBWYZ7XWVlX]W`X[XLXZ>gY+FeYu=-Z.;BZ/<7Z.>$Z,D)Z|D{ZzEgZxC1Z#9(_4Z7_YUw`a[+`WYA`ZVj`_W_`^XJ`]>ib.=ub0Edb{<0b1C.b%D(b#Dxb|=,b1B>c'AGc(Wbg_XMg^Z4gZY@g]VkgaT}heUohc=zj2Dnj$Eoj}<1j3B6j(C1j&D)j%=,j3AHk)XLn_VjobW_n`U$ofT/ofY<o^UoodCyr'Dmr%Ehr$FVq#GSq}H?q|=&r4=ur3>lr3C)r(", Set = "#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[]^_`abcdefghijklmnopqrstuvwxyz{|}";
        public static Geometry SpaceBar(Rect b)
        {
            double len = b.Width * 0.0068, thick = Math.Max(b.Height * 0.043, 0.9); var g = new StreamGeometry();
            using (var o = g.Open()) for (int i = 0; i + 3 < Code.Length; i += 4)
            {
                double x = b.X + b.Width * (Set.IndexOf(Code[i]) * 90 + Set.IndexOf(Code[i + 1])) / 8099.0, y = b.Y + b.Height * Set.IndexOf(Code[i + 2]) / 89.0, a = Set.IndexOf(Code[i + 3]) * Math.PI / 90, dx = Math.Cos(a) * len / 2, dy = Math.Sin(a) * len / 2;
                o.BeginFigure(new Point(x - dx, y - dy), false, false); o.LineTo(new Point(x + dx, y + dy), true, false);
            }
            var r = g.GetWidenedPathGeometry(new Pen(Brushes.White, thick)); r.FillRule = FillRule.Nonzero; r.Freeze(); return r;
        }
        // Feine Riffelung der ganzen Leertaste, unbeleuchtet
        public static Geometry Grain(Rect b)
        {
            var g = new StreamGeometry(); double px = b.Width / 103, py = b.Height * 0.0835, l = px * 0.3;
            using (var o = g.Open()) for (double y = b.Y + b.Height * 0.035; y < b.Bottom - b.Height * 0.09; y += py) for (double x = b.X + px * 1.5; x < b.Right - px; x += px) { o.BeginFigure(new Point(x - l, y), false, false); o.LineTo(new Point(x + l, y), true, false); }
            var r = g.GetWidenedPathGeometry(new Pen(Brushes.White, b.Height * 0.03)); r.Freeze(); return r;
        }
        // Das Auge oben rechts, vom Foto abgezeichnet
        public static Geometry Eye(double cx, double cy, double width)
        {
            var g = Geometry.Parse("F1 M112,485 C170,468 215,498 262,540 C330,598 395,660 450,712 C370,705 270,690 200,635 C160,595 130,535 112,485 Z M322,503 C390,478 470,512 565,570 C680,470 800,340 930,255 C1080,165 1300,145 1550,140 L1510,216 C1300,240 1150,312 1000,400 C850,485 680,585 600,694 C625,765 660,815 708,862 C600,825 515,765 462,692 C415,625 365,560 322,503 Z M616,716 C690,622 850,540 1000,460 C1200,350 1350,280 1640,243 C1640,285 1615,335 1582,364 C1400,390 1200,450 1050,523 C955,575 880,645 820,695 C910,718 1020,725 1120,712 C1190,690 1250,630 1295,570 C1180,590 1060,625 960,648 C1120,566 1330,478 1545,418 C1515,560 1410,740 1195,845 C1000,845 800,800 616,722 Z").Clone();
            double z = width / 1528; var t = new TransformGroup(); t.Children.Add(new TranslateTransform(-876, -501)); t.Children.Add(new ScaleTransform(z, z * 1.1)); t.Children.Add(new TranslateTransform(cx, cy)); g.Transform = t; g.Freeze(); return g;
        }
    }
}
