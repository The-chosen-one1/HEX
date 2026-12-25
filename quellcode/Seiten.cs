// Die Seiten „Tasten“ und „Rad“ sowie Speed Tap auf der Seite „Spiele“.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Cockpit
{
    public partial class MainWindow
    {
        // ---------- Tasten ----------
        KeyRule draft; bool draftNew; string grab = ""; KeyRecorder recorder; DispatcherTimer later; List<KeyRule> undo; string said = ""; int bit = -1;
        public void EditRule(KeyRule r, bool isNew) { draft = r; draftNew = isNew; bit = -1; undo = null; Go("Tasten"); }
        void StopGrab() { grab = ""; recorder = null; if (app.Recording != null) { app.Recording = null; app.ApplyRules(); } }
        // Solange hier aufgenommen wird, loesen eigene Tasten nichts aus
        void Grab(string what, Action<string, bool> take) { grab = what; app.Recording = take; app.ApplyRules(); Go(Page); }
        void GrabCombo(string what, Action<string> done)
        {
            var rec = new KeyRecorder(); Grab(what, (scan, isDown) => { rec.Take(scan, isDown); if (rec.Quiet && rec.Steps.Count > 0) { string c = rec.Combo(); StopGrab(); if (c != "") done(c); Go(Page); } });
        }
        // Klick auf das Bild: belegte Taste oeffnen, sonst neu anfangen. Mitten im Belegen wechselt es nur die Taste.
        public void PickKey(int k)
        {
            if (grab != "") return; string id = Layout.Keys[k].Id; en.ShowKeys(new[] { id }, 1.2); if (draft != null && !KeyTools.Empty(draft)) { draft.Key = id; draft.Mods = KeyTools.AutoMods(id); return; }
            undo = null; bit = -1; var old = cfg.Rules.FirstOrDefault(r => r.Key == id); draftNew = old == null; draft = old != null ? old.Copy() : new KeyRule { Key = id, Mods = KeyTools.AutoMods(id) };
        }
        HashSet<int> MarkedKeys() { int k; return new HashSet<int>((draft != null ? new[] { draft.Key } : cfg.Rules.Where(r => r.On).Select(r => r.Key)).Where(x => Layout.ById.TryGetValue(x, out k)).Select(x => Layout.ById[x])); }

        StackPanel KeysPage()
        {
            if (draft != null) return EditPage();
            var rows = new List<UIElement>();
            foreach (var x in cfg.Rules)
            {
                var r = x; string info = r.Mods != 0 ? KeyTools.Trigger(r) : ""; if (app.Refused.Contains(r.Id)) info = (info == "" ? "" : info + "  ·  ") + "Geht gerade nicht, ein anderes Programm benutzt diese Taste schon.";
                rows.Add(U.KeyRow(U.Cap(KeyTools.Name(r.Key)), KeyTools.Describe(r), info, U.Btn("Ändern", () => EditRule(r.Copy(), false)), U.Btn("Löschen", () => { Change(cfg.Rules.Where(z => z != r).ToList(), KeyTools.Trigger(r) + " ist wieder normal."); }), U.Switch(r.On, v => { r.On = v; app.Save(); app.ApplyRules(); Go("Tasten"); })));
            }
            var s = U.Stack(U.Head("Tasten"), U.Sub("Klick oben im Bild auf eine Taste und dann auf das, was sie machen soll. Fertig."));
            if (undo != null)
            {
                var back = undo; var t = U.Txt(said, 14, "Text", true); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 14, 8);
                s.Children.Add(U.Wrap(t, U.Btn("Rückgängig", () => { undo = null; cfg.Rules = back; RulesChanged(); })));
            }
            if (rows.Count > 0) { var p = U.Panel(rows.ToArray()); p.Margin = new Thickness(0, 4, 0, 12); s.Children.Add(p); }
            var quick = new WrapPanel();
            foreach (var q in new[] { new[] { "Ins", "aktion", "shot" }, new[] { "PgUp", "aktion", "play" }, new[] { "PgDn", "aktion", "mic" }, new[] { "F12", "start", "https://www.youtube.com" } })
            {
                var z = q; if (cfg.Rules.Any(r => r.Key == z[0] && r.Mods == 0)) continue; var rule = new KeyRule { Key = z[0], Kind = z[1], Value = z[2] }; string what = z[1] == "start" ? "YouTube öffnen" : KeyTools.Describe(rule);
                quick.Children.Add(U.Btn(KeyTools.Name(z[0]) + ":  " + what, () => Change(cfg.Rules.Concat(new[] { rule }).ToList(), KeyTools.Name(z[0]) + " macht jetzt: " + what)));
            }
            if (quick.Children.Count > 0) { s.Children.Add(U.Small("Oder nimm einen Vorschlag")); s.Children.Add(quick); }
            s.Children.Add(U.Small("Beim Zocken")); s.Children.Add(U.Panel(
                U.Row("Im Spiel ausschalten", "Empfohlen. Manche Spiele werten Makros als Schummeln und sperren dafür.", U.Switch(cfg.KeysPause, v => { cfg.KeysPause = v; app.Save(); app.ApplyRules(); }))));
            return s;
        }
        void Change(List<KeyRule> to, string what) { undo = cfg.Rules; said = what; cfg.Rules = to; RulesChanged(); }
        void RulesChanged() { app.Save(); app.ApplyRules(); Go("Tasten"); }
        static FrameworkElement AtLeft(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }
        void SaveDraft()
        {
            StopGrab(); var d = draft; var l = cfg.Rules.Where(r => !(r.Id != d.Id && r.Key == d.Key && r.Mods == d.Mods)).ToList(); int at = l.FindIndex(r => r.Id == d.Id); if (at >= 0) l[at] = d; else l.Add(d); draft = null; Change(l, KeyTools.Trigger(d) + ": " + KeyTools.Describe(d));
        }

        static readonly string[][] Kinds = { new[] { "tasten", "Tasten drücken" }, new[] { "text", "Text schreiben" }, new[] { "start", "Etwas öffnen" }, new[] { "makro", "Makro" } };
        StackPanel EditPage()
        {
            var d = draft; string bad = KeyTools.Problem(d.Key, d.Mods); bool own = d.Kind != "aktion"; var old = cfg.Rules.FirstOrDefault(r => r.Id == d.Id); var clash = cfg.Rules.FirstOrDefault(r => r.Id != d.Id && r.Key == d.Key && r.Mods == d.Mods);
            var cap = U.Caps(KeyTools.Trigger(d)); cap.VerticalAlignment = VerticalAlignment.Center; cap.Margin = new Thickness(0, 0, 14, 8); var head = U.Head(own ? Kinds.First(k => k[0] == d.Kind)[1] : "Was soll diese Taste machen?"); head.VerticalAlignment = VerticalAlignment.Center; head.Margin = new Thickness(0, 0, 0, 8);
            var s = U.Stack(U.Wrap(cap, head)); if (bad != null) s.Children.Add(Warn(bad)); else if (clash != null) s.Children.Add(Warn("Diese Taste macht schon etwas: " + KeyTools.Describe(clash) + ". Das wird ersetzt."));
            Action leave = () => { StopGrab(); draft = null; Go("Tasten"); };
            if (!own)
            {
                var mine = new WrapPanel(); foreach (var k in Kinds) { string id = k[0]; mine.Children.Add(U.Btn(k[1], () => { d.Kind = id; d.Value = ""; bit = -1; Go("Tasten"); })); }
                s.Children.Add(U.Small("Selbst machen")); s.Children.Add(mine);
                foreach (var g in KeyTools.Actions.GroupBy(a => a[2]))
                {
                    var w = new WrapPanel(); foreach (var a in g) { string id = a[0]; w.Children.Add(U.Chip(a[1], d.Value == id, () => { d.Value = id; if (KeyTools.Problem(d.Key, d.Mods) == null) SaveDraft(); else Go("Tasten"); })); }
                    s.Children.Add(U.Small(g.Key)); s.Children.Add(w);
                }
            }
            else
            {
                var note = U.Hint(""); note.Margin = new Thickness(4, 9, 0, 0); Button save = null, tryIt = null; Action look = () => { save.IsEnabled = KeyTools.Problem(d.Key, d.Mods) == null && !KeyTools.Empty(d) && grab == ""; tryIt.IsEnabled = !KeyTools.Empty(d) && grab == ""; };
                save = U.Btn("Speichern", SaveDraft, true);
                tryIt = U.Btn("Ausprobieren", () =>
                {
                    if (later != null) later.Stop(); int left = 3; var run = d.Copy(); note.Text = "Startet in 3 Sekunden. Klick solange dahin, wo es landen soll."; later = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                    later.Tick += (o, e) => { if (--left > 0) { note.Text = "Startet in " + left + (left == 1 ? " Sekunde." : " Sekunden.") + " Klick solange dahin, wo es landen soll."; return; } ((DispatcherTimer)o).Stop(); note.Text = "Läuft."; if (run.Repeat < 1) run.Repeat = 3; app.Run(run); }; later.Start();
                });
                onTick = look; s.Children.Add(Space0(KindBox(d))); s.Children.Add(Space0(U.Wrap(save, tryIt, U.Btn("Etwas anderes", () => { StopGrab(); d.Kind = "aktion"; d.Value = ""; Go("Tasten"); }), note))); look();
            }
            var mods = new WrapPanel(); foreach (var m in KeyTools.ModNames) { int b = int.Parse(m[0]); mods.Children.Add(U.Chip(m[1], (d.Mods & b) != 0, () => { d.Mods ^= b; Go("Tasten"); })); }
            s.Children.Add(U.Small("Nur zusammen mit (kannst du weglassen)")); s.Children.Add(mods);
            var end = U.Wrap(U.Btn("Abbrechen", leave)); if (old != null) end.Children.Add(U.Btn("Belegung löschen", () => { StopGrab(); draft = null; Change(cfg.Rules.Where(z => z != old).ToList(), KeyTools.Trigger(old) + " ist wieder normal."); })); s.Children.Add(Space0(end)); return s;
        }
        static FrameworkElement Gap2(FrameworkElement e) { e.Margin = new Thickness(0, 2, 0, 8); return e; }
        static Border Warn(string s) { var t = U.Txt(s, 14, "Text", false); return new Border { Child = t, Background = U.Brush("#3B2E14"), CornerRadius = new CornerRadius(5), Padding = new Thickness(14, 9, 14, 10), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 720 }; }

        FrameworkElement KindBox(KeyRule d)
        {
            if (d.Kind == "makro") return MacroBox(d);
            if (d.Kind == "tasten") return U.Stack(ComboField("ziel", d.Value, c => d.Value = c), U.Hint("Klick auf Aufnehmen und drück die Tasten zusammen, zum Beispiel Ctrl + C."));
            bool text = d.Kind == "text"; var box = new TextBox { Text = d.Value, Width = 520, HorizontalAlignment = HorizontalAlignment.Left, AcceptsReturn = text, TextWrapping = TextWrapping.Wrap, MinHeight = text ? 74 : 0 }; box.TextChanged += (o, e) => d.Value = box.Text; if (text) return U.Stack(box, Hinted("Schreib hier keine Passwörter rein. Der Text liegt lesbar in den Einstellungen."));
            box.Margin = new Thickness(0, 0, 8, 8); return U.Stack(U.Wrap(box, U.Btn("Datei wählen", () => { var f = new Microsoft.Win32.OpenFileDialog { Title = "Was soll die Taste öffnen?", Filter = "Alles|*.*", DereferenceLinks = false }; if (f.ShowDialog(this) == true) { d.Value = f.FileName; Go("Tasten"); } })), U.Hint("Programm, Ordner oder Webseite, zum Beispiel https://www.twitch.tv"));
        }

        // ---------- Makro ----------
        FrameworkElement MacroBox(KeyRule d)
        {
            if (grab == "makro")
            {
                var stop = U.Btn("Fertig", () => { string more = recorder.Finish(); d.Value = (d.Value + " " + more).Trim(); bit = -1; StopGrab(); Go("Tasten"); }, true); stop.Background = U.Res("Rot"); var live = U.Txt("", 15, "Text", false); live.MaxWidth = 820; live.HorizontalAlignment = HorizontalAlignment.Left; var before = onTick; var rec = recorder;
                onTick = () => { if (before != null) before(); var keys = rec.Steps.Where(z => z.Down).Select(z => KeyTools.KeyOf(z.Scan)).ToList(); string t = keys.Count == 0 ? "Aufnahme läuft. Drück jetzt deine Tasten." : (keys.Count > 30 ? "…  " : "") + string.Join("   ", keys.Skip(Math.Max(0, keys.Count - 30))); if (live.Text != t) live.Text = t; }; onTick(); return U.Stack(AtLeft(stop), live);
            }
            var bits = KeyTools.Bits(d.Value); if (bit >= bits.Count) bit = -1; Action put = () => { d.Value = KeyTools.Join(bits); Go("Tasten"); };
            Action<bool> record = fresh => { if (fresh) d.Value = ""; var k = new KeyRecorder(); Grab("makro", k.Take); recorder = k; Go("Tasten"); };
            // Neues kommt hinter den gewaehlten Schritt, sonst ans Ende
            Action<Bit> add = b => { int at = bit < 0 ? bits.Count : bit + 1; bits.Insert(at, b); bit = at; put(); };
            var bar = U.Wrap(U.Btn(bits.Count == 0 ? "Aufnehmen" : "Weiter aufnehmen", () => record(false), bits.Count == 0));
            bar.Children.Add(U.Btn(grab == "bit" ? "Drück jetzt …" : "+ Taste", () => { if (grab == "bit") { StopGrab(); Go("Tasten"); return; } GrabCombo("bit", c => { int at = bit < 0 ? bits.Count : bit + 1; var l = KeyTools.Bits(KeyTools.Write(KeyPlayer.Press(c))); if (l.Count > 0 && at > 0) l[0].Wait = 50; bits.InsertRange(at, l); bit = -1; d.Value = KeyTools.Join(bits); }); }, grab == "bit"));
            bar.Children.Add(U.Btn("+ Mausklick", () => add(new Bit { Scan = "M1", Wait = 50, Hold = 30 }))); bar.Children.Add(U.Btn("+ Text", () => add(new Bit { Scan = KeyTools.TextStep("Hallo"), Kind = 3, Wait = 50 }))); bar.Children.Add(U.Btn("+ Pause", () => add(new Bit { Scan = "P", Kind = 3, Wait = 500 })));
            if (bits.Count > 0) bar.Children.Add(U.Btn("Alles leeren", () => { d.Value = ""; bit = -1; Go("Tasten"); }));
            var st = U.Stack(bar);
            if (bits.Count == 0)
            {
                st.Children.Add(U.Hint("Klick auf Aufnehmen und drück deine Tasten nacheinander. Danach kannst du jeden Schritt ändern.")); var demo = new WrapPanel();
                foreach (var t in new[] { new[] { "Alles kopieren", "+1D:0 +1E:30 -1E:30 +2E:80 -2E:30 -1D:20" }, new[] { "Doppelklick", "+M1:0 -M1:30 +M1:60 -M1:30" }, new[] { "Text und Enter", "+" + KeyTools.TextStep("gg wp") + ":0 +1C:50 -1C:30" } }) { var q = t; demo.Children.Add(U.Btn(q[0], () => { d.Value = q[1]; Go("Tasten"); })); }
                st.Children.Add(U.Small("Oder fang mit einer Vorlage an")); st.Children.Add(demo); return st;
            }
            var line = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            for (int i = 0; i < bits.Count && i < 120; i++)
            {
                int at = i; var b = bits[i]; if (i > 0 && b.Wait >= 20 && b.Scan != "P" && !d.Fast) { var w = U.Hint((d.Gap > 0 ? d.Gap : b.Wait) + " ms"); w.VerticalAlignment = VerticalAlignment.Center; w.Margin = new Thickness(0, 0, 8, 8); line.Children.Add(w); }
                line.Children.Add(U.Chip(KeyTools.Label(b), i == bit, () => { bit = bit == at ? -1 : at; Go("Tasten"); }));
            }
            st.Children.Add(line); if (bit >= 0) st.Children.Add(BitBox(bits, put)); else st.Children.Add(U.Hint("Klick auf einen Schritt, um ihn zu ändern, zu verschieben oder zu löschen."));
            var rep = new WrapPanel(); foreach (int c in new[] { 1, 3, 10, -1, 0 }) { int cc = c; rep.Children.Add(U.Chip(c == 0 ? "Bis ich nochmal drücke" : c < 0 ? "Solange ich halte" : c + " mal", d.Repeat == c, () => { d.Repeat = cc; Go("Tasten"); })); }
            st.Children.Add(U.Small("Wie oft?")); st.Children.Add(rep); if (d.Repeat < 1) st.Children.Add(U.Hint("Esc hält jedes Makro sofort an."));
            var pace = U.Wrap(U.Chip("Wie aufgenommen", !d.Fast && d.Gap == 0, () => { d.Fast = false; d.Gap = 0; Go("Tasten"); }), U.Chip("So schnell es geht", d.Fast, () => { d.Fast = true; d.Gap = 0; Go("Tasten"); }), U.Chip("Immer gleich", d.Gap > 0, () => { d.Fast = false; d.Gap = 50; Go("Tasten"); }));
            if (d.Gap > 0) pace.Children.Add(Number(d.Gap, 5, 10000, v => { d.Gap = v; Go("Tasten"); })); st.Children.Add(U.Small("Wie schnell?")); st.Children.Add(pace);
            st.Children.Add(U.Hint("Eine Runde dauert etwa " + (KeyTools.Length(d) / 1000.0).ToString("0.0") + " Sekunden."));
            var name = new TextBox { Text = d.Name ?? "", MaxLength = 30, Width = 260, HorizontalAlignment = HorizontalAlignment.Left }; name.TextChanged += (o, e) => d.Name = name.Text.Trim(); st.Children.Add(U.Small("Name (kannst du weglassen)")); st.Children.Add(name); return st;
        }
        FrameworkElement BitBox(List<Bit> bits, Action put)
        {
            var b = bits[bit]; var rows = new List<UIElement>();
            if (b.Scan[0] == 'M' && b.Kind == 0 || b.Scan == "WU" || b.Scan == "WD") { var w = new WrapPanel(); foreach (var m in new[] { "M1", "M2", "M3", "WU", "WD" }) { string id = m; w.Children.Add(U.Chip(KeyTools.KeyOf(m), b.Scan == m, () => { b.Scan = id; b.Kind = id[0] == 'W' ? 3 : 0; if (b.Kind == 0 && b.Hold == 0) b.Hold = 30; put(); })); } rows.Add(U.Row("Was?", "", Tight(w))); }
            if (b.Scan[0] == 'T') { var t = new TextBox { Text = KeyTools.TextOf(b.Scan), Width = 360, MaxLength = 300 }; t.LostFocus += (o, e) => { if (t.Text == "" || t.Text == KeyTools.TextOf(b.Scan)) return; b.Scan = KeyTools.TextStep(t.Text); put(); }; t.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Enter) System.Windows.Input.Keyboard.ClearFocus(); }; rows.Add(U.Row("Welcher Text?", "", t)); }
            rows.Add(U.Row(b.Scan == "P" ? "Wie lange?" : "Pause davor", "", Number(b.Wait, 0, 10000, v => { b.Wait = v; put(); }))); if (b.Kind == 0) rows.Add(U.Row("Gedrückt halten", "", Number(b.Hold, 0, 10000, v => { b.Hold = v; put(); })));
            var left = U.Btn("Nach vorne", () => { var x = bits[bit]; bits.RemoveAt(bit); bits.Insert(--bit, x); put(); }); left.IsEnabled = KeyTools.CanMove(bits, bit, -1); var right = U.Btn("Nach hinten", () => { var x = bits[bit]; bits.RemoveAt(bit); bits.Insert(++bit, x); put(); }); right.IsEnabled = KeyTools.CanMove(bits, bit, 1);
            rows.Add(U.Row("Dieser Schritt", "", left, right, U.Btn("Doppelt", () => { bits.Insert(bit + 1, b.Copy()); bit++; put(); }), U.Btn("Löschen", () => { KeyTools.Drop(bits, bit); bit = -1; put(); }))); if (b.Kind == 1 || b.Kind == 2) ((Button)((StackPanel)((Grid)((Border)rows[rows.Count - 1]).Child).Children[1]).Children[2]).IsEnabled = false;
            var p = U.Panel(rows.ToArray()); p.MaxWidth = 720; p.HorizontalAlignment = HorizontalAlignment.Left; p.MinWidth = 620; return p;
        }
        // Zahl in Millisekunden mit Minus und Plus
        static FrameworkElement Number(int value, int min, int max, Action<int> set)
        {
            Action<int> to = v => set(Math.Max(min, Math.Min(max, v))); var box = new TextBox { Text = value.ToString(), Width = 66, MaxLength = 5, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) }; int step = value >= 500 ? 100 : 10;
            Action take = () => { int v; if (int.TryParse(box.Text, out v)) { if (v != value) to(v); } else box.Text = value.ToString(); }; box.LostFocus += (o, e) => take(); box.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Enter) System.Windows.Input.Keyboard.ClearFocus(); };
            var less = U.Btn("−", () => to(value - step)); var more = U.Btn("+", () => to(value + step)); var ms = U.Hint("ms"); ms.VerticalAlignment = VerticalAlignment.Center; ms.Margin = new Thickness(0, 0, 8, 0); less.Margin = more.Margin = new Thickness(0, 0, 8, 0); var w = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) }; foreach (var x in new UIElement[] { less, box, ms, more }) w.Children.Add(x); return w;
        }
        static FrameworkElement Hinted(string s) { var t = U.Hint(s); t.Margin = new Thickness(0, 7, 0, 0); return t; }
        WrapPanel ComboField(string what, string value, Action<string> set)
        {
            var cap = value == "" ? (FrameworkElement)U.Txt("Noch nichts", 15, "Leise", false) : U.Caps(KeyTools.Combo(value)); cap.VerticalAlignment = VerticalAlignment.Center; cap.Margin = new Thickness(0, 0, 14, 8);
            return U.Wrap(cap, U.Btn(grab == what ? "Drück jetzt …" : value == "" ? "Aufnehmen" : "Neu aufnehmen", () => { if (grab == what) { StopGrab(); Go(Page); } else GrabCombo(what, set); }, grab == what));
        }

        // ---------- Rad ----------
        StackPanel WheelPage()
        {
            // Funktion waehlen schaltet das Rad gleich in den passenden Modus
            var fns = new WrapPanel(); foreach (var f in App.WheelFns) { string id = f[0]; fns.Children.Add(U.Chip(f[1], cfg.WheelFn == id, () => { cfg.WheelFn = id; app.Save(); app.SyncWheel(); Go("Rad"); })); }
            int at = app.WheelNow == "" ? -1 : cfg.WheelMode; onTick = () => { if ((app.WheelNow == "" ? -1 : cfg.WheelMode) != at) Go("Rad"); };
            string name = App.WheelFns.First(f => f[0] == cfg.WheelFn || string.IsNullOrEmpty(cfg.WheelFn) && f[0] == "scroll")[1], hint = App.WheelHint(at, name);
            var tell = new Dictionary<string, string> { {"scroll","Das Rad scrollt ganz normal."}, {"zoom","Macht Webseiten, Bilder und Dokumente größer und kleiner, so wie Ctrl + Mausrad. Auf dem Desktop oder in Spielen passiert nichts."}, {"seite","Schiebt breite Tabellen und Videoschnitte nach links und rechts."}, {"tabs","Springt im Browser von Tab zu Tab, der Reihe nach. Der Browser muss dafür vorne sein."}, {"undo","Runter macht rückgängig, hoch stellt es wieder her."}, {"licht","Wechselt durch die Lichter aus deinem Profil."}, {"eigene","Nimm für hoch und runter eine eigene Taste oder Kombi auf."}, {"spotify","Steuert nur Spotify. Spiele, Discord und Browser bleiben gleich laut."} };
            var s = U.Stack(U.Head("Rad"), U.Sub("Such dir aus, was das Rad machen soll."), fns, Hinted(tell.ContainsKey(cfg.WheelFn ?? "") ? tell[cfg.WheelFn] : tell["scroll"])); if (hint != "") s.Children.Add(Warn(hint));
            if (cfg.WheelFn == "spotify")
            {
                Func<string, string, string, Action<string>, Border> tap = (title, info, now, set) => { var w = new WrapPanel { MaxWidth = 760 }; foreach (var a in App.TapActs) { string id = a[0]; var c = U.Chip(a[1], (now ?? "") == id, () => { set(id); app.Save(); Go("Rad"); }); c.FontSize = 13; c.Padding = new Thickness(10, 5, 10, 5); c.Margin = new Thickness(6, 3, 0, 3); w.Children.Add(c); } return U.Row(title, info, w); };
                s.Children.Add(Space0(U.Panel(U.Row("Drehen", "Spotify lauter und leiser, ohne die App nach vorne zu holen."),
                    tap("Einmal drücken", "", cfg.TapOne, v => cfg.TapOne = v), tap("Zweimal drücken", "", cfg.TapTwo, v => cfg.TapTwo = v), tap("Dreimal drücken", "", cfg.TapThree, v => cfg.TapThree = v), tap("Gedrückt halten", "Eine halbe Sekunde. Auf / zu: holt Spotify nach vorne, nochmal halten minimiert es.", cfg.TapHold, v => cfg.TapHold = v),
                    U.Row("Alles wie am Anfang", "Nächster Song, letzter Song, Pause, Spotify auf / zu.", U.Btn("Zurücksetzen", () => { cfg.TapReset(); app.Save(); Go("Rad"); })),
                    U.Row("Auch in Spielen", "Dann scrollt das Rad im Spiel nicht, sondern steuert Spotify.", U.Switch(cfg.WheelGame, v => { cfg.WheelGame = v; app.Save(); app.SyncWheel(); })))));
            }
            if (cfg.WheelFn == "eigene") s.Children.Add(Space0(U.Panel(U.Row("Hoch drehen", "", ComboField("hoch", cfg.WheelA, c => { cfg.WheelA = c; app.Save(); app.SyncWheel(); })), U.Row("Runter drehen", "", ComboField("runter", cfg.WheelB, c => { cfg.WheelB = c; app.Save(); app.SyncWheel(); })))));
            s.Children.Add(Hinted((at == 3 ? "Das Rad steht richtig. " : "") + "Der Knopf neben dem Rad wechselt zwischen Lautstärke, Musik, Helligkeit und " + name + "."));
            s.Children.Add(Space0(U.Panel(U.Row("Rad darf das Licht heller und dunkler machen", "Im Modus Helligkeit.", U.Switch(cfg.WheelLight, v => { cfg.WheelLight = v; app.Save(); })),
                U.Row("Drehrichtung", "Gilt für Helligkeit und deine eigene Funktion.", U.Btn("Tauschen", () => { cfg.WheelUp = cfg.WheelUp == 4 ? 1 : 4; app.Save(); }))))); return s;
        }

        public void PickBit(int i) { bit = i; Go("Tasten"); } public void ToAt(double y) { foreach (var v in scrolls) v.Value.ScrollToVerticalOffset(y); }     // Selbsttest
        public void ToEnd() { foreach (var v in scrolls) v.Value.ScrollToEnd(); }     // Selbsttest
        // ---------- Firmware ----------
        FrameworkElement FirmwareRow()
        {
            string t = cfg.FwOwn == "" ? "Noch nicht geprüft." : app.FwWaiting ? "Update da: " + cfg.FwNew + ". Du hast " + cfg.FwOwn + "." : cfg.FwNew == "" ? "Du hast " + cfg.FwOwn + "." : "Du hast " + cfg.FwOwn + ", das ist aktuell.";
            if (app.FwNote != "") t += " " + app.FwNote; Button b = null; b = U.Btn("Jetzt prüfen", () => { b.IsEnabled = false; b.Content = "Prüft …"; app.CheckFirmware(() => { if (Page == "Einstellungen") Go("Einstellungen"); }); });
            var side = new List<UIElement>(); if (app.FwWaiting) side.Add(U.Btn("Update-Seite öffnen", () => App.Open(Firmware.Page), true)); side.Add(b); side.Add(U.Switch(cfg.FwOn, v => { cfg.FwOn = v; app.Save(); }));
            return U.Row("Bei neuer Firmware Bescheid sagen", t + " HEX fragt einmal pro Woche bei ASUS nach.", side.ToArray());
        }

        // ---------- Speed Tap ----------
        Border TapPanel()
        {
            string state = cfg.Tap == 1 ? "an" : cfg.Tap == 0 ? "aus" : "noch unklar"; int shown = cfg.Tap; onTick = () => { if (cfg.Tap != shown) Go("Spiele"); };
            var look = new WrapPanel(); Action<string, bool, bool> way = (t, on, flash) => look.Children.Add(U.Chip(t, cfg.TapOn == on && (on || cfg.TapFlash == flash), () => { cfg.TapOn = on; cfg.TapFlash = flash; app.Save(); en.Nudge(); Go("Spiele"); })); way("Dauerhaft", true, true); way("Nur kurz beim Umschalten", false, true); way("Gar nicht", false, false);
            var color = new List<UIElement>(); color.Add(Tight(look)); if (cfg.TapOn || cfg.TapFlash) color.Add(U.Picker(cfg.TapColor, 28, c => cfg.TapColor = c, () => { app.Save(); Go("Spiele"); }));
            return U.Panel(U.KeyRow(U.Cap("A  D", cfg.Tap == 1 ? cfg.TapColor : null), "Speed Tap ist " + state, app.TapFailed ? "Umschalten hat nicht geklappt. Probier Fn + Caps." : "Hältst du A und drückst D dazu, zählt nur die neuere Taste. Geht auch mit Fn + Caps.", U.Switch(cfg.Tap == 1, v => app.WriteTap(v, () => { if (Page == "Spiele") Go("Spiele"); }))),
                U.Row("A und D färben", "", color.ToArray()),
                U.Row("In CS2 immer ausschalten", "Dort ist Speed Tap verboten und du kannst aus dem Match fliegen.", U.Switch(cfg.TapSafe, v => { cfg.TapSafe = v; app.Save(); })));
        }

        // ---------- Licht ohne HEX ----------
        string storeSaid = "";
        FrameworkElement StoreRow()
        {
            var fx = new WrapPanel(); foreach (var f in new[] { "Fest", "Atmen", "Farbwechsel", "Regenbogen" }) { string id = f; fx.Children.Add(U.Chip(f, cfg.StoreFx == f, () => { cfg.StoreFx = id; storeSaid = ""; app.Save(); Go("Einstellungen"); })); }
            bool color = cfg.StoreFx == "Fest" || cfg.StoreFx == "Atmen"; var pick = new List<UIElement> { Tight(fx) }; if (color) pick.Add(U.Picker(cfg.StoreColor, 28, c => cfg.StoreColor = c, () => { storeSaid = ""; app.Save(); Go("Einstellungen"); }));
            Action<bool, bool> done = (keep, ok) => { storeSaid = !ok ? "Die Tastatur hat nicht geantwortet. Probier es nochmal." : keep ? "Gespeichert." : ""; if (Page == "Einstellungen") Go("Einstellungen"); };
            string have = (cfg.Stored ?? "") == "" ? "Noch nichts von dir gespeichert." : "Gespeichert ist: " + cfg.Stored.Split('|')[0] + "."; if (storeSaid != "") have = storeSaid + (storeSaid == "Gespeichert." ? " Bleibt drin, auch ohne Strom." : "");
            return U.Panel(U.Row("Welches Licht?", "", pick.ToArray()), U.Row("In die Tastatur schreiben", have, U.Btn("Kurz ansehen", () => app.StoreLight(false, ok => done(false, ok))), U.Btn("Speichern", () => app.StoreLight(true, ok => done(true, ok)), true)));
        }
    }
}
