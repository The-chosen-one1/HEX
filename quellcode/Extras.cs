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
                    float v = -1; try { int s; while ((s = Interlocked.Exchange(ref spotSteps, 0)) != 0) v = MusicListener.Volume("Spotify", s * 0.05f); } catch (Exception ex) { Log.Write("Spotify: " + ex.Message); } finally { spotBusy = 0; }
                    int pc = (int)Math.Round(v * 100); Back(() => Osd.Say(v < 0 ? "Spotify spielt gerade nicht" : "Spotify " + pc + " %", "#1ED760", v < 0 ? -1 : pc));
                }); return;
            }
            ThreadPool.QueueUserWorkItem(o =>
            {
                try
                {
                    if (what == "auf") { Spotify.Show(); return; } bool ok = what == "weiter" ? Spotify.Next() : Spotify.Previous();
                    Back(() => Osd.Say(!ok ? "Spotify ist nicht offen" : what == "weiter" ? "Nächster Song" : "Letzter Song", "#1ED760"));
                }
                catch (Exception ex) { Log.Write("Spotify: " + ex.Message); }
            });
        }
        // Einmal tippen: weiter. Zweimal: zurueck. Halten: Spotify nach vorne.
        bool pressDown, pressHeld, tapWait; int pressNo, tapNo; long pressAt = -100000;
        public void WheelPress(bool isDown)
        {
            if (isDown) { pressDown = true; pressHeld = false; pressAt = Environment.TickCount; int n = ++pressNo; After(550, () => { if (pressDown && n == pressNo) { pressHeld = true; tapWait = false; Spot("auf"); } }); return; }
            if (!pressDown) return; pressDown = false; if (pressHeld) return; if (tapWait) { tapWait = false; Spot("zurueck"); return; }
            tapWait = true; int t = ++tapNo; After(330, () => TapEnd(t));
        }
        void TapEnd(int t) { if (!tapWait || t != tapNo) return; if (pressDown) { After(60, () => TapEnd(t)); return; } tapWait = false; Spot("weiter"); }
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
