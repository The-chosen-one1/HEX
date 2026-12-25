// Eigene Tasten und Makros. Belegt wird ueber die normale Tastenkuerzel-Funktion von Windows, ohne die Tastatur mitzulesen.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Cockpit
{
    // Mods: 1 Alt, 2 Ctrl, 4 Umschalt, 8 Windows. Kind: tasten, text, start, aktion, makro. Repeat 0 = bis nochmal gedrueckt wird
    public class KeyRule
    {
        public string Id { get; set; } public string Key { get; set; } public int Mods { get; set; } public string Kind { get; set; } public string Value { get; set; }
        public int Repeat { get; set; } public bool Fast { get; set; } public bool On { get; set; }
        public KeyRule() { Id = Guid.NewGuid().ToString("N").Substring(0, 8); Key = ""; Kind = "aktion"; Value = ""; Repeat = 1; On = true; }
        public KeyRule Copy() { return (KeyRule)MemberwiseClone(); }
    }
    public class Step { public bool Down; public string Scan; public int Wait; }

    public static class KeyTools
    {
        public static readonly string[][] Actions = {
            new[]{"play","Play / Pause"}, new[]{"next","Nächstes Lied"}, new[]{"prev","Voriges Lied"}, new[]{"louder","Lauter"}, new[]{"quieter","Leiser"}, new[]{"mute","Ton stumm"}, new[]{"mic","Mikro stumm / an"},
            new[]{"shot","Bildschirm-Ausschnitt"}, new[]{"desktop","Desktop zeigen"}, new[]{"lock","PC sperren"}, new[]{"tasks","Task-Manager"}, new[]{"calc","Rechner"},
            new[]{"lightnext","Nächstes Licht"}, new[]{"lightprev","Voriges Licht"}, new[]{"lightoff","Licht aus / an"}, new[]{"nothing","Nichts (Taste aus)"} };
        public static string ActionName(string id) { var a = Actions.FirstOrDefault(x => x[0] == id); return a == null ? "Noch nichts gewählt" : a[1]; }

        public static readonly string[][] ModNames = { new[]{"2","Ctrl","LCtrl"}, new[]{"1","Alt","LAlt"}, new[]{"4","Umschalt","LShift"}, new[]{"8","Win","Win"} };
        static readonly HashSet<string> Mod = new HashSet<string> { "LCtrl", "RCtrl", "LAlt", "AltGr", "LShift", "RShift", "Win" };
        public static bool IsMod(string id) { return Mod.Contains(id); }

        static readonly Dictionary<string, string> Names = new Dictionary<string, string> { {"Space","Leertaste"},{"Back","Rücktaste"},{"Ins","Einfg"},{"Del","Entf"},{"PgUp","Bild hoch"},{"PgDn","Bild runter"},{"Up","Pfeil hoch"},{"Down","Pfeil runter"},{"Left","Pfeil links"},{"Right","Pfeil rechts"},
            {"LShift","Umschalt"},{"RShift","Umschalt rechts"},{"LCtrl","Ctrl"},{"RCtrl","Ctrl rechts"},{"LAlt","Alt"},{"AltGr","Alt Gr"},{"NEnter","Num Enter"},{"Num","Num"} };
        public static string Name(string id) { string n; if (Names.TryGetValue(id, out n)) return n; return id.Length == 2 && id[0] == 'N' ? "Num " + id[1] : id; }
        public static string Combo(string ids) { return string.Join(" + ", ids.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(Name)); }
        public static string Trigger(KeyRule r) { return string.Join(" + ", ModNames.Where(m => (r.Mods & int.Parse(m[0])) != 0).Select(m => m[1]).Concat(new[] { r.Key == "" ? "?" : Name(r.Key) })); }

        // Allein belegen darf man nur Tasten, die beim Schreiben nicht fehlen
        static readonly HashSet<string> Solo = new HashSet<string>("F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12 Ins Del PgUp PgDn ^ # <".Split(' '));
        const string OnAltGr = " Q E M 2 3 7 8 9 0 ß + < ";
        public static string Problem(string key, int mods)
        {
            if (key == "") return "Wähl zuerst eine Taste aus.";
            if (key == "Fn" || key == "Logo") return "Diese Taste meldet sich nicht beim PC. Nimm eine andere.";
            if (IsMod(key)) return "Das ist eine Zusatztaste. Wähl sie bei „Nur zusammen mit“ und dazu eine normale Taste.";
            if (key == "NEnter" || key == "Num" || key == "Caps" || key == "Esc") return "Diese Taste lässt sich nicht belegen. Nimm eine andere.";
            bool pad = key.Length == 2 && key[0] == 'N'; if ((mods & ~4) == 0 && !Solo.Contains(key) && !pad) return "Die brauchst du zum Schreiben. Nimm bei „Nur zusammen mit“ noch Ctrl, Alt oder Win dazu.";
            if ((mods & 3) == 3 && OnAltGr.Contains(" " + key + " ")) return "Ctrl + Alt ist dasselbe wie Alt Gr. Damit würde dir ein Zeichen wie @ oder € fehlen.";
            if (mods == 1 && (key == "Tab" || key == "F4")) return "Diese Kombi braucht Windows selbst."; return null;
        }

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
                if (int.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out hex) && int.TryParse(t.Substring(c + 1), out w)) r.Add(new Step { Down = t[0] == '+', Scan = s, Wait = Math.Max(0, Math.Min(10000, w)) });
            }
            return r;
        }
        public static string KeyOf(string scan) { int k; return Layout.ByScan.TryGetValue(scan, out k) ? Name(Layout.Keys[k].Id) : "?"; }
        public static string Describe(KeyRule r)
        {
            string v = r.Value ?? "";
            switch (r.Kind)
            {
                case "tasten": return v == "" ? "Noch keine Tasten" : "Drückt " + Combo(v);
                case "text": { string one = v.Replace("\r", "").Replace('\n', ' '); return one == "" ? "Noch kein Text" : "Schreibt „" + (one.Length > 34 ? one.Substring(0, 33) + "…" : one) + "“"; }
                case "start": { string n = v.TrimEnd('\\', '/'); int i = n.LastIndexOfAny(new[] { '\\', '/' }); return v == "" ? "Noch nichts zum Öffnen" : "Öffnet " + (v.Contains("://") || i < 0 ? n : n.Substring(i + 1)); }
                case "makro": { int n = Read(v).Count(s => s.Down); return n == 0 ? "Noch nichts aufgenommen" : "Makro mit " + n + (n == 1 ? " Taste" : " Tasten") + (r.Repeat == 0 ? ", läuft bis du nochmal drückst" : r.Repeat > 1 ? ", " + r.Repeat + " mal" : ""); }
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

        static Input Code(string scan, bool down) { bool e = scan.Length == 4; return new Input { Type = 1, Scan = Convert.ToUInt16(e ? scan.Substring(2) : scan, 16), Flags = 8 | (e ? 1 : 0) | (down ? 0 : 2) }; }
        static Input Virtual(int vk, bool down) { return new Input { Type = 1, Vk = (ushort)vk, Flags = (vk >= 0x5B && vk <= 0x5C || vk == 0xA3 || vk == 0xA5 ? 1 : 0) | (down ? 0 : 2) }; }
        public static void Key(string scan, bool down) { Out(new[] { Code(scan, down) }); }
        public static void Text(char c)
        {
            if (c == '\r') return; if (c == '\n') { Key("1C", true); Key("1C", false); return; }
            Out(new[] { new Input { Type = 1, Scan = c, Flags = 4 }, new Input { Type = 1, Scan = c, Flags = 6 } });
        }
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
        public void Stop() { run++; }
        public void Play(KeyRule r)
        {
            lock (gate)
            {
                if (now != null) { if (now == r.Id && r.Kind != "tasten") Stop(); return; }     // nochmal druecken haelt ein laufendes Makro an
                now = r.Id; int me = ++run; new Thread(() => { try { Work(r, me); } catch (Exception ex) { Log.Write("Makro: " + ex.Message); } finally { ended = Environment.TickCount; now = null; } }, 256 * 1024) { IsBackground = true, Name = "Makro" }.Start();
            }
        }
        bool Wait(int ms, int me) { while (ms > 0 && run == me) { int s = Math.Min(20, ms); Thread.Sleep(s); ms -= s; } return run == me; }
        void Work(KeyRule r, int me)
        {
            Send.FreeMods();
            if (r.Kind == "text") { foreach (char c in r.Value ?? "") { if (run != me) return; Send.Text(c); Thread.Sleep(4); } return; }
            var steps = r.Kind == "makro" ? KeyTools.Read(r.Value) : Press(r.Value); if (steps.Count == 0) return;
            IntPtr front = Front(); int rounds = r.Kind == "makro" ? r.Repeat : 1; var down = new List<string>();
            try
            {
                for (int n = 0; rounds == 0 || n < rounds; n++)
                {
                    if (n > 0 && !Wait(r.Fast ? 30 : 120, me)) return; if (rounds == 0 && Front() != front) return;     // Fenster gewechselt: Dauerlauf endet
                    foreach (var s in steps)
                    {
                        int w = r.Kind == "makro" && r.Fast ? Math.Min(s.Wait, 15) : s.Wait; if (!Wait(w, me)) return;
                        Send.Key(s.Scan, s.Down); if (s.Down) { if (!down.Contains(s.Scan)) down.Add(s.Scan); } else down.Remove(s.Scan);
                    }
                }
            }
            finally { for (int i = down.Count - 1; i >= 0; i--) Send.Key(down[i], false); }       // nie eine Taste haengen lassen
        }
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
        public Func<int> Clock = () => Environment.TickCount;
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
        readonly ManualResetEvent tick = new ManualResetEvent(false); int tickAt; bool any; int thread; Proc keep; bool on;
        public int Eaten, Passed; public bool AlsoInjected;      // nur fuer den Test
        public bool On { get { return on; } }
        public void Tick() { if (!on) return; tickAt = Environment.TickCount; any = true; tick.Set(); }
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
            if (code == 0 && w.ToInt32() == 0x020A && ((Marshal.ReadInt32(l, 12) & 1) == 0 || AlsoInjected))
            {
                bool mine = any && unchecked(Environment.TickCount - tickAt) <= 40; if (!mine) { tick.Reset(); mine = any && unchecked(Environment.TickCount - tickAt) <= 40 || tick.WaitOne(12); }
                if (mine) { Eaten++; return new IntPtr(1); } Passed++;
            }
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        }
    }
}
