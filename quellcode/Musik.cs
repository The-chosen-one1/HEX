// Hoert zu, was eine bestimmte App (oder der ganze PC) gerade abspielt, und macht daraus 18 Tonhoehen fuer die Tastatur.
// Es wird nur gerechnet: Der Ton bleibt Millisekunden im Speicher und wird nie gespeichert.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Cockpit
{
    public class SoundApp { public int Pid; public string Name; public bool Active; public float Peak; }

    public class MusicListener
    {
        public const int N = 18;                          // eine Spalte pro Taste
        public volatile bool Want;                        // nur wenn ein Musik-Profil leuchtet
        public Func<string> Source = () => "auto";        // "auto", "alle" oder Programmname
        public volatile MusicMoment Now = new MusicMoment(); public readonly AutoResetEvent Tick = new AutoResetEvent(false);
        public volatile string Hearing = "";              // Anzeige: was gerade gehoert wird
        volatile bool stop; Thread thread;

        static readonly string[] Players = { "spotify", "applemusic", "itunes", "tidal", "deezer", "amazon music", "youtube music", "ytmdesktop", "soundcloud", "musicbee", "foobar2000", "aimp", "winamp", "cider", "vlc", "microsoft.media.player", "wmplayer" };
        static readonly string[] Browsers = { "opera", "opera_gx", "chrome", "msedge", "firefox", "brave", "vivaldi", "zen" };

        public void Start() { thread = new Thread(Loop) { IsBackground = true, Name = "Musik", Priority = ThreadPriority.BelowNormal }; thread.SetApartmentState(ApartmentState.MTA); thread.Start(); }
        public void Stop() { stop = true; }

        // Automatisch: erst echte Musik-Apps, dann ein Browser, der gerade etwas abspielt
        public static SoundApp Pick(List<SoundApp> apps, string source)
        {
            if (source != "auto") return apps.Where(a => a.Name.Equals(source, StringComparison.OrdinalIgnoreCase)).OrderByDescending(a => a.Active).ThenByDescending(a => a.Peak).FirstOrDefault();
            foreach (bool playing in new[] { true, false })
            {
                foreach (var p in Players) { var a = apps.Where(x => x.Name.Equals(p, StringComparison.OrdinalIgnoreCase) && (x.Active || !playing)).OrderByDescending(x => x.Peak).FirstOrDefault(); if (a != null) return a; }
                foreach (var p in Browsers) { var a = apps.Where(x => x.Name.Equals(p, StringComparison.OrdinalIgnoreCase) && x.Active && x.Peak > 0.0005f).OrderByDescending(x => x.Peak).FirstOrDefault(); if (a != null) return a; }
            }
            return null;
        }

        void Loop()
        {
            Capture cap = null; int curPid = 0; string curKey = null; double nextLook = 0, silentSince = 0; var clock = Stopwatch.StartNew(); double last = 0; var an = new Analyzer();
            while (!stop)
            {
                if (!Want) { if (cap != null) { cap.Dispose(); cap = null; curKey = null; } Hearing = ""; if (Now.Level != 0) Now = new MusicMoment(); nextLook = 0; Thread.Sleep(250); last = clock.Elapsed.TotalSeconds; continue; }
                double now = clock.Elapsed.TotalSeconds, dt = Math.Min(0.2, now - last); last = now; string src = Source() ?? "auto";
                try
                {
                    if (now >= nextLook || !src.Equals(curKey))
                    {
                        nextLook = now + 5; int pid; string name;
                        if (src == "alle") { pid = -Process.GetCurrentProcess().Id; name = "Alle Geräusche"; }
                        else { var a = Pick(Apps(), src); pid = a == null ? 0 : a.Pid; name = a == null ? "" : Nice(a.Name); }
                        // Laufende Musik nicht wegen einer kurzen Pause wechseln
                        if (pid != curPid || !src.Equals(curKey) || cap == null) { if (cap != null) { cap.Dispose(); cap = null; } if (pid != 0) cap = new Capture(pid); an.Reset(); }
                        curPid = pid; curKey = src; Hearing = name;
                    }
                    if (cap != null) { bool any = cap.Read(an.Add); if (any) silentSince = now; else if (now - silentSince > 0.12) an.Silence(); }
                    else an.Silence();
                }
                catch (Exception ex) { Log.Write("Musik: " + ex.Message); if (cap != null) { cap.Dispose(); cap = null; } curKey = null; an.Silence(); Thread.Sleep(1500); }
                an.Step(dt); Now = an.Moment(); Tick.Set(); Thread.Sleep(cap == null ? 30 : 10);
            }
            if (cap != null) cap.Dispose();
        }
        public static string Nice(string n) { return n.Length == 0 ? n : n == "opera" ? "Opera" : n == "msedge" ? "Edge" : n.Equals("cs2", StringComparison.OrdinalIgnoreCase) ? "Counter-Strike 2" : n == "RustClient" ? "Rust" : n.StartsWith("FortniteClient") ? "Fortnite" : char.ToUpper(n[0]) + n.Substring(1); }

        // Alle Programme, die gerade ein Tonfeld in Windows haben, auf allen Ausgaengen
        public static List<SoundApp> Apps()
        {
            var r = new List<SoundApp>(); var used = new List<object>(); var en = (IEnum)AudioWatcher.NewEnumerator(); used.Add(en); IColl col; en.EnumAudioEndpoints(0, 1, out col); int n; col.GetCount(out n); used.Add(col);
            for (int i = 0; i < n; i++)
            {
                try
                {
                    IDev d; col.Item(i, out d); used.Add(d); Guid g = typeof(ISessMgr).GUID; object o; d.Activate(ref g, 23, IntPtr.Zero, out o); used.Add(o); ISessEnum se; ((ISessMgr)o).GetSessionEnumerator(out se); used.Add(se); int c; se.GetCount(out c);
                    for (int k = 0; k < c; k++)
                    {
                        object so; se.GetSession(k, out so); used.Add(so); var s = (ISess)so; int pid, st; s.GetProcessId(out pid); if (pid == 0) continue; s.GetState(out st); float pk = 0; ((IMeter)so).GetPeakValue(out pk);
                        string name; try { using (var p = Process.GetProcessById(pid)) name = p.ProcessName; } catch (Exception) { continue; }
                        if (name == "HEX") continue; r.Add(new SoundApp { Pid = pid, Name = name, Active = st == 1, Peak = pk });
                    }
                }
                catch (Exception) { }
            }
            used.Reverse(); foreach (var u in used) Marshal.ReleaseComObject(u);      // sofort zurueckgeben, sonst sammelt es sich an
            return r;
        }

        // Stellt nur dieses eine Programm lauter oder leiser. Rueckgabe: neuer Wert 0 bis 1, -1 = hat gerade kein Tonfeld
        public static float Volume(string app, float add)
        {
            float now = -1; Guid none = Guid.Empty; var used = new List<object>(); var en = (IEnum)AudioWatcher.NewEnumerator(); used.Add(en); IColl col; en.EnumAudioEndpoints(0, 1, out col); int n; col.GetCount(out n); used.Add(col); var ids = new HashSet<int>(); foreach (var p in Process.GetProcessesByName(app)) using (p) ids.Add(p.Id);
            for (int i = 0; i < n && ids.Count > 0; i++)
            {
                try
                {
                    IDev d; col.Item(i, out d); used.Add(d); Guid g = typeof(ISessMgr).GUID; object o; d.Activate(ref g, 23, IntPtr.Zero, out o); used.Add(o); ISessEnum se; ((ISessMgr)o).GetSessionEnumerator(out se); used.Add(se); int c; se.GetCount(out c);
                    for (int k = 0; k < c; k++)
                    {
                        object so; se.GetSession(k, out so); used.Add(so); int pid; ((ISess)so).GetProcessId(out pid); if (!ids.Contains(pid)) continue; var v = (ISimple)so; float was; v.GetMasterVolume(out was); if (now < 0) now = Math.Max(0, Math.Min(1, was + add));
                        if (add != 0) { v.SetMasterVolume(now, ref none); if (add > 0) v.SetMute(false, ref none); }
                    }
                }
                catch (Exception) { }
            }
            used.Reverse(); foreach (var u in used) Marshal.ReleaseComObject(u); return now;
        }

        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISimple { void SetMasterVolume(float v, ref Guid c); void GetMasterVolume(out float v); void SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid c); void GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnum { void EnumAudioEndpoints(int flow, int mask, out IColl c); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IColl { void GetCount(out int n); void Item(int i, out IDev d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDev { void Activate(ref Guid g, int c, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISessMgr { void a(); void b(); void GetSessionEnumerator(out ISessEnum e); }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISessEnum { void GetCount(out int n); void GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISess { void GetState(out int s); void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void j(); void GetProcessId(out int pid); }
        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMeter { void GetPeakValue(out float p); }
    }

    // Aus Tonwerten werden Balken: Bass links, Hoehen rechts. Passt sich leiser und lauter Musik von selbst an.
    // Ein Augenblick Musik, fertig ausgewertet
    public class MusicMoment { public float[] Bands = new float[MusicListener.N]; public float Level, Bass, Voice, Pitch = 0.5f, Energy, Power, SnarePower; public int Beats, Drops, Snares, Hats; }

    // Findet kurze Anschlaege (Snare, Hi-Hat) an ploetzlichem Anstieg
    public class HitFinder
    {
        public int Count; public float Power; readonly double gap, need; double avg = 0.1, time, last = -9;
        public HitFinder(double gap, double need) { this.gap = gap; this.need = need; }
        public void Step(double flux, double dt) { time += dt; if (flux > need && flux > avg * 2.4 && time - last > gap) { last = time; Count++; Power = (float)Math.Min(1, 0.4 + flux * 0.6); } avg += (flux - avg) * Math.Min(1, dt / 0.7); }
    }

    public class Analyzer
    {
        const int Size = 2048; readonly float[] ring = new float[Size]; int pos; readonly double[] re = new double[Size], im = new double[Size];
        // Das Fenster gewichtet die neuesten Toene am staerksten, dadurch reagiert das Licht frueher
        static readonly double[] win = Enumerable.Range(0, Size).Select(i => { const int up = Size * 3 / 4; double p = i < up ? 0.5 * i / up : 0.5 + 0.5 * (i - up) / (Size - up); double w = Math.Sin(Math.PI * p); return w * w; }).ToArray();
        const int N = MusicListener.N; readonly double[] val = new double[N], was = new double[N], peak = new double[N], low = new double[N]; double top = Floor, loud, loudTop = Floor, sum2, pitch = 0.5, pLow = 0.35, pHigh = 0.65, voice; int fresh; bool quiet = true;
        public readonly BeatFinder Beat = new BeatFinder(); readonly HitFinder snare = new HitFinder(0.14, 0.3), hat = new HitFinder(0.07, 0.25);
        public float[] Out = new float[N]; public float Level, Bass; public const int Rate = 44100; const double Floor = 0.00003;     // leiser zaehlt als Stille
        public void Reset() { Array.Clear(ring, 0, Size); Array.Clear(peak, 0, N); Array.Clear(low, 0, N); top = Floor; loudTop = Floor; seen = 0; gap = 0; probe = -1; }
        public void Silence() { if (!quiet) { Array.Clear(ring, 0, Size); quiet = true; } }
        public void Add(float s) { ring[pos] = s; pos = (pos + 1) % Size; sum2 += s * (double)s; fresh++; quiet = false; }
        public static double Edge(int i) { return 45 * Math.Pow(12000.0 / 45, i / (double)N); }
        public MusicMoment Moment() { return new MusicMoment { Bands = Out, Level = Level, Bass = Bass, Voice = (float)voice, Pitch = (float)pitch, Energy = (float)Math.Min(1, Math.Pow(loud / Math.Max(Floor, loudTop), 1.3)), Power = Beat.Power, Beats = Beat.Beats, Drops = Beat.Drops, Snares = snare.Count, SnarePower = snare.Power, Hats = hat.Count }; }
        public void Step(double dt)
        {
            var raw = new double[N];
            if (!quiet)
            {
                for (int i = 0; i < Size; i++) { re[i] = ring[(pos + i) % Size] * win[i]; im[i] = 0; } Fft();
                for (int b = 0; b < N; b++)
                {
                    double a = Edge(b) * Size / Rate, z = Edge(b + 1) * Size / Rate; int lo = Math.Max(1, (int)Math.Round(a)), hi = Math.Max(lo + 1, (int)Math.Round(z)); double m = 0;
                    for (int k = lo; k < hi && k < Size / 2; k++) m = Math.Max(m, Math.Sqrt(re[k] * re[k] + im[k] * im[k]) / (Size / 4));
                    raw[b] = m * Math.Pow(1.17, b);           // Hoehen sind in Musik immer leiser
                }
            }
            double rms = fresh > 0 ? Math.Sqrt(sum2 / fresh) : 0; if (fresh > 0 || quiet) { loud += (rms - loud) * Math.Min(1, dt / 0.3); loudTop = Math.Max(Floor, Math.Max(loud, loudTop * Math.Exp(-dt * (since > 20 ? 0.15 : 0.02)))); Quieter(raw, rms, dt); } sum2 = 0; fresh = 0;
            double max = raw.Max(); top = Math.Max(Floor, max > top ? top + (max - top) * Math.Min(1, dt * 14) : top * Math.Exp(-dt * 0.2));
            Beat.Step(Math.Min(1, Math.Max(Math.Max(raw[0], raw[1]), Math.Max(raw[2], raw[3])) / Math.Max(top * 0.5, Math.Max(Math.Max(peak[0], peak[1]), Math.Max(peak[2], peak[3])))), dt);

            // Jede Tonhoehe misst sich an sich selbst: So schlaegt eine Hi-Hat genauso aus wie ein Bass
            var o = new float[N]; double sum = 0, fSnare = 0, fHat = 0;
            for (int b = 0; b < N; b++)
            {
                peak[b] = raw[b] > peak[b] ? peak[b] + (raw[b] - peak[b]) * Math.Min(1, dt * 22) : peak[b] * Math.Exp(-dt * 0.22); low[b] = raw[b] < low[b] ? raw[b] : low[b] + (raw[b] - low[b]) * Math.Min(1, dt / 2.5);
                double full = Math.Max(peak[b], top * 0.2), ground = Math.Min(low[b] * 0.75, full * 0.6), t = raw[b] < 0.000003 ? 0 : Math.Max(0, Math.Min(1, (raw[b] - ground) / (full - ground)));
                double rise = Math.Max(0, raw[b] - was[b]) / full; was[b] = raw[b]; if (b >= 11 && b < 15) fSnare += rise / 4; else if (b >= 15) fHat += rise / 3;
                val[b] = t > val[b] ? val[b] + (t - val[b]) * Math.Min(1, dt * 60) : Math.Max(t, val[b] * Math.Exp(-dt * 7) - dt * 0.4); if (val[b] < 0) val[b] = 0; o[b] = (float)val[b]; sum += val[b];
            }
            snare.Step(fSnare, dt); hat.Step(fHat, dt);

            // Stimme und Melodie: wie stark, und eher tief oder eher hoch
            double vs = 0, w = 0, c = 0; for (int b = 5; b < 12; b++) { vs = Math.Max(vs, val[b]); double e = raw[b] * raw[b]; w += e; c += e * (b - 5) / 6.0; }
            voice += (vs - voice) * Math.Min(1, dt * (vs > voice ? 40 : 9));
            if (w > 1e-9) { c /= w; pLow += (Math.Min(c, pLow + 0.02) - pLow) * Math.Min(1, dt * (c < pLow ? 6 : 0.25)); pHigh += (Math.Max(c, pHigh - 0.02) - pHigh) * Math.Min(1, dt * (c > pHigh ? 6 : 0.25)); pitch += (Math.Max(0, Math.Min(1, (c - pLow) / Math.Max(0.2, pHigh - pLow))) - pitch) * Math.Min(1, dt * 11); }
            Out = o; Bass = (float)Math.Max((o[0] + o[1] + o[2] + o[3]) / 4, Math.Max(o[1], o[2]) * 0.85); Level = (float)Math.Min(1, Math.Max(sum / N * 1.5, Bass));
        }
        // Automatik fuer die Lautstaerke: Wird die Musik leiser gedreht, sinken alle Tonhoehen gleich stark und bleiben dann dort. Dann wandern die Massstaebe mit.
        // Bei einer ruhigen Stelle im Lied fallen dagegen nur einzelne Tonhoehen weg. Die bleibt ruhig.
        const int Blocks = 12; readonly double[][] block = Enumerable.Range(0, Blocks).Select(i => new double[N]).ToArray(); double slice, since, gap, probe = -1, probeMax; int seen; public int Moves;
        void Quieter(double[] raw, double rms, double dt)
        {
            since = loud > loudTop * 0.5 ? 0 : since + dt;
            if (rms < Floor / 3) { gap += dt; seen = 0; slice = 0; return; }
            // Nach einer Pause kann es viel leiser weitergehen: zwei Sekunden hinhoeren, dann neu einstellen
            if (gap > 0.5) { probe = 2; probeMax = 0; } gap = 0;
            if (probe > 0) { probe -= dt; if (probe < 1.5) probeMax = Math.Max(probeMax, loud); if (probe <= 0 && probeMax > 0 && probeMax < loudTop * 0.5) loudTop = probeMax * 1.4; }
            if (slice == 0) { var first = block[Blocks - 1]; Array.Copy(block, 0, block, 1, Blocks - 1); block[0] = first; Array.Clear(first, 0, N); }
            for (int b = 0; b < N; b++) block[0][b] = Math.Max(block[0][b], raw[b]);
            slice += dt; if (slice < 0.25) return; slice = 0; if (seen < Blocks) seen++; if (seen < Blocks) return;
            var f = new List<double>(); double half = 0, other = 0;
            for (int b = 0; b < N; b++)
            {
                double now = 0, before = 0; for (int i = 0; i < 4; i++) now = Math.Max(now, block[i][b]); for (int i = 4; i < Blocks; i++) before = Math.Max(before, block[i][b]);
                half += Math.Max(block[0][b], block[1][b]); other += Math.Max(block[2][b], block[3][b]); if (before > Floor && now > 0) f.Add(Math.Log(now / before));
            }
            if (f.Count < N / 2 || Math.Abs(half - other) > other * 0.35) return; f.Sort(); double mid = f[f.Count / 2], wide = f.Average(v => Math.Abs(v - mid)); if (mid > -0.35 || wide > 0.3) return;
            double k = Math.Exp(mid); top *= k; loudTop *= k; loud = Math.Min(loud, loudTop); for (int b = 0; b < N; b++) { peak[b] *= k; low[b] *= k; } for (int i = 4; i < Blocks; i++) for (int b = 0; b < N; b++) block[i][b] *= k; since = 0; Moves++;
        }
        void Fft()
        {
            for (int i = 1, j = 0; i < Size; i++) { int bit = Size >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit; if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; } }
            for (int len = 2; len <= Size; len <<= 1)
            {
                double ang = -2 * Math.PI / len, wr = Math.Cos(ang), wi = Math.Sin(ang);
                for (int i = 0; i < Size; i += len) { double cr = 1, ci = 0; for (int k = 0; k < len / 2; k++) { int a = i + k, b = a + len / 2; double xr = re[b] * cr - im[b] * ci, xi = re[b] * ci + im[b] * cr; re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi; double t = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = t; } }
            }
        }
    }

    // Tonabgriff pro Programm ueber die Windows-Funktion "Process Loopback" (ab Windows 10 2004).
    // pid > 0: nur dieses Programm samt Unterprozessen. pid < 0: alles ausser diesem Programm.
    public class Capture : IDisposable
    {
        IAudioClient client; IAudioCaptureClient reader; readonly byte[] buf = new byte[1 << 16];
        public Capture(int pid)
        {
            var p = new Params { Type = 1, Pid = Math.Abs(pid), Mode = pid > 0 ? 0 : 1 }; int size = Marshal.SizeOf(typeof(Params)); IntPtr pp = Marshal.AllocHGlobal(size), pv = Marshal.AllocHGlobal(24);
            try
            {
                Marshal.StructureToPtr(p, pp, false); for (int i = 0; i < 24; i += 8) Marshal.WriteInt64(pv, i, 0); Marshal.WriteInt16(pv, 65); Marshal.WriteInt32(pv, 8, size); Marshal.WriteIntPtr(pv, 16, pp);
                var done = new Done(); Guid g = typeof(IAudioClient).GUID; IOp op; ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref g, pv, done, out op);
                if (!done.Ready.WaitOne(3000)) throw new TimeoutException("Windows antwortet nicht"); int hr; object o; op.GetActivateResult(out hr, out o); Marshal.ThrowExceptionForHR(hr); client = (IAudioClient)o;
                var f = new Format { Tag = 3, Channels = 2, Rate = Analyzer.Rate, Bytes = Analyzer.Rate * 8, Align = 8, Bits = 32 }; Guid none = Guid.Empty;
                client.Initialize(0, unchecked((int)0x80020000), 2000000, 0, ref f, ref none); Guid r = typeof(IAudioCaptureClient).GUID; object ro; client.GetService(ref r, out ro); reader = (IAudioCaptureClient)ro; client.Start();
            }
            catch { Dispose(); throw; }
            finally { Marshal.FreeHGlobal(pp); Marshal.FreeHGlobal(pv); }
        }
        public bool Read(Action<float> add)
        {
            bool any = false; int n; reader.GetNextPacketSize(out n);
            while (n > 0)
            {
                IntPtr d; int frames, flags; long a, b; reader.GetBuffer(out d, out frames, out flags, out a, out b); int len = Math.Min(buf.Length, frames * 8);
                if ((flags & 2) == 0) { Marshal.Copy(d, buf, 0, len); for (int i = 0; i + 7 < len; i += 8) add((BitConverter.ToSingle(buf, i) + BitConverter.ToSingle(buf, i + 4)) / 2); any = true; }
                reader.ReleaseBuffer(frames); reader.GetNextPacketSize(out n);
            }
            return any;
        }
        public void Dispose() { try { if (client != null) client.Stop(); } catch (Exception) { } if (reader != null) Marshal.ReleaseComObject(reader); if (client != null) Marshal.ReleaseComObject(client); reader = null; client = null; }

        [StructLayout(LayoutKind.Sequential)] struct Params { public int Type, Pid, Mode; }
        [StructLayout(LayoutKind.Sequential, Pack = 2)] struct Format { public short Tag, Channels; public int Rate, Bytes; public short Align, Bits, Extra; }
        [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
        class Done : IHandler, IAgile { public readonly ManualResetEvent Ready = new ManualResetEvent(false); public void ActivateCompleted(IOp op) { Ready.Set(); } }
        [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IHandler { void ActivateCompleted(IOp op); }
        [ComImport, Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAgile { }
        [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IOp { void GetActivateResult(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [DllImport("Mmdevapi.dll", ExactSpelling = true, PreserveSig = false)] static extern void ActivateAudioInterfaceAsync([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid iid, IntPtr prm, IHandler h, out IOp op);
        [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioClient { void Initialize(int share, int flags, long dur, long per, ref Format f, ref Guid s); void a(); void b(); void c(); void d(); void e(); void f(); void Start(); void Stop(); void Reset(); void g(); void GetService(ref Guid g, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioCaptureClient { void GetBuffer(out IntPtr d, out int frames, out int flags, out long a, out long b); void ReleaseBuffer(int n); void GetNextPacketSize(out int n); }
    }
}
