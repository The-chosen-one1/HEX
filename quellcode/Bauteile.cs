// Auswahlfelder, Menues und Symbolknoepfe. Eine Auswahl ist immer ein Feld zum Aufklappen, Erklaerungen stecken hinter dem kleinen i.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Cockpit
{
    // Ein Eintrag im Menue. Look: Farbprobe davor. Stay: Menue bleibt offen (Haken setzen)
    public class Opt
    {
        public string Text, Icon, Group = ""; public bool On, Stay; public Brush Look; public Action Pick;
        public Opt(string text, bool on, Action pick, string icon = null, string group = "") { Text = text; On = on; Pick = pick; Icon = icon; Group = group; }
    }

    public static class M
    {
        public const string Trash = "\uE74D", Plus = "\uE710", Play = "\uE768", Copy = "\uE8C8", Edit = "\uE70F", Down = "\uE70D", Close = "\uE711", Palette = "\uE790", Sun = "\uE706", Reload = "\uE72C", Left = "\uE72B", Right = "\uE72A", Eye = "\uE7B3";

        public static Button Icon(string glyph, string tip, Action a, bool on = false)
        {
            var b = U.Btn("", a, on); var t = U.Icon(glyph, 16, "Text"); t.HorizontalAlignment = HorizontalAlignment.Center; if (on) t.Foreground = U.Res("Grund"); b.Content = t; b.Width = 38; b.Height = 36; b.Padding = new Thickness(0); b.ToolTip = Tip(tip);
            System.Windows.Automation.AutomationProperties.SetName(b, tip); ToolTipService.SetInitialShowDelay(b, 250); return b;
        }
        public static Button Ghost(string glyph, string tip, Action a) { var b = Icon(glyph, tip, a); b.Background = Brushes.Transparent; ((TextBlock)b.Content).Foreground = U.Res("Leise"); return b; }
        static TextBlock Tip(string s) { return new TextBlock { Text = s, TextWrapping = TextWrapping.Wrap, MaxWidth = 320, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), FontSize = 13, Foreground = U.Res("Text") }; }
        public static TextBlock Info(string s)
        {
            var t = U.Icon("\uE946", 13, "Leise"); t.Opacity = 0.55; t.Margin = new Thickness(8, 1, 0, 0); t.Background = Brushes.Transparent; t.ToolTip = Tip(s); ToolTipService.SetInitialShowDelay(t, 60); ToolTipService.SetShowDuration(t, 60000);
            t.MouseEnter += (o, e) => t.Opacity = 1; t.MouseLeave += (o, e) => t.Opacity = 0.55; System.Windows.Automation.AutomationProperties.SetHelpText(t, s); return t;
        }

        // Feld mit Pfeil. Das Menue wird erst beim Oeffnen gebaut, damit es immer den neuesten Stand zeigt.
        public static Button Drop(string text, double width, Func<IEnumerable<Opt>> list, string icon = null, Brush look = null, bool main = false, bool wide = false)
        {
            var b = U.Btn("", () => { }, main); var ink = main ? "Grund" : "Text"; var line = new DockPanel(); var arrow = U.Icon(Down, 10, ink); arrow.Margin = new Thickness(10, 1, 0, 0); arrow.Opacity = 0.7; DockPanel.SetDock(arrow, Dock.Right); line.Children.Add(arrow);
            if (look != null) line.Children.Add(Sample(look)); else if (icon != null) { var ic = U.Icon(icon, 15, ink); ic.Margin = new Thickness(0, 0, 10, 0); line.Children.Add(ic); }
            var t = U.Txt(text, 14, ink, main); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.VerticalAlignment = VerticalAlignment.Center; line.Children.Add(t);
            b.Content = line; if (width > 0) b.Width = width; b.Height = 36; b.Padding = new Thickness(12, 0, 12, 0); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Margin = new Thickness(0, 0, 8, 8); System.Windows.Automation.AutomationProperties.SetName(b, text + ", Auswahl");
            int closed = Environment.TickCount - 1000; Popup p = null; b.Tag = (Action)(() => { });
            Action open = () =>
            {
                if (p != null && p.IsOpen || unchecked(Environment.TickCount - closed) < 220) return; p = new Popup { PlacementTarget = b, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, VerticalOffset = 5 }; var q = p; last = p;
                p.Child = Menu(list, () => q.IsOpen = false, Math.Max(width, 200), wide); p.Closed += (o, e) => closed = Environment.TickCount;
                p.Child.PreviewKeyDown += (o, e) =>
                {
                    var f = Keyboard.FocusedElement as UIElement; if (e.Key == System.Windows.Input.Key.Escape) { q.IsOpen = false; b.Focus(); e.Handled = true; }
                    if (f != null && (e.Key == System.Windows.Input.Key.Down || e.Key == System.Windows.Input.Key.Up)) { f.MoveFocus(new TraversalRequest(e.Key == System.Windows.Input.Key.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous)); e.Handled = true; }
                };
                if (Hidden) p.Child.Opacity = 0; p.IsOpen = true; q.Dispatcher.BeginInvoke(new Action(() => { if (q.IsOpen) q.Child.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); }), System.Windows.Threading.DispatcherPriority.Input);
            };
            b.Click += (o, e) => open(); b.Tag = open; return b;
        }
        static Popup last; public static bool Hidden;     // Selbsttest: Menue unsichtbar oeffnen
        public static Popup Last { get { return last; } } public static bool IsOpen { get { return last != null && last.IsOpen; } }
        public static void Open(Button drop) { ((Action)drop.Tag)(); }
        // Kurzform fuer feste Listen: { Kennung, Name, Symbol }
        public static Button Choose(double width, string now, IEnumerable<string[]> all, Action<string> set, string icon = null)
        {
            var l = all.ToList(); var cur = l.FirstOrDefault(x => x[0] == (now ?? "")) ?? l[0]; return Drop(cur[1], width, () => l.Select(x => new Opt(x[1], x == cur, () => set(x[0]), x.Length > 2 ? x[2] : null)), cur.Length > 2 ? cur[2] : icon);
        }
        static Border Sample(Brush look) { return new Border { Width = 26, Height = 14, CornerRadius = new CornerRadius(4), Background = look, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center }; }

        // wide: jede Gruppe bekommt eine eigene Spalte
        public static FrameworkElement Menu(Func<IEnumerable<Opt>> list, Action close, double width, bool wide = false)
        {
            var body = new ContentControl { Focusable = false }; Action fill = null; fill = () =>
            {
                var all = list().ToList(); bool pics = all.Any(o => o.Icon != null || o.Look != null); var outer = new StackPanel { Orientation = wide ? Orientation.Horizontal : Orientation.Vertical };
                foreach (var g in all.GroupBy(o => o.Group ?? ""))
                {
                    var s = new StackPanel { MinWidth = wide ? 172 : width - 12, Margin = wide ? new Thickness(0, 0, 4, 0) : new Thickness(0) };
                    if (g.Key != "") { var h = U.Hint(g.Key); h.Margin = new Thickness(11, outer.Children.Count > 0 && !wide ? 10 : 5, 11, 5); s.Children.Add(h); }
                    foreach (var x in g)
                    {
                        var o = x; var line = new DockPanel(); if (o.On) { var ok = U.Icon("\uE73E", 12, "Text"); ok.Margin = new Thickness(14, 0, 0, 0); DockPanel.SetDock(ok, Dock.Right); line.Children.Add(ok); }
                        if (o.Look != null) line.Children.Add(Sample(o.Look)); else if (o.Icon != null) { var ic = U.Icon(o.Icon, 15, o.On ? "Text" : "Leise"); ic.Width = 26; line.Children.Add(ic); } else if (pics) line.Children.Add(new Border { Width = 26 });
                        var t = U.Txt(o.Text, 14, "Text", o.On); t.TextWrapping = TextWrapping.NoWrap; t.VerticalAlignment = VerticalAlignment.Center; line.Children.Add(t);
                        var b = U.Btn("", () => { if (o.Stay) { o.Pick(); fill(); } else { close(); o.Pick(); } }); b.Content = line; b.Background = o.On ? U.Brush("#3A3A40") : Brushes.Transparent; b.Padding = new Thickness(11, 7, 11, 8); b.Margin = new Thickness(0, 0, 0, 1); b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                        System.Windows.Automation.AutomationProperties.SetName(b, o.Text + (o.On ? ", gewählt" : "")); s.Children.Add(b);
                    }
                    outer.Children.Add(s);
                }
                body.Content = outer;
            };
            fill(); var v = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, MaxHeight = 400, Focusable = false };
            var box = new Border { Child = v, Padding = new Thickness(6), CornerRadius = new CornerRadius(8), Background = U.Res("Erhoben"), BorderBrush = U.Brush("#45454B"), BorderThickness = new Thickness(1) }; System.Windows.Documents.TextElement.SetFontFamily(box, new FontFamily("Segoe UI Variable Text, Segoe UI")); return box;
        }
    }
}
