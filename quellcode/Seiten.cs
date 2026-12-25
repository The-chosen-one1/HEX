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
            undo = null; var rec = new KeyRecorder(); Grab(what, (scan, isDown) => { rec.Take(scan, isDown); if (rec.Quiet && rec.Steps.Count > 0) { string c = rec.Combo(); StopGrab(); if (c != "") done(c); Go(Page); } });
        }
        void RulesChanged() { app.Save(); app.ApplyRules(); Go(Page); }
        void Change(List<KeyRule> to, string what) { undo = cfg.Rules; said = what; cfg.Rules = to; RulesChanged(); }

        // Klick auf das Bild: Taste kommt zur Kombi dazu, nochmal klicken nimmt sie weg. Pro Druck zaehlt nur eine, auch wenn die Maus wackelt.
        bool picked;
        public void PickKey(int k)
        {
            if (grab != "" || picked) return; picked = true; string id = Layout.Keys[k].Id; undo = null;
            if (Page == "Makros") { if (macro != null) { KeyTools.Toggle(macro, id); app.Save(); app.ApplyRules(); } return; }
            if (draft != null) { KeyTools.Toggle(draft, id); return; } var old = cfg.Rules.FirstOrDefault(r => KeyTools.Keys(r.Key).Contains(id) && !app.IsOff(r.Kind == "makro" ? "Makros" : "Tasten"));
            if (old == null) { draft = new KeyRule(); KeyTools.Toggle(draft, id); } else if (old.Kind == "makro") { macro = old; bit = -1; toPage = "Makros"; } else draft = old.Copy();
        }
        public void PickDone() { string p = toPage ?? Page; toPage = null; picked = false; Go(p); }
        // Eine Kombi kann nur eins. Ein Makro, das vorher drauf lag, bleibt und hat dann keine mehr.
        static List<KeyRule> Free(List<KeyRule> all, KeyRule keep)
        {
            var l = new List<KeyRule>(); foreach (var r in all) { if (r.Id == keep.Id || !KeyTools.Same(r, keep.Key, keep.Mods, keep.Sides)) { l.Add(r); continue; } if (r.Kind != "makro") continue; var c = r.Copy(); c.Key = ""; c.Mods = c.Sides = 0; l.Add(c); } return l;
        }
        KeyRule Clash(KeyRule d) { return !KeyTools.Ready(d) ? null : cfg.Rules.FirstOrDefault(r => r.Id != d.Id && KeyTools.Same(r, d.Key, d.Mods, d.Sides)); }
        void Claim(KeyRule m, string key, int mods, int sides)
        {
            m.Key = key; m.Mods = mods; m.Sides = sides; var hit = Clash(m); undo = null; if (hit != null) { undo = cfg.Rules.Select(r => r.Copy()).ToList(); said = "Ersetzt: " + KeyTools.Describe(hit); }
            cfg.Rules = Free(cfg.Rules, m); app.Save(); app.ApplyRules();
        }
        HashSet<int> MarkedKeys()
        {
            var one = Page == "Makros" ? macro : draft; var ids = one != null ? KeyTools.Keys(one.Key).Concat(KeyTools.ModNames.Where(m => (one.Mods & int.Parse(m[0])) != 0).Select(m => m[2] == "LAlt" && one.Right ? "AltGr" : (one.Sides & int.Parse(m[0])) != 0 ? "R" + m[2].Substring(1) : m[2])) : Page == "Makros" ? new string[0] : cfg.Rules.Where(r => r.On).SelectMany(r => KeyTools.Keys(r.Key));
            return new HashSet<int>(ids.Where(Layout.ById.ContainsKey).Select(x => Layout.ById[x]));
        }
        // Zeile fuer die Kombi: zeigen, druecken oder oben anklicken
        Border ComboRow(string title, KeyRule r, Action changed)
        {
            bool now = grab == "start"; var show = r.Key == "" && r.Mods == 0 ? (FrameworkElement)U.Txt(now ? "" : "Noch keine", 14, "Leise", false) : U.Caps(KeyTools.Trigger(r));
            return U.Row(title, "!" + (now ? "Drück sie jetzt und lass los: eine Taste oder mehrere zusammen. Rechtes Shift und Ctrl gehen auch allein. Esc bricht ab." : "Damit löst du es aus. Drücken oder oben im Bild anklicken."), show, U.Btn(now ? "Ich höre zu …" : r.Key == "" ? "Kombi drücken" : "Andere Kombi", () => { if (now) { StopGrab(); Go(Page); } else GrabCombo("start", c => { if (c == "Esc") return; KeyTools.Set(r, c); changed(); }); }, now || r.Key == ""));
        }
        Border BlockRow(KeyRule r, Action changed)
        {
            return U.Row("Spielblocker", "Aus: Die Kombi geht überall. An: In Spielen passiert nichts. Als Spiel zählt alles, was du unter „Spiele“ eingetragen hast oder was im Vollbild läuft. Achtung: Manche Spiele sperren für Makros.", U.Switch(!r.Game, v => { r.Game = !v; changed(); }));
        }
        void UndoLine(StackPanel s)
        {
            if (undo == null || grab != "") return; var back = undo; var t = U.Txt(said, 14, "Text", true); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 14, 8); s.Children.Add(U.Wrap(t, U.Btn("Rückgängig", () => { undo = null; cfg.Rules = back; RulesChanged(); })));
        }
        // Gamepad, durchgestrichen = in Spielen gesperrt
        Button BlockIcon(KeyRule r)
        {
            var b = M.Ghost("\uE7FC", r.Game ? "Spielblocker ist aus: geht auch in Spielen" : "Spielblocker ist an: in Spielen passiert nichts", () => { r.Game = !r.Game; RulesChanged(); }); var pic = (TextBlock)b.Content; b.Content = null; pic.FontSize = 18; pic.Foreground = U.Res(r.Game ? "Text" : "Leise");
            var g = new Grid(); g.Children.Add(pic); if (!r.Game) g.Children.Add(new System.Windows.Shapes.Line { X1 = 1, Y1 = 19, X2 = 21, Y2 = 1, Stroke = U.Brush("#FF5060"), StrokeThickness = 2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }); b.Content = g; return b;
        }

        // ---------- Tasten ----------
        static readonly Dictionary<string, string> ActIcons = new Dictionary<string, string> { {"play","\uE768"},{"next","\uE893"},{"prev","\uE892"},{"louder","\uE995"},{"quieter","\uE993"},{"mute","\uE74F"},{"spopen","\uE8A7"},{"spplay","\uE768"},{"spnext","\uE893"},{"spprev","\uE892"},{"splouder","\uE995"},{"spquieter","\uE993"},
            {"mic","\uE720"},{"shot","\uE7A8"},{"desktop","\uE7F4"},{"lock","\uE72E"},{"tasks","\uE9D9"},{"calc","\uE8EF"},{"lightnext","\uE706"},{"lightprev","\uE706"},{"lightoff","\uE708"},{"nothing","\uE711"},{"tasten","\uE765"},{"text","\uE8D2"},{"start","\uE8A7"},{"makro","\uE7C8"} };
        static string ActIcon(KeyRule r) { string g; return ActIcons.TryGetValue(r.Kind == "aktion" ? r.Value ?? "" : r.Kind, out g) ? g : null; }

        FrameworkElement KeysPage()
        {
            if (draft != null) return EditPage();
            var s = U.Stack(Header("Leg auf eine Kombi, was du willst: Text schreiben, Programm öffnen, Musik steuern oder ein Makro.", U.Btn("Neue Kombi", () => { draft = new KeyRule(); Go("Tasten"); }, true))); UndoLine(s); var rows = new List<UIElement>();
            foreach (var x in cfg.Rules.Where(r => KeyTools.Ready(r) && !(r.Kind == "makro" && app.IsOff("Makros"))))
            {
                var r = x; string bad = app.Refused.Contains(r.Id) ? "!Ein anderes Programm benutzt diese Kombi schon." : ""; var cap = U.Caps(KeyTools.Trigger(r)); cap.VerticalAlignment = VerticalAlignment.Center; cap.MinWidth = 200;
                rows.Add(U.KeyRow(cap, KeyTools.Describe(r), bad, BlockIcon(r), M.Ghost(M.Edit, "Ändern", () => EditRule(r.Kind == "makro" ? r : r.Copy())), M.Ghost(M.Trash, "Löschen", () => Change(cfg.Rules.Where(z => z != r).ToList(), KeyTools.Trigger(r) + " ist wieder normal.")), U.Switch(r.On, v => { r.On = v; RulesChanged(); })));
            }
            if (rows.Count > 0) s.Children.Add(U.Panel(rows.ToArray())); else s.Children.Add(Lead("Noch nichts belegt. Klick auf „Neue Kombi“ oder oben auf eine Taste.")); return s;
        }
        static TextBlock Lead(string t) { var x = U.Txt(t, 15, "Leise", false); x.Margin = new Thickness(0, 2, 0, 16); return x; }
        static bool Ready(KeyRule d) { return KeyTools.Problem(d) == null && !KeyTools.Empty(d); }
        List<KeyRule> WithDraft() { var d = draft; var l = Free(cfg.Rules, d); int at = l.FindIndex(r => r.Id == d.Id); if (at >= 0) l[at] = d; else l.Add(d); draft = null; return l; }
        void SaveDraft() { StopGrab(); var d = draft; Change(WithDraft(), "Gespeichert: " + KeyTools.Trigger(d)); }
        // Wer die Seite verlaesst, ohne auf Speichern zu klicken, verliert nichts
        void KeepDraft() { if (Page != "Tasten" || draft == null || !Ready(draft)) return; cfg.Rules = WithDraft(); app.Save(); app.ApplyRules(); }
        // Alles, was eine Taste machen kann, in einem Menue
        IEnumerable<Opt> ActionList(KeyRule d)
        {
            foreach (var k in new[] { new[] { "tasten", "Tasten drücken" }, new[] { "text", "Text schreiben" }, new[] { "start", "Etwas öffnen" } }) { string id = k[0]; yield return new Opt(k[1], d.Kind == id, () => { if (d.Kind != id) d.Value = ""; d.Kind = id; Go("Tasten"); }, ActIcons[id], "Eigenes"); }
            foreach (var x in cfg.Rules.Where(r => r.Kind == "makro")) { var m = x; yield return new Opt(MacroName(m), false, () => TakeKey(m, d), ActIcons["makro"], "Eigenes"); }
            yield return new Opt("Neues Makro", false, () => { var m = NewMacro(""); TakeKey(m, d); }, M.Plus, "Eigenes");
            foreach (var a in KeyTools.Actions) { string id = a[0]; yield return new Opt(a[1], d.Kind == "aktion" && d.Value == id, () => { d.Kind = "aktion"; d.Value = id; Go("Tasten"); }, ActIcons[id], a[2]); }
        }
        void TakeKey(KeyRule m, KeyRule d) { macro = m; draft = null; bit = -1; Claim(m, d.Key, d.Mods, d.Sides); toPage = null; var u = undo; string t = said; Go("Makros"); if (u != null) { undo = u; said = t; Go("Makros"); } }

        StackPanel EditPage()
        {
            var d = draft; var old = cfg.Rules.FirstOrDefault(r => r.Id == d.Id); bool own = d.Kind != "aktion"; Action leave = () => { StopGrab(); draft = null; Go("Tasten"); }; var s = U.Stack(Header("", M.Icon(M.Close, "Abbrechen", leave)));
            string bad = KeyTools.Problem(d); var clash = Clash(d); string title = own ? d.Kind == "text" ? "Text schreiben" : d.Kind == "start" ? "Etwas öffnen" : "Tasten drücken" : KeyTools.Empty(d) ? "Auswählen" : KeyTools.ActionName(d.Value);
            var rows = new List<UIElement> { ComboRow("Deine Kombi", d, () => { }), U.Row("Was soll sie machen?", "", M.Drop(title, 290, () => ActionList(d), ActIcon(d), null, !own && KeyTools.Empty(d) && bad == null, true)) };
            if (own) rows.Add(U.Row(d.Kind == "text" ? "Welcher Text?" : d.Kind == "start" ? "Was öffnen?" : "Welche Tasten?", d.Kind == "text" ? "Schreib hier keine Passwörter rein. Der Text liegt lesbar in den Einstellungen." : d.Kind == "start" ? "Programm, Ordner oder Webseite, zum Beispiel https://www.twitch.tv" : "", KindBox(d))); rows.Add(BlockRow(d, () => { })); s.Children.Add(U.Panel(rows.ToArray()));
            if (bad != null && (d.Key != "" || d.Mods != 0)) s.Children.Add(Warn(bad)); else { if (KeyTools.Risk(d) != null) s.Children.Add(Warn(KeyTools.Risk(d))); if (clash != null) s.Children.Add(Warn("Beim Speichern ersetzt: " + KeyTools.Describe(clash))); }
            var note = U.Hint(""); note.Margin = new Thickness(4, 9, 0, 0); var save = U.Btn("Speichern", SaveDraft, true); var tryIt = TryButton(d, note); var row = U.Wrap(save, tryIt); if (old != null) row.Children.Add(M.Icon(M.Trash, "Löschen", () => { StopGrab(); draft = null; Change(cfg.Rules.Where(z => z != old).ToList(), KeyTools.Trigger(old) + " ist wieder normal."); })); row.Children.Add(note); s.Children.Add(row); string was = null;
            onTick = () => { bool ok = Ready(d) && grab == ""; save.IsEnabled = ok; tryIt.IsEnabled = !KeyTools.Empty(d) && grab == ""; string t = grab != "" || ok ? "" : KeyTools.Problem(d) != null ? "Es fehlt noch: eine passende Kombi" : "Es fehlt noch: was sie machen soll"; if (t != was) { was = t; note.Text = t; } }; onTick(); return s;
        }
        Button TryButton(KeyRule d, TextBlock note)
        {
            var b = U.Btn("Testen", () =>
            {
                if (later != null) later.Stop(); int left = 3; var run = d.Copy(); note.Text = "Startet in 3 …"; later = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                later.Tick += (o, e) => { if (--left > 0) { note.Text = "Startet in " + left + " …"; return; } ((DispatcherTimer)o).Stop(); note.Text = "Läuft"; if (run.Repeat < 1) run.Repeat = 3; app.Run(run); }; later.Start();
            }); b.ToolTip = "Startet nach 3 Sekunden. Klick solange dahin, wo es landen soll."; return b;
        }
        FrameworkElement KindBox(KeyRule d)
        {
            if (d.Kind == "tasten") return ComboField("ziel", d.Value, c => d.Value = c);
            bool text = d.Kind == "text"; var box = new TextBox { Text = d.Value, Width = 440, AcceptsReturn = text, TextWrapping = TextWrapping.Wrap, MinHeight = text ? 60 : 36, VerticalAlignment = VerticalAlignment.Center }; box.TextChanged += (o, e) => d.Value = box.Text; System.Windows.Automation.AutomationProperties.SetName(box, "Eingabe"); if (text) return box;
            var pick = M.Icon("\uE8B7", "Datei oder Programm wählen", () => { string f = FileDialog("Was soll die Taste öffnen?", "Alles|*.*"); if (f != null) { d.Value = f; Go("Tasten"); } }); pick.Margin = new Thickness(8, 0, 0, 0); return U.Wrap(box, pick);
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
            var s = U.Stack(Header("Ein Makro macht viele Schritte mit einem Tastendruck. Alles wird sofort gespeichert.", U.Btn("Neues Makro", () => { NewMacro(""); Go("Makros"); }, all.Count == 0))); UndoLine(s);
            if (macro == null) { s.Children.Add(Lead("Noch kein Makro. Leg oben rechts eins an.")); return s; }
            var list = new StackPanel { Margin = new Thickness(0, 0, 22, 0) }; foreach (var x in all)
            {
                var r = x; bool on = r == macro; var name = U.Txt(MacroName(r), 14, "Text", on); if (on) macroLabel = name; name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.CharacterEllipsis; var b = U.Btn("", () => { macro = r; bit = -1; Go("Makros"); }); b.Content = U.Stack(name, U.Hint((!KeyTools.Ready(r) ? "Noch keine Taste" : KeyTools.Trigger(r)) + (r.On ? "" : ", aus")));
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
            var bits = KeyTools.Bits(d.Value); if (bit >= bits.Count) bit = -1; bool rec = grab == "makro"; var note = U.Hint(""); note.Margin = new Thickness(4, 9, 8, 0); var tryIt = TryButton(d, note); tryIt.IsEnabled = bits.Count > 0 && grab == "";
            var on = U.Switch(d.On, v => { d.On = v; keep(); }); on.Margin = new Thickness(6, 0, 0, 8); on.ToolTip = "An oder aus";
            var st = U.Stack(U.Wrap(name, tryIt, M.Icon(M.Copy, "Kopieren", () => { var c = NewMacro(d.Value, MacroName(d) + " 2"); c.Repeat = d.Repeat; c.Fast = d.Fast; c.Gap = d.Gap; c.Game = d.Game; keep(); }), M.Icon(M.Trash, "Makro löschen", () => { StopGrab(); macro = null; Change(cfg.Rules.Where(z => z != d).ToList(), "„" + MacroName(d) + "“ ist gelöscht."); }), on, note));

            // 1. Was soll es machen?
            st.Children.Add(StepHead(1, rec ? "Aufnahme läuft" : "Was soll es machen?", bits.Count > 0 && !rec)); Action put = () => { d.Value = KeyTools.Join(bits); keep(); };
            Action<Bit> add = b => { int at = bit < 0 ? bits.Count : bit + 1; bits.Insert(at, b); bit = at; put(); };     // hinter den offenen Schritt, sonst ans Ende
            Action key = () => GrabCombo("bit", c => { int at = bit < 0 ? bits.Count : bit + 1; var l = KeyTools.Bits(KeyTools.Write(KeyPlayer.Press(c))); if (l.Count > 0 && at > 0) l[0].Wait = 50; bits.InsertRange(at, l); bit = -1; d.Value = KeyTools.Join(bits); app.Save(); app.ApplyRules(); });
            Action<bool> record = more => { if (!more) { if (bits.Count > 0) { undo = cfg.Rules.Select(z => z.Copy()).ToList(); said = "Neu aufgenommen."; } } recorder = new KeyRecorder(); recordMore = more; Grab("makro", recorder.Take); };
            if (rec)
            {
                var r2 = recorder; var stop = U.Btn("Stopp", () => { string fresh = r2.Finish(); if (fresh != "") d.Value = ((recordMore ? d.Value : "") + " " + fresh).Trim(); bit = -1; StopGrab(); keep(); }, true); stop.Background = U.Res("Rot"); stop.Foreground = Brushes.White;
                var live = U.Txt("", 15, "Text", false); live.VerticalAlignment = VerticalAlignment.Center; live.Margin = new Thickness(8, 0, 0, 8); live.MaxWidth = 640; live.TextWrapping = TextWrapping.Wrap; live.Margin = new Thickness(0, 10, 0, 8); live.HorizontalAlignment = HorizontalAlignment.Left; st.Children.Add(U.Wrap(stop, Under(U.Hint("Läuft weiter, bis du auf Stopp klickst. Pausen zwischen den Tasten werden mit aufgenommen.")))); st.Children.Add(live);
                onTick = () => { var parts = new List<string>(); int gap = 0; foreach (var z in r2.Steps.ToList()) { gap += z.Wait; if (!z.Down) continue; if (parts.Count > 0) parts.Add(gap + " ms"); parts.Add(KeyTools.KeyOf(z.Scan)); gap = 0; } string t = parts.Count == 0 ? "Drück jetzt nacheinander deine Tasten." : (parts.Count > 41 ? "…   " : "") + string.Join("   ", parts.Skip(Math.Max(0, parts.Count - 41 + (parts.Count + 1) % 2))); if (live.Text != t) live.Text = t; }; onTick(); return st;
            }
            if (grab == "bit") { st.Children.Add(U.Wrap(U.Btn("Drück jetzt eine Taste …", () => { StopGrab(); Go("Makros"); }, true))); return st; }
            var recBtn = U.Btn("", () => record(false), bits.Count == 0); var rl = new StackPanel { Orientation = Orientation.Horizontal }; rl.Children.Add(new System.Windows.Shapes.Ellipse { Width = 11, Height = 11, Fill = U.Brush("#E5394A"), Margin = new Thickness(0, 1, 10, 0) }); rl.Children.Add(U.Txt(bits.Count == 0 ? "Aufnehmen" : "Neu aufnehmen", 14, bits.Count == 0 ? "Grund" : "Text", bits.Count == 0)); recBtn.Content = rl; recBtn.Height = 36; System.Windows.Automation.AutomationProperties.SetName(recBtn, "Aufnehmen");
            Func<IEnumerable<Opt>> kinds = () => { var l = new List<Opt> { new Opt("Taste", false, key, "\uE765"), new Opt("Mausklick", false, () => add(new Bit { Scan = "M1", Wait = 50, Hold = 30 }), "\uE962"), new Opt("Text", false, () => add(new Bit { Scan = KeyTools.TextStep("Hallo"), Kind = 3, Wait = 50 }), "\uE8D2"), new Opt("Pause", false, () => add(new Bit { Scan = "P", Kind = 3, Wait = 500 }), "\uE916") }; if (bits.Count > 0) l.Add(new Opt("Weiter aufnehmen", false, () => record(true), "\uE7C8")); else l.AddRange(Samples.Select(q => new Opt(q[0], false, () => { d.Value = q[1]; keep(); }, ActIcons["makro"], "Vorlagen"))); return l; };
            st.Children.Add(U.Wrap(recBtn, M.Drop(bits.Count == 0 ? "Selbst bauen" : "Schritt dazu", 160, kinds, M.Plus)));
            if (bits.Count > 0)
            {
            var steps = new StackPanel { Margin = new Thickness(0, 2, 0, 0), MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 520 }; for (int i = 0; i < bits.Count && i < 100; i++) { steps.Children.Add(StepLine(bits, i, d, put)); if (i == bit) steps.Children.Add(BitBox(bits, put)); }
            if (bits.Count > 100) steps.Children.Add(U.Hint("und " + (bits.Count - 100) + " weitere")); st.Children.Add(steps);
            }

            // 2. Womit startest du es?
            st.Children.Add(StepHead(2, "Womit startest du es?", KeyTools.Problem(d) == null)); var row = ComboRow("Taste oder Kombi", d, () => { app.Save(); app.ApplyRules(); }); row.BorderThickness = new Thickness(0); row.Padding = new Thickness(0, 4, 0, 6); st.Children.Add(row);
            var clash = Clash(d); string bad = d.Key == "" && d.Mods == 0 ? null : KeyTools.Problem(d) ?? (clash == null && app.Refused.Contains(d.Id) ? "Ein anderes Programm benutzt diese Kombi schon. Nimm eine andere." : null); if (bad != null) st.Children.Add(Warn(bad));
            else if (KeyTools.Risk(d) != null) st.Children.Add(Warn(KeyTools.Risk(d)));
            if (bad == null && clash != null) st.Children.Add(U.Wrap(Warn("Da liegt schon: " + KeyTools.Describe(clash)), Under(U.Btn("Ersetzen", () => { Claim(d, d.Key, d.Mods, d.Sides); Go("Makros"); }))));

            // 3. Wie laeuft es?
            st.Children.Add(StepHead(3, "Wie läuft es ab?", true));
            var tempo = new List<UIElement> { M.Choose(200, d.Fast ? "f" : d.Gap > 0 ? "g" : "", new[] { new[] { "", "Wie aufgenommen" }, new[] { "f", "So schnell es geht" }, new[] { "g", "Immer gleich" } }, v => { d.Fast = v == "f"; d.Gap = v == "g" ? 50 : 0; keep(); }) }; if (d.Gap > 0) tempo.Insert(0, Number(d.Gap, 5, 10000, v => { d.Gap = v; keep(); }));
            st.Children.Add(U.Panel(U.Row("Wie oft", d.Repeat < 1 ? "Esc hält jedes Makro sofort an." : "", M.Choose(200, d.Repeat.ToString(), new[] { new[] { "1", "Einmal" }, new[] { "3", "3 mal" }, new[] { "10", "10 mal" }, new[] { "-1", "Solange ich halte" }, new[] { "0", "Bis ich nochmal drücke" } }, v => { d.Repeat = int.Parse(v); keep(); })),
                U.Row("Tempo", "Eine Runde dauert etwa " + (KeyTools.Length(d) / 1000.0).ToString("0.0") + " Sekunden.", tempo.ToArray()), BlockRow(d, keep))); return st;
        }
        bool recordMore;
        static FrameworkElement Under(FrameworkElement e) { e.VerticalAlignment = VerticalAlignment.Center; e.Margin = new Thickness(8, 0, 0, 2); return e; }
        static FrameworkElement StepHead(int nr, string title, bool done)
        {
            var n = done ? U.Icon("\uE73E", 12, "Grund") : U.Txt(nr.ToString(), 13, "Text", true); n.HorizontalAlignment = HorizontalAlignment.Center; n.VerticalAlignment = VerticalAlignment.Center; var dot = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = done ? U.Res("Text") : U.Brush("#3A3A40"), Child = n, Margin = new Thickness(0, 0, 10, 0) };
            var t = U.Txt(title, 16, "Text", true); t.VerticalAlignment = VerticalAlignment.Center; var l = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 18, 0, 10) }; l.Children.Add(dot); l.Children.Add(t); return l;
        }
        // Eine Zeile pro Schritt: Nummer, was passiert, Pause davor. Klick oeffnet ihn zum Aendern.
        FrameworkElement StepLine(List<Bit> bits, int i, KeyRule d, Action put)
        {
            var b = bits[i]; bool open = i == bit; bool mouse = b.Scan[0] == 'M' || b.Scan == "WU" || b.Scan == "WD"; var l = new StackPanel { Orientation = Orientation.Horizontal }; var nr = U.Hint((i + 1).ToString()); nr.Width = 30; nr.VerticalAlignment = VerticalAlignment.Center; l.Children.Add(nr);
            if (b.Scan[0] == 'T' || b.Scan == "P" || mouse) { var ic = U.Icon(b.Scan == "P" ? "\uE916" : mouse ? "\uE962" : "\uE8D2", 16, "Text"); ic.Width = 28; l.Children.Add(ic); } else l.Children.Add(U.Cap(KeyTools.KeyOf(b.Scan)));
            string what = b.Scan == "P" ? b.Wait + " ms warten" : b.Scan[0] == 'T' ? KeyTools.Label(b) + " schreiben" : (mouse ? KeyTools.KeyOf(b.Scan) : "") + (b.Kind == 1 ? " runterdrücken und halten" : b.Kind == 2 ? " loslassen" : mouse ? "" : " drücken"); var t = U.Txt(what.Trim(), 14, "Text", false); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(mouse || b.Scan[0] == 'T' || b.Scan == "P" ? 0 : 10, 0, 0, 0); l.Children.Add(t);
            if (i > 0 && b.Wait > 0 && b.Scan != "P" && !d.Fast && d.Gap == 0) { var w = U.Hint("nach " + b.Wait + " ms"); w.VerticalAlignment = VerticalAlignment.Center; w.Margin = new Thickness(12, 0, 0, 0); l.Children.Add(w); }
            var del = M.Ghost(M.Trash, "Schritt löschen", () => { KeyTools.Drop(bits, i); bit = -1; put(); }); del.Margin = new Thickness(4, 0, 0, 0); var line = new DockPanel(); DockPanel.SetDock(del, Dock.Right); line.Children.Add(del);
            var go = U.Btn("", () => { bit = open ? -1 : i; Go("Makros"); }); go.Content = l; go.Background = open ? U.Res("Gewaehlt") : Brushes.Transparent; go.HorizontalContentAlignment = HorizontalAlignment.Left; go.Padding = new Thickness(8, 3, 8, 3); go.MinHeight = 38; go.Margin = new Thickness(0); go.ToolTip = "Klick: ändern"; System.Windows.Automation.AutomationProperties.SetName(go, "Schritt " + (i + 1)); line.Children.Add(go); return line;
        }
        static FrameworkElement Middle(FrameworkElement e) { e.VerticalAlignment = VerticalAlignment.Center; e.Margin = new Thickness(2, 0, 0, 8); return e; }
        // Der gewaehlte Schritt
        FrameworkElement BitBox(List<Bit> bits, Action put)
        {
            var b = bits[bit]; var w = new WrapPanel(); Action<string> label = t => { var x = U.Hint(t); x.VerticalAlignment = VerticalAlignment.Center; x.Margin = new Thickness(0, 0, 8, 8); w.Children.Add(x); };
            if (b.Scan[0] == 'M' && b.Kind == 0 || b.Scan == "WU" || b.Scan == "WD") w.Children.Add(M.Choose(170, b.Scan, new[] { "M1", "M2", "M3", "WU", "WD" }.Select(m => new[] { m, KeyTools.KeyOf(m) }), id => { b.Scan = id; b.Kind = id[0] == 'W' ? 3 : 0; if (b.Kind == 0 && b.Hold == 0) b.Hold = 30; put(); }));
            if (b.Scan[0] == 'T') { var t = new TextBox { Text = KeyTools.TextOf(b.Scan), Width = 240, Height = 36, MaxLength = 300, Margin = new Thickness(0, 0, 14, 8) }; t.LostFocus += (o, e) => { if (t.Text == "" || t.Text == KeyTools.TextOf(b.Scan)) return; b.Scan = KeyTools.TextStep(t.Text); put(); }; t.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Enter) System.Windows.Input.Keyboard.ClearFocus(); }; w.Children.Add(t); }
            label(b.Scan == "P" ? "Dauer" : "Pause davor"); w.Children.Add(Number(b.Wait, 0, 10000, v => { b.Wait = v; put(); })); if (b.Kind == 0) { label("Halten"); w.Children.Add(Number(b.Hold, 0, 10000, v => { b.Hold = v; put(); })); }
            var left = M.Ghost("\uE74A", "Nach oben", () => { var x = bits[bit]; bits.RemoveAt(bit); bits.Insert(--bit, x); put(); }); left.IsEnabled = KeyTools.CanMove(bits, bit, -1); var right = M.Ghost("\uE74B", "Nach unten", () => { var x = bits[bit]; bits.RemoveAt(bit); bits.Insert(++bit, x); put(); }); right.IsEnabled = KeyTools.CanMove(bits, bit, 1);
            var twice = M.Ghost(M.Copy, "Verdoppeln", () => { bits.Insert(bit + 1, b.Copy()); bit++; put(); }); twice.IsEnabled = b.Kind != 1 && b.Kind != 2; foreach (var x in new[] { left, right, twice }) { x.Margin = new Thickness(0, 0, 2, 8); w.Children.Add(x); }
            return new Border { Child = w, Background = U.Res("Flaeche"), CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 12, 10, 4), Margin = new Thickness(38, 4, 0, 8), HorizontalAlignment = HorizontalAlignment.Left };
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
            var w = U.Wrap(cap, U.Btn(grab == what ? "Drück jetzt …" : value == "" ? "Aufnehmen" : "Neu aufnehmen", () => { if (grab == what) { StopGrab(); Go(Page); } else GrabCombo(what, set); }, grab == what)); { cap.Margin = new Thickness(0, 0, 14, 0); ((Button)w.Children[1]).Margin = new Thickness(0); } return w;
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
            }
            if (fn == "eigene") { rows.Add(U.Row("Hoch", "", ComboField("hoch", cfg.WheelA, c => { cfg.WheelA = c; app.Save(); app.SyncWheel(); }))); rows.Add(U.Row("Runter", "", ComboField("runter", cfg.WheelB, c => { cfg.WheelB = c; app.Save(); app.SyncWheel(); }))); }
            if (fn != "scroll") rows.Add(U.Row("Spielblocker", "An: In Spielen scrollt das Rad ganz normal.", U.Switch(!cfg.WheelGame, v => { cfg.WheelGame = !v; app.Save(); app.SyncWheel(); })));
            s.Children.Add(U.Panel(rows.ToArray())); s.Children.Add(U.Panel(U.Row("Rad dimmt das Licht", "Im Modus Helligkeit, runter bis ganz aus.", U.Switch(cfg.WheelLight, v => { cfg.WheelLight = v; app.Save(); })),
                U.Row("Andersrum drehen", "Gilt für Helligkeit und deine eigene Funktion.", U.Switch(cfg.WheelUp == 4, v => { cfg.WheelUp = v ? 4 : 1; app.Save(); })))); return s;
        }

        // Selbsttest
        public KeyRule Draft { get { return draft; } }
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
