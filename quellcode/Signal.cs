// Verbindung zu SignalRGB: Das Cockpit meldet sich dort als eigenes Geraet an. SignalRGB schickt nur die Farben,
// das Cockpit legt Mikro, Windows-Sperre, Caps und den Rest obendrauf. So streiten sich keine zwei Programme um die Tastatur.
// Alles bleibt auf diesem PC (127.0.0.1).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Cockpit
{
    public class SignalBridge
    {
        public static int Port = 51296;
        public volatile bool Want; public volatile Rgb[] Colors; long at = -100000; int count; volatile bool stop; UdpClient udp;
        public bool Fresh { get { return Colors != null && unchecked(Environment.TickCount - (int)Interlocked.Read(ref at)) < 3000; } }
        public int Count { get { return count; } }

        public void Start() { new Thread(Loop) { IsBackground = true, Name = "SignalRGB" }.Start(); }
        public void Stop() { stop = true; var u = udp; if (u != null) u.Close(); }
        void Loop()
        {
            while (!stop)
            {
                if (!Want) { Close(); Thread.Sleep(300); continue; }
                try
                {
                    if (udp == null) { udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, Port)); udp.Client.ReceiveTimeout = 500; }
                    var from = new IPEndPoint(IPAddress.Any, 0); var c = Parse(udp.Receive(ref from)); if (c == null) continue;
                    if (c.Length == 0) { Colors = null; continue; }
                    Colors = c; count++; Interlocked.Exchange(ref at, Environment.TickCount);
                }
                catch (SocketException ex) { if (ex.SocketErrorCode == SocketError.TimedOut || stop) continue; Log.Write("SignalRGB-Verbindung: " + ex.Message); Close(); Thread.Sleep(2000); }
                catch (ObjectDisposedException) { udp = null; }
            }
            Close();
        }
        void Close() { if (udp != null) { udp.Close(); udp = null; } Colors = null; }

        // "TC", Fassung 1, dann je Lampe Rot, Gruen, Blau. Ohne Farben: SignalRGB hoert auf.
        public static Rgb[] Parse(byte[] b)
        {
            if (b.Length < 3 || b[0] != 0x54 || b[1] != 0x43 || b[2] != 1) return null; if (b.Length == 3) return new Rgb[0]; if (b.Length != 3 + Layout.Leds.Count * 3) return null;
            var r = new Rgb[Layout.Leds.Count]; for (int i = 0; i < r.Length; i++) r[i] = new Rgb(b[3 + i * 3], b[4 + i * 3], b[5 + i * 3]); return r;
        }

        public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"WhirlwindFX\Plugins\Tastatur-Cockpit"); } }
        public static bool Installed { get { try { string f = Path.Combine(Folder, "Tastatur-Cockpit.js"); if (!File.Exists(f)) return false; string t = File.ReadAllText(f); return t.Contains("Version() { return \"" + Version + "\"; }") || t.Contains("Version() { return \"1.1.0\"; }"); } catch (IOException) { return false; } } }
        // SignalRGB laedt neue Geraete nur beim eigenen Start. Laeuft es schon laenger als unsere Datei alt ist, kennt es sie nicht.
        public static bool NeedsRestart
        {
            get
            {
                try { foreach (var p in System.Diagnostics.Process.GetProcessesByName("SignalRgb")) using (p) if (p.StartTime < File.GetLastWriteTime(Path.Combine(Folder, "Tastatur-Cockpit.js"))) return true; } catch (Exception) { }
                return false;
            }
        }
        public static bool Running { get { var ps = System.Diagnostics.Process.GetProcessesByName("SignalRgb"); foreach (var p in ps) p.Dispose(); return ps.Length > 0; } }
        // Nur auf Knopfdruck. Das Fenster zu schliessen reicht nicht, SignalRGB laeuft dann neben der Uhr weiter.
        public static void Quit() { foreach (var p in System.Diagnostics.Process.GetProcessesByName("SignalRgb")) using (p) { p.Kill(); p.WaitForExit(5000); } }
        public static bool Old { get { return !Installed && File.Exists(Path.Combine(Folder, "Tastatur-Cockpit.js")); } }
        // Neue Fassung einspielen, waehrend SignalRGB aus ist. Das Feld bleibt dabei, wo und wie gross es war.
        public static void Update()
        {
            string f = Path.Combine(Folder, "Tastatur-Cockpit.js"); var m = System.Text.RegularExpressions.Regex.Match(File.Exists(f) ? File.ReadAllText(f) : "", @"Size\(\) \{ return \[(\d+), (\d+)\]"); Install();
            if (!m.Success || m.Groups[1].Value == GridW.ToString()) return;
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\WhirlwindFX\SignalRgb\lighting\endpoint\tastatur-cockpit", true))
            {
                string s = k == null ? null : k.GetValue("scale") as string, n = s == null ? null : Rescale(s, double.Parse(m.Groups[1].Value) / GridW, double.Parse(m.Groups[2].Value) / GridH); if (n != null) k.SetValue("scale", n);
            }
        }
        public static string Rescale(string s, double fx, double fy)
        {
            var c = System.Globalization.CultureInfo.InvariantCulture; var m = System.Text.RegularExpressions.Regex.Match(s, @"^\{""x"":([\d.]+),""y"":([\d.]+)\}$"); if (!m.Success) return null;
            return "{\"x\":" + (double.Parse(m.Groups[1].Value, c) * fx).ToString("0.######", c) + ",\"y\":" + (double.Parse(m.Groups[2].Value, c) * fy).ToString("0.######", c) + "}";
        }
        // 1.1.0 unterscheidet sich nur im angezeigten Namen. Der wird still getauscht, wenn SignalRGB gerade aus ist. Ordner und Kennung bleiben, sonst waere das Feld dort weg.
        public static string Shown { get { try { string f = Path.Combine(Folder, "Tastatur-Cockpit.js"); return File.Exists(f) && File.ReadAllText(f).Contains("setName(\"Tastatur-Cockpit\")") ? "Tastatur-Cockpit" : "HEX"; } catch (IOException) { return "HEX"; } } }
        public static void Rename() { if (Shown != "HEX" && Installed && !Running) Install(); }
        // Zwei Effekte fuer die uebrigen Geraete im PC, je mit Bild fuer die Kachel. Neue kennt SignalRGB ab seinem naechsten Start.
        public static void Effects(bool add)
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"WhirlwindFX\Effects"); if (!add && !File.Exists(Path.Combine(d, "HEX Lila.html"))) return; Directory.CreateDirectory(d);
            foreach (var n in new[] { "HEX Lila", "HEX Musik" }) foreach (var end in new[] { ".html", ".png" })
                using (var r = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(n + end)) { var b = new byte[r.Length]; r.Read(b, 0, b.Length); string f = Path.Combine(d, n + end); if (!File.Exists(f) || !File.ReadAllBytes(f).SequenceEqual(b)) File.WriteAllBytes(f, b); }
        }
        const string Version = "1.1.1";
        public static void Install()
        {
            Directory.CreateDirectory(Folder); File.WriteAllText(Path.Combine(Folder, "Tastatur-Cockpit.qml"), Qml.Replace("\r\n", "\n")); File.WriteAllText(Path.Combine(Folder, "Tastatur-Cockpit.js"), Script()); Effects(true);
        }

        // SignalRGB benennt Tasten nach der englischen Tastatur, danach richten sich manche Effekte
        static readonly Dictionary<string, string> Us = new Dictionary<string, string> { { "^", "`" }, { "ß", "-_" }, { "´", "=+" }, { "Back", "Backspace" }, { "Ins", "Insert" }, { "PgUp", "Page Up" }, { "PgDn", "Page Down" }, { "Num", "NumLock" }, { "Z", "Y" }, { "Y", "Z" }, { "Ü", "[" }, { "+", "]" }, { "Caps", "CapsLock" }, { "Ö", ";" }, { "Ä", "'" }, { "#", "ISO_#" }, { "<", "ISO_<" }, { "-", "/" }, { "LShift", "Left Shift" }, { "RShift", "Right Shift" }, { "LCtrl", "Left Ctrl" }, { "RCtrl", "Right Ctrl" }, { "Win", "Left Win" }, { "LAlt", "Left Alt" }, { "AltGr", "Right Alt" }, { "Up", "Up Arrow" }, { "Down", "Down Arrow" }, { "Left", "Left Arrow" }, { "Right", "Right Arrow" }, { "NEnter", "Num Enter" }, { "N,", "Num ." } };
        public static string Script()
        {
            var names = new List<string>(); var pos = new List<string>(); var seen = new Dictionary<string, int>();
            foreach (var l in Layout.Leds)
            {
                string id = Layout.Keys[l.Key].Id, n; if (!Us.TryGetValue(id, out n)) n = id.Length == 2 && id[0] == 'N' ? "Num " + id[1] : id;
                int c; seen.TryGetValue(n, out c); seen[n] = c + 1; if (c > 0) n += " " + (c + 1);
                names.Add("\"" + n.Replace("\\", "\\\\") + "\""); var lk = Layout.Keys[l.Key]; double lx = (OldX(lk) + lk.W * (Array.IndexOf(lk.Leds, l.Index) + 0.5) / lk.Leds.Length) / 19.25, ly = (OldY(lk) + lk.H / 2) / 6.25; pos.Add("[" + (int)(lx * 19.25 * 4 - 0.5) + "," + (int)(ly * 6.25 * 4 - 0.5) + "]");
            }
            // Die 103 echten Lampen zuerst. Der Rest fuellt nur die Tastenflaechen, damit man auf dem Feld eine Tastatur erkennt.
            var taken = new HashSet<string>(pos); foreach (var k in Layout.Keys) foreach (var q in Cells(k)) if (taken.Add(q)) { string n = names[Layout.Leds.FindIndex(l => Layout.Keys[l.Key] == k)].Trim('"'); int c; seen.TryGetValue(n + "~", out c); seen[n + "~"] = c + 1; names.Add("\"" + n + " Fläche " + (c + 1) + "\""); pos.Add(q); }
            return Js.Replace("\r\n", "\n").Replace("%V%", Version).Replace("%PORT%", Port.ToString()).Replace("%W%", GridW.ToString()).Replace("%H%", GridH.ToString()).Replace("%LAMPS%", Layout.Leds.Count.ToString()).Replace("%NAMES%", string.Join(", ", names)).Replace("%POS%", string.Join(", ", pos));
        }
        // Vier Kaestchen je Tastenbreite: drei fuer die Taste, eins als Luecke
        public const int GridW = 76, GridH = 24;
        // Das Feld in SignalRGB bleibt, wie es war, auch wenn das Bild in HEX genauer geworden ist
        static double OldX(Key k) { return k.Id.Length > 1 && k.Id[0] == 'N' ? k.X - 0.25 : k.X; }
        static double OldY(Key k) { return k.Id == "Up" || k.Id == "Down" || k.Id == "Left" || k.Id == "Right" ? k.Y - 0.2 : k.Y; }
        public static IEnumerable<string> Cells(Key k)
        {
            int x = (int)Math.Round(OldX(k) * 4), y = (int)Math.Round(OldY(k) * 4), w = (int)Math.Round(k.W * 4) - 1, h = (int)Math.Round(k.H * 4) - 1;
            for (int b = 0; b < h; b++) for (int a = 0; a < w; a++) yield return "[" + (x + a) + "," + (y + b) + "]";
            if (k.Id == "Enter") for (int b = 0; b < 3; b++) yield return "[" + (x - 1) + "," + (y + b) + "]";     // die Nase oben links
        }

        const string Qml = @"Item {
	anchors.fill: parent
	Text { x: 10; y: 10; width: parent.width - 20; wrapMode: Text.WordWrap; color: theme.primarytextcolor; font.pixelSize: 15; text: 'Deine Tastatur bekommt ihre Farben von hier, sobald in HEX das Profil SignalRGB aktiv ist.' }
}
";
        const string Js = @"// Von HEX erzeugt. Schickt die Farben an HEX auf diesem PC, das sie zusammen mit seinen Anzeigen auf die Tastatur bringt.
