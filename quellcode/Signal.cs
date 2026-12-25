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
        const string Version = "1.1.1";
        public static void Install()
        {
            Directory.CreateDirectory(Folder); File.WriteAllText(Path.Combine(Folder, "Tastatur-Cockpit.qml"), Qml.Replace("\r\n", "\n")); File.WriteAllText(Path.Combine(Folder, "Tastatur-Cockpit.js"), Script());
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
}
