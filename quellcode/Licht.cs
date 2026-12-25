// Einstellungen, Profile, Effekte und die Schleife, die Farben an die Tastatur schickt.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

namespace Cockpit
{
    public class Profile
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Effect { get; set; }
        public List<string> Colors { get; set; }
        public int Speed { get; set; }
        public int Brightness { get; set; }
        public string Direction { get; set; }
        public bool Flash { get; set; }
        public string FlashColor { get; set; }
        public Dictionary<string, string> Paint { get; set; }
        public string MusicStyle { get; set; }
        public int Lift { get; set; }               // hellt dunkle Farben aus SignalRGB auf
        public bool Cover { get; set; }             // Farben vom Cover des laufenden Songs

        public Profile()
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 8); Name = "Neu"; Effect = "Farbwechsel"; Colors = new List<string>();
            Speed = 35; Lift = 60; Brightness = 100; Direction = "Rechts"; FlashColor = "#FFFFFF"; MusicStyle = "Puls"; Paint = new Dictionary<string, string>();
        }
        public Profile Copy()
        {
            return new Profile { Name = Name + " Kopie", Effect = Effect, Colors = Colors.ToList(), Speed = Speed, Brightness = Brightness, Direction = Direction, Flash = Flash, FlashColor = FlashColor, MusicStyle = MusicStyle, Cover = Cover, Lift = Lift, Paint = new Dictionary<string, string>(Paint) };
        }
    }

    public class GameRule { public string Process { get; set; } public string ProfileId { get; set; } public int Tap { get; set; } }     // ProfileId leer = Licht so lassen. Tap: 0 so lassen, 1 an, 2 aus
    public class OwnCombo { public string Keys { get; set; } public string Text { get; set; } }

    // Ein Profil: welche Lichter dabei sind, in dieser Reihenfolge
    public class LightSet { public string Id { get; set; } public string Name { get; set; } public List<string> Items { get; set; } public string Last { get; set; } }

    public class Config
    {
        public List<LightSet> Sets { get; set; } public string SetId { get; set; } public string Logo { get; set; }     // SetId leer = alle Lichter
        public bool WheelLight { get; set; } public int WheelMode { get; set; } public int WheelUp { get; set; }     // Modus: 0 Lautstaerke, 1 Musik, 2 Helligkeit, 3 Scrollen, -1 unbekannt. Up: 4 = Richtung getauscht
        public List<KeyRule> Rules { get; set; } public bool KeysPause { get; set; }     // KeysPause: alter Schalter fuer alle, jetzt hat jede Taste ihren eigenen (KeyRule.Game)
        public string WheelFn { get; set; } public string WheelA { get; set; } public string WheelB { get; set; }     // eigene Rad-Funktion, A hoch, B runter
        public bool FwOn { get; set; } public string FwOwn { get; set; } public string FwNew { get; set; } public string FwSeen { get; set; } public string FwDay { get; set; }     // Firmware: melden, eigene, neueste, schon gemeldet, naechster Blick
        public int Tap { get; set; } public bool TapOn { get; set; } public string TapColor { get; set; } public bool TapFlash { get; set; } public int TapBack { get; set; }     // Speed Tap: -1 unbekannt, 0 aus, 1 an. TapOn = Farbe dauerhaft, TapFlash = nur kurz beim Umschalten, TapBack = Stand vor dem Spiel
        public void TapReset() { TapOne = "spnext"; TapTwo = "spprev"; TapThree = "spplay"; TapHold = "spopen"; }     // Druecken am Spotify-Rad ab Werk
        public string StoreFx { get; set; } public string StoreColor { get; set; } public string Stored { get; set; } public bool WheelGame { get; set; } public string TapOne { get; set; } public string TapTwo { get; set; } public string TapThree { get; set; } public string TapHold { get; set; }     // Licht in der Tastatur, Stored = zuletzt gespeichert. WheelGame = Spotify-Rad auch im Spiel
        public List<Profile> Profiles { get; set; }
        public string ActiveId { get; set; }
        public bool LightOn { get; set; }
        public bool CapsOn { get; set; } public string CapsColor { get; set; } public bool CapsLetters { get; set; }
        public bool WinLockOn { get; set; } public string WinLockColor { get; set; }
        public bool NumOn { get; set; } public string NumColor { get; set; }
        public bool MicOn { get; set; } public string MicColor { get; set; } public string MicStyle { get; set; }
        public bool SoundOn { get; set; } public string SoundColor { get; set; }
        public bool VolumeBar { get; set; } public string VolumeColor { get; set; }
        public bool Overlay { get; set; }
        public int Light { get; set; }             // ganze Tastatur, 0 bis 100, liegt ueber der Helligkeit der Profile
        public bool FnArrows { get; set; }
        public int RightAt { get; set; }           // gelernte Stelle der Rechts-Taste in der Tastenmeldung, 0 = noch nicht
        public List<string> MicIds { get; set; }
        public List<string> MicCombo { get; set; }
        public bool MicKeyOn { get; set; }
        public List<GameRule> Games { get; set; }
        public List<OwnCombo> Own { get; set; }
        public int MusicPower { get; set; }       // -5 bis +5, 0 = wie gemessen
        public string MusicSource { get; set; }   // "auto", "alle" oder Programmname
        public int Stand { get; set; }             // welche neuen Profile schon ergaenzt wurden
        public int IdleMinutes { get; set; }
        public bool StartHidden { get; set; }
        public bool Hotkeys { get; set; }
        public List<string> Off { get; set; }     // ausgeschaltete Kategorien
        public bool IgnoreSignal { get; set; }
        public bool TrayHintShown { get; set; }

        public Config()
        {
            Profiles = new List<Profile>(); LightOn = true;
            CapsOn = true; CapsColor = "#FFFFFF"; NumColor = "#00E5FF"; WinLockOn = true; WinLockColor = "#FF2020";
            MicOn = true; MicColor = "#FFFFFF"; MicStyle = "F5"; SoundOn = true; SoundColor = "#FF2020";
            TapReset(); VolumeBar = true; VolumeColor = "#FFFFFF"; Overlay = true; MicKeyOn = true; Light = 100; FnArrows = true; WheelLight = true; WheelMode = -1; Sets = new List<LightSet>(); SetId = ""; Logo = "maske"; MusicSource = "auto"; Rules = new List<KeyRule>(); Off = new List<string>(); KeysPause = true; WheelFn = "scroll"; WheelA = ""; WheelB = ""; Tap = -1; TapOn = true; TapColor = "#FFFFFF"; TapFlash = true; TapBack = -1; StoreFx = "Fest"; StoreColor = "#9000FF"; Stored = ""; WheelGame = true; FwOn = true; FwOwn = FwNew = FwSeen = FwDay = "";
            MicIds = new List<string>(); MicCombo = new List<string>(); Games = new List<GameRule>(); Own = new List<OwnCombo>();
        }

        public Profile Active { get { return Profiles.FirstOrDefault(p => p.Id == ActiveId) ?? Profiles[0]; } }

        public LightSet Set() { return Sets.FirstOrDefault(s => s.Id == SetId); }
        public List<Profile> InSet() { var s = Set(); var l = s == null ? Profiles : s.Items.Select(i => Profiles.FirstOrDefault(p => p.Id == i)).Where(p => p != null).ToList(); return l.Count == 0 ? Profiles : l; }

        static Profile P(string id, string name, string effect, int speed, string dir, params string[] colors)
        {
            return new Profile { Id = id, Name = name, Effect = effect, Speed = speed, Direction = dir, Colors = colors.ToList() };
        }

        static Profile Equalizer() { var p = P("eq", "Equalizer", "Musik", 40, "Rechts", "#5A00E0", "#A000FF", "#FF2FA8", "#FFB020"); p.MusicStyle = "Equalizer"; return p; }
        static Profile Music2() { var p = P("musik2", "Musik 2", "Musik", 40, "Rechts", "#FF0060", "#FF7A00", "#FFE600", "#00FF90", "#00C8FF", "#7A00FF", "#FF00D0"); p.MusicStyle = "Live"; return p; }
        static Profile Slow() { return P("langsam", "Langsamer Wechsel", "Farbwechsel", 11, "Rechts", "#0040FF", "#7A00FF", "#E000FF", "#FF0050", "#FF6A00", "#FFD000", "#00E050", "#00D0FF"); }
        static Profile FromCover() { var p = P("cover", "Song-Cover", "Fließen", 35, "Rechts", "#9000FF", "#FF2FA8", "#00C8FF", "#FF2FA8"); p.Cover = true; return p; }
        static Profile FromSignal() { return P("signal", "SignalRGB", "SignalRGB", 30, "Rechts", "#9000FF"); }
        public static List<Profile> Defaults()
        {
            string[] rainbow = { "#FF0000", "#FF8000", "#FFFF00", "#00FF00", "#00FFFF", "#0040FF", "#C000FF" };
            var list = new List<Profile>
            {
                P("wechsel", "Farbwechsel", "Farbwechsel", 30, "Rechts", rainbow),
                Slow(),
                P("lila", "Geiles Lila", "Fest", 30, "Rechts", "#9000FF"),
                P("lilawelle", "Lila Welle", "Welle", 35, "Rechts", "#6A00FF", "#D000FF", "#FF2FA8", "#D000FF"),
                P("regenbogen", "Regenbogen", "Welle", 40, "Rechts", rainbow),
                P("polar", "Polarlicht", "Fließen", 35, "Rechts", "#00FF90", "#00C8FF", "#7A20FF", "#00E0B0"),
                P("lava", "Lava", "Fließen", 45, "Rechts", "#FF1500", "#FF5A00", "#FFA000", "#FF2A00"),
                P("ozean", "Ozean", "Welle", 30, "Diagonal", "#0050FF", "#00B4FF", "#00FFD0", "#00B4FF"),
                P("kreisel", "Kreisel", "Kreisel", 40, "Rechts", rainbow),
                P("musik", "Musik", "Musik", 40, "Rechts", "#5A00D0", "#FF30E0", "#30E0FF"),
                Music2(),
                Equalizer(),
                FromCover(),
                P("zocken", "Zocken", "Fest", 30, "Rechts", "#7000FF"),
                P("bereiche", "Bunte Bereiche", "Fest", 30, "Rechts", "#FF1E1E"),
                P("schreiben", "Schreiben (hell)", "Fest", 30, "Rechts", "#FFF0E0"),
                FromSignal(),
            };
            var z = list.First(p => p.Id == "zocken");
            Set(z, "WASD", "#FFFFFF"); foreach (var k in "Q E R F LShift LCtrl Space Tab".Split(' ')) z.Paint[k] = "#00E5FF";
            foreach (var k in "1 2 3 4 5 6".Split(' ')) z.Paint[k] = "#FF9A00";
            var b = list.First(p => p.Id == "bereiche");
            Set(b, "F-Reihe", "#FF8A00"); Set(b, "Zahlen", "#FF8A00"); Set(b, "Ziffernblock", "#A020FF");
            Set(b, "WASD", "#FFFFFF"); Set(b, "Pfeile", "#FFFFFF"); foreach (var k in "Esc Enter Space Back".Split(' ')) b.Paint[k] = "#00FFD0";
            return list;
        }
        static void Set(Profile p, string group, string color) { foreach (var k in Layout.Group(group)) p.Paint[k] = color; }

        // Speichern: erst Nebendatei, dann austauschen, damit bei einem Absturz nichts verloren geht.
        public static Config Load(string file)
        {
            Config c = null;
            foreach (var f in new[] { file, file + ".alt" })
            {
                try { if (File.Exists(f)) { c = Json.Read<Config>(File.ReadAllText(f)); break; } }
                catch (Exception) { c = null; }
            }
            bool old = c != null; if (c == null) c = new Config(); int had = c.Stand;
            if (c.Profiles == null || c.Profiles.Count == 0) { c.Profiles = Defaults(); c.ActiveId = "wechsel"; c.Stand = 6; }
            if (c.Stand < 2) { if (!c.Profiles.Any(p => p.Id == "eq")) { int i = c.Profiles.FindIndex(p => p.Id == "musik"); c.Profiles.Insert(i < 0 ? c.Profiles.Count : i + 1, Equalizer()); } c.Stand = 2; }
            if (c.Stand < 3) { if (!c.Profiles.Any(p => p.Id == "signal")) c.Profiles.Add(FromSignal()); c.Stand = 3; }
            if (c.Stand < 4) { if (!c.Profiles.Any(p => p.Id == "musik2")) { int i = c.Profiles.FindIndex(p => p.Id == "musik"); c.Profiles.Insert(i < 0 ? c.Profiles.Count : i + 1, Music2()); } c.Stand = 4; }
            if (c.Stand < 5)
            {
                if (!c.Profiles.Any(p => p.Id == "langsam")) c.Profiles.Insert(c.Profiles.FindIndex(p => p.Id == "wechsel") + 1, Slow());
                if (!c.Profiles.Any(p => p.Id == "cover")) { int i = c.Profiles.FindIndex(p => p.Id == "eq"); c.Profiles.Insert(i < 0 ? c.Profiles.Count : i + 1, FromCover()); }
                c.Stand = 5;
            }
            if (c.Stand < 6) { foreach (var p in c.Profiles) if (p.Id == "musik2" && p.MusicStyle == "Show") p.MusicStyle = "Live"; c.Stand = 6; }
            if (c.Sets == null) c.Sets = new List<LightSet>(); foreach (var s in c.Sets) if (s.Items == null) s.Items = new List<string>();
            if (c.Stand < 7) { bool known = c.Profiles.Any(p => p.Id == "langsam"); c.Sets.Add(new LightSet { Id = "main", Name = "Main", Items = new List<string> { "musik", "signal", "langsam" }.Where(i => c.Profiles.Any(p => p.Id == i)).ToList() }); if (old && known) c.SetId = "main"; c.Stand = 7; }
            if (c.Rules == null) c.Rules = new List<KeyRule>(); c.Rules.RemoveAll(x => x == null || KeyTools.Keys(x.Key).Any(k => !Layout.ById.ContainsKey(k)) || KeyTools.Keys(x.Key).Length == 0 && !KeyTools.Lone(x) && x.Kind != "makro"); if (c.Stand < 8) { if (had < 8) foreach (var x in c.Rules) { x.Game = true; if (KeyTools.Keys(x.Key).Length > 1 && (x.Mods & 3) == 3) { x.Mods &= ~2; x.Right = true; } } c.Stand = 8; } if (c.Off == null) c.Off = new List<string>(); foreach (var x in c.Rules) if (x.Key == null) x.Key = "";
            if (c.MicCombo == null || c.MicCombo.All(x => KeyTools.ModOfScan(x) != 0)) c.MicCombo = new List<string> { "E05B", "38", "32" };   // Win + Alt + M
            foreach (var p in c.Profiles) { if (p.Paint == null) p.Paint = new Dictionary<string, string>(); if (p.Colors == null || p.Colors.Count == 0) p.Colors = new List<string> { "#9000FF" }; }
            return c;
        }
        public void Save(string file)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string json = Json.Write(this), tmp = file + ".neu";
                File.WriteAllText(tmp, json);
                if (File.Exists(file)) File.Replace(tmp, file, file + ".alt"); else File.Move(tmp, file);
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    public static class Effects
    {
        public static readonly string[] Names = { "Farbwechsel", "Fest", "Welle", "Fließen", "Kreisel", "Ringe", "Atmen", "Verlauf", "Musik", "SignalRGB" };
        public static readonly string[] Directions = { "Rechts", "Links", "Hoch", "Runter", "Diagonal" };
        public static bool HasSpeed(string e) { return e != "Fest" && e != "Verlauf" && e != "SignalRGB"; }
        public static bool HasDirection(string e) { return e == "Welle" || e == "Verlauf" || e == "Kreisel" || e == "Ringe"; }

        public static double Rate(int speed) { double s = speed / 100.0; return 0.002 + s * s * 0.7; }

        public static Rgb Pal(Rgb[] c, double p)
        {
            p -= Math.Floor(p); double f = p * c.Length; int i = (int)f % c.Length;
            return Rgb.Mix(c[i], c[(i + 1) % c.Length], f - Math.Floor(f));
        }
        // Farbverlauf ueber alle Farben ausser der ersten
        static Rgb Pal2(Rgb[] c, double t) { double f = Math.Max(0, Math.Min(0.999, t)) * (c.Length - 2); int i = (int)f; return Rgb.Mix(c[1 + i], c[Math.Min(2 + i, c.Length - 1)], f - i); }
        static double Along(string dir, double x, double y)
        {
            switch (dir) { case "Links": return -x; case "Hoch": return -y * 0.45; case "Runter": return y * 0.45; case "Diagonal": return x * 0.8 + y * 0.3; default: return x; }
        }

        // phase = aufgelaufene Umdrehungen, level = Musikpegel 0..1
        public static readonly string[] MusicStyles = { "Puls", "Equalizer", "Welle", "Live", "Show", "Explosion", "Laser", "Strudel", "Feuer" };
        public static Rgb At(Profile p, Rgb[] c, double phase, MusicFrame m, double x, double y)
        {
            Rgb r;
            double dx = x - 0.5, dy = (y - 0.5) * 0.35;
            bool back = p.Direction == "Links" || p.Direction == "Runter";
            switch (p.Effect)
            {
                case "Farbwechsel": r = Pal(c, phase); break;
                case "Welle": r = Pal(c, Along(p.Direction, x, y) - phase + 100); break;
                case "Kreisel": r = Pal(c, Math.Atan2(dy, dx) / (2 * Math.PI) + (back ? phase : -phase) + 1); break;
                case "Ringe": r = Pal(c, Math.Sqrt(dx * dx + dy * dy) * 1.8 + (back ? phase : -phase) + 1); break;
                case "Fließen":
                    double q = phase * 2 * Math.PI;
                    double n = Math.Sin(x * 7 + q) + Math.Sin(y * 3.1 - q * 0.7 + x * 3) + Math.Sin((x + y) * 5 + q * 0.4);
                    r = Pal(c, n / 6 + 0.5 + phase * 0.25); break;
                case "Atmen": r = Pal(c, Math.Floor(phase) / c.Length).Scale(0.5 + 0.5 * (0.5 - 0.5 * Math.Cos(phase * 2 * Math.PI))); break;
                case "Verlauf":
                    double g = p.Direction == "Hoch" || p.Direction == "Runter" ? y : p.Direction == "Diagonal" ? (x * 0.75 + y * 0.25) : x;
                    if (p.Direction == "Links" || p.Direction == "Hoch") g = 1 - g;
                    g *= c.Length - 1; int i = Math.Min((int)g, c.Length - 1);
                    r = Rgb.Mix(c[i], c[Math.Min(i + 1, c.Length - 1)], g - i); break;
                case "Musik":
                    if (Array.IndexOf(BeatEffects.Styles, p.MusicStyle) >= 0) { r = BeatEffects.At(p.MusicStyle, c, m, x, y); break; }
                    // Grundfarbe bleibt immer an, die Musik malt darueber.
                    double d = Math.Abs(dx) * 2, on, tone = d;
                    if (p.MusicStyle == "Equalizer") { double up = 1 - y; on = m.Bands[Math.Min(MusicListener.N - 1, (int)(x * MusicListener.N))] * 1.15; on = on < 0.04 ? 0 : Math.Max(0, Math.Min(1, (on - up) * 7 + 0.6)); tone = up; }
                    else if (p.MusicStyle == "Welle") on = Math.Min(1, m.Ago(d * 24) * 1.25);
                    else on = Math.Max(0, Math.Min(1, (m.Level * 1.1 - d) * 6));
                    Rgb hot = c.Length > 2 ? Pal2(c, tone) : c.Length > 1 ? c[1] : new Rgb(255, 255, 255);
                    r = Rgb.Mix(c[0].Scale(0.7), hot, on); break;
                default: r = c[0]; break;
            }
            // Jede Taste bleibt lesbar: nie dunkler als etwa ein Drittel.
            int top = r.Max;
            if (top > 0 && top < 85) r = r.Scale(85.0 / top);
            return r;
        }
    }

    public class Engine
    {
        public readonly Config Cfg;
        public readonly AudioWatcher Audio;
        public readonly KeyboardDevice Device = new KeyboardDevice();
        public readonly bool Offline;                    // Testlauf: nichts an die Tastatur schicken
        public Rgb[] Frame = new Rgb[Layout.Leds.Count];  // letzter Stand, auch fuer die Vorschau
        public volatile bool Caps, Num, SignalActive, WinLock;
        public volatile bool Sending; double resendUntil, lightNow = -1; readonly AutoResetEvent wake = new AutoResetEvent(false);
        // Sofort reagieren und das Bild kurz immer wieder schicken, falls die Tastatur selbst etwas umschaltet
        public void Nudge() { resendUntil = Now + 0.4; wake.Set(); }
        double holdUntil = -1; public void Hold(double seconds) { holdUntil = Now + seconds; wake.Set(); }     // kurz nichts schicken, damit man den eingebauten Effekt sieht
        int winAt = Environment.TickCount - 100000; public void WinFlash() { winAt = Environment.TickCount; Nudge(); }     // gesperrte Windows-Taste leuchtet nur kurz auf
        double tapShow = -1; public void TapChanged() { tapShow = Now + 2; Nudge(); }     // kurz A und D zeigen: an in Wunschfarbe, aus in Rot
        public volatile string AutoProfileId;            // von der Spiele-Erkennung
        public volatile int Battery = -1; public volatile bool Charging;

        readonly double[] pressed = Enumerable.Repeat(-100.0, Layout.Keys.Count).ToArray();
        volatile string[] show; double showUntil; double capsTest, micTest, soundTest, volTest, winTest, tapTest;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Dictionary<string, Rgb> parsed = new Dictionary<string, Rgb>();
        Thread thread; volatile bool stop; double phase; public readonly MusicListener Music = new MusicListener(); public readonly MusicFrame Sound = new MusicFrame(); public readonly SignalBridge Signal = new SignalBridge(); public readonly Mirror Mirror = new Mirror(); public readonly CoverReader Cover = new CoverReader(); string phaseOf; Rgb[] coverNow;

        public Engine(Config c, AudioWatcher a, bool offline) { Cfg = c; Audio = a; Offline = offline; Device.Stored = () => Cfg.Stored; Music.Source = () => Cfg.MusicSource; Cover.Prefer = () => Cfg.MusicSource ?? "auto"; }
        public double Now { get { return clock.Elapsed.TotalSeconds; } }

        public Profile Current
        {
            get { string id = AutoProfileId; if (id != null) { var p = Cfg.Profiles.FirstOrDefault(x => x.Id == id); if (p != null) return p; } return Cfg.Active; }
        }

        public void Start() { thread = new Thread(Loop) { IsBackground = true, Name = "Licht", Priority = ThreadPriority.BelowNormal }; thread.Start(); Music.Start(); Signal.Start(); Cover.Start(); if (!Offline) Mirror.Start(); }
        bool release = true;
        // Bei der Uebergabe an den anderen Kern bleibt das letzte Bild einfach stehen
        public void Stop(bool giveBack = true) { release = giveBack; stop = true; Music.Stop(); Signal.Stop(); Cover.Stop(); Mirror.Stop(); if (thread != null) thread.Join(1500); }

        public void KeyDown(int key) { pressed[key] = Now; }
        public void ShowKeys(string[] ids, double seconds) { showUntil = Now + seconds; show = ids; }
        public void Test(string what) { double t = Now + 3; if (what == "caps") capsTest = t; if (what == "mic") micTest = t; if (what == "sound") soundTest = t; if (what == "volume") volTest = t; if (what == "winlock") winTest = t; if (what == "tap") tapTest = t; }

        Rgb Col(string hex) { Rgb r; if (!parsed.TryGetValue(hex, out r)) parsed[hex] = r = Rgb.Parse(hex); return r; }

        // Statusfarbe muss sich vom Untergrund abheben, sonst sieht man sie nicht.
        static Rgb Visible(Rgb want, Rgb under)
        {
            if (Rgb.Distance(want, under) > 130) return want;
            var white = new Rgb(255, 255, 255); var red = new Rgb(255, 0, 0);
            return Rgb.Distance(white, under) > Rgb.Distance(red, under) ? white : red;
        }

        // Dunkle Farben heller, helle bleiben, der Farbton bleibt gleich. Echtes Schwarz bleibt aus.
        public static Rgb Lifted(Rgb c, double f)
        {
            if (f <= 0 || c.Max < 3) return c; double t = c.Max / 255.0, low = 0.3 * f * Math.Min(1, c.Max / 12.0); return c.Scale((low + (1 - low) * Math.Pow(t, 1 - 0.6 * f)) / t);
        }
        // Neues Lied: weich zu den neuen Farben hinueber
        static Rgb[] Toward(Rgb[] a, Rgb[] b, double f)
        {
            var r = new Rgb[b.Length]; for (int i = 0; i < r.Length; i++) r[i] = Rgb.Distance(a[i], b[i]) < 14 ? b[i] : new Rgb(Step(a[i].R, b[i].R, f), Step(a[i].G, b[i].G, f), Step(a[i].B, b[i].B, f)); return r;
        }
        static byte Step(int a, int b, double f) { int d = (int)Math.Round((b - a) * f); if (d == 0 && a != b) d = Math.Sign(b - a); return (byte)(a + d); }

        public Rgb[] Render(double now, double dt)
        {
            Profile p = Current;
            var paint = p.Paint; var colors = p.Colors.ToArray().Select(Col).ToArray();
            if (colors.Length == 0) colors = new[] { new Rgb(144, 0, 255) };
            if (phaseOf != p.Id) { phaseOf = p.Id; phase = 0; coverNow = null; }     // jedes Profil beginnt bei seiner ersten Farbe
            var cov = Cover.Colors; if (p.Cover && cov != null) colors = coverNow = coverNow == null ? cov : Toward(coverNow, cov, Math.Min(1, dt * 2.2));
            phase += dt * Effects.Rate(p.Speed) * (p.Effect == "Atmen" ? 1.6 : 1);
            double bright = Math.Max(5, Math.Min(100, p.Brightness)) / 100.0;

            var ext = p.Effect == "SignalRGB" && Signal.Fresh ? Signal.Colors : null;
            var outp = new Rgb[Layout.Leds.Count];
            for (int i = 0; i < outp.Length; i++)
            {
                var l = Layout.Leds[i]; string id = Layout.Keys[l.Key].Id, hex;
                Rgb r = paint.TryGetValue(id, out hex) ? Col(hex) : ext != null ? Lifted(ext[i], p.Lift / 100.0) : Effects.At(p, colors, phase, Sound, l.X, l.Y);
                r = r.Scale(bright);
                if (p.Flash) { double a = now - pressed[l.Key]; if (a < 0.45) r = Rgb.Mix(Col(p.FlashColor), r, a / 0.45); }
                outp[i] = r;
            }

            Action<string, string> mark = (id, hex) =>
            {
                int k = Layout.ById[id];
                for (int i = 0; i < outp.Length; i++) if (Layout.Leds[i].Key == k) outp[i] = Visible(Col(hex), outp[i]);
            };

            bool mic = (Cfg.MicOn && Audio.MicMuted) || now < micTest;
            if (mic && Cfg.MicStyle == "Alles") for (int i = 0; i < outp.Length; i++) outp[i] = new Rgb(255, 0, 0).Scale(bright);
            if (Cfg.WinLockOn && WinLock && unchecked(Environment.TickCount - winAt) < 1500 || now < winTest) mark("Win", Cfg.WinLockColor);
            if (now < tapShow && (Cfg.TapOn || Cfg.TapFlash) || now < tapTest || Cfg.TapOn && Cfg.Tap == 1) { string tc = Cfg.Tap == 1 || now < tapTest ? Cfg.TapColor : "#FF2020"; mark("A", tc); mark("D", tc); }
            if (Cfg.NumOn && Num) mark("Num", Cfg.NumColor);
            if ((Cfg.CapsOn && Caps) || now < capsTest)
            {
                if (Cfg.CapsLetters) foreach (var k in Layout.Group("Buchstaben")) mark(k, Cfg.CapsColor);
                mark("Caps", Cfg.CapsColor);
            }
            if ((Cfg.SoundOn && Audio.SoundMuted) || now < soundTest) mark("F9", Cfg.SoundColor);
            if (mic) { if (Cfg.MicStyle == "F-Reihe") foreach (var k in Layout.Group("F-Reihe")) mark(k, Cfg.MicColor); else mark("F5", Cfg.MicColor); }

            if ((Cfg.VolumeBar && unchecked(Environment.TickCount - (int)Audio.VolumeChangedAt) < 1500 && Audio.VolumeChangedAt > -100000) || now < volTest)
            {
                var row = Layout.Group("Zahlen"); double v = Audio.Volume * row.Length;
                for (int i = 0; i < outp.Length; i++)
                {
                    int at = Array.IndexOf(row, Layout.Keys[Layout.Leds[i].Key].Id);
                    if (at >= 0) outp[i] = Col(Cfg.VolumeColor).Scale(0.08 + 0.92 * Math.Max(0, Math.Min(1, v - at)));
                }
            }

            double goal = Math.Max(0, Math.Min(100, Cfg.Light)); if (lightNow < 0) lightNow = goal; lightNow += (goal - lightNow) * (1 - Math.Exp(-dt / 0.09)); if (Math.Abs(goal - lightNow) < 0.4) lightNow = goal; double all = lightNow / 100; if (all < 1) for (int i = 0; i < outp.Length; i++) outp[i] = outp[i].Scale(all);
            var s = show;
            if (s != null)
            {
                if (now > showUntil) show = null;
                else for (int i = 0; i < outp.Length; i++) outp[i] = s.Contains(Layout.Keys[Layout.Leds[i].Key].Id) ? new Rgb(255, 255, 255) : outp[i].Scale(0.12);
            }
            return outp;
        }

        // Das Musik-Licht fuer den ganzen PC, als kleines Bild fuer den SignalRGB-Effekt "HEX Musik". Art und Tempo wie im Musik-Profil, die Farben tiefer:
        // Gruen und viel Rot lassen Lila an den hellen LEDs im PC ausgewaschen aussehen.
        static readonly Rgb[] Deep = { Rgb.Parse("#6000C8"), Rgb.Parse("#9400FF"), Rgb.Parse("#C800D8"), Rgb.Parse("#7C00FF") };
        double loud, loudAt;
        public byte[] Picture(double at)
        {
            var p = Cfg.Profiles.FirstOrDefault(x => x.Id == "musik") ?? Cfg.Profiles.FirstOrDefault(x => x.Effect == "Musik") ?? new Profile { Effect = "Musik", MusicStyle = "Puls" };
            // Staerke 0: nur ruhiges Lila. Je hoeher, desto dunkler sind die Pausen und desto weiter schlaegt es aus. Ohne Musik bleibt es ruhig an.
            double w = Mirror.Power / 100.0, level = Math.Max(0, Math.Min(1, Sound.Level)); loud = Math.Max(level, loud * Math.Exp(-Math.Max(0, Math.Min(1, at - loudAt)) / 2)); loudAt = at;
            double gain = 1 - 0.85 * w * Math.Min(1, loud * 3) * (1 - level), mix = Math.Min(1, w * 1.6); var calm = Deep[0].Scale(0.7); var b = new byte[Mirror.W * Mirror.H * 3]; int k = 0;
            for (int y = 0; y < Mirror.H; y++) for (int x = 0; x < Mirror.W; x++) { var q = Rgb.Mix(calm, Effects.At(p, Deep, at * Effects.Rate(p.Speed), Sound, (x + 0.5) / Mirror.W, (y + 0.5) / Mirror.H), mix).Scale(gain); b[k++] = q.R; b[k++] = q.G; b[k++] = q.B; }
            return b;
        }

        void Loop()
        {
            double last = Now, lastSend = -10, lastTry = -10, lastSlow = -100, lastTidy = 0; Rgb[] sent = null; bool active = false;
            while (!stop)
            {
                double now = Now, dt = Math.Min(0.25, now - last); last = now;
                try
                {
                    if (now - lastTidy > 4) { lastTidy = now; GC.Collect(0); }     // viele kleine Bilder: oft kurz aufraeumen statt Speicher sammeln
                    if (now - lastSlow > 8) { lastSlow = now; SignalActive = SignalControlsKeyboard(); }
                    bool pc = Mirror.On; Music.Want = Cfg.LightOn && Current.Effect == "Musik" || pc; if (Music.Want) Sound.Take(Music.Now, dt, Cfg.MusicPower);
                    Cover.Want = Cfg.LightOn && Current.Cover;
                    Signal.Want = Cfg.LightOn && Current.Effect == "SignalRGB";
                    var f = Render(now, dt);
                    if (Cfg.IdleMinutes > 0 && Native.IdleSeconds() > Cfg.IdleMinutes * 60) f = new Rgb[f.Length];
                    Frame = f; if (pc) Mirror.Show(Picture(now));

                    bool want = Cfg.LightOn && !Offline && (!SignalActive || Cfg.IgnoreSignal);
                    if (want && !Device.Connected && now - lastTry > 2) { lastTry = now; Device.Open(); sent = null; }
                    if (want && Device.Connected)
                    {
                        if (now < resendUntil || now < holdUntil) sent = null;
                        // Nur schicken, wenn sich etwas aendert. Alle 2 Sekunden zur Sicherheit auffrischen.
                        if (now >= holdUntil && (sent == null || now - lastSend > 2 || !Same(sent, f))) { if (Device.Send(f)) { sent = f; lastSend = now; } }
                        active = true;
                    }
                    else if (!want && active) { if (!SignalActive) Device.Release(); Device.Close(); active = false; sent = null; }
                    Sending = want && Device.Connected;
                }
                catch (Exception ex) { Log.Write("Licht: " + ex.Message); Thread.Sleep(500); }
                if (Music.Want) { Music.Tick.WaitOne(40); double left = 0.018 - (Now - now); if (left > 0.002) Thread.Sleep((int)(left * 1000)); } else wake.WaitOne(now < resendUntil || lightNow != Cfg.Light ? 15 : Calm(now) ? 90 : 33);     // Musik: sofort weiter, sobald neuer Ton ausgewertet ist
            }
            if (Device.Connected) { if (!SignalActive && release) Device.Release(); Device.Close(); }
        }

        // Steht das Bild ohnehin still, reichen 10 Blicke pro Sekunde
        bool Calm(double now) { var p = Current; return (p.Effect == "Fest" || p.Effect == "Verlauf") && !p.Flash && show == null; }

        static bool Same(Rgb[] a, Rgb[] b) { for (int i = 0; i < a.Length; i++) if (a[i].R != b[i].R || a[i].G != b[i].G || a[i].B != b[i].B) return false; return true; }

        // SignalRGB merkt sich je Geraet, ob es gesteuert wird. Fehlt der Eintrag, ist das Geraet dort an.
        public static bool SignalControlsKeyboard()
        {
            var ps = Process.GetProcessesByName("SignalRgb"); bool running = ps.Length > 0; foreach (var p in ps) p.Dispose();
            if (!running) return false;
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\WhirlwindFX\SignalRgb\lighting\endpoint"))
            {
                if (k == null) return true;
                bool off = false;
                foreach (var n in k.GetSubKeyNames().Where(x => x.StartsWith("0b05:1aae", StringComparison.OrdinalIgnoreCase)))
                    using (var s = k.OpenSubKey(n))
                    {
                        object v = s == null ? null : s.GetValue("enabled");
                        if (v == null) continue;
                        string t = v.ToString().ToLowerInvariant();
                        if (t == "true" || t == "1") return true;
                        off = true;
                    }
                return !off;
            }
        }
    }

    public static class Log
    {
        public static string File;
        static string lastText; static readonly object gate = new object();
        public static void Write(string s)
        {
            if (File == null || s == lastText) return;
            lock (gate) { lastText = s; try { System.IO.File.AppendAllText(File, DateTime.Now.ToString("dd.MM. HH:mm:ss  ") + s + Environment.NewLine); } catch (Exception) { } }
        }
    }
}
