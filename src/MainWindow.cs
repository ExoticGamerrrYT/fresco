using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Fresco
{
    /// <summary>Loads the XAML window and wires it to the view model (no compiled XAML needed).</summary>
    internal sealed class MainWindow
    {
        private readonly Options _options;
        private readonly MainViewModel _vm = new MainViewModel();
        private Window _w;
        private bool _running;

        public MainWindow(Options options) { _options = options; }

        public Window Window { get { return _w; } }

        private T Find<T>(string name) where T : class { return (T)_w.FindName(name); }

        public static Window LoadXaml(string resource)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Fresco.ui." + resource))
                return (Window)XamlReader.Load(s);
        }

        public Window Create()
        {
            _w = LoadXaml("MainWindow.xaml");
            _w.DataContext = _vm;

            _vm.DryRunForced = _options.DryRun;
            _vm.DryRun = _options.DryRun;
            _vm.SystemText = SystemInfo.WindowsVersion() + "  ·  " + Environment.MachineName;
            _vm.VersionText = "Fresco " + Program.Version;
            _vm.LoadProfileCommand = new RelayCommand(p => LoadProfile((Profile)p));

            BuildCatalog();
            WireEvents();
            LoadProfiles();
            ApplyStartupSelection();
            _vm.ApplyFilters();

            // Read the current state in the background (read-only).
            ThreadPool.QueueUserWorkItem(_ => Detect());
            return _w;
        }

        // ------------------------------------------------------------ catalog

        private void BuildCatalog()
        {
            var tweaks = TweakCatalog.Build();
            foreach (var c in TweakCatalog.Categories)
            {
                var g = new Group(c[0], c[1], c[2]);
                foreach (var t in tweaks.Where(t => t.Category == c[0])) g.Add(t);
                _vm.TweakGroups.Add(g);
            }
            _vm.Tweaks.AddRange(tweaks);

            var apps = AppCatalog.Build();
            foreach (var c in AppCatalog.Groups)
            {
                var g = new Group(c[0], c[1], c[2]);
                foreach (var a in apps.Where(a => a.Tag == c[0])) g.Add(a);
                _vm.AppGroups.Add(g);
            }
            _vm.Apps.AddRange(apps);

            Selectable.SelectionChanged += (s, e) =>
            {
                var selected = s as Tweak;
                if (selected != null && selected.IsSelected && selected.Category == TweakCatalog.CatPower)
                    foreach (var other in tweaks.Where(t => t.Category == TweakCatalog.CatPower && t.LaptopOnly != selected.LaptopOnly))
                        other.IsSelected = false;
                _vm.UpdateSummary();
            };

            // Default wallpapers: a "wallpapers" folder next to the exe with desktop.* / lockscreen.*
            string wp = Path.Combine(Profiles.AppDir, "wallpapers");
            if (Directory.Exists(wp))
            {
                Func<string, string> pick = n => Directory.GetFiles(wp, n + ".*").FirstOrDefault(f => IsImage(f));
                SetImage("look.wallpaper", pick("desktop"));
                SetImage("look.lockscreen", pick("lockscreen"));
            }
        }

        private static bool IsImage(string f)
        {
            var e = Path.GetExtension(f).ToLowerInvariant();
            return e == ".jpg" || e == ".jpeg" || e == ".png" || e == ".bmp";
        }

        private void SetImage(string tweakId, string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            var t = _vm.Tweaks.FirstOrDefault(x => x.Id == tweakId);
            if (t != null) t.ImagePath = path;
        }

        private void Detect()
        {
            HashSet<string> packages;
            try { packages = SystemInfo.InstalledPackageNames(); }
            catch { packages = new HashSet<string>(); }
            var installed = _vm.Apps.ToDictionary(a => a, a => SystemInfo.IsInstalled(a, packages));
            var states = _vm.Tweaks.ToDictionary(t => t, t => t.Detect());

            _w.Dispatcher.BeginInvoke(new Action(() =>
            {
                foreach (var kv in installed) kv.Key.Installed = kv.Value;
                foreach (var kv in states) kv.Key.State = kv.Value;
                _vm.ApplyFilters();
            }));
        }

        // ------------------------------------------------------------ events

        private void WireEvents()
        {
            _w.SourceInitialized += (s, e) => Native.StyleWindow(new WindowInteropHelper(_w).Handle);

            Find<Button>("MinBtn").Click += (s, e) => _w.WindowState = WindowState.Minimized;
            Find<Button>("MaxBtn").Click += (s, e) => _w.WindowState = _w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            Find<Button>("CloseBtn").Click += (s, e) => _w.Close();
            _w.StateChanged += (s, e) =>
            {
                bool max = _w.WindowState == WindowState.Maximized;
                Find<Border>("RootBorder").Margin = new Thickness(max ? 7 : 0);
                Find<Button>("MaxBtn").Content = max ? "\uE923" : "\uE922";
            };

            Find<RadioButton>("NavApps").Checked += (s, e) => _vm.Page = Page.Apps;
            Find<RadioButton>("NavTweaks").Checked += (s, e) => _vm.Page = Page.Tweaks;

            var search = Find<TextBox>("SearchBox");
            search.TextChanged += (s, e) => _vm.Search = search.Text;

            Find<Button>("SmartBtn").Click += (s, e) =>
            {
                if (_vm.Page == Page.Apps) foreach (var a in _vm.Apps.Where(a => a.IsShown)) a.IsSelected = a.Recommended && !a.Risky;
                else foreach (var t in _vm.Tweaks.Where(t => t.IsShown)) t.IsSelected = t.IncludeInBulk && t.State != ApplyState.Applied;
            };
            Find<Button>("AllBtn").Click += (s, e) => SetAll(true);
            Find<Button>("NoneBtn").Click += (s, e) => SetAll(false);

            Find<Button>("ReviewBtn").Click += (s, e) => ShowReview();
            Find<Button>("CancelBtn").Click += (s, e) => _vm.Overlay = OverlayMode.None;
            Find<Button>("ConfirmBtn").Click += (s, e) => Confirm();
            Find<Button>("CloseOverlayBtn").Click += (s, e) => _vm.Overlay = OverlayMode.None;
            Find<Button>("CopyLogBtn").Click += (s, e) => { try { Clipboard.SetText(_vm.LogText); } catch { } };
            Find<Button>("SaveProfileBtn").Click += (s, e) => SaveProfile();

            var log = Find<TextBox>("LogBox");
            log.TextChanged += (s, e) => log.ScrollToEnd();

            _w.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { search.Focus(); search.SelectAll(); e.Handled = true; }
                else if (e.Key == Key.Escape && !_running && _vm.Overlay != OverlayMode.None) { _vm.Overlay = OverlayMode.None; e.Handled = true; }
                else if (e.Key == Key.Escape && search.IsKeyboardFocused) { search.Clear(); e.Handled = true; }
            };

            _w.Closing += (s, e) =>
            {
                if (_running)
                {
                    e.Cancel = true;
                    MessageBox.Show(_w, "Fresco is still applying changes. Please wait until it finishes.", "Fresco",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            };

            _w.SizeChanged += (s, e) => Relayout();
            Find<ItemsControl>("AppsList").SizeChanged += (s, e) => Relayout();
            Find<ItemsControl>("TweaksList").SizeChanged += (s, e) => Relayout();
        }

        private void SetAll(bool value)
        {
            if (_vm.Page == Page.Apps) foreach (var a in _vm.Apps.Where(a => a.IsShown)) a.IsSelected = value;
            else foreach (var t in _vm.Tweaks.Where(t => t.IsShown)) t.IsSelected = value && t.IncludeInBulk;
        }

        /// <summary>Responsive layout: narrow sidebar and 1–4 card columns depending on width.</summary>
        private void Relayout()
        {
            bool compact = _w.ActualWidth < 900;
            _vm.Compact = compact;
            Find<ColumnDefinition>("SideCol").Width = new GridLength(compact ? 64 : 236);

            var list = Find<ItemsControl>(_vm.Page == Page.Apps ? "AppsList" : "TweaksList");
            double width = list.ActualWidth;
            if (width < 50) return;
            const double gap = 10, min = _minCard;
            int cols = Math.Max(1, Math.Min(4, (int)((width + gap) / (min + gap))));
            _vm.CardWidth = Math.Floor(width / cols) - gap;

            var dialog = Find<Border>("Dialog");
            dialog.MaxHeight = Math.Max(300, _w.ActualHeight - 90);
        }
        private const double _minCard = 300;

        // ------------------------------------------------------------ profiles

        private void LoadProfiles()
        {
            _vm.Profiles.Clear();
            foreach (var p in Profiles.Presets(_vm.Apps, _vm.Tweaks)) _vm.Profiles.Add(p);
            foreach (var p in Profiles.LoadUserProfiles(err => _vm.ProfileHint = "Could not read " + err)) _vm.Profiles.Add(p);
        }

        private void ApplyStartupSelection()
        {
            if (!string.IsNullOrEmpty(_options.ProfilePath) && File.Exists(_options.ProfilePath))
            {
                try
                {
                    var p = Profiles.Read(_options.ProfilePath);
                    LoadProfile(p);
                    return;
                }
                catch (Exception ex) { _vm.ProfileHint = "Could not read profile: " + ex.Message; }
            }
            // Your own profile first, otherwise the preset that fits this PC.
            var userProfile = _vm.Profiles.FirstOrDefault(p => !p.BuiltIn);
            var preset = _vm.Profiles.First(p => p.Name == (SystemInfo.HasBattery() ? "Laptop" : "Desktop"));
            LoadProfile(userProfile ?? preset);
        }

        private void LoadProfile(Profile p)
        {
            var apps = new HashSet<string>(p.Apps, StringComparer.OrdinalIgnoreCase);
            var tweaks = new HashSet<string>(p.Tweaks, StringComparer.OrdinalIgnoreCase);
            foreach (var a in _vm.Apps) a.IsSelected = apps.Contains(a.Id);
            foreach (var t in _vm.Tweaks) t.IsSelected = tweaks.Contains(t.Id);
            SetImage("look.wallpaper", Profiles.FromStored(p.DesktopWallpaper));
            SetImage("look.lockscreen", Profiles.FromStored(p.LockScreenWallpaper));
            _vm.CurrentProfile = p;
            _vm.UpdateSummary();
        }

        private Profile CurrentSelection(string name)
        {
            var desk = _vm.Tweaks.First(t => t.Id == "look.wallpaper");
            var lck = _vm.Tweaks.First(t => t.Id == "look.lockscreen");
            return new Profile
            {
                Name = name,
                Apps = _vm.Apps.Where(a => a.IsSelected).Select(a => a.Id).ToList(),
                Tweaks = _vm.Tweaks.Where(t => t.IsSelected).Select(t => t.Id).ToList(),
                DesktopWallpaper = Profiles.ToStored(desk.ImagePath),
                LockScreenWallpaper = Profiles.ToStored(lck.ImagePath)
            };
        }

        private void SaveProfile()
        {
            string suggested = _vm.CurrentProfile != null && !_vm.CurrentProfile.BuiltIn ? _vm.CurrentProfile.Name : "";
            string name = Prompt.Ask(_w, "Save profile", "Saves the ticked apps and tweaks to the \"profiles\" folder next to Fresco.exe.", suggested);
            if (string.IsNullOrWhiteSpace(name)) return;
            name = name.Trim();
            try
            {
                var p = CurrentSelection(name);
                Profiles.Write(p, Path.Combine(Profiles.Folder, Profiles.SafeFileName(name) + ".json"));
                LoadProfiles();
                _vm.CurrentProfile = p;
                _vm.ProfileHint = "Saved: profiles\\" + Path.GetFileName(p.FilePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(_w, "Could not save the profile:\n" + ex.Message, "Fresco", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ------------------------------------------------------------ review & apply

        private static readonly Brush WarnBrush = new SolidColorBrush(Color.FromRgb(0xD2, 0xA6, 0x79));
        private static readonly Brush TextBrush = new SolidColorBrush(Color.FromRgb(0xE7, 0xE7, 0xEA));


        public void ShowReview()
        {
            var apps = _vm.EffectiveApps;
            var tweaks = _vm.EffectiveTweaks;
            _vm.Review.Clear();

            if (apps.Count == 0 && tweaks.Count == 0)
            {
                _vm.OverlayTitle = "Nothing selected";
                _vm.OverlaySubtitle = "Tick some apps or tweaks first.";
                _vm.ConfirmText = "OK";
                _vm.Overlay = OverlayMode.Review;
                return;
            }

            if (_vm.DryRun)
                _vm.Review.Add(new ReviewSection { Header = "Simulation mode", HeaderBrush = WarnBrush, Body = "Fresco will only list what it would do. Nothing on this PC will change." });

            if (apps.Count > 0)
                _vm.Review.Add(new ReviewSection
                {
                    Header = "Remove " + apps.Count + (apps.Count == 1 ? " app" : " apps"),
                    HeaderBrush = TextBrush,
                    Body = string.Join("  ·  ", apps.Select(a => a.Title))
                });

            foreach (var g in tweaks.GroupBy(t => t.Category))
                _vm.Review.Add(new ReviewSection
                {
                    Header = g.Key + "  (" + g.Count() + ")",
                    HeaderBrush = TextBrush,
                    Body = string.Join("\n", g.Select(t => "•  " + t.Title + (t.IsReady ? "" : "   — skipped, no image chosen") + (t.State == ApplyState.Applied ? "   — already set" : "")))
                });

            var notes = new List<string>();
            if (tweaks.Any(t => t.RestartExplorer)) notes.Add("Explorer (taskbar and desktop) will restart for a moment.");
            if (tweaks.Any(t => t.NeedsReboot)) notes.Add("Some changes need a restart of the PC.");
            if (apps.Any()) notes.Add("Removing apps can take a few minutes.");
            if (notes.Count > 0)
                _vm.Review.Add(new ReviewSection { Header = "Good to know", HeaderBrush = TextBrush, Body = string.Join("\n", notes) });

            _vm.OverlayTitle = _vm.DryRun ? "Review (simulation)" : "Review changes";
            _vm.OverlaySubtitle = (_vm.CurrentProfile != null ? "Profile: " + _vm.CurrentProfile.Name + "  ·  " : "") + _vm.Summary;
            _vm.ConfirmText = _vm.DryRun ? "Simulate" : "Apply";
            _vm.Overlay = OverlayMode.Review;
        }

        private void Confirm()
        {
            var apps = _vm.EffectiveApps;
            var tweaks = _vm.EffectiveTweaks;
            if (apps.Count == 0 && tweaks.Count == 0) { _vm.Overlay = OverlayMode.None; return; }

            _running = true;
            _vm.ClearLog();
            _vm.FollowUps.Clear();
            _vm.Progress = 0;
            _vm.OverlayTitle = _vm.DryRun ? "Simulating..." : "Applying...";
            _vm.OverlaySubtitle = _vm.DryRun ? "Listing every change Fresco would make." : "Please don't use the PC until this finishes.";
            _vm.Overlay = OverlayMode.Running;

            bool dry = _vm.DryRun, restore = _vm.CreateRestorePoint; // in a simulation it is only listed
            var dispatcher = _w.Dispatcher;
            Action<LogKind, string> log = (k, s) => dispatcher.BeginInvoke(new Action(() => _vm.AppendLog(Prefix(k) + s)));
            var ctx = new RunContext(dry, log);
            var engine = new Engine(ctx, p => dispatcher.BeginInvoke(new Action(() => _vm.Progress = p)));

            var t = new Thread(() =>
            {
                try { engine.Run(apps, tweaks, restore); }
                catch (Exception ex) { log(LogKind.Error, "Unexpected error: " + ex); }
                dispatcher.BeginInvoke(new Action(() => Finished(ctx, engine)));
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
        }

        private static string Prefix(LogKind k)
        {
            switch (k)
            {
                case LogKind.Ok: return "✓ ";
                case LogKind.Warn: return "! ";
                case LogKind.Error: return "✗ ";
                case LogKind.Dry: return "· ";
                default: return "  ";
            }
        }

        private void Finished(RunContext ctx, Engine engine)
        {
            _running = false;
            _vm.Progress = 1;
            foreach (var f in ctx.FollowUps) _vm.FollowUps.Add(f);
            if (ctx.DryRun)
            {
                _vm.OverlayTitle = "Simulation finished";
                _vm.OverlaySubtitle = "This is what Fresco would do. Nothing was changed.";
                _vm.DoneNote = "Turn off Simulation mode to apply for real.";
                _vm.FollowUps.Clear();
            }
            else
            {
                _vm.OverlayTitle = engine.Errors == 0 ? "Done" : "Done, with some problems";
                _vm.OverlaySubtitle = engine.Errors == 0 ? "Your settings are in place." : engine.Errors + " step(s) failed. The log says which.";
                _vm.DoneNote = ctx.RebootRecommended ? "Restart the PC to finish a few changes." : "Some changes appear after signing out and back in.";
            }
            _vm.Overlay = OverlayMode.Done;
            ThreadPool.QueueUserWorkItem(_ => Detect());
        }

        // ------------------------------------------------------------ dev helpers

        /// <summary>Renders the window to a PNG (used for screenshots in the README and for testing).</summary>
        public void RenderTo(string file, string page)
        {
            _w.ContentRendered += (s, e) =>
            {
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
                timer.Tick += (s2, e2) =>
                {
                    timer.Stop();
                    if (page == "tweaks") Find<RadioButton>("NavTweaks").IsChecked = true;
                    if (page == "review" || page == "simulate") { Find<RadioButton>("NavTweaks").IsChecked = true; _vm.DryRun = true; ShowReview(); }
                    if (page == "simulate") Confirm();
                    var t2 = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(page == "simulate" ? 2500 : 700) };
                    t2.Tick += (s3, e3) =>
                    {
                        t2.Stop();
                        var root = (FrameworkElement)_w.Content;
                        var dpi = VisualTreeHelper.GetDpi(root);
                        var bmp = new RenderTargetBitmap((int)(root.ActualWidth * dpi.DpiScaleX), (int)(root.ActualHeight * dpi.DpiScaleY),
                            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
                        bmp.Render(root);
                        var enc = new PngBitmapEncoder();
                        enc.Frames.Add(BitmapFrame.Create(bmp));
                        using (var fs = File.Create(file)) enc.Save(fs);
                        _running = false;
                        _w.Close();
                    };
                    t2.Start();
                };
                timer.Start();
            };
        }
    }
}
