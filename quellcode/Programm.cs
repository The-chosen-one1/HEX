// Der Kern: Start, Symbol neben der Uhr, Tasten- und Spiele-Erkennung.
// Zwei Betriebsarten: "Fenster" (mit Oberflaeche) und "still" (nur dieser Kern, ohne WPF, fast kein Speicher).
// Beim Schliessen des Fensters uebernimmt ein frischer stiller Kern, beim Oeffnen uebernimmt das Fenster.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

[assembly: AssemblyTitle("HEX")]
[assembly: AssemblyProduct("HEX")]
[assembly: AssemblyVersion("3.0.0.0")]

namespace Cockpit
{
    static class Program
    {
        // Fuer Probelaeufe neben einem laufenden Cockpit: eigener Name, Fenster ausserhalb des Bildschirms
        public static readonly string Probe = Environment.GetEnvironmentVariable("TASTATUR_COCKPIT_PROBE");
        static readonly string Base = "TastaturCockpit" + Probe + ".";
        static EventWaitHandle Ev(string n) { return new EventWaitHandle(false, EventResetMode.AutoReset, Base + n); }

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--selbsttest") return Test(args.Length > 1 ? args[1] : null);
            if (args.Contains("--firmware")) return Firmware.Helper();
            bool still = args.Contains("--still"), take = args.Contains("--uebernahme");
            var show = Ev("Zeigen"); var end = Ev("Ende"); var hand = Ev("Uebergabe");
            bool alone; var one = new Mutex(false, Base + "Einmal", out alone);
            bool got = Wait(one, 0);
            if (args.Contains("--beenden")) { if (!got) end.Set(); return 0; }
            if (!got)
            {
                Mutex m; bool windowOpen = Mutex.TryOpenExisting(Base + "Fenster", out m); if (m != null) m.Dispose();
                if (still && !take) return 0;
                if (!still && windowOpen) { show.Set(); return 0; }
                if (!still) Preload();
                hand.Set();
                if (!Wait(one, 3000)) { end.Set(); if (!Wait(one, 6000)) return 1; }     // aeltere Version kennt die Uebergabe nicht
            }
            show.Reset(); end.Reset(); hand.Reset();
            string home = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            try { File.Delete(Path.Combine(home, "HEX.alt.exe")); } catch (Exception) { }
            AppDomain.CurrentDomain.UnhandledException += (o, e) => Log.Write("Absturz: " + e.ExceptionObject);
            var app = new App { Quiet = still }; app.Init(Path.Combine(home, "daten"), args.Contains("--ohne-tastatur"));
            app.Engine.WinLock = args.Contains("--winlock"); if (args.Contains("--rad")) app.WheelKnown(); app.Begin(show, end, hand);
            if (still) { Application.ThreadException += (o, e) => Log.Write("Fehler: " + e.Exception); app.Exit = Application.ExitThread; app.Slim(); Application.Run(); }
            else using (new Mutex(true, Base + "Fenster")) RunWindow(app);
            one.ReleaseMutex(); return 0;
        }
        static bool Wait(Mutex m, int ms) { try { return m.WaitOne(ms); } catch (AbandonedMutexException) { return true; } }

