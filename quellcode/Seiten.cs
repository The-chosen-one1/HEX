// Die Seiten „Tasten“, „Makros“ und „Rad“ sowie Speed Tap und das gespeicherte Licht.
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
        KeyRule draft; string grab = "", said = "", toPage; KeyRecorder recorder; DispatcherTimer later; List<KeyRule> undo; int bit = -1;
        public void EditRule(KeyRule r) { undo = null; bit = -1; if (r.Kind == "makro") { macro = r; draft = null; Go("Makros"); } else { draft = r; Go("Tasten"); } }
        void StopGrab() { grab = ""; recorder = null; if (app.Recording != null) { app.Recording = null; app.ApplyRules(); } }
        // Solange hier aufgenommen wird, loesen eigene Tasten nichts aus
        void Grab(string what, Action<string, bool> take) { grab = what; app.Recording = take; app.ApplyRules(); Go(Page); }
        void GrabCombo(string what, Action<string> done)
        {
            var rec = new KeyRecorder(); Grab(what, (scan, isDown) => { rec.Take(scan, isDown); if (rec.Quiet && rec.Steps.Count > 0) { string c = rec.Combo(); StopGrab(); if (c != "") done(c); Go(Page); } });
        }
        void RulesChanged() { app.Save(); app.ApplyRules(); Go(Page); }
        void Change(List<KeyRule> to, string what) { undo = cfg.Rules; said = what; cfg.Rules = to; RulesChanged(); }

        // Klick auf das Bild. Tasten: belegte Taste oeffnen, sonst neu anfangen. Makros: diese Taste startet das Makro.
        public void PickKey(int k)
        {
            if (grab != "") return; string id = Layout.Keys[k].Id; en.ShowKeys(new[] { id }, 1.2);
            if (Page == "Makros") { if (macro == null) return; wanted = id; return; }
            if (draft != null && !KeyTools.Empty(draft)) { SetKey(draft, id); return; }
            undo = null; var old = cfg.Rules.FirstOrDefault(r => r.Key == id); if (old != null && old.Kind == "makro") { macro = old; bit = -1; draft = null; toPage = "Makros"; return; }
            draft = old != null ? old.Copy() : new KeyRule { Key = id }; if (old == null) draft.Mods = KeyTools.AutoMods(id); askAction = old == null;
        }
        static void SetKey(KeyRule r, string id) { r.Key = id; r.Mods = KeyTools.AutoMods(id); }
        string wanted;
        public void PickDone() { string p = toPage ?? Page; toPage = null; if (wanted != null && macro != null) Claim(macro, wanted, KeyTools.AutoMods(wanted)); wanted = null; Go(p); }
        // Eine Taste kann nur eins. Ein Makro, das vorher drauf lag, bleibt und hat dann keine Taste mehr.
        static List<KeyRule> Free(List<KeyRule> all, KeyRule keep, string key, int mods)
        {
            var l = new List<KeyRule>(); foreach (var r in all) { if (r.Id == keep.Id || r.Key != key || r.Mods != mods) { l.Add(r); continue; } if (r.Kind != "makro") continue; var c = r.Copy(); c.Key = ""; c.Mods = 0; l.Add(c); } return l;
        }
        void Claim(KeyRule m, string key, int mods)
        {
            var hit = cfg.Rules.FirstOrDefault(r => r.Id != m.Id && r.Key == key && r.Mods == mods); undo = null; if (hit != null) { undo = cfg.Rules.Select(r => r.Copy()).ToList(); said = "Ersetzt: " + KeyTools.Describe(hit); }
            m.Key = key; m.Mods = mods; cfg.Rules = Free(cfg.Rules, m, key, mods); app.Save(); app.ApplyRules();
        }
        HashSet<int> MarkedKeys()
        {
            int k; var l = Page == "Makros" ? macro == null ? new string[0] : new[] { macro.Key } : draft != null ? new[] { draft.Key } : cfg.Rules.Where(r => r.On).Select(r => r.Key); return new HashSet<int>(l.Where(x => Layout.ById.TryGetValue(x, out k)).Select(x => Layout.ById[x]));
        }
        // Ctrl, Alt, Umschalt, Win dazu
        Button ModDrop(KeyRule r, Action changed)
        {
            return M.Drop("Mit Zusatztaste", 170, () => KeyTools.ModNames.Select(m => { int b = int.Parse(m[0]); return new Opt(m[1], (r.Mods & b) != 0, () => { r.Mods ^= b; changed(); }); }));
        }
        void UndoLine(StackPanel s)
        {
            if (undo == null) return; var back = undo; var t = U.Txt(said, 14, "Text", true); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 14, 8); s.Children.Add(U.Wrap(t, U.Btn("Rückgängig", () => { undo = null; cfg.Rules = back; RulesChanged(); })));
        }
        Border GameRow()
        {
            return U.Row("Auch in Spielen", "Standard ist aus: Manche Spiele werten Makros als Schummeln und sperren dafür.", U.Switch(!cfg.KeysPause, v => { cfg.KeysPause = !v; app.Save(); app.ApplyRules(); }));
        }

        // ---------- Tasten ----------
        bool askAction; static readonly Dictionary<string, string> ActIcons = new Dictionary<string, string> { {"play","\uE768"},{"next","\uE893"},{"prev","\uE892"},{"louder","\uE995"},{"quieter","\uE993"},{"mute","\uE74F"},{"spopen","\uE8A7"},{"spplay","\uE768"},{"spnext","\uE893"},{"spprev","\uE892"},{"splouder","\uE995"},{"spquieter","\uE993"},
            {"mic","\uE720"},{"shot","\uE7A8"},{"desktop","\uE7F4"},{"lock","\uE72E"},{"tasks","\uE9D9"},{"calc","\uE8EF"},{"lightnext","\uE706"},{"lightprev","\uE706"},{"lightoff","\uE708"},{"nothing","\uE711"},{"tasten","\uE765"},{"text","\uE8D2"},{"start","\uE8A7"},{"makro","\uE7C8"} };
        static string ActIcon(KeyRule r) { string g; return ActIcons.TryGetValue(r.Kind == "aktion" ? r.Value ?? "" : r.Kind, out g) ? g : null; }

        FrameworkElement KeysPage()
        {
            if (draft != null) return EditPage();
            var s = U.Stack(Header("")); UndoLine(s); s.Children.Add(Lead("Klick oben auf eine Taste, um sie zu belegen.")); var rows = new List<UIElement>();
            foreach (var x in cfg.Rules.Where(r => r.Key != ""))
            {
                var r = x; string bad = app.Refused.Contains(r.Id) ? "!Ein anderes Programm benutzt diese Taste schon." : ""; var cap = U.Caps(KeyTools.Trigger(r)); cap.VerticalAlignment = VerticalAlignment.Center; cap.MinWidth = 200;
                rows.Add(U.KeyRow(cap, KeyTools.Describe(r), bad, M.Ghost(M.Edit, "Ändern", () => EditRule(r.Kind == "makro" ? r : r.Copy())), M.Ghost(M.Trash, "Löschen", () => Change(cfg.Rules.Where(z => z != r).ToList(), KeyTools.Trigger(r) + " ist wieder normal.")), U.Switch(r.On, v => { r.On = v; RulesChanged(); })));
            }
            if (rows.Count > 0) s.Children.Add(U.Panel(rows.ToArray())); s.Children.Add(U.Panel(GameRow())); return s;
        }
        static TextBlock Lead(string t) { var x = U.Txt(t, 15, "Leise", false); x.Margin = new Thickness(0, 2, 0, 16); return x; }
        void SaveDraft()
        {
            StopGrab(); var d = draft; var l = Free(cfg.Rules, d, d.Key, d.Mods); int at = l.FindIndex(r => r.Id == d.Id); if (at >= 0) l[at] = d; else l.Add(d); draft = null; Change(l, KeyTools.Trigger(d) + ": " + KeyTools.Describe(d));
        }
        // Alles, was eine Taste machen kann, in einem Menue
        IEnumerable<Opt> ActionList(KeyRule d)
        {
            foreach (var k in new[] { new[] { "tasten", "Tasten drücken" }, new[] { "text", "Text schreiben" }, new[] { "start", "Etwas öffnen" } }) { string id = k[0]; yield return new Opt(k[1], d.Kind == id, () => { if (d.Kind != id) d.Value = ""; d.Kind = id; Go("Tasten"); }, ActIcons[id], "Eigenes"); }
            foreach (var x in cfg.Rules.Where(r => r.Kind == "makro")) { var m = x; yield return new Opt(MacroName(m), false, () => TakeKey(m, d), ActIcons["makro"], "Eigenes"); }
            yield return new Opt("Neues Makro", false, () => { var m = NewMacro(""); TakeKey(m, d); }, M.Plus, "Eigenes");
            foreach (var a in KeyTools.Actions) { string id = a[0]; yield return new Opt(a[1], d.Kind == "aktion" && d.Value == id, () => { d.Kind = "aktion"; d.Value = id; if (KeyTools.Problem(d.Key, d.Mods) == null) SaveDraft(); else Go("Tasten"); }, ActIcons[id], a[2]); }
        }
        void TakeKey(KeyRule m, KeyRule d) { macro = m; draft = null; bit = -1; Claim(m, d.Key, d.Mods); toPage = null; var u = undo; string t = said; Go("Makros"); if (u != null) { undo = u; said = t; Go("Makros"); } }

        StackPanel EditPage()
        {
            var d = draft; string bad = KeyTools.Problem(d.Key, d.Mods); bool own = d.Kind != "aktion"; var old = cfg.Rules.FirstOrDefault(r => r.Id == d.Id); var clash = cfg.Rules.FirstOrDefault(r => r.Id != d.Id && r.Key == d.Key && r.Mods == d.Mods);
            Action leave = () => { StopGrab(); draft = null; Go("Tasten"); }; var s = U.Stack(Header(""));
            var cap = U.Caps(KeyTools.Trigger(d)); cap.VerticalAlignment = VerticalAlignment.Center; cap.Margin = new Thickness(0, 0, 16, 8); string title = own ? d.Kind == "text" ? "Text schreiben" : d.Kind == "start" ? "Etwas öffnen" : "Tasten drücken" : KeyTools.Empty(d) ? "Was soll sie machen?" : KeyTools.ActionName(d.Value);
            var what = M.Drop(title, 290, () => ActionList(d), ActIcon(d), null, !own && KeyTools.Empty(d), true); var line = U.Wrap(cap, what, ModDrop(d, () => Go("Tasten"))); if (old != null) line.Children.Add(M.Icon(M.Trash, "Belegung löschen", () => { StopGrab(); draft = null; Change(cfg.Rules.Where(z => z != old).ToList(), KeyTools.Trigger(old) + " ist wieder normal."); })); line.Children.Add(M.Icon(M.Close, "Abbrechen", leave)); s.Children.Add(line);
            if (bad != null) s.Children.Add(Warn(bad)); else if (clash != null) s.Children.Add(Warn("Ersetzt: " + KeyTools.Describe(clash)));
            if (askAction) { askAction = false; if (IsVisible) Dispatcher.BeginInvoke(new Action(() => { if (draft == d) M.Open(what); }), DispatcherPriority.Input); }
            if (!own) return s; Button save = null, tryIt = null; onTick = () => { save.IsEnabled = KeyTools.Problem(d.Key, d.Mods) == null && !KeyTools.Empty(d) && grab == ""; tryIt.IsEnabled = !KeyTools.Empty(d) && grab == ""; };
            var note = U.Hint(""); note.Margin = new Thickness(4, 9, 0, 0); save = U.Btn("Speichern", SaveDraft, true); tryIt = TryButton(d, note); s.Children.Add(Space0(KindBox(d))); s.Children.Add(Space0(U.Wrap(save, tryIt, note))); onTick(); return s;
        }
        Button TryButton(KeyRule d, TextBlock note)
        {
            return M.Icon(M.Play, "Ausprobieren. Startet nach 3 Sekunden, klick solange dahin, wo es landen soll.", () =>
            {
                if (later != null) later.Stop(); int left = 3; var run = d.Copy(); note.Text = "Startet in 3 …"; later = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                later.Tick += (o, e) => { if (--left > 0) { note.Text = "Startet in " + left + " …"; return; } ((DispatcherTimer)o).Stop(); note.Text = "Läuft"; if (run.Repeat < 1) run.Repeat = 3; app.Run(run); }; later.Start();
            });
        }
        FrameworkElement KindBox(KeyRule d)
        {
            if (d.Kind == "tasten") return ComboField("ziel", d.Value, c => d.Value = c);
            bool text = d.Kind == "text"; var box = new TextBox { Text = d.Value, Width = 520, HorizontalAlignment = HorizontalAlignment.Left, AcceptsReturn = text, TextWrapping = TextWrapping.Wrap, MinHeight = text ? 74 : 36, Margin = new Thickness(0, 0, 8, 8) }; box.TextChanged += (o, e) => d.Value = box.Text;
            if (text) return U.Wrap(box, M.Info("Schreib hier keine Passwörter rein. Der Text liegt lesbar in den Einstellungen."));
            return U.Wrap(box, M.Icon("\uE8B7", "Datei oder Programm wählen", () => { string f = FileDialog("Was soll die Taste öffnen?", "Alles|*.*"); if (f != null) { d.Value = f; Go("Tasten"); } }), M.Info("Programm, Ordner oder Webseite, zum Beispiel https://www.twitch.tv"));
        }
        string FileDialog(string title, string filter) { var f = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = filter, DereferenceLinks = filter.Contains("exe") }; return f.ShowDialog(this) == true ? f.FileName : null; }
        static FrameworkElement Gap2(FrameworkElement e) { e.Margin = new Thickness(0, 2, 0, 8); return e; }
        static Border Warn(string s) { var t = U.Txt(s, 14, "Text", false); return new Border { Child = t, Background = U.Brush("#3B2E14"), CornerRadius = new CornerRadius(5), Padding = new Thickness(14, 9, 14, 10), Margin = new Thickness(0, 6, 0, 8), HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 720 }; }

        // ---------- Makros ----------
        KeyRule macro; static readonly string[][] Samples = { new[] { "Alles kopieren", "+1D:0 +1E:30 -1E:30 +2E:80 -2E:30 -1D:20" }, new[] { "Doppelklick", "+M1:0 -M1:30 +M1:60 -M1:30" }, new[] { "Text und Enter", "+" + KeyTools.TextStep("gg wp") + ":0 +1C:50 -1C:30" } };
        static string MacroName(KeyRule r) { return string.IsNullOrEmpty(r.Name) ? "Makro" : r.Name; }
        public KeyRule NewMacro(string steps, string name = null)
        {
            if (name == null) { int n = 1; do name = "Makro " + n++; while (cfg.Rules.Any(r => r.Name == name)); } var m = new KeyRule { Kind = "makro", Value = steps, Name = name }; cfg.Rules = cfg.Rules.Concat(new[] { m }).ToList(); macro = m; bit = -1; undo = null; app.Save(); return m;
        }
        FrameworkElement MacroPage()
        {
            var all = cfg.Rules.Where(r => r.Kind == "makro").ToList(); if (macro != null) macro = all.FirstOrDefault(r => r.Id == macro.Id); if (macro == null && all.Count > 0) macro = all[0];
            Func<IEnumerable<Opt>> fresh = () => new[] { new Opt("Leeres Makro", false, () => { NewMacro(""); Go("Makros"); }, M.Plus) }.Concat(Samples.Select(q => new Opt(q[0], false, () => { NewMacro(q[1], q[0]); Go("Makros"); }, ActIcons["makro"], "Vorlagen")));
            var s = U.Stack(Header("Ein Makro macht viele Schritte mit einem Tastendruck. Alles wird sofort gespeichert.", M.Drop("Neues Makro", 170, fresh, M.Plus, null, all.Count == 0))); UndoLine(s);
            if (macro == null) { s.Children.Add(Lead("Noch kein Makro. Leg oben rechts eins an.")); return s; }
            var list = new StackPanel { Margin = new Thickness(0, 0, 22, 0) }; foreach (var x in all)
            {
                var r = x; bool on = r == macro; var name = U.Txt(MacroName(r), 14, "Text", on); if (on) macroLabel = name; name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.CharacterEllipsis; var b = U.Btn("", () => { macro = r; bit = -1; Go("Makros"); }); b.Content = U.Stack(name, U.Hint(r.Key == "" ? "Noch keine Taste" : KeyTools.Trigger(r) + (r.On ? "" : ", aus")));
                b.Background = on ? U.Res("Gewaehlt") : Brushes.Transparent; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Margin = new Thickness(0, 0, 0, 2); System.Windows.Automation.AutomationProperties.SetName(b, MacroName(r)); list.Children.Add(b);
            }
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(222) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.Children.Add(list); var edit = new Border { BorderBrush = U.Res("Linie"), BorderThickness = new Thickness(1, 0, 0, 0), Padding = new Thickness(22, 0, 0, 0), Child = MacroEdit(macro) }; Grid.SetColumn(edit, 1); g.Children.Add(edit); s.Children.Add(g); return s;
        }
        // Ein Feld verlassen heisst oft: gerade wird woanders geklickt. Dann erst nach dem Klick neu zeichnen, sonst geht er verloren.
        void Redraw(string page)
        {
            if (System.Windows.Input.Mouse.LeftButton != System.Windows.Input.MouseButtonState.Pressed) { Go(page); return; }
            System.Windows.Input.MouseButtonEventHandler up = null; up = (o, e) => { PreviewMouseLeftButtonUp -= up; Dispatcher.BeginInvoke(new Action(() => { if (Page == page && grab == "" && !M.IsOpen) Go(page); }), DispatcherPriority.Background); }; PreviewMouseLeftButtonUp += up;
        }
        TextBlock macroLabel;
        FrameworkElement MacroEdit(KeyRule d)
        {
            Action keep = () => { app.Save(); app.ApplyRules(); Redraw("Makros"); }; var name = new TextBox { Text = d.Name ?? "", MaxLength = 24, Width = 190, Height = 36, Margin = new Thickness(0, 0, 8, 8), ToolTip = "Name" }; name.LostFocus += (o, e) => { string t = name.Text.Trim(); if (t == "" || t == d.Name) return; d.Name = t; app.Save(); if (macroLabel != null) macroLabel.Text = t; }; name.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Enter) System.Windows.Input.Keyboard.ClearFocus(); };
            var note = U.Hint(""); note.Margin = new Thickness(4, 9, 8, 0); var on = U.Switch(d.On, v => { d.On = v; keep(); }); on.Margin = new Thickness(6, 0, 0, 8); on.ToolTip = "An oder aus"; var tryIt = TryButton(d, note); tryIt.IsEnabled = !KeyTools.Empty(d) && grab == "";
            var top = U.Wrap(name, tryIt, M.Icon(M.Copy, "Kopieren", () => { var c = NewMacro(d.Value, MacroName(d) + " 2"); c.Repeat = d.Repeat; c.Fast = d.Fast; c.Gap = d.Gap; keep(); }), M.Icon(M.Trash, "Löschen", () => { StopGrab(); macro = null; Change(cfg.Rules.Where(z => z != d).ToList(), "„" + MacroName(d) + "“ ist gelöscht."); }), on, note);
            var st = U.Stack(top); var clash = cfg.Rules.FirstOrDefault(r => r.Id != d.Id && r.On && d.Key != "" && r.Key == d.Key && r.Mods == d.Mods); string bad = d.Key == "" ? "Klick oben auf die Taste, die das Makro starten soll." : KeyTools.Problem(d.Key, d.Mods) ?? (clash != null ? "Auf dieser Taste liegt schon: " + KeyTools.Describe(clash) : null) ?? (app.Refused.Contains(d.Id) ? "Ein anderes Programm benutzt diese Taste schon. Nimm eine andere." : null);
            if (d.Key != "") { var cap = U.Caps(KeyTools.Trigger(d)); cap.VerticalAlignment = VerticalAlignment.Center; cap.Margin = new Thickness(0, 0, 14, 8); st.Children.Add(U.Wrap(cap, ModDrop(d, keep), Middle(M.Info("Andere Taste? Klick sie einfach oben im Bild an.")))); } if (bad != null) st.Children.Add(Warn(bad));

            if (grab == "makro")
            {
                var stop = U.Btn("Fertig", () => { string more = recorder.Finish(); d.Value = (d.Value + " " + more).Trim(); bit = -1; StopGrab(); keep(); }, true); stop.Background = U.Res("Rot"); stop.Foreground = Brushes.White; stop.HorizontalAlignment = HorizontalAlignment.Left; var live = U.Txt("", 15, "Text", false); var rec = recorder;
                onTick = () => { var keys = rec.Steps.Where(z => z.Down).Select(z => KeyTools.KeyOf(z.Scan)).ToList(); string t = keys.Count == 0 ? "Drück jetzt deine Tasten …" : (keys.Count > 30 ? "…  " : "") + string.Join("   ", keys.Skip(Math.Max(0, keys.Count - 30))); if (live.Text != t) live.Text = t; }; onTick(); st.Children.Add(Space0(stop)); st.Children.Add(live); return st;
            }
            var bits = KeyTools.Bits(d.Value); if (bit >= bits.Count) bit = -1; Action put = () => { d.Value = KeyTools.Join(bits); keep(); };
            Action<Bit> add = b => { int at = bit < 0 ? bits.Count : bit + 1; bits.Insert(at, b); bit = at; put(); };     // hinter den gewaehlten Schritt, sonst ans Ende
            Action key = () => GrabCombo("bit", c => { int at = bit < 0 ? bits.Count : bit + 1; var l = KeyTools.Bits(KeyTools.Write(KeyPlayer.Press(c))); if (l.Count > 0 && at > 0) l[0].Wait = 50; bits.InsertRange(at, l); bit = -1; d.Value = KeyTools.Join(bits); app.Save(); app.ApplyRules(); });
            var rec2 = U.Btn("", () => { var k = new KeyRecorder(); Grab("makro", k.Take); recorder = k; Go("Makros"); }, bits.Count == 0); var dot = new System.Windows.Shapes.Ellipse { Width = 11, Height = 11, Fill = U.Brush("#E5394A"), Margin = new Thickness(0, 1, 10, 0) }; var rl = new StackPanel { Orientation = Orientation.Horizontal }; rl.Children.Add(dot); rl.Children.Add(U.Txt(bits.Count == 0 ? "Aufnehmen" : "Weiter aufnehmen", 14, bits.Count == 0 ? "Grund" : "Text", bits.Count == 0)); rec2.Content = rl; rec2.Height = 36;
            var bar = U.Wrap(rec2, grab == "bit" ? U.Btn("Drück jetzt …", () => { StopGrab(); Go("Makros"); }, true) : M.Drop("Schritt", 130, () => new[] { new Opt("Taste", false, key, "\uE765"), new Opt("Mausklick", false, () => add(new Bit { Scan = "M1", Wait = 50, Hold = 30 }), "\uE962"), new Opt("Text", false, () => add(new Bit { Scan = KeyTools.TextStep("Hallo"), Kind = 3, Wait = 50 }), "\uE8D2"), new Opt("Pause", false, () => add(new Bit { Scan = "P", Kind = 3, Wait = 500 }), "\uE916") }, M.Plus));
            if (bits.Count > 0) bar.Children.Add(M.Icon("\uE75C", "Alle Schritte löschen", () => { undo = null; d.Value = ""; bit = -1; keep(); })); bar.Margin = new Thickness(0, 14, 0, 0); st.Children.Add(bar); if (bits.Count == 0) return st;

            var line = new WrapPanel { Margin = new Thickness(0, 4, 0, 2) };
            for (int i = 0; i < bits.Count && i < 120; i++)
            {
                int at = i; var b = bits[i]; if (i > 0 && b.Wait >= 20 && b.Scan != "P" && !d.Fast && d.Gap == 0) { var w = U.Hint(b.Wait + " ms"); w.VerticalAlignment = VerticalAlignment.Center; w.Margin = new Thickness(0, 0, 8, 8); line.Children.Add(w); }
                line.Children.Add(U.Chip(KeyTools.Label(b), i == bit, () => { bit = bit == at ? -1 : at; Go("Makros"); }));
            }
            st.Children.Add(line); if (bit >= 0) st.Children.Add(BitBox(bits, put));
            var tempo = new List<UIElement> { M.Choose(200, d.Fast ? "f" : d.Gap > 0 ? "g" : "", new[] { new[] { "", "Wie aufgenommen" }, new[] { "f", "So schnell es geht" }, new[] { "g", "Immer gleich" } }, v => { d.Fast = v == "f"; d.Gap = v == "g" ? 50 : 0; keep(); }) }; if (d.Gap > 0) tempo.Insert(0, Number(d.Gap, 5, 10000, v => { d.Gap = v; keep(); }));
            st.Children.Add(U.Panel(U.Row("Wie oft", d.Repeat < 1 ? "Esc hält jedes Makro sofort an." : "", M.Choose(200, d.Repeat.ToString(), new[] { new[] { "1", "Einmal" }, new[] { "3", "3 mal" }, new[] { "10", "10 mal" }, new[] { "-1", "Solange ich halte" }, new[] { "0", "Bis ich nochmal drücke" } }, v => { d.Repeat = int.Parse(v); keep(); })),
                U.Row("Tempo", "Eine Runde dauert etwa " + (KeyTools.Length(d) / 1000.0).ToString("0.0") + " Sekunden.", tempo.ToArray()), GameRow())); return st;
        }
        static FrameworkElement Middle(FrameworkElement e) { e.VerticalAlignment = VerticalAlignment.Center; e.Margin = new Thickness(2, 0, 0, 8); return e; }
        // Der gewaehlte Schritt
        FrameworkElement BitBox(List<Bit> bits, Action put)
        {
            var b = bits[bit]; var w = new WrapPanel(); Action<string> label = t => { var x = U.Hint(t); x.VerticalAlignment = VerticalAlignment.Center; x.Margin = new Thickness(0, 0, 8, 8); w.Children.Add(x); };
            if (b.Scan[0] == 'M' && b.Kind == 0 || b.Scan == "WU" || b.Scan == "WD") w.Children.Add(M.Choose(170, b.Scan, new[] { "M1", "M2", "M3", "WU", "WD" }.Select(m => new[] { m, KeyTools.KeyOf(m) }), id => { b.Scan = id; b.Kind = id[0] == 'W' ? 3 : 0; if (b.Kind == 0 && b.Hold == 0) b.Hold = 30; put(); }));
            if (b.Scan[0] == 'T') { var t = new TextBox { Text = KeyTools.TextOf(b.Scan), Width = 240, Height = 36, MaxLength = 300, Margin = new Thickness(0, 0, 14, 8) }; t.LostFocus += (o, e) => { if (t.Text == "" || t.Text == KeyTools.TextOf(b.Scan)) return; b.Scan = KeyTools.TextStep(t.Text); put(); }; t.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Enter) System.Windows.Input.Keyboard.ClearFocus(); }; w.Children.Add(t); }
            label(b.Scan == "P" ? "Dauer" : "Pause davor"); w.Children.Add(Number(b.Wait, 0, 10000, v => { b.Wait = v; put(); })); if (b.Kind == 0) { label("Halten"); w.Children.Add(Number(b.Hold, 0, 10000, v => { b.Hold = v; put(); })); }
            var left = M.Ghost(M.Left, "Nach vorne", () => { var x = bits[bit]; bits.RemoveAt(bit); bits.Insert(--bit, x); put(); }); left.IsEnabled = KeyTools.CanMove(bits, bit, -1); var right = M.Ghost(M.Right, "Nach hinten", () => { var x = bits[bit]; bits.RemoveAt(bit); bits.Insert(++bit, x); put(); }); right.IsEnabled = KeyTools.CanMove(bits, bit, 1);
            var twice = M.Ghost(M.Copy, "Verdoppeln", () => { bits.Insert(bit + 1, b.Copy()); bit++; put(); }); twice.IsEnabled = b.Kind != 1 && b.Kind != 2; foreach (var x in new[] { left, right, twice, M.Ghost(M.Trash, "Schritt löschen", () => { KeyTools.Drop(bits, bit); bit = -1; put(); }) }) { x.Margin = new Thickness(0, 0, 2, 8); w.Children.Add(x); }
            return new Border { Child = w, Background = U.Res("Flaeche"), CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 12, 10, 4), Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = HorizontalAlignment.Left };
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
            var cap = value == "" ? (FrameworkElement)U.Txt("Noch nichts", 14, "Leise", false) : U.Caps(KeyTools.Combo(value)); cap.VerticalAlignment = VerticalAlignment.Center; cap.Margin = new Thickness(0, 0, 14, 8);
            var w = U.Wrap(cap, U.Btn(grab == what ? "Drück jetzt …" : value == "" ? "Aufnehmen" : "Neu aufnehmen", () => { if (grab == what) { StopGrab(); Go(Page); } else GrabCombo(what, set); }, grab == what)); if (what != "ziel") { cap.Margin = new Thickness(0, 0, 14, 0); ((Button)w.Children[1]).Margin = new Thickness(0); } return w;
        }

        // ---------- Rad ----------
        static readonly Dictionary<string, string> WheelTell = new Dictionary<string, string> { {"scroll","Scrollt ganz normal."}, {"zoom","Macht Webseiten und Bilder größer und kleiner, wie Ctrl + Mausrad."}, {"seite","Schiebt breite Tabellen und Videoschnitte nach links und rechts."}, {"tabs","Springt im Browser von Tab zu Tab. Der Browser muss vorne sein."}, {"undo","Runter macht rückgängig, hoch stellt es wieder her."}, {"licht","Wechselt durch die Lichter aus deinem Profil."}, {"eigene","Nimm für hoch und runter eine eigene Taste auf."}, {"spotify","Steuert nur Spotify. Spiele, Discord und Browser bleiben gleich laut."} };
        static readonly Dictionary<string, string> WheelIcons = new Dictionary<string, string> { {"scroll","\uE8CB"}, {"spotify","\uE8D6"}, {"tabs","\uE7C4"}, {"zoom","\uE71E"}, {"seite","\uE8AB"}, {"undo","\uE7A7"}, {"licht","\uE706"}, {"eigene","\uE765"} };
        StackPanel WheelPage()
        {
            string fn = WheelTell.ContainsKey(cfg.WheelFn ?? "") ? cfg.WheelFn : "scroll", name = App.WheelFns.First(f => f[0] == fn)[1]; int at = app.WheelNow == "" ? -1 : cfg.WheelMode; string hint = App.WheelHint(at, name); onTick = () => { if ((app.WheelNow == "" ? -1 : cfg.WheelMode) != at) Go("Rad"); };
            var s = U.Stack(Header("Der Knopf neben dem Rad wechselt zwischen Lautstärke, Musik, Helligkeit und dem, was du hier auswählst.", fn == "spotify" ? new FrameworkElement[] { M.Icon(M.Reload, "Alles wie am Anfang", () => { cfg.TapReset(); app.Save(); Go("Rad"); }) } : new FrameworkElement[0])); if (hint != "") s.Children.Add(Warn(hint)); var rows = new List<UIElement>();
            rows.Add(U.Row("Drehen", WheelTell[fn], M.Choose(250, fn, App.WheelFns.Select(f => new[] { f[0], f[1], WheelIcons[f[0]] }), id => { cfg.WheelFn = id; app.Save(); app.SyncWheel(); Go("Rad"); })));
            if (fn == "spotify")
            {
                Func<string, string, string, Action<string>, Border> tap = (title, info, now, set) => U.Row(title, info, M.Choose(250, now, App.TapActs.Select(a => new[] { a[0], a[1], ActIcons.ContainsKey(a[0]) ? ActIcons[a[0]] : "\uE711" }), id => { set(id); app.Save(); Go("Rad"); }));
                rows.Add(tap("Einmal drücken", "", cfg.TapOne, v => cfg.TapOne = v)); rows.Add(tap("Zweimal drücken", "", cfg.TapTwo, v => cfg.TapTwo = v)); rows.Add(tap("Dreimal drücken", "", cfg.TapThree, v => cfg.TapThree = v)); rows.Add(tap("Gedrückt halten", "Eine halbe Sekunde. „Spotify auf / zu“ holt es nach vorne, nochmal halten minimiert es.", cfg.TapHold, v => cfg.TapHold = v));
                rows.Add(U.Row("Auch in Spielen", "Dann scrollt das Rad im Spiel nicht, sondern steuert Spotify.", U.Switch(cfg.WheelGame, v => { cfg.WheelGame = v; app.Save(); app.SyncWheel(); })));
            }
            if (fn == "eigene") { rows.Add(U.Row("Hoch", "", ComboField("hoch", cfg.WheelA, c => { cfg.WheelA = c; app.Save(); app.SyncWheel(); }))); rows.Add(U.Row("Runter", "", ComboField("runter", cfg.WheelB, c => { cfg.WheelB = c; app.Save(); app.SyncWheel(); }))); }
            s.Children.Add(U.Panel(rows.ToArray())); s.Children.Add(U.Panel(U.Row("Rad dimmt das Licht", "Im Modus Helligkeit, runter bis ganz aus.", U.Switch(cfg.WheelLight, v => { cfg.WheelLight = v; app.Save(); })),
                U.Row("Andersrum drehen", "Gilt für Helligkeit und deine eigene Funktion.", U.Switch(cfg.WheelUp == 4, v => { cfg.WheelUp = v ? 4 : 1; app.Save(); })))); return s;
        }

        // Selbsttest
        public void PickBit(int i) { bit = i; Go("Makros"); } public void ToAt(double y) { foreach (var v in scrolls) v.Value.ScrollToVerticalOffset(y); }
        public void ToEnd() { foreach (var v in scrolls) v.Value.ScrollToEnd(); }
        public FrameworkElement ActionMenu() { return M.Menu(() => ActionList(new KeyRule { Key = "F8" }), () => { }, 200, true); }
        // ---------- Firmware ----------
        FrameworkElement FirmwareRow()
        {
            string t = cfg.FwOwn == "" ? "Noch nicht geprüft" : app.FwWaiting ? "Neu: " + cfg.FwNew + ", du hast " + cfg.FwOwn : cfg.FwNew == "" ? "Du hast " + cfg.FwOwn : cfg.FwOwn + ", aktuell";
            if (app.FwNote != "") t += ". " + app.FwNote; Button b = null; b = M.Ghost(M.Reload, "Jetzt prüfen", () => { b.IsEnabled = false; app.CheckFirmware(() => { if (Page == "Einstellungen") Go("Einstellungen"); }); });
            var side = new List<UIElement>(); if (app.FwWaiting) side.Add(U.Btn("Update-Seite öffnen", () => App.Open(Firmware.Page), true)); side.Add(b); side.Add(U.Switch(cfg.FwOn, v => { cfg.FwOn = v; app.Save(); }));
            return U.Row("Bei neuer Firmware Bescheid sagen", "!" + t, side.ToArray());
        }

        // ---------- Speed Tap ----------
        Border TapPanel()
        {
            int shown = cfg.Tap; onTick = () => { if (cfg.Tap != shown) Go("Spiele"); }; var color = new List<UIElement> { M.Choose(230, cfg.TapOn ? "an" : cfg.TapFlash ? "kurz" : "", new[] { new[] { "an", "Solange es an ist" }, new[] { "kurz", "Nur kurz beim Umschalten" }, new[] { "", "Gar nicht" } }, v => { cfg.TapOn = v == "an"; cfg.TapFlash = v != ""; app.Save(); en.Nudge(); Go("Spiele"); }) }; if (cfg.TapOn || cfg.TapFlash) color.Add(U.Picker(cfg.TapColor, 28, c => cfg.TapColor = c, () => { app.Save(); Go("Spiele"); }));
            return U.Panel(U.Row("Speed Tap", app.TapFailed ? "!Umschalten hat nicht geklappt. Probier Fn + Caps." : "Hältst du A und drückst D dazu, zählt nur die neuere Taste. Geht auch mit Fn + Caps.", U.Switch(cfg.Tap == 1, v => app.WriteTap(v, () => { if (Page == "Spiele") Go("Spiele"); }))), U.Row("A und D färben", "", color.ToArray()));
        }

        // ---------- Licht ohne HEX ----------
        string storeSaid = "";
        FrameworkElement StoreRow()
        {
            bool color = cfg.StoreFx == "Fest" || cfg.StoreFx == "Atmen"; var pick = new List<UIElement>(); Action<string> set = f => { cfg.StoreFx = f; storeSaid = ""; app.Save(); Go("Einstellungen"); };
            if (color) pick.Add(U.Picker(cfg.StoreColor, 28, c => cfg.StoreColor = c, () => { storeSaid = ""; app.Save(); Go("Einstellungen"); })); pick.Add(M.Choose(170, cfg.StoreFx, new[] { "Fest", "Atmen", "Farbwechsel", "Regenbogen" }.Select(f => new[] { f, f }), set));
            Action<bool, bool> done = (keep, ok) => { storeSaid = !ok ? "Hat nicht geklappt. Probier es nochmal." : keep ? "Gespeichert" : ""; if (Page == "Einstellungen") Go("Einstellungen"); };
            pick.Add(M.Icon(M.Eye, "Kurz ansehen, ohne zu speichern", () => app.StoreLight(false, ok => done(false, ok)))); pick.Add(U.Btn("Speichern", () => app.StoreLight(true, ok => done(true, ok)), true));
            return U.Row("Licht, wenn HEX nicht läuft", storeSaid != "" ? "!" + storeSaid : (cfg.Stored ?? "") != "" ? "!Gespeichert: " + cfg.Stored.Split('|')[0] : "Bleibt in der Tastatur gespeichert: beim Hochfahren, vor dem Anmelden oder an einem anderen PC.", pick.ToArray());
        }
    }
}
