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
        public static readonly string[] Pages = { "Licht", "Profile", "Malen", "Anzeigen", "Tasten", "Rad", "Mikro & Ton", "Kombis", "Spiele", "Tastentest", "Wünsche", "Einstellungen" };
        static readonly string[] Glyphs = { "\uE706", "\uE8FD", "\uE790", "\uEA80", "\uE945", "\uE7AD", "\uE767", "\uE765", "\uE7FC", "\uE73E", "\uE734", "\uE713" };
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

            View.Painted += k => { if (Page == "Tasten") PickKey(k); else PaintKeys(new[] { Layout.Keys[k].Id }); }; View.PaintDone += () => { if (Page == "Tasten") { Go("Tasten"); return; } app.Save(); Go("Malen"); };
            View.Pressed = down.Contains; View.CapsOn = () => en.Caps; View.WinOn = () => en.WinLock; View.NumOn = () => en.Num; View.WheelMode = () => app.WheelNow == "" ? -1 : cfg.WheelMode; View.MuteOn = () => audio.HasMic && audio.MicMuted;
            timer.Interval = TimeSpan.FromMilliseconds(40); timer.Tick += (o, e) => Tick();
            IsVisibleChanged += (o, e) => { if (IsVisible) timer.Start(); else timer.Stop(); };
            SourceInitialized += (o, e) => { int on = 1; var h = new WindowInteropHelper(this).Handle; Native.DwmSetWindowAttribute(h, 20, ref on, 4);
                int bg = 0x1A1818, line = 0x322E2E; Native.DwmSetWindowAttribute(h, 35, ref bg, 4); Native.DwmSetWindowAttribute(h, 34, ref line, 4); };   // Titelleiste in derselben Farbe
            Closing += (o, e) => { StopGrab(); if (!ReallyClose) { e.Cancel = true; Hide(); app.ToBackground(); } };
            StateChanged += (o, e) => { if (WindowState == WindowState.Minimized) timer.Stop(); else timer.Start(); };
            // Im Tastentest sollen Leertaste, Enter und Tab nichts anklicken
            PreviewKeyDown += (o, e) => { if ((Page == "Tastentest" || app.Recording != null) && e.SystemKey != System.Windows.Input.Key.F4) e.Handled = true; };
            app.KeySeen = KeyEvent; app.KeysLost = down.Clear; app.InFront = () => IsActive; app.Refresh = () => { if (Page == "Licht" || Page == "Malen" || Page == "Rad") Go(Page); };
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
            if (b == "signal") Banner("SignalRGB steuert deine Tastatur gerade. Damit nichts flackert, macht HEX solange Pause bei den Farben.\nSo übernimmst du: In SignalRGB auf Geräte, Zahnrad bei der Tastatur, „Geräte aktiviert“ ausschalten. Deine anderen Geräte bleiben dort.",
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
            if (page != Page) { StopGrab(); draft = page == "Tasten" ? draft : null; undo = null; storeSaid = ""; if (later != null) later.Stop(); }
            Page = page; onTick = null; if (page == "Rad" && fresh || page == "Spiele" && fresh) app.ReadState(); View.CanPaint = page == "Malen" || page == "Tasten"; View.Hand = page == "Tasten"; View.Tested = page == "Tastentest" ? tested : page == "Tasten" ? MarkedKeys() : null;
            nav.Children.Clear();
            for (int i = 0; i < Pages.Length; i++)
            {
                string pp = Pages[i]; bool on = pp == page;
                var ic = U.Icon(Glyphs[i], 17, on ? "Akzent" : "Leise"); ic.Width = 30; var tx = U.Txt(pp, 15, on ? "Text" : "Leise", on); tx.VerticalAlignment = VerticalAlignment.Center; var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(ic); row.Children.Add(tx);
                var b = U.Btn("", () => Go(pp)); b.Content = row; b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, i == 9 ? 16 : 0, 0, 2); b.Padding = new Thickness(13, 9, 12, 9);
                System.Windows.Automation.AutomationProperties.SetName(b, pp); b.Background = on ? U.Res("Gewaehlt") : Brushes.Transparent; nav.Children.Add(b);
            }
            FrameworkElement body;
            switch (page)
            {
                case "Malen": body = PaintPage(); break;
                case "Profile": body = SetPage(); break;
                case "Anzeigen": body = StatusPage(); break;
                case "Tasten": body = KeysPage(); break;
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
            nameBox.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Enter) Keyboard.ClearFocus(); };

            var eff = new WrapPanel();
            foreach (var n in Effects.Names) { string nn = n; eff.Children.Add(Pill(n, n == p.Effect, () => { p.Effect = nn; Changed(); })); }

            var cols = new WrapPanel();
            int need = p.Effect == "Fest" ? 1 : p.Colors.Count;
            for (int i = 0; i < need; i++)
            {
                int ii = i; var s = U.Picker(p.Colors[i], 36, c => { var l = p.Colors.ToList(); l[ii] = c; p.Colors = l; }, app.Save); s.Margin = new Thickness(0, 0, 8, 8);
                if (need > 1) s.MouseRightButtonUp += (o, e) => { var l = p.Colors.ToList(); l.RemoveAt(ii); p.Colors = l; Changed(); };
                s.ToolTip = need > 1 ? "Klick: ändern. Rechtsklick: entfernen." : "Klick: ändern"; cols.Children.Add(s);
            }
            if (p.Effect != "Fest" && p.Colors.Count < 8) cols.Children.Add(U.Btn("+ Farbe", () => { p.Colors = p.Colors.Concat(new[] { "#FFFFFF" }).ToList(); Changed(); }));
            string[][] sets = {
                new[]{"Regenbogen","#FF0000","#FF8000","#FFFF00","#00FF00","#00FFFF","#0040FF","#C000FF"}, new[]{"Lila","#6A00FF","#D000FF","#FF2FA8","#D000FF"},
                new[]{"Eis","#FFFFFF","#00D0FF","#0060FF","#00D0FF"}, new[]{"Feuer","#FF1500","#FF5A00","#FFA000","#FF2A00"}, new[]{"Neon","#FF00C8","#00E5FF","#7CFF00"}, new[]{"Sonnenuntergang","#FF3C00","#FF0080","#7A00FF"} };
            var setRow = new WrapPanel(); if (p.Effect != "Fest") foreach (var s in sets)
            {
                var ss = s; var bar = new Border { Width = 34, Height = 16, CornerRadius = new CornerRadius(4), Background = U.Gradient(s.Skip(1)) }; var b = U.Btn("", () => { p.Colors = ss.Skip(1).ToList(); Changed(); });
                b.Content = bar; b.Padding = new Thickness(5); b.Margin = new Thickness(0, 0, 6, 6); b.ToolTip = s[0]; System.Windows.Automation.AutomationProperties.SetName(b, "Farben " + s[0]); setRow.Children.Add(b);
            }

            // Rechts: alles zum aktiven Profil. Links: die Profile selbst.
            var body = U.Stack(nameBox, U.Small("Effekt"), eff); if (p.Effect == "Musik") MusicPart(body, p); if (p.Effect == "SignalRGB") SignalPart(body);
            else
            {
                body.Children.Add(U.Small(p.Effect == "Fest" ? "Farbe" : "Farben")); if (p.Cover) CoverPart(body); else { body.Children.Add(cols); body.Children.Add(setRow); }
                var cr = U.Row("Farben vom Song-Cover", "Wechselt mit jedem Lied.", U.Switch(p.Cover, v => { p.Cover = v; Changed(); })); cr.BorderThickness = new Thickness(0); body.Children.Add(cr);
            }
            body.Children.Add(Slide("Helligkeit nur für dieses Licht", 10, 100, p.Brightness, v => p.Brightness = v));
            if (Effects.HasSpeed(p.Effect) && p.Effect != "Musik") body.Children.Add(Slide("Tempo", 1, 100, p.Speed, v => p.Speed = v));
            if (p.Effect == "Musik") { var mh = U.Hint(p.MusicStyle == "Live" ? "Bass kommt von unten, die Stimme wandert in der Mitte, die Snare schlägt an den Seiten ein und Hi-Hats laufen oben in der F-Reihe. Leise Stellen bleiben ruhig." : p.MusicStyle == "Feuer" ? "Der Bass gibt Gas. Feuer behält immer seine eigenen Farben." : p.MusicStyle == "Show" ? "Jeder Bass-Schlag löst etwas aus. Alle 16 Schläge und bei jedem Drop kommt ein neues Bild." : BeatEffects.Styles.Contains(p.MusicStyle) ? "Jeder Bass-Schlag löst etwas aus. Beim Drop rast eine helle Welle über alle Tasten." : "Die erste Farbe ist der Grund, die anderen zeigt die Musik. Die Balken passen sich leisen und lauten Liedern selbst an."); mh.Margin = new Thickness(0, 12, 0, 0); body.Children.Add(mh); }
            if (Effects.HasDirection(p.Effect))
            {
                var d = new WrapPanel(); foreach (var n in Effects.Directions.Take(p.Effect == "Kreisel" || p.Effect == "Ringe" ? 2 : 5)) { string nn = n; d.Children.Add(Pill(n, n == p.Direction, () => { p.Direction = nn; Changed(); })); }
                body.Children.Add(U.Small("Richtung")); body.Children.Add(d);
            }
            var fl = U.Row("Tippen blitzt auf", "Nur die gedrückte Taste.", U.Picker(p.FlashColor, 28, c => p.FlashColor = c, app.Save), U.Switch(p.Flash, v => { p.Flash = v; app.Save(); })); fl.BorderThickness = new Thickness(0); fl.Margin = new Thickness(0, 8, 0, 0); body.Children.Add(fl);
            body.Children.Add(Space0(U.Wrap(U.Btn("Tasten bemalen", () => Go("Malen")), U.Btn("Kopieren", () => Add(p.Copy())), U.Btn("Löschen", DeleteProfile))));

            var plus = U.Btn("+ Neues Licht", () => { var n = p.Copy(); n.Name = "Neues Licht"; Add(n); }); plus.Margin = new Thickness(0); plus.VerticalAlignment = VerticalAlignment.Center; var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) }; DockPanel.SetDock(plus, Dock.Right); head.Children.Add(plus); head.Children.Add(U.Head("Licht"));
            var grid = new Grid(); grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(372) });
            grid.Children.Add(Scroller("a", U.Stack(head, SetChips(), AllLight(), tiles), new Thickness(16, 4, 14, 20)));
            var box = new Border { BorderBrush = U.Res("Linie"), BorderThickness = new Thickness(1, 0, 0, 0), Margin = new Thickness(6, 6, 14, 16), Child = Scroller("b", body, new Thickness(22, 0, 14, 10)) }; Grid.SetColumn(box, 1); grid.Children.Add(box);
            return grid;
        }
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
            body.Children.Add(U.Small("Ausschnitt verschieben")); body.Children.Add(U.Hint("In SignalRGB auf Beleuchtung, dann oben rechts Layout. Bei „" + SignalBridge.Shown + "“ auf das Auge klicken, dann das Feld ziehen oder an der Ecke größer machen."));
        }
        FrameworkElement PowerSlide()
        {
            Func<int, string> say = v => v == 0 ? "normal" : v > 0 ? "+" + v : "\u2212" + -v; var num = U.Txt(say(cfg.MusicPower), 14, "Leise", false); num.Margin = new Thickness(10, 0, 0, 0);
            var s = new Slider { Minimum = -5, Maximum = 5, Value = cfg.MusicPower, TickFrequency = 1, IsSnapToTickEnabled = true, SmallChange = 1, LargeChange = 1, Foreground = Brushes.Transparent, ToolTip = "Doppelklick: zurück zur Mitte" };
            System.Windows.Automation.AutomationProperties.SetName(s, "Stärke der Musik-Effekte");
            s.ValueChanged += (o, e) => { cfg.MusicPower = (int)Math.Round(s.Value); num.Text = say(cfg.MusicPower); app.SaveSoon(); }; s.MouseDoubleClick += (o, e) => s.Value = 0;
            var line = new Grid(); line.Children.Add(new Border { Width = 2, Height = 18, Background = U.Res("Leise"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false }); line.Children.Add(s);
            var ends = new DockPanel(); var less = U.Hint("schwächer"); var more = U.Hint("stärker"); DockPanel.SetDock(more, Dock.Right); ends.Children.Add(more); ends.Children.Add(less);
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 4) }; head.Children.Add(U.Txt("Stärke", 14, "Text", true)); head.Children.Add(num);
            var hint = U.Hint("Leise Musik wird automatisch ausgeglichen."); hint.Margin = new Thickness(0, 6, 0, 0); return U.Stack(head, line, ends, hint);
        }
        void MusicPart(StackPanel body, Profile p)
        {
            var st = new WrapPanel(); foreach (var n in Effects.MusicStyles) { string nn = n; st.Children.Add(Pill(n, n == p.MusicStyle, () => { p.MusicStyle = nn; Changed(); })); }
            var hear = U.Hint(""); hear.Margin = new Thickness(0, 2, 0, 0); var from = new WrapPanel();
            Action<List<string>> fill = apps =>
            {
                from.Children.Clear(); string cur = cfg.MusicSource;
                if (cur != "auto" && cur != "alle" && !apps.Contains(cur, StringComparer.OrdinalIgnoreCase)) apps.Insert(0, cur);
                foreach (var s in new[] { "auto", "alle" }.Concat(apps)) { string ss = s; from.Children.Add(Pill(s == "auto" ? "Automatisch" : s == "alle" ? "Alle Geräusche" : MusicListener.Nice(s), s.Equals(cur, StringComparison.OrdinalIgnoreCase), () => { cfg.MusicSource = ss; Changed(); })); }
            };
            fill(soundApps.ToList());
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                List<string> l; try { l = MusicListener.Apps().Select(a => a.Name).Distinct(StringComparer.OrdinalIgnoreCase).Where(n => !NoMusic.Contains(n)).OrderBy(n => n).ToList(); } catch (Exception) { return; }
                Dispatcher.BeginInvoke(new Action(() => { if (l.SequenceEqual(soundApps)) return; soundApps = l; fill(l.ToList()); }));
            });
            onTick = () => { string h = en.Music.Hearing; hear.Text = !en.Music.Want ? "" : h == "" ? (cfg.MusicSource == "auto" ? "Gerade läuft keine Musik-App." : MusicListener.Nice(cfg.MusicSource) + " spielt gerade nichts ab.") : cfg.MusicSource == "alle" ? "Hört auf alles, was der PC abspielt." : "Hört gerade auf " + h + "."; };
            foreach (var x in new UIElement[] { U.Small("Stil"), st, PowerSlide(), U.Small("Musik kommt von"), from, hear }) body.Children.Add(x);
        }
        static List<string> soundApps = new List<string>();
        static readonly HashSet<string> NoMusic = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "wallpaper64", "wallpaper32", "SignalRgb", "MedalEncoder", "claude", "steam", "ShellExperienceHost", "svchost", "audiodg" };
        static Button Pill(string s, bool on, Action a) { var b = U.Chip(s, on, a); b.Padding = new Thickness(11, 6, 11, 7); b.Margin = new Thickness(0, 0, 6, 6); return b; }
        void Changed() { app.Save(); Go(Page); }
        void Add(Profile n) { cfg.Profiles = cfg.Profiles.Concat(new[] { n }).ToList(); var s = cfg.Set(); if (s != null) s.Items.Add(n.Id); app.Activate(n.Id); }
        void DeleteProfile()
        {
            if (cfg.Profiles.Count < 2) { MessageBox.Show(this, "Ein Licht muss übrig bleiben.", App.Name); return; }
            if (MessageBox.Show(this, "Licht „" + cfg.Active.Name + "“ wirklich löschen?", App.Name, MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            string id = cfg.Active.Id; cfg.Profiles = cfg.Profiles.Where(x => x.Id != id).ToList(); cfg.Games = cfg.Games.Where(x => x.ProfileId != id).ToList(); foreach (var s in cfg.Sets) s.Items.Remove(id); app.Activate(cfg.InSet()[0].Id);
        }
        // ---------- Profile ----------
        WrapPanel SetChips()
        {
            var w = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) }; w.Children.Add(Pill("Alle Lichter", cfg.Set() == null, () => app.UseSet("")));
            foreach (var s in cfg.Sets) { string id = s.Id; w.Children.Add(Pill(s.Name, id == cfg.SetId, () => app.UseSet(id))); } return w;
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
            var set = cfg.Set(); var chips = SetChips(); chips.Children.Add(Pill("+ Neues Profil", false, NewSet));
            var page = U.Stack(U.Head("Profile"), U.Sub("Pack in ein Profil nur die Lichter, die du willst. Fn + Pfeil links / rechts schaltet dann nur noch durch diese."), chips);
            if (set == null) { page.Children.Add(Note("Hier sind immer alle Lichter dabei. Such dir oben ein Profil aus oder mach ein neues.")); return page; }
            var name = new TextBox { Text = set.Name, MaxLength = 24, Width = 260 }; Action rename = () => { string t = name.Text.Trim(); if (t != "" && t != set.Name) { set.Name = t; app.Save(); app.BuildTray(); Go("Profile"); } };
            name.LostFocus += (o, e) => { if (Page == "Profile") rename(); }; name.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Enter) rename(); };
            var del = U.Btn("Profil löschen", () => { if (MessageBox.Show(this, "Profil „" + set.Name + "“ löschen? Die Lichter selbst bleiben.", App.Name, MessageBoxButton.YesNo) != MessageBoxResult.Yes) return; cfg.Sets.Remove(set); app.UseSet(""); }); del.Margin = new Thickness(10, 0, 0, 0);
            page.Children.Add(U.Wrap(name, del)); page.Children.Add(U.Small("Klick an, was rein soll")); var tiles = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5, Margin = new Thickness(-10, 0, 0, 4) }; var order = cfg.InSet().Select(p => p.Id).ToList();
            foreach (var x in cfg.Profiles)
            {
                var q = x; int at = order.IndexOf(q.Id); bool on = at >= 0; var mini = new MiniKeyboard(q) { Opacity = on ? 1 : 0.35 }; minis.Add(mini);
                var label = U.Txt(q.Name, 14, on ? "Text" : "Leise", on); label.TextWrapping = TextWrapping.NoWrap; label.TextTrimming = TextTrimming.CharacterEllipsis; var line = new DockPanel { Margin = new Thickness(0, 9, 0, 0) };
                if (on) { var nr = U.Txt((at + 1).ToString(), 14, "Akzent", true); nr.Margin = new Thickness(6, 0, 0, 0); DockPanel.SetDock(nr, Dock.Right); line.Children.Add(nr); } line.Children.Add(label);
                var b = U.Btn("", () => Toggle(set, q.Id)); b.Content = U.Stack(mini, line); b.Padding = new Thickness(10, 10, 10, 8); b.Margin = new Thickness(0, 0, 6, 6); b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                System.Windows.Automation.AutomationProperties.SetName(b, q.Name + (on ? ", dabei" : ", nicht dabei")); b.Background = on ? U.Res("Gewaehlt") : Brushes.Transparent; tiles.Children.Add(b);
            }
            page.Children.Add(tiles); page.Children.Add(Note("Die Zahl zeigt die Reihenfolge beim Durchschalten.")); return page;
        }
        // Dieselbe Helligkeit wie Fn + Pfeil hoch / runter
        TextBlock allLight;
        FrameworkElement AllLight()
        {
            allLight = U.Txt(cfg.Light + " %", 15, "Text", true); allLight.Width = 52; allLight.TextAlignment = TextAlignment.Center; allLight.VerticalAlignment = VerticalAlignment.Center;
            var less = U.Btn("\u2212", () => app.SetLight((cfg.Light + 9) / 10 * 10 - 10)); var more = U.Btn("+", () => app.SetLight(cfg.Light / 10 * 10 + 10)); foreach (var b in new[] { less, more }) { b.Margin = new Thickness(0); b.Width = 38; b.Padding = new Thickness(0, 6, 0, 7); }
            System.Windows.Automation.AutomationProperties.SetName(less, "Dunkler"); System.Windows.Automation.AutomationProperties.SetName(more, "Heller");
            var row = U.Row("Helligkeit der ganzen Tastatur", cfg.FnArrows ? "Fn + Pfeil hoch / runter oder das Rad im Helligkeits-Modus." : "Gilt für alle Lichter.", less, allLight, more); row.BorderThickness = new Thickness(0); row.Margin = new Thickness(0, 0, 0, 10); return row;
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
            var p = cfg.Active; var groups = new WrapPanel();
            foreach (var g in Layout.Groups) { var gg = g; groups.Children.Add(U.Btn(g.Key, () => { PaintKeys(gg.Value); app.Save(); Go("Malen"); })); }
            var colors = new WrapPanel();
            foreach (var c in new[] { "#9000FF", "#C800FF", "#FF00C8", "#FF0000", "#FF7A00", "#FFE600", "#00FF40", "#00FFB0", "#00E5FF", "#0060FF", "#FFFFFF" })
            { string cc = c; var s = U.Swatch(c, 34); s.Margin = new Thickness(0, 0, 8, 8); s.Click += (o, e) => { brush = cc; erase = false; Go("Malen"); }; colors.Children.Add(s); }
            var cur = U.Picker(brush, 44, c => { brush = c; erase = false; }, () => Go("Malen")); cur.ToolTip = "Deine Pinselfarbe, klicken für eigene Farbe";
            return U.Stack(U.Head("Malen"), U.Sub("Farbe wählen und oben auf der Tastatur über die Tasten ziehen. Gemalte Tasten behalten ihre Farbe, alle anderen folgen dem Effekt."),
                U.Panel(U.Row("Pinsel", erase ? "Radierer: Die Taste folgt wieder dem Effekt." : "Du malst im Licht „" + p.Name + "“.", cur, U.Chip("Pinsel", !erase, () => { erase = false; Go("Malen"); }), U.Chip("Radierer", erase, () => { erase = true; Go("Malen"); }))),
                U.Small("Schnellfarben"), colors, U.Small("Ganze Bereiche auf einmal"), groups, U.Small("Aufräumen"),
                U.Wrap(U.Btn("Alles Gemalte entfernen (" + p.Paint.Count + " Tasten)", () => { p.Paint = new Dictionary<string, string>(); app.Save(); Go("Malen"); })));
        }
        void PaintKeys(IEnumerable<string> ids)
        {
            var d = new Dictionary<string, string>(cfg.Active.Paint); foreach (var i in ids) if (erase) d.Remove(i); else d[i] = brush; cfg.Active.Paint = d;
        }

        // ---------- Anzeigen ----------
        StackPanel StatusPage()
        {
            var style = new WrapPanel(); foreach (var s in new[] { "F5", "F-Reihe", "Alles" }) { string ss = s; style.Children.Add(U.Chip(s == "F5" ? "Nur F5" : s == "Alles" ? "Alles rot" : s, cfg.MicStyle == s, () => { cfg.MicStyle = ss; app.Save(); Go("Anzeigen"); en.Test("mic"); })); }
            Tight(style);
            return U.Stack(U.Head("Anzeigen"), U.Sub("Die Tastatur zeigt dir, was gerade an, gesperrt oder stumm ist. „Zeigen“ führt es dir 3 Sekunden vor."),
                U.Panel(
                U.KeyRow(U.Cap("F5", cfg.MicColor), "Mikro ist stumm", "Umschalten mit Fn + F5. Was soll sich färben?", Demo("mic"), style, Pick(cfg.MicColor, c => cfg.MicColor = c), U.Switch(cfg.MicOn, v => { cfg.MicOn = v; app.Save(); })),
                U.KeyRow(U.Cap("Win", cfg.WinLockColor), "Windows-Taste ist gesperrt", "Umschalten mit Fn + Windows.", Demo("winlock"), Pick(cfg.WinLockColor, c => cfg.WinLockColor = c), U.Switch(cfg.WinLockOn, v => { cfg.WinLockOn = v; app.Save(); })),
                U.KeyRow(U.Cap("Caps", cfg.CapsColor), "Caps Lock ist an", "Die Caps-Taste bekommt ihre eigene Farbe.", Demo("caps"), Pick(cfg.CapsColor, c => cfg.CapsColor = c), U.Switch(cfg.CapsOn, v => { cfg.CapsOn = v; app.Save(); })),
                U.KeyRow(U.Cap("A – Z", cfg.CapsColor), "Bei Caps auch alle Buchstaben färben", "Unübersehbar, falls du es oft vergisst.", U.Switch(cfg.CapsLetters, v => { cfg.CapsLetters = v; app.Save(); }))),
                U.Panel(
                U.KeyRow(U.Cap("F9", cfg.SoundColor), "Ton ist stumm", "Umschalten mit Fn + F9.", Demo("sound"), Pick(cfg.SoundColor, c => cfg.SoundColor = c), U.Switch(cfg.SoundOn, v => { cfg.SoundOn = v; app.Save(); })),
                U.KeyRow(U.Cap("1 – 0", cfg.VolumeColor), "Lautstärke-Balken", "Drehst du am Rad, zeigen die Zahlen kurz, wie laut es ist.", Demo("volume"), Pick(cfg.VolumeColor, c => cfg.VolumeColor = c), U.Switch(cfg.VolumeBar, v => { cfg.VolumeBar = v; app.Save(); })),
                U.KeyRow(U.Cap("Num", cfg.NumColor), "Num Lock ist an", "Die Num-Taste färbt sich.", Pick(cfg.NumColor, c => cfg.NumColor = c), U.Switch(cfg.NumOn, v => { cfg.NumOn = v; app.Save(); }))),
                U.Panel(U.Row("Einblendung auf dem Bildschirm", "Kurzer Hinweis unten in der Mitte. Über Spielen nur im randlosen Fenstermodus sichtbar.", U.Btn("Zeigen", () => app.Osd.Say("Mikro stumm", "#FF3040")), U.Switch(cfg.Overlay, v => { cfg.Overlay = v; app.Save(); }))),
                Note("Ist die Farbe gleich wie der Hintergrund, nimmt HEX automatisch Weiß oder Rot, damit du sie siehst."));
        }
        Button Pick(string hex, Action<string> set) { return U.Picker(hex, 28, set, () => { app.Save(); Go("Anzeigen"); }); }
        static FrameworkElement Tight(Panel w) { foreach (FrameworkElement c in w.Children) c.Margin = new Thickness(6, 0, 0, 0); return w; }
        Button Demo(string what) { return U.Btn("Zeigen", () => en.Test(what)); }
        static TextBlock Note(string s) { var t = U.Hint(s); t.Margin = new Thickness(0, 14, 0, 0); t.MaxWidth = 640; t.HorizontalAlignment = HorizontalAlignment.Left; return t; }

        // ---------- Mikro & Ton ----------
        StackPanel AudioPage()
        {
            var mic = U.Btn("", audio.ToggleMic, true); mic.Padding = new Thickness(18, 10, 18, 10); mic.Margin = new Thickness(0, 0, 0, 8);
            var vol = new Slider { Minimum = 0, Maximum = 100, Value = audio.Volume * 100, Width = 280 }; var vt = U.Hint(""); vt.Width = 40; vt.TextAlignment = TextAlignment.Right; bool busy = false;
            vol.ValueChanged += (o, e) => { if (!busy) audio.SetVolume((float)(vol.Value / 100)); };
            var mute = U.Btn("", audio.ToggleSound);
            onTick = () =>
            {
                mic.Content = !audio.HasMic ? "Kein Mikro gefunden" : audio.MicMuted ? "Mikro ist stumm. Klick zum Einschalten" : "Mikro ist an. Klick zum Stummschalten";
                mic.Background = U.Res(audio.MicMuted ? "Rot" : "AkzentTief"); mic.Foreground = audio.MicMuted ? Brushes.White : U.Res("Grund"); mute.Content = audio.SoundMuted ? "Ton einschalten" : "Ton stumm";
                if (!vol.IsMouseCaptureWithin) { busy = true; vol.Value = audio.Volume * 100; busy = false; }
                vt.Text = Math.Round(audio.Volume * 100) + " %";
            };
            onTick();
            var list = new List<UIElement>();
            foreach (var m in audio.Mics)
            {
                var mm = m; bool on = cfg.MicIds.Contains(m.Id);
                list.Add(U.Row(m.Name, m.IsDefault ? "Standard in Windows" : "", U.Switch(on || (cfg.MicIds.Count == 0 && m.Auto), v =>
                {
                    var l = cfg.MicIds.Count == 0 ? audio.Mics.Where(z => z.Auto).Select(z => z.Id).ToList() : cfg.MicIds.ToList();
                    l.Remove(mm.Id); if (v) l.Add(mm.Id); cfg.MicIds = l; app.Save(); audio.Refresh();
                })));
            }
            var learn = U.Btn("Neu anlernen", () => { }); learn.Click += (o, e) => { learn.Content = "Jetzt Fn + F5 drücken …"; app.Learn(ok => { learn.Content = ok ? "Gelernt" : "Kam kein Signal an"; }); };
            return U.Stack(U.Head("Mikro & Ton"), U.Sub("Schaltet das Mikro direkt in Windows stumm. Damit hört dich kein Programm mehr, das eines der unten eingeschalteten Mikros benutzt, auch Discord nicht."),
                U.Wrap(mic), U.Panel(U.Row("Lautstärke", "", vol, vt, mute),
                U.KeyRow(U.Caps("Fn + F5"), "Schaltet das Mikro", "Klappt auch im Spiel. Reagiert die Taste nicht, einmal neu anlernen.", learn, U.Switch(cfg.MicKeyOn, v => { cfg.MicKeyOn = v; app.Save(); }))),
                U.Small("Welche Mikros sollen stumm werden?"), U.Panel(list.ToArray()),
                U.Small("Musik steuern"), U.Wrap(U.Btn("Zurück", () => App.Media(0xB1)), U.Btn("Play / Pause", () => App.Media(0xB3)), U.Btn("Weiter", () => App.Media(0xB0)), U.Btn("Windows-Toneinstellungen", () => App.Open("ms-settings:sound"))));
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
            var results = new StackPanel(); var box = new TextBox { Text = search, Width = 320, HorizontalAlignment = HorizontalAlignment.Left };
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
            var add = U.Btn("Hinzufügen", () => { if (ok.Text.Trim() == "" || ot.Text.Trim() == "") return; cfg.Own = cfg.Own.Concat(new[] { new OwnCombo { Keys = ok.Text.Trim(), Text = ot.Text.Trim() } }).ToList(); app.Save(); Go("Kombis"); });
            return U.Stack(U.Head("Kombis"), U.Sub("Klick eine Kombi an, dann leuchten genau diese Tasten 4 Sekunden lang auf deiner Tastatur."), U.Hint("Suchen"), box, results,
                U.Small("Eigene Kombi merken"), U.Wrap(U.Stack(U.Hint("Tasten"), ok), Space(U.Stack(U.Hint("Was macht sie?"), ot)), Space(U.Stack(U.Hint(" "), add))));
        }
        static FrameworkElement Space(FrameworkElement e) { e.Margin = new Thickness(10, 0, 0, 0); return e; }

        // ---------- Spiele ----------
        StackPanel GamesPage()
        {
            var rules = new List<UIElement>();
            foreach (var g in cfg.Games)
            {
                var gg = g; var w = new WrapPanel(); Action<string, bool, Action> chip = (t, on, a) => { var c = U.Chip(t, on, () => { a(); app.Save(); Go("Spiele"); }); c.FontSize = 13; c.Padding = new Thickness(10, 5, 10, 5); w.Children.Add(c); };
                chip("So lassen", string.IsNullOrEmpty(g.ProfileId), () => gg.ProfileId = ""); foreach (var p in cfg.Profiles) { var pp = p; chip(p.Name, p.Id == g.ProfileId, () => gg.ProfileId = pp.Id); } var lights = w;
                w = new WrapPanel(); bool cs = g.Process.Equals("cs2", StringComparison.OrdinalIgnoreCase); if (!cs) for (int i = 0; i < 3; i++) { int v = i; chip(new[] { "So lassen", "An", "Aus" }[i], g.Tap == i, () => gg.Tap = v); }
                var title = U.Row(MusicListener.Nice(g.Process), "", U.Btn("Entfernen", () => { cfg.Games = cfg.Games.Where(z => z != gg).ToList(); app.Save(); Go("Spiele"); })); title.BorderThickness = new Thickness(0); title.Padding = new Thickness(0, 12, 0, 0);
                rules.Add(new Border { Child = U.Stack(title, Gap2(U.Hint("Licht")), lights, Gap2(U.Hint(cs ? "Speed Tap: in CS2 verboten, deshalb kannst du es hier nicht anschalten." : "Speed Tap")), w), Padding = new Thickness(0, 0, 0, 8), BorderBrush = U.Res("Linie"), BorderThickness = new Thickness(0, 0, 0, 1), Tag = "zeile" });
            }
            if (cfg.Games.Count == 0) rules.Add(U.Row("Noch kein Spiel eingetragen", "Starte dein Spiel, komm mit Alt + Tab hierher zurück und klick unten darauf."));
            var run = new WrapPanel(); string start = cfg.Profiles.Any(p => p.Id == "zocken") ? "zocken" : cfg.ActiveId;
            foreach (var n in App.RunningPrograms().Where(n => !cfg.Games.Any(g => g.Process.Equals(n, StringComparison.OrdinalIgnoreCase))))
            { string nn = n; run.Children.Add(U.Btn("+ " + n, () => { cfg.Games = cfg.Games.Concat(new[] { new GameRule { Process = nn, ProfileId = start } }).ToList(); app.Save(); Go("Spiele"); })); }
            return U.Stack(U.Head("Spiele"), U.Sub("Speed Tap und ein eigenes Licht für jedes Spiel."), TapPanel(), U.Small("Deine Spiele"), Gap2(U.Hint("Ist das Spiel vorne, stellt HEX Licht und Speed Tap so ein. Danach ist alles wieder wie vorher.")), U.Panel(rules.ToArray()),
                U.Small("Gerade offene Programme"), run, U.Wrap(U.Btn("Liste neu laden", () => Go("Spiele"))), Note("HEX schaut nur auf den Namen des Programms. Es greift nicht in Spiele ein."));
        }

        // ---------- Tastentest ----------
        StackPanel TestPage()
        {
            var info = U.Txt("", 16, "Text", true); int total = Layout.Keys.Count(k => k.Scan != "");
            onTick = () => info.Text = tested.Count + " von " + total + " Tasten geprüft, " + strokes + " Anschläge" + (lastKeyName == "" ? "" : ", zuletzt: " + lastKeyName);
            onTick();
            return U.Stack(U.Head("Tastentest"), U.Sub("Drück jede Taste einmal. Geprüfte Tasten bekommen oben einen Punkt. So siehst du sofort, ob eine klemmt oder doppelt auslöst."), info,
                Space0(U.Btn("Von vorn", () => { tested.Clear(); strokes = 0; lastKeyName = ""; })), Note("Fn und das ROG-Logo melden sich nicht beim PC und lassen sich deshalb nicht prüfen. Gezählt wird nur, solange diese Seite offen ist. Gespeichert wird nichts."));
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
            return U.Stack(U.Head("Wünsche"), U.Sub("Was soll HEX noch können? Schreib es hier auf. Sag Claude danach einfach „Schau in meine Wünsche“, dann wird es eingebaut."), box,
                Space0(U.Wrap(U.Btn("Wunsch speichern", () =>
                {
                    if (box.Text.Trim() == "") return;
                    try { File.AppendAllText(file, "- (" + DateTime.Now.ToString("dd.MM.yyyy HH:mm") + ") " + box.Text.Trim() + Environment.NewLine); Go("Wünsche"); }
                    catch (IOException) { MessageBox.Show(this, "Konnte nicht speichern. Ist die Datei gerade woanders offen?", App.Name); }
                }, true), U.Btn("Alles kopieren", () => { try { Clipboard.SetText(File.Exists(file) ? File.ReadAllText(file) : box.Text); } catch (Exception) { } }))),
                U.Small("Gespeichert"), old.Trim() == "" ? (UIElement)U.Hint("Noch nichts.") : list);
        }

        // ---------- Einstellungen ----------
        StackPanel SettingsPage()
        {
            var idle = new WrapPanel(); foreach (var m in new[] { 0, 5, 15, 30 }) { int mm = m; idle.Children.Add(U.Chip(m == 0 ? "Nie" : m + " Min", cfg.IdleMinutes == m, () => { cfg.IdleMinutes = mm; app.Save(); Go("Einstellungen"); })); }
            Tight(idle);
            string bat = en.Battery < 0 ? "Konnte nicht gelesen werden." : en.Battery + " %" + (en.Charging ? ", lädt gerade. Das lila Blinken vom Logo kommt sehr wahrscheinlich davon." : ".");
            var logos = new WrapPanel { Margin = new Thickness(0, 0, 0, 16) };
            for (int i = 0; i < Logos.Ids.Length; i++)
            {
                string id = Logos.Ids[i]; var pic = new Mask { Width = 72, Height = 72, Logo = id }; var label = U.Txt(Logos.Names[i], 13, "Text", cfg.Logo == id); label.HorizontalAlignment = HorizontalAlignment.Center; label.Margin = new Thickness(0, 6, 0, 0);
                var b = U.Btn("", () => { app.SetLogo(id); LogoIcon(); Go("Einstellungen"); }); b.Content = U.Stack(pic, label); b.Padding = new Thickness(12, 10, 12, 9); b.BorderThickness = new Thickness(2); b.BorderBrush = cfg.Logo == id ? U.Brush("#A03BFF") : Brushes.Transparent; logos.Children.Add(b);
            }
            return U.Stack(Gap(U.Head("Einstellungen")), U.Small("Logo"), Gap(U.Hint("Gilt für Fenster, Taskleiste, Uhr und Desktop.")), logos,
                U.Panel(
                U.Row("HEX steuert das Licht", "Aus: Die Tastatur zeigt ihr gespeichertes Licht.", U.Switch(cfg.LightOn, v => { cfg.LightOn = v; app.Save(); })),
                U.Row("Mit Windows starten", "Startet still im Hintergrund, unten rechts neben der Uhr.", U.Switch(App.Autostart, v => { App.Autostart = v; })),
                U.Row("Licht aus, wenn ich weg bin", "Geht beim nächsten Tastendruck wieder an.", idle),
                U.Row("Fn + Pfeile steuern das Licht", "Hoch / runter: heller und dunkler. Links / rechts: Licht wechseln.", U.Switch(cfg.FnArrows, v => { cfg.FnArrows = v; app.Save(); })),
                U.Row("Licht per Tasten wechseln", "Ctrl + Umschalt + Bild hoch / runter", U.Switch(cfg.Hotkeys, v => { cfg.Hotkeys = v; app.Save(); app.ApplyHotkeys(); }))),
                U.Small("Licht in der Tastatur speichern"), Gap2(U.Hint("So leuchtet die Tastatur, wenn HEX nicht läuft: beim Hochfahren, vor dem Anmelden oder an einem anderen PC.")), StoreRow(),
                U.Panel(
                U.Row("Auch steuern, wenn SignalRGB die Tastatur nutzt", "Kann flackern. Besser die Tastatur in SignalRGB ausschalten.", U.Switch(cfg.IgnoreSignal, v => { cfg.IgnoreSignal = v; app.Save(); bannerState = "?"; })),
                U.Row("Akku", bat, U.Btn("Neu lesen", () => { app.ReadBattery(() => { if (Page == "Einstellungen") Go("Einstellungen"); }); })),
                FirmwareRow(),
                U.Row("SignalRGB", "Für die Farben deiner anderen Geräte.", U.Btn("Öffnen", app.OpenSignal)),
                U.Row("Fertige Lichter zurückholen", "Fügt gelöschte Standard-Lichter wieder hinzu. Deine eigenen bleiben.", U.Btn("Zurückholen", () => { var miss = Config.Defaults().Where(d => !cfg.Profiles.Any(p => p.Id == d.Id)); cfg.Profiles = cfg.Profiles.Concat(miss).ToList(); cfg.SetId = ""; app.Save(); app.BuildTray(); Go("Licht"); })),
                U.Row("HEX ganz beenden", "Schließen mit X lässt es im Hintergrund weiterlaufen.", U.Btn("Beenden", app.Quit))));
        }
    }
}
