// Eigene Tasten und Makros. Belegt wird ueber die normale Tastenkuerzel-Funktion von Windows, ohne die Tastatur mitzulesen.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Cockpit
{
    // Mods: 1 Alt, 2 Ctrl, 4 Umschalt, 8 Windows. Kind: tasten, text, start, aktion, makro. Repeat 0 = bis nochmal gedrueckt wird, -1 = solange gehalten. Gap: alle Pausen gleich lang (ms), 0 = wie aufgenommen
    public class KeyRule
    {
        public string Id { get; set; } public string Key { get; set; } public int Mods { get; set; } public string Kind { get; set; } public string Value { get; set; }
        public int Repeat { get; set; } public bool Fast { get; set; } public int Gap { get; set; } public string Name { get; set; } public bool On { get; set; } public bool Game { get; set; } public bool Right { get; set; } public int Sides { get; set; }     // Sides: hier zaehlt nur die rechte Taste (2 Ctrl, 4 Umschalt). Game: geht auch in Spielen, sonst greift der Spielblocker. Right: mit dem rechten Alt gewaehlt
        public KeyRule() { Id = Guid.NewGuid().ToString("N").Substring(0, 8); Key = ""; Kind = "aktion"; Value = ""; Name = ""; Repeat = 1; On = true; Game = true; }
        public KeyRule Copy() { return (KeyRule)MemberwiseClone(); }
    }
    // Scan: Tastennummer, oder M1 bis M5 Maustaste, WU/WD Mausrad, P Pause, T + Zeichen als Hex = Text
    public class Step { public bool Down; public string Scan; public int Wait; }
    // Ein Baustein im Makro-Bild. Kind: 0 kurz druecken, 1 druecken und halten, 2 loslassen, 3 Text, Mausrad oder Pause
    public class Bit { public string Scan; public int Kind, Wait, Hold; public Bit Copy() { return (Bit)MemberwiseClone(); } }

    public static class KeyTools
    {
        public static readonly string[][] Actions = {
            new[]{"play","Play / Pause","Musik"}, new[]{"next","Nächstes Lied","Musik"}, new[]{"prev","Voriges Lied","Musik"}, new[]{"louder","Lauter","Musik"}, new[]{"quieter","Leiser","Musik"}, new[]{"mute","Ton stumm","Musik"},
            new[]{"spopen","Spotify öffnen / minimieren","Nur Spotify"}, new[]{"spplay","Pause / Weiter","Nur Spotify"}, new[]{"spnext","Nächster Song","Nur Spotify"}, new[]{"spprev","Letzter Song","Nur Spotify"}, new[]{"splouder","Spotify lauter","Nur Spotify"}, new[]{"spquieter","Spotify leiser","Nur Spotify"},
            new[]{"mic","Mikro stumm / an","PC"}, new[]{"shot","Bildschirm-Ausschnitt","PC"}, new[]{"desktop","Desktop zeigen","PC"}, new[]{"lock","PC sperren","PC"}, new[]{"tasks","Task-Manager","PC"}, new[]{"calc","Rechner","PC"},
            new[]{"lightnext","Nächstes Licht","Licht und Taste"}, new[]{"lightprev","Voriges Licht","Licht und Taste"}, new[]{"lightoff","Licht aus / an","Licht und Taste"}, new[]{"nothing","Taste ausschalten","Licht und Taste"} };
        public static string ActionName(string id) { var a = Actions.FirstOrDefault(x => x[0] == id); return a == null ? "Noch nichts gewählt" : a[1]; }

        public static readonly string[][] ModNames = { new[]{"2","Ctrl","LCtrl"}, new[]{"1","Alt","LAlt"}, new[]{"4","Umschalt","LShift"}, new[]{"8","Win","Win"} };
        static readonly HashSet<string> Mod = new HashSet<string> { "LCtrl", "RCtrl", "LAlt", "AltGr", "LShift", "RShift", "Win" };
        public static bool IsMod(string id) { return Mod.Contains(id); }

        static readonly Dictionary<string, string> Names = new Dictionary<string, string> { {"Space","Leertaste"},{"Back","Rücktaste"},{"Ins","Einfg"},{"Del","Entf"},{"PgUp","Bild hoch"},{"PgDn","Bild runter"},{"Up","Pfeil hoch"},{"Down","Pfeil runter"},{"Left","Pfeil links"},{"Right","Pfeil rechts"},
            {"LShift","Umschalt"},{"RShift","Umschalt rechts"},{"LCtrl","Ctrl"},{"RCtrl","Ctrl rechts"},{"LAlt","Alt"},{"AltGr","Alt Gr"},{"NEnter","Num Enter"},{"Num","Num"} };
        public static string Name(string id) { string n; if (Names.TryGetValue(id, out n)) return n; return id.Length == 2 && id[0] == 'N' ? "Num " + id[1] : id; }
        public static string Combo(string ids) { return string.Join(" + ", ids.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(Name)); }
        public static string Trigger(KeyRule r) { return string.Join(" + ", ModNames.Where(m => (r.Mods & int.Parse(m[0])) != 0).Select(m => m[1] + ((r.Sides & int.Parse(m[0])) != 0 ? " rechts" : "")).Concat(Lone(r) ? new string[0] : r.Key == "" ? new[] { "…" } : Keys(r.Key).Select(Name))); }

        // Key kann mehrere Tasten enthalten, zum Beispiel "M Q" fuer Alt + M + Q
        public static string[] Keys(string key) { return (key ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); }
        // Ctrl rechts oder Umschalt rechts ganz allein: zaehlt als kurzes Antippen
        public static bool Lone(KeyRule r) { return Lone(r.Key, r.Mods, r.Sides); }
        static bool Lone(string key, int mods, int sides) { return string.IsNullOrEmpty(key) && sides == mods && (mods == 2 || mods == 4); }
        public static bool Ready(KeyRule r) { return r.Key != "" || Lone(r); }
        public static bool Same(KeyRule r, string key, int mods, int sides) { return r.Mods == mods && r.Sides == sides && Keys(r.Key).OrderBy(x => x).SequenceEqual(Keys(key).OrderBy(x => x)); }
        static int ModBit(string id) { return id == "LAlt" ? 1 : id == "LCtrl" || id == "RCtrl" ? 2 : id == "AltGr" ? 1 : id == "LShift" || id == "RShift" ? 4 : id == "Win" ? 8 : 0; }
        // Das rechte Alt meldet Windows als Ctrl + Alt. Fuer den Nutzer steht auf der Taste Alt, also zaehlt es als Alt.
        const int Most = 6;     // so viele normale Tasten gehen in eine Kombi
        public static void Set(KeyRule r, string combo) { r.Mods = 0; r.Key = ""; var l = Keys(combo); r.Right = l.Contains("AltGr"); r.Sides = (l.Contains("RCtrl") && (r.Right || !l.Contains("LCtrl")) ? 2 : 0) | (l.Contains("RShift") && !l.Contains("LShift") ? 4 : 0); foreach (var id in l) if (IsMod(id)) { if (!(r.Right && id == "LCtrl")) r.Mods |= ModBit(id); } else if (Keys(r.Key).Length < Most) r.Key = (r.Key + " " + id).Trim(); }
        // Klick im Bild: Taste kommt dazu, nochmal klicken nimmt sie wieder weg
        public static void Toggle(KeyRule r, string id)
        {
            if (IsMod(id)) { int b = ModBit(id); if (b == 1) r.Right = id == "AltGr" && (r.Mods & 1) == 0; if ((b & 6) != 0) { int side = id[0] == 'R' ? b : 0; if ((r.Mods & b) != 0 && (r.Sides & b) != side) { r.Sides ^= b; return; } r.Sides = r.Sides & ~b | ((r.Mods & b) != 0 ? 0 : side); } r.Mods = (r.Mods & b) == b ? r.Mods & ~b : r.Mods | b; return; }
            var l = Keys(r.Key).ToList(); if (!l.Remove(id)) { if (l.Count == Most) l.RemoveAt(Most - 1); l.Add(id); } r.Key = string.Join(" ", l);
        }
        public static int ModOfScan(string s) { return s == "38" ? 1 : s == "1D" || s == "E01D" ? 2 : s == "E038" ? 3 : s == "2A" || s == "36" ? 4 : s == "E05B" || s == "E05C" ? 8 : 0; }

        // Allein belegen darf man nur Tasten, die beim Schreiben nicht fehlen
        static readonly HashSet<string> Solo = new HashSet<string>("F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12 Ins Del PgUp PgDn ^ # <".Split(' '));
        const string OnAltGr = " Q E M 2 3 7 8 9 0 ß + < ";
        public static string Problem(KeyRule r) { return Problem(r.Key, r.Mods, r.Sides); }
        public static string Problem(string key, int mods, int sides = 0)
        {
            if (Lone(key, mods, sides)) return null;
            var l = Keys(key); if (l.Length == 0) return mods == 0 ? "Es fehlt noch die Kombi." : "Es fehlt noch eine normale Taste dazu, zum Beispiel " + Trigger(new KeyRule { Mods = mods, Key = "M" }) + ".";
            foreach (var k in l)
            {
                if (k == "Fn" || k == "Logo") return "Fn und das Logo melden sich nicht beim PC. Nimm eine andere Taste.";
                if (IsMod(k) || k == "NEnter" || k == "Num" || k == "Caps") return Name(k) + " lässt sich nicht belegen. Nimm eine andere Taste.";
            }
            if (mods == 1 && (l.Contains("Tab") || l.Contains("F4"))) return "Diese Kombi braucht Windows selbst."; return null;
        }

        // Erlaubt, aber nicht schlau: nur eine Warnung
        public static string Risk(KeyRule r)
        {
            if (Keys(r.Key).Length != 1) return null; string n = Name(r.Key); if ((r.Mods & ~4) == 0 && !Solo.Contains(r.Key) && !(r.Key.Length == 2 && r.Key[0] == 'N')) return "Nur eine Taste ist ziemlich dumm: " + Trigger(r) + " fehlt dir dann beim normalen Schreiben.";
            if ((r.Right || (r.Mods & 3) == 3) && TypesOnAltGr(r.Key)) return "Das Zeichen, das du sonst mit dem rechten Alt + " + n + " schreibst, fehlt dir dann."; return null;
        }
        // Kommt diese Taste in dem vor, was die Kombi selbst drueckt?
        public static bool Uses(KeyRule r, string id) { if (r.Kind != "makro" && r.Kind != "tasten") return false; string sc = Scan(id); return (r.Kind == "makro" ? Read(r.Value) : KeyPlayer.Press(r.Value)).Any(z => z.Scan == sc); }
        public static bool TypesOnAltGr(string id) { return OnAltGr.Contains(" " + id + " "); }
        public static bool Types(string id) { return id.Length == 1 || id == "Space" || id.Length == 2 && id[0] == 'N'; }
        [DllImport("user32.dll")] static extern int MapVirtualKey(int code, int kind);
        public static string Scan(string id) { int k; return Layout.ById.TryGetValue(id, out k) ? Layout.Keys[k].Scan.Split(' ')[0] : ""; }
        public static int Vk(string id)
        {
            if (id.Length == 2 && id[0] == 'N') { if (char.IsDigit(id[1])) return 0x60 + id[1] - '0'; int i = "*+,-/".IndexOf(id[1]); if (i >= 0) return new[] { 0x6A, 0x6B, 0x6E, 0x6D, 0x6F }[i]; }
            string s = Scan(id); return s == "" ? 0 : MapVirtualKey(Convert.ToInt32(s, 16), 3);
        }

        // Makro als kurzer Text: "+1E:0 -1E:80" heisst A runter, 80 ms spaeter A hoch
        public static string Write(IEnumerable<Step> l) { return string.Join(" ", l.Select(s => (s.Down ? "+" : "-") + s.Scan + ":" + s.Wait)); }
        public static List<Step> Read(string v)
        {
            var r = new List<Step>(); int hex, w;
            foreach (var t in (v ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int c = t.IndexOf(':'); if (c < 2 || (t[0] != '+' && t[0] != '-')) continue; string s = t.Substring(1, c - 1);
                if ((Special(s) || int.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out hex)) && int.TryParse(t.Substring(c + 1), out w)) r.Add(new Step { Down = t[0] == '+', Scan = s, Wait = Math.Max(0, Math.Min(10000, w)) });
            }
            return r;
        }
        public static bool Special(string s) { return s == "P" || s == "WU" || s == "WD" || s.Length == 2 && s[0] == 'M' && s[1] >= '1' && s[1] <= '5' || s[0] == 'T' && s.Length % 4 == 1 && s.Skip(1).All(Uri.IsHexDigit); }
        public static bool OneShot(string s) { return s == "P" || s == "WU" || s == "WD" || s[0] == 'T'; }
        public static string TextStep(string t) { return "T" + string.Concat((t ?? "").Replace("\r", "").Select(c => ((int)c).ToString("X4"))); }
        public static string TextOf(string s) { var b = new StringBuilder(); for (int i = 1; i + 4 <= s.Length; i += 4) b.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); return b.ToString(); }
        static readonly Dictionary<string, string> Extra = new Dictionary<string, string> { {"M1","Linksklick"},{"M2","Rechtsklick"},{"M3","Mittelklick"},{"M4","Maus zurück"},{"M5","Maus vor"},{"WU","Mausrad hoch"},{"WD","Mausrad runter"},{"P","Pause"} };

        // Aus der Aufnahme werden Bausteine: runter und gleich wieder hoch ist ein Tippen
        public static List<Bit> Bits(string v)
        {
            var l = Read(v); var r = new List<Bit>();
            for (int i = 0; i < l.Count; i++)
            {
                var a = l[i]; if (OneShot(a.Scan)) { if (a.Down) r.Add(new Bit { Scan = a.Scan, Kind = 3, Wait = a.Wait }); continue; }
                if (a.Down && i + 1 < l.Count && !l[i + 1].Down && l[i + 1].Scan == a.Scan) { r.Add(new Bit { Scan = a.Scan, Wait = a.Wait, Hold = l[i + 1].Wait }); i++; } else r.Add(new Bit { Scan = a.Scan, Kind = a.Down ? 1 : 2, Wait = a.Wait });
            }
            return r;
        }
        public static string Join(List<Bit> l) { return Write(l.SelectMany(b => b.Kind == 0 ? new[] { new Step { Down = true, Scan = b.Scan, Wait = b.Wait }, new Step { Scan = b.Scan, Wait = b.Hold } } : new[] { new Step { Down = b.Kind != 2, Scan = b.Scan, Wait = b.Wait } })); }
        // Wer das Halten loescht, loescht auch das Loslassen dazu und umgekehrt
        public static void Drop(List<Bit> l, int i)
        {
            var b = l[i]; int j = b.Kind == 1 ? l.FindIndex(i, x => x.Scan == b.Scan && x.Kind == 2) : b.Kind == 2 ? l.FindLastIndex(i, x => x.Scan == b.Scan && x.Kind == 1) : -1; l.RemoveAt(Math.Max(i, j)); if (j >= 0) l.RemoveAt(Math.Min(i, j));
        }
        public static bool CanMove(List<Bit> l, int i, int by) { int j = i + by; return j >= 0 && j < l.Count && (l[i].Scan != l[j].Scan || l[i].Kind == 3 || l[i].Kind == 0 && l[j].Kind == 0); }
        public static string Label(Bit b) { return b.Scan[0] == 'T' ? "„" + Cut(TextOf(b.Scan), 18) + "“" : b.Scan == "P" ? "Pause " + b.Wait + " ms" : KeyOf(b.Scan) + (b.Kind == 1 ? " halten" : b.Kind == 2 ? " los" : ""); }
        static string Cut(string t, int n) { t = t.Replace('\n', ' '); return t.Length > n ? t.Substring(0, n - 1) + "…" : t; }
        public static int Length(KeyRule r) { return Read(r.Value).Sum(s => KeyPlayer.WaitOf(r, s)); }

        public static string KeyOf(string scan) { string x; if (Extra.TryGetValue(scan, out x)) return x; int k; return Layout.ByScan.TryGetValue(scan, out k) ? Name(Layout.Keys[k].Id) : "?"; }
        public static string Describe(KeyRule r)
        {
            string v = r.Value ?? "";
            switch (r.Kind)
            {
                case "tasten": return v == "" ? "Noch keine Tasten" : "Drückt " + Combo(v);
                case "text": { string one = v.Replace("\r", "").Replace('\n', ' '); return one == "" ? "Noch kein Text" : "Schreibt „" + (one.Length > 34 ? one.Substring(0, 33) + "…" : one) + "“"; }
                case "start": { string n = v.TrimEnd('\\', '/'); int i = n.LastIndexOfAny(new[] { '\\', '/' }); return v == "" ? "Noch nichts zum Öffnen" : "Öffnet " + (v.Contains("://") || i < 0 ? n : n.Substring(i + 1)); }
                case "makro": { int n = Bits(v).Count(b => b.Kind != 2); return n == 0 ? "Noch nichts aufgenommen" : (string.IsNullOrEmpty(r.Name) ? "Makro mit " + n + (n == 1 ? " Schritt" : " Schritten") : "Makro „" + r.Name + "“") + (r.Repeat == 0 ? ", läuft bis du nochmal drückst" : r.Repeat < 0 ? ", läuft solange du hältst" : r.Repeat > 1 ? ", " + r.Repeat + " mal" : ""); }
                default: return ActionName(v);
            }
        }
        public static bool Empty(KeyRule r) { return r.Kind == "makro" ? Read(r.Value).Count == 0 : r.Kind == "aktion" ? Actions.All(a => a[0] != r.Value) : string.IsNullOrWhiteSpace(r.Value); }
    }

    // Schickt Tasten an das Programm, das gerade vorne ist
    public static class Send
    {
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        public struct Input
        {
            [FieldOffset(0)] public int Type; [FieldOffset(8)] public ushort Vk; [FieldOffset(10)] public ushort Scan; [FieldOffset(12)] public int Flags;
            [FieldOffset(16)] public int Data; [FieldOffset(20)] public int MouseFlags; [FieldOffset(24)] public IntPtr Extra;
        }
        [DllImport("user32.dll", SetLastError = true)] static extern int SendInput(int n, Input[] i, int size);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        public static Action<Input[]> Out = i => SendInput(i.Length, i, 40);        // der Selbsttest haengt sich hier ein
        public static Func<int, bool> IsDown = vk => GetAsyncKeyState(vk) < 0;

        public const int Mark = 0x48455831;     // daran erkennt HEX seine eigenen Tastendruecke
        static Input Code(string scan, bool down) { bool e = scan.Length == 4; return new Input { Type = 1, Extra = (IntPtr)Mark, Scan = Convert.ToUInt16(e ? scan.Substring(2) : scan, 16), Flags = 8 | (e ? 1 : 0) | (down ? 0 : 2) }; }
        static Input Virtual(int vk, bool down) { return new Input { Type = 1, Extra = (IntPtr)Mark, Vk = (ushort)vk, Flags = (vk >= 0x5B && vk <= 0x5C || vk == 0xA3 || vk == 0xA5 ? 1 : 0) | (down ? 0 : 2) }; }
        public static void Key(string scan, bool down) { Out(new[] { Code(scan, down) }); }
        public static void Text(char c)
        {
            if (c == '\r') return; if (c == '\n') { Key("1C", true); Key("1C", false); return; }
            Out(new[] { new Input { Type = 1, Extra = (IntPtr)Mark, Scan = c, Flags = 4 }, new Input { Type = 1, Extra = (IntPtr)Mark, Scan = c, Flags = 6 } });
        }
        public static void Button(int nr, bool down)
        {
            int[] f = { 0x02, 0x08, 0x20, 0x80, 0x80 }; Out(new[] { new Input { Type = 0, MouseFlags = down ? f[nr - 1] : f[nr - 1] << 1, Data = nr == 4 ? 1 : nr == 5 ? 2 : 0 } });
        }
        // Unbelegte Taste: Windows erlaubt danach, ein Fenster nach vorne zu holen
        public static void Nudge() { Out(new[] { Virtual(0xE8, true), Virtual(0xE8, false) }); }
        public static bool ModsDown { get { return new[] { 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C }.Any(v => IsDown(v)); } }
        // Alt oder Win allein wuerde sonst beim Loslassen ein Menue aufmachen
        public static void Mask() { if (IsDown(0xA4) || IsDown(0xA5) || IsDown(0x5B) || IsDown(0x5C)) Nudge(); }
        // Noch gehaltene Zusatztasten loslassen, sonst wird aus „a“ zum Beispiel Ctrl + A
        public static void FreeMods()
        {
            var l = new List<Input>(); foreach (int vk in new[] { 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C }) if (IsDown(vk)) { if (vk >= 0xA4 || vk <= 0x5C) { l.Add(Virtual(0xE8, true)); l.Add(Virtual(0xE8, false)); } l.Add(Virtual(vk, false)); }     // E8 ist unbelegt und verhindert, dass Startmenue oder Menueleiste aufgehen
            if (l.Count > 0) Out(l.ToArray());
        }
        public static void Wheel(int amount, bool ctrl, bool sideways)
        {
            var w = new Input { Type = 0, Data = amount, MouseFlags = sideways ? 0x1000 : 0x0800 };
            Out(ctrl ? new[] { Virtual(0xA2, true), w, Virtual(0xA2, false) } : new[] { w });
        }
    }

    // Spielt eine Belegung ab, immer nur eine zur gleichen Zeit
    public class KeyPlayer
    {
        volatile int run; volatile string now; int ended = -100000; readonly object gate = new object();
        public string Playing { get { return now; } }
        public bool Recent { get { return now != null || unchecked(Environment.TickCount - ended) < 80; } }
        public Func<IntPtr> Front = Native.GetForegroundWindow;
        public void Stop() { run++; } public Func<KeyRule, bool> Held = x => false, Touched = x => false; public int Erase; public Action Done; [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms); [DllImport("winmm.dll")] static extern int timeEndPeriod(int ms);     // Erase: so viele Zeichen sind beim Druecken der Kombi schon im Text gelandet
        public void Play(KeyRule r)
        {
            lock (gate)
            {
                if (now != null) { if (now == r.Id && r.Kind != "tasten") Stop(); return; }     // nochmal druecken haelt ein laufendes Makro an
                now = r.Id; int me = ++run, wipe = Erase; Erase = 0; new Thread(() => { timeBeginPeriod(1); try { Work(r, me, wipe); } catch (Exception ex) { Log.Write("Makro: " + ex.Message); } finally { timeEndPeriod(1); ended = Environment.TickCount; now = null; var d = Done; if (d != null) d(); } }, 256 * 1024) { IsBackground = true, Name = "Makro" }.Start();
            }
        }
        bool Wait(int ms, int me) { var w = System.Diagnostics.Stopwatch.StartNew(); while (run == me) { int left = ms - (int)w.ElapsedMilliseconds; if (left <= 0) break; Thread.Sleep(Math.Min(20, left)); } return run == me; }
        void Work(KeyRule r, int me, int wipe)
        {
            // Erst warten, bis die Kombi losgelassen ist. Sonst mischen sich die gehaltenen Tasten in den Text.
            if (r.Key != "" && (r.Mods != 0 || KeyTools.Keys(r.Key).Length > 1 || KeyTools.Uses(r, r.Key)) && !(r.Kind == "makro" && r.Repeat < 0)) { int t0 = Environment.TickCount; while ((Touched(r) || Send.ModsDown) && unchecked(Environment.TickCount - t0) < 1500) { if (run != me) return; Thread.Sleep(5); } }
            Send.FreeMods();
            if (r.Kind == "text") { for (int i = 0; i < wipe; i++) { Send.Key("0E", true); Send.Key("0E", false); Thread.Sleep(4); } foreach (char c in r.Value ?? "") { if (run != me) return; Send.Text(c); Thread.Sleep(4); } return; }
            var steps = r.Kind == "makro" ? KeyTools.Read(r.Value) : Press(r.Value); if (steps.Count == 0) return;
            IntPtr front = Front(); int rounds = r.Kind == "makro" ? Math.Max(0, r.Repeat) : 1; bool hold = r.Kind == "makro" && r.Repeat < 0; var down = new List<string>();
            try
            {
                for (int n = 0; rounds == 0 || n < rounds; n++)
                {
                    if (n > 0 && !Wait(r.Fast ? 30 : 120, me)) return; if (hold && !Held(r)) return; if (rounds == 0 && Front() != front) return;     // Fenster gewechselt: Dauerlauf endet
                    foreach (var s in steps)
                    {
                        if (!Wait(WaitOf(r, s), me)) return; if (KeyTools.OneShot(s.Scan)) { if (s.Down) Once(s.Scan, me); continue; }
                        Fire(s.Scan, s.Down); if (s.Down) { if (!down.Contains(s.Scan)) down.Add(s.Scan); } else down.Remove(s.Scan);
                    }
                }
            }
            finally { for (int i = down.Count - 1; i >= 0; i--) Fire(down[i], false); }       // nie eine Taste haengen lassen
        }
        // Eine selbst eingebaute Pause bleibt immer so lang, wie sie eingestellt ist
        public static int WaitOf(KeyRule r, Step s) { return r.Kind != "makro" || s.Scan == "P" ? s.Wait : r.Fast ? Math.Min(s.Wait, 15) : r.Gap > 0 ? r.Gap : s.Wait; }
        static void Fire(string scan, bool isDown) { if (scan[0] == 'M') Send.Button(scan[1] - '0', isDown); else Send.Key(scan, isDown); }
        void Once(string s, int me) { if (s == "WU" || s == "WD") Send.Wheel(s == "WU" ? 120 : -120, false, false); else if (s[0] == 'T') foreach (char c in KeyTools.TextOf(s)) { if (run != me) return; Send.Text(c); Thread.Sleep(4); } }
        public static List<Step> Press(string ids)
        {
            var l = (ids ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(KeyTools.Scan).Where(s => s != "").ToList(); var r = l.Select(s => new Step { Down = true, Scan = s }).ToList();
            for (int i = l.Count - 1; i >= 0; i--) r.Add(new Step { Scan = l[i], Wait = i == l.Count - 1 ? 25 : 0 }); return r;
        }
    }

    // Nimmt im Fenster eine Kombi oder ein Makro auf. Laeuft nur, solange der Nutzer es dort eingeschaltet hat.
    public class KeyRecorder
    {
        public readonly List<Step> Steps = new List<Step>(); readonly HashSet<string> held = new HashSet<string>(); int last = -1;
        public Func<int> Clock = () => (int)(System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency % 1000000000);     // auf die Millisekunde genau
        public bool Quiet { get { return held.Count == 0; } }
        public void Take(string scan, bool down)
        {
            if (down ? !held.Add(scan) : !held.Remove(scan)) return; int t = Clock(), w = last == -1 ? 0 : unchecked(t - last); last = t; if (Steps.Count < 400) Steps.Add(new Step { Down = down, Scan = scan, Wait = Math.Min(5000, w) });
        }
        // Noch gehaltene Tasten am Ende sauber loslassen
        public string Finish() { foreach (var s in held.ToList()) Steps.Add(new Step { Scan = s, Wait = 20 }); held.Clear(); return KeyTools.Write(Steps); }
        public string Combo() { return string.Join(" ", Steps.Where(s => s.Down).Select(s => { int k; return Layout.ByScan.TryGetValue(s.Scan, out k) ? Layout.Keys[k].Id : ""; }).Where(s => s != "").Distinct().OrderBy(s => KeyTools.IsMod(s) ? 0 : 1)); }
    }

    // Faengt das Scrollen vom Tastatur-Rad ab, damit es etwas anderes tun kann. Ist nur an, solange das Rad im Scroll-Modus steht und eine eigene Funktion hat.
    // Erkennung: Zu jeder Raste schickt die Tastatur fast gleichzeitig ihre eigene Meldung. Das Rad der Maus hat keine und bleibt normal.
    public class WheelCatch
    {
        delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr module, int thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern int GetMessage(byte[] m, IntPtr h, int a, int b);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(int thread, int m, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern int GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
        readonly ManualResetEvent tick = new ManualResetEvent(false); int tickAt, pressAt; bool any, anyPress, eatUp; int thread; public bool Buttons; public Action<bool> Pressed; Proc keep; bool on;
        public int Eaten, Passed; public bool AlsoInjected;      // nur fuer den Test
        public bool On { get { return on; } }
        public void Tick(bool press = false) { if (!on) return; if (press) { pressAt = Environment.TickCount; anyPress = true; } else { tickAt = Environment.TickCount; any = true; } tick.Set(); }
        bool Near(bool press) { return (press ? anyPress : any) && unchecked(Environment.TickCount - (press ? pressAt : tickAt)) <= 40; }
        bool Mine(bool press) { if (Near(press)) return true; tick.Reset(); if (Near(press)) return true; return tick.WaitOne(12) && Near(press); }
        public void Set(bool want)
        {
            if (want == on) return; on = want;
            if (!want) { PostThreadMessage(thread, 0x0012, IntPtr.Zero, IntPtr.Zero); return; }
            var ready = new ManualResetEvent(false);
            new Thread(() =>
            {
                thread = GetCurrentThreadId(); keep = Hook; IntPtr h = SetWindowsHookEx(14, keep, GetModuleHandle(null), 0); if (h == IntPtr.Zero) Log.Write("Rad: " + Marshal.GetLastWin32Error());
                ready.Set(); var m = new byte[48]; while (GetMessage(m, IntPtr.Zero, 0, 0) > 0) { } if (h != IntPtr.Zero) UnhookWindowsHookEx(h);
            }, 128 * 1024) { IsBackground = true, Name = "Rad", Priority = ThreadPriority.Highest }.Start(); ready.WaitOne(1000);
        }
        IntPtr Hook(int code, IntPtr w, IntPtr l)
        {
            int m = code == 0 ? w.ToInt32() : 0; if (m == 0x0200 || m == 0) return CallNextHookEx(IntPtr.Zero, code, w, l);     // Mausbewegung sofort durchlassen
            if ((m == 0x020A || Buttons && (m == 0x0207 || m == 0x0208)) && ((Marshal.ReadInt32(l, 12) & 1) == 0 || AlsoInjected))
            {
                if (m == 0x0208) { if (!eatUp) return CallNextHookEx(IntPtr.Zero, code, w, l); eatUp = false; if (Pressed != null) Pressed(false); return new IntPtr(1); }
                if (Mine(m == 0x0207)) { Eaten++; if (m == 0x0207) { eatUp = true; if (Pressed != null) Pressed(true); } return new IntPtr(1); } Passed++;
            }
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        }
    }
}
