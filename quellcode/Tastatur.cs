// Tastenplan und direkte USB-Verbindung zur ROG Strix Scope II 96 (Kabel, 0B05:1AAE).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace Cockpit
{
    public class Key
    {
        public string Id, Label, Sub, Scan;
        public int[] Leds;
        public double X, Y, W, H;
    }

    public class Led
    {
        public int Index;      // Nummer in der Tastatur
        public int Key;        // Position in Layout.Keys
        public double X, Y;    // Mitte, 0..1 ueber die ganze Tastatur
    }

    public static class Layout
    {
        public const double Width = 19.5, Height = 6.5;
        public static readonly List<Key> Keys = new List<Key>();
        public static readonly List<Led> Leds = new List<Led>();
        public static readonly Dictionary<string, int> ById = new Dictionary<string, int>();
        public static readonly Dictionary<string, int> ByScan = new Dictionary<string, int>();
        public static readonly List<KeyValuePair<string, string[]>> Groups = new List<KeyValuePair<string, string[]>>();

        static void K(string id, string label, string sub, string scan, double x, double y, double w, double h, params int[] leds)
        {
            var k = new Key { Id = id, Label = label, Sub = sub, Scan = scan, X = x, Y = y, W = w, H = h, Leds = leds };
            ById[id] = Keys.Count;
            foreach (var s in scan.Split(' ')) if (s != "") ByScan[s] = Keys.Count;
            for (int i = 0; i < leds.Length; i++)
                Leds.Add(new Led { Index = leds[i], Key = Keys.Count, X = (x + w * (i + 0.5) / leds.Length) / Width, Y = (y + h / 2) / Height });
            Keys.Add(k);
        }

        static Layout()
        {
            double y = 0;
            K("Esc", "Esc", "Reset", "01", 0, y, 1, 1, 0);
            string[] fsub = { "Xbox", "Foto", "30 Sek", "Rec", "Mikro", "Play", "Zurück", "Weiter", "Stumm", "Leiser", "Lauter", "" };
            for (int i = 1; i <= 12; i++)
                K("F" + i, "F" + i, fsub[i - 1], i <= 10 ? (0x3A + i).ToString("X2") : (0x57 + i - 11).ToString("X2"), i, y, 1, 1, i * 8);
            K("Ins", "Ins", "ScrLk", "E052 46", 13, y, 1, 1, 104);
            K("Del", "Del", "Pause", "E053", 14, y, 1, 1, 112);
            K("PgUp", "PgUp", "Home", "E049 E047", 15, y, 1, 1, 120);
            K("PgDn", "PgDn", "End", "E051 E04F", 16, y, 1, 1, 128);
            K("Logo", "Logo", "", "", 17.25, y, 1, 1, 136);

            y = 1.25;
            string[] r1 = { "^", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "ß", "´" };
            string[] s1 = { "", "Profil 1", "Profil 2", "Profil 3", "Profil 4", "Profil 5", "Default", "Pair", "BT 1", "BT 2", "BT 3", "", "Fn Lock" };
            for (int i = 0; i < 13; i++)
                K(r1[i], r1[i], s1[i], i == 0 ? "29" : (0x01 + i).ToString("X2"), i, y, 1, 1, 1 + i * 8);
            K("Back", "←", "", "0E", 13, y, 2, 1, 105);
            K("Num", "Num", "", "45", 15.5, y, 1, 1, 121);
            K("N/", "/", "", "E035", 16.5, y, 1, 1, 129);
            K("N*", "*", "", "37", 17.5, y, 1, 1, 137);
            K("N-", "-", "", "4A", 18.5, y, 1, 1, 145);

            y = 2.25;
            K("Tab", "Tab", "", "0F", 0, y, 1.5, 1, 2);
            string[] r2 = { "Q", "W", "E", "R", "T", "Z", "U", "I", "O", "P", "Ü", "+" };
            for (int i = 0; i < 12; i++)
                K(r2[i], r2[i], r2[i] == "P" ? "PrtSc" : "", (0x10 + i).ToString("X2"), 1.5 + i, y, 1, 1, 10 + i * 8);
            K("N7", "7", "", "47", 15.5, y, 1, 1, 122);
            K("N8", "8", "", "48", 16.5, y, 1, 1, 130);
            K("N9", "9", "", "49", 17.5, y, 1, 1, 138);
            K("N+", "+", "", "4E", 18.5, y, 1, 2, 146);

            y = 3.25;
            K("Caps", "Caps", "", "3A", 0, y, 1.75, 1, 3);
            string[] r3 = { "A", "S", "D", "F", "G", "H", "J", "K", "L", "Ö", "Ä", "#" };
            for (int i = 0; i < 12; i++)
                K(r3[i], r3[i], "", i == 11 ? "2B" : (0x1E + i).ToString("X2"), 1.75 + i, y, 1, 1, 11 + i * 8);
            // ISO-Enter: 107 ist die Taste selbst, 106 liegt im oberen Teil und bleibt gleich gefaerbt.
            K("Enter", "Enter", "", "1C", 13.75, 2.25, 1.25, 2, 107, 106);
            K("N4", "4", "", "4B", 15.5, y, 1, 1, 123);
            K("N5", "5", "", "4C", 16.5, y, 1, 1, 131);
            K("N6", "6", "", "4D", 17.5, y, 1, 1, 139);

            y = 4.25;
            K("LShift", "Shift", "", "2A", 0, y, 1.25, 1, 4);
            string[] r4 = { "<", "Y", "X", "C", "V", "B", "N", "M", ",", ".", "-" };
            for (int i = 0; i < 11; i++)
                K(r4[i], r4[i], "", i == 0 ? "56" : (0x2B + i).ToString("X2"), 1.25 + i, y, 1, 1, 12 + i * 8);
            K("RShift", "Shift", "", "36", 12.25, y, 1.75, 1, 100);
            K("Up", "▲", "Licht +", "E048", 14.25, y + 0.2, 1, 1, 116);
            K("N1", "1", "", "4F", 15.5, y, 1, 1, 124);
            K("N2", "2", "", "50", 16.5, y, 1, 1, 132);
            K("N3", "3", "", "51", 17.5, y, 1, 1, 140);
            K("NEnter", "Enter", "", "E01C", 18.5, y, 1, 2, 148);

            y = 5.25;
            K("LCtrl", "Ctrl", "", "1D", 0, y, 1.25, 1, 5);
            K("Win", "Win", "Lock", "E05B", 1.25, y, 1.25, 1, 13);
            K("LAlt", "Alt", "Makro", "38", 2.5, y, 1.25, 1, 21);
            K("Space", "", "", "39", 3.75, y, 6.25, 1, 45, 53, 61);
            K("AltGr", "Alt Gr", "", "E038", 10, y, 1, 1, 85);
            K("Fn", "Fn", "", "", 11, y, 1, 1, 93);
            K("RCtrl", "Ctrl", "Menü", "E01D", 12, y, 1, 1, 101);
            K("Left", "◄", "Effekt", "E04B", 13.25, y + 0.2, 1, 1, 109);
            K("Down", "▼", "Licht -", "E050", 14.25, y + 0.2, 1, 1, 117);
            K("Right", "►", "Effekt", "E04D", 15.25, y + 0.2, 1, 1, 125);
            K("N0", "0", "", "52", 16.5, y, 1, 1, 133);
            K("N,", ",", "", "53", 17.5, y, 1, 1, 141);

            G("Buchstaben", "Q W E R T Z U I O P Ü A S D F G H J K L Ö Ä Y X C V B N M");
            G("Zahlen", "1 2 3 4 5 6 7 8 9 0");
            G("F-Reihe", "F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12");
            G("WASD", "W A S D");
            G("Pfeile", "Up Left Down Right");
            G("Ziffernblock", "Num N/ N* N- N7 N8 N9 N+ N4 N5 N6 N1 N2 N3 NEnter N0 N,");
            G("Sondertasten", "Esc Tab Caps LShift RShift LCtrl RCtrl Win LAlt AltGr Fn Enter Back Space");
            Groups.Add(new KeyValuePair<string, string[]>("Alle", Keys.Select(k => k.Id).ToArray()));
        }

        static void G(string name, string ids) { Groups.Add(new KeyValuePair<string, string[]>(name, ids.Split(' '))); }
        public static string[] Group(string name) { return Groups.First(g => g.Key == name).Value; }
    }

    public struct Rgb
    {
        public byte R, G, B;
        public Rgb(double r, double g, double b) { R = C(r); G = C(g); B = C(b); }
        static byte C(double v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : v + 0.5); }
        public static Rgb Parse(string hex)
        {
            int v;
            if (hex == null || !int.TryParse(hex.TrimStart('#'), System.Globalization.NumberStyles.HexNumber, null, out v)) return new Rgb(255, 255, 255);
            return new Rgb((v >> 16) & 255, (v >> 8) & 255, v & 255);
        }
        public string Hex { get { return "#" + R.ToString("X2") + G.ToString("X2") + B.ToString("X2"); } }
        public Rgb Scale(double f) { return new Rgb(R * f, G * f, B * f); }
        public static Rgb Mix(Rgb a, Rgb b, double t) { return new Rgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t); }
        public int Max { get { return Math.Max(R, Math.Max(G, B)); } }
        public static double Distance(Rgb a, Rgb b) { double r = a.R - b.R, g = a.G - b.G, c = a.B - b.B; return Math.Sqrt(r * r + g * g + c * c); }
        public static Rgb Hsv(double h, double s, double v)
        {
            h = (h % 360 + 360) % 360 / 60; double c = v * s, x = c * (1 - Math.Abs(h % 2 - 1)), m = v - c, r = 0, g = 0, b = 0;
            if (h < 1) { r = c; g = x; } else if (h < 2) { r = x; g = c; } else if (h < 3) { g = c; b = x; }
            else if (h < 4) { g = x; b = c; } else if (h < 5) { r = x; b = c; } else { r = c; b = x; }
            return new Rgb((r + m) * 255, (g + m) * 255, (b + m) * 255);
        }
        public void ToHsv(out double h, out double s, out double v)
        {
            double r = R / 255.0, g = G / 255.0, b = B / 255.0, max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            v = max; s = max == 0 ? 0 : d / max;
            h = d == 0 ? 0 : max == r ? 60 * (((g - b) / d + 6) % 6) : max == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
        }
    }

    // Spricht nur fluechtige Live-Farben. Es wird nie etwas dauerhaft in die Tastatur geschrieben.
    public class KeyboardDevice
    {
        const string Match = "vid_0b05&pid_1aae&mi_01";
        SafeFileHandle handle;
        string path;
        public bool Connected { get { return handle != null && !handle.IsInvalid && !handle.IsClosed; } }

        public bool Open()
        {
            Close();
            path = FindPath();
            if (path == null) return false;
            handle = Native.CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (handle.IsInvalid) { handle.Dispose(); handle = null; return false; }
            return true;
        }

        public void Close() { if (handle != null) { handle.Dispose(); handle = null; } }

        // 15 LEDs pro Paket: 00 C0 81 [Rest] 00, danach LED-Nummer + R G B.
        public static List<byte[]> BuildFrame(Rgb[] colors)
        {
            var list = new List<byte[]>();
            int total = Layout.Leds.Count;
            for (int start = 0; start < total; start += 15)
            {
                var p = new byte[65];
                p[1] = 0xC0; p[2] = 0x81; p[3] = (byte)(total - start);
                for (int i = 0; i < 15 && start + i < total; i++)
                {
                    int o = 5 + i * 4; var c = colors[start + i];
                    p[o] = (byte)Layout.Leds[start + i].Index; p[o + 1] = c.R; p[o + 2] = c.G; p[o + 3] = c.B;
                }
                list.Add(p);
            }
            return list;
        }

        public bool Send(Rgb[] colors)
        {
            foreach (var p in BuildFrame(colors)) if (!Write(p)) { Close(); return false; }
            return true;
        }

        // Wenn HEX nicht mehr steuert: das gespeicherte Licht zeigen, sonst den eingebauten Regenbogen
        public Func<string> Stored = () => "";
        public void Release()
        {
            var a = (Stored() ?? "").Split('|'); var head = a.Length == 2 ? Effect(a[0], Rgb.Parse(a[1])) : Wave; var p = new byte[65]; Array.Copy(head, 0, p, 1, head.Length); if (Connected) Write(p);
        }

        bool Write(byte[] p)
        {
            int n;
            return Connected && Native.WriteFile(handle, p, p.Length, out n, IntPtr.Zero);
        }

        // Rueckgabe: Prozent, oder -1. laedt = Kabel laedt gerade.
        public static int ReadBattery(out bool charging)
        {
            charging = false; var r = Ask(0x12, 0x01); if (r == null) return -1; charging = r[9] == 1; return r[6] <= 100 ? r[6] : -1;
        }
        // Eingebaute Effekte. Aufbau wie bei Gear Link von ASUS: 51 2C, Nummer, 0, Tempo, Helligkeit, Farbart, FF FF, Farben
        public static byte[] Effect(string fx, Rgb c)
        {
            if (fx == "Regenbogen") return Wave; int nr = fx == "Atmen" ? 1 : fx == "Farbwechsel" ? 2 : 0; var p = new byte[] { 0x51, 0x2C, (byte)nr, 0, 0x48, 0x64, 0, 0xFF, 0xFF, 0, 0, 0 }; if (nr != 2) { p[9] = c.R; p[10] = c.G; p[11] = c.B; } return p;
        }
        static readonly byte[] Wave = { 0x51, 0x2C, 4, 0, 0x48, 0x64, 0, 0, 2, 7, 0x0E, 0xF5, 0, 0xFF, 0x1D, 0, 6, 0xFF, 0x2B, 0, 0xFA, 0xFF, 0x39, 1, 0xFF, 0, 0x48, 0xFF, 0xF6, 0, 0x56, 0xFF, 0x78, 7, 0x64, 0xFF, 0, 0x0D };

        // Schickt einen Befehl und wartet auf die Antwort, die mit denselben zwei Zeichen beginnt. Zum Lesen: 12 00 Firmware, 12 01 Akku, 22 01 Rad-Modus, 25 01 Speed Tap
        public static byte[] Ask(params byte[] head)
        {
            string p = FindPath();
            if (p == null) return null;
            var h = Native.CreateFile(p, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
            if (h.IsInvalid) { h.Dispose(); return null; }
            try
            {
                using (var fs = new System.IO.FileStream(h, System.IO.FileAccess.ReadWrite, 65, true))
                {
                    var q = new byte[65]; Array.Copy(head, 0, q, 1, head.Length);
                    if (!fs.WriteAsync(q, 0, 65).Wait(500)) return null;
                    fs.Flush();
                    for (int i = 0; i < 40; i++)
                    {
                        var r = new byte[65]; Task<int> t = fs.ReadAsync(r, 0, 65);
                        if (!t.Wait(400)) return null;
                        if (r[1] == head[0] && r[2] == head[1]) return r;
                    }
                }
            }
            catch (Exception) { }
            return null;
        }

        static string FindPath() { return FindPath(Match); }
        public static string FindPath(string match)
        {
            Guid g; Native.HidD_GetHidGuid(out g);
            IntPtr set = Native.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
            try
            {
                for (int i = 0; ; i++)
                {
                    var d = new Native.InterfaceData(); d.Size = Marshal.SizeOf(typeof(Native.InterfaceData));
                    if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) return null;
                    int need; Native.SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out need, IntPtr.Zero);
                    IntPtr b = Marshal.AllocHGlobal(need);
                    try
                    {
                        Marshal.WriteInt32(b, IntPtr.Size == 8 ? 8 : 6);
                        if (Native.SetupDiGetDeviceInterfaceDetail(set, ref d, b, need, out need, IntPtr.Zero))
                        {
                            string p = Marshal.PtrToStringUni(b + 4);
                            if (p.ToLowerInvariant().Contains(match)) return p;
                        }
                    }
                    finally { Marshal.FreeHGlobal(b); }
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
        }
    }

    // Die Tastatur meldet selbst, welche Tasten gerade unten sind (nicht aber Fn). Das wird nur im Speicher ausgewertet, nie gespeichert.
    // Am Geraet gemessen: 71 = Tasten, 70-02 = Fn+Windows, 78 = Caps an/aus, 81 = Akku.
    public class KeyMatrix
    {
        public event Action<HashSet<int>> Changed;   // Positionen in Layout.Keys
        public event Action<byte[]> Status;
        volatile bool stop; SafeFileHandle handle;
        static readonly Dictionary<int, int> byBit = Bits();
        // Bit = 16 + Spalte * 9 + Reihe, Lampe = Spalte * 8 + Reihe
        public static int BitOf(int led) { return 16 + led / 8 * 9 + led % 8; }
        static Dictionary<int, int> Bits() { var d = new Dictionary<int, int>(); foreach (var l in Layout.Leds) d[BitOf(l.Index)] = l.Key; return d; }
        public static HashSet<int> Decode(byte[] r, int n)
        {
            if (n < 4 || r[0] != 3 || r[1] != 0x71) return null; var s = new HashSet<int>(); int k;
            for (int i = 2; i < n; i++) if (r[i] != 0) for (int b = 0; b < 8; b++) if ((r[i] >> b & 1) == 1) s.Add(byBit.TryGetValue(i * 8 + b, out k) ? k : -(i * 8 + b));     // unbekannte Stelle: negativ
            return s;
        }
        public void Start() { new System.Threading.Thread(Loop) { IsBackground = true, Name = "Tasten" }.Start(); }
        public void Stop() { stop = true; }
        void Loop()
        {
            while (!stop)
            {
                try
                {
                    string p = KeyboardDevice.FindPath("vid_0b05&pid_1aae&mi_02&col03");
                    if (p != null)
                    {
                        handle = Native.CreateFile(p, 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                        if (!handle.IsInvalid) using (var fs = new System.IO.FileStream(handle, System.IO.FileAccess.Read, 1, false))
                        {
                            var r = new byte[21];
                            while (!stop) { int n = fs.Read(r, 0, 21); if (n <= 0) break; var s = Decode(r, n); if (s != null) { if (Changed != null) Changed(s); } else if (r[0] == 3 && Status != null) Status((byte[])r.Clone()); }
                        }
                    }
                }
                catch (Exception) { }                 // abgesteckt: gleich neu versuchen
                if (Changed != null) Changed(new HashSet<int>());
                System.Threading.Thread.Sleep(2000);
            }
        }
    }

    public static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct InterfaceData { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }
        [DllImport("shell32.dll")] public static extern void SHChangeNotify(int what, int flags, IntPtr a, IntPtr b);
        [DllImport("hid.dll")] public static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr h, int f);
        [DllImport("setupapi.dll")] public static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref InterfaceData o);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref InterfaceData i, IntPtr d, int size, out int need, IntPtr x);
        [DllImport("setupapi.dll")] public static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern SafeFileHandle CreateFile(string n, uint access, uint share, IntPtr sec, uint create, uint flags, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool WriteFile(SafeFileHandle h, byte[] b, int n, out int written, IntPtr o);

        [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [StructLayout(LayoutKind.Sequential)] public struct Box { public int L, T, R, B; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box b);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] public static extern bool LockWorkStation();
        // Fuellt das Fenster vorne den ganzen Bildschirm, ohne Titelleiste?
        public static bool FrontIsFull()
        {
            IntPtr h = GetForegroundWindow(); Box b; if (h == IntPtr.Zero || h == GetShellWindow() || !GetWindowRect(h, out b) || (GetWindowLong(h, -16) & 0x00C00000) == 0x00C00000) return false;
            var s = System.Windows.Forms.Screen.FromHandle(h).Bounds; return b.L <= s.Left && b.T <= s.Top && b.R >= s.Right && b.B >= s.Bottom;
        }
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, int flags, IntPtr extra);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [StructLayout(LayoutKind.Sequential)] public struct LastInput { public int Size; public uint Time; }
        [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref LastInput l);

        [StructLayout(LayoutKind.Sequential)] public struct RawDevice { public ushort Page, Usage; public int Flags; public IntPtr Target; }
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterRawInputDevices(RawDevice[] d, int n, int size);
        [DllImport("user32.dll")] public static extern int GetRawInputData(IntPtr h, int cmd, IntPtr data, ref int size, int header);

        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr a, IntPtr b);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        // Nicht mehr gebrauchten Speicher an Windows zurueckgeben
        public static void Trim() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1)); }

        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr p, int access, out IntPtr t);
        [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr t, int what, out int v, int size, out int need);
        public static bool FrontIsNormal()
        {
            int pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); if (pid == 0) return false; IntPtr p = OpenProcess(0x1000, false, pid), t; if (p == IntPtr.Zero) return false;
            try { if (!OpenProcessToken(p, 8, out t)) return false; try { int up, n; return GetTokenInformation(t, 20, out up, 4, out n) && up == 0; } finally { CloseHandle(t); } } finally { CloseHandle(p); }
        }

        // Caps/Num: Ein frischer Thread bekommt immer den aktuellen Stand, auch wenn gerade ein Spiel vorne ist.
        public static void Toggles(out bool caps, out bool num)
        {
            bool c = false, n = false;
            var t = new System.Threading.Thread(() => { c = (GetKeyState(0x14) & 1) != 0; n = (GetKeyState(0x90) & 1) != 0; }, 128 * 1024);
            t.IsBackground = true; t.Start(); t.Join(200); caps = c; num = n;
        }

        public static double IdleSeconds()
        {
            var l = new LastInput(); l.Size = Marshal.SizeOf(typeof(LastInput));
            return GetLastInputInfo(ref l) ? unchecked((uint)Environment.TickCount - l.Time) / 1000.0 : 0;
        }
    }
}
