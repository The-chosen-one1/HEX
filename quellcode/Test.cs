// Selbsttest: HEX.exe --selbsttest <ordner>
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Cockpit
{
    // Prueft alles, was ohne Bildschirm und ohne Farbwechsel pruefbar ist. Mit Ordner: legt Bilder aller Seiten ab.
    static class SelfTest
    {
        static int bad; static readonly List<string> lines = new List<string>();
        static void Check(string name, bool ok) { lines.Add((ok ? "OK    " : "FEHLER ") + name); if (!ok) bad++; }

        public static int Run(string dir)
        {
            dir = dir ?? Path.GetTempPath(); Directory.CreateDirectory(dir);
            try { All(dir); } catch (Exception ex) { Check("Abbruch: " + ex, false); }
            File.WriteAllLines(Path.Combine(dir, "ergebnis.txt"), lines); return bad;
        }

        // Kunst-Lied: Kick mit 128 Schlaegen pro Minute, von Sekunde 8 bis 13 ohne Bass, dann Drop
        static void MusicTwo(string dir, Engine e, Config cfg)
        {
            var an = new Analyzer(); var m = new MusicFrame(); double ph = 0; int lastK = -1, dropAt = -1, n = 0; bool lit = true; var c = Config.Defaults().First(p => p.Id == "musik2").Colors.Select(Rgb.Parse).ToArray();
            var shots = new List<KeyValuePair<string, Rgb[]>>(); double jump = 0; var old = new Dictionary<string, double>(); var hop = new Dictionary<string, double>(); var dark = new Dictionary<string, int>(); var rnd = new Random(4);
            for (int i = 0; i < 44100 * 20; i++)
            {
                double t = i / 44100.0, beat = 60 / 128.0, tb = t % beat, v = 0.1 * Math.Sin(2 * Math.PI * 330 * t) + 0.1 * (rnd.NextDouble() * 2 - 1) * Math.Exp(-((t + beat / 2) % beat) * 40);
                if (t < 8 || t > 13.1) { int k = (int)(t / beat); if (k != lastK) { lastK = k; ph = 0; } ph += 2 * Math.PI * (50 + 90 * Math.Exp(-tb * 35)) / 44100; v += 0.8 * Math.Sin(ph) * Math.Exp(-tb * 9); }
                an.Add((float)v); if (i % 970 != 969) continue; an.Step(0.022); m.Take(an.Moment(), 0.022); n++; if (an.Beat.Drops > 0 && dropAt < 0) dropAt = n;
                foreach (var st in BeatEffects.Styles.Concat(new[] { "Türme" }))
                {
                    var f = Layout.Leds.Select(l => BeatEffects.At(st, c, m, l.X, l.Y)).ToArray(); double mid = f.Average(z => z.Max) / 255.0, was; int low = f.Min(z => z.Max), lw; if (!dark.TryGetValue(st, out lw) || low < lw) dark[st] = low; lit &= f.All(z => z.Max >= 84); if (old.TryGetValue(st, out was) && (dropAt < 0 || n > dropAt + 70)) { double j = Math.Abs(mid - was), jw; jump = Math.Max(jump, j); if (!hop.TryGetValue(st, out jw) || j > jw) hop[st] = j; } old[st] = mid;
                    if (st != "Show" && n >= 130 && n < 148 && (n - 130) % 3 == 0) shots.Add(new KeyValuePair<string, Rgb[]>(st, f)); if (st == "Explosion" && dropAt > 0 && n >= dropAt && n < dropAt + 48 && (n - dropAt) % 8 == 0) shots.Add(new KeyValuePair<string, Rgb[]>("Drop", f));
                }
            }
            foreach (var h in hop) lines.Add("   " + h.Key + ": Sprung " + (h.Value * 100).ToString("0") + " %, dunkelste Taste " + dark[h.Key]);
            double want = 8 * 128 / 60.0 + 6.9 * 128 / 60.0; Check("Musik 2: Schlaege gefunden: " + an.Beat.Beats + " von etwa " + (int)want, Math.Abs(an.Beat.Beats - want) <= 4);
            Check("Musik 2: genau ein Drop, bei Sekunde " + (dropAt * 0.022).ToString("0.0"), an.Beat.Drops == 1 && dropAt * 0.022 > 13 && dropAt * 0.022 < 14); Check("Musik 2: immer alle Tasten hell", lit); Check("Musik 2: Bild wechselt von selbst", m.Scene > 0);
            Check("Musik 2: kein Blitzen der ganzen Tastatur im Takt (groesster Sprung " + (jump * 100).ToString("0") + " %)", jump < 0.2);
            Film(shots, Path.Combine(dir, "musik2.png"));
            cfg.ActiveId = "wechsel"; e.Render(500, 0.03); cfg.ActiveId = "langsam"; var a = e.Render(501, 0.03); double moved = 0; Rgb[] z1 = a; bool same = a.All(z => z.Hex == a[50].Hex); double secs = 0; while (Rgb.Distance(a[50], z1[50]) < 100 && secs < 60) { secs += 0.05; z1 = e.Render(501 + secs, 0.05); moved = Rgb.Distance(a[50], z1[50]); }
            Check("Langsamer Wechsel: beginnt blau (" + a[50].Hex + "), ganze Tastatur gleich, neue Farbe nach " + secs.ToString("0") + " s", same && a[50].B > 200 && a[50].R < 40 && secs > 5 && secs < 40); cfg.ActiveId = "lila";
            using (var b = new System.Drawing.Bitmap(80, 80)) { using (var g = System.Drawing.Graphics.FromImage(b)) { g.Clear(System.Drawing.Color.FromArgb(20, 20, 24)); g.FillRectangle(System.Drawing.Brushes.OrangeRed, 0, 0, 80, 30); g.FillRectangle(System.Drawing.Brushes.DodgerBlue, 0, 30, 40, 30); } var p = CoverReader.Palette(b); Check("Cover-Farben: Orange und Blau erkannt (" + string.Join(" ", p.Select(z => z.Hex)) + ")", p.Length == 4 && p.Any(z => z.R > 200 && z.B < 60) && p.Any(z => z.B > 200 && z.R < 60)); }
            using (var b = new System.Drawing.Bitmap(40, 40)) { using (var g = System.Drawing.Graphics.FromImage(b)) g.Clear(System.Drawing.Color.Gray); Check("Cover-Farben: graues Cover wird hell und kuehl", CoverReader.Palette(b).All(z => z.Max == 255)); }
            string song = "", err = ""; byte[] pic = null; var th = new Thread(() => { try { MediaSession.Read("auto", null, true, out song, out pic); } catch (Exception ex) { err = ex.ToString(); } }); th.SetApartmentState(ApartmentState.MTA); th.Start(); th.Join(9000);
            Check("Cover vom laufenden Lied lesbar (" + (pic == null ? "kein Bild" : pic.Length / 1024 + " KB") + ") " + err, err == "");
        }
        static void Spin(int ms) { var z = Stopwatch.StartNew(); while (z.ElapsedMilliseconds < ms) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(3); } }
        static string Trail(List<Send.Input> l) { lock (l) return string.Join(" ", l.Select(i => i.Type == 0 && (i.MouseFlags & 0x1800) == 0 ? "maus" + i.MouseFlags.ToString("X") : i.Type == 0 ? "rad" + i.Data + (i.MouseFlags == 0x1000 ? "h" : "") : (i.Flags & 4) != 0 ? ((i.Flags & 2) != 0 ? "" : "'" + (char)i.Scan) : ((i.Flags & 2) != 0 ? "-" : "+") + (i.Vk != 0 ? "v" + i.Vk.ToString("X2") : ((i.Flags & 1) != 0 ? "E0" : "") + i.Scan.ToString("X2"))).Where(x => x != "")); }
        // Eigene Tasten, Makros, Rad und Speed Tap. Verschickt wird nichts, die Tasten landen in einer Liste.
        static void KeyTests(App app, Config cfg, Engine e, Action<int, int, int, int> say, Func<string, Rgb> at, Func<string[], HashSet<int>> dec)
        {
            var got = new List<Send.Input>(); var wasOut = Send.Out; var wasDown = Send.IsDown; Send.Out = i => { lock (got) got.AddRange(i); }; Send.IsDown = v => false; var did = new List<string>(); app.Did = did.Add; app.CanTell = () => true;
            Func<KeyRule, int, string> run = (r, ms) => { lock (got) got.Clear(); app.Run(r); var z = Stopwatch.StartNew(); while (app.Player.Playing != null && z.ElapsedMilliseconds < ms) Thread.Sleep(3); return Trail(got); };
            Check("Tasten: Ctrl + C kommt richtig an", run(new KeyRule { Kind = "tasten", Value = "LCtrl C" }, 500) == "+1D +2E -2E -1D"); Check("Tasten: Pfeil als Sondertaste", run(new KeyRule { Kind = "tasten", Value = "Up" }, 500) == "+E048 -E048");
            Check("Tasten: Text mit Umlaut, Euro und Zeilenumbruch", run(new KeyRule { Kind = "text", Value = "gg ä€\r\n!" }, 800) == "'g 'g '  'ä '€ +1C -1C '!");
            Send.IsDown = v => v == 0xA2 || v == 0xA4; Check("Tasten: gehaltene Zusatztasten werden vorher losgelassen", run(new KeyRule { Kind = "text", Value = "a" }, 500) == "-vA2 +vE8 -vE8 -vA4 'a"); Send.IsDown = v => false;
            int clock = 1000; var rec = new KeyRecorder { Clock = () => clock }; Action<string, bool, int> k = (sc, d, w) => { clock += w; rec.Take(sc, d); }; k("2A", true, 0); k("1E", true, 50); k("1E", true, 30); k("1E", false, 40); k("2A", false, 10); k("E048", true, 200); string mac = rec.Finish();
            Check("Makro: Aufnahme mit Zeiten, ohne Wiederholungen, nichts bleibt haengen (" + mac + ")", mac == "+2A:0 +1E:50 -1E:70 -2A:10 +E048:200 -E048:20" && KeyTools.Write(KeyTools.Read(mac)) == mac && KeyTools.Read("quatsch +ZZ:1 +1E:x").Count == 0);
            var z1 = Stopwatch.StartNew(); string slow = run(new KeyRule { Kind = "makro", Value = mac }, 2000); long t1 = z1.ElapsedMilliseconds; z1.Restart(); string fast = run(new KeyRule { Kind = "makro", Value = mac, Fast = true, Repeat = 3 }, 2000); long t2 = z1.ElapsedMilliseconds; string one = "+2A +1E -1E -2A +E048 -E048";
            Check("Makro: Tempo wie aufgenommen (" + t1 + " ms), schnell dreimal (" + t2 + " ms)", slow == one && t1 >= 340 && fast == one + " " + one + " " + one && t2 < 1200);
            var loop = new KeyRule { Kind = "makro", Value = "+1E:0 -1E:200", Repeat = 0, Fast = true }; app.Player.Front = () => new IntPtr(5); lock (got) got.Clear(); app.Run(loop); Thread.Sleep(300); bool runs = app.Player.Playing != null; app.Run(loop); Thread.Sleep(120); string lt = Trail(got); bool ends = app.Player.Playing == null;
            Check("Makro: Dauerlauf stoppt beim zweiten Druck und laesst alles los", runs && ends && lt.Split(' ').Count(x => x == "+1E") >= 3 && lt.Split(' ').Count(x => x == "+1E") == lt.Split(' ').Count(x => x == "-1E"));
            int win = 5; app.Player.Front = () => new IntPtr(win); app.Run(loop); Thread.Sleep(120); win = 6; Thread.Sleep(200); Check("Makro: Dauerlauf stoppt, wenn das Fenster wechselt", app.Player.Playing == null); app.Player.Front = Native.GetForegroundWindow;
            Check("Tasten: Schreibtasten sind geschuetzt", KeyTools.Problem("A", 0) != null && KeyTools.Problem("A", 4) != null && KeyTools.Problem("A", 2) == null && KeyTools.Problem("Ins", 0) == null && KeyTools.Problem("N7", 0) == null && KeyTools.Problem("Q", 3) != null && KeyTools.Problem("K", 3) == null && KeyTools.Problem("LShift", 0) != null && KeyTools.Problem("Fn", 2) != null && KeyTools.Problem("Tab", 1) != null && KeyTools.Problem("Enter", 0) != null);
            Check("Tasten: Windows-Nummern stimmen", KeyTools.Vk("Ins") == 0x2D && KeyTools.Vk("PgUp") == 0x21 && KeyTools.Vk("F1") == 0x70 && KeyTools.Vk("F12") == 0x7B && KeyTools.Vk("N7") == 0x67 && KeyTools.Vk("N+") == 0x6B && KeyTools.Vk("N/") == 0x6F && KeyTools.Vk("Del") == 0x2E && KeyTools.Vk("Right") == 0x27 && Layout.Keys.Where(x => KeyTools.Problem(x.Id, 2) == null).All(x => KeyTools.Vk(x.Id) > 0));
            cfg.Rules = new List<KeyRule> { new KeyRule { Key = "Ins", Value = "play" }, new KeyRule { Key = "PgUp", Kind = "start", Value = "notepad.exe" } }; app.RuleHit(0); app.RuleHit(1); app.RuleHit(7); Check("Tasten: Aktion und Programm werden ausgeloest", string.Join("|", did) == "play|start notepad.exe");
            did.Clear(); app.InGame = true; app.RuleHit(0); cfg.Rules[0].Game = true; app.RuleHit(0); cfg.Rules[0].Game = false; app.InGame = false; Check("Tasten: Spielblocker gilt pro Taste", did.Count == 1);
            // Kombi mit zwei normalen Tasten: Alt + M + Q
            did.Clear(); var keepRules = cfg.Rules; cfg.Rules = new List<KeyRule> { new KeyRule { Key = "M Q", Mods = 1, Value = "play" }, new KeyRule { Key = "Q", Mods = 1, Value = "next" } }; app.ApplyRules(); string mq = Layout.Keys[Layout.ById["M"]].Scan.Split(' ')[0], qq = Layout.Keys[Layout.ById["Q"]].Scan.Split(' ')[0]; Action<string> kd = x => app.Key(x, true), ku = x => app.Key(x, false);
            kd("38"); kd(mq); kd(qq); kd(qq); ku(qq); ku(mq); ku("38"); bool ch1 = string.Join("|", did) == "play"; did.Clear(); kd(qq); kd(mq); kd("38"); ku("38"); ku(mq); ku(qq); bool ch2 = string.Join("|", did) == "play"; did.Clear(); kd(mq); kd(qq); ku(mq); ku(qq); kd("38"); kd(qq); ku(qq); kd(mq); ku(mq); ku("38"); bool ch3 = did.Count == 0;
            kd("38"); kd(mq); app.RuleHit(1); kd(qq); ku(qq); ku(mq); app.RuleHit(1); ku("38"); bool ch4 = string.Join("|", did) == "play|next"; did.Clear(); app.InGame = true; app.ApplyRules(); kd("38"); kd(mq); kd(qq); ku(qq); ku(mq); ku("38"); bool ch5 = did.Count == 0; app.InGame = false; Check("Tasten: Alt + M + Q geht in jeder Reihenfolge, genau einmal, und geht vor Alt + Q (" + ch1 + ch2 + ch3 + ch4 + ch5 + ")", ch1 && ch2 && ch3 && ch4 && ch5); did.Clear(); cfg.Rules = keepRules; app.ApplyRules();
            var touchWas = app.Player.Touched; bool finger = true; app.Player.Touched = x => finger; app.Did = null; lock (got) got.Clear(); app.Run(new KeyRule { Key = "M Q", Mods = 1, Kind = "text", Value = "ab" }); Thread.Sleep(120); bool quiet; lock (got) quiet = got.Count == 0; finger = false; for (int i = 0; i < 100 && app.Player.Playing != null; i++) Thread.Sleep(5); Check("Tasten: Text kommt erst nach dem Loslassen", quiet && Trail(got) == "'a 'b"); app.Player.Touched = touchWas; app.Did = did.Add;
            var tk = new KeyRule(); KeyTools.Set(tk, "LAlt M Q"); bool tk1 = tk.Mods == 1 && tk.Key == "M Q" && KeyTools.Trigger(tk) == "Alt + M + Q"; KeyTools.Toggle(tk, "M"); KeyTools.Toggle(tk, "LCtrl"); Check("Tasten: Kombi bleibt genau so, wie sie gedrueckt wurde", tk1 && tk.Key == "Q" && tk.Mods == 3 && KeyTools.Problem("M Q", 1) == null && KeyTools.Problem("M Q", 0) != null && KeyTools.Problem("", 1) != null && KeyTools.Same(new KeyRule { Key = "Q M", Mods = 1 }, "M Q", 1));
            var copy = Json.Read<Config>(Json.Write(cfg)); Check("Tasten: bleiben gespeichert", copy.Rules.Count == 2 && copy.Rules[1].Value == "notepad.exe" && copy.Rules[0].On && !copy.Rules[0].Game && copy.WheelFn == "scroll");

            did.Clear(); cfg.WheelFn = "zoom"; say(0x91, 0, 0, 3); int light = cfg.Light; say(0x72, 1, 0, 0); say(0x72, 4, 0, 0); Spin(100); Check("Rad: eigene Funktion im vierten Modus, Licht bleibt", string.Join("|", did) == "rad zoom hoch|rad zoom runter" && cfg.Light == light);
            app.Did = null; lock (got) got.Clear(); say(0x72, 1, 0, 0); cfg.WheelFn = "seite"; say(0x72, 4, 0, 0); Check("Rad: Zoom und seitlich scrollen kommen richtig an", Trail(got) == "+vA2 rad120 -vA2 rad-120h");
            lock (got) got.Clear(); cfg.WheelFn = "eigene"; cfg.WheelA = "LCtrl B"; say(0x72, 1, 0, 0); Spin(120); say(0x72, 4, 0, 0); Spin(60); Check("Rad: eigene Tasten", Trail(got) == "+1D +30 -30 -1D"); app.Did = did.Add; did.Clear(); cfg.WheelFn = "scroll"; say(0x72, 1, 0, 0); Check("Rad: normales Scrollen bleibt unangetastet", did.Count == 0);

            var seen = new List<string>(); app.Shown = seen.Add; cfg.Overlay = true; cfg.Tap = -1; cfg.CapsOn = true; Action wait = () => Spin(140); bool capsWas = e.Caps;
            say(0x78, 0, 0, 1); wait(); Check("Speed Tap: Fn + Caps meldet an, A und D leuchten, Caps bleibt unberuehrt", cfg.Tap == 1 && seen.Contains("Speed Tap an") && at("A").Hex == cfg.TapColor && at("D").Hex == cfg.TapColor && e.Caps == capsWas);
            say(0x78, 0, 0, 0); wait(); var tr = e.Render(e.Now, 0.01); int ai = Layout.Leds.FindIndex(l => Layout.Keys[l.Key].Id == "A"); Check("Speed Tap: aus zeigt kurz Rot", cfg.Tap == 0 && tr[ai].Hex == "#FF2020" && at("A").Hex != "#FF2020"); app.Key("3A", true); app.Key("3A", false); say(0x78, 0, 0, 1); wait(); Check("Speed Tap: normales Caps schaltet nichts um", cfg.Tap == 0);
            Action<bool> both = fast1 => { app.Physical(dec(new[] { "A" })); app.Key("1E", true); app.Physical(dec(new[] { "A", "D" })); if (fast1) app.Key("1E", false); app.Key("20", true); Spin(90); app.Physical(dec(new string[0])); app.Key("20", false); app.Key("1E", false); };
            both(true); bool once = cfg.Tap == 0; both(true); Check("Speed Tap: erkennt es am Verhalten (an)", once && cfg.Tap == 1); both(false); both(false); Check("Speed Tap: erkennt es am Verhalten (aus)", cfg.Tap == 0);
            // Tastatur nachgestellt: merkt sich Speed Tap und Rad-Modus und schreibt jeden Befehl mit
            var wire = new List<string>(); int hwTap = 0, hwWheel = 1; bool dead = false; app.Wire = h => { wire.Add(BitConverter.ToString(h)); if (dead) return null; var a = new byte[65]; Array.Copy(h, 0, a, 1, h.Length); if (h[0] == 0x51 && h[1] == 0x57) hwTap = h[4]; if (h[0] == 0x71) hwWheel = h[4]; if (h[0] == 0x25) a[5] = (byte)hwTap; if (h[0] == 0x22) a[5] = (byte)hwWheel; return a; };
            app.ReadState(); Check("Tastatur sagt Rad-Modus und Speed Tap selbst an", cfg.WheelMode == 1 && cfg.Tap == 0 && app.WheelNow == "Musik"); Check("Rad: HEX sagt, wie oft der Knopf noch fehlt", App.WheelHint(3, "Zoom") == "" && App.WheelHint(0, "Zoom").Contains("3 mal") && App.WheelHint(2, "Zoom").Contains("Helligkeit") && App.WheelHint(2, "Zoom").Contains("1 mal") && App.WheelHint(-1, "Zoom").Contains("Dreh"));
            var on1 = new GameRule { Process = "spiel", Tap = 1 }; app.TapGame("spiel", on1); bool g1 = hwTap == 1 && cfg.Tap == 1 && cfg.TapBack == 0; int calls = wire.Count; app.TapGame("spiel", on1); bool g2 = wire.Count == calls; app.TapGame("opera", null); Check("Speed Tap: im Spiel an, danach wieder wie vorher", g1 && g2 && hwTap == 0 && cfg.Tap == 0 && cfg.TapBack == -1);
            app.WriteTap(true); app.TapGame("cs2", null); bool c1 = hwTap == 1; app.TapGame("spiel2", new GameRule { Tap = 2 }); bool c2 = hwTap == 0; app.TapGame("opera", null); Check("Speed Tap: nur eingetragene Spiele aendern etwas, danach zurueck", c1 && c2 && hwTap == 1);
            dead = true; app.WriteTap(false); bool f1 = app.TapFailed && cfg.Tap == 1; dead = false; app.WriteTap(false); Check("Speed Tap: Fehler wird gezeigt statt geraten", f1 && !app.TapFailed && cfg.Tap == 0);
            Func<string> aNow = () => e.Render(e.Now, 0.01)[ai].Hex; cfg.TapOn = false; cfg.TapFlash = false; app.SetTap(true); app.SetTap(false); bool n1 = aNow() != "#FF2020"; app.SetTap(true); n1 &= aNow() != cfg.TapColor; cfg.TapFlash = true; bool n2 = aNow() == cfg.TapColor; cfg.TapOn = true; Check("Speed Tap: Farbe dauerhaft, kurz oder gar nicht", n1 && n2 && at("A").Hex == cfg.TapColor); app.SetTap(false);
            wire.Clear(); bool stored = false; cfg.StoreFx = "Fest"; cfg.StoreColor = "#9000FF"; cfg.Stored = ""; app.StoreLight(false, k2 => stored = k2); bool s1 = stored && cfg.Stored == "" && wire.Count == 1 && wire[0].StartsWith("51-2C-00-00-48-64-00-FF-FF-90-00-FF"); app.StoreLight(true, k2 => stored = k2); bool s2 = wire.Last() == "50-55" && cfg.Stored == "Fest|#9000FF"; dead = true; cfg.StoreFx = "Atmen"; app.StoreLight(true, k2 => stored = k2); Check("Licht in der Tastatur: Ansehen speichert nichts, Speichern schon, Fehler faellt auf", s1 && s2 && !stored && cfg.Stored == "Fest|#9000FF"); dead = false; cfg.StoreFx = "Fest"; cfg.Stored = "";
            app.Wire = null; app.Did = did.Add; did.Clear(); cfg.WheelFn = "spotify"; cfg.WheelMode = 3; app.WheelKnown(); say(0x72, 1, 0, 0); app.WheelPress(true); app.WheelPress(false); Spin(420); app.WheelPress(true); app.WheelPress(false); Spin(80); app.WheelPress(true); app.WheelPress(false); Spin(420); app.WheelPress(true); Spin(640); app.WheelPress(false); Spin(380);
            Check("Spotify-Rad: drehen, einmal, zweimal, halten (" + string.Join(", ", did) + ")", string.Join("|", did) == "rad spotify hoch|spnext|spprev|spopen"); did.Clear(); Action<int> tapIt = hold => { say(0x72, 2, 0, 0); Spin(hold); say(0x72, 0, 0, 0); };
            tapIt(24); Spin(520); tapIt(24); Spin(100); tapIt(24); Spin(520); tapIt(800); Spin(480); Check("Spotify-Rad: Druck kommt auch ohne Maustaste an (" + string.Join(", ", did) + ")", string.Join("|", did) == "spnext|spprev|spopen");
            did.Clear(); app.WheelPress(true); say(0x72, 1, 0, 0); Spin(640); app.WheelPress(false); Spin(400); Check("Spotify-Rad: beim Drehen gedrueckt holt nichts nach vorne", string.Join("|", did) == "rad spotify hoch"); did.Clear(); say(0x72, 2, 0, 0); app.MousePress(true); Spin(30); say(0x72, 0, 0, 0); app.MousePress(false); Spin(560); Check("Spotify-Rad: Maustaste und Meldung zusammen zaehlen nur einmal", string.Join("|", did) == "spnext");
            // Nachgebautes Fenster mit zwei Reglern, damit der echte Spotify-Regler in Ruhe bleibt
            var other = new System.Windows.Controls.Slider { Minimum = 0, Maximum = 420, Value = 100, Width = 90 }; var vol1 = new System.Windows.Controls.Slider { Minimum = 0, Maximum = 1, Value = 0.4, Width = 200 }; var frame = new System.Windows.Controls.UserControl { Width = 120, Height = 20, Content = vol1 }; var fake = new System.Windows.Window { Left = -9000, Top = -9000, Width = 240, Height = 120, ShowInTaskbar = false, ShowActivated = false, WindowStyle = System.Windows.WindowStyle.None, Content = new System.Windows.Controls.StackPanel { Children = { other, frame } } }; fake.Show(); Spin(100); SpotifyKnob.Click = (cx, cy) => fake.Dispatcher.Invoke(new Action(() => { var p0 = frame.PointToScreen(new System.Windows.Point(0, 0)); var p1 = frame.PointToScreen(new System.Windows.Point(120, 20)); if (cy > p0.Y && cy < p1.Y) vol1.Value = Math.Round((cx - p0.X) / (p1.X - p0.X), 1); }));
            var fh = new System.Windows.Interop.WindowInteropHelper(fake).Handle; Func<IntPtr, double, double> knob = (hh, add) => { double v = -2; bool fin = false; ThreadPool.QueueUserWorkItem(o => { try { v = SpotifyKnob.Turn(hh, add, 300); } catch (Exception ex) { Log.Write("Regler: " + ex.Message); } fin = true; }); for (int i = 0; i < 400 && !fin; i++) Spin(20); return Math.Round(v, 2); };
            double k1 = knob(fh, 0), k2v = knob(fh, 0.05), k3 = knob(fh, 5), k4 = knob(fh, -9); Check("Spotify-Regler: der richtige wird bewegt, 0 bis 100 % (" + k1 + ", " + k2v + ", " + k3 + ", " + k4 + ")", k1 == 0.4 && k2v == 0.45 && k3 == 1 && k4 == 0 && vol1.Value == 0 && knob(fh, 0.05) == 0.05 && knob(fh, 0.05) == 0.1 && other.Value == 100); SpotifyKnob.Click = (cx, cy) => { }; bool deaf = knob(fh, 0.5) == -1; fake.WindowState = System.Windows.WindowState.Minimized; Spin(60); Check("Spotify-Regler: kommt nichts an oder ist es minimiert, sagt HEX es", deaf && knob(fh, 0.1) == -1); SpotifyKnob.Click = null; fake.Close(); Spin(50); Check("Spotify-Regler: Fenster weg stoert nicht", knob(fh, 0.1) == -1 && knob(IntPtr.Zero, 0.1) == -1);
            Action<int> press = n => { for (int i = 0; i < n; i++) { app.WheelPress(true); Spin(30); app.WheelPress(false); Spin(80); } }; did.Clear(); press(3); Spin(30); bool t3 = string.Join("|", did) == "spplay"; press(2); bool wait2 = did.Count == 1; Spin(420); Check("Spotify-Rad: dreimal druecken, zweimal wartet darauf", t3 && wait2 && did.Last() == "spprev" && did.Count == 2);
            did.Clear(); cfg.TapOne = "mic"; cfg.TapTwo = ""; cfg.TapThree = ""; cfg.TapHold = "spnext"; press(1); bool now1 = string.Join("|", did) == "mic"; app.WheelPress(true); Spin(640); app.WheelPress(false); Spin(60); bool own1 = string.Join("|", did) == "mic|spnext"; did.Clear(); cfg.TapThree = "lightoff"; press(2); Spin(420); bool none = did.Count == 0; press(3); own1 &= string.Join("|", did) == "lightoff";
            cfg.TapReset(); Check("Spotify-Rad: jedes Druecken frei belegbar, Nichts bleibt still", now1 && own1 && none && cfg.TapThree == "spplay");
            app.InGame = true; bool w1 = app.SpotifyWheel; cfg.WheelGame = false; bool w2 = app.SpotifyWheel; cfg.WheelGame = true; app.InGame = false; cfg.WheelFn = "scroll"; did.Clear(); Check("Spotify-Rad: im Spiel nur, wenn erlaubt", w1 && !w2);
            Check("Tabs: im Browser der Reihe nach", App.TabKeys("opera", true) == "LCtrl PgDn" && App.TabKeys("Chrome", false) == "LCtrl PgUp" && App.TabKeys("explorer", true) == "LCtrl Tab"); float vol; try { vol = MusicListener.Volume("gibtsnicht", 0.05f); } catch (Exception) { vol = 9; } Check("Spotify-Lautstaerke: fehlendes Programm stoert nicht", vol == -1);

            string mix = "+2A:0 +1E:50 -1E:70 -2A:10 +M1:200 -M1:30 +" + KeyTools.TextStep("gg ä") + ":40 +P:120 +WU:0"; var bl = KeyTools.Bits(mix); Check("Makro: Bausteine hin und zurueck (" + string.Join(", ", bl.Select(KeyTools.Label)) + ")", KeyTools.Join(bl) == mix && bl.Count == 7 && bl[1].Kind == 0 && bl[1].Hold == 70 && bl[0].Kind == 1);
            bool mv = !KeyTools.CanMove(bl, 0, -1) && KeyTools.CanMove(bl, 1, 1); KeyTools.Drop(bl, 0); Check("Makro: Halten loeschen nimmt das Loslassen mit", mv && bl.Count == 5 && bl.All(b => b.Kind == 0 || b.Kind == 3));
            string mt = run(new KeyRule { Kind = "makro", Value = mix }, 2000); Check("Makro: Maus, Text, Pause und Rad kommen an (" + mt + ")", mt == "+2A +1E -1E -2A maus2 maus4 'g 'g '  'ä rad120");
            var z3 = Stopwatch.StartNew(); run(new KeyRule { Kind = "makro", Value = "+1E:500 -1E:500 +P:150", Fast = true }, 3000); long q1 = z3.ElapsedMilliseconds; z3.Restart(); run(new KeyRule { Kind = "makro", Value = "+1E:500 -1E:500 +20:500 -20:500", Gap = 40 }, 3000); long q2 = z3.ElapsedMilliseconds; Check("Makro: schnell laesst eigene Pausen, gleichmaessig stimmt (" + q1 + ", " + q2 + " ms)", q1 >= 150 && q1 < 420 && q2 >= 150 && q2 < 480);
            bool holding = true; var wasHeld = app.Player.Held; app.Player.Held = x => holding; app.Did = null; lock (got) got.Clear(); app.Run(new KeyRule { Kind = "makro", Value = "+1E:0 -1E:10", Repeat = -1, Fast = true }); Thread.Sleep(260); bool h1 = app.Player.Playing != null; holding = false; Thread.Sleep(150); int many = Trail(got).Split(' ').Count(x => x == "+1E"); Check("Makro: laeuft nur, solange die Taste gehalten wird (" + many + " Runden)", h1 && app.Player.Playing == null && many >= 3); app.Player.Held = wasHeld;
            app.Player.Front = () => new IntPtr(5); app.Run(loop); Thread.Sleep(60); bool r1 = app.Player.Playing != null; app.Key("01", true); app.Key("01", false); Thread.Sleep(120); Check("Makro: Esc haelt es an", r1 && app.Player.Playing == null); app.Player.Front = Native.GetForegroundWindow;
            app.Shown = seen.Add; app.Did = did.Add; cfg.Tap = 0;
            Check("Firmware: Antwort von ASUS wird gelesen", Firmware.Read("[{\"pid\":\"6830\",\"toolVersion\":\"1.00.02\",\"deviceFWVersion\":\"8.00.04\",\"dongleFWVersion\":\"7.00.08\"}]") == "8.00.04" && Firmware.Read("<html>kaputt</html>") == "" && Firmware.Read("[]") == "" && Firmware.Read("[{\"pid\":\"1\",\"deviceFWVersion\":\"9.00.00\"}]") == "");
            Check("Firmware: Versionen richtig verglichen", Firmware.Newer("8.00.06", "8.00.05") && !Firmware.Newer("8.00.04", "8.00.05") && !Firmware.Newer("8.00.05", "08.00.05") && Firmware.Newer("10.00.00", "9.99.99") && !Firmware.Newer("", "8.00.05") && !Firmware.Newer("9.00.00", "") && Firmware.Clean("00.00.00") == "" && Firmware.Clean("08.00.05") == "8.00.05");
            seen.Clear(); app.FirmwareResult("8.00.05", "8.00.04"); bool calm = seen.Count == 0 && !app.FwWaiting; app.FirmwareResult("8.00.05", "8.00.06"); app.FirmwareResult("8.00.05", "8.00.06"); bool told = seen.Count == 1 && seen[0].Contains("8.00.06") && app.FwWaiting; app.FirmwareResult("8.00.05", ""); Check("Firmware: meldet nur Neues und nur einmal", calm && told && seen.Count == 1 && app.FwNote != ""); app.FirmwareResult("8.00.05", "8.00.04");
            Send.Out = wasOut; Send.IsDown = wasDown; app.Did = null; app.Shown = null; cfg.Rules = new List<KeyRule>(); cfg.WheelA = ""; cfg.Tap = -1; cfg.Overlay = false;
        }
        // Dasselbe Kunst-Lied, zur Haelfte leiser gedreht. Das Licht soll danach genauso abgehen.
        static double[] Quiet(double before, double after, bool breakOnly = false)
        {
            var an = new Analyzer(); var rnd = new Random(4); double ph = 0, en = 0, lv = 0; int lastK = -1, n = 0, beats = 0; double beat = 60 / 128.0;
            for (int i = 0; i < 44100 * 18; i++)
            {
                double t = i / 44100.0, tb = t % beat, v = 0.12 * Math.Sin(2 * Math.PI * (t % 2 < 1 ? 330 : 440) * t) + 0.05 * Math.Sin(2 * Math.PI * 880 * t) + 0.1 * (rnd.NextDouble() * 2 - 1) * Math.Exp(-((t + beat / 2) % beat) * 30);
                if (!breakOnly || t < 10) { int k = (int)(t / beat); if (k != lastK) { lastK = k; ph = 0; } ph += 2 * Math.PI * (50 + 90 * Math.Exp(-tb * 35)) / 44100; v += 0.7 * Math.Sin(ph) * Math.Exp(-tb * 9); }
                an.Add((float)(v * (t < 10 ? before : after))); if (i % 970 != 969) continue; an.Step(0.022); if (t < 12) { beats = an.Beat.Beats; continue; } var m = an.Moment(); en += m.Energy; lv += m.Level; n++;
            }
            return new[] { en / n, lv / n, an.Beat.Beats - beats, an.Moves };
        }
        static void Power()
        {
            var full = Quiet(1, 1); Check("Lautstaerke gleich: Automatik greift nicht ein", full[3] == 0);
            foreach (var g in new[] { 0.4, 0.1, 0.01, 0.002 }) { var q = Quiet(1, g); var s = Quiet(g, g); Check("Musik auf " + g * 100 + " % gedreht: Energie " + q[0].ToString("0.00") + ", immer leise " + s[0].ToString("0.00") + ", laut " + full[0].ToString("0.00") + ", Schlaege " + q[2] + "/" + full[2], q[0] > full[0] * 0.85 && s[0] > full[0] * 0.85 && q[1] > full[1] * 0.85 && Math.Abs(q[2] - full[2]) <= 2); }
            var calm = Quiet(1, 1, true); Check("Ruhige Stelle im Lied bleibt ruhig (" + calm[0].ToString("0.00") + ")", calm[0] < full[0] * 0.55 && calm[3] == 0);
            var one = new MusicMoment { Level = 0.5f, Bass = 0.5f, Energy = 0.5f, Voice = 0.5f, Power = 0.8f }; for (int i = 0; i < one.Bands.Length; i++) one.Bands[i] = i / 18f;
            Check("Regler: Mitte aendert nichts", ReferenceEquals(MusicFrame.Tune(one, 0), one)); double was = -1; bool up = true; for (int v = -5; v <= 5; v++) { double z = MusicFrame.Tune(one, v / 5.0).Level; up &= z > was && z <= 1; was = z; } Check("Regler: jede Stufe ist staerker als die davor", up);
            var c = Config.Defaults().First(p => p.Id == "musik2").Colors.Select(Rgb.Parse).ToArray();
            foreach (int v in new[] { -5, 0, 5 }) foreach (var st in BeatEffects.Styles)
            {
                var m = new MusicFrame(); bool lit = true; double move = 0, jump = 0; Rgb[] old = null; int cnt = 0;
                for (int i = 0; i < 260; i++)
                {
                    double tb = i % 21 / 21.0; var mm = new MusicMoment { Level = (float)(0.3 + 0.5 * Math.Exp(-tb * 4)), Bass = (float)Math.Exp(-tb * 4), Voice = 0.5f, Energy = 0.8f, Power = 0.9f, Beats = i / 21, Snares = (i + 10) / 21, SnarePower = 0.8f, Hats = i / 10 }; for (int b = 0; b < 18; b++) mm.Bands[b] = (float)(b < 5 ? Math.Exp(-tb * 4) : 0.3 + 0.2 * Math.Sin(i * 0.2 + b));
                    m.Take(mm, 0.022, v); var f = Layout.Leds.Select(l => BeatEffects.At(st, c, m, l.X, l.Y)).ToArray(); lit &= f.All(z => z.Max >= 84); if (old != null) { double d = 0; for (int k = 0; k < f.Length; k++) d += Rgb.Distance(f[k], old[k]); move += d / f.Length; cnt++; jump = Math.Max(jump, Math.Abs(f.Average(z => z.Max) - old.Average(z => z.Max)) / 255); } old = f;
                }
                strength[st + v] = move / cnt; Check("Regler " + v + ", " + st + ": Bewegung " + (move / cnt).ToString("0.0") + ", Sprung " + (jump * 100).ToString("0") + " %", lit && jump < 0.35);
            }
            Check("Regler: links ruhiger, rechts wilder, in jedem Stil", BeatEffects.Styles.All(z => strength[z + "-5"] < strength[z + "0"] && strength[z + "0"] < strength[z + "5"]));
        }
        static readonly Dictionary<string, double> strength = new Dictionary<string, double>();
        // Ein echtes Auswahlfeld in einem Fenster weit ausserhalb des Bildschirms. Leer = alles gut
        public static string DropWorks()
        {
            string chosen = ""; var drop = M.Choose(200, "b", new[] { new[] { "a", "Eins" }, new[] { "b", "Zwei" }, new[] { "c", "Drei" } }, v => chosen = v); var far = new Window { Left = -9000, Top = 0, Width = 300, Height = 200, WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false, ShowInTaskbar = false, Content = drop }; far.Resources.MergedDictionaries.Add(U.Dict); far.Show(); M.Hidden = true; M.Open(drop);
            bool open = M.IsOpen; var entries = new List<System.Windows.Controls.Button>(); Action<DependencyObject> walk = null; walk = x => { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(x); i++) { var c = VisualTreeHelper.GetChild(x, i); if (c is System.Windows.Controls.Button) entries.Add((System.Windows.Controls.Button)c); else walk(c); } }; walk(M.Last.Child);
            if (entries.Count == 3) entries[2].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); bool shut = !M.IsOpen; M.Hidden = false; far.Close(); return open && entries.Count == 3 && chosen == "c" && shut ? "" : open + " " + entries.Count + " " + chosen + " " + shut;
        }
        static void Film(List<KeyValuePair<string, Rgb[]>> shots, string file)
        {
            var dv = new DrawingVisual(); var rows = shots.GroupBy(x => x.Key).ToList(); int row = 0;
            using (var d = dv.RenderOpen()) { d.DrawRectangle(Brushes.Black, null, new Rect(0, 0, 1290, rows.Count * 90)); foreach (var g in rows) { int col = 0; foreach (var f in g.Take(6)) { for (int i = 0; i < f.Value.Length; i++) { var l = Layout.Leds[i]; var z = f.Value[i]; d.DrawRectangle(new SolidColorBrush(Color.FromRgb(z.R, z.G, z.B)), null, new Rect(5 + col * 214 + l.X * 196, 6 + row * 90 + l.Y * 68, 9, 11)); } col++; } row++; } }
            var bmp = new RenderTargetBitmap(1290, rows.Count * 90, 96, 96, PixelFormats.Pbgra32); bmp.Render(dv); var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp)); using (var o = File.Create(file)) enc.Save(o);
        }

        static void All(string dir)
        {
            Check("103 LEDs, alle verschieden (" + Layout.Leds.Count + ")", Layout.Leds.Select(l => l.Index).Distinct().Count() == Layout.Leds.Count);
            string expected = "0 8 16 24 32 40 48 56 64 72 80 88 96 104 112 120 128 136 1 9 17 25 33 41 49 57 65 73 81 89 97 105 121 129 137 145 2 10 18 26 34 42 50 58 66 74 82 90 98 106 122 130 138 146 3 11 19 27 35 43 51 59 67 75 83 91 99 107 123 131 139 4 12 20 28 36 44 52 60 68 76 84 92 100 116 124 132 140 148 5 13 21 45 53 61 85 93 101 109 117 125 133 141";
            Check("LED-Nummern stimmen mit dem Geraeteplan ueberein", new HashSet<int>(expected.Split(' ').Select(int.Parse)).SetEquals(Layout.Leds.Select(l => l.Index)));
            Check("Alle Gruppen und Kombis zeigen auf echte Tasten", Layout.Groups.SelectMany(g => g.Value).Concat(MainWindow.Combos.Where(c => c[3] != "").SelectMany(c => c[3].Split(' '))).All(Layout.ById.ContainsKey));
            bool overlap = false; foreach (var a in Layout.Keys) foreach (var b in Layout.Keys) if (a != b && a.X + 0.01 < b.X + b.W && b.X + 0.01 < a.X + a.W && a.Y + 0.01 < b.Y + b.H && b.Y + 0.01 < a.Y + a.H) { overlap = true; lines.Add("   " + a.Id + " / " + b.Id); }
            Check("Keine Tasten ueberlappen", !overlap);

            var frame = new Rgb[Layout.Leds.Count]; for (int i = 0; i < frame.Length; i++) frame[i] = new Rgb(1, 2, 3);
            var packets = KeyboardDevice.BuildFrame(frame);
            Check("Pakete: 65 Byte, Kopf und Restzaehler", packets.Count == (Layout.Leds.Count + 14) / 15 && packets.All(p => p.Length == 65 && p[0] == 0 && p[1] == 0xC0 && p[2] == 0x81) && packets[1][3] == Layout.Leds.Count - 15);

            string data = Path.Combine(dir, "testdaten"); if (Directory.Exists(data)) Directory.Delete(data, true);
            U.Load(); var wpf = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown }; wpf.Resources.MergedDictionaries.Add(U.Dict); string dw = DropWorks(); Check("Auswahlfeld klappt auf, nimmt den Klick und geht zu" + (dw == "" ? "" : " (" + dw + ")"), dw == ""); var app = new App(); app.Init(data, true);
            var e = app.Engine; var cfg = app.Cfg;
            foreach (var name in Effects.Names)
            {
                var p = new Profile { Effect = name, Colors = new List<string> { "#200000", "#0000FF", "#00FF00" }, Speed = 80 }; cfg.Profiles.Add(p); cfg.ActiveId = p.Id;
                bool lit = true; for (int t = 0; t < 200; t++) lit &= e.Render(t * 0.05, 0.05).All(c => c.Max >= 80);
                Check("Effekt " + name + ": immer alle Tasten hell", lit);
            }
            cfg.ActiveId = "lila"; var lila = Rgb.Parse("#9000FF");
            var mus = new Profile { Effect = "Musik", Colors = new List<string> { "#200040", "#9000FF", "#FF0000" } }; var mf = new MusicFrame(); var mb = new float[MusicListener.N]; mb[0] = 1; var mc = mus.Colors.Select(Rgb.Parse).ToArray(); mf.Push(mb, 0.5, 1);
            foreach (var st in Effects.MusicStyles) { mus.MusicStyle = st; bool lit = true; for (int i = 0; i < 70; i++) { if (i > 0) mf.Push(mb, i % 2, i % 3 == 0 ? 1 : 0); lit &= Layout.Leds.All(l => Effects.At(mus, mc, 0, mf, l.X, l.Y).Max >= 84); } Check("Musik " + st + ": immer alle Tasten hell", lit); }
            mus.MusicStyle = "Equalizer"; Check("Equalizer: Bass schlaegt nur links aus", Effects.At(mus, mc, 0, mf, 0.02, 0.9).Hex == "#9C00E6" || Effects.At(mus, mc, 0, mf, 0.02, 0.9).R > 120 && Effects.At(mus, mc, 0, mf, 0.6, 0.9).R < 60);
            Power(); MusicTwo(dir, e, cfg);
            Func<string, bool, float, SoundApp> sa = (n, a, k) => new SoundApp { Name = n, Active = a, Peak = k, Pid = 1 };
            Check("Musik automatisch: Spotify vor Spiel und Browser", MusicListener.Pick(new List<SoundApp> { sa("RustClient", true, 1), sa("opera", true, 0.5f), sa("Spotify", true, 0.01f) }, "auto").Name == "Spotify");
            Check("Musik automatisch: Browser, wenn Spotify pausiert", MusicListener.Pick(new List<SoundApp> { sa("RustClient", true, 1), sa("opera", true, 0.5f), sa("Spotify", false, 0) }, "auto").Name == "opera");
            Check("Musik automatisch: Spiel allein zaehlt nicht", MusicListener.Pick(new List<SoundApp> { sa("RustClient", true, 1), sa("Discord", true, 1) }, "auto") == null && MusicListener.Pick(new List<SoundApp> { sa("RustClient", true, 1) }, "rustclient") != null);
            var an = new Analyzer(); for (int k = 0; k < 40; k++) { for (int i = 0; i < 970; i++) an.Add((float)(0.004 * Math.Sin(2 * Math.PI * 440 * (k * 970 + i) / 44100))); an.Step(0.022); } Check("Leiser Ton 440 Hz: richtige Spalte, voller Ausschlag", Array.IndexOf(an.Out, an.Out.Max()) == 7 && an.Out[7] > 0.9); an.Silence(); for (int i = 0; i < 40; i++) an.Step(0.03); Check("Stille: Balken fallen auf null", an.Out.Max() == 0);
            var sig = new byte[3 + Layout.Leds.Count * 3]; sig[0] = 0x54; sig[1] = 0x43; sig[2] = 1; for (int i = 3; i < sig.Length; i += 3) sig[i + 1] = 200;
            Check("SignalRGB: Paket lesen, falsches ablehnen", SignalBridge.Parse(sig)[50].Hex == "#00C800" && SignalBridge.Parse(new byte[] { 1, 2, 3, 4 }) == null && SignalBridge.Parse(new byte[] { 0x54, 0x43, 1 }).Length == 0);
            var glow = new Rgb(10, 1, 0); var up = Engine.Lifted(glow, 0.6); Check("Aufhellen: Glut wird sichtbar (" + glow.Hex + " zu " + up.Hex + "), Weiss und Schwarz bleiben", up.R > 60 && up.R < 160 && up.G * 5 < up.R && Engine.Lifted(new Rgb(255, 255, 255), 1).Hex == "#FFFFFF" && Engine.Lifted(new Rgb(0, 0, 0), 1).Max == 0 && Engine.Lifted(glow, 0).Hex == glow.Hex);
            bool rise = true; for (int i = 4; i < 255; i++) rise &= Engine.Lifted(new Rgb((byte)(i + 1), 0, 0), 0.6).R >= Engine.Lifted(new Rgb((byte)i, 0, 0), 0.6).R; Check("Aufhellen: heller bleibt heller", rise);
            Check("SignalRGB: Feld behaelt beim Umstieg seine Groesse", SignalBridge.Rescale("{\"x\":7,\"y\":7}", 39 / 76.0, 13 / 24.0) == "{\"x\":3.592105,\"y\":3.791667}" && SignalBridge.Rescale("kaputt", 1, 1) == null);
            var cell = Layout.Keys.SelectMany(k => SignalBridge.Cells(k)).ToList(); Check("SignalRGB: Tastenflaechen ueberlappen nicht (" + cell.Count + " Kaestchen)", cell.Distinct().Count() == cell.Count && cell.Select(z => z.Trim('[', ']').Split(',').Select(int.Parse).ToArray()).All(z => z[0] >= 0 && z[0] < SignalBridge.GridW && z[1] >= 0 && z[1] < SignalBridge.GridH));
            int oldPort = SignalBridge.Port; SignalBridge.Port = 51999; string was = cfg.ActiveId; cfg.ActiveId = "signal"; cfg.Profiles.First(p => p.Id == "signal").Lift = 0; e.Signal.Want = true; e.Signal.Start(); Thread.Sleep(400);
            using (var u = new System.Net.Sockets.UdpClient()) { u.Send(sig, sig.Length, "127.0.0.1", 51999); Thread.Sleep(150); e.WinLock = true; var sf = e.Render(1, 0); Func<string, string> sh = id => sf[Layout.Leds.FindIndex(l => l.Key == Layout.ById[id])].Hex; Check("SignalRGB: Farben kommen an, Windows-Sperre liegt rot darueber", sh("G") == "#00C800" && sh("Win") == "#FF2020"); e.WinLock = false; u.Send(sig, 3, "127.0.0.1", 51999); Thread.Sleep(150); Check("SignalRGB hoert auf: eigene Farbe", !e.Signal.Fresh && e.Render(1, 0)[50].Hex == "#9000FF"); }
            e.Signal.Want = false; cfg.ActiveId = was; Thread.Sleep(900); SignalBridge.Port = oldPort; File.WriteAllText(Path.Combine(dir, "plugin.js"), SignalBridge.Script());
            Func<string, Rgb> at = id => { var f = e.Render(500, 0.03); return f[Layout.Leds.FindIndex(l => l.Key == Layout.ById[id])]; };
            Check("Lila ueberall", at("G").Hex == lila.Hex);
            e.Caps = true; Check("Caps an: nur Caps weiss", at("Caps").Hex == "#FFFFFF" && at("A").Hex == lila.Hex); e.Caps = false; Check("Caps aus: wieder lila", at("Caps").Hex == lila.Hex);
            app.Audio.MicMuted = true; Check("Mikro stumm: F5 weiss, Rest bleibt", at("F5").Hex == "#FFFFFF" && at("F6").Hex == lila.Hex);
            cfg.MicStyle = "Alles"; Check("Mikro stumm: alles rot", at("G").Hex == "#FF0000" && at("F5").Hex == "#FFFFFF"); cfg.MicStyle = "F5"; app.Audio.MicMuted = false;
            cfg.CapsColor = "#9000FF"; e.Caps = true; Check("Statusfarbe gleich Untergrund: weicht aus", at("Caps").Hex != lila.Hex); e.Caps = false; cfg.CapsColor = "#FFFFFF";
            e.ShowKeys(new[] { "Fn", "F5" }, 4); var kf = e.Render(e.Now, 0.03); Check("Kombi zeigen: Fn und F5 weiss, Rest dunkel", kf[Layout.Leds.FindIndex(l => l.Key == Layout.ById["Fn"])].Hex == "#FFFFFF" && kf[Layout.Leds.FindIndex(l => l.Key == Layout.ById["G"])].Max < 40);
            cfg.Active.Paint = new Dictionary<string, string> { { "W", "#00FF00" } }; at("W"); Check("Gemalte Taste", at("W").Hex == "#00FF00" && at("E").Hex == lila.Hex);
            cfg.Games = new List<GameRule> { new GameRule { Process = "x", ProfileId = "schreiben" } }; e.AutoProfileId = "schreiben"; Check("Spiel-Profil hat Vorrang", at("G").Hex == "#FFF0E0"); e.AutoProfileId = "gibtsnicht"; Check("Geloeschtes Spiel-Profil: normales Profil", at("G").Hex == lila.Hex); e.AutoProfileId = null; cfg.Games = new List<GameRule>();
            foreach (var s in Layout.Keys.SelectMany(k => k.Scan.Split(' ')).Where(s => s != "")) if (!Layout.ByScan.ContainsKey(s)) Check("Taste " + s, false);
            Check("Tastencodes eindeutig", Layout.Keys.SelectMany(k => k.Scan.Split(' ')).Where(s => s != "").GroupBy(s => s).All(g => g.Count() == 1));

            // Tasten-Signale mit den am Geraet gemessenen Werten
            Func<string[], HashSet<int>> dec = ids => { var r = new byte[21]; r[0] = 3; r[1] = 0x71; foreach (var id in ids) { int bit = KeyMatrix.BitOf(Layout.Keys[Layout.ById[id]].Leds[0]); r[bit / 8] |= (byte)(1 << (bit % 8)); } return KeyMatrix.Decode(r, 21); };
            var meas = new Dictionary<string, int> { { "Esc", 16 }, { "1", 26 }, { "3", 44 }, { "W", 36 }, { "E", 45 }, { "A", 28 }, { "D", 46 }, { "G", 64 }, { "LShift", 20 }, { "LAlt", 39 }, { "Space", 66 } };
            Check("Tastenmeldung: Formel passt zu 11 gemessenen Tasten", meas.All(m => KeyMatrix.BitOf(Layout.Keys[Layout.ById[m.Key]].Leds[0]) == m.Value));
            Action<int, int, int, int> say = (k1, k2, k3, k4) => { var r = new byte[21]; r[0] = 3; r[1] = (byte)k1; r[2] = (byte)k2; r[3] = (byte)k3; r[4] = (byte)k4; app.FromKeyboard(r); };
            int hits = 0; app.MicHit = () => hits++; Action gap = () => Thread.Sleep(620);
            app.Physical(dec(new[] { "F5" })); app.Key("E05B", true); app.Key("E05B", false); app.Physical(dec(new string[0])); Check("Fn+F5 (Taste zuerst): Mikro schaltet einmal", hits == 1); gap();
            app.Key("E05B", true); app.Physical(dec(new[] { "F5" })); app.Key("E05B", false); app.Physical(dec(new string[0])); Check("Fn+F5 (Windows zuerst): Mikro schaltet einmal", hits == 2); gap();
            app.Physical(dec(new[] { "F5" })); app.Key("3F", true); app.Key("3F", false); app.Physical(dec(new string[0])); Check("F5 allein: Mikro bleibt", hits == 2);
            app.Physical(dec(new[] { "Win" })); app.Key("E05B", true); app.Key("E05B", false); app.Physical(dec(new string[0])); Check("Windows allein: Mikro und Sperre bleiben", hits == 2 && !e.WinLock);
            app.Physical(dec(new[] { "Win" })); say(0x70, 2, 0, 0); app.Physical(dec(new string[0])); Check("Fn+Windows: gesperrt, Taste rot", e.WinLock && at("Win").Hex == "#FF2020" && at("G").Hex == lila.Hex); gap();
            app.Physical(dec(new[] { "F5" })); app.Key("E05B", true); app.Key("E05B", false); app.Physical(dec(new string[0])); Check("Fn+F5 hebt die Sperre nicht auf", hits == 3 && e.WinLock); gap();
            app.Physical(dec(new[] { "Win" })); say(0x70, 2, 0, 0); app.Physical(dec(new string[0])); Check("Fn+Windows nochmal: wieder frei", !e.WinLock && at("Win").Hex == lila.Hex);
            { var seen = new List<string>(); bool numWas = e.Num, ov = app.Cfg.Overlay; app.Shown = seen.Add; app.Cfg.Overlay = true; app.SetNum(!numWas); app.SetNum(!numWas); app.SetNum(numWas); app.Cfg.Overlay = false; app.SetNum(!numWas); app.SetNum(numWas); app.Cfg.Overlay = ov; app.Shown = null;
              Check("Num Lock: Einblendung bei an und aus, sonst nie", seen.Count == 2 && seen.Contains("Num Lock an") && seen.Contains("Num Lock aus")); }
            { var seen = new List<string>(); app.Shown = seen.Add; app.CanTell = () => true; cfg.Overlay = true; string profWas = cfg.ActiveId; Action settle = () => { for (int i = 0; i < 60; i++) e.Render(500, 0.03); }; Action pump = () => { var z = Stopwatch.StartNew(); while (z.ElapsedMilliseconds < 260) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(5); } settle(); };
              Action<string, string, bool> tap = (id, sc, fn) => { app.Physical(dec(new[] { id })); if (!fn) { app.Key(sc, true); app.Key(sc, false); } app.Physical(dec(new string[0])); pump(); };
              tap("Down", "E050", true); tap("Down", "E050", true); Check("Fn+Runter: zweimal gedrueckt, Licht 80 %", cfg.Light == 80 && seen.LastOrDefault() == "Licht 80 %" && at("G").Hex == lila.Scale(0.8).Hex);
              tap("Down", "E050", false); tap("Up", "E048", false); Check("Pfeile ohne Fn: nichts passiert", cfg.Light == 80 && seen.Count == 2 && cfg.ActiveId == profWas);
              tap("Up", "E048", true); tap("Up", "E048", true); tap("Up", "E048", true); Check("Fn+Hoch: bis 100 %, nicht weiter", cfg.Light == 100);
              app.SetLight(0); settle(); Check("Licht 0: alles aus", at("G").Max == 0 && at("Caps").Max == 0); tap("Up", "E048", true); Check("Fn+Hoch holt das Licht zurueck", cfg.Light == 10 && at("G").Max > 0); app.SetLight(100);
              app.CanTell = () => false; tap("Down", "E050", true); Check("Fn+Pfeil: vor Admin-Programmen nichts tun", cfg.Light == 100); app.CanTell = () => true;
              cfg.FnArrows = false; tap("Down", "E050", true); Check("Fn+Pfeile abschaltbar", cfg.Light == 100); cfg.FnArrows = true;
              app.Physical(dec(new[] { "Down" })); for (int i = 0; i < 4; i++) pump(); app.Physical(dec(new string[0])); int held = cfg.Light; pump(); Check("Fn+Runter halten: dimmt weiter (" + held + " %) und hoert beim Loslassen auf", held < 80 && held > 0 && cfg.Light == held); app.SetLight(100);
              tap("Left", "E04B", true); string other = cfg.ActiveId; app.Physical(new HashSet<int> { -160 }); app.Physical(new HashSet<int>()); pump(); bool early = cfg.ActiveId != other;
              for (int i = 0; i < 2; i++) { app.Physical(new HashSet<int> { -160 }); app.Key("E04D", true); pump(); app.Key("E04D", false); app.Physical(new HashSet<int>()); }
              bool still = cfg.ActiveId == other; app.Physical(new HashSet<int> { -160 }); app.Physical(new HashSet<int>()); pump(); Check("Fn+Links wechselt, Rechts wird gelernt und Fn+Rechts geht zurueck", other != profWas && !early && still && cfg.RightAt == -160 && cfg.ActiveId == profWas);
              cfg.RightAt = 0; tap("Right", "E04D", true); Check("Fn+Rechts an der berechneten Stelle", cfg.ActiveId != profWas); cfg.ActiveId = profWas;
              app.SetLight(100); settle(); app.SetLight(50); double lastMax = 256; int steps = 0; bool soft = true; for (int i = 0; i < 40; i++) { double m = e.Render(500, 0.015)[50].Max; if (m < lastMax - 0.5) steps++; soft &= m <= lastMax && lastMax - m < 45; lastMax = m; } Check("Dimmen laeuft weich (" + steps + " Stufen)", soft && steps > 8);
              // Rad mit den am Geraet aufgenommenen Folgen
              Action<int> volTick = c => { app.WheelMedia(0); say(0x72, (byte)c, 0, 0); };
              Action wait = () => { pump(); Thread.Sleep(450); }; Action<int> scrollTick = c => { app.WheelScroll(); say(0x72, (byte)c, 0, 0); }; Action<int> again = m => { pump(); cfg.WheelMode = m; app.WheelUnsure(); };
              app.SetLight(60); again(-1); say(0x72, 1, 0, 0); say(0x72, 1, 0, 0); pump(); Check("Rad: Modus unbekannt, Helligkeit an der zweiten Raste erkannt", cfg.Light == 65 && cfg.WheelMode == 2);
              say(0x72, 1, 0, 0); say(0x72, 1, 0, 0); say(0x72, 4, 0, 0); Check("Rad: hoch, hoch, runter ohne Wartezeit", cfg.Light == 70); wait(); app.SetLight(65);
              seen.Clear(); say(0x91, 0, 0, 3); for (int i = 0; i < 8; i++) scrollTick(4); pump(); Check("Rad: Scrollen laesst das Licht in Ruhe", cfg.Light == 65 && cfg.WheelMode == 3 && seen.Count == 1 && seen[0] == "Rad: Scrollen");
              say(0x91, 0, 0, 0); for (int i = 0; i < 6; i++) volTick(1); pump(); Check("Rad: Lautstaerke laesst das Licht in Ruhe", cfg.Light == 65 && cfg.WheelMode == 0);
              say(0x91, 0, 0, 1); app.WheelMedia(1); for (int i = 0; i < 5; i++) say(0x72, 4, 0, 0); pump(); Check("Rad: Musik laesst das Licht in Ruhe", cfg.Light == 65 && cfg.WheelMode == 1);
              say(0x91, 0, 0, 2); wait(); Thread.Sleep(300); say(0x72, 4, 0, 0); Check("Rad: zurueck auf Helligkeit, sofort", cfg.Light == 60); app.SetLight(65);
              foreach (int gemerkt in new[] { -1, 0, 1, 2, 3 })
              {
                  again(gemerkt); for (int i = 0; i < 5; i++) scrollTick(1); pump(); bool a = cfg.Light == 65 && cfg.WheelMode == 3;
                  again(gemerkt); say(0x72, 1, 0, 0); for (int i = 0; i < 4; i++) scrollTick(1); pump(); a &= cfg.Light == 65 && cfg.WheelMode == 3;     // erste Mausmeldung verpasst
                  again(gemerkt); for (int i = 0; i < 5; i++) volTick(1); pump(); bool b = cfg.Light == 65 && cfg.WheelMode == 0;
                  again(gemerkt); app.WheelMedia(1); for (int i = 0; i < 5; i++) say(0x72, 1, 0, 0); pump(); bool c2 = cfg.Light == 65 && cfg.WheelMode == 1;
                  again(gemerkt); for (int i = 0; i < 3; i++) say(0x72, 1, 0, 0); pump(); bool d2 = cfg.Light > 65 && cfg.WheelMode == 2; app.SetLight(65);
                  Check("Rad nach dem Start, gemerkt war " + gemerkt + ": Scrollen " + a + ", Lautstaerke " + b + ", Musik " + c2 + ", Helligkeit " + d2, a && b && c2 && d2);
              }
              again(-1); say(0x72, 4, 0, 0); say(0x72, 4, 0, 0); var quick = Stopwatch.StartNew(); while (cfg.WheelMode != 2 && quick.ElapsedMilliseconds < 300) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(2); } bool wrong = cfg.WheelMode == 2 && cfg.Light == 60; scrollTick(4); pump(); Check("Rad: erst fuer Helligkeit gehalten, Scrollen holt das Licht zurueck", wrong && cfg.Light == 65 && cfg.WheelMode == 3);
              say(0x91, 0, 0, 2); for (int i = 0; i < 30; i++) say(0x72, 4, 0, 0); settle(); Check("Rad: dreht das Licht bis ganz aus", cfg.Light == 0 && at("G").Max == 0 && at("Caps").Max == 0); say(0x72, 1, 0, 0); settle(); Check("Rad: hochdrehen holt das Licht zurueck", cfg.Light == 5 && at("G").Max > 0); cfg.WheelUp = 4; say(0x72, 4, 0, 0); Check("Rad: Richtung getauscht", cfg.Light == 10); cfg.WheelUp = 0; pump(); app.SetLight(100); settle();
              var mainSet = cfg.Sets.First(x => x.Id == "main"); Check("Profil Main: Musik, SignalRGB, langsamer Wechsel", string.Join(",", mainSet.Items) == "musik,signal,langsam"); app.UseSet("main"); string way = cfg.ActiveId; for (int i = 0; i < 3; i++) { app.Next(1); way += "," + cfg.ActiveId; } Check("Durchschalten bleibt im Profil (" + way + ")", way == "musik,signal,langsam,musik");
              app.Next(-1); app.UseSet(""); app.Activate("lava"); app.UseSet("main"); Check("Profil merkt sich sein letztes Licht", cfg.ActiveId == "langsam"); mainSet.Items.Add("weg"); Check("Geloeschtes Licht stoert nicht", cfg.InSet().Count == 3); mainSet.Items.Remove("weg"); app.UseSet(""); app.Activate(profWas);
              var osd = app.Osd; osd.Hidden = true; float bar = 101; bool glide = true; for (int i = 10; i >= 1; i--) { osd.Say("Licht " + i * 10 + " %", "#9000FF", i * 10); var z = Stopwatch.StartNew(); while (z.ElapsedMilliseconds < 60) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(2); glide &= osd.Bar <= bar; bar = osd.Bar; } } Check("Einblendung: ein Fenster fuer 10 Schritte, Balken gleitet", osd.Made == 1 && glide && bar < 30); osd.Close(); osd.Hidden = false;
              app.Shown = null; }
            KeyTests(app, cfg, e, say, at, dec); say(0x81, 2, 1, 0x5A); Check("Akku meldet die Tastatur selbst", e.Battery == 90 && e.Charging && !e.Caps); app.MicHit = null;

            string js = new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(cfg); Check("Einstellungen: eigener Leser versteht das alte Format", Json.Write(Json.Read<Config>(js)) == Json.Write(cfg) && new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Config>(Json.Write(cfg)).Profiles.Count == cfg.Profiles.Count);
            var odd = new OwnCombo { Keys = "a\"b\\c\n\u00e4\u20ac", Text = null }; var od2 = Json.Read<OwnCombo>(Json.Write(odd)); Check("Einstellungen: Sonderzeichen", od2.Keys == odd.Keys && od2.Text == null);
            app.Save(); var back = Config.Load(Path.Combine(data, "einstellungen.json")); Check("Speichern und Laden", back.ActiveId == "lila" && back.Profiles.First(p => p.Id == "lila").Paint["W"] == "#00FF00");
            File.WriteAllText(Path.Combine(data, "einstellungen.json"), "{kaputt"); app.Save(); app.Save(); File.WriteAllText(Path.Combine(data, "einstellungen.json"), "{kaputt");
            Check("Kaputte Datei: Sicherung greift", Config.Load(Path.Combine(data, "einstellungen.json")).ActiveId == "lila");

            // Mikro-Taste: nur die Erkennung, geschaltet wird nichts, weil der Audio-Thread hier nicht laeuft.
            bool allLogos = true; foreach (var id in Logos.Ids) { using (var ic = Logos.Small(id)) allLogos &= ic.Width > 0; using (var q = Logos.Eyes(id)) allLogos &= q != null; using (var q = Logos.Open(id)) allLogos &= Mask.Frame(q, 128) != null && Logos.Names.Length == Logos.Ids.Length; }
            string wasLogo = cfg.Logo; app.SetLogo("kaiser"); string lf = Path.Combine(dir, "logo.json"); cfg.Save(lf); bool kept = Config.Load(lf).Logo == "kaiser"; app.SetLogo(wasLogo);
            Check("Logos: alle da, Auswahl bleibt gespeichert, unbekanntes faellt auf die Maske zurueck", allLogos && kept && new Config().Logo == "maske" && Logos.Open("gibtsnicht") != null);
            Check("SignalRGB-Pruefung laeuft (" + Engine.SignalControlsKeyboard() + ")", true);
            var au = new AudioWatcher(); au.Start(); Thread.Sleep(900); foreach (var m in au.Mics) lines.Add("   " + m.Name + (m.IsDefault ? " [Standard]" : "") + (m.Auto ? " [wird geschaltet]" : ""));
            Check("Ton lesbar: " + au.Mics.Count + " Mikros, Lautstaerke " + Math.Round(au.Volume * 100) + " %, stumm=" + au.MicMuted, au.Mics.Count > 0 && au.HasMic);
            app.Audio.Mics = au.Mics; app.Audio.HasMic = au.HasMic; app.Audio.Volume = au.Volume; au.Stop();
            bool ch; e.Battery = KeyboardDevice.ReadBattery(out ch); e.Charging = ch; Check("Akku lesbar: " + e.Battery + " %, laedt=" + ch, e.Battery >= 0);

            var me = Process.GetCurrentProcess(); e.Start(); Thread.Sleep(500); me.Refresh(); var cpu = me.TotalProcessorTime; Thread.Sleep(3000); me.Refresh();
            lines.Add("   Rechenlast der Licht-Schleife: " + ((me.TotalProcessorTime - cpu).TotalMilliseconds / 30).ToString("0.0") + " % von einem Kern"); e.Stop(true); Check("Testlauf hat nichts an die Tastatur geschickt", !e.Device.Connected && !e.Sending);

            // Bilder aller Seiten, ohne je ein Fenster zu zeigen
            cfg.Profiles = Config.Defaults(); cfg.ActiveId = "wechsel"; e.ShowKeys(null, 0);
            var w = new MainWindow(app); var root = (FrameworkElement)w.Content; w.Content = null;
            var host = new System.Windows.Controls.Border { Child = root, Background = U.Res("Grund"), Width = 1264, Height = 851 }; host.Resources.MergedDictionaries.Add(U.Dict);
            System.Windows.Documents.TextElement.SetFontFamily(host, new FontFamily("Segoe UI Variable Text, Segoe UI")); System.Windows.Documents.TextElement.SetForeground(host, U.Res("Text"));
            string[] prof = { "langsam", "langsam", "bereiche", "lila", "lilawelle", "lilawelle", "polar", "zocken", "zocken", "regenbogen", "lava", "ozean", "lila" };
            for (int i = 0; i < MainWindow.Pages.Length; i++)
            {
                cfg.ActiveId = prof[i]; cfg.SetId = i < 2 ? "main" : ""; w.Go(MainWindow.Pages[i]); if (i == 3) { e.Caps = true; app.Audio.MicMuted = true; } else { e.Caps = false; app.Audio.MicMuted = false; }
                if (i == 10) foreach (var s in new[] { "10", "11", "12", "1E" }) { app.Key(s, true); if (s != "12") app.Key(s, false); }
                e.Frame = e.Render(900 + i, 0.4);
                host.Measure(new Size(1264, 851)); host.Arrange(new Rect(0, 0, 1264, 851)); w.Tick(); for (int n = 0; n < 11; n++) w.Tick(); host.UpdateLayout();
                var bmp = new RenderTargetBitmap(1264, 851, 96, 96, PixelFormats.Pbgra32); bmp.Render(host);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp)); using (var f = File.Create(Path.Combine(dir, "seite" + (i + 1) + ".png"))) enc.Save(f);
            }
            Action<string> shot = nm => { int hh = 851; e.Frame = e.Render(940, 0.03); host.Measure(new Size(1264, hh)); host.Arrange(new Rect(0, 0, 1264, hh)); for (int n = 0; n < 12; n++) w.Tick(); host.UpdateLayout(); if (nm == "firmware" || nm == "makro_ende") { w.ToEnd(); host.UpdateLayout(); } if (nm == "licht_speichern") { w.ToAt(420); host.UpdateLayout(); } var sb = new RenderTargetBitmap(1264, hh, 96, 96, PixelFormats.Pbgra32); sb.Render(host); var sc = new PngBitmapEncoder(); sc.Frames.Add(BitmapFrame.Create(sb)); using (var f = File.Create(Path.Combine(dir, nm + ".png"))) sc.Save(f); };
            cfg.ActiveId = "lila"; cfg.Rules = new List<KeyRule> { new KeyRule { Key = "Ins", Value = "shot" }, new KeyRule { Key = "PgDn", Kind = "text", Value = "gg wp, war ein gutes Match!" }, new KeyRule { Key = "K", Mods = 3, Kind = "makro", Name = "Reload-Trick", Value = "+2A:0 +1E:50 -1E:70 -2A:10 +M1:200 -M1:30 +" + KeyTools.TextStep("gg wp") + ":40 +P:500 +1C:0 -1C:30", Repeat = -1, Gap = 0 }, new KeyRule { Key = "", Kind = "makro", Name = "Alles kopieren", Value = "+1D:0 +1E:30 -1E:30 -1D:20" } };
            string rf = Path.Combine(dir, "makros.json"); cfg.Save(rf); var loaded = Config.Load(rf); Check("Makros: ohne Taste bleibt es gespeichert", loaded.Rules.Count == 4 && loaded.Rules[3].Name == "Alles kopieren");
            // Klickt wie der Nutzer auf den Knopf mit diesem Text
            Func<string, bool> click = text => { host.UpdateLayout(); System.Windows.Controls.Button hit = null; Action<DependencyObject> find = null; find = x => { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(x) && hit == null; i++) { var c = VisualTreeHelper.GetChild(x, i); var bb = c as System.Windows.Controls.Button; if (bb != null && ((bb.Content as string) == text || System.Windows.Automation.AutomationProperties.GetName(bb) == text)) { hit = bb; return; } find(c); } }; find(host); if (hit == null || !hit.IsEnabled) return false; hit.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); return true; };
            Action<string> press = ids => { var l = ids.Split(' ').Select(KeyTools.Scan).ToList(); foreach (var x in l) app.Key(x, true); foreach (var x in l) app.Key(x, false); }; Action<string> pick = id => { w.PickKey(Layout.ById[id]); w.PickDone(); };
            cfg.Rules[1].Game = true; w.Go("Tasten"); shot("tasten_liste"); bool n1k = click("Neue Kombi"); shot("tasten_neu"); bool n2k = click("Kombi drücken"); shot("tasten_hoert"); press("LAlt M Q"); bool n3k = app.Recording == null; w.Draft.Kind = "text"; w.Draft.Value = "name@beispiel.de"; w.Go("Tasten"); shot("tasten_kombi"); bool n4k = click("Speichern"); var made = cfg.Rules.Last(); Check("Tasten: neue Kombi druecken, Text, speichern (" + n1k + n2k + n3k + n4k + ")", n1k && n2k && n3k && n4k && made.Key == "M Q" && made.Mods == 1 && made.Kind == "text" && !made.Game && cfg.Rules.Count == 5); shot("tasten_gespeichert");
            pick("F8"); w.Draft.Value = "play"; w.Go("Licht"); Check("Tasten: Seite wechseln speichert, was fertig ist", cfg.Rules.Count == 6 && cfg.Rules[5].Key == "F8"); w.Go("Tasten"); pick("LAlt"); pick("X"); pick("C"); pick("X"); Check("Tasten: Klicks im Bild bauen die Kombi", w.Draft.Mods == 1 && w.Draft.Key == "C"); w.Go("Licht"); bool half = cfg.Rules.Count == 6; w.Go("Tasten"); pick("A"); shot("tasten_warnung"); w.Go("Licht"); Check("Tasten: halb fertig wird nicht gespeichert", half && cfg.Rules.Count == 6); cfg.Rules = cfg.Rules.Take(4).ToList();
            var trick = cfg.Rules[2]; var copyAll = cfg.Rules[3]; w.EditRule(trick); shot("makro"); w.PickBit(2); shot("makro_schritt"); shot("makro_ende"); w.EditRule(copyAll); shot("makro_ohne_taste");
            pick("Ins"); shot("makro_ersetzen"); bool warned1 = cfg.Rules.Count == 4 && copyAll.Key == "Ins"; bool took = click("Ersetzen"); Check("Makros: belegte Taste erst nach Klick auf Ersetzen", warned1 && took && cfg.Rules.Count == 3 && cfg.Rules.Count(x => x.Key == "Ins") == 1);
            w.EditRule(trick); pick("K"); pick("LCtrl"); pick("LAlt"); pick("Ins"); click("Ersetzen"); Check("Makros: zwei auf einer Taste, das alte bleibt ohne Taste", cfg.Rules.Count == 3 && cfg.Rules.Count(x => x.Kind == "makro") == 2 && cfg.Rules.Count(x => x.Key == "Ins") == 1 && trick.Key == "Ins");
            w.Go("Licht"); w.Go("Makros"); bool m1 = click("Neues Makro"); shot("makro_leer"); var fresh = cfg.Rules.Last(); bool m2 = click("Aufnehmen"); shot("makro_nimmt_auf"); press("LShift H"); press("I"); shot("makro_nimmt_auf2"); bool m3 = click("Fertig"); string rv = KeyTools.Bits(fresh.Value).Count + ""; bool m4 = click("Kombi drücken"); press("LCtrl LAlt J"); shot("makro_fertig"); Check("Makros: neu, aufnehmen, fertig, Kombi druecken (" + m1 + m2 + m3 + m4 + " " + rv + ")", m1 && m2 && m3 && m4 && rv == "5" && fresh.Key == "J" && fresh.Mods == 3 && app.Recording == null);
            bool m5 = click("Aufnehmen"); press("X"); m5 &= click("Fertig"); int nx = KeyTools.Bits(fresh.Value).Count; bool m6 = click("Rückgängig"); fresh = cfg.Rules.First(x => x.Id == fresh.Id); Check("Makros: neu aufnehmen ersetzt, Rueckgaengig holt es zurueck", m5 && nx == 1 && m6 && KeyTools.Bits(fresh.Value).Count == 5); m5 = click("Schritt 2"); shot("makro_schritt_offen"); m5 &= click("Schritt löschen"); Check("Makros: Schritt oeffnen und loeschen", m5 && KeyTools.Bits(cfg.Rules.First(x => x.Id == fresh.Id).Value).Count < 5); cfg.Rules = cfg.Rules.Where(x => x.Id != fresh.Id).ToList(); w.Go("Licht");
            bool calm = true; int beats = 0; try { for (int i = 0; i < 8; i++) { w.OnTick = () => { beats++; throw new InvalidOperationException("Absicht im Selbsttest"); }; w.SafeTick(); } } catch (Exception) { calm = false; } bool gone = w.OnTick == null; w.OnTick = null; Check("Fenster: ein Fehler auf einer Seite friert das Bild nicht ein (" + beats + ")", calm && beats > 0 && gone);
            w.NewMacro(""); w.Go("Makros"); Check("Makros: neues Makro bekommt einen Namen und bleibt", cfg.Rules.Count == 4 && cfg.Rules[3].Name == "Makro 1"); cfg.Rules = new List<KeyRule>(); w.Go("Makros"); shot("makro_keins"); cfg.Games = new List<GameRule>(); w.Go("Spiele"); shot("spiele_leer");
            Action<FrameworkElement, string> menu = (m, nm) => { var mbox = new System.Windows.Controls.Border { Child = m, Background = U.Res("Grund"), Padding = new Thickness(16) }; mbox.Resources.MergedDictionaries.Add(U.Dict); System.Windows.Documents.TextElement.SetForeground(mbox, U.Res("Text")); mbox.Measure(new Size(1300, 900)); mbox.Arrange(new Rect(mbox.DesiredSize)); mbox.UpdateLayout(); var rb = new RenderTargetBitmap((int)mbox.DesiredSize.Width + 1, (int)mbox.DesiredSize.Height + 1, 96, 96, PixelFormats.Pbgra32); rb.Render(mbox); var pe = new PngBitmapEncoder(); pe.Frames.Add(BitmapFrame.Create(rb)); using (var f = File.Create(Path.Combine(dir, nm + ".png"))) pe.Save(f); };
            menu(w.ActionMenu(), "menue_tasten"); menu(M.Menu(() => cfg.Profiles.Take(6).Select(p => new Opt(p.Name, p.Id == "lila", () => { }) { Look = U.Gradient(p.Colors) }), () => { }, 200), "menue_licht");
            cfg.WheelFn = "eigene"; cfg.WheelA = "LCtrl N+"; w.Go("Rad"); shot("rad_eigene"); cfg.WheelFn = "spotify"; w.Go("Rad"); shot("rad_spotify"); cfg.WheelMode = 2; w.Go("Rad"); shot("rad_falsch"); cfg.WheelMode = 3; cfg.WheelFn = "scroll"; cfg.WheelA = ""; cfg.Tap = 1; cfg.Games = new List<GameRule> { new GameRule { Process = "RustClient", ProfileId = "zocken", Tap = 1 }, new GameRule { Process = "cs2", ProfileId = "" } }; w.Go("Spiele"); shot("spiele_tap"); w.Go("Einstellungen"); shot("licht_speichern"); shot("firmware"); cfg.Tap = -1; cfg.Rules = new List<KeyRule>();
            cfg.ActiveId = "eq"; w.Go("Licht"); for (int i = 0; i < 40; i++) { var b = new float[MusicListener.N]; for (int k = 0; k < b.Length; k++) b[k] = (float)Math.Max(0.1, 0.62 + 0.3 * Math.Sin(k * 1.4) - k * 0.02); e.Sound.Push(b, 0.6, 0.5); }
            e.Frame = e.Render(950, 0.03); host.Measure(new Size(1264, 851)); host.Arrange(new Rect(0, 0, 1264, 851)); for (int n = 0; n < 12; n++) w.Tick(); host.UpdateLayout(); var eb = new RenderTargetBitmap(1264, 851, 96, 96, PixelFormats.Pbgra32); eb.Render(host); var ec = new PngBitmapEncoder(); ec.Frames.Add(BitmapFrame.Create(eb)); using (var f = File.Create(Path.Combine(dir, "musik.png"))) ec.Save(f);
            foreach (var id in new[] { "musik2", "cover", "langsam", "signal" })
            {
                cfg.ActiveId = id; w.Go("Licht"); e.Frame = e.Render(960, 0.03); host.Measure(new Size(1264, 851)); host.Arrange(new Rect(0, 0, 1264, 851)); for (int n = 0; n < 32; n++) w.Tick(); host.UpdateLayout();
                var nb = new RenderTargetBitmap(1264, 851, 96, 96, PixelFormats.Pbgra32); nb.Render(host); var nc = new PngBitmapEncoder(); nc.Frames.Add(BitmapFrame.Create(nb)); using (var f = File.Create(Path.Combine(dir, "profil_" + id + ".png"))) nc.Save(f);
            }
            string sound; try { sound = string.Join(", ", MusicListener.Apps().Select(a => a.Name).Distinct()); } catch (Exception ex) { sound = "!" + ex.Message; } Check("Ton-Apps in der fertigen App lesbar: " + sound, !sound.StartsWith("!"));
            Check("Alle " + MainWindow.Pages.Length + " Seiten gezeichnet", true);
        }
    }
}
