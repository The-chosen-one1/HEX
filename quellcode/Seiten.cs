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
        KeyRule draft; bool draftNew; string grab = ""; KeyRecorder recorder; DispatcherTimer later;
        public void EditRule(KeyRule r, bool isNew) { draft = r; draftNew = isNew; Go("Tasten"); }
        void StopGrab() { grab = ""; recorder = null; if (app.Recording != null) { app.Recording = null; app.ApplyRules(); } }
        // Solange hier aufgenommen wird, loesen eigene Tasten nichts aus
        void Grab(string what, Action<string, bool> take) { grab = what; app.Recording = take; app.ApplyRules(); Go(Page); }
        void GrabCombo(string what, Action<string> done)
        {
            var rec = new KeyRecorder(); Grab(what, (scan, isDown) => { rec.Take(scan, isDown); if (rec.Quiet && rec.Steps.Count > 0) { string c = rec.Combo(); StopGrab(); if (c != "") done(c); Go(Page); } });
        }
        void PickKey(int k) { if (draft == null) return; draft.Key = Layout.Keys[k].Id; en.ShowKeys(new[] { draft.Key }, 2.5); if (grab == "taste") StopGrab(); }

        StackPanel KeysPage()
        {
            if (draft != null) return EditPage();
            var rows = new List<UIElement>();
            foreach (var x in cfg.Rules)
            {
                var r = x; string info = r.Mods != 0 ? KeyTools.Trigger(r) : ""; if (app.Refused.Contains(r.Id)) info = (info == "" ? "" : info + "  ·  ") + "Geht gerade nicht, ein anderes Programm benutzt diese Taste schon.";
                rows.Add(U.KeyRow(U.Cap(KeyTools.Name(r.Key)), KeyTools.Describe(r), info, U.Btn("Ändern", () => EditRule(r.Copy(), false)), U.Btn("Löschen", () => { cfg.Rules = cfg.Rules.Where(z => z != r).ToList(); RulesChanged(); }), U.Switch(r.On, v => { r.On = v; app.Save(); app.ApplyRules(); })));
            }
            var quick = new WrapPanel();
            foreach (var q in new[] { new[] { "Ins", "aktion", "shot" }, new[] { "PgUp", "aktion", "play" }, new[] { "PgDn", "aktion", "mic" }, new[] { "F12", "start", "https://www.youtube.com" } })
            {
                var z = q; if (cfg.Rules.Any(r => r.Key == z[0] && r.Mods == 0)) continue; var rule = new KeyRule { Key = z[0], Kind = z[1], Value = z[2] };
                quick.Children.Add(U.Btn(KeyTools.Name(z[0]) + ":  " + (z[1] == "start" ? "YouTube öffnen" : KeyTools.Describe(rule)), () => { cfg.Rules = cfg.Rules.Concat(new[] { rule }).ToList(); RulesChanged(); }));
            }
            var add = U.Btn("Taste belegen", () => EditRule(new KeyRule(), true), true); var s = U.Stack(U.Head("Tasten"), U.Sub("Gib Tasten eine neue Aufgabe: andere Tasten drücken, Text schreiben, etwas öffnen oder ein Makro abspielen."), AtLeft(add));
            if (rows.Count > 0) { var p = U.Panel(rows.ToArray()); p.Margin = new Thickness(0, 10, 0, 12); s.Children.Add(p); }
            if (quick.Children.Count > 0) { s.Children.Add(U.Small("Vorschläge zum Anklicken")); s.Children.Add(quick); }
            s.Children.Add(U.Small("Beim Zocken")); s.Children.Add(U.Panel(
                U.Row("Im Spiel ausschalten", "Empfohlen. Manche Spiele werten Makros als Schummeln und sperren dafür. Gilt auch für die eigene Rad-Funktion.", U.Switch(cfg.KeysPause, v => { cfg.KeysPause = v; app.Save(); app.ApplyRules(); }))));
            return s;
        }
        void RulesChanged() { app.Save(); app.ApplyRules(); Go("Tasten"); }
        static FrameworkElement AtLeft(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }

        StackPanel EditPage()
        {
            var d = draft; string bad = KeyTools.Problem(d.Key, d.Mods); var clash = cfg.Rules.FirstOrDefault(r => r.Id != d.Id && r.Key == d.Key && r.Mods == d.Mods);
            var mods = new WrapPanel(); foreach (var m in KeyTools.ModNames) { int bit = int.Parse(m[0]); mods.Children.Add(U.Chip(m[1], (d.Mods & bit) != 0, () => { d.Mods ^= bit; Go("Tasten"); })); }
            var cap = d.Key == "" ? (FrameworkElement)U.Txt("Noch keine", 15, "Leise", false) : U.Caps(KeyTools.Trigger(d)); cap.VerticalAlignment = VerticalAlignment.Center; cap.Margin = new Thickness(0, 0, 14, 8);
            var press = U.Btn(grab == "taste" ? "Drück jetzt die Taste …" : "Taste drücken", () => { if (grab == "taste") { StopGrab(); Go("Tasten"); } else Grab("taste", (scan, isDown) => { int k; if (isDown && Layout.ByScan.TryGetValue(scan, out k) && !KeyTools.IsMod(Layout.Keys[k].Id)) { PickKey(k); StopGrab(); Go("Tasten"); } }); }, grab == "taste");
            var s = U.Stack(U.Head(draftNew ? "Taste belegen" : "Belegung ändern"), U.Small("1. Welche Taste?"), Gap2(U.Hint("Klick sie oben auf dem Bild an oder drück sie.")), U.Wrap(cap, press), Gap2(U.Hint("Nur zusammen mit (kannst du weglassen):")), mods);
            if (d.Key != "" && bad != null) s.Children.Add(Warn(bad)); else if (clash != null && d.Key != "") s.Children.Add(Warn("Diese Taste hast du schon belegt. Beim Speichern wird die alte Belegung ersetzt."));

            s.Children.Add(U.Small("2. Was soll sie machen?")); var kinds = new WrapPanel();
            foreach (var k in new[] { new[] { "aktion", "Aktion" }, new[] { "tasten", "Tasten drücken" }, new[] { "text", "Text schreiben" }, new[] { "start", "Etwas öffnen" }, new[] { "makro", "Makro" } }) { string id = k[0]; kinds.Children.Add(U.Chip(k[1], d.Kind == id, () => { if (d.Kind == id) return; StopGrab(); d.Kind = id; d.Value = ""; Go("Tasten"); })); }
            s.Children.Add(kinds); s.Children.Add(Space0(KindBox(d)));

            var note = U.Hint(""); note.Margin = new Thickness(4, 9, 0, 0); Button save = null, tryIt = null; Action look = () => { save.IsEnabled = KeyTools.Problem(d.Key, d.Mods) == null && !KeyTools.Empty(d) && grab == ""; tryIt.IsEnabled = !KeyTools.Empty(d) && grab == ""; };
            save = U.Btn("Speichern", () =>
            {
                StopGrab(); var l = cfg.Rules.Where(r => !(r.Id != d.Id && r.Key == d.Key && r.Mods == d.Mods)).ToList(); int at = l.FindIndex(r => r.Id == d.Id); if (at >= 0) l[at] = d; else l.Add(d);
                cfg.Rules = l; draft = null; RulesChanged();
            }, true);
            tryIt = U.Btn("Ausprobieren", () =>
            {
                if (later != null) later.Stop(); int left = 3; var run = d.Copy(); note.Text = "Startet in 3 Sekunden. Klick solange dahin, wo es landen soll."; later = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                later.Tick += (o, e) => { if (--left > 0) { note.Text = "Startet in " + left + (left == 1 ? " Sekunde." : " Sekunden.") + " Klick solange dahin, wo es landen soll."; return; } ((DispatcherTimer)o).Stop(); note.Text = "Läuft."; if (run.Repeat == 0) run.Repeat = 3; app.Run(run); }; later.Start();
            });
            s.Children.Add(Space0(U.Wrap(save, tryIt, U.Btn("Abbrechen", () => { StopGrab(); draft = null; Go("Tasten"); }), note))); onTick = look; look(); return s;
        }
        static FrameworkElement Gap2(FrameworkElement e) { e.Margin = new Thickness(0, 2, 0, 8); return e; }
        static Border Warn(string s) { var t = U.Txt(s, 14, "Text", false); return new Border { Child = t, Background = U.Brush("#3B2E14"), CornerRadius = new CornerRadius(5), Padding = new Thickness(14, 9, 14, 10), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 720 }; }

        FrameworkElement KindBox(KeyRule d)
        {
            if (d.Kind == "aktion") { var w = new WrapPanel(); foreach (var a in KeyTools.Actions) { string id = a[0]; w.Children.Add(U.Chip(a[1], d.Value == id, () => { d.Value = id; Go("Tasten"); })); } return w; }
            if (d.Kind == "tasten") return U.Stack(ComboField("ziel", d.Value, c => d.Value = c), U.Hint("Zum Beispiel Ctrl + C. Halt alle Tasten zusammen und lass dann los."));
            if (d.Kind == "text" || d.Kind == "start")
            {
                bool text = d.Kind == "text"; var box = new TextBox { Text = d.Value, Width = 520, HorizontalAlignment = HorizontalAlignment.Left, AcceptsReturn = text, TextWrapping = TextWrapping.Wrap, MinHeight = text ? 74 : 0 }; box.TextChanged += (o, e) => d.Value = box.Text; if (text) return U.Stack(box, Hinted("Schreib hier keine Passwörter rein. Der Text liegt lesbar in den Einstellungen."));
                box.Margin = new Thickness(0, 0, 8, 8); return U.Stack(U.Wrap(box, U.Btn("Datei wählen", () => { var f = new Microsoft.Win32.OpenFileDialog { Title = "Was soll die Taste öffnen?", Filter = "Alles|*.*", DereferenceLinks = false }; if (f.ShowDialog(this) == true) { d.Value = f.FileName; Go("Tasten"); } })), U.Hint("Programm, Ordner oder Webseite, zum Beispiel https://www.twitch.tv"));
            }
            bool live = grab == "makro"; int n = KeyTools.Read(d.Value).Count(z => z.Down); var show = U.Txt("", 14, "Text", false); show.MaxWidth = 720; show.HorizontalAlignment = HorizontalAlignment.Left;
            show.Text = live ? "Aufnahme läuft. Drück jetzt deine Tasten in Ruhe nacheinander." : n == 0 ? "Noch nichts aufgenommen." : string.Join("  ", KeyTools.Read(d.Value).Where(z => z.Down).Take(40).Select(z => KeyTools.KeyOf(z.Scan))) + (n > 40 ? "  …" : "");
            var rec = U.Btn(live ? "Fertig" : n == 0 ? "Aufnahme starten" : "Neu aufnehmen", () =>
            {
                if (live) { d.Value = recorder.Finish(); StopGrab(); Go("Tasten"); return; }
                var k = new KeyRecorder(); recorder = k; var h = k; Grab("makro", (scan, isDown) => { h.Take(scan, isDown); }); recorder = k;
            }, true);
            if (live) rec.Background = U.Res("Rot");
            var rep = new WrapPanel(); foreach (int c in new[] { 1, 3, 10, 0 }) { int cc = c; rep.Children.Add(U.Chip(c == 0 ? "Bis ich nochmal drücke" : c + " mal", d.Repeat == c, () => { d.Repeat = cc; Go("Tasten"); })); }
            var pace = U.Wrap(U.Chip("Wie aufgenommen", !d.Fast, () => { d.Fast = false; Go("Tasten"); }), U.Chip("Schnell", d.Fast, () => { d.Fast = true; Go("Tasten"); }));
            var st = U.Stack(AtLeft(rec), show); if (!live && n > 0) { st.Children.Add(U.Small("Wie oft?")); st.Children.Add(rep); st.Children.Add(U.Small("Wie schnell?")); st.Children.Add(pace); } return st;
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
            var fns = new WrapPanel(); foreach (var f in App.WheelFns) { string id = f[0]; fns.Children.Add(U.Chip(f[1], cfg.WheelFn == id, () => { cfg.WheelFn = id; app.Save(); app.SyncWheel(); Go("Rad"); })); }
            var now = U.Hint(""); onTick = () => { string t = app.WheelNow == "" ? "Dreh einmal am Rad, dann steht hier der Modus." : "Gerade steht das Rad auf: " + app.WheelNow; if (now.Text != t) now.Text = t; }; onTick();
            var tell = new Dictionary<string, string> { {"scroll","Das Rad scrollt ganz normal."}, {"zoom","Vergrößert und verkleinert Webseiten, Bilder und Dokumente."}, {"seite","Schiebt breite Tabellen und Videoschnitte nach links und rechts."}, {"tabs","Springt im Browser von Tab zu Tab."}, {"undo","Runter macht rückgängig, hoch stellt es wieder her."}, {"licht","Wechselt durch die Lichter aus deinem Profil."}, {"eigene","Leg selbst fest, welche Tasten beim Drehen gedrückt werden."} };
            var s = U.Stack(U.Head("Rad"), U.Sub("Mit dem Knopf neben dem Rad schaltest du durch vier Modi. Die ersten beiden macht die Tastatur selbst, die anderen beiden HEX."), now,
                U.Small("Vierter Modus: was soll das Rad machen?"), fns, Hinted(tell.ContainsKey(cfg.WheelFn ?? "") ? tell[cfg.WheelFn] : tell["scroll"]));
            if (cfg.WheelFn == "eigene") s.Children.Add(Space0(U.Panel(U.Row("Hoch drehen", "", ComboField("hoch", cfg.WheelA, c => { cfg.WheelA = c; app.Save(); app.SyncWheel(); })), U.Row("Runter drehen", "", ComboField("runter", cfg.WheelB, c => { cfg.WheelB = c; app.Save(); app.SyncWheel(); })))));
            s.Children.Add(U.Small("Alle Modi"));
            s.Children.Add(U.Panel(U.Row("1. Lautstärke", "Lauter und leiser."), U.Row("2. Musik", "Nächstes und voriges Lied."),
                U.Row("3. Helligkeit", "Macht das Licht der Tastatur heller und dunkler.", U.Switch(cfg.WheelLight, v => { cfg.WheelLight = v; app.Save(); })),
                U.Row("4. " + App.WheelFns.First(f => f[0] == cfg.WheelFn || cfg.WheelFn == null && f[0] == "scroll")[1], "Der Modus, den du oben einstellst."),
                U.Row("Drehrichtung", "Gilt für Helligkeit und den vierten Modus.", U.Btn("Tauschen", () => { cfg.WheelUp = cfg.WheelUp == 4 ? 1 : 4; app.Save(); }))));
            return s;
        }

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
            string state = cfg.Tap == 1 ? "Ist an." : cfg.Tap == 0 ? "Ist aus." : "Noch nicht gesehen."; var test = U.Hint(""); int seen = app.TapTries;
            onTick = () => { if (Page != "Spiele") return; string t = app.TapTries == seen ? "Halt A gedrückt und drück D dazu. Mach das zwei Mal." : "Getestet: Speed Tap ist " + (cfg.Tap == 1 ? "an. Nur die neuere Taste zählt." : cfg.Tap == 0 ? "aus. Beide Tasten zählen." : "noch unklar, mach es nochmal."); if (test.Text != t) test.Text = t; if (cfg.Tap != tapShown) { tapShown = cfg.Tap; Go("Spiele"); } }; tapShown = cfg.Tap;
            var line = new Border { Child = U.Stack(U.Txt("Ausprobieren", 15, "Text", true), test), Padding = new Thickness(0, 12, 0, 12), BorderBrush = U.Res("Linie"), BorderThickness = new Thickness(0, 0, 0, 1), Tag = "zeile" };
            return U.Panel(U.KeyRow(U.Cap("A  D", cfg.Tap == 1 ? cfg.TapColor : null), "Speed Tap: " + state, "Umschalten mit Fn + Caps. Drückst du A und D zusammen, zählt nur die neuere. So wechselst du sofort die Richtung."),
                line, U.Row("Auf A und D anzeigen", "Solange Speed Tap an ist, leuchten beide in dieser Farbe.", Demo("tap"), U.Picker(cfg.TapColor, 28, c => cfg.TapColor = c, () => { app.Save(); Go("Spiele"); }), U.Switch(cfg.TapOn, v => { cfg.TapOn = v; app.Save(); })),
                U.Row("Achtung bei CS2", "Dort ist Speed Tap verboten und du kannst aus dem Match fliegen. HEX warnt dich, wenn es beim Start von CS2 an ist."));
        }
        int tapShown = -2;
    }
}