import udp from ""@SignalRGB/udp"";
export function Name() { return ""HEX""; }
export function Version() { return ""%V%""; }
export function Type() { return ""network""; }
export function Publisher() { return ""HEX""; }
export function DeviceType() { return ""keyboard""; }
export function Size() { return [%W%, %H%]; }
export function DefaultPosition() { return [60, 60]; }
export function DefaultScale() { return 3.0; }
export function ImageUrl() { return ""https://assets.signalrgb.com/devices/brands/asus/keyboards/strix-scope-ii-96-wireless.png""; }
/* global controller:readonly, device:readonly, service:readonly */

const names = [%NAMES%];
const positions = [%POS%];
export function LedNames() { return names; }
export function LedPositions() { return positions; }

let socket = null;
let last = 0;

export function Initialize() {
	device.setName(""HEX"");
	device.setImageFromUrl(ImageUrl());
	device.setSize([%W%, %H%]);
	device.setControllableLeds(names, positions);
	socket = udp.createSocket();
}

export function Render() {
	const now = Date.now();
	if (now - last < 30) { return; }
	last = now;
	const packet = [0x54, 0x43, 1];
	for (let i = 0; i < %LAMPS%; i++) {
		const c = device.color(positions[i][0], positions[i][1]);
		packet.push(c[0], c[1], c[2]);
	}
	socket.write(packet, ""127.0.0.1"", %PORT%);
}

export function Shutdown() {
	if (socket) { socket.write([0x54, 0x43, 1], ""127.0.0.1"", %PORT%); socket.close(); }
}

export function DiscoveryService() {
	this.Initialize = function() {};
	// Erst beim ersten Durchlauf anmelden, dann ist SignalRGB sicher bereit
	this.Update = function() {
		if (service.getController(""tastatur-cockpit"") === undefined) {
			service.addController(new CockpitController());
			return;
		}
		for (const c of service.controllers) { c.obj.update(); }
	};
	this.Discovered = function() {};
}

class CockpitController {
	constructor() {
		this.id = ""tastatur-cockpit"";
		this.name = ""HEX"";
		this.ip = ""127.0.0.1"";
		this.port = %PORT%;
		this.announced = false;
	}
	update() {
		if (this.announced) { return; }
		this.announced = true;
		service.updateController(this);
		service.announceController(this);
	}
}
";
    }

    // Gibt das Musik-Licht an den SignalRGB-Effekt "HEX Musik" weiter, damit der ganze PC im selben Takt leuchtet wie die Tastatur.
    // Effekte sind kleine Webseiten in SignalRGB. Daten duerfen sie nicht abholen, Bilder schon. Also gibt es hier nur ein Bild mit 32 x 8 Punkten.
    // Nur auf diesem PC erreichbar, und nur SignalRGB bekommt eine Antwort.
    public class Mirror
    {
        public const int W = 32, H = 8; public int Port = 51297; TcpListener door; volatile bool stop; volatile byte[] pic; public volatile int Power = 60; int asked = Environment.TickCount - 100000;
        public bool On { get { return unchecked(Environment.TickCount - asked) < 3000; } }     // nur rechnen, solange jemand zuschaut
        public void Show(byte[] p) { pic = p; }
        public void Start() { if (Program.Probe == null && Port == 51297) try { SignalBridge.Effects(false); } catch (Exception) { } new Thread(Loop, 256 * 1024) { IsBackground = true, Name = "PC-Licht" }.Start(); }
        public void Stop() { stop = true; var d = door; if (d != null) d.Stop(); }
        void Loop()
        {
            var on = new List<Socket>(); var b = new byte[4096];
            while (!stop)
            {
                try
                {
                    if (door == null) { var d = new TcpListener(IPAddress.Loopback, Port); d.Start(4); door = d; }
                    var look = new List<Socket>(on); look.Add(door.Server); Socket.Select(look, null, null, 1000000); if (stop) break;
                    foreach (var s in look)
                    {
                        if (s == door.Server) { var n = door.AcceptSocket(); n.SendTimeout = 300; n.ReceiveTimeout = 300; n.NoDelay = true; n.SendBufferSize = 8192; on.Add(n); if (on.Count > 6) { on[0].Close(); on.RemoveAt(0); } continue; }
                        bool ok = false; try { int n = s.Receive(b); if (n > 0) { var a = Answer(Encoding.ASCII.GetString(b, 0, n)); if (a != null) { s.Send(a); ok = true; } } } catch (Exception) { }
                        if (!ok) { s.Close(); on.Remove(s); }
                    }
                }
                catch (Exception) { if (stop) break; foreach (var s in on) s.Close(); on.Clear(); if (door != null) { door.Stop(); door = null; } Thread.Sleep(2000); }     // Anschluss noch vom alten HEX belegt: gleich nochmal
            }
            foreach (var s in on) s.Close();
        }
        // null = Verbindung zu
        public byte[] Answer(string ask)
        {
            if (!ask.StartsWith("GET /hex.png") || ask.IndexOf("SignalRgb", StringComparison.Ordinal) < 0 || ask.IndexOf("\r\nHost: 127.0.0.1:", StringComparison.OrdinalIgnoreCase) < 0) return null;
            asked = Environment.TickCount; int w = ask.IndexOf("?m=", StringComparison.Ordinal), v = 0; if (w > 0 && w < 20) { for (w += 3; w < ask.Length && char.IsDigit(ask[w]) && v < 100; w++) v = v * 10 + ask[w] - '0'; Power = Math.Min(100, v); }
            var p = pic; var body = p == null ? new byte[0] : Png(p);
            var head = Encoding.ASCII.GetBytes("HTTP/1.1 " + (p == null ? "404 Not Found" : "200 OK") + "\r\nContent-Type: image/png\r\nCache-Control: no-store\r\nContent-Length: " + body.Length + "\r\nConnection: keep-alive\r\n\r\n"); return head.Concat(body).ToArray();
        }
        // Ein PNG ohne Verkleinern, das spart eine ganze Bild-Bibliothek im Speicher
        static uint[] table;
        public static byte[] Png(byte[] p)
        {
            var o = new List<byte>(1000) { 0x89, 0x50, 0x4E, 0x47, 13, 10, 26, 10 }; Part(o, "IHDR", new byte[] { 0, 0, 0, W, 0, 0, 0, H, 8, 2, 0, 0, 0 });
            int raw = H * (W * 3 + 1); var d = new List<byte>(raw + 11) { 0x78, 1, 1, (byte)raw, (byte)(raw >> 8), (byte)~raw, (byte)(~raw >> 8) }; uint a = 1, c = 0;
            for (int y = 0; y < H; y++) for (int x = -1; x < W * 3; x++) { byte v = x < 0 ? (byte)0 : p[y * W * 3 + x]; d.Add(v); a = (a + v) % 65521; c = (c + a) % 65521; }
            Four(d, c << 16 | a); Part(o, "IDAT", d.ToArray()); Part(o, "IEND", new byte[0]); return o.ToArray();
        }
        static void Four(List<byte> o, uint v) { o.Add((byte)(v >> 24)); o.Add((byte)(v >> 16)); o.Add((byte)(v >> 8)); o.Add((byte)v); }
        static void Part(List<byte> o, string name, byte[] d)
        {
            if (table == null) { var t = new uint[256]; for (uint i = 0; i < 256; i++) { uint v = i; for (int k = 0; k < 8; k++) v = (v & 1) != 0 ? 0xEDB88320 ^ v >> 1 : v >> 1; t[i] = v; } table = t; }
            Four(o, (uint)d.Length); int from = o.Count; o.AddRange(Encoding.ASCII.GetBytes(name)); o.AddRange(d); uint z = 0xFFFFFFFF; for (int i = from; i < o.Count; i++) z = table[(z ^ o[i]) & 255] ^ z >> 8; Four(o, ~z);
        }
    }
}
