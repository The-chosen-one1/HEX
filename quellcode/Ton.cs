// Mikrofon und Lautstaerke ueber Windows Core Audio. Laeuft in einem eigenen Thread.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Cockpit
{
    public class Mic { public string Id, Name; public bool IsDefault, Muted, Auto; }

    public class AudioWatcher
    {
        // Windows erlaubt je Programm nur eine Klasse fuer dieses Bauteil, deshalb holt es sich die Musik hier ab
        public static object NewEnumerator() { return new MMDeviceEnumerator(); }
        // Letzter bekannter Stand, wird vom Audio-Thread gepflegt.
        public volatile bool MicMuted, SoundMuted, HasMic;
        public float Volume;
        public long VolumeChangedAt = -100000;          // Environment.TickCount-Basis
        public List<Mic> Mics = new List<Mic>();
        public Func<List<string>> ChosenMics = () => new List<string>();
        public event Action<bool> MicChanged;

        readonly Queue<Action> jobs = new Queue<Action>();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        volatile bool stop;
        IMMDeviceEnumerator en;
        List<IAudioEndpointVolume> micVol = new List<IAudioEndpointVolume>();
        IAudioEndpointVolume outVol; string outId;
        static Guid ctx = Guid.Empty;

        public void Start() { stop = false; var t = new Thread(Loop) { IsBackground = true, Name = "Ton" }; t.SetApartmentState(ApartmentState.MTA); t.Start(); }
        public void Stop() { stop = true; wake.Set(); }
        void Post(Action a) { lock (jobs) jobs.Enqueue(a); wake.Set(); }

        public void ToggleMic() { Post(() => SetMicNow(!MicMuted)); }
        public void SetMic(bool mute) { Post(() => SetMicNow(mute)); }
        public void ToggleSound() { Post(() => { if (outVol != null) outVol.SetMute(!SoundMuted, ref ctx); }); }
        public void SetVolume(float v) { Post(() => { if (outVol != null) outVol.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(1, v)), ref ctx); }); }
        public void Refresh() { Post(Resolve); }

        // Fn+F5: Manche Systeme schalten selbst um. Nur wenn sich nach kurzer Zeit nichts getan hat, schalten wir.
        public void MicKeyPressed()
        {
            bool before = MicMuted;
            var t = new Timer(_ => { if (MicMuted == before) ToggleMic(); }, null, 350, Timeout.Infinite);
            GC.KeepAlive(t);
            lastTimer = t;
        }
        Timer lastTimer;

        void SetMicNow(bool mute)
        {
            if (micVol.Count == 0) Resolve();
            foreach (var m in micVol) m.SetMute(mute, ref ctx);
            Poll(false);
        }

        void Loop()
        {
            long lastResolve = -100000; bool first = true;
            while (!stop)
            {
                try
                {
                    if (en == null) en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                    long now = Environment.TickCount;
                    if (now - lastResolve > 3000) { Resolve(); lastResolve = now; }
                    while (true)
                    {
                        Action a = null;
                        lock (jobs) if (jobs.Count > 0) a = jobs.Dequeue();
                        if (a == null) break;
                        a();
                    }
                    Poll(first); first = false;
                }
                catch (Exception) { micVol.Clear(); outVol = null; outId = null; lastResolve = -100000; Thread.Sleep(300); }
                wake.WaitOne(120);
            }
        }

        void Poll(bool first)
        {
            bool all = micVol.Count > 0;
            foreach (var m in micVol) { bool x; m.GetMute(out x); all &= x; }
            HasMic = micVol.Count > 0;
            if (all != MicMuted) { MicMuted = all; if (!first && MicChanged != null) MicChanged(all); }
            if (outVol != null)
            {
                bool sm; float v; outVol.GetMute(out sm); outVol.GetMasterVolumeLevelScalar(out v);
                if (Math.Abs(v - Volume) > 0.004f) { Volume = v; if (!first) VolumeChangedAt = Environment.TickCount; }
                SoundMuted = sm;
            }
        }

        void Resolve()
        {
            string def = DefaultId(1, 0), com = DefaultId(1, 2);
            var list = new List<Mic>(); var vols = new List<IAudioEndpointVolume>();
            var chosen = ChosenMics() ?? new List<string>();
            IMMDeviceCollection col; en.EnumAudioEndpoints(1, 1, out col);
            int n; col.GetCount(out n);
            for (int i = 0; i < n; i++)
            {
                IMMDevice d; col.Item(i, out d); string id; d.GetId(out id);
                var v = Activate<IAudioEndpointVolume>(d); bool muted; v.GetMute(out muted);
                bool isDef = id == def || id == com;
                // Von allein nur echte Mikrofone (4) und Headsets (5), keine Capture-Karten
                int form = FormOf(d); bool auto = isDef && (form == 4 || form == 5);
                list.Add(new Mic { Id = id, Name = NameOf(d), IsDefault = isDef, Muted = muted, Auto = auto });
                if (chosen.Count > 0 ? chosen.Contains(id) : auto) vols.Add(v);
            }
            if (vols.Count == 0 && chosen.Count > 0)   // gewaehltes Mikro abgesteckt: Standard nehmen
                for (int i = 0; i < n; i++) if (list[i].Auto) { IMMDevice d; col.Item(i, out d); vols.Add(Activate<IAudioEndpointVolume>(d)); }
            Mics = list; micVol = vols;

            string o = DefaultId(0, 0);
            if (o != outId)
            {
                bool hadOne = outId != null; outId = o; outVol = null;
                if (o != null)
                {
                    IMMDevice d; en.GetDevice(o, out d);
                    outVol = Activate<IAudioEndpointVolume>(d);
                    float v; outVol.GetMasterVolumeLevelScalar(out v); Volume = v;
                }
            }
        }

        string DefaultId(int flow, int role)
        {
            IMMDevice d; if (en.GetDefaultAudioEndpoint(flow, role, out d) != 0 || d == null) return null;
            string id; d.GetId(out id); return id;
        }

        static T Activate<T>(IMMDevice d) where T : class
        {
            Guid g = typeof(T).GUID; object o; d.Activate(ref g, 23, IntPtr.Zero, out o); return (T)o;
        }

        static int FormOf(IMMDevice d)
        {
            IPropertyStore s; d.OpenPropertyStore(0, out s);
            var k = new PropertyKey { Id = new Guid("1da5d803-d492-4edd-8c23-e0c0ffee7f0e"), Pid = 0 };
            PropVariant v; s.GetValue(ref k, out v); return v.Type == 19 ? (int)(v.Pointer.ToInt64() & 0xFFFFFFFF) : -1;
        }

        static string NameOf(IMMDevice d)
        {
            IPropertyStore s; d.OpenPropertyStore(0, out s);
            var k = new PropertyKey { Id = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 14 };
            PropVariant v; s.GetValue(ref k, out v);
            string r = v.Type == 31 ? Marshal.PtrToStringUni(v.Pointer) : "Mikrofon";
            PropVariantClear(ref v); return r;
        }

        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant v);

        [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Id; public int Pid; }
        [StructLayout(LayoutKind.Sequential)] struct PropVariant { public ushort Type, a, b, c; public IntPtr Pointer, Pointer2; }

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            void EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection c);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d);
            void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice d);
        }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection { void GetCount(out int n); void Item(int i, out IMMDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            void Activate(ref Guid g, int c, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
            void OpenPropertyStore(int access, out IPropertyStore s);
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }
        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore { void GetCount(out int n); void GetAt(int i, out PropertyKey k); void GetValue(ref PropertyKey k, out PropVariant v); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            void RegisterControlChangeNotify(IntPtr p); void UnregisterControlChangeNotify(IntPtr p); void GetChannelCount(out int n);
            void SetMasterVolumeLevel(float v, ref Guid c); void SetMasterVolumeLevelScalar(float v, ref Guid c);
            void GetMasterVolumeLevel(out float v); void GetMasterVolumeLevelScalar(out float v);
            void SetChannelVolumeLevel(int ch, float v, ref Guid c); void SetChannelVolumeLevelScalar(int ch, float v, ref Guid c);
            void GetChannelVolumeLevel(int ch, out float v); void GetChannelVolumeLevelScalar(int ch, out float v);
            void SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid c); void GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
        }
    }
}
