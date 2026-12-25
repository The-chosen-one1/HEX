// Hauptfenster mit allen Seiten.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Cockpit
{
    public partial class MainWindow : Window
    {
        readonly App app; readonly Engine en; readonly Config cfg; readonly AudioWatcher audio;
        public readonly KeyboardView View = new KeyboardView();
        readonly ContentControl host = new ContentControl { Focusable = false };
        readonly Dictionary<string, double> offsets = new Dictionary<string, double>(); readonly List<KeyValuePair<string, ScrollViewer>> scrolls = new List<KeyValuePair<string, ScrollViewer>>();
        readonly StackPanel nav = new StackPanel();
        readonly TextBlock stLink = U.Txt("", 13, "Leise", false), stBat = U.Txt("", 13, "Leise", false), micText = U.Txt("", 14, "Text", true), micIcon = U.Icon("\uE720", 17, "Text");
        readonly Mask mask = new Mask { Width = 52, Height = 52 };
        Button micBtn; readonly List<MiniKeyboard> minis = new List<MiniKeyboard>(); readonly System.Diagnostics.Stopwatch run = System.Diagnostics.Stopwatch.StartNew();
        readonly StackPanel bannerBox = new StackPanel();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
        Action onTick; string bannerState = ""; int tick;
        public string Page = "Licht";
        static readonly string[] Switchable = { "Malen", "Tasten", "Makros", "Rad", "Mikro & Ton", "Kombis", "Spiele", "Tastentest", "Wünsche" };
        public static readonly string[] Pages = { "Licht", "Profile", "Malen", "Anzeigen", "Tasten", "Makros", "Rad", "Mikro & Ton", "Kombis", "Spiele", "Tastentest", "Wünsche", "Einstellungen" };
        static readonly string[] Glyphs = { "\uE706", "\uE81E", "\uE790", "\uEA80", "\uE765", "\uE7C8", "\uE7AD", "\uE767", "\uE8FD", "\uE7FC", "\uE73E", "\uE734", "\uE713" };
        string brush = "#9000FF"; bool erase;
        readonly HashSet<int> tested = new HashSet<int>(); readonly HashSet<int> down = new HashSet<int>(); int strokes; string lastKeyName = "";
        public bool ReallyClose;

        public MainWindow(App a)
        {
            app = a; en = a.Engine; cfg = a.Cfg; audio = a.Audio;
            Title = App.Name; Width = 1280; Height = 890; MinWidth = 1040; MinHeight = 680; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            if (SystemParameters.WorkArea.Height < 900) Height = SystemParameters.WorkArea.Height - 20;
            Background = U.Res("Grund"); FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); Foreground = U.Res("Text"); UseLayoutRounding = true;
            Resources.MergedDictionaries.Add(U.Dict);
            LogoIcon();

            var root = new Grid(); root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) }); root.ColumnDefinitions.Add(new ColumnDefinition());
            var side = new DockPanel { LastChildFill = true, Margin = new Thickness(16, 16, 8, 16) };
            var name = U.Txt(App.Name, 24, "Text", true); name.FontFamily = U.Schild; name.VerticalAlignment = VerticalAlignment.Center; name.Margin = new Thickness(12, 0, 0, 0);
            var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 16) }; brand.Children.Add(mask); brand.Children.Add(name); DockPanel.SetDock(brand, Dock.Top); side.Children.Add(brand);

            micBtn = U.Btn("", audio.ToggleMic); micIcon.Margin = new Thickness(0, 0, 10, 0); var mr = new StackPanel { Orientation = Orientation.Horizontal }; mr.Children.Add(micIcon); mr.Children.Add(micText);
            micBtn.Content = mr; micBtn.BorderBrush = U.Res("Linie"); micBtn.BorderThickness = new Thickness(1); micBtn.HorizontalContentAlignment = HorizontalAlignment.Left; micBtn.Margin = new Thickness(0, 0, 0, 12); micBtn.Padding = new Thickness(13, 11, 13, 11); micBtn.ToolTip = "Klick: Mikro stumm oder an";
            stLink.Margin = new Thickness(12, 0, 0, 3); stBat.Margin = new Thickness(12, 0, 0, 0);
            var foot = U.Stack(micBtn, stLink, stBat); DockPanel.SetDock(foot, Dock.Bottom); side.Children.Add(foot);
            side.Children.Add(new ScrollViewer { Content = nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }); root.Children.Add(side);

            var right = new DockPanel(); Grid.SetColumn(right, 1);
            DockPanel.SetDock(bannerBox, Dock.Top); right.Children.Add(bannerBox);
            var hero = new Border { Child = View, Height = 344 }; DockPanel.SetDock(hero, Dock.Top); right.Children.Add(hero);
            SizeChanged += (o, e) => hero.Height = Math.Max(230, Math.Min(430, ActualHeight * 0.39));
            right.Children.Add(host); root.Children.Add(right);
            Content = root;

            View.Painted += k => { if (Page != "Malen") PickKey(k); else PaintKeys(new[] { Layout.Keys[k].Id }); }; View.PaintDone += () => { if (Page != "Malen") { PickDone(); return; } app.Save(); Go("Malen"); };
            View.Pressed = down.Contains; View.CapsOn = () => en.Caps; View.WinOn = () => en.WinLock; View.NumOn = () => en.Num; View.WheelMode = () => app.WheelNow == "" ? -1 : cfg.WheelMode; View.MuteOn = () => audio.HasMic && audio.MicMuted;
            timer.Interval = TimeSpan.FromMilliseconds(40); timer.Tick += (o, e) => SafeTick();
            IsVisibleChanged += (o, e) => { if (IsVisible) timer.Start(); else timer.Stop(); };
            SourceInitialized += (o, e) => { int on = 1; var h = new WindowInteropHelper(this).Handle; Native.DwmSetWindowAttribute(h, 20, ref on, 4);
                int bg = 0x1A1818, line = 0x322E2E; Native.DwmSetWindowAttribute(h, 35, ref bg, 4); Native.DwmSetWindowAttribute(h, 34, ref line, 4); };   // Titelleiste in derselben Farbe
            Closing += (o, e) => { KeepDraft(); StopGrab(); if (!ReallyClose) { e.Cancel = true; Hide(); app.ToBackground(); } };
            StateChanged += (o, e) => { if (WindowState == WindowState.Minimized) timer.Stop(); else timer.Start(); };
            // Im Tastentest sollen Leertaste, Enter und Tab nichts anklicken
            PreviewKeyDown += (o, e) => { if ((Page == "Tastentest" || app.Recording != null) && e.SystemKey != System.Windows.Input.Key.F4) e.Handled = true; };
            app.KeySeen = KeyEvent; app.KeysLost = down.Clear; app.InFront = () => IsActive; app.Refresh = () => { if (Page == "Licht" || Page == "Profile" || Page == "Malen" || Page == "Rad") Go(Page); };
            app.ShowWindow = () => { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); };
            Go("Licht");
        }

        void LogoIcon() { mask.Logo = cfg.Logo; using (var s = Logos.Open(cfg.Logo)) Icon = Mask.Frame(s, 256); }

        public static void Run(App app)
        {
            if (Environment.GetEnvironmentVariable("TASTATUR_COCKPIT_WEICH") != null) RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; U.Load(); var wpf = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; wpf.Resources.MergedDictionaries.Add(U.Dict);
            wpf.DispatcherUnhandledException += (o, e) => { Log.Write("Fehler: " + e.Exception); e.Handled = true; };
            var w = new MainWindow(app); app.Exit = () => { w.ReallyClose = true; w.Close(); wpf.Shutdown(); };
            if (Program.Probe != null) { w.ShowActivated = false; w.ShowInTaskbar = false; w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -9000; w.Show(); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) }; t.Tick += (o, e) => { t.Stop(); w.Close(); }; t.Start(); }
            else { w.Show(); w.Activate(); }
            wpf.Run();
        }

        // Ein Fehler im Takt wuerde den Timer fuer immer anhalten, dann friert das ganze Bild ein. Darum faengt ihn der Takt selbst ab.
        public void SafeTick() { try { Tick(); } catch (Exception ex) { onTick = null; Log.Write("Anzeige: " + ex); } }
        public Action OnTick { get { return onTick; } set { onTick = value; } }     // Selbsttest
        public void Tick()
        {
            View.Frame = en.Frame; View.Refresh();
            if (tick % (IsActive || Program.Probe != null ? 2 : 8) == 0) { double t = run.Elapsed.TotalSeconds; MiniKeyboard.Demo(t); MiniKeyboard.CoverNow = en.Cover.Colors; MiniKeyboard.Signal = en.Signal.Fresh ? en.Signal.Colors : null; foreach (var m in minis) m.Step(t, en.Music.Hearing != "" ? en.Sound : null); }
            if (tick % 4 == 0) mask.Eyes = audio.MicMuted && audio.HasMic ? Color.FromRgb(255, 32, 56) : EyeColor();
            if (tick % 3 == 0 && allLight != null) { string al = cfg.Light + " %"; if (allLight.Text != al) allLight.Text = al; }
            if (tick++ % 12 == 0) UpdateStatus();
            if (onTick != null && tick % 4 == 0) onTick();
        }

        Color EyeColor()
        {
            double r = 0, g = 0, b = 0; var f = en.Frame; foreach (var c in f) { r += c.R; g += c.G; b += c.B; } double m = Math.Max(r, Math.Max(g, b)); if (m < 1) return Color.FromRgb(90, 80, 110);
            return Color.FromRgb((byte)(r / m * 255), (byte)(g / m * 255), (byte)(b / m * 255));
        }

        void UpdateStatus()
        {
            stLink.Text = en.Sending ? "Tastatur verbunden" : en.Offline ? "Testlauf" : !cfg.LightOn ? "Licht-Steuerung aus" : en.SignalActive && !cfg.IgnoreSignal ? "Pause wegen SignalRGB" : "Tastatur nicht gefunden";
            stBat.Text = en.Battery < 0 ? "" : "Akku " + en.Battery + " %" + (en.Charging ? ", lädt" : "");
            micText.Text = !audio.HasMic ? "Kein Mikro" : audio.MicMuted ? "Mikro stumm" : "Mikro an"; micIcon.Text = audio.MicMuted ? "\uEC54" : "\uE720"; micBtn.Background = U.Res(audio.HasMic && audio.MicMuted ? "Rot" : "Grund"); micBtn.IsEnabled = audio.HasMic;
            string b = cfg.LightOn && en.SignalActive && !cfg.IgnoreSignal ? "signal" : !cfg.LightOn ? "aus" : "";
            if (b == bannerState) return; bannerState = b; bannerBox.Children.Clear();
            if (b == "signal") Banner("SignalRGB steuert deine Tastatur gerade, HEX macht solange Pause.\nSo übernimmst du: in SignalRGB auf Geräte, Zahnrad bei der Tastatur, „Geräte aktiviert“ ausschalten.",
                U.Btn("SignalRGB öffnen", app.OpenSignal), U.Btn("Trotzdem steuern", () => { cfg.IgnoreSignal = true; app.Save(); bannerState = "?"; }));
            if (b == "aus") Banner("Die Licht-Steuerung ist aus. Die Tastatur leuchtet jetzt mit ihrem eingebauten Effekt.", U.Btn("Wieder einschalten", () => { cfg.LightOn = true; app.Save(); }, true));
        }
        void Banner(string s, params UIElement[] b)
        {
            var t = U.Txt(s, 14, "Text", false); t.Margin = new Thickness(0, 0, 0, 10); var w = U.Wrap(b);
            bannerBox.Children.Add(new Border { Background = U.Brush("#3B2E14"), CornerRadius = new CornerRadius(5), Margin = new Thickness(16, 14, 24, 0), Padding = new Thickness(20, 14, 20, 6), Child = U.Stack(t, w) });
        }

        public void Go(string page)
        {
            foreach (var x in scrolls) offsets[x.Key] = x.Value.VerticalOffset; scrolls.Clear(); minis.Clear();
            bool fresh = page != Page || host.Content == null; if (fresh) offsets.Clear();
            if (page != Page) { KeepDraft(); StopGrab(); draft = page == "Tasten" ? draft : null; undo = null; storeSaid = ""; bit = -1; if (later != null) later.Stop(); }
            Page = page; onTick = null; if (page == "Rad" && fresh || page == "Spiele" && fresh) app.ReadState(); bool keys = page == "Tasten" || page == "Makros"; FrameworkElement body = null; if (page == "Makros") body = MacroPage(); View.CanPaint = page == "Malen" || page == "Tasten" || page == "Makros" && macro != null; View.Hand = keys; View.Tested = page == "Tastentest" ? tested : keys ? MarkedKeys() : null;
            nav.Children.Clear(); micBtn.Visibility = app.IsOff("Mikro & Ton") ? Visibility.Collapsed : Visibility.Visible;
            for (int i = 0; i < Pages.Length; i++)
            {
                string pp = Pages[i]; if (app.IsOff(pp)) continue; bool on = pp == page;
                var ic = U.Icon(Glyphs[i], 17, on ? "Akzent" : "Leise"); ic.Width = 30; var tx = U.Txt(pp, 15, on ? "Text" : "Leise", on); tx.VerticalAlignment = VerticalAlignment.Center; var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(ic); row.Children.Add(tx);
                var b = U.Btn("", () => Go(pp)); b.Content = row; b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, Array.IndexOf(Pages, Pages.Skip(10).First(z => !app.IsOff(z))) == i ? 16 : 0, 0, 2); b.Padding = new Thickness(13, 9, 12, 9);
                System.Windows.Automation.AutomationProperties.SetName(b, pp); b.Background = on ? U.Res("Gewaehlt") : Brushes.Transparent; nav.Children.Add(b);
            }
            switch (page)
            {
                case "Malen": body = PaintPage(); break;
                case "Profile": body = SetPage(); break;
                case "Anzeigen": body = StatusPage(); break;
                case "Tasten": body = KeysPage(); break;
                case "Makros": break;
                case "Rad": body = WheelPage(); break;
                case "Mikro & Ton": body = AudioPage(); break;
                case "Kombis": body = ComboPage(); break;
                case "Spiele": body = GamesPage(); break;
                case "Tastentest": body = TestPage(); break;
                case "Wünsche": body = WishPage(); break;
                case "Einstellungen": body = SettingsPage(); break;
                default: body = LightPage(); break;
            }
            host.Content = page == "Licht" ? body : Scroller("a", body, new Thickness(16, 4, 24, 28));
            if (fresh && IsVisible && SystemParameters.ClientAreaAnimation) host.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(150)));
        }
        // Ueberschrift, Erklaerung hinter dem i, rechts die Knoepfe der Seite
        FrameworkElement Header(string info, params FrameworkElement[] right)
        {
            var d = new DockPanel { Margin = new Thickness(0, 0, 0, 14), MinHeight = 38 }; foreach (var x in right.Reverse()) { x.Margin = new Thickness(8, 0, 0, 0); x.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(x, Dock.Right); d.Children.Add(x); }
            var l = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; l.Children.Add(U.Head(Page)); if (info != "") { var i = M.Info(info); i.FontSize = 15; l.Children.Add(i); } d.Children.Add(l); return d;
        }
        ScrollViewer Scroller(string id, FrameworkElement e, Thickness pad)
        {
            e.Margin = pad; e.MaxWidth = 1120; var v = new ScrollViewer { Content = e, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
            double at; if (offsets.TryGetValue(id, out at)) v.ScrollToVerticalOffset(at); scrolls.Add(new KeyValuePair<string, ScrollViewer>(id, v)); return v;
        }

        // ---------- Licht ----------
        FrameworkElement LightPage()
        {
            TextBlock activeName = null; var p = cfg.Active; var tiles = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(-10, 0, 0, 4) };
            foreach (var x in cfg.InSet())
            {
                var q = x; bool on = q.Id == cfg.ActiveId;
                var mini = new MiniKeyboard(q); minis.Add(mini);
                var name = U.Txt(q.Name, 14, "Text", on); name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.CharacterEllipsis; if (on) activeName = name;
                var line = new DockPanel { Margin = new Thickness(0, 9, 0, 0) }; if (on) { var ok = U.Icon("\uE73E", 13, "Akzent"); ok.Margin = new Thickness(6, 1, 0, 0); DockPanel.SetDock(ok, Dock.Right); line.Children.Add(ok); } line.Children.Add(name);
                var b = U.Btn("", () => app.Activate(q.Id)); b.Content = U.Stack(mini, line); b.Padding = new Thickness(10, 10, 10, 8); b.Margin = new Thickness(0, 0, 6, 6); b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                System.Windows.Automation.AutomationProperties.SetName(b, q.Name + (on ? ", aktiv" : "")); b.Background = on ? U.Res("Gewaehlt") : Brushes.Transparent; tiles.Children.Add(b);
            }
            var nameBox = new TextBox { Text = p.Name, MaxLength = 24 };
            nameBox.LostFocus += (o, e) => { string t = nameBox.Text.Trim(); if (t != "" && t != p.Name) { p.Name = t; if (activeName != null) activeName.Text = t; app.Save(); app.BuildTray(); } };
            if (nameNew) { nameNew = false; nameBox.Loaded += (o, e) => { nameBox.Focus(); nameBox.SelectAll(); }; }
            nameBox.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Enter) Keyboard.ClearFocus(); };

            var cols = new WrapPanel();
            int need = p.Effect == "Fest" ? 1 : p.Colors.Count;
            for (int i = 0; i < need; i++)
            {
                int ii = i; var s = U.Picker(p.Colors[i], 36, c => { var l = p.Colors.ToList(); l[ii] = c; p.Colors = l; }, app.Save); s.Margin = new Thickness(0, 0, 8, 8);
                if (need > 1) s.MouseRightButtonUp += (o, e) => { var l = p.Colors.ToList(); l.RemoveAt(ii); p.Colors = l; Changed(); };
                s.ToolTip = need > 1 ? "Klick: ändern. Rechtsklick: entfernen." : "Klick: ändern"; cols.Children.Add(s);
            }
            if (p.Effect != "Fest" && p.Colors.Count < 8) cols.Children.Add(M.Icon(M.Plus, "Farbe dazu", () => { p.Colors = p.Colors.Concat(new[] { "#FFFFFF" }).ToList(); Changed(); }));
            string[][] sets = {
                new[]{"Regenbogen","#FF0000","#FF8000","#FFFF00","#00FF00","#00FFFF","#0040FF","#C000FF"}, new[]{"Lila","#6A00FF","#D000FF","#FF2FA8","#D000FF"},
                new[]{"Eis","#FFFFFF","#00D0FF","#0060FF","#00D0FF"}, new[]{"Feuer","#FF1500","#FF5A00","#FFA000","#FF2A00"}, new[]{"Neon","#FF00C8","#00E5FF","#7CFF00"}, new[]{"Sonnenuntergang","#FF3C00","#FF0080","#7A00FF"} };
            if (p.Effect != "Fest") cols.Children.Add(M.Drop("Fertige", 116, () => sets.Select(z => new Opt(z[0], z.Skip(1).SequenceEqual(p.Colors), () => { p.Colors = z.Skip(1).ToList(); Changed(); }) { Look = U.Gradient(z.Skip(1)) })));

            // Rechts: alles zum aktiven Licht. Links: die Lichter selbst.
            var nameRow = new DockPanel(); foreach (var z in new[] { M.Ghost(M.Trash, "Licht löschen", DeleteProfile), M.Ghost(M.Copy, "Licht kopieren", () => Add(p.Copy())) }) { z.Margin = new Thickness(4, 0, 0, 0); DockPanel.SetDock(z, Dock.Right); nameRow.Children.Add(z); } nameRow.Children.Add(nameBox);
            var body = U.Stack(nameRow, Space0(Slim(U.Row("Effekt", "", Pick2(p.Effect, Effects.Names, v => p.Effect = v))))); if (p.Effect == "Musik") MusicPart(body, p); if (p.Effect == "SignalRGB") SignalPart(body);
            else
            {
                if (p.Cover) CoverPart(body); else body.Children.Add(Space0(cols));
                body.Children.Add(Slim(U.Row("Farben vom Song-Cover", "Wechselt mit jedem Lied.", U.Switch(p.Cover, v => { p.Cover = v; Changed(); }))));
            }
            if (Effects.HasDirection(p.Effect)) body.Children.Add(Slim(U.Row("Richtung", "", Pick2(p.Direction, Effects.Directions.Take(p.Effect == "Kreisel" || p.Effect == "Ringe" ? 2 : 5), v => p.Direction = v))));
            body.Children.Add(Slim(U.Row("Tippen blitzt auf", "Nur die gedrückte Taste.", U.Picker(p.FlashColor, 28, c => p.FlashColor = c, app.Save), U.Switch(p.Flash, v => { p.Flash = v; app.Save(); }))));
            body.Children.Add(Slide("Helligkeit", 10, 100, p.Brightness, v => p.Brightness = v)); if (Effects.HasSpeed(p.Effect) && p.Effect != "Musik") body.Children.Add(Slide("Tempo", 1, 100, p.Speed, v => p.Speed = v));

            var plus = M.Icon(M.Plus, "Neues Licht", NewLight); var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 14) }; plus.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(plus, Dock.Right); bar.Children.Add(plus); var sd = SetDrop(); sd.Margin = new Thickness(18, 0, 0, 0); DockPanel.SetDock(sd, Dock.Right); bar.Children.Add(sd); bar.Children.Add(AllLight());
            var grid = new Grid(); grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(372) });
            grid.Children.Add(Scroller("a", U.Stack(Header(""), bar, tiles), new Thickness(16, 4, 14, 20)));
            var box = new Border { BorderBrush = U.Res("Linie"), BorderThickness = new Thickness(1, 0, 0, 0), Margin = new Thickness(6, 6, 14, 16), Child = Scroller("b", body, new Thickness(22, 0, 14, 10)) }; Grid.SetColumn(box, 1); grid.Children.Add(box);
            return grid;
        }
        static Border Slim(Border row) { row.BorderThickness = new Thickness(0); row.Padding = new Thickness(0, 7, 0, 7); return row; }
        // Auswahl zum aktiven Licht
        Button Pick2(string now, IEnumerable<string> all, Action<string> set) { return M.Choose(180, now, all.Select(n => new[] { n, n }), v => { set(v); Changed(); }); }
        void CoverPart(StackPanel body)
        {
            var row = new WrapPanel { MinHeight = 36 }; var song = U.Hint(""); Rgb[] shown = null; var old = onTick;
            onTick = () =>
            {
                if (old != null) old(); var c = en.Cover.Colors; if (c != shown) { shown = c; row.Children.Clear(); if (c != null) foreach (var x in c.Select(z => z.Hex).Distinct()) row.Children.Add(new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 8, 6), Background = U.Brush(x) }); }
                song.Text = en.Cover.Song != "" ? en.Cover.Song : en.Cover.Want ? "Gerade läuft kein Song. Solange gelten die normalen Farben." : "";
            };
            body.Children.Add(row); body.Children.Add(song);
        }
        void SignalPart(StackPanel body)
        {
            var t = U.Txt("", 14, "Text", true); t.Margin = new Thickness(0, 14, 0, 4); string say = "Die Farben kommen aus SignalRGB. Mikro, Windows-Sperre, Caps und die anderen Anzeigen legt HEX darüber. Gemalte Tasten behalten ihre Farbe."; var h = U.Hint(say); var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            int state = -1, wait = 0; bool old = false; Action fill = null; fill = () =>
            {
                row.Children.Clear(); if (!SignalBridge.Installed && !SignalBridge.Old) row.Children.Add(U.Btn("In SignalRGB einbauen", () => { try { SignalBridge.Install(); } catch (Exception ex) { MessageBox.Show(this, "Das hat nicht geklappt: " + ex.Message, App.Name); } fill(); }, true)); if (state == 1 || state == 5) row.Children.Add(U.Btn("SignalRGB neu starten", () => { try { SignalBridge.Quit(); if (SignalBridge.Old) SignalBridge.Update(); } catch (Exception) { MessageBox.Show(this, "SignalRGB lässt sich von hier nicht beenden. Rechtsklick auf das Symbol neben der Uhr, dort beenden und neu öffnen.", App.Name); return; } app.OpenSignal(); }, true)); else row.Children.Add(U.Btn("SignalRGB öffnen", app.OpenSignal));
            };
            onTick = () =>
            {
                if (wait <= 0) old = SignalBridge.Old; if (en.Signal.Fresh && !old) { if (state != 0) { state = 0; fill(); h.Text = say; } t.Text = "Verbunden, Farben kommen an"; if (wait-- <= 0) wait = 15; return; }
                if (wait-- > 0) return; wait = 15; int now = old ? 5 : !SignalBridge.Installed ? 2 : !SignalBridge.Running ? 3 : SignalBridge.NeedsRestart ? 1 : 4; if (now != state) { state = now; fill(); }
                t.Text = now == 5 ? "Neues Tastaturbild für SignalRGB" : now == 2 ? "Noch nicht eingebaut" : now == 3 ? "SignalRGB ist aus" : now == 1 ? "SignalRGB muss einmal neu starten" : "SignalRGB schickt gerade nichts";
                h.Text = now == 5 ? "Auf dem Feld sieht man dann richtige Tasten statt Punkte. Dafür startet SignalRGB einmal neu, deine anderen Lichter gehen kurz aus." : now == 1 ? "Es kennt HEX noch nicht, weil es neue Geräte nur beim Start lädt. Das Fenster zu schließen reicht nicht. Deine anderen Lichter gehen dabei kurz aus." : now == 4 ? "Schau in SignalRGB unter Geräte, ob „" + SignalBridge.Shown + "“ da und eingeschaltet ist." : say;
            };
            onTick(); body.Children.Add(t); body.Children.Add(h); body.Children.Add(row);
            body.Children.Add(Slide("Dunkle Farben aufhellen", 0, 100, cfg.Active.Lift, v => cfg.Active.Lift = v));
            body.Children.Add(Slim(U.Row("Ausschnitt verschieben", "In SignalRGB auf Beleuchtung, dann oben rechts Layout. Bei „" + SignalBridge.Shown + "“ auf das Auge klicken, dann das Feld ziehen oder an der Ecke größer machen.")));
        }
        FrameworkElement PowerSlide()
        {
            Func<int, string> say = v => v == 0 ? "normal" : v > 0 ? "+" + v : "\u2212" + -v; var num = U.Txt(say(cfg.MusicPower), 14, "Leise", false); num.Margin = new Thickness(10, 0, 0, 0);
            var s = new Slider { Minimum = -5, Maximum = 5, Value = cfg.MusicPower, TickFrequency = 1, IsSnapToTickEnabled = true, SmallChange = 1, LargeChange = 1, Foreground = Brushes.Transparent, ToolTip = "Doppelklick: zurück zur Mitte" };
            System.Windows.Automation.AutomationProperties.SetName(s, "Stärke der Musik-Effekte");
            s.ValueChanged += (o, e) => { cfg.MusicPower = (int)Math.Round(s.Value); num.Text = say(cfg.MusicPower); app.SaveSoon(); }; s.MouseDoubleClick += (o, e) => s.Value = 0;
            var line = new Grid(); line.Children.Add(new Border { Width = 2, Height = 18, Background = U.Res("Leise"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false }); line.Children.Add(s);
            var ends = new DockPanel(); var less = U.Hint("schwächer"); var more = U.Hint("stärker"); DockPanel.SetDock(more, Dock.Right); ends.Children.Add(more); ends.Children.Add(less);
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 4) }; head.Children.Add(U.Txt("Stärke", 14, "Text", true)); head.Children.Add(num); head.Children.Add(M.Info("Leise Musik wird automatisch ausgeglichen.")); return U.Stack(head, line, ends);
        }
        void MusicPart(StackPanel body, Profile p)
        {
            string tell = p.MusicStyle == "Live" ? "Bass kommt von unten, die Stimme wandert in der Mitte, die Snare schlägt an den Seiten ein und Hi-Hats laufen oben in der F-Reihe." : p.MusicStyle == "Feuer" ? "Der Bass gibt Gas. Feuer behält immer seine eigenen Farben." : p.MusicStyle == "Show" ? "Jeder Bass-Schlag löst etwas aus. Alle 16 Schläge und bei jedem Drop kommt ein neues Bild." : BeatEffects.Styles.Contains(p.MusicStyle) ? "Jeder Bass-Schlag löst etwas aus. Beim Drop rast eine helle Welle über alle Tasten." : "Die erste Farbe ist der Grund, die anderen zeigt die Musik.";
            var hear = U.Hint(""); Func<string, string> say = n => n == "auto" ? "Automatisch" : n == "alle" ? "Alle Geräusche" : MusicListener.Nice(n);
            var from = M.Drop(say(cfg.MusicSource), 180, () => new[] { "auto", "alle" }.Concat(soundApps).Concat(new[] { cfg.MusicSource }).Distinct(StringComparer.OrdinalIgnoreCase).Select(n => new Opt(say(n), n.Equals(cfg.MusicSource, StringComparison.OrdinalIgnoreCase), () => { cfg.MusicSource = n; Changed(); })));
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                List<string> l; try { l = MusicListener.Apps().Select(a => a.Name).Distinct(StringComparer.OrdinalIgnoreCase).Where(n => !NoMusic.Contains(n)).OrderBy(n => n).ToList(); } catch (Exception) { return; }
                Dispatcher.BeginInvoke(new Action(() => { soundApps = l; }));
            });
            onTick = () => { string h = en.Music.Hearing; hear.Text = !en.Music.Want ? "" : h == "" ? (cfg.MusicSource == "auto" ? "Gerade läuft keine Musik-App." : MusicListener.Nice(cfg.MusicSource) + " spielt gerade nichts ab.") : cfg.MusicSource == "alle" ? "Hört auf alles, was der PC abspielt." : "Hört gerade auf " + h + "."; };
            foreach (var x in new UIElement[] { Slim(U.Row("Stil", tell, Pick2(p.MusicStyle, Effects.MusicStyles, v => p.MusicStyle = v))), Slim(U.Row("Musik von", "", from)), hear, PowerSlide() }) body.Children.Add(x);
        }
        static List<string> soundApps = new List<string>();
        static readonly HashSet<string> NoMusic = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "wallpaper64", "wallpaper32", "SignalRgb", "MedalEncoder", "claude", "steam", "ShellExperienceHost", "svchost", "audiodg" };
        void Changed() { app.Save(); Go(Page); }
        void Add(Profile n) { cfg.Profiles = cfg.Profiles.Concat(new[] { n }).ToList(); var s = cfg.Set(); if (s != null) s.Items.Add(n.Id); app.Activate(n.Id); }
        // Eigenes Licht: beginnt schlicht in Lila und landet gleich im gewaehlten Profil. Danach geht es auf der Lichtseite weiter.
        bool nameNew;
        void NewLight()
        {
            int n = 1; string name = "Mein Licht"; while (cfg.Profiles.Any(x => x.Name == name)) name = "Mein Licht " + ++n;
            Add(new Profile { Name = name, Effect = "Fest", Colors = new List<string> { "#9000FF" } }); nameNew = true; Go("Licht");
        }
        void DeleteProfile()
        {
            if (cfg.Profiles.Count < 2) { MessageBox.Show(this, "Ein Licht muss übrig bleiben.", App.Name); return; }
            if (MessageBox.Show(this, "Licht „" + cfg.Active.Name + "“ wirklich löschen?", App.Name, MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            string id = cfg.Active.Id; cfg.Profiles = cfg.Profiles.Where(x => x.Id != id).ToList(); cfg.Games = cfg.Games.Where(x => x.ProfileId != id).ToList(); foreach (var s in cfg.Sets) s.Items.Remove(id); app.Activate(cfg.InSet()[0].Id);
        }
        // ---------- Profile ----------
        Button SetDrop()
        {
            var now = cfg.Set(); return M.Drop(now == null ? "Alle Lichter" : now.Name, 190, () => new[] { new Opt("Alle Lichter", now == null, () => app.UseSet("")) }.Concat(cfg.Sets.Select(z => new Opt(z.Name, z == now, () => app.UseSet(z.Id))))
                .Concat(new[] { Page == "Profile" ? new Opt("Neues Profil", false, NewSet, M.Plus, "Eigene") : new Opt("Profile ändern", false, () => Go("Profile"), M.Edit, "Eigene") }), "\uE81E");
        }
        void NewSet()
        {
            int n = cfg.Sets.Count + 1; string name; do name = "Profil " + n++; while (cfg.Sets.Any(x => x.Name == name));
            var s = new LightSet { Id = Guid.NewGuid().ToString("N").Substring(0, 8), Name = name, Items = new List<string> { cfg.ActiveId } }; cfg.Sets.Add(s); app.UseSet(s.Id);
        }
        void Toggle(LightSet s, string id)
        {
            if (!s.Items.Remove(id)) s.Items.Add(id); else if (!cfg.Profiles.Any(p => s.Items.Contains(p.Id))) s.Items.Add(id);     // eins bleibt immer drin
            app.UseSet(s.Id);
        }
        FrameworkElement SetPage()
        {
            var set = cfg.Set(); var drop = SetDrop(); var page = U.Stack(Header("Pack in ein Profil nur die Lichter, die du willst. Fn + Pfeil links / rechts schaltet dann nur noch durch diese. Die Zahl zeigt die Reihenfolge.", drop, U.Btn("Neues Profil", NewSet)));
            if (set == null) { page.Children.Add(Lead(cfg.Sets.Count == 0 ? "Noch kein Profil. Mach dir oben rechts eins." : "Such dir oben rechts ein Profil aus.")); return page; }
            var name = new TextBox { Text = set.Name, MaxLength = 24, Width = 260 }; Action rename = () => { string t = name.Text.Trim(); if (t != "" && t != set.Name) { set.Name = t; app.Save(); app.BuildTray(); ((TextBlock)((DockPanel)drop.Content).Children.Cast<UIElement>().Last()).Text = t; } };
            name.LostFocus += (o, e) => { if (Page == "Profile") rename(); }; name.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Enter) rename(); };
            var del = M.Icon(M.Trash, "Profil löschen", () => { if (MessageBox.Show(this, "Profil „" + set.Name + "“ löschen? Die Lichter selbst bleiben.", App.Name, MessageBoxButton.YesNo) != MessageBoxResult.Yes) return; cfg.Sets.Remove(set); app.UseSet(""); }); del.Margin = new Thickness(10, 0, 0, 0);
            var edit = U.Wrap(name, del); edit.Margin = new Thickness(0, 0, 0, 10); page.Children.Add(edit); page.Children.Add(Lead("Klick an, was rein soll.")); var tiles = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5, Margin = new Thickness(-10, 0, 0, 4) }; var order = cfg.InSet().Select(p => p.Id).ToList();
            foreach (var x in cfg.Profiles)
            {
                var q = x; int at = order.IndexOf(q.Id); bool on = at >= 0; var mini = new MiniKeyboard(q) { Opacity = on ? 1 : 0.35 }; minis.Add(mini);
                var label = U.Txt(q.Name, 14, on ? "Text" : "Leise", on); label.TextWrapping = TextWrapping.NoWrap; label.TextTrimming = TextTrimming.CharacterEllipsis; var line = new DockPanel { Margin = new Thickness(0, 9, 0, 0) };
                if (on) { var nr = U.Txt((at + 1).ToString(), 14, "Akzent", true); nr.Margin = new Thickness(6, 0, 0, 0); DockPanel.SetDock(nr, Dock.Right); line.Children.Add(nr); } line.Children.Add(label);
                var b = U.Btn("", () => Toggle(set, q.Id)); b.Content = U.Stack(mini, line); b.Padding = new Thickness(10, 10, 10, 8); b.Margin = new Thickness(0, 0, 6, 6); b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                System.Windows.Automation.AutomationProperties.SetName(b, q.Name + (on ? ", dabei" : ", nicht dabei")); b.Background = on ? U.Res("Gewaehlt") : Brushes.Transparent; tiles.Children.Add(b);
            }
            var pic = new Border { Background = U.Res("Flaeche"), CornerRadius = new CornerRadius(5), Child = new System.Windows.Shapes.Rectangle { Stroke = U.Res("Linie"), StrokeThickness = 1, RadiusX = 5, RadiusY = 5 } };
            var sign = U.Icon(M.Plus, 18, "Leise"); sign.HorizontalAlignment = HorizontalAlignment.Center; var face = new Grid(); face.Children.Add(new MiniKeyboard(cfg.Profiles[0]) { Opacity = 0 }); face.Children.Add(pic); face.Children.Add(sign);     // so hoch wie die anderen Kacheln
            var text = U.Txt("Eigenes Licht", 14, "Leise", false); text.Margin = new Thickness(0, 9, 0, 0);
            var own = U.Btn("", NewLight); own.Content = U.Stack(face, text); own.Padding = new Thickness(10, 10, 10, 8); own.Margin = new Thickness(0, 0, 6, 6); own.HorizontalContentAlignment = HorizontalAlignment.Stretch; own.Background = Brushes.Transparent;
            System.Windows.Automation.AutomationProperties.SetName(own, "Eigenes Licht erstellen"); tiles.Children.Add(own);
            page.Children.Add(tiles); return page;
        }
        // Dieselbe Helligkeit wie Fn + Pfeil hoch / runter
        TextBlock allLight;
        FrameworkElement AllLight()
        {
            allLight = U.Txt(cfg.Light + " %", 15, "Text", true); allLight.Width = 52; allLight.TextAlignment = TextAlignment.Center; allLight.VerticalAlignment = VerticalAlignment.Center;
            var less = U.Btn("\u2212", () => app.SetLight((cfg.Light + 9) / 10 * 10 - 10)); var more = U.Btn("+", () => app.SetLight(cfg.Light / 10 * 10 + 10)); foreach (var b in new[] { less, more }) { b.Margin = new Thickness(0); b.Width = 38; b.Height = 36; b.Padding = new Thickness(0, 5, 0, 7); }
            System.Windows.Automation.AutomationProperties.SetName(less, "Dunkler"); System.Windows.Automation.AutomationProperties.SetName(more, "Heller");
            var row = new StackPanel { Orientation = Orientation.Horizontal }; var pic = U.Icon(M.Sun, 18, "Leise"); pic.Margin = new Thickness(0, 0, 12, 0); foreach (var x in new UIElement[] { pic, less, allLight, more, M.Info("Helligkeit der ganzen Tastatur. Geht auch mit Fn + Pfeil hoch / runter oder mit dem Rad im Helligkeits-Modus.") }) row.Children.Add(x); return row;
        }
        FrameworkElement Slide(string title, int min, int max, int val, Action<int> live)
        {
            var num = U.Txt(val.ToString(), 14, "Leise", false); var s = new Slider { Minimum = min, Maximum = max, Value = val };
            s.ValueChanged += (o, e) => { int v = (int)Math.Round(s.Value); num.Text = v.ToString(); live(v); app.SaveSoon(); };
            var head = new StackPanel { Orientation = Orientation.Horizontal }; var h = U.Txt(title, 14, "Text", true); h.Margin = new Thickness(0, 0, 10, 0); head.Children.Add(h); head.Children.Add(num); head.Margin = new Thickness(0, 16, 0, 4);
            return U.Stack(head, s);
        }

        // ---------- Malen ----------
        StackPanel PaintPage()
        {
            var p = cfg.Active; var colors = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            foreach (var c in new[] { "#9000FF", "#C800FF", "#FF00C8", "#FF0000", "#FF7A00", "#FFE600", "#00FF40", "#00FFB0", "#00E5FF", "#0060FF", "#FFFFFF" })
            { string cc = c; var s = U.Swatch(c, 34); s.Margin = new Thickness(0, 0, 8, 8); s.Click += (o, e) => { brush = cc; erase = false; Go("Malen"); }; colors.Children.Add(s); }
            var cur = U.Picker(brush, 56, c => { brush = c; erase = false; }, () => Go("Malen")); cur.ToolTip = "Deine Farbe, klicken zum Mischen"; cur.Margin = new Thickness(0, 0, 18, 8); cur.Opacity = erase ? 0.35 : 1;
            var tools = U.Wrap(M.Icon("\uED63", "Pinsel", () => { erase = false; Go("Malen"); }, !erase), M.Icon("\uE75C", "Radierer: Die Taste folgt wieder dem Effekt", () => { erase = true; Go("Malen"); }, erase),
                M.Drop(erase ? "Bereich radieren" : "Bereich füllen", 190, () => Layout.Groups.Select(g => new Opt(g.Key, false, () => { PaintKeys(g.Value); app.Save(); Go("Malen"); })), "\uE771"));
            if (p.Paint.Count > 0) tools.Children.Add(M.Icon(M.Trash, "Alles Gemalte entfernen (" + p.Paint.Count + " Tasten)", () => { p.Paint = new Dictionary<string, string>(); app.Save(); Go("Malen"); }));
            var line = new DockPanel { Margin = new Thickness(0, 4, 0, 14) }; DockPanel.SetDock(cur, Dock.Left); line.Children.Add(cur); line.Children.Add(colors); return U.Stack(Header("Gemalte Tasten behalten ihre Farbe, alle anderen folgen dem Effekt. Du malst im Licht „" + p.Name + "“."), Lead("Farbe wählen, dann oben über die Tasten ziehen."), line, tools);
        }
        void PaintKeys(IEnumerable<string> ids)
        {
            var d = new Dictionary<string, string>(cfg.Active.Paint); foreach (var i in ids) if (erase) d.Remove(i); else d[i] = brush; cfg.Active.Paint = d;
        }

        // ---------- Anzeigen ----------
        StackPanel StatusPage()
        {
            var style = M.Choose(130, cfg.MicStyle, new[] { new[] { "F5", "Nur F5" }, new[] { "F-Reihe", "F-Reihe" }, new[] { "Alles", "Alles" } }, v => { cfg.MicStyle = v; app.Save(); Go("Anzeigen"); en.Test("mic"); });
            return U.Stack(Header("Die Tastatur zeigt dir, was gerade an, gesperrt oder stumm ist. Das Auge führt es dir 3 Sekunden vor."),
                U.Panel(
                U.KeyRow(U.Cap("F5", cfg.MicColor), "Mikro ist stumm", "Umschalten mit Fn + F5.", Demo("mic"), style, Pick(cfg.MicColor, c => cfg.MicColor = c), U.Switch(cfg.MicOn, v => { cfg.MicOn = v; app.Save(); })),
                U.KeyRow(U.Cap("F9", cfg.SoundColor), "Ton ist stumm", "Umschalten mit Fn + F9.", Demo("sound"), Pick(cfg.SoundColor, c => cfg.SoundColor = c), U.Switch(cfg.SoundOn, v => { cfg.SoundOn = v; app.Save(); })),
                U.KeyRow(U.Cap("Win", cfg.WinLockColor), "Windows-Taste ist gesperrt", "Leuchtet kurz beim Sperren und wenn du die gesperrte Taste drückst. Umschalten mit Fn + Windows.", Demo("winlock"), Pick(cfg.WinLockColor, c => cfg.WinLockColor = c), U.Switch(cfg.WinLockOn, v => { cfg.WinLockOn = v; app.Save(); })),
                U.KeyRow(U.Cap("Caps", cfg.CapsColor), "Caps Lock ist an", "", Demo("caps"), M.Choose(130, cfg.CapsLetters ? "a" : "", new[] { new[] { "", "Nur Caps" }, new[] { "a", "Alle Buchstaben" } }, v => { cfg.CapsLetters = v == "a"; app.Save(); Go("Anzeigen"); }), Pick(cfg.CapsColor, c => cfg.CapsColor = c), U.Switch(cfg.CapsOn, v => { cfg.CapsOn = v; app.Save(); })),
                U.KeyRow(U.Cap("Num", cfg.NumColor), "Num Lock ist an", "", Pick(cfg.NumColor, c => cfg.NumColor = c), U.Switch(cfg.NumOn, v => { cfg.NumOn = v; app.Save(); })),
                U.KeyRow(U.Cap("1 – 0", cfg.VolumeColor), "Lautstärke-Balken", "Drehst du am Rad, zeigen die Zahlen kurz, wie laut es ist.", Demo("volume"), Pick(cfg.VolumeColor, c => cfg.VolumeColor = c), U.Switch(cfg.VolumeBar, v => { cfg.VolumeBar = v; app.Save(); })),
                U.KeyRow(U.Icon("\uE7F4", 20, "Leise"), "Hinweis auf dem Bildschirm", "Kurz unten in der Mitte. Über Spielen nur im randlosen Fenstermodus sichtbar.", M.Ghost(M.Eye, "Zeigen", () => app.Osd.Say("Mikro stumm", "#FF3040")), U.Switch(cfg.Overlay, v => { cfg.Overlay = v; app.Save(); }))));
        }
        Button Pick(string hex, Action<string> set) { return U.Picker(hex, 28, set, () => { app.Save(); Go("Anzeigen"); }); }
        Button Demo(string what) { return M.Ghost(M.Eye, "Zeigen", () => en.Test(what)); }
        static TextBlock Note(string s) { var t = U.Hint(s); t.Margin = new Thickness(0, 14, 0, 0); t.MaxWidth = 640; t.HorizontalAlignment = HorizontalAlignment.Left; return t; }

        // ---------- Mikro & Ton ----------
        StackPanel AudioPage()
        {
            var micText2 = U.Txt("", 16, "Text", true); var micPic = U.Icon("", 22, "Text"); micPic.Margin = new Thickness(0, 0, 14, 0); var ml = new StackPanel { Orientation = Orientation.Horizontal }; ml.Children.Add(micPic); ml.Children.Add(micText2); var mic = U.Btn("", audio.ToggleMic); mic.Content = ml; mic.Padding = new Thickness(20, 14, 24, 15); mic.Margin = new Thickness(0, 2, 0, 14); mic.HorizontalAlignment = HorizontalAlignment.Left; mic.ToolTip = "Klick: Mikro stumm oder an";
            var vol = new Slider { Minimum = 0, Maximum = 100, Value = audio.Volume * 100, Width = 280 }; var vt = U.Hint(""); vt.Width = 40; vt.TextAlignment = TextAlignment.Right; bool busy = false; vol.ValueChanged += (o, e) => { if (!busy) audio.SetVolume((float)(vol.Value / 100)); }; var mute = M.Icon("", "Ton stumm oder an", audio.ToggleSound); var muteIcon = (TextBlock)mute.Content;
            onTick = () =>
            {
                micText2.Text = !audio.HasMic ? "Kein Mikro gefunden" : audio.MicMuted ? "Mikro ist stumm" : "Mikro ist an"; micPic.Text = audio.MicMuted ? "\uEC54" : "\uE720"; mic.Background = U.Res(audio.MicMuted ? "Rot" : "Erhoben"); muteIcon.Text = audio.SoundMuted ? "\uE74F" : "\uE767"; mute.Background = U.Res(audio.SoundMuted ? "Rot" : "Erhoben");
                if (!vol.IsMouseCaptureWithin) { busy = true; vol.Value = audio.Volume * 100; busy = false; } vt.Text = Math.Round(audio.Volume * 100) + " %";
            };
            onTick(); Func<Mic, bool> used = m => cfg.MicIds.Contains(m.Id) || cfg.MicIds.Count == 0 && m.Auto; int n = audio.Mics.Count(used); var first = audio.Mics.FirstOrDefault(used);
            var pick = M.Drop(n == 0 ? "Keins" : n == 1 ? first.Name : n + " Mikros", 320, () => audio.Mics.Select(m => new Opt(m.Name + (m.IsDefault ? "  (Standard)" : ""), used(m), () =>
            {
                var l = cfg.MicIds.Count == 0 ? audio.Mics.Where(z => z.Auto).Select(z => z.Id).ToList() : cfg.MicIds.ToList(); if (!l.Remove(m.Id)) l.Add(m.Id); cfg.MicIds = l; app.Save(); audio.Refresh(); Dispatcher.BeginInvoke(new Action(() => { if (Page == "Mikro & Ton") Go(Page); }), DispatcherPriority.Background);
            })), "\uE720");
            return U.Stack(Header("Schaltet das Mikro direkt in Windows stumm. Dann hört dich kein Programm mehr, auch Discord nicht."), mic,
                U.Panel(U.Row("Welches Mikro", "Diese Mikros werden stumm.", pick), U.KeyRow(U.Caps("Fn + F5"), "Schaltet das Mikro", "Klappt auch im Spiel. Reagiert die Taste nicht, einmal neu anlernen.", M.Ghost(M.Reload, "Neu anlernen: danach Fn + F5 drücken", () => { app.Osd.Say("Jetzt Fn + F5 drücken", "#FFFFFF"); app.Learn(ok => app.Osd.Say(ok ? "Gelernt" : "Kein Signal angekommen", ok ? "#30E080" : "#FF3040")); }), U.Switch(cfg.MicKeyOn, v => { cfg.MicKeyOn = v; app.Save(); })),
                U.Row("Lautstärke", "", vol, vt, mute, M.Ghost("\uE713", "Windows-Toneinstellungen", () => App.Open("ms-settings:sound"))),
                U.Row("Musik", "", M.Icon("\uE892", "Voriges Lied", () => App.Media(0xB1)), M.Icon(M.Play, "Play / Pause", () => App.Media(0xB3)), M.Icon("\uE893", "Nächstes Lied", () => App.Media(0xB0)))));
        }

        // ---------- Kombis ----------
        public static readonly string[][] Combos = {
            // Bereich, Tasten, Was passiert, Tasten-Ids
            new[]{"Licht","Fn + Pfeil hoch / runter","Ganze Tastatur heller oder dunkler","Fn Up Down"}, new[]{"Licht","Fn + Pfeil links / rechts","Voriges oder nächstes Licht aus deinem Profil","Fn Left Right"},
            new[]{"Licht","Rad","Im Helligkeits-Modus: heller oder dunkler",""}, new[]{"Licht","Knopf am Rad","Rad umschalten: Lautstärke, Musik, Helligkeit, eigene Funktion",""},
            new[]{"Musik und Ton","Fn + F6","Play / Pause","Fn F6"}, new[]{"Musik und Ton","Fn + F7","Voriges Lied","Fn F7"}, new[]{"Musik und Ton","Fn + F8","Nächstes Lied","Fn F8"},
            new[]{"Musik und Ton","Fn + F9","Ton stumm","Fn F9"}, new[]{"Musik und Ton","Fn + F10","Leiser","Fn F10"}, new[]{"Musik und Ton","Fn + F11","Lauter","Fn F11"},
            new[]{"Zocken und Aufnehmen","Fn + F1","Xbox Game Bar öffnen","Fn F1"}, new[]{"Zocken und Aufnehmen","Fn + F2","Foto vom Spiel","Fn F2"}, new[]{"Zocken und Aufnehmen","Fn + F3","Letzte 30 Sekunden speichern","Fn F3"},
            new[]{"Zocken und Aufnehmen","Fn + F4","Aufnahme starten oder stoppen","Fn F4"}, new[]{"Zocken und Aufnehmen","Fn + F5","Mikro stumm oder an","Fn F5"}, new[]{"Zocken und Aufnehmen","Fn + F12","Tarnmodus: versteckt Fenster und schaltet stumm","Fn F12"},
            new[]{"Zocken und Aufnehmen","Fn + Caps","Speed Tap an oder aus: Bei A und D zählt nur die neuere Taste","Fn Caps"}, new[]{"Zocken und Aufnehmen","Fn + Windows","Windows-Taste sperren, damit du nicht aus dem Spiel fliegst","Fn Win"},
            new[]{"Tastatur","Fn + Einfg","Rollen (ScrLk), brauchst du fast nie","Fn Ins"}, new[]{"Tastatur","Fn + Entf","Pause-Taste, brauchst du fast nie","Fn Del"},
            new[]{"Tastatur","Fn + Bild hoch","Pos1: an den Anfang springen","Fn PgUp"}, new[]{"Tastatur","Fn + Bild runter","Ende: ans Ende springen","Fn PgDn"}, new[]{"Tastatur","Fn + P","Druck: Bildschirmfoto","Fn P"},
            new[]{"Tastatur","Fn + ´","F-Reihe umschalten: Sonderfunktionen dann ohne Fn","Fn ´"}, new[]{"Tastatur","Fn + linke Alt","Makro aufnehmen, nochmal drücken zum Beenden","Fn LAlt"},
            new[]{"Tastatur","Fn + 1 bis 6","Gespeichertes Tastatur-Profil wählen (6 = Standard)","Fn 1 2 3 4 5 6"}, new[]{"Tastatur","Fn + 8, 9, 0","Zwischen Bluetooth-Geräten wechseln","Fn 8 9 0"},
            new[]{"Tastatur","Fn + Esc halten","Setzt die Tastatur zurück. Vorsicht!","Fn Esc"},
            new[]{"Windows","Win + Umschalt + S","Ausschnitt vom Bildschirm kopieren","Win LShift S"}, new[]{"Windows","Win + V","Alles zuletzt Kopierte anzeigen","Win V"}, new[]{"Windows","Win + .","Emojis","Win ."},
            new[]{"Windows","Alt + Tab","Zwischen Programmen wechseln","LAlt Tab"}, new[]{"Windows","Win + D","Desktop zeigen","Win D"}, new[]{"Windows","Win + L","PC sperren","Win L"},
            new[]{"Windows","Ctrl + Umschalt + Esc","Task-Manager, wenn etwas hängt","LCtrl LShift Esc"}, new[]{"Windows","Ctrl + Umschalt + T","Geschlossenen Browser-Tab zurückholen","LCtrl LShift T"},
        };
        string search = "";
        StackPanel ComboPage()
        {
            var results = new StackPanel(); var box = new TextBox { Text = search, Width = 220, Height = 36 }; System.Windows.Automation.AutomationProperties.SetName(box, "Suchen");
            Action fill = () =>
            {
                results.Children.Clear(); string s = search.Trim().ToLowerInvariant(); int found = 0;
                var all = Combos.Concat(cfg.Own.Select(o => new[] { "Meine eigenen", o.Keys, o.Text, "" }));
                foreach (var g in all.Where(c => s == "" || (c[0] + c[1] + c[2]).ToLowerInvariant().Contains(s)).GroupBy(c => c[0]))
                {
                    results.Children.Add(U.Small(g.Key)); var w = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-10, 0, 0, 0) };
                    foreach (var c in g)
                    {
                        found++; var cc = c; var k = U.Caps(c[1]); var t = U.Txt(c[2], 14, "Text", false); t.VerticalAlignment = VerticalAlignment.Center; var line = new Grid(); line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(212) }); line.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(t, 1); line.Children.Add(k); line.Children.Add(t);
                        var b = U.Btn("", () => { if (cc[3] != "") en.ShowKeys(cc[3].Split(' '), 4); }); b.Content = line; b.Margin = new Thickness(0, 0, 12, 0); b.Padding = new Thickness(10, 6, 10, 6); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; System.Windows.Automation.AutomationProperties.SetName(b, c[1] + ": " + c[2]); b.Background = Brushes.Transparent;
                        if (c[0] == "Meine eigenen") { b.ToolTip = "Rechtsklick: löschen"; b.MouseRightButtonUp += (o, e) => { cfg.Own = cfg.Own.Where(z => !(z.Keys == cc[1] && z.Text == cc[2])).ToList(); app.Save(); Go("Kombis"); }; }
                        w.Children.Add(b);
                    }
                    results.Children.Add(w);
                }
                if (found == 0) results.Children.Add(Note("Nichts gefunden. Versuch es mit einem anderen Wort, zum Beispiel „Mikro“ oder „Foto“."));
            };
            box.TextChanged += (o, e) => { search = box.Text; fill(); }; fill();
            var ok = new TextBox { Width = 170 }; var ot = new TextBox { Width = 300 };
            var add = M.Icon(M.Plus, "Merken", () => { if (ok.Text.Trim() == "" || ot.Text.Trim() == "") return; cfg.Own = cfg.Own.Concat(new[] { new OwnCombo { Keys = ok.Text.Trim(), Text = ot.Text.Trim() } }).ToList(); app.Save(); Go("Kombis"); });
            return U.Stack(Header("Klick eine Kombi an, dann leuchten genau diese Tasten 4 Sekunden lang auf deiner Tastatur.", U.Icon("\uE721", 16, "Leise"), box), results,
                U.Small("Eigene merken"), U.Wrap(U.Stack(U.Hint("Tasten"), ok), Space(U.Stack(U.Hint("Was macht sie?"), ot)), Space(U.Stack(U.Hint(" "), add))));
        }
        static FrameworkElement Space(FrameworkElement e) { e.Margin = new Thickness(10, 0, 0, 0); return e; }

        // ---------- Spiele ----------
        static readonly HashSet<string> NoGame = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "chrome", "opera", "msedge", "firefox", "brave", "Discord", "DiscordPTB", "Spotify", "OneDrive", "Taskmgr", "powershell", "WindowsTerminal", "cmd", "crosvm", "notepad", "steam", "EpicGamesLauncher", "MedalEncoder", "Medal", "obs64" };
        void AddGame(string process)
        {
            if (!cfg.Games.Any(g => g.Process.Equals(process, StringComparison.OrdinalIgnoreCase))) { cfg.Games = cfg.Games.Concat(new[] { new GameRule { Process = process, ProfileId = cfg.Profiles.Any(p => p.Id == "zocken") ? "zocken" : cfg.ActiveId } }).ToList(); app.Save(); } Go("Spiele");
        }
        StackPanel GamesPage()
        {
            Func<IEnumerable<Opt>> open = () => App.RunningPrograms().Where(n => !NoGame.Contains(n) && !cfg.Games.Any(g => g.Process.Equals(n, StringComparison.OrdinalIgnoreCase))).Select(n => new Opt(MusicListener.Nice(n), false, () => AddGame(n), "\uE7FC", "Gerade offen"))
                .Concat(new[] { new Opt("Datei wählen …", false, () => { string f = FileDialog("Welches Spiel?", "Programme|*.exe"); if (f != null) AddGame(Path.GetFileNameWithoutExtension(f)); }, "\uE8B7", "Nicht dabei?") });
            var s = U.Stack(Header("Ist das Spiel vorne, stellt HEX Licht und Speed Tap so ein. Danach ist alles wieder wie vorher.", M.Drop("Spiel hinzufügen", 190, open, M.Plus, null, cfg.Games.Count == 0)));
            if (cfg.Games.Count == 0) s.Children.Add(Lead("Noch kein Spiel. HEX merkt sich jedes, das du hinzufügst.")); var rows = new List<UIElement>();
            foreach (var x in cfg.Games)
            {
                var g = x; Action keep = () => { app.Save(); Go("Spiele"); }; var now = cfg.Profiles.FirstOrDefault(p => p.Id == g.ProfileId);
                rows.Add(U.Row(MusicListener.Nice(g.Process), "", M.Drop(now == null ? "Licht bleibt" : now.Name, 200, () => new[] { new Opt("Licht bleibt", now == null, () => { g.ProfileId = ""; keep(); }, M.Sun) }.Concat(cfg.Profiles.Select(p => new Opt(p.Name, p == now, () => { g.ProfileId = p.Id; keep(); }) { Look = U.Gradient(p.Colors) })), M.Sun, now == null ? null : U.Gradient(now.Colors)),
                    M.Choose(190, g.Tap.ToString(), new[] { new[] { "0", "Speed Tap bleibt" }, new[] { "1", "Speed Tap an" }, new[] { "2", "Speed Tap aus" } }, v => { g.Tap = int.Parse(v); keep(); }), M.Ghost(M.Trash, "Entfernen", () => { cfg.Games = cfg.Games.Where(z => z != g).ToList(); keep(); })));
            }
            if (rows.Count > 0) s.Children.Add(U.Panel(rows.ToArray())); s.Children.Add(TapPanel()); return s;
        }

        // ---------- Tastentest ----------
        StackPanel TestPage()
        {
            var info = U.Txt("", 16, "Text", true); int total = Layout.Keys.Count(k => k.Scan != "");
            onTick = () => info.Text = tested.Count + " von " + total + " Tasten geprüft, " + strokes + " Anschläge" + (lastKeyName == "" ? "" : ", zuletzt: " + lastKeyName);
            onTick();
            return U.Stack(Header("Geprüfte Tasten bekommen oben einen Punkt. So siehst du, ob eine klemmt oder doppelt auslöst. Fn und das ROG-Logo melden sich nicht beim PC. Gespeichert wird nichts.", M.Icon(M.Reload, "Von vorn", () => { tested.Clear(); strokes = 0; lastKeyName = ""; })), Lead("Drück jede Taste einmal."), info);
        }
        static FrameworkElement Gap(FrameworkElement e) { e.Margin = new Thickness(0, 0, 0, 14); return e; }
        static FrameworkElement Space0(FrameworkElement e) { e.Margin = new Thickness(0, 12, 0, 0); if (!(e is Border)) e.HorizontalAlignment = HorizontalAlignment.Left; return e; }
        public void KeyEvent(int key, bool isDown)
        {
            if (isDown) { if (down.Add(key) && Page == "Tastentest") { strokes++; tested.Add(key); lastKeyName = Layout.Keys[key].Label == "" ? "Leertaste" : Layout.Keys[key].Label; } } else down.Remove(key);
        }

        // ---------- Wuensche ----------
        StackPanel WishPage()
        {
            string file = app.WishFile; string old = File.Exists(file) ? File.ReadAllText(file) : "";
            var box = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 90, MaxWidth = 700, HorizontalAlignment = HorizontalAlignment.Left, Width = 700 };
            var list = U.Txt(old.Trim(), 14, "Text", false);
            return U.Stack(Header("Sag Claude danach einfach „Schau in meine Wünsche“, dann wird es eingebaut."), Lead("Was soll HEX noch können?"), box,
                Space0(U.Wrap(U.Btn("Speichern", () =>
                {
                    if (box.Text.Trim() == "") return;
                    try { File.AppendAllText(file, "- (" + DateTime.Now.ToString("dd.MM.yyyy HH:mm") + ") " + box.Text.Trim() + Environment.NewLine); Go("Wünsche"); }
                    catch (IOException) { MessageBox.Show(this, "Konnte nicht speichern. Ist die Datei gerade woanders offen?", App.Name); }
                }, true), M.Icon(M.Copy, "Alles kopieren", () => { try { Clipboard.SetText(File.Exists(file) ? File.ReadAllText(file) : box.Text); } catch (Exception) { } }))),
                Space0(list));
        }

        // ---------- Einstellungen ----------
        StackPanel SettingsPage()
        {
            string bat = en.Battery < 0 ? "Nicht lesbar" : en.Battery + " %" + (en.Charging ? ", lädt" : ""); var logos = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            for (int i = 0; i < Logos.Ids.Length; i++)
            {
                string id = Logos.Ids[i]; var b = U.Btn("", () => { app.SetLogo(id); LogoIcon(); Go("Einstellungen"); }); b.Content = new Mask { Width = 56, Height = 56, Logo = id }; b.Padding = new Thickness(9); b.BorderThickness = new Thickness(2); b.Background = cfg.Logo == id ? U.Res("Erhoben") : Brushes.Transparent; b.BorderBrush = cfg.Logo == id ? U.Brush("#A03BFF") : Brushes.Transparent; b.ToolTip = Logos.Names[i]; System.Windows.Automation.AutomationProperties.SetName(b, "Logo " + Logos.Names[i]); logos.Children.Add(b);
            }
            var cats = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) }; foreach (var n in Switchable)
            {
                string c = n; bool off = app.IsOff(c); var ic = U.Icon(Glyphs[Array.IndexOf(Pages, c)], 16, off ? "Leise" : "Text"); ic.Width = 26; var tx = U.Txt(c, 14, off ? "Leise" : "Text", !off); tx.VerticalAlignment = VerticalAlignment.Center; var l = new StackPanel { Orientation = Orientation.Horizontal }; l.Children.Add(ic); l.Children.Add(tx); var state = U.Hint(off ? "aus" : "an"); state.Margin = new Thickness(10, 0, 0, 0); state.VerticalAlignment = VerticalAlignment.Center; l.Children.Add(state);
                var b = U.Btn("", () => { app.SetOff(c, !off); Go("Einstellungen"); }); b.Content = l; b.Margin = new Thickness(0, 0, 8, 8); b.Background = off ? Brushes.Transparent : U.Res("Gewaehlt"); b.BorderThickness = new Thickness(1); b.BorderBrush = U.Res("Linie"); b.ToolTip = off ? "Klick: anschalten" : "Klick: ausschalten"; System.Windows.Automation.AutomationProperties.SetName(b, "Kategorie " + c); cats.Children.Add(b);
            }
            var ct = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 10) }; ct.Children.Add(U.Txt("Kategorien", 15, "Text", true)); ct.Children.Add(M.Info("Klick eine aus, die du nicht brauchst: Sie verschwindet links und ihre Funktion ruht. Gespeichertes bleibt erhalten."));
            return U.Stack(Header(""), logos, ct, cats,
                U.Panel(
                U.Row("Mit Windows starten", "Startet still im Hintergrund, unten rechts neben der Uhr.", U.Switch(App.Autostart, v => { App.Autostart = v; })),
                U.Row("HEX steuert das Licht", "Aus: Die Tastatur zeigt ihr gespeichertes Licht.", U.Switch(cfg.LightOn, v => { cfg.LightOn = v; app.Save(); })),
                U.Row("Licht aus, wenn ich weg bin", "Geht beim nächsten Tastendruck wieder an.", M.Choose(150, cfg.IdleMinutes.ToString(), new[] { 0, 5, 15, 30 }.Select(m => new[] { m.ToString(), m == 0 ? "Nie" : "Nach " + m + " Min" }), v => { cfg.IdleMinutes = int.Parse(v); app.Save(); Go("Einstellungen"); })),
                StoreRow(),
                U.Row("Licht mit Fn + Pfeilen", "Hoch und runter: heller und dunkler. Links und rechts: Licht wechseln.", U.Switch(cfg.FnArrows, v => { cfg.FnArrows = v; app.Save(); })),
                U.Row("Licht mit Ctrl + Umschalt + Bild hoch / runter", "", U.Switch(cfg.Hotkeys, v => { cfg.Hotkeys = v; app.Save(); app.ApplyHotkeys(); }))),
                U.Panel(
                U.Row("Trotz SignalRGB steuern", "Kann flackern. Besser die Tastatur in SignalRGB ausschalten.", M.Ghost("\uE8A7", "SignalRGB öffnen", app.OpenSignal), U.Switch(cfg.IgnoreSignal, v => { cfg.IgnoreSignal = v; app.Save(); bannerState = "?"; })),
                U.Row("Akku", "!" + bat, M.Ghost(M.Reload, "Neu lesen", () => { app.ReadBattery(() => { if (Page == "Einstellungen") Go("Einstellungen"); }); })),
                FirmwareRow(),
                U.Row("Fertige Lichter zurückholen", "Fügt gelöschte Standard-Lichter wieder hinzu. Deine eigenen bleiben.", M.Icon("\uE777", "Zurückholen", () => { var miss = Config.Defaults().Where(d => !cfg.Profiles.Any(p => p.Id == d.Id)); cfg.Profiles = cfg.Profiles.Concat(miss).ToList(); cfg.SetId = ""; app.Save(); app.BuildTray(); Go("Licht"); })),
                U.Row("HEX ganz beenden", "Schließen mit X lässt es im Hintergrund weiterlaufen.", M.Icon("\uE7E8", "Beenden", app.Quit))));
        }
    }
}