        // Eigene Methoden, damit der stille Kern die Oberflaeche gar nicht erst laedt
        [MethodImpl(MethodImplOptions.NoInlining)] static int Test(string dir) { return SelfTest.Run(dir); }
        [MethodImpl(MethodImplOptions.NoInlining)] static void Preload() { U.Load(); }
        [MethodImpl(MethodImplOptions.NoInlining)] static void RunWindow(App app) { MainWindow.Run(app); }
    }

    public partial class App
    {
        public Config Cfg; public AudioWatcher Audio; public Engine Engine; public readonly Osd Osd = new Osd(); public string WishFile;
        public const string Name = "HEX";
        public bool Quiet; public Action Exit;
        // Hier haengt sich das Fenster ein
        public Action Refresh, ShowWindow, KeysLost; public Action<int, bool> KeySeen; public Func<bool> InFront = () => false; public Action MicHit;

        string cfgFile, lastAuto; NotifyIcon tray; Sink sink; Timer saveTimer, slow, learnTimer; bool quitting; int beat;
        readonly HashSet<string> held = new HashSet<string>(); Action<bool> learning; HashSet<string> learnMax;
        readonly KeyMatrix matrix = new KeyMatrix(); HashSet<int> phys = new HashSet<int>(); long micAt = -100000, winSeen = -100000, lockAt = -100000;

        public void Init(string dir, bool offline)
        {
            Directory.CreateDirectory(dir); Log.File = Path.Combine(dir, "protokoll.txt");
            try { if (File.Exists(Log.File) && new FileInfo(Log.File).Length > 500000) File.Delete(Log.File); } catch (IOException) { }
            cfgFile = Path.Combine(dir, "einstellungen.json"); WishFile = Path.Combine(dir, "Wuensche.txt");
            Cfg = Config.Load(cfgFile); Audio = new AudioWatcher { ChosenMics = () => Cfg.MicIds }; Engine = new Engine(Cfg, Audio, offline);
        }

        public void Begin(WaitHandle show, WaitHandle end, WaitHandle hand)
        {
            sink = new Sink(this); saveTimer = new Timer { Interval = 600 }; saveTimer.Tick += (o, e) => { saveTimer.Stop(); Cfg.Save(cfgFile); };
            Audio.MicChanged += m => Post(() => { if (Cfg.Overlay) Osd.Say(m ? "Mikro stumm" : "Mikro an", m ? "#FF3040" : "#30E080"); }); if (!IsOff("Mikro & Ton")) Audio.Start();
            ReadLocks(true); Engine.Start(); BuildTray(); ApplyHotkeys(); ApplyRules(); ReadBattery(null); ReadState(); Catch.Pressed = d => Post(() => MousePress(d)); Player.Done = Louder; Player.Held = x => KeyTools.Keys(x.Key).All(id => phys.Contains(Layout.ById[id])) && x.Key != ""; Player.Touched = x => KeyTools.Keys(x.Key).Any(id => phys.Contains(Layout.ById[id]));
            matrix.Changed += s => Post(() => Physical(s)); matrix.Status += r => { if (r[1] == 0x72 && r[2] != 0) Catch.Tick(r[2] == 2); Post(() => FromKeyboard(r)); }; matrix.Start(); if (Program.Probe == null) ThreadPool.QueueUserWorkItem(o => Rename());
            slow = new Timer { Interval = 1000 }; slow.Tick += (o, e) => Slow(); slow.Start(); if (Program.Probe != null) { var t = new Timer { Interval = 3000 }; t.Tick += (o, e) => Log.Write("Probe: hoert " + Engine.Music.Hearing + ", Pegel " + Engine.Music.Now.Level.ToString("0.00") + ", Schläge " + Engine.Music.Now.Beats + ", Drops " + Engine.Music.Now.Drops + ", Cover " + (Engine.Cover.Colors == null ? "-" : string.Join(" ", Engine.Cover.Colors.Select(z => z.Hex))) + ", Bild " + Engine.Sound.Scene + ", Signal " + Engine.Signal.Count + " frisch " + Engine.Signal.Fresh + ", Balken " + string.Join(" ", Engine.Music.Now.Bands.Select(x => ((int)(x * 9)).ToString()))); t.Start(); }
            ThreadPool.RegisterWaitForSingleObject(show, (o, t) => Post(Open), null, -1, false);
            ThreadPool.RegisterWaitForSingleObject(end, (o, t) => Post(Quit), null, -1, true);
            ThreadPool.RegisterWaitForSingleObject(hand, (o, t) => Post(() => Leave(false)), null, -1, true);
        }
        public void Post(Action a) { sink.Post(a); }
        public void Save() { Cfg.Save(cfgFile); }
        public void SaveSoon() { saveTimer.Stop(); saveTimer.Start(); }

        // ---------- Fenster auf und zu ----------
        void Open() { if (ShowWindow != null) ShowWindow(); else Launch(""); }
        public void ToBackground() { Save(); HintTray(); Launch("--still --uebernahme"); }
        void Launch(string a)
        {
            try { Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, a + (Engine.WinLock ? " --winlock" : "") + (sure ? " --rad" : "") + (Engine.Offline ? " --ohne-tastatur" : "")) { UseShellExecute = false }).Dispose(); }
            catch (Exception ex) { Log.Write("Start: " + ex.Message); }
        }
        public void Quit() { Leave(true); }
        void Leave(bool release)
        {
            if (quitting) return; quitting = true; Catch.Set(false); Player.Stop(); for (int i = 0; i < 100 + rulesOn; i++) if (i < 3 || i >= 100) Native.UnregisterHotKey(sink.Handle, i); Cfg.Save(cfgFile); matrix.Stop(); Engine.Stop(release); Audio.Stop(); tray.Visible = false; tray.Dispose(); Osd.Close(); if (Exit != null) Exit();
        }
        // Speicher zurueckgeben, sobald alles laeuft, und danach alle paar Minuten
        public void Slim() { int n = 0; var t = new Timer { Interval = 6000 }; t.Tick += (o, e) => { if (n++ == 0) t.Interval = 180000; Native.Trim(); }; t.Start(); }

        public void Activate(string id)
        {
            Cfg.ActiveId = id; var set = Cfg.Set(); if (set != null && set.Items.Contains(id)) set.Last = id; Save(); BuildTray(); if (Refresh != null) Refresh();
            if (Cfg.Overlay && sink != null && !InFront()) Osd.Say(Cfg.Active.Name, Cfg.Active.Colors[0]);
        }
        public void Next(int step) { var l = Cfg.InSet(); int i = l.FindIndex(p => p.Id == Cfg.ActiveId); Activate(l[i < 0 ? 0 : (i + step + l.Count) % l.Count].Id); }
        // Profil waehlen: geht auf das Licht zurueck, das dort zuletzt an war
        public void UseSet(string id)
        {
            Cfg.SetId = id ?? ""; var l = Cfg.InSet(); var s = Cfg.Set(); string light = Cfg.ActiveId; if (l.All(p => p.Id != light)) light = s != null && l.Any(p => p.Id == s.Last) ? s.Last : l[0].Id; Activate(light);
        }

        // ---------- Symbol neben der Uhr ----------
        public void BuildTray()
        {
            if (sink == null) return;                         // Selbsttest
            if (tray == null)
            {
                tray = new NotifyIcon { Text = "HEX" };
                tray.Icon = Logos.Small(Cfg.Logo);
                tray.MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) Open(); }; tray.BalloonTipClicked += (o, e) => Open(); tray.Visible = true;
            }
            var old = tray.ContextMenu; var m = new ContextMenu();
            m.MenuItems.Add("Öffnen", (o, e) => Open()).DefaultItem = true; m.MenuItems.Add("-");
            if (Cfg.Sets.Count > 0)
            {
                var sub = new MenuItem("Profil: " + (Cfg.Set() == null ? "Alle Lichter" : Cfg.Set().Name).Replace("&", "&&")); sub.MenuItems.Add("Alle Lichter", (o, e) => UseSet("")).Checked = Cfg.Set() == null;
                foreach (var s in Cfg.Sets) { string id = s.Id; sub.MenuItems.Add(s.Name.Replace("&", "&&"), (o, e) => UseSet(id)).Checked = id == Cfg.SetId; } m.MenuItems.Add(sub); m.MenuItems.Add("-");
            }
            foreach (var p in Cfg.InSet()) { string id = p.Id; m.MenuItems.Add(p.Name.Replace("&", "&&"), (o, e) => Activate(id)).Checked = p.Id == Cfg.ActiveId; }
            m.MenuItems.Add("-"); m.MenuItems.Add("Mikro stumm / an", (o, e) => Audio.ToggleMic());
            m.MenuItems.Add("Licht-Steuerung an / aus", (o, e) => { Cfg.LightOn = !Cfg.LightOn; Save(); });
            m.MenuItems.Add("-"); m.MenuItems.Add("Beenden", (o, e) => Quit());
            tray.ContextMenu = m; if (old != null) Post(old.Dispose);
        }
        void HintTray()
        {
            if (Cfg.TrayHintShown) return; Cfg.TrayHintShown = true; Save(); Osd.Say("Läuft weiter, unten rechts neben der Uhr", "#FFFFFF");
        }

        // ---------- Tasten (nur welche Taste, nichts wird gespeichert) ----------
        class Sink : NativeWindow
        {
            readonly App app; readonly Queue<Action> jobs = new Queue<Action>(); readonly IntPtr h;
            public Sink(App a)
            {
                app = a; CreateHandle(new CreateParams { Parent = new IntPtr(-3), Caption = "TastaturCockpitKern" }); h = Handle;
                var d = new[] { new Native.RawDevice { Page = 1, Usage = 6, Flags = 0x100, Target = h }, new Native.RawDevice { Page = 12, Usage = 1, Flags = 0x100, Target = h } };     // Tasten und Medientasten
                if (!Native.RegisterRawInputDevices(d, d.Length, Marshal.SizeOf(typeof(Native.RawDevice)))) Log.Write("Tasten-Erkennung nicht verfuegbar: " + Marshal.GetLastWin32Error());
            }
            public void Post(Action a) { lock (jobs) jobs.Enqueue(a); Native.PostMessage(h, 0x8001, IntPtr.Zero, IntPtr.Zero); }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x8001) { Action a = null; lock (jobs) if (jobs.Count > 0) a = jobs.Dequeue(); try { if (a != null) a(); } catch (Exception ex) { Log.Write("Fehler: " + ex); } return; }
                if (m.Msg == 0x0312) { int id = m.WParam.ToInt32(); if (id < 3) app.Next(id == 1 ? -1 : 1); else if (id >= 300) app.RuleHit(id - 300); else if (id >= 100) app.RuleHit(id - 100); else if (id >= 60) app.Caught((int)((long)m.LParam >> 16 & 0xFFFF)); return; }
                if (m.Msg == 0x00FF) Raw(m.LParam);
                base.WndProc(ref m);
            }
            // Mausmeldungen nur kurz mithoeren, solange der Modus vom Rad unklar ist. Dauerhaft waere das beim Zocken unnoetige Arbeit.
            public void Mouse(bool on)
            {
                var d = new[] { new Native.RawDevice { Page = 1, Usage = 2, Flags = on ? 0x100 : 1, Target = on ? h : IntPtr.Zero } }; Native.RegisterRawInputDevices(d, 1, Marshal.SizeOf(typeof(Native.RawDevice)));
            }
            readonly IntPtr buf = Marshal.AllocHGlobal(512);
            void Raw(IntPtr l)
            {
                int head = 8 + 2 * IntPtr.Size, size = 512; if (Native.GetRawInputData(l, 0x10000003, buf, ref size, head) <= 0) return;
                if (Marshal.ReadInt32(buf) == 0) { if ((Marshal.ReadInt16(buf, head + 4) & 0x0C00) != 0) app.WheelScroll(); return; }
                if (Marshal.ReadInt32(buf) == 2 && Marshal.ReadInt32(buf, head) >= 3 && Marshal.ReadByte(buf, head + 8) == 1) { int a = Marshal.ReadByte(buf, head + 9), b = Marshal.ReadByte(buf, head + 10); if ((b & 6) != 0) app.WheelMedia(0); else if ((a & 0xC0) != 0) app.WheelMedia(1); }
                if (Marshal.ReadInt32(buf) != 1 || Marshal.ReadIntPtr(buf, 8) == IntPtr.Zero && Marshal.ReadInt32(buf, head + 12) == Send.Mark) return;     // eigene Makros nicht wieder selbst lesen
                int make = (ushort)Marshal.ReadInt16(buf, head), flags = Marshal.ReadInt16(buf, head + 2), vk = (ushort)Marshal.ReadInt16(buf, head + 6);
                if (vk == 255 || make == 0) return;                       // kuenstliche Zwischenmeldungen
                app.Key(((flags & 2) != 0 ? "E0" : "") + (make & 0x7F).ToString("X2"), (flags & 1) == 0);
            }
        }

        public void Key(string scan, bool isDown)
        {
            if (scan == "E02A" || scan == "E036") return;
            if (scan == "E05B" && isDown)
            {
                winSeen = Environment.TickCount;
                if (phys.Contains(WinKey)) { if (Engine.WinLock && !Within(lockAt, 300)) SetWinLock(false); }     // Windows hat die Taste gesehen, also ist sie frei
                else if (phys.Contains(F5) && Cfg.MicKeyOn && learning == null) MicKey();
            }
            if (scan == "01" && isDown && Player.Playing != null) Player.Stop();     // Esc haelt jedes Makro an
            if (scan == "1E") winA = isDown; if (scan == "20") winD = isDown; if (scan == "3A" && isDown) capsSeen = Environment.TickCount;
            if (Recording != null) { Recording(scan, isDown); if (isDown) held.Add(scan); else held.Remove(scan); return; }
            if (isDown) { int a = Array.IndexOf(ArrowScans, scan); if (a >= 0) arrowSeen[a] = Environment.TickCount; if (a == 3 && held.Count == 0) After(25, LearnRight); }
            if ((scan == "3A" || scan == "45") && isDown && sink != null) After(40, () => ReadLocks(false));
            int k; if (Layout.ByScan.TryGetValue(scan, out k)) { if (isDown) Engine.KeyDown(k); if (KeySeen != null) KeySeen(k, isDown); }
            if (loud != null && isDown && !held.Contains(scan) && KeyTools.Keys(loud.Key).Length == 1 && KeyTools.Scan(loud.Key) == scan) Player.Stop();     // nochmal druecken haelt an
            if (isDown) Leak(scan); string twin = Twin(scan); bool fresh = isDown ? held.Add(scan) : held.Remove(scan) | (twin != null && eaten.Remove(twin) && held.Remove(twin)); if (!isDown) eaten.Remove(scan); if (fresh) { LoneLook(scan, isDown); Chords(isDown, scan); } if (fresh && isDown) PadHit(scan);
            if (learning != null)
            {
                if (isDown) learnMax.Add(scan);
                else if (held.Count == 0 && learnMax.Count > 0) { Cfg.MicCombo = learnMax.All(x => KeyTools.ModOfScan(x) != 0) ? new List<string> { "E05B", "38", "32" } : learnMax.ToList(); Save(); EndLearn(true); }
                return;
            }
            if (isDown && fresh && Cfg.MicKeyOn && Cfg.MicCombo.Contains(scan) && Cfg.MicCombo.All(held.Contains) && Cfg.MicCombo.Any(x => KeyTools.ModOfScan(x) == 0)) MicKey();     // nur Win + Alt reicht nicht: das schicken auch Fn + F2, F3 und F4
        }

        // Beide Wege koennen denselben Druck melden, deshalb zaehlt er nur einmal.
        void MicKey() { if (unchecked(Environment.TickCount - (int)micAt) < 500 && micAt != -100000) return; micAt = Environment.TickCount; if (MicHit != null) MicHit(); else Audio.MicKeyPressed(); }

        // Fn selbst meldet die Tastatur nicht. Fn+F5 erkennt man daran, dass F5 unten ist und zugleich
        // eine Windows-Taste kommt, die niemand gedrueckt hat.
        static readonly int F5 = Layout.ById["F5"], WinKey = Layout.ById["Win"];
        static bool Within(long since, int ms) { return since != -100000 && unchecked(Environment.TickCount - (int)since) <= ms; }
        public void Physical(HashSet<int> now)
        {
            if (now.Contains(F5) && !phys.Contains(F5) && !now.Contains(WinKey) && Within(winSeen, 60) && Cfg.MicKeyOn && learning == null) MicKey();
            if (now.Contains(WinKey) && !phys.Contains(WinKey) && (sink != null || Shown != null))
                After(200, () => { if (Within(winSeen, 400) || Within(lockAt, 400)) return; if (!Engine.WinLock) SetWinLock(true); else WinTell(); });   // gedrueckt, aber Windows merkt nichts: gesperrt
            for (int i = 0; i < 4; i++) if (now.Contains(Arrow(i)) && !phys.Contains(Arrow(i)) && Cfg.FnArrows && Cfg.LightOn && learning == null) { int a = i, at = Environment.TickCount; After(50, () => ArrowCheck(a, at)); }
            if (now.Contains(KeyA) && now.Contains(KeyD) && !(phys.Contains(KeyA) && phys.Contains(KeyD))) After(45, TapLook);
            if (now.Count > 1) lone = null; var was = phys; phys = now; foreach (int k in was) if (k >= 0 && !now.Contains(k)) { string sc = Layout.Keys[k].Scan.Split(' ')[0]; if (eaten.Remove(sc)) held.Remove(sc); }
            if (chords.Count > 0 && Recording == null && learning == null && !now.SetEquals(was)) Chords(now.Any(k => !was.Contains(k)), null);
        }

        // ---------- Speed Tap ----------
        // Fn + Caps meldet den neuen Stand (78 .. 1 oder 0). Zusaetzlich verraet es das Verhalten: Sind A und D beide unten,
        // bekommt Windows mit Speed Tap nur die neuere der beiden, ohne Speed Tap beide.
        static readonly int KeyA = Layout.ById["A"], KeyD = Layout.ById["D"]; bool winA, winD; long capsSeen = -100000; int tapProof, tapSame; public int TapTries;
        void TapLook()
        {
            if (!phys.Contains(KeyA) || !phys.Contains(KeyD) || !winA && !winD || !CanTell()) return; TapTries++;
            int is1 = winA && winD ? 0 : 1; tapSame = is1 == tapProof ? tapSame + 1 : 1; tapProof = is1; if (tapSame >= 2 && Cfg.Tap != is1) SetTap(is1 == 1);
        }
        void TapReport(bool on)
        {
            After(80, () => { if (Within(capsSeen, 400)) return; if (sink != null && !CanTell()) { bool c, n; Native.Toggles(out c, out n); if (c != Engine.Caps) { SetCaps(c); return; } } SetTap(on); });     // kam bei Windows Caps an, war es kein Fn
        }
        public void SetTap(bool on)
        {
            if (Cfg.Tap == (on ? 1 : 0) && Within(tapSaidAt, 1500)) return; tapSaidAt = Environment.TickCount;     // dieselbe Nachricht kommt manchmal doppelt
            Cfg.Tap = on ? 1 : 0; tapSame = 0; Engine.TapChanged(); if (saveTimer != null) SaveSoon(); if (!Cfg.Overlay) return;
            string t = on ? "Speed Tap an" : "Speed Tap aus"; if (Shown != null) Shown(t); else if (sink != null) Osd.Say(t, on ? "#30E080" : "#FF3040");
        }

        // ---------- Eigene Tasten ----------
        public readonly KeyPlayer Player = new KeyPlayer(); public Action<string, bool> Recording; public readonly HashSet<string> Refused = new HashSet<string>(); int rulesOn; public bool InGame;
        public bool KeysAsleep { get { return Recording != null; } }
        public bool IsOff(string page) { return Cfg.Off.Contains(page); }
        bool Awake(KeyRule x) { return x.On && !IsOff(x.Kind == "makro" ? "Makros" : "Tasten") && !KeysAsleep && (x.Game || !InGame) && !KeyTools.Empty(x) && KeyTools.Problem(x) == null; }
        public void ApplyRules()
        {
            chords = Cfg.Rules.Where(x => Awake(x) && x.Key != "" && (KeyTools.Keys(x.Key).Length > 1 || x.Sides != 0)).OrderBy(x => x.Sides == 0).ToList(); lones = Cfg.Rules.Where(x => Awake(x) && KeyTools.Lone(x)).ToList(); chordOn = null; Swallow(new List<string>());
            if (sink == null) return; for (int i = 0; i < rulesOn; i++) { Native.UnregisterHotKey(sink.Handle, 100 + i); Native.UnregisterHotKey(sink.Handle, 300 + i); } rulesOn = 0; Refused.Clear(); if (KeysAsleep) return; rulesOn = Math.Min(190, Cfg.Rules.Count);
            for (int i = 0; i < rulesOn; i++)
            {
                var x = Cfg.Rules[i]; if (!Awake(x) || KeyTools.Keys(x.Key).Length != 1 || x.Sides != 0 || loud != null && (x.Mods & ~4) == 0 && KeyTools.Uses(loud, x.Key)) continue; int vk = KeyTools.Vk(x.Key); uint calm = x.Kind == "tasten" || x.Value == "louder" || x.Value == "quieter" ? 0 : 0x4000u;
                if (vk == 0 || !Native.RegisterHotKey(sink.Handle, 100 + i, (uint)x.Mods | calm, (uint)vk)) Refused.Add(x.Id);
                if (vk != 0 && (x.Mods & 3) == 1 && (x.Right || !KeyTools.TypesOnAltGr(x.Key))) Native.RegisterHotKey(sink.Handle, 300 + i, (uint)x.Mods | 2 | calm, (uint)vk);     // dieselbe Kombi mit dem rechten Alt
            }
        }
        // Drueckt ein Makro eine Taste, die selbst belegt ist, ruht deren Belegung solange. Sonst wuerde es sich selbst ausloesen.
        KeyRule loud;
        void Hush(KeyRule x) { if (sink == null || loud != null || Player.Playing != null || !Cfg.Rules.Any(z => (z.Mods & ~4) == 0 && KeyTools.Keys(z.Key).Length == 1 && KeyTools.Uses(x, z.Key))) return; loud = x; ApplyRules(); }
        void Louder() { if (sink != null) Post(() => { if (loud != null && Player.Playing == null) { loud = null; ApplyRules(); } }); }
        public void RuleHit(int i)
        {
            if (i >= Cfg.Rules.Count || !Awake(Cfg.Rules[i])) return; var x = Cfg.Rules[i];
            if (chordOn != null) return; var c = Missing().FirstOrDefault(z => z.Value == x.Key); if (c.Key != null) ChordHit(c.Key); else { Send.Mask(); Run(x); }     // Alt + M + Q geht vor Alt + Q
        }

        // Kombis mit mehreren normalen Tasten, zum Beispiel Alt + M + Q. Windows kennt nur eine Taste pro Kuerzel, darum zaehlt HEX selbst mit, was gehalten wird.
        // Fehlt nur noch eine Taste, wird genau die kurz als Kuerzel angemeldet, damit sie nicht zusaetzlich im Programm vorne landet.
        List<KeyRule> chords = new List<KeyRule>(); string chordOn; List<string> caught = new List<string>();
        // Was gedrueckt ist, laut Windows und laut Tastatur selbst. Hat ein anderes Programm ein Kuerzel wie Ctrl + Alt + M belegt, verraet Windows die Taste nicht, die Tastatur schon.
        IEnumerable<string> Down() { return held.Union(phys.Where(k => k >= 0 && k < Layout.Keys.Count).Select(k => Layout.Keys[k].Scan.Split(' ')[0]).Where(x => x != "")); }
        readonly HashSet<string> eaten = new HashSet<string>();
        int HeldMods() { int m = 0; foreach (var h in Down()) m |= KeyTools.ModOfScan(h); return m; }
        List<string> HeldKeys() { int k; return Down().Where(h => KeyTools.ModOfScan(h) == 0).Select(h => Layout.ByScan.TryGetValue(h, out k) ? Layout.Keys[k].Id : h).ToList(); }
        // Rechtes Alt: Windows macht Ctrl + Alt daraus, gemeint ist aber Alt
        bool RightAlt { get { return Down().Contains("E038"); } }
        bool Fits(int want) { int m = HeldMods(); return RightAlt ? (want & 1) != 0 && (want & ~3) == (m & ~3) : want == m; }
        // Bei „Ctrl rechts“ und „Umschalt rechts“ zaehlt nur die rechte Taste. Links bleibt frei, zum Beispiel zum Kopieren.
        bool Fits(KeyRule x)
        {
            if (!Fits(x.Mods)) return false; if (x.Sides == 0) return true; var d = Down().ToList(); return ((x.Sides & 2) == 0 || d.Contains("E01D") && (RightAlt || !d.Contains("1D"))) && ((x.Sides & 4) == 0 || d.Contains("36") && !d.Contains("2A"));
        }
        // Die rechte Taste ganz allein: kurz antippen, ohne etwas anderes dabei
        List<KeyRule> lones = new List<KeyRule>(); string lone; int loneAt;
        void LoneLook(string scan, bool isDown)
        {
            if (lones.Count == 0) return; if (isDown) { lone = held.Count == 1 && (scan == "36" || scan == "E01D") ? scan : null; loneAt = Environment.TickCount; return; }
            if (lone != scan) return; lone = null; if (!Within(loneAt, 400) || Player.Playing != null) return; var x = lones.FirstOrDefault(z => z.Mods == KeyTools.ModOfScan(scan)); if (x != null) Run(x);
        }
        List<KeyValuePair<KeyRule, string>> Missing()
        {
            var r = new List<KeyValuePair<KeyRule, string>>(); if (chords.Count == 0) return r; var h = HeldKeys();
            foreach (var x in chords) { if (!Fits(x)) continue; var l = KeyTools.Keys(x.Key); if (h.Count == l.Length - 1 && h.All(l.Contains)) r.Add(new KeyValuePair<KeyRule, string>(x, l.First(z => !h.Contains(z)))); } return r;
        }
        // Welche Tasten gerade nicht im Programm vorne landen sollen: die letzte fehlende, und mit Ctrl, Alt oder Win auch schon die erste. Zeichen wie @ bleiben schreibbar.
        List<string> Wanted()
        {
            var r = new List<string>(); if (chordOn != null) { var on = chords.FirstOrDefault(x => x.Id == chordOn); if (on != null) foreach (var k in KeyTools.Keys(on.Key)) r.Add(HeldMods() + " " + k); return r; }
            var h = HeldKeys(); foreach (var x in chords)
            {
                var l = KeyTools.Keys(x.Key); if (!Fits(x) || !h.All(l.Contains)) continue; string m = (RightAlt ? x.Mods | 2 : x.Mods) + " ";
                if ((x.Mods & ~4) != 0 && !(RightAlt && KeyTools.TypesOnAltGr(l[0]) && l[0] != "M" && l[0] != "2" && l[0] != "3")) r.Add(m + l[0]); if (h.Count == l.Length - 1 || h.Count > ((x.Mods & ~4) != 0 ? 0 : 1)) foreach (var z in l) if (!h.Contains(z) || h.Count > 1) r.Add(m + z);     // halbe Kombi liegt schon: den Rest abfangen
            }
            return r;
        }
        int leaked;     // so viele Zeichen hat die halbe Kombi schon in den Text geschrieben
        void Leak(string scan)
        {
            if (chords.Count == 0 || chordOn != null || KeyTools.ModOfScan(scan) != 0) return; int k; if (!Layout.ByScan.TryGetValue(scan, out k)) return; string id = Layout.Keys[k].Id; if (HeldKeys().Count == 0) leaked = 0;
            if (!caught.Any(c => c.EndsWith(" " + id)) && (RightAlt ? KeyTools.TypesOnAltGr(id) : (HeldMods() & ~4) == 0 && KeyTools.Types(id)) && !Missing().Any(z => z.Value == id)) leaked++;
        }
        // Manchmal geht ein Loslassen verloren, zum Beispiel beim Fensterwechsel. Was wirklich nicht mehr gedrueckt ist, zaehlt nicht mit.
        void Tidy(string but)
        {
            if (phys.Count == 0 || held.Count < 2) return; int k; held.RemoveWhere(h => h != but && Layout.ByScan.TryGetValue(h, out k) && !phys.Contains(k) && !(h == "1D" && RightAlt) && !Send.IsDown(VkOf(h, k)));
        }
        static int VkOf(string h, int k) { return h == "38" ? 0xA4 : h == "E038" ? 0xA5 : h == "1D" ? 0xA2 : h == "E01D" ? 0xA3 : h == "2A" ? 0xA0 : h == "36" ? 0xA1 : h == "E05B" ? 0x5B : KeyTools.Vk(Layout.Keys[k].Id); }
        void Chords(bool fresh, string scan)
        {
            if (chords.Count == 0) return; if (fresh && chordOn == null) Tidy(scan); var h = HeldKeys(); var full = chords.FirstOrDefault(x => Fits(x) && KeyTools.Keys(x.Key).Length == h.Count && KeyTools.Keys(x.Key).All(h.Contains));
            if (full != null) { if (fresh) ChordHit(full); } else if (chordOn != null && !chords.Any(x => x.Id == chordOn && KeyTools.Keys(x.Key).Any(h.Contains))) chordOn = null; Swallow(Wanted());
        }
        void ChordHit(KeyRule x) { if (chordOn != null) return; chordOn = x.Id; Send.Mask(); Player.Erase = x.Kind == "text" ? leaked : 0; leaked = 0; Run(x); }
        void Swallow(List<string> want)
        {
            var now = want.Distinct().Take(30).ToList(); if (now.SequenceEqual(caught)) return;
            if (sink != null) { for (int i = 0; i < caught.Count; i++) Native.UnregisterHotKey(sink.Handle, 60 + i); for (int i = 0; i < now.Count; i++) Native.RegisterHotKey(sink.Handle, 60 + i, (uint)int.Parse(now[i].Split(' ')[0]), (uint)KeyTools.Vk(now[i].Split(' ')[1])); } caught = now;
        }
        // Ziffernblock und Pfeilblock teilen sich in Windows die Tasten, sobald Num Lock aus ist oder Shift gehalten wird.
        static string Twin(string scan) { string e = scan.StartsWith("E0") ? scan.Substring(2) : scan; return e.Length == 2 && " 47 48 49 4B 4D 4F 50 51 52 53 ".Contains(" " + e + " ") ? (e == scan ? "E0" + e : e) : null; }
        // Dann kommt ein Kuerzel auf den Ziffernblock nie an. HEX erkennt die Taste in dem Fall selbst.
        void PadHit(string scan)
        {
            int k; if (loud != null || learning != null || KeysAsleep || Twin(scan) == null && scan != "4C" || scan.StartsWith("E0") || !Layout.ByScan.TryGetValue(scan, out k)) return;
            string id = Layout.Keys[k].Id; int i = Cfg.Rules.FindIndex(x => x.Key == id && Awake(x) && Fits(x)); if (i < 0 || HeldKeys().Count != 1) return;
            bool caps, num = Engine.Num; if (sink != null) Native.Toggles(out caps, out num); if (!num || (HeldMods() & 4) != 0) RuleHit(i);
        }
        // Eine abgefangene Taste meldet Windows nur noch als Kuerzel, das normale Mitzaehlen erfaehrt nichts davon. Darum gilt das Kuerzel selbst als gedrueckt.
        public void Caught(int vk)
        {
            string id = caught.Select(c => c.Split(' ')[1]).FirstOrDefault(c => KeyTools.Vk(c) == vk); if (id == null) return; string scan = KeyTools.Scan(id), twin = Twin(scan); int k; if (twin != null && Layout.ByScan.TryGetValue(twin, out k) && phys.Contains(k)) scan = twin; lone = null; if (held.Add(scan)) { eaten.Add(scan); Send.Mask(); Chords(true, scan); }
        }
        public Action<string> Did;                  // nur fuer den Selbsttest
        public void Run(KeyRule x)
        {
            if (x.Kind == "aktion") Do(x.Value); else if (x.Kind == "start") { if (Did != null) Did("start " + x.Value); else Open(Environment.ExpandEnvironmentVariables(x.Value.Trim().Trim('"'))); } else { Hush(x); Player.Play(x); }
        }
        static KeyRule Combo(string id, string keys) { return new KeyRule { Id = id, Kind = "tasten", Value = keys }; }
        public void Do(string what)
        {
            if (Did != null) { Did(what); return; }
            switch (what)
            {
                case "play": Media(0xB3); break; case "next": Media(0xB0); break; case "prev": Media(0xB1); break; case "louder": Media(0xAF); break; case "quieter": Media(0xAE); break; case "mute": Media(0xAD); break;
                case "splouder": Spot("hoch"); break; case "spquieter": Spot("runter"); break; case "spnext": Spot("weiter"); break; case "spprev": Spot("zurueck"); break; case "spopen": Spot("auf"); break; case "spplay": Spot("pause"); break;
                case "mic": Audio.ToggleMic(); break; case "shot": Player.Play(Combo("shot", "Win LShift S")); break; case "desktop": Player.Play(Combo("desktop", "Win D")); break; case "lock": Native.LockWorkStation(); break;
                case "tasks": Open("taskmgr.exe"); break; case "calc": Open("calc.exe"); break; case "lightnext": Next(1); break; case "lightprev": Next(-1); break; case "lightoff": if (Cfg.Light > 0) { lightWas = Cfg.Light; SetLight(0); } else SetLight(lightWas); break;
            }
        }

        // ---------- Eigene Rad-Funktion ----------
        public static readonly string[][] WheelFns = { new[]{"scroll","Scrollen"}, new[]{"spotify","Spotify"}, new[]{"tabs","Tabs wechseln"}, new[]{"zoom","Zoom"}, new[]{"seite","Seitlich scrollen"}, new[]{"undo","Rückgängig"}, new[]{"licht","Licht wechseln"}, new[]{"eigene","Eigene Tasten"} };
        public readonly WheelCatch Catch = new WheelCatch(); int wheelSum, lightWas = 100;
        public bool WheelOwn { get { return !IsOff("Rad") && Cfg.WheelFn != "scroll" && WheelFns.Any(f => f[0] == Cfg.WheelFn) && !(Cfg.WheelFn == "eigene" && Cfg.WheelA == "" && Cfg.WheelB == ""); } }
        public string WheelNow { get { return sure || Cfg.WheelMode >= 0 ? WheelNames[Math.Max(0, Math.Min(3, Cfg.WheelMode))].Substring(5) : ""; } }
        // Kategorie an oder aus: Seite weg, Funktion ruht
        public void SetOff(string page, bool off)
        {
            if (IsOff(page) == off) return; if (off) Cfg.Off.Add(page); else Cfg.Off.Remove(page); Save(); if (page == "Makros" || page == "Tasten") { Player.Stop(); ApplyRules(); } if (page == "Rad") SyncWheel(); if (page == "Mikro & Ton" && sink != null) { if (off) Audio.Stop(); else Audio.Start(); }
        }
        public void SyncWheel() { if (sink == null) return; Catch.Buttons = Cfg.WheelFn == "spotify"; Catch.Set(sure && Cfg.WheelMode == 3 && WheelOwn && !WheelPaused); }
        void WheelTurn(bool up)
        {
            if (!WheelOwn || WheelPaused) return; pressDown = false; if (Did != null) { Did("rad " + Cfg.WheelFn + (up ? " hoch" : " runter")); return; }
            switch (Cfg.WheelFn)
            {
                case "zoom": Send.Wheel(up ? 120 : -120, true, false); break; case "seite": Send.Wheel(up ? 120 : -120, false, true); break;
                case "spotify": Spot(up ? "hoch" : "runter"); break; case "tabs": Player.Play(Combo(up ? "tab1" : "tab2", TabKeys(ProgramInFront(), up))); break; case "undo": Player.Play(Combo(up ? "undo1" : "undo2", up ? "LCtrl Y" : "LCtrl Z")); break;
                case "licht": wheelSum += up ? 1 : -1; if (Math.Abs(wheelSum) >= 2) { wheelSum = 0; Next(up ? 1 : -1); } break;
                case "eigene": { string k = up ? Cfg.WheelA : Cfg.WheelB; if (k != "") Player.Play(Combo(up ? "rad1" : "rad2", k)); break; }
            }
        }


        // Fn + Pfeil: Die Tastatur meldet den Pfeil, Windows bekommt ihn aber nicht (am Geraet gemessen).
        static readonly int[] ArrowKeys = { Layout.ById["Up"], Layout.ById["Down"], Layout.ById["Left"], Layout.ById["Right"] };
        static readonly string[] ArrowScans = { "E048", "E050", "E04B", "E04D" };
        int Arrow(int i) { return i == 3 && Cfg.RightAt != 0 ? Cfg.RightAt : ArrowKeys[i]; }
        // Rechts meldet sich an einer anderen Stelle als berechnet: zweimal allein gedrueckt, dann ist sie bekannt.
        int rightGuess;
        void LearnRight()
        {
            if (phys.Count != 1) return; int x = phys.First(); if (x == Arrow(3) || x == 0) return;
            if (x != rightGuess) { rightGuess = x; return; } Cfg.RightAt = x; Save();
        }
        readonly long[] arrowSeen = { -100000, -100000, -100000, -100000 };
        public Func<bool> CanTell = Native.FrontIsNormal;      // vor Programmen mit Adminrechten sehen wir keine Tasten, dann lieber nichts tun
        void ArrowCheck(int a, int pressedAt)
        {
            if (arrowSeen[a] != -100000 && unchecked((int)arrowSeen[a] - pressedAt) > -40 || !CanTell()) return;
            FnArrow(a); if (a > 1) return;
            var t = new Timer { Interval = 400 }; t.Tick += (o, e) => { if (quitting || !phys.Contains(Arrow(a))) { t.Dispose(); return; } t.Interval = 130; FnArrow(a); }; t.Start();     // gedrueckt halten geht weiter
        }
        void FnArrow(int a)
        {
            Engine.Nudge();
            if (a == 0) SetLight(Cfg.Light / 10 * 10 + 10); else if (a == 1) SetLight((Cfg.Light + 9) / 10 * 10 - 10); else { if (Engine.AutoProfileId != null) { Cfg.ActiveId = Engine.Current.Id; Engine.AutoProfileId = null; } Next(a == 2 ? -1 : 1); }     // eigene Wahl geht vor Spiel-Profil
        }
        public void SetLight(int v)
        {
            Cfg.Light = Math.Max(0, Math.Min(100, v)); Engine.Nudge(); if (saveTimer != null) SaveSoon(); if (!Cfg.Overlay) return;
            string t = Cfg.Light == 0 ? "Licht aus" : "Licht " + Cfg.Light + " %"; if (Shown != null) Shown(t); else if (sink != null) Osd.Say(t, Cfg.Active.Colors[0], Cfg.Light);
        }
        // Rad, am Geraet gemessen: 72 01 = hoch, 72 04 = runter. 91 nennt den Modus, aber nur in dem Moment, in dem der Knopf daneben gedrueckt wird.
        // Nach dem Start ist der Modus deshalb unsicher. Dann zaehlt, was beim Drehen dazu kommt: Lautstaerke schickt bei jeder Raste eine Medientaste,
        // Musik etwa alle 0,25 s, Scrollen das Mausrad, Helligkeit gar nichts. Die erste Raste dient nur zum Hinhoeren.
        public static readonly string[] WheelNames = { "Rad: Lautstärke", "Rad: Musik", "Rad: Helligkeit", "Rad: Scrollen" };
        long wheelAt = -100000, mediaAt = -100000, scrollAt = -100000, listenAt = -100000; int wheelLight, mediaKind, alone, ticks; bool sure, listening, guessed;
        public void WheelMedia(int kind) { mediaKind = kind; mediaAt = Environment.TickCount; }
        public void WheelScroll() { scrollAt = Environment.TickCount; }
        public void WheelKnown() { sure = Cfg.WheelMode >= 0; }
        public void WheelUnsure() { sure = false; wheelAt = mediaAt = scrollAt = -100000; }
        bool WithMedia { get { if (Within(mediaAt, mediaKind == 1 ? 700 : 160)) return true; if (!Within(Audio.VolumeChangedAt, 160)) return false; mediaKind = 0; return true; } }
        void Listen(bool on) { if (on) listenAt = Environment.TickCount; if (listening == on) return; listening = on; if (sink != null) sink.Mouse(on); if (on) Unlisten(); }
        void Unlisten() { After(300, () => { if (Within(listenAt, 700)) Unlisten(); else Listen(false); }); }
        void Wheel(int code)
        {
            if (code != 1 && code != 4) return;
            if (!Within(wheelAt, 400)) { wheelLight = Cfg.Light; alone = 0; ticks = 0; } wheelAt = Environment.TickCount;
            if (sure && Cfg.WheelMode == 3) { WheelTurn(code == (Cfg.WheelUp == 4 ? 4 : 1)); return; }
            bool dim = sure && Cfg.WheelMode == 2; if (dim) Dim(code); else if (!sure) { ticks++; Listen(true); if (ticks == 1) ReadState(); } int nr = ticks;
            After(60, () =>
            {
                if (WithMedia) { alone = 0; if (dim && Cfg.WheelMode == 2 && Cfg.Light != wheelLight) SetLight(wheelLight); Cfg.WheelMode = mediaKind; sure = true; SyncWheel(); return; }
                if (dim) { if (guessed && listening && Within(scrollAt, 120)) { guessed = false; Cfg.WheelMode = 3; SyncWheel(); if (Cfg.Light != wheelLight) SetLight(wheelLight); } return; }     // doch Scrollen
                if (sure) { if (Cfg.WheelMode == 2) { if (nr != 1) Dim(code); } else if (Cfg.WheelMode < 2 && ++alone >= 3) { sure = false; ticks = 0; } return; }
                if (Within(scrollAt, 250)) { Cfg.WheelMode = 3; sure = true; SyncWheel(); } else if (nr >= 2) { Cfg.WheelMode = 2; sure = guessed = true; Dim(code); }
            });
        }
        // In 5er-Schritten bis ganz aus, hochdrehen holt das Licht zurueck
        void Dim(int code)
        {
            if (!Cfg.WheelLight || !Cfg.LightOn) return; int l = Cfg.Light; bool up = code == (Cfg.WheelUp == 4 ? 4 : 1);
            SetLight(up ? l / 5 * 5 + 5 : (l + 4) / 5 * 5 - 5);
        }
        void SetWheel(int mode)
        {
            sure = true; guessed = false; Cfg.WheelMode = mode; SyncWheel(); if (saveTimer != null) SaveSoon(); if (mode == 2 && Cfg.WheelLight) Engine.Nudge(); if (!Cfg.Overlay || mode >= WheelNames.Length) return;
            string wt = mode == 3 && WheelOwn ? "Rad: " + WheelFns.First(f => f[0] == Cfg.WheelFn)[1] : WheelNames[mode]; if (Shown != null) Shown(wt); else if (sink != null) Osd.Say(wt, Cfg.Active.Colors[0]);
        }
        public void FromKeyboard(byte[] r)
        {
            if (r[1] == 0x72) { if (r[2] == 2 || r[2] == 0) WheelButton(r[2] == 2); else Wheel(r[2]); }
            if (r[1] == 0x91) SetWheel(r[4]);
            if (r[1] == 0x70 && r[2] == 0x02) SetWinLock(!Engine.WinLock);
            if (r[1] == 0x78 && r[4] <= 1) TapReport(r[4] == 1);
            if (r[1] == 0x81 && r[4] > 0 && r[4] <= 100) { Engine.Battery = r[4]; Engine.Charging = r[3] == 1; }
        }
        void SetWinLock(bool on) { lockAt = Environment.TickCount; Engine.WinLock = on; WinTell(); }
        // Kurz rot und ein Hinweis, auch wenn man die gesperrte Taste drueckt. Sonst bleibt sie in der normalen Farbe.
        void WinTell()
        {
            bool on = Engine.WinLock; if (on) Engine.WinFlash(); string t = on ? "Windows locked" : "Windows unlocked"; if (!Cfg.Overlay) return; if (Shown != null) Shown(t); else if (sink != null) Osd.Say(t, on ? "#FF3040" : "#30E080");
        }
        static void After(int ms, Action a) { var t = new Timer { Interval = ms }; t.Tick += (o, e) => { t.Stop(); t.Dispose(); a(); }; t.Start(); }

        public void Learn(Action<bool> done)
        {
            learning = done; learnMax = new HashSet<string>(); held.Clear();
            learnTimer = new Timer { Interval = 7000 }; learnTimer.Tick += (o, e) => EndLearn(false); learnTimer.Start();
        }
        void EndLearn(bool ok) { learnTimer.Stop(); var d = learning; learning = null; held.Clear(); if (d != null) d(ok); }

        public void ApplyHotkeys()
        {
            Native.UnregisterHotKey(sink.Handle, 1); Native.UnregisterHotKey(sink.Handle, 2);
            if (!Cfg.Hotkeys) return;
            if (!Native.RegisterHotKey(sink.Handle, 1, 6, 0x21) | !Native.RegisterHotKey(sink.Handle, 2, 6, 0x22)) MessageBox.Show("Ein anderes Programm benutzt diese Tasten schon.", "HEX");
        }

        // ---------- einmal pro Sekunde ----------
        void ReadLocks(bool first)
        {
            bool caps, num; Native.Toggles(out caps, out num); if (first) { Engine.Num = num; Engine.Caps = caps; } else { SetNum(num); SetCaps(caps); }
        }
        public Action<string> Shown;                // nur fuer den Selbsttest
        public void SetNum(bool num)
        {
            if (num == Engine.Num) return; Engine.Num = num; string t = num ? "Num Lock an" : "Num Lock aus"; if (!Cfg.Overlay) return;
            if (Shown != null) Shown(t); else if (sink != null) Osd.Say(t, num ? Cfg.NumColor : "#77777D");
        }
        void SetCaps(bool caps)
        {
            if (caps == Engine.Caps) return; Engine.Caps = caps; if (Cfg.Overlay && sink != null) Osd.Say(caps ? "Caps Lock an" : "Caps Lock aus", caps ? "#FFFFFF" : "#77777D");
        }
        void Slow()
        {
            if (beat % 3 == 0) ReadLocks(false);
            // Verlorene Loslass-Meldungen (z. B. Sperrbildschirm) nicht ewig mitschleppen
            if (held.Count > 0 && Native.IdleSeconds() > 3 && learning == null) { held.Clear(); winA = winD = false; if (KeysLost != null) KeysLost(); }
            CheckGame(); if (++beat % 300 == 0) { ReadBattery(null); ReadState(); } if (beat % 600 == 90) FirmwareTick();
        }
        void CheckGame()
        {
            string id = null, n = ProgramInFront(); var g = Cfg.Games.FirstOrDefault(x => x.Process.Equals(n, StringComparison.OrdinalIgnoreCase)); if (IsOff("Spiele")) g = null; if (g != null && !string.IsNullOrEmpty(g.ProfileId)) id = g.ProfileId;
            bool game = g != null || n != "" && !NoGames.Contains(n) && Native.FrontIsFull(); if (game != InGame) { InGame = game; if (game) Player.Stop(); ApplyRules(); }
            SyncWheel(); TapGame(n, g);
            if (id == lastAuto) return; lastAuto = id; Engine.AutoProfileId = id;
            if (Cfg.Overlay) { var p = Engine.Current; Osd.Say(p.Name, p.Colors[0]); }
        }
        static readonly HashSet<string> NoGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "HEX", "explorer", "chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "vlc", "Spotify", "Discord", "LockApp", "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost", "SnippingTool", "ScreenClippingHost", "claude" };
        static int frontPid; static string frontName = "";
        static string ProgramInFront()
        {
            int pid; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid); if (pid == frontPid) return frontName; frontPid = pid; frontName = ""; if (pid == 0) return "";
            try { using (var p = Process.GetProcessById(pid)) return frontName = p.ProcessName; } catch (Exception) { return ""; }
        }
        public static List<string> RunningPrograms()
        {
            var skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "HEX", "TextInputHost", "ApplicationFrameHost", "SystemSettings", "explorer", "NVIDIA Overlay", "claude", "SignalRgb", "steamwebhelper", "ArmouryCrate", "ShellExperienceHost", "SearchHost" };
            var r = new List<string>();
            foreach (var p in Process.GetProcesses()) using (p) { try { if (p.MainWindowHandle != IntPtr.Zero && !string.IsNullOrEmpty(p.MainWindowTitle) && !skip.Contains(p.ProcessName)) r.Add(p.ProcessName); } catch (Exception) { } }
            return r.Distinct().OrderBy(x => x).ToList();
        }
        public void ReadBattery(Action done)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool c; int b = KeyboardDevice.ReadBattery(out c); if (b >= 0) { Engine.Battery = b; Engine.Charging = c; }
                if (done != null) Post(done);
            });
        }

        // ---------- Helfer ----------
        public static void Media(byte vk) { Native.keybd_event(vk, 0, 1, IntPtr.Zero); Native.keybd_event(vk, 0, 3, IntPtr.Zero); }
        public static void Open(string what, string args = "")
        {
            try { Process.Start(new ProcessStartInfo(what, args) { UseShellExecute = true }); }
            catch (Exception) { MessageBox.Show("Das Programm wurde nicht gefunden.", "HEX"); }
        }
        public void OpenArmoury() { Open("explorer.exe", @"shell:AppsFolder\B9ECED6F.ArmouryCrate_qmba6cd70vzyy!App"); }
        public void OpenSignal() { Open(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"VortxEngine\SignalRgbLauncher.exe")); }

        public void SetLogo(string id)
        {
            Cfg.Logo = id; Save(); if (tray != null) { var old = tray.Icon; tray.Icon = Logos.Small(id); old.Dispose(); }
            if (Program.Probe == null && sink != null) try { Logos.Shortcut(id, Path.GetDirectoryName(cfgFile)); } catch (Exception ex) { Log.Write("Verknüpfung: " + ex.Message); }
        }
        // Frueher hiess die App Tastatur-Cockpit: alten Autostart-Eintrag auf den neuen Namen umziehen
        static void Rename()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null && k.GetValue("Tastatur-Cockpit") != null) { Autostart = true; k.DeleteValue("Tastatur-Cockpit", false); }
                SignalBridge.Rename();
            }
            catch (Exception ex) { Log.Write("Umzug: " + ex.Message); }
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static bool Autostart
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("HEX") != null; }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue("HEX", "\"" + Assembly.GetExecutingAssembly().Location + "\" --still"); else k.DeleteValue("HEX", false);
            }
        }
    }

    // Die Logos stecken als Dateien in der exe. Kein WPF hier, damit der stille Kern klein bleibt.
    public static class Logos
    {
        public static readonly string[] Ids = { "maske", "volt", "kaiser", "ravage", "oni", "reaper", "valkyr", "hex" }, Names = { "Maske", "Volt", "Kaiser", "Ravage", "Oni", "Reaper", "Valkyr", "Sechseck" };
        public static Stream Open(string id) { return Assembly.GetExecutingAssembly().GetManifestResourceStream("logo-" + (Ids.Contains(id) ? id : Ids[0]) + ".ico"); }
        public static Stream Eyes(string id) { return Assembly.GetExecutingAssembly().GetManifestResourceStream("augen-" + (Ids.Contains(id) ? id : Ids[0]) + ".png"); }
        public static Icon Small(string id) { using (var s = Open(id)) return new Icon(s, SystemInformation.SmallIconSize); }
        // Die Verknuepfung auf dem Desktop bekommt dasselbe Bild
        public static void Shortcut(string id, string dir)
        {
            string link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "HEX.lnk"); if (!File.Exists(link)) return;
            string ico = Path.Combine(dir, "logo-" + id + ".ico"); using (var s = Open(id)) using (var f = File.Create(ico)) s.CopyTo(f);
            var t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t), l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { link });
            l.GetType().InvokeMember("IconLocation", BindingFlags.SetProperty, null, l, new object[] { ico + ",0" }); l.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
            foreach (var old in Directory.GetFiles(dir, "logo-*.ico")) if (old != ico) File.Delete(old);
            Native.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }
    }

    // Kurze Einblendung unten in der Mitte. Faengt keine Klicks ab, nimmt keinem Spiel den Fokus und lebt nur, solange sie zu sehen ist.
    // Ein einziges Fenster: Neuer Text wird darin gezeichnet, der Balken gleitet, am Ende blendet es aus.
    public class Osd
    {
        Box box; Timer timer; int until; public int Made; public bool Hidden;     // Hidden: Selbsttest zeichnet, ohne etwas zu zeigen
        public float Bar { get { return box == null ? -1 : box.Bar; } }
        public void Say(string text, string color, int level = -1)
        {
            until = Environment.TickCount + 1600; if (box == null) { box = new Box(); Made++; }
            box.Set(text, color, level); if (!Hidden) Native.ShowWindow(box.Handle, 8);
            if (timer == null) { timer = new Timer(); timer.Tick += (o, e) => Step(); } timer.Interval = 15; timer.Start();
        }
        void Step()
        {
            int left = unchecked(until - Environment.TickCount); bool moving = box.Slide(); double goal = left > 0 ? 0.96 : 0, o = box.Opacity;
            if (Math.Abs(goal - o) > 0.01) { box.Opacity = goal > o ? Math.Min(goal, o + 0.16) : Math.Max(goal, o - 0.08); moving = true; }
            if (left <= 0 && box.Opacity < 0.02) { Close(); return; }
            timer.Interval = moving ? 15 : Math.Max(15, left);
        }
        public void Close() { if (timer != null) { timer.Dispose(); timer = null; } if (box != null) { box.Dispose(); box = null; } }

        class Box : Form
        {
            string text = ""; Color dot; readonly Font font; readonly float k; int level = -1; public float Bar;
            public Box()
            {
                FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(28, 28, 30); AutoScaleMode = AutoScaleMode.None; Opacity = 0;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
                using (var g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96; font = new Font("Segoe UI Semibold", 16 * k, GraphicsUnit.Pixel);
            }
            public void Set(string t, string hex, int bar)
            {
                if (level < 0) Bar = bar; text = t; level = bar; var c = Rgb.Parse(hex); dot = Color.FromArgb(c.R, c.G, c.B); int w, h = (int)((level < 0 ? 44 : 56) * k);
                using (var g = Graphics.FromHwnd(IntPtr.Zero)) w = level < 0 ? (int)(g.MeasureString(t, font).Width + 58 * k) : (int)(240 * k);
                if (w != Width || h != Height || Region == null)
                {
                    var a = Screen.PrimaryScreen.WorkingArea; Bounds = new Rectangle(a.Left + (a.Width - w) / 2, a.Bottom - h - (int)(56 * k), w, h);
                    IntPtr rg = Native.CreateRoundRectRgn(0, 0, w + 1, h + 1, (int)(14 * k), (int)(14 * k)); var old = Region; Region = Region.FromHrgn(rg); Native.DeleteObject(rg); if (old != null) old.Dispose();
                }
                Invalidate();
            }
            public bool Slide() { if (level < 0 || Bar == level) return false; Bar += (level - Bar) * 0.28f; if (Math.Abs(level - Bar) < 0.3f) Bar = level; Invalidate(); return true; }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x20 | 0x80 | 0x08000000 | 8 | 0x80000; return p; } }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(dot))
                {
                    if (level < 0) g.FillRectangle(b, 18 * k, 15 * k, 4 * k, Height - 30 * k);
                    else { float full = Width - 36 * k; using (var rail = new SolidBrush(Color.FromArgb(62, 62, 66))) g.FillRectangle(rail, 18 * k, 37 * k, full, 5 * k); g.FillRectangle(b, 18 * k, 37 * k, full * Bar / 100f, 5 * k); }
                }
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; g.DrawString(text, font, Brushes.White, (level < 0 ? 32 : 14) * k, level < 0 ? (Height - font.Height) / 2f : 9 * k);
            }
            protected override void Dispose(bool d) { if (d) font.Dispose(); base.Dispose(d); }
        }
    }
}
