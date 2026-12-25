// Holt das Cover des laufenden Songs von Windows (dieselbe Stelle, die auch die Medien-Anzeige von Windows benutzt)
// und macht daraus vier kraeftige Farben. Laeuft nur, wenn ein Profil das will. Es wird nichts gespeichert oder verschickt.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Cockpit
{
    public class CoverReader
    {
        public volatile bool Want; public volatile Rgb[] Colors; public volatile string Song = ""; public Func<string> Prefer = () => "auto"; volatile bool stop;
        public void Start() { var t = new Thread(Loop) { IsBackground = true, Name = "Cover", Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.MTA); t.Start(); }
        public void Stop() { stop = true; }
        void Loop()
        {
            string last = null; int again = 0;
            while (!stop)
            {
                if (!Want) { last = null; Thread.Sleep(400); continue; }
                try { Look(ref last, ref again); } catch (Exception ex) { Log.Write("Cover: " + ex.GetBaseException().Message); Thread.Sleep(8000); }
                for (int i = 0; i < 8 && !stop && Want; i++) Thread.Sleep(250);
            }
        }
        // Eigene Methode, damit die Windows-Bausteine erst geladen werden, wenn sie wirklich gebraucht werden
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Look(ref string last, ref int again)
        {
            string song; byte[] pic; bool fresh = MediaSession.Read(Prefer(), last, again > 0, out song, out pic); Song = song;
            if (song != last) { last = song; again = 3; if (song == "") Colors = null; } else if (again > 0) again--;       // das Bild kommt manchmal etwas spaeter als der Titel
            if (fresh && pic != null && pic.Length > 0) using (var m = new MemoryStream(pic)) using (var b = new Bitmap(m)) Colors = Palette(b);
        }

        public static Rgb[] Palette(Bitmap src)
        {
            const int N = 40; var hue = new double[36]; var sat = new double[36]; double all = 0;
            using (var b = new Bitmap(src, N, N)) for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                var c = b.GetPixel(x, y); double max = Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0, min = Math.Min(c.R, Math.Min(c.G, c.B)) / 255.0, s = max <= 0 ? 0 : (max - min) / max; if (max < 0.16 || s < 0.22) continue;
                double w = s * s * max; int h = (int)(c.GetHue() / 10) % 36; hue[h] += w; sat[h] += w * s; all += w;
            }
            if (all < N * N * 0.004) return new[] { new Rgb(255, 255, 255), new Rgb(150, 175, 255), new Rgb(255, 255, 255), new Rgb(205, 215, 255) };   // Schwarz-Weiss-Cover
            var picks = new List<int>(); var sm = Enumerable.Range(0, 36).Select(i => hue[(i + 35) % 36] * 0.5 + hue[i] + hue[(i + 1) % 36] * 0.5).ToArray();
            foreach (int i in Enumerable.Range(0, 36).OrderByDescending(i => sm[i])) { if (picks.Count == 4 || sm[i] < all * 0.05 && picks.Count > 0) break; if (picks.All(p => Math.Min(Math.Abs(p - i), 36 - Math.Abs(p - i)) >= 3)) picks.Add(i); }
            var r = picks.Select(i => Vivid(i * 10 + 5, hue[i] > 0 ? sat[i] / hue[i] : 0.8)).ToList(); int first = picks[0] * 10 + 5;
            if (r.Count == 1) { r.Add(Vivid(first + 28, 0.9)); r.Add(r[0]); r.Add(Vivid(first - 28, 0.9)); } else if (r.Count == 2) { r.Add(r[0]); r.Add(r[1]); } else if (r.Count == 3) r.Add(r[1]);
            return r.ToArray();
        }
        // Lampen brauchen satte Farben, sonst wird alles milchig
        static Rgb Vivid(double h, double s)
        {
            h = ((h % 360) + 360) % 360; s = Math.Max(0.82, Math.Min(1, s * 1.25)); double c = 255 * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = 255 - c; int k = (int)(h / 60);
            double[] v = k == 0 ? new[] { c, x, 0 } : k == 1 ? new[] { x, c, 0 } : k == 2 ? new[] { 0, c, x } : k == 3 ? new[] { 0, x, c } : k == 4 ? new[] { x, 0, c } : new[] { c, 0, x };
            return new Rgb((byte)(v[0] + m), (byte)(v[1] + m), (byte)(v[2] + m));
        }
    }

    static class MediaSession
    {
        static Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager man;
        static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op) 
        {
            for (int i = 0; op.Status == Windows.Foundation.AsyncStatus.Started; i++) { if (i > 400) throw new TimeoutException("Windows antwortet nicht"); Thread.Sleep(10); }
            return op.GetResults();
        }
        public static bool Read(string prefer, string last, bool force, out string song, out byte[] pic)
        {
            song = ""; pic = null; if (man == null) man = Wait(Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            var all = man.GetSessions().ToList(); if (all.Count == 0) return false;
            var s = all.OrderByDescending(x => x.GetPlaybackInfo().PlaybackStatus == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing).ThenByDescending(x => x.SourceAppUserModelId.IndexOf(prefer, StringComparison.OrdinalIgnoreCase) >= 0).ThenByDescending(x => x.SourceAppUserModelId.IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0).First();
            var p = Wait(s.TryGetMediaPropertiesAsync()); song = (p.Title ?? "") + (string.IsNullOrEmpty(p.Artist) ? "" : " von " + p.Artist); if ((song == last && !force) || p.Thumbnail == null) return false;
            using (var st = Wait(p.Thumbnail.OpenReadAsync()))
            {
                uint size = (uint)Math.Min(st.Size, 8u << 20); if (size == 0) return false;
                using (var r = new Windows.Storage.Streams.DataReader(st.GetInputStreamAt(0))) { uint got = Wait<uint>(r.LoadAsync(size)); pic = new byte[got]; r.ReadBytes(pic); }
            }
            return true;
        }
    }
}
