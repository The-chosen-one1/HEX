// "Musik 2": Effekte, die auf den echten Schlag reagieren. Jede Kick loest etwas aus, ein Drop raeumt die ganze Tastatur ab.
// Bewusst Bewegung statt Dauerblitz: Es wandert immer eine Welle, nie flackert die ganze Tastatur im Takt.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Cockpit
{
    // Findet Bass-Schlaege und Drops. Bekommt alle ca. 22 ms, wie stark der Bass gerade ist (0..1).
    public class BeatFinder
    {
        public int Beats, Drops; public float Power;
        readonly double[] before = new double[5]; int at; double flux = 0.05, time, lastBeat = -9, fast, slow, thin, pending = -9;
        public void Step(double low, double dt)
        {
            time += dt; double rise = Math.Max(0, low - before.Min()); before[at] = low; at = (at + 1) % before.Length;
            bool beat = rise > 0.2 && rise > flux * 2.1 && low > 0.25 && time - lastBeat > 0.24;
            flux += (rise - flux) * Math.Min(1, dt / 1.2);
            fast += (low - fast) * Math.Min(1, dt / 0.35); if (fast > slow * 0.45) slow += (low - slow) * Math.Min(1, dt / 5);
            // Der Bass war laenger weg und kommt mit Wucht zurueck: das ist der Drop
            bool ready = thin > 1.6; if (fast < slow * 0.45 && slow > 0.15) thin += dt; else if (!beat && fast > slow * 0.7) thin = 0;
            if (time < pending && low > 0.6) { Drops++; pending = -9; thin = 0; }
            if (!beat) return;
            lastBeat = time; Power = (float)Math.Min(1, 0.45 + low * 0.55); Beats++; if (ready) pending = time + 0.13;     // erst zaehlen, wenn wirklich Wucht dahinter ist
        }
    }

    public struct Wave { public double Born; public double Power; public int No; }

    // Was die Effekte von der Musik brauchen: Balken, Pegel, der Verlauf der letzten zwei Sekunden und die Schlaege
    public class MusicFrame
    {
        public float[] Bands = new float[MusicListener.N]; public double Level, Time, Spin, DropAt = -99; public volatile Wave[] Waves = new Wave[0];
        public int Scene, OldScene; public double SceneAt = -99; readonly double[] past = new double[64]; int at, seenBeats = -1, seenDrops, no, sceneBeats;
        public double Bass, Voice, Pitch = 0.5, Energy = 0.7, SnareAt = -99, SnarePower, HatAt = -99, Drift; public int HatNo; int seenSnares = -1, seenHats; double slot;
        // Der Regler: -5 bis +5, 0 laesst alles, wie es gemessen wurde
        public double Punch = 1, Rest = 1;     // Punch: wie gross die Treffer sind. Rest: wie hell es dazwischen ist
        public static double Bend(double v, double k) { return k > 0 ? 1 - Math.Pow(1 - Math.Min(1, v), 1 + k * 1.2) : v * (1 + k * 0.5); }
        public static MusicMoment Tune(MusicMoment s, double k)
        {
            if (k == 0) return s; double hit = 1 + k * 0.5;
            return new MusicMoment { Bands = s.Bands.Select(b => (float)Bend(b, k)).ToArray(), Level = (float)Bend(s.Level, k), Bass = (float)Bend(s.Bass, k), Voice = (float)Bend(s.Voice, k), Pitch = s.Pitch, Energy = (float)(k > 0 ? s.Energy + (1 - s.Energy) * k * 0.8 : s.Energy * (1 + k * 0.5)), Power = (float)(s.Power * hit), SnarePower = (float)(s.SnarePower * hit), Beats = s.Beats, Drops = s.Drops, Snares = s.Snares, Hats = s.Hats };
        }
        public void Take(MusicMoment s, double dt, int boost = 0)
        {
            double k = Math.Max(-5, Math.Min(5, boost)) / 5.0; s = Tune(s, k); Punch = k > 0 ? 1 + k * 0.6 : 1 + k * 0.45; Rest = k > 0 ? 1 - k * 0.2 : 1;
            Voice = s.Voice; Pitch = s.Pitch; Energy = s.Energy; if (seenSnares < 0) { seenSnares = s.Snares; seenHats = s.Hats; }
            Push(s.Bands, s.Level, s.Bass, s.Beats, s.Drops, s.Power, dt); if (s.Snares != seenSnares) { seenSnares = s.Snares; SnareAt = Time; SnarePower = s.SnarePower; } if (s.Hats != seenHats) { seenHats = s.Hats; HatAt = Time; HatNo++; }
        }
        public double Snare { get { return SnarePower * Math.Exp(-(Time - SnareAt) * 8); } }
        public double Hat { get { return Math.Exp(-(Time - HatAt) * 14); } }
        public void Push(float[] bands, double level, double bass, int beats = 0, int drops = 0, double power = 1, double dt = 0.033)
        {
            Bands = bands; Level = level; Bass = bass; Drift += dt * (0.02 + 0.05 * Energy); slot += dt; if (slot >= 0.033) { slot = slot > 0.2 ? 0 : slot - 0.033; at = (at + 63) % 64; past[at] = bass; } else past[at] = Math.Max(past[at], bass); Time += dt; Spin += dt * (0.12 + level * 0.55 + Kick * 0.9);
            if (seenBeats < 0 || beats < seenBeats) { seenBeats = beats; seenDrops = drops; }
            bool drop = drops != seenDrops; seenDrops = drops;
            if (beats != seenBeats)
            {
                seenBeats = beats; no++; sceneBeats++; var l = Waves.Where(w => Time - w.Born < 1.5).ToList(); if (l.Count > 5) l.RemoveAt(0); l.Add(new Wave { Born = Time, Power = power, No = no }); Waves = l.ToArray();
            }
            if (drop) DropAt = Time;
            // Show: neues Bild beim Drop, alle 16 Schlaege, oder nach 14 Sekunden ohne klaren Takt
            if ((drop && Time - SceneAt > 2) || (sceneBeats >= 16 && Time - SceneAt > 6) || Time - SceneAt > 14) { OldScene = Scene; Scene = (Scene + 1) % BeatEffects.Scenes.Length; SceneAt = Time; sceneBeats = 0; }
        }
        public double Ago(double frames) { int i = Math.Min(62, Math.Max(0, (int)frames)); double f = Math.Max(0, Math.Min(1, frames - i)); return past[(at + i) % 64] * (1 - f) + past[(at + i + 1) % 64] * f; }
        // 1 direkt auf dem Schlag, dann schnell abfallend
        public double Kick { get { var w = Waves; return w.Length == 0 ? 0 : w[w.Length - 1].Power * Math.Exp(-(Time - w[w.Length - 1].Born) * 6); } }
        public int Beat { get { var w = Waves; return w.Length == 0 ? 0 : w[w.Length - 1].No; } }
    }

    public static class BeatEffects
    {
        public static readonly string[] Styles = { "Live", "Show", "Explosion", "Laser", "Strudel", "Feuer" };
        public static readonly string[] Scenes = { "Live", "Explosion", "Laser", "Strudel", "Feuer", "Türme" };
        const double High = 0.325;                                // Hoehe der Tastatur im Verhaeltnis zur Breite
        static readonly double[][] Spots = { new[] { 0.5, 0.5 }, new[] { 0.14, 0.5 }, new[] { 0.88, 0.5 }, new[] { 0.36, 0.3 }, new[] { 0.64, 0.7 } };
        static readonly Rgb White = new Rgb(255, 255, 255);
        static readonly Rgb[] Fire = { new Rgb(170, 0, 0), new Rgb(255, 20, 0), new Rgb(255, 110, 0), new Rgb(255, 210, 30), new Rgb(255, 255, 210) };
        static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static Rgb Add(Rgb a, Rgb b, double f) { f = Clamp(f); return new Rgb((byte)Math.Min(255, a.R + b.R * f), (byte)Math.Min(255, a.G + b.G * f), (byte)Math.Min(255, a.B + b.B * f)); }
        static Rgb Heat(Rgb[] c, double t) { double f = Clamp(t) * (c.Length - 1); int i = Math.Min(c.Length - 1, (int)f); return Rgb.Mix(c[i], c[Math.Min(i + 1, c.Length - 1)], f - i); }

        public static Rgb At(string style, Rgb[] c, MusicFrame m, double x, double y)
        {
            Rgb r;
            if (style == "Show")
            {
                r = One(Scenes[m.Scene], c, m, x, y); double fade = (m.Time - m.SceneAt) / 0.35; if (fade < 1) r = Rgb.Mix(One(Scenes[m.OldScene], c, m, x, y), r, Clamp(fade));
            }
            else r = One(style, c, m, x, y);
            // Der Drop: eine grelle Front rast aus der Mitte ueber alles, dahinter drei bunte Ringe
            double age = m.Time - m.DropAt;
            if (age >= 0 && age < 1.4)
            {
                double d = Dist(x, y, 0.5, 0.5), front = age * 0.95, gone = 1 - age / 1.4;
                for (int i = 0; i < 3; i++) { double q = (d - front + 0.13 * (i + 1)) / 0.05; r = Add(r.Scale(1 - 0.12 * gone * Math.Exp(-q * q)), Effects.Pal(c, i / 3.0 + 0.1), gone * Math.Exp(-q * q)); }
                double e = (d - front) / 0.075; r = Rgb.Mix(r, White, Math.Min(1, 1.2 * gone) * Math.Exp(-e * e));
            }
            return r.Max >= 95 || r.Max == 0 ? r : r.Scale(95.0 / r.Max);     // jede Taste bleibt lesbar
        }
        static double Dist(double x, double y, double cx, double cy) { double a = x - cx, b = (y - cy) * High; return Math.Sqrt(a * a + b * b); }

        static Rgb One(string s, Rgb[] c, MusicFrame m, double x, double y)
        {
            Rgb r; double band = m.Bands[Math.Min(MusicListener.N - 1, (int)(x * MusicListener.N))];
            switch (s)
            {
                case "Live":
                    // Jedes Instrument hat seinen Platz: Bass unten, Stimme in der Mitte, Snare an den Seiten, Hi-Hats in der F-Reihe
                    double calm = 0.34 + 0.08 * m.Energy + 0.10 * m.Level * (0.4 + 0.6 * m.Energy), pu = m.Punch, height = 1 - y, force = 0.45 + 0.55 * m.Energy; r = Effects.Pal(c, m.Drift + x * 0.18).Scale(calm * m.Rest);
                    var cBass = Effects.Pal(c, m.Drift + 0.3); var cVoice = Effects.Pal(c, m.Drift + 0.55 + m.Pitch * 0.35); var cSide = Effects.Pal(c, m.Drift + 0.8);
                    double pool = m.Bass * force * 0.56 * pu - 0.14 * Math.Abs(x - 0.45) * 2; r = Rgb.Mix(r, cBass, Clamp((pool - height) * 6 + 0.5) * Clamp(m.Bass * 2.5));
                    foreach (var w in m.Waves) { double age = m.Time - w.Born; if (age < 0 || age > 0.32) continue; double d = Dist(x, y, 0.42, 1.0), q = (d - age * 2.4) / (0.07 * pu), live = w.Power * force * (1 - age / 0.32); r = Rgb.Mix(r, Rgb.Mix(cBass, White, 0.55), Clamp(live * Math.Exp(-q * q) * 1.2)); }
                    double vx = (x - (0.16 + 0.68 * m.Pitch)) / ((0.05 + 0.13 * m.Voice) * pu), vy = (y - 0.46) / (0.24 * pu); r = Rgb.Mix(r, Rgb.Mix(cVoice, White, 0.35 * m.Voice), Clamp(m.Voice * 1.25 * Math.Exp(-vx * vx - vy * vy)));
                    double side = Math.Min(x, 1 - x), reach = (0.05 + 0.12 * m.Snare) * pu; r = Rgb.Mix(r, Rgb.Mix(cSide, White, 0.6), Clamp(m.Snare * 1.3) * Clamp((reach - side) * 14 + 0.5));
                    if (y < 0.16 && (int)(x * 9.6) % 2 == m.HatNo % 2) r = Rgb.Mix(r, White, 0.85 * m.Hat * force);
                    return r;
                case "Explosion":
                    // Jede Kick sprengt an einer anderen Stelle, die Ringe laufen durcheinander
                    r = Effects.Pal(c, x * 0.35 + m.Time * 0.06).Scale((0.5 + 0.15 * m.Level) * m.Rest);
                    foreach (var w in m.Waves)
                    {
                        double age = m.Time - w.Born; if (age < 0 || age > 1.1) continue; var p = Spots[w.No % Spots.Length]; double d = Dist(x, y, p[0], p[1]), front = 0.03 + age * 0.95, live = w.Power * (1 - age / 1.1);
                        var col = Effects.Pal(c, w.No * 0.29); double q = (d - front) / ((0.045 + age * 0.03) * m.Punch), edge = Math.Exp(-q * q), fill = d < front ? Math.Exp(-(front - d) / (0.16 * m.Punch)) : 0;
                        r = Rgb.Mix(r, col, Clamp(live * Math.Max(edge, fill * 0.85))); r = Rgb.Mix(r, White, Clamp(live * edge * 0.75 - 0.1));
                    }
                    return r;
                case "Laser":
                    // Zwei Strahlen schiessen von den Seiten los und krachen in der Mitte zusammen
                    r = Effects.Pal(c, y * 0.25 + m.Time * 0.05).Scale((0.48 + 0.14 * m.Level) * m.Rest);
                    foreach (var w in m.Waves)
                    {
                        double age = m.Time - w.Born; if (age < 0 || age > 0.95) continue; bool left = x < 0.5; double run = left ? x : 1 - x, head = age * 1.9; var col = Effects.Pal(c, w.No * 0.31 + (left ? 0 : 0.45));
                        if (head < 0.62) { double back = head - run, tail = back >= 0 ? Math.Exp(-back / (0.17 * m.Punch)) : Math.Exp(back / 0.02); r = Rgb.Mix(r, col, Clamp(tail * 1.1 * Math.Min(1, m.Punch))); if (back >= -0.02 && back < 0.05) r = Rgb.Mix(r, White, Clamp(0.8 * w.Power)); }
                        if (head > 0.5) { double late = (head - 0.5) / 1.3, d = Dist(x, y, 0.5, 0.5), q = (d - late) / (0.055 * m.Punch), live = Clamp(1 - late / 1.05); r = Rgb.Mix(r, Rgb.Mix(col, White, 0.55 * live), Clamp(Math.Min(1, m.Punch) * live * Math.Exp(-q * q) * 1.1)); }
                    }
                    return r;
                case "Strudel":
                    // Farbspirale, die mit der Energie schneller dreht und bei jeder Kick aufreisst
                    double cx = (x - 0.5), cy = (y - 0.5) * High * 1.5, dist = Math.Sqrt(cx * cx + cy * cy), ang = Math.Atan2(cy, cx) / (2 * Math.PI), arm = 0.5 + 0.5 * Math.Cos(2 * Math.PI * (ang * 3 + dist * 4.5 - m.Spin * 2));
                    r = Effects.Pal(c, ang + dist * 1.1 - m.Spin + 10).Scale(0.46 * m.Rest + 0.54 * Clamp(arm * (0.45 + m.Level * 0.6) + m.Kick * 0.8 * Math.Exp(-dist / (0.16 * m.Punch)))); return Rgb.Mix(r, White, Clamp(m.Kick * 0.8 * Math.Exp(-dist / (0.12 * m.Punch))));
                case "Feuer":
                    // Flammen von unten, der Bass gibt Gas
                    double up = 1 - y, wob = 0.09 * Math.Sin(m.Time * 9 + x * 23) + 0.07 * Math.Sin(m.Time * 14.3 - x * 41) + 0.05 * Math.Sin(m.Time * 5.1 + x * 11), tall = 0.18 + (band * 0.55 + m.Level * 0.25 + m.Kick * 0.26) * m.Punch + wob, hot = (tall - up) / Math.Max(0.25, tall);
                    var f = Fire; return hot <= 0 ? f[0] : Heat(f, 0.18 + hot * (0.72 + 0.3 * m.Kick));
                default:
                    // Tuerme: Balken aus der Mittelreihe nach oben und unten, die Farben springen mit dem Takt weiter
                    double off = Math.Abs(y - 0.5) * 2, on = Clamp(((band * 1.15 + m.Kick * 0.12) * Math.Min(1.25, m.Punch) - off) * 5 + 0.5); var bar = Effects.Pal(c, x * 0.8 + m.Beat * 0.143);
                    return Rgb.Mix(bar.Scale(0.5 * m.Rest), Rgb.Mix(bar, White, off < 0.25 ? Clamp(m.Kick * 0.8) : 0), on);
            }
        }
    }
}
