// Fragt einmal pro Woche bei ASUS nach, ob es neue Firmware fuer die Tastatur gibt. Aufgespielt wird hier nie etwas.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;

namespace Cockpit
{
    public static class Firmware
    {
        // Dieselbe offene Liste, die auch die ASUS-Seite Gear Link nutzt. 6830 = 1AAE = Scope II 96 am Kabel
        const string List = "https://gearlink.asus.com/api/v1/firmware-update-tools/manifests?pids%5B%5D=6830&os=Windows";
        public const string Page = "https://gearlink.asus.com/";

        // Die Tastatur nennt ihre Version selbst, zum Beispiel 8.00.05
        public static string Own() { var r = KeyboardDevice.Ask(0x12, 0x00); return r == null ? "" : Clean(r[7].ToString("X2") + "." + r[6].ToString("X2") + "." + r[5].ToString("X2")); }
        public static string Clean(string v) { return v != null && Regex.IsMatch(v, @"^\d{1,3}\.\d{1,3}\.\d{1,3}$") && v.Trim('0', '.') != "" ? int.Parse(v.Split('.')[0]) + v.Substring(v.IndexOf('.')) : ""; }
        public static bool Newer(string a, string than)
        {
            if (Clean(a) == "" || Clean(than) == "") return false; var x = a.Split('.').Select(int.Parse).ToArray(); var y = than.Split('.').Select(int.Parse).ToArray();
            for (int i = 0; i < 3; i++) if (x[i] != y[i]) return x[i] > y[i]; return false;
        }
        public static string Read(string answer) { var m = Regex.Match(answer ?? "", "\"pid\"\\s*:\\s*\"6830\"[^{}]*?\"deviceFWVersion\"\\s*:\\s*\"([0-9.]+)\""); return m.Success ? Clean(m.Groups[1].Value) : ""; }

        // Laeuft als kurzer Helfer (HEX.exe --firmware), damit der stille Kern kein Internet laden muss und klein bleibt
        public static int Helper()
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; var q = (HttpWebRequest)WebRequest.Create(List); q.UserAgent = "HEX"; q.Timeout = q.ReadWriteTimeout = 15000;
                using (var a = q.GetResponse()) using (var s = new StreamReader(a.GetResponseStream())) { string v = Read(s.ReadToEnd()); Console.Out.Write(v); Console.Out.Flush(); return v == "" ? 2 : 0; }
            }
            catch (Exception) { return 1; }
        }
        public static string Latest()
        {
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--firmware") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                {
                    if (!p.WaitForExit(25000)) { p.Kill(); return ""; } return Clean(p.StandardOutput.ReadToEnd().Trim());
                }
            }
            catch (Exception) { return ""; }
        }
    }

    public partial class App
    {
        bool fwBusy; public string FwNote = "";
        public bool FwWaiting { get { return Firmware.Newer(Cfg.FwNew, Cfg.FwOwn); } }
        bool FwDue { get { DateTime d; return !DateTime.TryParse(Cfg.FwDay, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) || DateTime.Now >= d || d > DateTime.Now.AddDays(8); } }
        public void FirmwareTick() { if (Cfg.FwOn && !fwBusy && !InGame && !Engine.Offline && Program.Probe == null && FwDue) CheckFirmware(null); }
        public void CheckFirmware(Action done)
        {
            if (fwBusy) return; fwBusy = true;
            ThreadPool.QueueUserWorkItem(_ => { string own = Firmware.Own(), latest = Firmware.Latest(); Post(() => { fwBusy = false; FirmwareResult(own, latest); if (done != null) done(); }); });
        }
        // Naechster Blick: nach einer Woche, bei einem Fehler schon morgen. Gemeldet wird jede neue Version nur einmal
        public void FirmwareResult(string own, string latest)
        {
            if (own != "") Cfg.FwOwn = own; if (latest != "") Cfg.FwNew = latest; bool ok = own != "" && latest != ""; FwNote = ok ? "" : latest == "" ? "ASUS war gerade nicht erreichbar." : "Die Tastatur hat nicht geantwortet.";
            Cfg.FwDay = DateTime.Now.AddDays(ok ? 7 : 1).ToString("s", System.Globalization.CultureInfo.InvariantCulture);
            if (ok && Cfg.FwOn && FwWaiting && Cfg.FwSeen != latest) { Cfg.FwSeen = latest; string t = "Neue Firmware " + latest + " für deine Tastatur"; if (Shown != null) Shown(t); else if (tray != null) tray.ShowBalloonTip(15000, t, "Du hast " + own + ". Klick hier und schau in HEX unter Einstellungen.", System.Windows.Forms.ToolTipIcon.Info); }
            if (sink != null) Save();
        }
    }
}
