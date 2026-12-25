// Was HEX direkt mit der Tastatur bespricht (Speed Tap, Rad-Modus, gespeichertes Licht) und der Spotify-Modus fuers Rad.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Cockpit
{
    // Bedient nur Spotify. Vor und zurueck geht an das Spotify-Fenster selbst, damit kein Browser dazwischenfunkt.
    // Der Lautstaerke-Balken in der Spotify-App. Lesen geht ueber die Bedienungshilfen von Windows. Setzen darueber holt Spotify aber nach vorne (gemessen),
    // deshalb bekommt nur das Spotify-Fenster einen Klick auf den Balken zugeschickt. Mauszeiger und vorderes Fenster bleiben, wie sie sind.
    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUia
    {
        void a1(); void a2(); void a3(); [PreserveSig] int FromHandle(IntPtr h, out IUiaItem e); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); void a13(); [PreserveSig] int Raw(out IUiaWalker w); void a15(); void a16(); void a17(); void a18(); void a19(); void a20();
        [PreserveSig] int Property(int id, [MarshalAs(UnmanagedType.Struct)] object value, [MarshalAs(UnmanagedType.IUnknown)] out object cond);
    }
    [StructLayout(LayoutKind.Sequential)] public struct Box { public int L, T, R, B; }
    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUiaItem
    {
        void b1(); void b2(); void b3(); [PreserveSig] int FindAll(int scope, [MarshalAs(UnmanagedType.IUnknown)] object cond, out IUiaList l); void b5(); void b6(); void b7(); void b8(); void b9(); void b10(); void b11(); void b12(); void b13();
        [PreserveSig] int Pattern(int id, [MarshalAs(UnmanagedType.IUnknown)] out object p);
        void b15(); void b16(); void b17(); void b18(); void b19(); void b20(); void b21(); void b22(); void b23(); void b24(); void b25(); void b26(); void b27(); void b28(); void b29(); void b30(); void b31(); void b32(); void b33(); void b34(); void b35(); void b36(); void b37(); void b38(); void b39(); void b40();
        [PreserveSig] int Bounds(out Box b);
    }
    [ComImport, Guid("4042c624-389c-4afc-a630-9df854a541fc"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IUiaWalker { [PreserveSig] int Parent(IUiaItem e, out IUiaItem p); }
    [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUiaList { [PreserveSig] int Count(out int n); [PreserveSig] int At(int i, out IUiaItem e); }
    [ComImport, Guid("59213f4f-7346-49e5-b120-80555987a148"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUiaRange { void Set(double v); [PreserveSig] int Value(out double v); void c3(); [PreserveSig] int Max(out double v); [PreserveSig] int Min(out double v); }

    public static class SpotifyKnob
    {
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box b);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        public static Action<int, int> Click;     // nur fuer den Selbsttest: Bildschirmpunkt statt Klick
        static IUiaRange knob; static IUiaItem bar; static IntPtr of; static double mine = -1; static readonly object gate = new object();

        // Der einzige Regler von 0 bis 1 ist die Lautstaerke, egal in welcher Sprache Spotify laeuft. Er selbst ist unsichtbar, der Balken liegt ein paar Ebenen darueber.
        static bool Find(IntPtr h, int patience)
        {
            knob = null; bar = null; mine = -1; of = h; var u = (IUia)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("ff48dba4-60ef-4201-aa87-54103eef594e"))); object c; IUiaWalker walk; if (u.Property(30003, 50015, out c) != 0 || u.Raw(out walk) != 0) return false; var clock = Stopwatch.StartNew();
            do
            {
                IUiaItem root, e; IUiaList l; int n; if (u.FromHandle(h, out root) == 0 && root != null && root.FindAll(4, c, out l) == 0 && l != null && l.Count(out n) == 0)
                    for (int i = 0; i < n; i++)
                    {
                        object p; double lo, hi; if (l.At(i, out e) != 0 || e.Pattern(10003, out p) != 0) continue; var r = p as IUiaRange; if (r == null || r.Min(out lo) != 0 || r.Max(out hi) != 0 || lo != 0 || hi != 1) continue;
                        for (int up = 0; up < 5; up++) { IUiaItem q; if (walk.Parent(e, out q) != 0 || q == null) break; e = q; Box b; if (e.Bounds(out b) == 0 && b.R - b.L >= 50 && b.B - b.T >= 4 && b.B - b.T <= 40) { knob = r; bar = e; return true; } }
                    }
                Thread.Sleep(120);     // beim ersten Mal baut Spotify seine Liste erst auf
            } while (clock.ElapsedMilliseconds < patience); return false;
        }
        // Aendert den Balken um add und liefert den neuen Stand. -1 = nicht erreichbar, etwa weil Spotify minimiert ist
        public static double Turn(IntPtr h, double add, int patience = 1500)
        {
            lock (gate)
            {
                if (!IsWindow(h) || !IsWindowVisible(h) || IsIconic(h)) { mine = -1; return -1; } double v = 0; Box b = new Box(), w;
                if (knob == null || of != h || knob.Value(out v) != 0 || bar.Bounds(out b) != 0) if (!Find(h, patience) || knob.Value(out v) != 0 || bar.Bounds(out b) != 0) { knob = null; return -1; }
                // Spotify meldet nur ganze Zehner. Den genauen Stand merkt sich HEX, solange er dazu passt.
                if (mine >= 0 && Math.Abs(v - mine) <= 0.06) v = mine; if (add == 0) return v; double to = Math.Max(0, Math.Min(1, Math.Round((v + add) * 100) / 100));
                var kid = FindWindowEx(h, IntPtr.Zero, "Chrome_RenderWidgetHostHWND", null); if (kid == IntPtr.Zero) kid = h; GetWindowRect(kid, out w); int x = Math.Min(b.R - 1, (int)Math.Round(b.L + (b.R - b.L) * to)), y = (b.T + b.B) / 2;
                if (x <= w.L || x >= w.R || y <= w.T || y >= w.B) { knob = null; return -1; }
                if (Click != null) Click(x, y); else { var at = new IntPtr((y - w.T) << 16 | (x - w.L) & 0xffff); PostMessage(kid, 0x0200, IntPtr.Zero, at); PostMessage(kid, 0x0201, new IntPtr(1), at); PostMessage(kid, 0x0202, IntPtr.Zero, at); PostMessage(kid, 0x02A3, IntPtr.Zero, IntPtr.Zero); }
                for (int i = 0; i < 25; i++) { Thread.Sleep(20); if (knob.Value(out v) == 0 && Math.Abs(v - to) <= 0.06) { mine = to; return to; } } knob = null; return -1;     // kam nicht an
            }
        }
    }

    public static class Spotify
    {
        delegate bool Each(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(Each e, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        public static string Title(IntPtr h) { var s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }
        public static IntPtr Window()
        {
            var ids = new HashSet<int>(); foreach (var p in Process.GetProcessesByName("Spotify")) using (p) ids.Add(p.Id); if (ids.Count == 0) return IntPtr.Zero; IntPtr best = IntPtr.Zero;
            EnumWindows((h, l) =>
            {
                int pid; Native.GetWindowThreadProcessId(h, out pid); if (!ids.Contains(pid) || Title(h) == "") return true; var c = new StringBuilder(80); GetClassName(h, c, 80);
                if (!c.ToString().StartsWith("Chrome_WidgetWin")) return true; best = h; return !IsWindowVisible(h);     // das sichtbare Fenster gewinnt
            }, IntPtr.Zero); return best;
        }
        static void Command(IntPtr h, int nr) { PostMessage(h, 0x0319, h, new IntPtr(nr << 16)); }
        public static bool Playing(IntPtr h) { return Title(h).Contains(" - "); }     // laeuft ein Lied, steht es im Fenstertitel
        public static bool? PlayPause() { var h = Window(); if (h == IntPtr.Zero) return null; bool was = Playing(h); Command(h, 14); for (int i = 0; i < 20 && Playing(h) == was; i++) Thread.Sleep(50); return Playing(h); }
        public static bool Next() { var h = Window(); if (h == IntPtr.Zero) return false; Command(h, 11); return true; }
        // Mitten im Lied springt „zurueck“ erst an den Anfang. Bleibt der Titel gleich, kommt deshalb ein zweites Mal.
        public static bool Previous()
        {
            var h = Window(); if (h == IntPtr.Zero) return false; string was = Title(h); Command(h, 12); if (!was.Contains(" - ")) return true;
            for (int i = 0; i < 16; i++) { Thread.Sleep(50); if (Title(h) != was) return true; } Command(h, 12); return true;
        }
        public static void Show()
        {
            var h = Window(); if (h == IntPtr.Zero || !IsWindowVisible(h)) { App.Open("spotify:"); return; }
            if (Native.GetForegroundWindow() == h && !IsIconic(h)) { Native.ShowWindow(h, 6); return; }     // schon vorne: minimieren
            if (IsIconic(h)) Native.ShowWindow(h, 9); Send.Nudge(); SetForegroundWindow(h); Thread.Sleep(200); if (Native.GetForegroundWindow() != h) App.Open("spotify:");
        }
    }

    public partial class App
    {
        // ---------- Gespraech mit der Tastatur ----------
        public Func<byte[], byte[]> Wire;            // nur fuer den Selbsttest
        byte[] Tell(params byte[] h) { return Wire != null ? Wire(h) : Engine.Offline ? null : KeyboardDevice.Ask(h); }
        readonly object talk = new object();
        void Work(Action a) { if (sink == null) { a(); return; } ThreadPool.QueueUserWorkItem(o => { try { lock (talk) a(); } catch (Exception ex) { Log.Write("Tastatur: " + ex.Message); } }); }
        void Back(Action a) { if (sink == null) a(); else Post(() => { if (!quitting) a(); }); }

        // Rad-Modus und Speed Tap nennt die Tastatur auf Nachfrage selbst
        public void ReadState(Action done = null)
        {
            Work(() =>
            {
                var w = Tell(0x22, 1); var t = Tell(0x25, 1);
                Back(() =>
                {
                    if (w != null && w[5] <= 3) { Cfg.WheelMode = w[5]; sure = true; guessed = false; Listen(false); SyncWheel(); }
                    if (t != null && t[5] <= 1 && Cfg.Tap != t[5]) { Cfg.Tap = t[5]; Engine.Nudge(); }
                    if (done != null) done();
                });
            });
        }
        // Den Modus umschalten kann nur der Knopf neben dem Rad (71 02 von ASUS ist an diesem Geraet wirkungslos). Reihenfolge 0, 1, 2, 3, 0.
        public static string WheelHint(int mode, string what)
        {
            if (mode == 3) return ""; if (mode < 0 || mode > 3) return "Dreh einmal am Rad, dann sieht HEX, worauf es gerade steht."; int n = 3 - mode;
            return "Das Rad steht gerade auf " + new[] { "Lautstärke", "Musik", "Helligkeit" }[mode] + ". Drück den Knopf neben dem Rad noch " + n + " mal, dann geht: " + what + ".";
        }

        // ---------- Speed Tap ----------
        int tapWant = -1; long tapSetAt = -100000, tapSaidAt = -100000; public bool TapFailed;
        public void WriteTap(bool on, Action done = null)
        {
            Work(() =>
            {
                Tell(0x51, 0x57, 0, 0, (byte)(on ? 1 : 0)); var r = Tell(0x25, 1);
                Back(() => { TapFailed = r == null || r[5] != (on ? 1 : 0); if (r != null && r[5] <= 1) SetTap(r[5] == 1); if (done != null) done(); });
            });
        }
        // Wunsch pro Spiel: 0 so lassen, 1 an, 2 aus. Danach kommt der Stand von vorher zurueck.
        public void TapGame(string program, GameRule g)
        {
            int want = Cfg.TapSafe && program.Equals("cs2", StringComparison.OrdinalIgnoreCase) ? 2 : g == null ? 0 : g.Tap; if (want == tapWant) return; tapWant = want;
            if (want == 0)
            {
                if (Cfg.TapBack < 0) return; bool was = Cfg.TapBack == 1; Cfg.TapBack = -1; if (saveTimer != null) SaveSoon(); if ((Cfg.Tap == 1) != was) WriteTap(was); return;
            }
            if (Cfg.TapBack < 0) { Cfg.TapBack = Cfg.Tap == 1 ? 1 : 0; if (saveTimer != null) SaveSoon(); } tapSetAt = Environment.TickCount; if (Cfg.Tap != (want == 1 ? 1 : 0)) WriteTap(want == 1);
        }

        // ---------- Licht fest in der Tastatur ----------
        // keep: dauerhaft speichern, sonst nur kurz zeigen
        public void StoreLight(bool keep, Action<bool> done)
        {
            string fx = Cfg.StoreFx, color = Cfg.StoreColor; var p = KeyboardDevice.Effect(fx, Rgb.Parse(color)); Engine.Hold(keep ? 3 : 5);
            Work(() => { if (sink != null) Thread.Sleep(120); bool ok = Tell(p) != null; if (ok && keep) ok = Tell(0x50, 0x55) != null; Back(() => { if (ok && keep) { Cfg.Stored = fx + "|" + color; Save(); } done(ok); }); });
        }

        // ---------- Spotify ----------
        public bool SpotifyWheel { get { return sure && Cfg.WheelMode == 3 && Cfg.WheelFn == "spotify" && !WheelPaused; } }
        bool WheelPaused { get { return InGame && (Cfg.WheelFn == "spotify" ? !Cfg.WheelGame : Cfg.KeysPause); } }
        int spotSteps, spotBusy;
        public void Spot(string what)
        {
            if (Did != null) { Did("spotify " + what); return; }
            if (what == "hoch" || what == "runter")
            {
                Interlocked.Add(ref spotSteps, what == "hoch" ? 1 : -1); if (Interlocked.Exchange(ref spotBusy, 1) == 1) return;
                ThreadPool.QueueUserWorkItem(o =>
                {
                    // Erst der Regler in der App. Ist er nicht erreichbar, etwa weil Spotify nur neben der Uhr sitzt, hilft Windows aus.
                    double v = -1; bool inApp = false; try { int s; while ((s = Interlocked.Exchange(ref spotSteps, 0)) != 0) { v = SpotifyKnob.Turn(Spotify.Window(), s * 0.05); inApp = v >= 0; if (!inApp) { v = MusicListener.Volume("Spotify", s * 0.05f); if (v >= 0) spotMixer = v < 0.995; } else if (spotMixer) { spotMixer = false; MusicListener.Volume("Spotify", 1); } } } catch (Exception ex) { Log.Write("Spotify: " + ex.Message); } finally { spotBusy = 0; }
                    int pc = (int)Math.Round(v * 100); Back(() => Osd.Say(v < 0 ? "Spotify ist nicht offen" : (inApp ? "Spotify " : "Spotify minimiert ") + pc + " %", "#1ED760", v < 0 ? -1 : pc));
                }); return;
            }
            ThreadPool.QueueUserWorkItem(o =>
            {
                try
                {
                    if (what == "auf") { Spotify.Show(); return; } if (what == "pause") { var on = Spotify.PlayPause(); Back(() => Osd.Say(on == null ? "Spotify ist nicht offen" : on == true ? "Spotify läuft" : "Spotify Pause", "#1ED760")); return; } bool ok = what == "weiter" ? Spotify.Next() : Spotify.Previous();
                    Back(() => Osd.Say(!ok ? "Spotify ist nicht offen" : what == "weiter" ? "Nächster Song" : "Letzter Song", "#1ED760"));
                }
                catch (Exception ex) { Log.Write("Spotify: " + ex.Message); }
            });
        }
        bool spotMixer;     // HEX hat Spotify in Windows leiser gemacht. Sobald der Balken wieder erreichbar ist, geht das zurueck auf voll
        // Druecken: einmal, zweimal, dreimal oder halten, was dann passiert steht in den Einstellungen. Auf ein weiteres Tippen wartet HEX nur, wenn es belegt ist.
        public static readonly string[][] TapActs = { new[] { "spnext", "Nächster Song" }, new[] { "spprev", "Letzter Song" }, new[] { "spplay", "Pause / Weiter" }, new[] { "spopen", "Spotify auf / zu" }, new[] { "mic", "Mikro an / aus" }, new[] { "lightoff", "Licht an / aus" }, new[] { "", "Nichts" } };
        void TapDo(string id) { if (string.IsNullOrEmpty(id)) return; Do(id); }
        bool pressDown, pressHeld; int pressNo, tapNo, taps; long pressAt = -100000;
        public void WheelPress(bool isDown)
        {
            if (isDown) { pressDown = true; pressHeld = false; pressAt = Environment.TickCount; int n = ++pressNo; After(550, () => { if (pressDown && n == pressNo) { pressHeld = true; taps = 0; TapDo(Cfg.TapHold); } }); return; }
            if (!pressDown) return; pressDown = false; if (pressHeld) return; int t = ++tapNo; if (++taps >= (!string.IsNullOrEmpty(Cfg.TapThree) ? 3 : !string.IsNullOrEmpty(Cfg.TapTwo) ? 2 : 1)) { TapFire(); return; } After(330, () => TapEnd(t));
        }
        void TapEnd(int t) { if (taps == 0 || t != tapNo) return; if (pressDown) { After(60, () => TapEnd(t)); return; } TapFire(); }
        void TapFire() { int n = taps; taps = 0; TapDo(n == 1 ? Cfg.TapOne : n == 2 ? Cfg.TapTwo : Cfg.TapThree); }
        // Die Tastatur meldet Druecken (72 02) und Loslassen (72 00) selbst. Das zaehlt nur, wenn Windows den Druck nicht schon als Maustaste gebracht hat.
        bool repDown, upEarly; long mouseAt = -100000;
        public void MousePress(bool isDown) { if (isDown) mouseAt = Environment.TickCount; WheelPress(isDown); }
        void WheelButton(bool isDown)
        {
            if (!SpotifyWheel) { repDown = false; return; }
            if (isDown) { upEarly = false; After(90, () => { if (Within(mouseAt, 250)) return; WheelPress(true); if (upEarly) { upEarly = false; WheelPress(false); } else repDown = true; }); }
            else After(90, () => { if (repDown) { repDown = false; WheelPress(false); } else upEarly = true; });
        }

        // Browser springen mit Ctrl + Tab teils nur zwischen den letzten zwei Tabs. Mit Ctrl + Bild geht es immer der Reihe nach.
        static readonly HashSet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "opera", "chrome", "msedge", "firefox", "brave", "vivaldi", "Code" };
        public static string TabKeys(string program, bool next) { return Browsers.Contains(program) ? next ? "LCtrl PgDn" : "LCtrl PgUp" : next ? "LCtrl Tab" : "LCtrl LShift Tab"; }
    }
}
