// Die gezeichnete Tastatur, der Farbwaehler, die Einblendung und kleine Bausteine.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Cockpit
{
    // Tastatur als kleines Bild: alle Tasten liegen auf einem Viertel-Raster, also reichen 77 x 25 Punkte.
    public class KeyMap
    {
        public const int W = 78, H = 26;
        static readonly int[] cell = Cells(), near = Near();
        // Luecken im Blech bekommen das Licht der naechsten Taste, aber schwaecher
        static int[] Near()
        {
            var n = new int[W * H]; for (int i = 0; i < n.Length; i++) { double best = 1e9; for (int j = 0; j < n.Length; j++) if (cell[j] >= 0) { double dx = i % W - j % W, dy = i / W - j / W, d = dx * dx + dy * dy; if (d < best) { best = d; n[i] = cell[j]; } } } return n;
        }
        static int[] Cells()
        {
            var c = Enumerable.Repeat(-1, W * H).ToArray();
            for (int k = 0; k < Layout.Keys.Count; k++) { var q = Layout.Keys[k]; for (int y = (int)(q.Y * 4); y < (q.Y + q.H) * 4; y++) for (int x = (int)(q.X * 4); x < (q.X + q.W) * 4; x++) c[y * W + x] = k; if (q.Id == "Enter") for (int y = (int)(q.Y * 4); y < q.Y * 4 + 4; y++) c[y * W + (int)(q.X * 4) - 1] = k; }
            return c;
        }
        public readonly WriteableBitmap Image = new WriteableBitmap(W, H, 96, 96, PixelFormats.Pbgra32, null);
        readonly int[] px = new int[W * H];
        public void Fill(Color[] keys)
        {
            for (int i = 0; i < px.Length; i++) { int k = cell[i]; if (k < 0) { var c = keys[near[i]]; px[i] = 60 << 24 | c.R * 60 / 255 << 16 | c.G * 60 / 255 << 8 | c.B * 60 / 255; } else { var c = keys[k]; px[i] = 255 << 24 | c.R << 16 | c.G << 8 | c.B; } }
            Image.WritePixels(new Int32Rect(0, 0, W, H), px, W * 4, 0);
        }
        // Volle Farbe bis an den Rand, fuer die Schrift und die Kanten
        public void Solid(Color[] keys)
        {
            for (int i = 0; i < px.Length; i++) { var c = keys[near[i]]; px[i] = 255 << 24 | c.R << 16 | c.G << 8 | c.B; } Image.WritePixels(new Int32Rect(0, 0, W, H), px, W * 4, 0);
        }
        public static Geometry Shape(double u, double inset, double round)
        {
            var g = new GeometryGroup { FillRule = FillRule.Nonzero };
            foreach (var k in Layout.Keys) g.Children.Add(new RectangleGeometry(new Rect((k.X + inset) * u, (k.Y + inset) * u, (k.W - 2 * inset) * u, (k.H - 2 * inset) * u), round * u, round * u));
            g.Freeze(); return g;
        }
    }

    // Kleine Tastatur, die ein Profil in echt vorfuehrt
    public class MiniKeyboard : FrameworkElement
    {
        readonly Profile p; readonly KeyMap map = new KeyMap(); Geometry shape; double unit;
        public MiniKeyboard(Profile x) { p = x; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor); Step(0, null); }
        protected override Size MeasureOverride(Size a) { double w = double.IsInfinity(a.Width) ? 150 : a.Width; return new Size(w, w * Layout.Height / Layout.Width); }
        static readonly int[] Lamp = Enumerable.Range(0, Layout.Keys.Count).Select(k => Layout.Leds.FindIndex(l => l.Key == k)).ToArray();
        static readonly MusicFrame demo = new MusicFrame();
        public static void Demo(double time) { var b = new float[MusicListener.N]; for (int i = 0; i < b.Length; i++) b[i] = (float)Math.Max(0.08, 0.5 + 0.28 * Math.Sin(time * 3.1 + i * 1.3) + 0.22 * Math.Sin(time * 5.3 - i * 0.7) - i * 0.012); demo.Take(new MusicMoment { Bands = b, Level = (float)(0.5 + 0.3 * Math.Sin(time * 3)), Bass = (float)(Math.Pow(0.5 + 0.5 * Math.Sin(time * 6), 3)), Voice = (float)(0.6 + 0.4 * Math.Sin(time * 2.3)), Pitch = (float)(0.5 + 0.5 * Math.Sin(time * 1.1)), Energy = 0.9f, SnarePower = 0.8f, Snares = (int)(time + 0.5), Hats = (int)(time * 4), Power = 0.9f, Beats = (int)(time * 2), Drops = (int)(time / 24) }, Math.Max(0, Math.Min(0.3, time - demoAt))); demoAt = time; }
        static double demoAt;
        public static Rgb[] CoverNow; public static Rgb[] Signal;   // Farben, die gerade von SignalRGB kommen
        public void Step(double time, MusicFrame live)
        {
            var c = p.Cover && CoverNow != null ? CoverNow : p.Colors.Select(Rgb.Parse).ToArray(); if (c.Length == 0) return;
            double phase = time * Effects.Rate(p.Speed) * (p.Effect == "Atmen" ? 1.6 : 1), b = Math.Max(0.35, p.Brightness / 100.0);
            var col = new Color[Layout.Keys.Count];
            for (int k = 0; k < col.Length; k++)
            {
                var q = Layout.Keys[k]; string hex; Rgb r = p.Paint.TryGetValue(q.Id, out hex) ? Rgb.Parse(hex) : p.Effect == "SignalRGB" && Signal != null ? Signal[Lamp[k]] : Effects.At(p, c, phase, live ?? demo, (q.X + q.W / 2) / Layout.Width, (q.Y + q.H / 2) / Layout.Height);
                r = r.Scale(b); col[k] = Color.FromRgb(r.R, r.G, r.B);
            }
            map.Fill(col);
        }
        protected override void OnRender(DrawingContext dc)
        {
            double u = ActualWidth / Layout.Width; if (u <= 0) return;
            if (shape == null || Math.Abs(u - unit) > 0.001) { unit = u; shape = KeyMap.Shape(u, 0.08, 0.1); }
            dc.PushClip(shape); dc.DrawImage(map.Image, new Rect(0, 0, Layout.Width * u, Layout.Height * u)); dc.Pop();
        }
    }

    // Die Maske aus dem Logo. Die Augen leuchten in der Farbe der Tastatur.
    // Das gewaehlte Logo. Die Augen leuchten in der Farbe, die gerade auf der Tastatur ist.
    public class Mask : FrameworkElement
    {
        string logo; ImageSource pic; ImageBrush iris; Color eyes = Colors.Transparent;
        public Color Eyes { get { return eyes; } set { if (eyes == value) return; eyes = value; InvalidateVisual(); } }
        public string Logo
        {
            get { return logo; }
            set { if (logo == value) return; logo = value; using (var s = Logos.Open(value)) pic = Frame(s, Width > 80 ? 256 : 128); using (var s = Logos.Eyes(value)) iris = new ImageBrush(System.Windows.Media.Imaging.BitmapFrame.Create(s, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad)); iris.Freeze(); InvalidateVisual(); }
        }
        public Mask() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); }
        public static System.Windows.Media.Imaging.BitmapFrame Frame(System.IO.Stream s, int size) { return new System.Windows.Media.Imaging.IconBitmapDecoder(s, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames.First(f => f.PixelWidth == size); }
        protected override void OnRender(DrawingContext dc)
        {
            if (pic == null) return; var r = new Rect(0, 0, ActualWidth, ActualHeight); dc.DrawImage(pic, r); if (eyes.A == 0) return;
            dc.PushOpacityMask(iris); dc.DrawRectangle(new SolidColorBrush(eyes), null, r); dc.Pop();
        }
    }

    // Nachgezeichnet nach der echten Strix Scope II 96: matte Kappen mit schraegen Seiten, mittige Schrift,
    // helles Blech darunter, Anzeigeleiste neben Enter, ROG-Feld und Riffelrad.
    public class KeyboardView : FrameworkElement
    {
        public Rgb[] Frame;
        public Func<int, bool> Pressed;             // gerade gedrueckt
        public HashSet<int> Tested;                 // Tastentest: schon geprueft
        public Func<bool> CapsOn, MuteOn, WinOn, NumOn; public Func<int> WheelMode;
        public event Action<int> Painted;           // Klick oder Ziehen im Mal-Modus
        public event Action PaintDone;
        public bool CanPaint, Hand;
        double unit, ox, oy; bool dragging; int lastKey = -1;
        const double Pad = 0.2;                     // Gehaeuserand in Tasten
        readonly KeyMap map = new KeyMap(), ink = new KeyMap(); ImageSource caps; ImageBrush mask; Color[] col; Rgb[] shown; string stateNow;
        Rect body, plate; Geometry[] outer, front, top; Geometry logo, badge, grain, spot; Geometry[] stripText; Rect logoBox, wheel, strip, spaceTop;
        readonly Dictionary<int, Geometry> labels = new Dictionary<int, Geometry>(), subs = new Dictionary<int, Geometry>();
        static readonly Brush Case = V("#1E1E20", "#171718"), Plate = U.Brush("#141415"), Side = V("#101011", "#0A0A0B"), Top = V("#1E1D1F", "#1A191B"), TopDown = V("#171618", "#141315"), Dim = U.Brush("#C9C8CE"), Block = V("#0E0E0F", "#171718"), Badge = V("#232325", "#1A1A1C"), Dent = U.Brush("#4A4A4F"), Weave = U.Brush("#16FFFFFF"), WheelB = Roll(), Strip = U.Brush("#0B0B0C"), Sheen = V("#24FFFFFF", "#04FFFFFF");
        static readonly Pen CasePen = P("#38383C", 1), EdgePen = P("#0A0A0B", 1), Ridge = P("#0B0B0C", 1.5), TopPen = Rim();
        static readonly Typeface Face = new Typeface(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), Icons = new Typeface(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        // Aufschrift wie auf dem Original
        static Dictionary<string, string> D(string s) { var d = new Dictionary<string, string>(); foreach (var p in s.Split('|')) { int i = p.IndexOf('~', 1); d[p.Substring(0, i)] = p.Substring(i + 1); } return d; }
        // leuchtend oben, grau auf der Kappe, grau vorn an der Kante (Namen mit # davor sind Zeichen aus der Symbolschrift)
        static readonly Dictionary<string, string> Text = D("PgUp~PgUP|^~^ \u00b0|\u00df~\u00df ?|\u00b4~\u00b4 `|+~+ *|#~# '|<~< >|,~, ;|.~. :|-~- _|N7~7|N8~8|N9~9|N4~4|N5~5|N6~6|N1~1|N2~2|N3~3|N,~\u2022Del|AltGr~Alt");
        // Der kleine Pfeil vor 8, 4, 6 und 2
        static readonly Dictionary<string, string> Lead = D("N8~^|N4~<|N6~>|N2~v");
        // links und rechts unten auf der Kappe; ein Zeichen allein steht in der Mitte, mit Leerzeichen davor rechts
        static readonly Dictionary<string, string> Lower = D("1~!|2~\" \u00b2|3~\u00a7 \u00b3|4~$|5~%|6~&|7~/ {|8~( [|9~) ]|0~= }|\u00df~ \\|Q~@|E~ \u20ac|+~ ~|M~ \u00b5|<~\\/|N7~Home|N9~PgUp|N1~End|N3~PgDn|N0~Ins".Replace("\\/|N7", "\\ !|N7"));
        static readonly Dictionary<string, string> Edge = D("Esc~Reset|F1~#G|F2~#\uE722|F3~#\uE81C|F4~#o|F5~#\uF781|F6~#p|F7~#\uE892|F8~#\uE893|F9~#\uE74F|F10~#\uE993|F11~#\uE995|F12~#m|Ins~ScrLk|Del~Pause|PgUp~Home|PgDn~End|1~I|2~II|3~III|4~IV|5~V|6~Default|7~Pair|8~\u16d21|9~\u16d22|0~\u16d23|\u00df~#\uE83F|\u00b4~Fn Lock|P~PrtSc|Win~Lock|LAlt~Macro|RCtrl~\u2261|Up~Light+|Down~Light-|Left~<Mode|Right~Mode>");
        // Unter diesen Tasten ist Platz, dort faellt sichtbar Licht auf die Vorderkante
        static readonly HashSet<string> Open = new HashSet<string>("Esc F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12 Ins Del PgUp PgDn Enter RShift Left Down Right".Split(' '));

        public KeyboardView() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear); }
        static Brush V(string a, string b) { var g = new LinearGradientBrush(U.Color(a), U.Color(b), 90); g.Freeze(); return g; }
        static Brush Roll() { var g = new LinearGradientBrush { EndPoint = new Point(0, 1) }; g.GradientStops.Add(new GradientStop(U.Color("#101011"), 0)); g.GradientStops.Add(new GradientStop(U.Color("#3C3C40"), 0.42)); g.GradientStops.Add(new GradientStop(U.Color("#101011"), 1)); g.Freeze(); return g; }
        static Pen Rim() { var g = new LinearGradientBrush { EndPoint = new Point(0, 1) }; g.GradientStops.Add(new GradientStop(U.Color("#0AFFFFFF"), 0)); g.GradientStops.Add(new GradientStop(U.Color("#0CFFFFFF"), 0.8)); g.GradientStops.Add(new GradientStop(U.Color("#48FFFFFF"), 1)); g.Freeze(); var p = new Pen(g, 1); p.Freeze(); return p; }
        static Pen P(string hex, double w) { var p = new Pen(U.Brush(hex), w); p.Freeze(); return p; }
        static Geometry R(Rect r, double q) { var g = new RectangleGeometry(r, q, q); g.Freeze(); return g; }
        static Geometry Poly(params double[] p) { var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new Point(p[0], p[1]), true, true); for (int i = 2; i < p.Length; i += 2) x.LineTo(new Point(p[i], p[i + 1]), true, false); } g.Freeze(); return g; }

        protected override Size MeasureOverride(Size a) { return new Size(double.IsInfinity(a.Width) ? 1000 : a.Width, double.IsInfinity(a.Height) ? 380 : a.Height); }
        protected override void OnRenderSizeChanged(SizeChangedInfo i) { base.OnRenderSizeChanged(i); outer = null; InvalidateVisual(); }

        void Build()
        {
            double u = Math.Max(4, Math.Min((ActualWidth - 40) / (Layout.Width + 2 * Pad), (ActualHeight - 28) / (Layout.Height + 2 * Pad))); unit = u;
            double w = (Layout.Width + 2 * Pad) * u, h = (Layout.Height + 2 * Pad) * u; ox = Math.Round((ActualWidth - w) / 2 + Pad * u); oy = Math.Round((ActualHeight - h) / 2 + Pad * u);
            body = new Rect(ox - Pad * u, oy - Pad * u, w, h); plate = new Rect(ox - u * 0.06, oy - u * 0.06, (Layout.Width + 0.12) * u, (Layout.Height + 0.12) * u);
            int n = Layout.Keys.Count; outer = new Geometry[n]; front = new Geometry[n]; top = new Geometry[n]; labels.Clear(); subs.Clear();
            for (int k = 0; k < n; k++)
            {
                var key = Layout.Keys[k]; if (key.Id == "Logo") continue; var r = new Rect(ox + key.X * u, oy + key.Y * u, key.W * u, key.H * u);
                double l = r.X + u * 0.045, t = r.Y + u * 0.045, rr = r.Right - u * 0.045, bb = r.Bottom - u * 0.045, tl = r.X + u * 0.15, tt = r.Y + u * 0.07, tr = r.Right - u * 0.15, tb = r.Bottom - u * 0.25;
                outer[k] = R(new Rect(l, t, rr - l, bb - t), u * 0.09); top[k] = R(new Rect(tl, tt, tr - tl, tb - tt), u * 0.1); front[k] = Poly(tl + u * 0.04, tb - u * 0.04, tr - u * 0.04, tb - u * 0.04, rr - u * 0.03, bb - u * 0.02, l + u * 0.03, bb - u * 0.02);
                double cx = r.X + r.Width / 2, big = Math.Max(5, Math.Round(u * 0.205)), my = Math.Round(tt + u * 0.075) + big / 2, w1 = Math.Max(1.4, u * 0.045); string s, id = key.Id;
                if (id == "Enter")
                {
                    double st = u * 0.25, mid = r.Y + u; outer[k] = Iso(l - st, t, rr, bb, l, mid - u * 0.045, u * 0.09); top[k] = Iso(tl - st, tt, tr, tb, tl, mid - u * 0.25, u * 0.1); cx -= st * 0.2;
                }
                if (id == "Enter" || id == "NEnter") labels[k] = Arrow(cx, tt + (tb - tt) * (id == "Enter" ? 0.38 : 0.42), u * 0.5, true); else if (id == "Back") labels[k] = Arrow(cx, my, u * 0.5, false);
                else if (id == "Up" || id == "Down" || id == "Left" || id == "Right") labels[k] = Chevron(cx, my + u * 0.02, u * 0.095, id);
                else if (id == "Tab") labels[k] = Tab(cx, my + u * 0.01, u * 0.32); else if (id == "LShift" || id == "RShift") labels[k] = Shift(cx, my + u * 0.01, u * 0.13); else if (id == "Win") labels[k] = Flag(cx, my + u * 0.02, u * 0.135);
                else if (id == "Space") { spaceTop = new Rect(tl, tt, tr - tl, tb - tt); grain = KeyFont.Grain(spaceTop); labels[k] = Join(KeyFont.SpaceBar(spaceTop), KeyFont.Text("ROG", u * 0.115, tl + (tr - tl) * 0.772, tt + (tb - tt) * 0.46, Math.Max(1.3, u * 0.034), 1.25)); }
                else
                {
                    if (!Text.TryGetValue(id, out s)) s = key.Label; string le; double y0 = id == "N+" ? tt + (tb - tt) * 0.36 : my;
                    if (Lead.TryGetValue(id, out le)) labels[k] = Join(KeyFont.Text(le, big * 0.8, cx - u * 0.15, y0, w1), KeyFont.Text(s, big, cx + u * 0.09, y0, w1));
                    else if (s.Length == 3 && s[1] == ' ') { bool same = id == "^" || id == "<" || id == "-" || id == "," || id == "." || id == "\u00b4"; labels[k] = Join(KeyFont.Text(s.Substring(0, 1), big, cx - u * 0.13, y0, w1), KeyFont.Text(s.Substring(2), same ? big : big * 0.85, cx + u * 0.15, y0, id == "+" ? w1 * 0.7 : w1)); }
                    else if (s != "") labels[k] = KeyFont.Text(s, big, cx, y0, id == "N*" ? w1 * 0.8 : s.Length > 2 ? w1 * 0.86 : w1, id == "Caps" || id == "LCtrl" || id == "RCtrl" ? 0.85 : s.Length > 3 ? 0.68 : id == "Num" ? 0.78 : s.Length > 2 ? 0.88 : 1);
                }
                if (u > 24)
                {
                    var parts = new GeometryGroup { FillRule = FillRule.Nonzero }; double w2 = Math.Max(1, u * 0.024), low = tb - u * 0.15, ey = bb - u * 0.105;
                    if (Lower.TryGetValue(id, out s))
                    {
                        if (s.Length > 3) parts.Children.Add(KeyFont.Text(s, u * 0.135, cx, low - u * 0.02, w2, 0.86)); else if (id == "<") { parts.Children.Add(KeyFont.Text("\\", u * 0.16, cx - u * 0.05, low, w2)); parts.Children.Add(KeyFont.Text("|", u * 0.16, cx + u * 0.07, low, w2)); }
                        else if (id == "N1" || id == "N0") parts.Children.Add(KeyFont.Text(s, u * 0.135, cx, low - u * 0.02, w2, 0.86));
                        else { string a = s.Length == 1 ? "" : s.Substring(0, 1).Trim(), b = s.Length == 1 ? s : s.Substring(s.Length - 1); if (a != "") parts.Children.Add(Small(a, u, cx - u * 0.17, low)); parts.Children.Add(Small(b, u, s.Length == 1 ? cx : cx + u * 0.18, low)); }
                    }
                    if (Edge.TryGetValue(id, out s)) parts.Children.Add(s[0] == '#' ? Sign(s.Substring(1), u, cx, ey) : KeyFont.Text(s, u * 0.112, cx, ey, w2, s.Length > 5 ? 0.86 : 0.95));
                    if (parts.Children.Count > 0) { parts.Freeze(); subs[k] = parts; }
                }
            }
            // Logo-Feld: links eckig, rechts rund, daneben das Riffelrad
            logoBox = new Rect(ox + 17.12 * u, oy + 0.07 * u, 1.24 * u, 0.86 * u); wheel = new Rect(ox + 18.46 * u, oy + 0.09 * u, 0.92 * u, 0.82 * u);
            var bd = new Rect(logoBox.X + u * 0.06, logoBox.Y + u * 0.04, u * 1.1, u * 0.6); double q0 = bd.Height / 2, q1 = u * 0.09; var bg = new StreamGeometry();
            using (var c = bg.Open()) { c.BeginFigure(new Point(bd.X + q1, bd.Y), true, true); c.LineTo(new Point(bd.Right - q0, bd.Y), true, false); c.ArcTo(new Point(bd.Right - q0, bd.Bottom), new Size(q0, q0), 0, false, SweepDirection.Clockwise, true, false); c.LineTo(new Point(bd.X + q1, bd.Bottom), true, false); c.ArcTo(new Point(bd.X, bd.Bottom - q1), new Size(q1, q1), 0, false, SweepDirection.Clockwise, true, false); c.LineTo(new Point(bd.X, bd.Y + q1), true, false); c.ArcTo(new Point(bd.X + q1, bd.Y), new Size(q1, q1), 0, false, SweepDirection.Clockwise, true, false); }
            bg.Freeze(); badge = bg; logo = KeyFont.Eye(bd.X + bd.Width * 0.46, bd.Y + bd.Height * 0.5, u * 0.82);
            // Anzeigeleiste vom Foto: Num, Caps, Scroll, Fn, Windows; erstes Feld ROG und die vier Rad-Modi; zweites Feld Bluetooth 1 bis 3
            strip = new Rect(ox + 15.115 * u, oy + 1.57 * u, 0.27 * u, 2.52 * u); double sx = strip.X + strip.Width / 2, t0 = strip.Y, sw = Math.Max(0.9, u * 0.021); Func<string, double, Geometry> mark = (z, at) => KeyFont.Text(z, u * 0.092, sx, t0 + u * at, sw);
            Func<double, double, Geometry> pill = (a, b) => R(new Rect(sx - u * 0.09, t0 + u * a, u * 0.18, u * (b - a)), u * 0.09); spot = Join(pill(0.956, 1.735), pill(1.78, 2.48));
            stripText = new Geometry[] { mark("1", 0.09), mark("A", 0.274), mark("S", 0.456), mark("F", 0.64), mark("W", 0.824), Sign("v", u, sx, t0 + u * 1.17), Sign("p", u * 0.62, sx, t0 + u * 1.326), Sign("s", u, sx, t0 + u * 1.488), mark("M", 1.644), KeyFont.Eye(sx, t0 + u * 1.044, u * 0.15), KeyFont.Text("\u16d2", u * 0.12, sx, t0 + u * 1.89, sw * 0.7), mark("1", 2.044), mark("2", 2.21), mark("3", 2.397) };
        }
        static Geometry Join(params Geometry[] a) { var g = new GeometryGroup { FillRule = FillRule.Nonzero }; foreach (var x in a) g.Children.Add(x); g.Freeze(); return g; }
        // Nebenzeichen: was die Kappenschrift nicht hat, kommt aus der Windows-Schrift
        static Geometry Small(string s, double u, double cx, double cy) { return KeyFont.Has(s) ? KeyFont.Text(s, u * 0.145, cx, cy, Math.Max(1, u * 0.024)) : Label(s, u * (s == "\u00b2" || s == "\u00b3" ? 0.24 : 0.205), cx, cy + (s == "\u00b2" || s == "\u00b3" ? u * 0.03 : 0), 1.12); }
        // Zeichen vorn an der Kante
        static Geometry Sign(string s, double u, double x, double y)
        {
            double a = u * 0.07;
            if (s == "o") { var e = new EllipseGeometry(new Point(x, y), a * 0.85, a * 0.85); e.Freeze(); return e; }
            if (s == "p") return Join(Poly(x - a * 1.7, y - a, x - a * 0.1, y, x - a * 1.7, y + a), R(new Rect(x + a * 0.35, y - a, a * 0.5, a * 2), 0), R(new Rect(x + a * 1.25, y - a, a * 0.5, a * 2), 0));
            if (s == "v") return Join(Poly(x - a * 0.95, y - a * 0.35, x - a * 0.5, y - a * 0.35, x + a * 0.15, y - a * 0.9, x + a * 0.15, y + a * 0.9, x - a * 0.5, y + a * 0.35, x - a * 0.95, y + a * 0.35), Poly(x + a * 0.5, y - a * 0.5, x + a * 0.85, y - a * 0.3, x + a * 0.85, y + a * 0.3, x + a * 0.5, y + a * 0.5));
            if (s == "s") { var l = new StreamGeometry(); using (var c = l.Open()) foreach (int d in new[] { -2, -1, 0, 1, 2 }) { double w = d * 0.72; c.BeginFigure(new Point(x + Math.Sin(w) * a * 0.75, y + a * 0.3 - Math.Cos(w) * a * 0.75), false, false); c.LineTo(new Point(x + Math.Sin(w) * a * 1.35, y + a * 0.3 - Math.Cos(w) * a * 1.35), true, false); } return Join(Poly(x - a * 0.5, y + a * 0.15, x + a * 0.5, y + a * 0.15, x + a * 0.75, y + a * 0.75, x - a * 0.75, y + a * 0.75), Stroke(l, Math.Max(0.8, u * 0.018))); }
            if (s == "G") return Join(Flag(x - a * 1.1, y, a * 0.95), KeyFont.Text("G", a * 1.7, x + a * 1.1, y, Math.Max(1, u * 0.022)));
            if (s == "m") { var g = Geometry.Parse("F1 M-10,10 C-11,-3 -7,-11 0,-11 C7,-11 11,-3 10,10 L5,10 L6.5,1 L-6.5,1 L-5,10 Z M-6,-2.5 L6,-2.5 C5,-6 3,-7.5 0,-7.5 C-3,-7.5 -5,-6 -6,-2.5 Z M-3,4 L3,4 L2,10 L-2,10 Z").Clone(); var t = new TransformGroup(); t.Children.Add(new ScaleTransform(a / 9, a / 9)); t.Children.Add(new TranslateTransform(x, y)); g.Transform = t; g.Freeze(); return g; }
            return Icon(s, u * 0.185, x, y);
        }
        static Geometry Stroke(Geometry g, double w, bool full = false) { var p = new Pen(Brushes.White, w) { StartLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Miter }; var o = g.GetWidenedPathGeometry(p); o.Freeze(); return o; }
        static Geometry Arrow(double x, double y, double w, bool hook)
        {
            var g = new StreamGeometry(); double a = w * 0.115, l = x - w / 2, t = Math.Max(1.3, w * 0.085);
            using (var c = g.Open()) { if (hook) { c.BeginFigure(new Point(x + w / 2, y - w * 0.19), false, false); c.LineTo(new Point(x + w / 2, y), true, false); } else c.BeginFigure(new Point(x + w / 2, y), false, false); c.LineTo(new Point(l + a * 1.8, y), true, false); }
            return Join(Stroke(g, t), Poly(l, y, l + a * 2.7, y - a, l + a * 2.2, y, l + a * 2.7, y + a));
        }
        static Geometry Chevron(double x, double y, double a, string d)
        {
            double dx = d == "Left" ? -1 : d == "Right" ? 1 : 0, dy = d == "Up" ? -1 : d == "Down" ? 1 : 0; var g = new StreamGeometry();
            using (var c = g.Open()) { c.BeginFigure(new Point(x - dx * a * 0.6 - dy * a, y - dy * a * 0.6 - dx * a), false, false); c.LineTo(new Point(x + dx * a * 0.6, y + dy * a * 0.6), true, false); c.LineTo(new Point(x - dx * a * 0.6 + dy * a, y - dy * a * 0.6 + dx * a), true, false); }
            return Stroke(g, Math.Max(1.4, a * 0.5));
        }
        static Geometry Glyphs(string s, Typeface face, double size, double cx, double cy, double wide)
        {
#pragma warning disable 618
            var t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Brushes.White);
#pragma warning restore 618
            var g = t.BuildGeometry(new Point(-t.WidthIncludingTrailingWhitespace / 2, -t.Height / 2)); var m = new TransformGroup(); m.Children.Add(new ScaleTransform(wide, 1)); m.Children.Add(new TranslateTransform(cx, cy));
            var o = new GeometryGroup { FillRule = FillRule.Nonzero, Transform = m }; o.Children.Add(g); o.Freeze(); return o;
        }
        // Die Kappenschrift ist breiter als jede Windows-Schrift, deshalb wird sie gestreckt
        static Geometry Label(string s, double size, double cx, double cy, double wide) { return Glyphs(s, Face, size, cx, cy, wide); }
        static Geometry Icon(string s, double size, double cx, double cy) { return Glyphs(s, Icons, size, cx, cy, 1); }
        static Geometry Iso(double x0, double y0, double x1, double y1, double xi, double yi, double q)
        {
            var g = new StreamGeometry(); var z = new Size(q, q);
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(x0 + q, y0), true, true); c.LineTo(new Point(x1 - q, y0), true, false); c.ArcTo(new Point(x1, y0 + q), z, 0, false, SweepDirection.Clockwise, true, false); c.LineTo(new Point(x1, y1 - q), true, false); c.ArcTo(new Point(x1 - q, y1), z, 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(xi + q, y1), true, false); c.ArcTo(new Point(xi, y1 - q), z, 0, false, SweepDirection.Clockwise, true, false); c.LineTo(new Point(xi, yi), true, false); c.LineTo(new Point(x0 + q, yi), true, false); c.ArcTo(new Point(x0, yi - q), z, 0, false, SweepDirection.Clockwise, true, false); c.LineTo(new Point(x0, y0 + q), true, false); c.ArcTo(new Point(x0 + q, y0), z, 0, false, SweepDirection.Clockwise, true, false);
            }
            g.Freeze(); return g;
        }
        static Geometry Tab(double x, double y, double w)
        {
            var g = new StreamGeometry(); double a = w * 0.2, h = w * 0.24, l = x - w / 2, r = x + w / 2;
            using (var c = g.Open()) foreach (int d in new[] { -1, 1 }) { double yy = y + d * h, tip = d < 0 ? l + w * 0.1 : r - w * 0.1, s = -d; c.BeginFigure(new Point(d < 0 ? r : l, yy), false, false); c.LineTo(new Point(tip, yy), true, false); c.BeginFigure(new Point(tip + s * a, yy - a), false, false); c.LineTo(new Point(tip, yy), true, false); c.LineTo(new Point(tip + s * a, yy + a), true, false); c.BeginFigure(new Point(d < 0 ? l : r, yy - a), false, false); c.LineTo(new Point(d < 0 ? l : r, yy + a), true, false); }
            return Stroke(g, Math.Max(1, w * 0.09));
        }
        static Geometry Shift(double x, double y, double a) { return Stroke(Poly(x, y - a, x + a * 1.05, y + a * 0.05, x + a * 0.5, y + a * 0.05, x + a * 0.5, y + a * 0.85, x - a * 0.5, y + a * 0.85, x - a * 0.5, y + a * 0.05, x - a * 1.05, y + a * 0.05), Math.Max(1, a * 0.28), true); }
        static Geometry Flag(double x, double y, double a) { var g = new GeometryGroup(); double s = a * 0.92; foreach (int i in new[] { -1, 0 }) foreach (int j in new[] { -1, 0 }) g.Children.Add(new RectangleGeometry(new Rect(x + i * a + (i == 0 ? a - s : 0), y + j * a + (j == 0 ? a - s : 0), s, s))); g.Freeze(); return g; }
        // Pro Bild aendern sich nur zwei winzige Farbbilder. Neu gezeichnet wird erst, wenn eine Taste gedrueckt wird oder die Groesse wechselt.
        public void Refresh()
        {
            var f = Frame; if (f == null) return; string st = State(); bool same = shown != null && st == stateNow;
            if (shown != f && !Same(shown, f)) { var c = new Color[Layout.Keys.Count]; for (int i = 0; i < f.Length; i++) c[Layout.Leds[i].Key] = Color.FromRgb(f[i].R, f[i].G, f[i].B); col = c; map.Fill(c); ink.Solid(c.Select(Ink).ToArray()); if (st.Length > Head) same = false; }
            shown = f; if (!same) { stateNow = st; InvalidateVisual(); }
        }
        // Die Schrift strahlt auf dem Foto heller als das Blech. Ist die Lampe aus, bleibt sie grau lesbar
        static Color Ink(Color c) { int m = Math.Max(c.R, Math.Max(c.G, c.B)); double t = 0.34 * Math.Min(1, m / 120.0); Func<byte, byte> f = v => (byte)Math.Max(m < 90 ? 90 - m * 0.5 : 0, v + (255 - v) * t); return Color.FromRgb(f(c.R), f(c.G), f(c.B)); }
        static bool Same(Rgb[] a, Rgb[] b) { if (a == null || a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i].R != b[i].R || a[i].G != b[i].G || a[i].B != b[i].B) return false; return true; }
        const int Head = 6; string State()
        {
            string t = (CapsOn != null && CapsOn() ? "1" : "0") + (MuteOn != null && MuteOn() ? "1" : "0") + (WinOn != null && WinOn() ? "1" : "0") + (NumOn != null && NumOn() ? "1" : "0") + (WheelMode != null ? (WheelMode() + 1).ToString() : "0") + "|";
            if (Pressed != null) for (int k = 0; k < Layout.Keys.Count; k++) if (Pressed(k)) t += k + ","; if (Tested != null && Tested.Count > 0) t += "t" + string.Join(",", Tested); return t;
        }

        void Cap(DrawingContext dc, int k, bool down) { dc.DrawGeometry(down ? TopDown : Top, TopPen, top[k]); Geometry g; string id = Layout.Keys[k].Id; if (id == "Space") dc.DrawGeometry(Weave, null, grain); if (id == "F" || id == "J" || id == "N5") { var b = top[k].Bounds; double w = unit * 0.17; dc.DrawRoundedRectangle(Dent, null, new Rect(b.X + (b.Width - w) / 2, b.Bottom - unit * 0.085, w, Math.Max(1.2, unit * 0.028)), 1, 1); } if (subs.TryGetValue(k, out g)) dc.DrawGeometry(Dim, null, g); }
        ImageSource Bake(double z, Action<DrawingContext> draw)
        {
            var v = new DrawingVisual(); using (var d = v.RenderOpen()) draw(d); var b = new RenderTargetBitmap((int)Math.Ceiling(ActualWidth * z), (int)Math.Ceiling(ActualHeight * z), 96 * z, 96 * z, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
        }
        // Einmal zeichnen und merken: die Kappen und eine Maske, wo die Tastenfarbe durchscheint
        void BakeAll()
        {
            double u = unit; var src = PresentationSource.FromVisual(this); double z = src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M11 : 1;
            var rim = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)); rim.Freeze();
            caps = Bake(z, dc =>
            {
                for (int k = 0; k < outer.Length; k++) if (outer[k] != null) { dc.DrawGeometry(Side, null, outer[k]); Cap(dc, k, false); }
                dc.DrawRoundedRectangle(Block, EdgePen, logoBox, u * 0.1, u * 0.1); dc.DrawGeometry(Badge, TopPen, badge);
                dc.DrawRoundedRectangle(WheelB, EdgePen, wheel, u * 0.06, u * 0.06); for (int i = 1; i < 12; i++) { double y = wheel.Y + wheel.Height * i / 12; dc.DrawLine(Ridge, new Point(wheel.X + 1, y), new Point(wheel.Right - 1, y)); }
                dc.DrawRoundedRectangle(StripTop, EdgePen, strip, strip.Width / 2, strip.Width / 2); dc.DrawGeometry(Strip, null, spot); foreach (var g in stripText) dc.DrawGeometry(StripDim, null, g);
            });
            var m = Bake(z, dc =>
            {
                for (int k = 0; k < outer.Length; k++)
                {
                    if (outer[k] == null) continue; Geometry g; var low = new LinearGradientBrush(Color.FromArgb(0, 255, 255, 255), Color.FromArgb((byte)(Open.Contains(Layout.Keys[k].Id) ? 84 : 34), 255, 255, 255), 90);
                    dc.DrawGeometry(rim, null, Geometry.Combine(outer[k], top[k], GeometryCombineMode.Exclude, null)); dc.PushClip(Geometry.Combine(front[k], top[k], GeometryCombineMode.Exclude, null)); dc.DrawGeometry(low, null, front[k]); dc.Pop();
                    if (labels.TryGetValue(k, out g)) dc.DrawGeometry(Brushes.White, null, g);
                }
                dc.DrawGeometry(Brushes.White, null, logo);
            });
            mask = new ImageBrush(m) { ViewboxUnits = BrushMappingMode.RelativeToBoundingBox, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, m.Width, m.Height), Stretch = Stretch.Fill }; mask.Freeze();
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
            if (outer == null) { Build(); BakeAll(); } if (Frame == null || col == null) return; double u = unit; var area = new Rect(ox, oy, Layout.Width * u, Layout.Height * u);
            dc.DrawRoundedRectangle(Case, CasePen, body, u * 0.2, u * 0.2); dc.DrawRoundedRectangle(Plate, null, plate, u * 0.1, u * 0.1);
            // Licht auf dem Blech: verwaschen, denn die Lampe sitzt unter der Kappe
            dc.PushOpacity(0.6); dc.DrawImage(map.Image, area); dc.Pop();
            dc.DrawImage(caps, new Rect(0, 0, caps.Width, caps.Height));
            var paint = new DrawingGroup { OpacityMask = mask }; RenderOptions.SetBitmapScalingMode(paint, BitmapScalingMode.NearestNeighbor); paint.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, caps.Width, caps.Height)))); paint.Children.Add(new ImageDrawing(ink.Image, area)); dc.DrawDrawing(paint);

            // Gedrueckte und getestete Tasten sind wenige, die kommen einzeln darueber
            for (int k = 0; k < outer.Length; k++)
            {
                if (outer[k] == null) continue; bool down = Pressed != null && Pressed(k), done = Tested != null && Tested.Contains(k); if (!down && !done) continue; var lit = new SolidColorBrush(Ink(col[k])); lit.Freeze(); Geometry g;
                if (down) { dc.DrawGeometry(Side, null, outer[k]); dc.PushTransform(new TranslateTransform(0, u * 0.05)); Cap(dc, k, true); if (labels.TryGetValue(k, out g)) dc.DrawGeometry(lit, null, g); }
                if (done && Hand) { dc.DrawGeometry(null, Mark, outer[k]); } else if (done) { var t = top[k].Bounds; dc.DrawEllipse(lit, null, new Point(t.Right - u * 0.1, t.Top + u * 0.1), u * 0.05, u * 0.05); }
                if (down) dc.Pop();
            }
            if (CapsOn != null && CapsOn()) dc.DrawGeometry(Brushes.White, null, stripText[1]); if (WinOn != null && WinOn()) dc.DrawGeometry(Brushes.White, null, stripText[4]); if (NumOn != null && NumOn()) dc.DrawGeometry(Brushes.White, null, stripText[0]);
            int wm = WheelMode == null ? -1 : WheelMode(); if (wm >= 0 && wm < 4) dc.DrawGeometry(Brushes.White, null, stripText[5 + wm]);
            if (MuteOn != null && MuteOn()) dc.DrawEllipse(Red, null, new Point(strip.X + strip.Width / 2, strip.Y + u * 1.757), u * 0.07, u * 0.035);
        }
        static readonly Pen Mark = Frozen(new Pen(Brushes.White, 2.4)); static Pen Frozen(Pen p) { p.Freeze(); return p; }
        static readonly Brush Red = U.Brush("#FF7A2A"), StripDim = U.Brush("#8C8C93"), StripTop = U.Brush("#333337");

        int Hit(Point p)
        {
            double x = (p.X - ox) / unit, y = (p.Y - oy) / unit;
            for (int k = 0; k < Layout.Keys.Count; k++) { var q = Layout.Keys[k]; if (x >= q.X && x < q.X + q.W && y >= q.Y && y < q.Y + q.H) return k; }
            return -1;
        }
        void Touch(Point p) { int k = Hit(p); if (k >= 0 && k != lastKey) { lastKey = k; if (Painted != null) Painted(k); } }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { if (!CanPaint) return; dragging = true; lastKey = -1; CaptureMouse(); Touch(e.GetPosition(this)); }
        protected override void OnMouseMove(MouseEventArgs e) { Cursor = CanPaint && Hit(e.GetPosition(this)) >= 0 ? Hand ? Cursors.Hand : Cursors.Pen : Cursors.Arrow; if (dragging) Touch(e.GetPosition(this)); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!dragging) return; dragging = false; ReleaseMouseCapture(); if (PaintDone != null) PaintDone(); }
    }

    // Farbwaehler als Aufklapp-Feld: fertige Farben, zwei Regler, Hex-Feld.
    public class ColorPopup : Popup
    {
        static readonly string[] Ready = {
            "#FFFFFF", "#FF0000", "#FF5A00", "#FFA000", "#FFE600", "#7CFF00", "#00FF40", "#00FFB0",
            "#00E5FF", "#0090FF", "#0030FF", "#5A00FF", "#9000FF", "#C800FF", "#FF00C8", "#FF2F7A" };

        public ColorPopup(UIElement at, string start, Action<string> live)
        {
            PlacementTarget = at; Placement = PlacementMode.Bottom; StaysOpen = false; AllowsTransparency = true; VerticalOffset = 6;
            double h, s, v; Rgb.Parse(start).ToHsv(out h, out s, out v);
            var hue = new Slider { Minimum = 0, Maximum = 360, Value = h, Foreground = Brushes.Transparent }; var sat = new Slider { Minimum = 0, Maximum = 1, Value = s, LargeChange = 0.1, SmallChange = 0.02, Foreground = Brushes.Transparent };
            var rainbow = new LinearGradientBrush { EndPoint = new Point(1, 0) };
            for (int i = 0; i <= 6; i++) rainbow.GradientStops.Add(new GradientStop(U.Color(Rgb.Hsv(i * 60, 1, 1).Hex), i / 6.0));
            hue.Background = rainbow;
            var hex = new TextBox { Text = start.ToUpperInvariant(), Width = 110, MaxLength = 7 };
            var sample = new Border { Width = 40, Height = 36, CornerRadius = new CornerRadius(7), Background = U.Brush(start), Margin = new Thickness(0, 0, 8, 0) };
            bool busy = false;
            Action<string, object> set = (c, from) =>
            {
                if (busy) return; busy = true;
                double a, b, d; Rgb.Parse(c).ToHsv(out a, out b, out d);
                if (from != hue && from != sat) { if (b > 0) hue.Value = a; sat.Value = b; }
                sat.Background = new LinearGradientBrush(Colors.White, U.Color(Rgb.Hsv(hue.Value, 1, 1).Hex), 0);
                if (from != hex) hex.Text = c; sample.Background = U.Brush(c); busy = false;
                if (from != this) live(c);
            };
            hue.ValueChanged += (o, e) => { if (!busy) { if (sat.Value < 0.05) { busy = true; sat.Value = 1; busy = false; } set(Rgb.Hsv(hue.Value, sat.Value, 1).Hex, hue); } };
            sat.ValueChanged += (o, e) => { if (!busy) set(Rgb.Hsv(hue.Value, sat.Value, 1).Hex, sat); };
            hex.TextChanged += (o, e) => { int n; string t = hex.Text.Trim(); if (!t.StartsWith("#")) t = "#" + t; if (t.Length == 7 && int.TryParse(t.Substring(1), NumberStyles.HexNumber, null, out n)) set(t.ToUpperInvariant(), hex); };

            var grid = new UniformGrid { Columns = 8, Margin = new Thickness(0, 0, 0, 10) };
            foreach (var c in Ready)
            {
                string cc = c; var b = U.Swatch(c, 28); b.Margin = new Thickness(2); b.ToolTip = c;
                b.Click += (o, e) => { set(cc, null); IsOpen = false; }; grid.Children.Add(b);
            }
            var box = new StackPanel { Width = 262 };
            box.Children.Add(grid); box.Children.Add(U.Hint("Farbton")); box.Children.Add(hue); box.Children.Add(U.Hint("Kräftig oder blass")); box.Children.Add(sat);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) }; row.Children.Add(sample); row.Children.Add(hex); box.Children.Add(row);
            Child = new Border { Child = box, Padding = new Thickness(14), CornerRadius = new CornerRadius(10), Background = U.Res("Erhoben"), BorderBrush = U.Res("Linie"), BorderThickness = new Thickness(1) };
            set(start.ToUpperInvariant(), this);
        }
    }

    public static class U
    {
        public static ResourceDictionary Dict;
        public static void Load() { if (Dict == null) using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Stil.xaml")) Dict = (ResourceDictionary)System.Windows.Markup.XamlReader.Load(s); }
        public static Brush Res(string k) { return (Brush)Dict[k]; }
        public static Color Color(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        public static Brush Brush(string hex) { var b = new SolidColorBrush(Color(hex)); b.Freeze(); return b; }

        public static TextBlock Txt(string s, double size, string res, bool bold)
        {
            return new TextBlock { Text = s, FontSize = size, Foreground = Res(res), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        }
        public static readonly FontFamily Schild = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        public static TextBlock Head(string s) { var t = Txt(s, 22, "Text", true); t.FontFamily = Schild; t.Margin = new Thickness(0, 0, 0, 3); return t; }
        public static TextBlock Sub(string s) { var t = Txt(s, 14, "Leise", false); t.Margin = new Thickness(0, 0, 0, 16); t.MaxWidth = 720; t.HorizontalAlignment = HorizontalAlignment.Left; return t; }
        public static TextBlock Small(string s) { var t = Txt(s, 14, "Text", true); t.Margin = new Thickness(0, 18, 0, 8); return t; }
        public static TextBlock Hint(string s) { return Txt(s, 13, "Leise", false); }
        public static TextBlock Icon(string glyph, double size, string res) { var t = Txt(glyph, size, res, false); t.FontFamily = Icons; t.VerticalAlignment = VerticalAlignment.Center; return t; }

        // Eine gezeichnete Taste, damit man sofort sieht, welche gemeint ist
        public static Border Cap(string label, string color = null)
        {
            var t = Txt(label, 14, "Text", true); t.FontFamily = new FontFamily("Bahnschrift, Segoe UI"); t.FontWeight = FontWeights.Normal; t.TextWrapping = TextWrapping.NoWrap; if (color != null) t.Foreground = Brush(color); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(8, 0, 8, 1);
            return new Border { Child = new Border { Child = t, Background = Res("Kappe"), CornerRadius = new CornerRadius(3), Margin = new Thickness(3, 1, 3, 5) }, Background = Brush("#111112"), CornerRadius = new CornerRadius(5), MinWidth = 34, Height = 31, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
        }
        public static StackPanel Caps(string combo)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal }; var parts = combo.Split(new[] { " + " }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++) { var c = Cap(parts[i]); c.Margin = new Thickness(i == 0 ? 0 : 5, 0, 0, 0); p.Children.Add(c); } return p;
        }
        // Flaeche, die zusammengehoerige Zeilen buendelt
        public static Border Panel(params UIElement[] e)
        {
            var s = Stack(e); if (s.Children.Count > 0) { var last = s.Children[s.Children.Count - 1] as Border; if (last != null && last.Tag as string == "zeile") last.BorderThickness = new Thickness(0); }
            return new Border { Child = s, Margin = new Thickness(0, 0, 0, 18) };
        }

        public static Button Btn(string s, Action a, bool main = false)
        {
            var b = new Button { Content = s, Style = (Style)Dict[main ? "Haupt" : "Knopf"], Margin = new Thickness(0, 0, 8, 8) };
            b.Click += (o, e) => a(); return b;
        }
        public static Button Chip(string s, bool on, Action a)
        {
            var b = Btn(s, a, on); b.Padding = new Thickness(13, 7, 13, 7); return b;
        }
        public static Button Swatch(string hex, double size)
        {
            var t = new ControlTemplate(typeof(Button)); var f = new FrameworkElementFactory(typeof(Border));
            f.SetValue(Border.CornerRadiusProperty, new CornerRadius(size * 0.24)); f.SetValue(Border.BorderThicknessProperty, new Thickness(1)); f.SetValue(Border.BorderBrushProperty, Brush("#55FFFFFF"));
            f.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            t.VisualTree = f;
            return new Button { Template = t, Width = size, Height = size, Background = Brush(hex), Cursor = Cursors.Hand, FocusVisualStyle = (Style)Dict["Fokus"], ToolTip = "Farbe ändern" };
        }
        // Farbfeld, das beim Klick den Farbwaehler oeffnet
        public static Button Picker(string hex, double size, Action<string> live, Action done)
        {
            string cur = hex; var b = Swatch(hex, size);
            b.Click += (o, e) =>
            {
                var p = new ColorPopup(b, cur, c => { cur = c; b.Background = Brush(c); live(c); });
                p.Closed += (x, y) => { if (done != null) done(); }; p.IsOpen = true;
            };
            return b;
        }
        public static CheckBox Switch(bool on, Action<bool> a)
        {
            var c = new CheckBox { IsChecked = on, Style = (Style)Dict["Schalter"], VerticalAlignment = VerticalAlignment.Center };
            c.Click += (o, e) => a(c.IsChecked == true); return c;
        }
        // Eine Zeile: links Text, rechts Bedienelemente
        public static Border Row(string title, string info, params UIElement[] right) { return KeyRow(null, title, info, right); }
        public static Border KeyRow(FrameworkElement cap, string title, string info, params UIElement[] right)
        {
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = cap == null ? GridLength.Auto : new GridLength(Math.Max(98, cap.MinWidth)) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (cap != null) g.Children.Add(cap);
            var l = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 20, 0) };
            var head = new DockPanel { LastChildFill = false }; var name = Txt(title, 15, "Text", true); bool show = !string.IsNullOrEmpty(info) && info[0] == '!';
            if (!string.IsNullOrEmpty(info) && !show) { var i = M.Info(info); DockPanel.SetDock(i, Dock.Right); head.Children.Add(i); head.LastChildFill = true; head.HorizontalAlignment = HorizontalAlignment.Left; } head.Children.Add(name); l.Children.Add(head); if (show) l.Children.Add(Hint(info.Substring(1)));
            var r = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var e in right) { var fe = (FrameworkElement)e; fe.Margin = new Thickness(10, 0, 0, 0); fe.VerticalAlignment = VerticalAlignment.Center; r.Children.Add(e); }
            Grid.SetColumn(l, 1); Grid.SetColumn(r, 2); g.Children.Add(l); g.Children.Add(r);
            return new Border { Child = g, Padding = new Thickness(0, 12, 0, 12), BorderBrush = Res("Linie"), BorderThickness = new Thickness(0, 0, 0, 1), Tag = "zeile" };
        }
        public static WrapPanel Wrap(params UIElement[] e) { var w = new WrapPanel(); foreach (var x in e) w.Children.Add(x); return w; }
        public static StackPanel Stack(params UIElement[] e) { var w = new StackPanel(); foreach (var x in e) w.Children.Add(x); return w; }
        public static Brush Gradient(IEnumerable<string> colors)
        {
            var c = colors.ToList(); if (c.Count == 1) return Brush(c[0]);
            var g = new LinearGradientBrush { EndPoint = new Point(1, 0) };
            for (int i = 0; i < c.Count; i++) g.GradientStops.Add(new GradientStop(Color(c[i]), i / (double)(c.Count - 1)));
            g.Freeze(); return g;
        }
    }
}
