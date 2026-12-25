using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

[assembly: AssemblyTitle("FRD Engine")]
[assembly: AssemblyDescription("FRD Engine — Control Center & Signed Cloudflare Updater")]
[assembly: AssemblyCompany("Forde_Reter")]
[assembly: AssemblyProduct("FRD Engine")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Forde_Reter (vdovvt32-hub)")]
[assembly: AssemblyVersion("1.4.2.0")]
[assembly: AssemblyFileVersion("1.4.2.0")]

namespace FrdApp
{
    public static class FrdTheme
    {
        private static ResourceDictionary _dict;

        public static ResourceDictionary Load()
        {
            if (_dict == null)
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("FrdApp.FrdTheme.xaml"))
                {
                    if (s == null) throw new InvalidOperationException("FRD theme resource is missing from FRD.exe.");
                    _dict = (ResourceDictionary)XamlReader.Load(s);
                }
            }
            return _dict;
        }
    }

    public class FrdMainWindow : Window
    {
        public const string AppVersion = "1.4.2";
        private const string IconFont = "Segoe MDL2 Assets";

        private FrdConfig _cfg;
        private Process _activeProcess;
        private bool _displaySwitched;
        private FrdNative.DEVMODEW _originalDisplay;
        private bool _loading;
        private bool[] _runtimeOk;

        // Shell
        private Border _outer;
        private Button _btnMax;
        private TextBlock _pageTitle;
        private Border _runtimePill;
        private TextBlock _runtimePillText;
        private System.Windows.Shapes.Ellipse _runtimePillDot;
        private Border _updatePill;
        private TextBlock _updatePillText;
        private System.Windows.Shapes.Ellipse _updatePillDot;
        private TextBlock _footerStatus;
        private System.Windows.Shapes.Ellipse _engineDot;
        private TextBlock _engineText;
        private readonly List<RadioButton> _navItems = new List<RadioButton>();
        private readonly List<UIElement> _pages = new List<UIElement>();
        private readonly List<string> _pageNames = new List<string>();

        // Home
        private TextBlock _heroTitle;
        private TextBlock _heroSub;
        private TextBlock _heroProfileChip;
        private TextBox _txtGameDir;
        private TextBlock _lblGameStatus;
        private TextBlock _lblGameIcon;
        private RadioButton _rbSmooth;
        private RadioButton _rbSilent;
        private RadioButton _rbPeak;
        private ComboBox _cmbConsole;
        private ComboBox _cmbResolution;
        private CheckBox _chkSkipIntro;
        private CheckBox _chkAutoMin;
        private CheckBox _chkAutoDldsr;
        private CheckBox _chkSmartCulling;
        private Button _btnPlay;
        private Button _btnPrepare;
        private TextBlock _tileCpuValue, _tileCpuSub, _tileGpuValue, _tileGpuSub, _tileDispValue, _tileDispSub, _tileRtValue, _tileRtSub;

        // Graphics
        private ComboBox _cmbUpscaler, _cmbUpscalerMode, _cmbDlssPreset, _cmbFrameRate, _cmbFrameGen, _cmbFrameGenerator, _cmbReflex;
        private CheckBox _chkFrameWarp, _chkRayRecon;
        private ComboBox _cmbBvh, _cmbSmallCull, _cmbLodScale, _cmbDrawScale, _cmbCrowd, _cmbTraffic;
        private ComboBox _cmbSubrender, _cmbThinThreads, _cmbDstorageGb;
        private CheckBox _chkMotionBlur, _chkHeatHaze, _chkPerfOverlay, _chkFramePacing, _chkRainFix;

        // Controls
        private ComboBox _cmbDsInput, _cmbDsTriggers;
        private CheckBox _chkDsHaptics;
        private TextBox _txtBindingsEditor;

        // Other pages
        private StackPanel _modsListPanel;
        private CheckBox _chkDisableAllMods;
        private StackPanel _runtimesPanel;
        private StackPanel _pcSetupPanel;
        private TextBox _txtReOutput;
        private TextBox _txtConsole;

        // Updates & About
        private TextBox _txtUpdateServer;
        private TextBlock _lblUpdateStatus;
        private TextBlock _lblUpdateNotes;
        private Button _btnInstallUpdate;
        private UpdateManifest _pendingUpdate;

        // Palette
        private static readonly SolidColorBrush BgMain = B("#070B14");
        private static readonly SolidColorBrush BgSidebar = B("#0A1020");
        private static readonly SolidColorBrush BgCard = B("#0E1628");
        private static readonly SolidColorBrush BgRow = B("#0A1120");
        private static readonly SolidColorBrush BorderSubtle = B("#1A2741");
        private static readonly SolidColorBrush AccentCyan = B("#0EA5E9");
        private static readonly SolidColorBrush AccentBright = B("#38BDF8");
        private static readonly SolidColorBrush AccentViolet = B("#818CF8");
        private static readonly SolidColorBrush TextPrimary = B("#F1F5F9");
        private static readonly SolidColorBrush TextMuted = B("#8B9BB4");
        private static readonly SolidColorBrush TextDim = B("#5D6E8A");
        private static readonly SolidColorBrush OkGreen = B("#22C55E");
        private static readonly SolidColorBrush WarnAmber = B("#F59E0B");
        private static readonly SolidColorBrush DangerRed = B("#EF4444");

        private static SolidColorBrush B(string hex)
        {
            SolidColorBrush b = new SolidColorBrush(C(hex));
            b.Freeze();
            return b;
        }

        private static Color C(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        private static SolidColorBrush Tint(SolidColorBrush b, double opacity)
        {
            SolidColorBrush t = new SolidColorBrush(b.Color);
            t.Opacity = opacity;
            t.Freeze();
            return t;
        }

        public int PageCount { get { return _pages.Count; } }

        public FrdMainWindow()
        {
            Resources.MergedDictionaries.Add(FrdTheme.Load());
            _cfg = FrdStorage.Load();
            FrdNative.PinHighPerfGpu();

            Title = "FRD Engine";
            Width = 1200;
            Height = 800;
            MinWidth = 1020;
            MinHeight = 680;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            Background = BgMain;
            Foreground = TextPrimary;
            FlowDirection = FlowDirection.RightToLeft;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            NumberSubstitution.SetSubstitution(this, NumberSubstitutionMethod.European);

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 48;
            chrome.ResizeBorderThickness = new Thickness(6);
            chrome.GlassFrameThickness = new Thickness(0);
            chrome.CornerRadius = new CornerRadius(0);
            chrome.UseAeroCaptionButtons = false;
            WindowChrome.SetWindowChrome(this, chrome);

            LoadWindowIcon();
            BuildLayout();

            _loading = true;
            LoadConfigToControls();
            _loading = false;

            RefreshModsList();
            RefreshPcSetupPanel();
            RefreshDashboard();

            Closing += OnWindowClosing;
            StateChanged += delegate
            {
                bool max = WindowState == WindowState.Maximized;
                _outer.Padding = max ? new Thickness(7) : new Thickness(0);
                _btnMax.Content = max ? "\uE923" : "\uE922";
            };
        }

        private void LoadWindowIcon()
        {
            try
            {
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                System.Drawing.Icon ico = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
                if (ico == null) return;
                using (MemoryStream ms = new MemoryStream())
                {
                    ico.Save(ms);
                    ms.Position = 0;
                    BitmapDecoder dec = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    if (dec.Frames.Count > 0) Icon = dec.Frames[0];
                }
            }
            catch { }
        }

        // =====================================================================
        //  SHELL
        // =====================================================================

        private void BuildLayout()
        {
            _outer = new Border { Background = BgMain, BorderBrush = B("#16233B"), BorderThickness = new Thickness(1) };

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // ---- Title bar ----
            Border titleBar = new Border { Background = BgSidebar, BorderBrush = BorderSubtle, BorderThickness = new Thickness(0, 0, 0, 1) };
            Grid.SetColumnSpan(titleBar, 2);
            Grid tg = new Grid();
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
            Border logo = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9, 3, 9, 4),
                Margin = new Thickness(0, 0, 10, 0),
                Background = new LinearGradientBrush(C("#0EA5E9"), C("#6366F1"), new Point(0, 0), new Point(1, 1))
            };
            logo.Child = new TextBlock { Text = "FRD", FontWeight = FontWeights.Black, FontSize = 13, Foreground = Brushes.White, FlowDirection = FlowDirection.LeftToRight };
            brand.Children.Add(logo);
            brand.Children.Add(new TextBlock { Text = "FRD ENGINE", FontWeight = FontWeights.Bold, FontSize = 14, Foreground = TextPrimary, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight });
            brand.Children.Add(new TextBlock { Text = "v" + AppVersion, FontSize = 11.5, Foreground = TextDim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 1, 0, 0), FlowDirection = FlowDirection.LeftToRight });
            Grid.SetColumn(brand, 0);
            tg.Children.Add(brand);

            _pageTitle = new TextBlock { FontSize = 13, Foreground = TextMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(28, 0, 0, 0) };
            Grid.SetColumn(_pageTitle, 1);
            tg.Children.Add(_pageTitle);

            _updatePill = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 5, 12, 5), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0), BorderThickness = new Thickness(1) };
            StackPanel updSp = new StackPanel { Orientation = Orientation.Horizontal };
            _updatePillDot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _updatePillText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            updSp.Children.Add(_updatePillDot);
            updSp.Children.Add(_updatePillText);
            _updatePill.Child = updSp;
            _updatePill.Cursor = Cursors.Hand;
            _updatePill.MouseLeftButtonUp += delegate { SelectTab(8); };
            WindowChrome.SetIsHitTestVisibleInChrome(_updatePill, true);
            Grid.SetColumn(_updatePill, 2);
            tg.Children.Add(_updatePill);

            _runtimePill = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 5, 12, 5), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 14, 0), BorderThickness = new Thickness(1) };
            StackPanel pillSp = new StackPanel { Orientation = Orientation.Horizontal };
            _runtimePillDot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _runtimePillText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            pillSp.Children.Add(_runtimePillDot);
            pillSp.Children.Add(_runtimePillText);
            _runtimePill.Child = pillSp;
            _runtimePill.Cursor = Cursors.Hand;
            _runtimePill.MouseLeftButtonUp += delegate { SelectTab(4); };
            WindowChrome.SetIsHitTestVisibleInChrome(_runtimePill, true);
            Grid.SetColumn(_runtimePill, 3);
            tg.Children.Add(_runtimePill);

            StackPanel winBtns = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
            Button btnMin = new Button { Content = "\uE921" };
            btnMin.SetResourceReference(StyleProperty, "FrdChromeButton");
            btnMin.Click += delegate { WindowState = WindowState.Minimized; };
            _btnMax = new Button { Content = "\uE922" };
            _btnMax.SetResourceReference(StyleProperty, "FrdChromeButton");
            _btnMax.Click += delegate { WindowState = (WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized; };
            Button btnClose = new Button { Content = "\uE8BB" };
            btnClose.SetResourceReference(StyleProperty, "FrdChromeCloseButton");
            btnClose.Click += delegate { Close(); };
            foreach (Button b in new Button[] { btnMin, _btnMax, btnClose })
            {
                WindowChrome.SetIsHitTestVisibleInChrome(b, true);
                winBtns.Children.Add(b);
            }
            Grid.SetColumn(winBtns, 4);
            tg.Children.Add(winBtns);

            titleBar.Child = tg;
            Grid.SetRow(titleBar, 0);
            root.Children.Add(titleBar);

            // ---- Sidebar ----
            Border sidebar = new Border { Background = BgSidebar, BorderBrush = BorderSubtle, BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(14, 18, 14, 14) };
            DockPanel sideDock = new DockPanel { LastChildFill = false };

            StackPanel navStack = new StackPanel();
            navStack.Children.Add(new TextBlock { Text = "القائمة الرئيسية", FontSize = 11.5, Foreground = TextDim, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 0, 0, 10) });
            DockPanel.SetDock(navStack, Dock.Top);

            Grid pagesHost = new Grid { Margin = new Thickness(30, 24, 30, 18) };

            AddNavPage(navStack, pagesHost, "\uE80F", "الرئيسية", BuildPlayPage());
            AddNavPage(navStack, pagesHost, "\uE790", "الرسوميات والأداء", BuildGraphicsPage());
            AddNavPage(navStack, pagesHost, "\uE7FC", "التحكم والأزرار", BuildControlsPage());
            AddNavPage(navStack, pagesHost, "\uEA86", "الإضافات", BuildModsPage());
            AddNavPage(navStack, pagesHost, "\uE7B8", "مكتبات التشغيل", BuildRuntimesPage());
            AddNavPage(navStack, pagesHost, "\uE713", "إعداد الجهاز", BuildPcSetupPage());
            navStack.Children.Add(new TextBlock { Text = "أدوات متقدمة", FontSize = 11.5, Foreground = TextDim, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 14, 0, 10) });
            AddNavPage(navStack, pagesHost, "\uEBE8", "الهندسة العكسية", BuildReStudioPage());
            AddNavPage(navStack, pagesHost, "\uE756", "سجل المحرك", BuildConsolePage());
            AddNavPage(navStack, pagesHost, "\uE946", "حول FRD", BuildAboutPage());
            sideDock.Children.Add(navStack);

            StackPanel sideBottom = new StackPanel();
            DockPanel.SetDock(sideBottom, Dock.Bottom);
            Border sysCard = new Border { Background = BgCard, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 0, 0, 10) };
            StackPanel sysSp = new StackPanel();
            sysSp.Children.Add(new TextBlock { Text = "جهازك", FontSize = 11.5, Foreground = TextDim, FontWeight = FontWeights.SemiBold });
            bool dual;
            string gpuFull = FrdNative.GetGpuSummary(out dual);
            sysSp.Children.Add(new TextBlock { Text = ShortCpu(FrdNative.GetCpuName()), FontSize = 12.5, Foreground = TextPrimary, Margin = new Thickness(0, 6, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Right });
            sysSp.Children.Add(new TextBlock { Text = SplitFirst(gpuFull), FontSize = 12.5, Foreground = TextPrimary, Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Right });
            sysCard.Child = sysSp;
            sideBottom.Children.Add(sysCard);

            Button btnSaveAll = CreateButton("حفظ كل الإعدادات", "FrdSecondaryButton", "\uE74E");
            btnSaveAll.Height = 40;
            btnSaveAll.Click += delegate { SaveControlsToConfig(); RefreshDashboard(); SetStatus("تم حفظ الإعدادات."); };
            sideBottom.Children.Add(btnSaveAll);
            sideDock.Children.Add(sideBottom);

            sidebar.Child = sideDock;
            Grid.SetRow(sidebar, 1);
            Grid.SetColumn(sidebar, 0);
            root.Children.Add(sidebar);

            Grid.SetRow(pagesHost, 1);
            Grid.SetColumn(pagesHost, 1);
            root.Children.Add(pagesHost);

            // ---- Footer ----
            Border footer = new Border { Background = BgSidebar, BorderBrush = BorderSubtle, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(18, 0, 18, 0) };
            Grid.SetRow(footer, 2);
            Grid.SetColumnSpan(footer, 2);
            Grid fg = new Grid();
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _footerStatus = new TextBlock { Text = "جاهز.", FontSize = 12, Foreground = TextMuted, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            fg.Children.Add(_footerStatus);
            StackPanel engSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _engineDot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Fill = TextDim, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _engineText = new TextBlock { Text = "المحرك متوقف", FontSize = 12, Foreground = TextMuted, VerticalAlignment = VerticalAlignment.Center };
            engSp.Children.Add(_engineDot);
            engSp.Children.Add(_engineText);
            engSp.Children.Add(new TextBlock { Text = "  •  FRD " + AppVersion, FontSize = 12, Foreground = TextDim, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(engSp, 1);
            fg.Children.Add(engSp);
            footer.Child = fg;
            root.Children.Add(footer);

            _outer.Child = root;
            Content = _outer;

            SelectTab(0);
            SetRuntimePill(null);
            SetUpdatePill(null, null);
        }

        private void AddNavPage(StackPanel navStack, Grid pagesHost, string glyph, string title, UIElement page)
        {
            int idx = _pages.Count;
            RadioButton rb = new RadioButton { GroupName = "frd-nav" };
            rb.SetResourceReference(StyleProperty, "FrdNavItem");
            StackPanel c = new StackPanel { Orientation = Orientation.Horizontal };
            c.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily(IconFont), FontSize = 16, Width = 30, VerticalAlignment = VerticalAlignment.Center });
            c.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center });
            rb.Content = c;
            rb.Checked += delegate { ShowPage(idx); };
            _navItems.Add(rb);
            navStack.Children.Add(rb);

            page.Visibility = Visibility.Collapsed;
            _pages.Add(page);
            _pageNames.Add(title);
            pagesHost.Children.Add(page);
        }

        public void SelectTab(int index)
        {
            if (index < 0 || index >= _navItems.Count) return;
            if (_navItems[index].IsChecked == true) ShowPage(index);
            else _navItems[index].IsChecked = true;
        }

        private void ShowPage(int index)
        {
            for (int i = 0; i < _pages.Count; i++)
                _pages[i].Visibility = (i == index) ? Visibility.Visible : Visibility.Collapsed;
            if (_pageTitle != null) _pageTitle.Text = _pageNames[index];
        }

        // =====================================================================
        //  PAGES
        // =====================================================================

        private UIElement BuildPlayPage()
        {
            ScrollViewer sv = CreateScroll();
            StackPanel sp = new StackPanel();

            // ---- Hero ----
            Border hero = new Border
            {
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(28, 24, 28, 24),
                Margin = new Thickness(0, 0, 0, 14),
                BorderThickness = new Thickness(1),
                BorderBrush = B("#1D3A5E"),
                ClipToBounds = true,
                Background = new LinearGradientBrush(C("#0A2342"), C("#1E1B4B"), new Point(0, 0), new Point(1, 1))
            };
            Grid hg = new Grid();
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock watermark = new TextBlock
            {
                Text = "FRD",
                FontSize = 150,
                FontWeight = FontWeights.Black,
                Foreground = Brushes.White,
                Opacity = 0.04,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -40, 230, -40),
                FlowDirection = FlowDirection.LeftToRight,
                IsHitTestVisible = false
            };
            Grid.SetColumnSpan(watermark, 2);
            hg.Children.Add(watermark);

            StackPanel heroText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Border kicker = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 8, 3), Background = Tint(AccentCyan, 0.18), HorizontalAlignment = HorizontalAlignment.Left };
            _heroProfileChip = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = AccentBright };
            kicker.Child = _heroProfileChip;
            heroText.Children.Add(kicker);
            _heroTitle = new TextBlock { Text = "جاهز للانطلاق", FontSize = 30, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 10, 0, 0) };
            heroText.Children.Add(_heroTitle);
            _heroSub = new TextBlock { FontSize = 13.5, Foreground = B("#B6C3D9"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 20, 0) };
            heroText.Children.Add(_heroSub);
            Grid.SetColumn(heroText, 0);
            hg.Children.Add(heroText);

            StackPanel heroBtns = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = 250 };
            _btnPlay = CreateButton("تشغيل اللعبة", "FrdPrimaryButton", "\uE768");
            _btnPlay.Height = 58;
            _btnPlay.FontSize = 17;
            _btnPlay.Effect = new DropShadowEffect { Color = C("#0EA5E9"), BlurRadius = 26, ShadowDepth = 0, Opacity = 0.55 };
            _btnPlay.Click += OnPlayClicked;
            heroBtns.Children.Add(_btnPlay);
            _btnPrepare = CreateButton("تحضير المظللات مسبقاً", "FrdSecondaryButton", "\uE945");
            _btnPrepare.Height = 40;
            _btnPrepare.Margin = new Thickness(0, 10, 0, 0);
            _btnPrepare.Background = Tint(B("#FFFFFF"), 0.06);
            _btnPrepare.BorderBrush = Tint(B("#FFFFFF"), 0.16);
            _btnPrepare.Click += OnPrepareShadersClicked;
            heroBtns.Children.Add(_btnPrepare);
            Grid.SetColumn(heroBtns, 1);
            hg.Children.Add(heroBtns);
            hero.Child = hg;
            sp.Children.Add(hero);

            // ---- Stat tiles ----
            UniformGrid tiles = new UniformGrid { Columns = 4, Margin = new Thickness(-6, 0, -6, 8) };
            tiles.Children.Add(CreateStatTile("\uE950", "المعالج", AccentCyan, out _tileCpuValue, out _tileCpuSub));
            tiles.Children.Add(CreateStatTile("\uE7F4", "كرت الشاشة", AccentViolet, out _tileGpuValue, out _tileGpuSub));
            tiles.Children.Add(CreateStatTile("\uE7F8", "الشاشة", B("#F472B6"), out _tileDispValue, out _tileDispSub));
            tiles.Children.Add(CreateStatTile("\uE7B8", "مكتبات التشغيل", OkGreen, out _tileRtValue, out _tileRtSub));
            sp.Children.Add(tiles);

            // ---- Game folder ----
            Border gameCard = CreateCard();
            StackPanel gs = new StackPanel();
            gs.Children.Add(CreateSectionTitle("\uE8B7", "مجلد اللعبة", "المجلد الذي يحتوي على game_scarlett_master.exe — يكفي اختياره مرة واحدة."));
            Grid folderGrid = new Grid();
            folderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            folderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _txtGameDir = CreateTextBox();
            _txtGameDir.TextChanged += delegate
            {
                if (_cfg != null) _cfg.GameDir = (_txtGameDir.Text ?? "").Trim();
                ValidateGameDir();
                if (!_loading) RefreshDashboard();
            };
            folderGrid.Children.Add(_txtGameDir);
            Button btnBrowse = CreateButton("استعراض", "FrdSecondaryButton", "\uE838");
            btnBrowse.Margin = new Thickness(10, 0, 0, 0);
            btnBrowse.Height = 38;
            btnBrowse.Click += BrowseGameFolder;
            Grid.SetColumn(btnBrowse, 1);
            folderGrid.Children.Add(btnBrowse);
            gs.Children.Add(folderGrid);
            StackPanel statusRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 10, 0, 0) };
            _lblGameIcon = new TextBlock { FontFamily = new FontFamily(IconFont), FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            _lblGameStatus = new TextBlock { FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            statusRow.Children.Add(_lblGameIcon);
            statusRow.Children.Add(_lblGameStatus);
            gs.Children.Add(statusRow);
            gameCard.Child = gs;
            sp.Children.Add(gameCard);

            // ---- Profiles ----
            Border profCard = CreateCard();
            StackPanel ps = new StackPanel();
            ps.Children.Add(CreateSectionTitle("\uE945", "وضع الأداء", "يغيّر عدد الإطارات الأساسية ومضاعف DLSS ومستوى الإخفاء دفعة واحدة. تقدر تعدّل التفاصيل من صفحة الرسوميات."));
            UniformGrid pg = new UniformGrid { Columns = 3, Margin = new Thickness(-6, 0, -6, 0) };
            _rbSmooth = CreateProfileCard("متوازن", "120", "60 أساسي × DLSS 2x", "سلاسة عالية مع حرارة واستهلاك منخفض. الخيار الأنسب لمعظم الوقت.", "موصى به");
            _rbSilent = CreateProfileCard("هادئ وبارد", "120", "40 أساسي × DLSS 3x", "أقل حمل على المعالج والكرت ومراوح أهدأ، مع إخفاء أقوى للتفاصيل البعيدة.", null);
            _rbPeak = CreateProfileCard("أقصى سلاسة", "160", "40 أساسي × DLSS 4x", "يقترب من تردد شاشتك 165Hz. حمل أعلى قليلاً على المعالج.", null);
            _rbSmooth.Checked += delegate { OnProfileChosen("Smooth"); };
            _rbSilent.Checked += delegate { OnProfileChosen("Silent"); };
            _rbPeak.Checked += delegate { OnProfileChosen("Peak"); };
            pg.Children.Add(_rbSmooth);
            pg.Children.Add(_rbSilent);
            pg.Children.Add(_rbPeak);
            ps.Children.Add(pg);
            profCard.Child = ps;
            sp.Children.Add(profCard);

            // ---- Quick settings ----
            Border qCard = CreateCard();
            StackPanel qs = new StackPanel();
            qs.Children.Add(CreateSectionTitle("\uE9E9", "إعدادات سريعة", null));
            UniformGrid combos = new UniformGrid { Columns = 2, Margin = new Thickness(-8, 0, -8, 6) };
            _cmbConsole = CreateCombo(new string[] { "series-s", "series-x" });
            combos.Children.Add(CreateStackedField("نموذج الكونسول", "Series S أخف على الذاكرة والمعالج", _cmbConsole));
            _cmbResolution = CreateCombo(new string[] { "2560x1440", "1920x1080", "3840x2160", "3440x1440", "2560x1600", "1664x936", "1280x720" });
            combos.Children.Add(CreateStackedField("دقة العرض", "يختار 1440p عند ظهور DSR 2.25x من NVIDIA؛ وإلا يستخدم دقة الشاشة الأصلية", _cmbResolution));
            qs.Children.Add(combos);
            UniformGrid toggles = new UniformGrid { Columns = 2 };
            _chkSmartCulling = CreateCheck("الإخفاء الذكي وكاش الكاميرا", "فلترة رسم مبكرة وكاش فك ضغط محدود إلى 1GB");
            _chkAutoDldsr = CreateCheck("تبديل DLDSR تلقائياً", "ينقل الشاشة لـ 1440p أثناء اللعب ويرجعها بعد الخروج");
            _chkSkipIntro = CreateCheck("تخطي المقدمة", "دخول أسرع للقائمة الرئيسية");
            _chkAutoMin = CreateCheck("تصغير FRD أثناء اللعب", "يخفي هذه النافذة عند بدء اللعبة");
            toggles.Children.Add(_chkSmartCulling);
            toggles.Children.Add(_chkAutoDldsr);
            toggles.Children.Add(_chkSkipIntro);
            toggles.Children.Add(_chkAutoMin);
            qs.Children.Add(toggles);
            qCard.Child = qs;
            sp.Children.Add(qCard);

            sv.Content = sp;
            return sv;
        }

        private UIElement BuildGraphicsPage()
        {
            ScrollViewer sv = CreateScroll();
            StackPanel sp = new StackPanel();
            sp.Children.Add(CreatePageHeader("الرسوميات والأداء", "تحكم دقيق برفع الدقة وتوليد الإطارات والإخفاء وتوزيع خيوط المعالج."));

            Border c1 = CreateCard();
            StackPanel s1 = new StackPanel();
            s1.Children.Add(CreateSectionTitle("\uE7B3", "رفع الدقة وتوليد الإطارات", "DLSS 4 مع توليد إطارات متعدد على كروت RTX 50."));
            _cmbUpscaler = CreateCombo(new string[] { "dlss", "fsr", "xess", "off" });
            s1.Children.Add(CreateFieldRow("محرك رفع الدقة", null, _cmbUpscaler));
            _cmbUpscalerMode = CreateCombo(new string[] { "quality", "balanced", "performance", "ultra quality", "native", "ultra performance" });
            s1.Children.Add(CreateFieldRow("جودة رفع الدقة", "Quality أصفى صورة، Balanced أخف", _cmbUpscalerMode));
            _cmbDlssPreset = CreateCombo(new string[] { "K", "J", "M", "L", "E", "default" });
            s1.Children.Add(CreateFieldRow("نموذج DLSS", "K هو نموذج Transformer الأحدث", _cmbDlssPreset));
            _cmbFrameRate = CreateCombo(new string[] { "60", "40", "30", "20" });
            s1.Children.Add(CreateFieldRow("سقف الإطارات الأساسية", "سقف أقل = حرارة أقل، والتوليد يكمل السلاسة", _cmbFrameRate));
            _cmbFrameGenerator = CreateCombo(new string[] { "dlss", "fsr", "xess" });
            s1.Children.Add(CreateFieldRow("مولّد الإطارات", null, _cmbFrameGenerator));
            _cmbFrameGen = CreateCombo(new string[] { "off", "2x", "3x", "4x" });
            s1.Children.Add(CreateFieldRow("مضاعف التوليد", "2x إلى 4x مع DLSS على RTX 5070", _cmbFrameGen));
            _cmbReflex = CreateCombo(new string[] { "on", "boost", "off" });
            s1.Children.Add(CreateFieldRow("NVIDIA Reflex", "on يقلل التأخير بدون رفع ترددات الكرت", _cmbReflex));
            UniformGrid t1 = new UniformGrid { Columns = 2 };
            _chkFrameWarp = CreateCheck("Reflex 2 Frame Warp", "تجريبي — يحدّث زاوية الكاميرا لحظياً");
            _chkRayRecon = CreateCheck("DLSS Ray Reconstruction", "تنعيم انعكاسات تتبع الأشعة");
            t1.Children.Add(_chkFrameWarp);
            t1.Children.Add(_chkRayRecon);
            s1.Children.Add(t1);
            c1.Child = s1;
            sp.Children.Add(c1);

            Border c2 = CreateCard();
            StackPanel s2 = new StackPanel();
            s2.Children.Add(CreateSectionTitle("\uE7B5", "مدى الرسم والتفاصيل", "تخفيف ما يُرسم بعيداً أو خارج التركيز لتقليل حمل المعالج. بعض هذه الخيارات تجريبية في المحرك."));
            _cmbBvh = CreateCombo(new string[] { "low", "medium", "high", "ultra" });
            s2.Children.Add(CreateFieldRow("جودة هياكل تتبع الأشعة (BVH)", "تجريبي", _cmbBvh));
            _cmbSmallCull = CreateCombo(new string[] { "0", "0.5", "1", "2", "4" });
            s2.Children.Add(CreateFieldRow("إخفاء المجسمات الصغيرة", "رقم أعلى = إخفاء أكثر للأشياء الصغيرة البعيدة", _cmbSmallCull));
            _cmbLodScale = CreateCombo(new string[] { "0.5", "0.75", "1", "1.5" });
            s2.Children.Add(CreateFieldRow("مدى تفاصيل المجسمات والعشب", null, _cmbLodScale));
            _cmbDrawScale = CreateCombo(new string[] { "60%", "70%", "80%", "90%", "100%", "125%" });
            s2.Children.Add(CreateFieldRow("مقياس مسافة الرسم", null, _cmbDrawScale));
            _cmbCrowd = CreateCombo(new string[] { "50%", "65%", "75%", "85%", "100%", "125%" });
            s2.Children.Add(CreateFieldRow("كثافة المشاة", null, _cmbCrowd));
            _cmbTraffic = CreateCombo(new string[] { "50%", "65%", "75%", "85%", "100%", "125%" });
            s2.Children.Add(CreateFieldRow("كثافة السيارات", null, _cmbTraffic));
            c2.Child = s2;
            sp.Children.Add(c2);

            Border c3 = CreateCard();
            StackPanel s3 = new StackPanel();
            s3.Children.Add(CreateSectionTitle("\uE950", "المعالج والتخزين والمؤثرات", null));
            _cmbSubrender = CreateCombo(new string[] { "6", "7", "8", "5", "0" });
            s3.Children.Add(CreateFieldRow("خيوط تسجيل الرسم", "6 توازن جيد للحرارة على 9800X3D، 0 = تلقائي", _cmbSubrender));
            _cmbThinThreads = CreateCombo(new string[] { "4", "6", "8", "2" });
            s3.Children.Add(CreateFieldRow("خيوط ترجمة أوامر D3D12", null, _cmbThinThreads));
            _cmbDstorageGb = CreateCombo(new string[] { "16", "24", "32", "8" });
            s3.Children.Add(CreateFieldRow("كاش فك الضغط على القرص (GB)", null, _cmbDstorageGb));
            UniformGrid t3 = new UniformGrid { Columns = 3 };
            _chkFramePacing = CreateCheck("تنظيم الإطارات السلس", "VODKA 0.9.0 — يقلل تذبذب الإطارات");
            _chkRainFix = CreateCheck("إصلاح المطر والسماء", "مفعّل افتراضياً في 0.9.0");
            _chkMotionBlur = CreateCheck("ضبابية الحركة", null);
            _chkHeatHaze = CreateCheck("سراب الحرارة", null);
            _chkPerfOverlay = CreateCheck("لوحة الأداء F9", null);
            t3.Children.Add(_chkFramePacing);
            t3.Children.Add(_chkRainFix);
            t3.Children.Add(_chkMotionBlur);
            t3.Children.Add(_chkHeatHaze);
            t3.Children.Add(_chkPerfOverlay);
            s3.Children.Add(t3);
            c3.Child = s3;
            sp.Children.Add(c3);

            sv.Content = sp;
            return sv;
        }

        private UIElement BuildControlsPage()
        {
            ScrollViewer sv = CreateScroll();
            StackPanel sp = new StackPanel();
            sp.Children.Add(CreatePageHeader("التحكم والأزرار", "يد التحكم، اختصارات اللعب، وتعديل أزرار الكيبورد والماوس."));

            Border c1 = CreateCard();
            StackPanel s1 = new StackPanel();
            s1.Children.Add(CreateSectionTitle("\uE7FC", "يد التحكم", null));
            _cmbDsInput = CreateCombo(new string[] { "auto", "native", "sdl" });
            s1.Children.Add(CreateFieldRow("قراءة يد DualSense", "جرّب sdl إذا ما استجابت اليد", _cmbDsInput));
            _cmbDsTriggers = CreateCombo(new string[] { "strong", "medium", "weak", "off" });
            s1.Children.Add(CreateFieldRow("مقاومة أزرار L2 / R2", null, _cmbDsTriggers));
            _chkDsHaptics = CreateCheck("الاهتزاز الدقيق (Haptics)", null);
            s1.Children.Add(_chkDsHaptics);
            c1.Child = s1;
            sp.Children.Add(c1);

            Border c2 = CreateCard();
            StackPanel s2 = new StackPanel();
            s2.Children.Add(CreateSectionTitle("\uE765", "اختصارات داخل اللعبة", null));
            WrapPanel keys = new WrapPanel();
            string[][] shortcuts = new string[][]
            {
                new string[] { "F5", "تبديل المشي" }, new string[] { "F6", "قفل الماوس" }, new string[] { "F7", "منظور الشخص الأول" },
                new string[] { "F8", "توسيط كاميرا السيارة" }, new string[] { "F9", "لوحة الأداء" }, new string[] { "F10", "الإعدادات الحية" },
                new string[] { "F11", "إخفاء التنبيهات" }, new string[] { "Alt+Enter", "ملء الشاشة" }
            };
            foreach (string[] s in shortcuts) keys.Children.Add(CreateKeyChip(s[0], s[1]));
            s2.Children.Add(keys);
            c2.Child = s2;
            sp.Children.Add(c2);

            Border c3 = CreateCard();
            StackPanel s3 = new StackPanel();
            s3.Children.Add(CreateSectionTitle("\uE92E", "أزرار الكيبورد والماوس", "ملف bindings.ini — التعديلات تُقرأ تلقائياً حتى أثناء اللعب."));
            _txtBindingsEditor = CreateCodeBox(false);
            _txtBindingsEditor.Height = 280;
            if (File.Exists(FrdPaths.BindingsIni)) _txtBindingsEditor.Text = File.ReadAllText(FrdPaths.BindingsIni, Encoding.UTF8);
            s3.Children.Add(_txtBindingsEditor);
            Button btnSaveBind = CreateButton("حفظ الأزرار", "FrdPrimaryButton", "\uE74E");
            btnSaveBind.HorizontalAlignment = HorizontalAlignment.Left;
            btnSaveBind.Margin = new Thickness(0, 12, 0, 0);
            btnSaveBind.Click += delegate
            {
                File.WriteAllText(FrdPaths.BindingsIni, _txtBindingsEditor.Text, new UTF8Encoding(false));
                SetStatus("تم حفظ bindings.ini.");
            };
            s3.Children.Add(btnSaveBind);
            c3.Child = s3;
            sp.Children.Add(c3);

            sv.Content = sp;
            return sv;
        }

        private UIElement BuildModsPage()
        {
            ScrollViewer sv = CreateScroll();
            StackPanel sp = new StackPanel();
            sp.Children.Add(CreatePageHeader("الإضافات", "إدارة ملفات .dll و .asi داخل Engine\\mods. ضع فقط إضافات من مصادر تثق بها."));

            Border c = CreateCard();
            StackPanel s = new StackPanel();
            Grid bar = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _chkDisableAllMods = CreateCheck("تعطيل كل الإضافات مؤقتاً", "تشغيل نظيف لتشخيص المشاكل");
            _chkDisableAllMods.Margin = new Thickness(0);
            bar.Children.Add(_chkDisableAllMods);
            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button btnAdd = CreateButton("إضافة", "FrdPrimaryButton", "\uE710");
            btnAdd.Click += delegate
            {
                System.Windows.Forms.OpenFileDialog dlg = new System.Windows.Forms.OpenFileDialog();
                dlg.Filter = "Mod Plugins (*.dll;*.asi)|*.dll;*.asi";
                dlg.Multiselect = true;
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    foreach (string f in dlg.FileNames) File.Copy(f, Path.Combine(FrdPaths.ModsDir, Path.GetFileName(f)), true);
                    RefreshModsList();
                }
            };
            Button btnOpen = CreateButton("فتح المجلد", "FrdSecondaryButton", "\uE838");
            btnOpen.Margin = new Thickness(8, 0, 0, 0);
            btnOpen.Click += delegate { Process.Start("explorer.exe", "\"" + FrdPaths.ModsDir + "\""); };
            Button btnRefresh = CreateButton("تحديث", "FrdSecondaryButton", "\uE72C");
            btnRefresh.Margin = new Thickness(8, 0, 0, 0);
            btnRefresh.Click += delegate { RefreshModsList(); };
            btns.Children.Add(btnAdd);
            btns.Children.Add(btnOpen);
            btns.Children.Add(btnRefresh);
            Grid.SetColumn(btns, 1);
            bar.Children.Add(btns);
            s.Children.Add(bar);
            _modsListPanel = new StackPanel();
            s.Children.Add(_modsListPanel);
            c.Child = s;
            sp.Children.Add(c);
            sv.Content = sp;
            return sv;
        }

        private UIElement BuildRuntimesPage()
        {
            ScrollViewer sv = CreateScroll();
            StackPanel sp = new StackPanel();
            sp.Children.Add(CreatePageHeader("مكتبات التشغيل", "مكتبات Microsoft و NVIDIA الرسمية. يتحقق FRD من بصمة SHA-256 لكل ملف قبل التشغيل."));
            Border c = CreateCard();
            StackPanel s = new StackPanel();
            _runtimesPanel = new StackPanel();
            _runtimesPanel.Children.Add(new TextBlock { Text = "جاري الفحص...", Foreground = TextMuted, Margin = new Thickness(0, 4, 0, 4) });
            s.Children.Add(_runtimesPanel);
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            Button btnRepair = CreateButton("فحص وإصلاح المكتبات الناقصة", "FrdPrimaryButton", "\uE90F");
            btnRepair.Height = 42;
            btnRepair.Click += OnRepairRuntimesClicked;
            Button btnRecheck = CreateButton("إعادة الفحص", "FrdSecondaryButton", "\uE72C");
            btnRecheck.Height = 42;
            btnRecheck.Margin = new Thickness(10, 0, 0, 0);
            btnRecheck.Click += delegate { RefreshRuntimeStatus(true); };
            actions.Children.Add(btnRepair);
            actions.Children.Add(btnRecheck);
            s.Children.Add(actions);
            c.Child = s;
            sp.Children.Add(c);
            sv.Content = sp;
            return sv;
        }

        private UIElement BuildPcSetupPage()
        {
            ScrollViewer sv = CreateScroll();
            StackPanel sp = new StackPanel();
            sp.Children.Add(CreatePageHeader("إعداد الجهاز", "فحص سريع للأسباب الشائعة للتقطيع والأعطال."));
            Border c = CreateCard();
            StackPanel s = new StackPanel();
            _pcSetupPanel = new StackPanel();
            s.Children.Add(_pcSetupPanel);
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            Button btnApply = CreateButton("تثبيت المحرك على RTX 5070 وتحديث بروفايل NVIDIA", "FrdPrimaryButton", "\uE945");
            btnApply.Height = 42;
            btnApply.Click += OnApplyPcSetupClicked;
            Button btnRecheck = CreateButton("إعادة الفحص", "FrdSecondaryButton", "\uE72C");
            btnRecheck.Height = 42;
            btnRecheck.Margin = new Thickness(10, 0, 0, 0);
            btnRecheck.Click += delegate { RefreshPcSetupPanel(); };
            actions.Children.Add(btnApply);
            actions.Children.Add(btnRecheck);
            s.Children.Add(actions);
            c.Child = s;
            sp.Children.Add(c);
            sv.Content = sp;
            return sv;
        }

        private UIElement BuildReStudioPage()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            UIElement header = CreatePageHeader("الهندسة العكسية", "فحص الملفات التنفيذية والمكتبات وحاويات المظللات. التقارير تُحفظ في مجلد Reports.");
            g.Children.Add(header);

            UniformGrid actions = new UniformGrid { Columns = 4, Margin = new Thickness(-6, 0, -6, 10) };
            actions.Children.Add(CreateActionTile("\uE7C3", "ملف تنفيذي", ".exe / .dll", OnReInspectFile));
            actions.Children.Add(CreateActionTile("\uE943", "حاوية مظللات", ".dxil / .sgd5", OnReInspectShader));
            actions.Children.Add(CreateActionTile("\uE9D9", "فحص مجلد اللعبة", "Import Census", OnReCensus));
            actions.Children.Add(CreateActionTile("\uE8B7", "مجلد التقارير", "Reports", delegate { Process.Start("explorer.exe", "\"" + FrdPaths.ReportsDir + "\""); }));
            Grid.SetRow(actions, 1);
            g.Children.Add(actions);

            _txtReOutput = CreateCodeBox(true);
            _txtReOutput.Text = "Ready — choose an action above.";
            Grid.SetRow(_txtReOutput, 2);
            g.Children.Add(_txtReOutput);
            return g;
        }

        private UIElement BuildConsolePage()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.Children.Add(CreatePageHeader("سجل المحرك", "مخرجات FRD-Core المباشرة أثناء التشغيل وتحضير المظللات."));
            StackPanel bar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) };
            Button bCopy = CreateButton("نسخ", "FrdSecondaryButton", "\uE8C8");
            bCopy.Click += delegate { try { Clipboard.SetText(_txtConsole.Text ?? ""); SetStatus("تم نسخ السجل."); } catch { } };
            Button bClear = CreateButton("مسح", "FrdSecondaryButton", "\uE74D");
            bClear.Margin = new Thickness(8, 0, 0, 0);
            bClear.Click += delegate { _txtConsole.Clear(); };
            bar.Children.Add(bCopy);
            bar.Children.Add(bClear);
            Grid.SetColumn(bar, 1);
            head.Children.Add(bar);
            g.Children.Add(head);

            _txtConsole = CreateCodeBox(true);
            _txtConsole.Foreground = B("#7DD3FC");
            _txtConsole.Text = "[FRD " + AppVersion + "] جاهز.\r\n";
            Grid.SetRow(_txtConsole, 1);
            g.Children.Add(_txtConsole);
            return g;
        }

        private UIElement BuildAboutPage()
        {
            ScrollViewer sv = CreateScroll();
            StackPanel sp = new StackPanel();
            sp.Children.Add(CreatePageHeader("التحديثات وحول FRD", "فحص التحديثات الموقّعة رقمياً عبر Cloudflare وحقوق الملكية والتراخيص."));

            Border cUpd = CreateCard();
            StackPanel sUpd = new StackPanel();
            sUpd.Children.Add(CreateSectionTitle("\uE895", "التحديثات التلقائية المحمية (Cloudflare)", "يتحقق FRD من التوقيع الرقمي RSA-3072 وبصمة SHA-256 وحجم كل ملف قبل التثبيت مع رجوع تلقائي عند الفشل."));
            _txtUpdateServer = CreateTextBox();
            _txtUpdateServer.Height = 44;
            _txtUpdateServer.Padding = new Thickness(12, 0, 12, 0);
            _txtUpdateServer.Text = FrdUpdater.ResolveServerUrl(_cfg);
            _txtUpdateServer.Margin = new Thickness(0, 2, 0, 0);
            _txtUpdateServer.TextChanged += delegate
            {
                if (_cfg != null && !_loading)
                    _cfg.UpdateServerUrl = (_txtUpdateServer.Text ?? "").Trim();
            };
            sUpd.Children.Add(CreateStackedField("رابط سيرفر التحديثات (HTTPS)", "Cloudflare Workers — يتصل تلقائياً عند فتح التطبيق", _txtUpdateServer));
            _lblUpdateStatus = CreateParagraph("الإصدار الحالي: " + AppVersion + " — اضغط فحص التحديثات للتحقق من السيرفر.");
            sUpd.Children.Add(_lblUpdateStatus);
            _lblUpdateNotes = new TextBlock { FontSize = 12, Foreground = TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10), Visibility = Visibility.Collapsed };
            sUpd.Children.Add(_lblUpdateNotes);
            StackPanel ub = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            Button bCheckUpd = CreateButton("فحص التحديثات الآن", "FrdPrimaryButton", "\uE72C");
            bCheckUpd.Height = 40;
            bCheckUpd.Click += OnCheckUpdatesClicked;
            _btnInstallUpdate = CreateButton("تثبيت التحديث الآن", "FrdSecondaryButton", "\uE896");
            _btnInstallUpdate.Height = 40;
            _btnInstallUpdate.Margin = new Thickness(10, 0, 0, 0);
            _btnInstallUpdate.IsEnabled = false;
            _btnInstallUpdate.Click += OnInstallUpdateClicked;
            ub.Children.Add(bCheckUpd);
            ub.Children.Add(_btnInstallUpdate);
            sUpd.Children.Add(ub);
            cUpd.Child = sUpd;
            sp.Children.Add(cUpd);

            Border c1 = CreateCard();
            StackPanel s1 = new StackPanel();
            s1.Children.Add(CreateSectionTitle("\uE946", "FRD Engine " + AppVersion, "Copyright © 2026 Forde_Reter (vdovvt32-hub)"));
            s1.Children.Add(CreateParagraph("واجهة تحكم وإعدادات مخصصة لجهاز Ryzen 7 9800X3D و RTX 5070: بروفايلات أداء، تبديل DLDSR تلقائي، إدارة المكتبات والإضافات، أدوات فحص الملفات، وتحديثات موقّعة رقمياً عبر Cloudflare."));
            s1.Children.Add(CreateParagraph("جميع الحقوق لتعديلات وإضافات FRD محفوظة لـ Forde_Reter (https://github.com/vdovvt32-hub)."));
            Button bRepo = CreateButton("مستودع GitHub", "FrdSecondaryButton", "\uE774");
            bRepo.HorizontalAlignment = HorizontalAlignment.Left;
            bRepo.Margin = new Thickness(0, 6, 0, 0);
            bRepo.Click += delegate { Process.Start("https://github.com/vdovvt32-hub/FRD"); };
            s1.Children.Add(bRepo);
            c1.Child = s1;
            sp.Children.Add(c1);

            Border c2 = CreateCard();
            StackPanel s2 = new StackPanel();
            s2.Children.Add(CreateSectionTitle("\uE8A5", "التراخيص والمصادر", null));
            s2.Children.Add(CreateParagraph("محرك التوافق Engine\\FRD-Core.exe مبني على مشروع VODKA 0.9.0 مفتوح المصدر (المشتق من larp)، والمرخّص بموجب GPL-3.0-or-later. نص الترخيص موجود في Engine\\LICENSE وإشعار حقوق الملكية في NOTICE والكود المصدري في مجلد SDK."));
            s2.Children.Add(CreateParagraph("مكتبات Direct3D 12 Agility SDK و NVIDIA DLSS و Streamline تابعة لشركاتها، وتراخيصها محفوظة بجانب ملفاتها داخل Engine."));
            StackPanel lb = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            Button bLic = CreateButton("عرض الترخيص", "FrdSecondaryButton", "\uE8A5");
            bLic.Click += delegate
            {
                string lic = Path.Combine(FrdPaths.EngineRoot, "LICENSE");
                if (File.Exists(lic)) Process.Start("notepad.exe", "\"" + lic + "\"");
            };
            Button bSdk = CreateButton("مجلد الكود المصدري", "FrdSecondaryButton", "\uE943");
            bSdk.Margin = new Thickness(8, 0, 0, 0);
            bSdk.Click += delegate
            {
                string sdk = Path.Combine(FrdPaths.AppRoot, "SDK");
                if (Directory.Exists(sdk)) Process.Start("explorer.exe", "\"" + sdk + "\"");
            };
            lb.Children.Add(bLic);
            lb.Children.Add(bSdk);
            s2.Children.Add(lb);
            c2.Child = s2;
            sp.Children.Add(c2);

            sv.Content = sp;
            return sv;
        }

        public void SetUpdatePill(bool? available, string label)
        {
            if (_updatePill == null) return;
            if (available == null)
            {
                _updatePill.Background = Tint(TextMuted, 0.10);
                _updatePill.BorderBrush = Tint(TextMuted, 0.30);
                _updatePillDot.Fill = TextMuted;
                _updatePillText.Foreground = TextMuted;
                _updatePillText.Text = string.IsNullOrEmpty(label) ? "جاري فحص التحديثات" : label;
                return;
            }
            SolidColorBrush col = available.Value ? AccentBright : OkGreen;
            _updatePill.Background = Tint(col, available.Value ? 0.18 : 0.12);
            _updatePill.BorderBrush = Tint(col, available.Value ? 0.65 : 0.45);
            _updatePillDot.Fill = col;
            _updatePillText.Foreground = available.Value ? B("#BAE6FD") : B("#86EFAC");
            _updatePillText.Text = label;
        }

        public void CheckUpdatesSilently()
        {
            string url = FrdUpdater.ResolveServerUrl(_cfg);
            if (string.IsNullOrWhiteSpace(url))
            {
                SetUpdatePill(null, "التحديثات غير مضبوطة");
                return;
            }
            SetUpdatePill(null, "فحص التحديثات...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateCheckResult r = FrdUpdater.CheckForUpdates(url, AppVersion);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!r.Ok)
                    {
                        SetUpdatePill(null, r.SignatureValid ? "السيرفر غير متصل" : "توقيع غير صالح");
                        if (_lblUpdateStatus != null)
                        {
                            _lblUpdateStatus.Foreground = r.SignatureValid ? WarnAmber : DangerRed;
                            _lblUpdateStatus.Text = r.Error;
                        }
                        return;
                    }
                    if (r.UpdateAvailable)
                    {
                        _pendingUpdate = r.Manifest;
                        if (_btnInstallUpdate != null) _btnInstallUpdate.IsEnabled = true;
                        SetUpdatePill(true, "تحديث جديد v" + r.Manifest.version);
                        if (_lblUpdateStatus != null)
                        {
                            _lblUpdateStatus.Foreground = OkGreen;
                            _lblUpdateStatus.Text = "يتوفر تحديث جديد موثق بتوقيع RSA-3072: الإصدار " + r.Manifest.version + " (الحالي " + AppVersion + ").";
                        }
                        if (_lblUpdateNotes != null && !string.IsNullOrWhiteSpace(r.Manifest.notes))
                        {
                            _lblUpdateNotes.Text = "ملاحظات الإصدار: " + r.Manifest.notes;
                            _lblUpdateNotes.Visibility = Visibility.Visible;
                        }
                        SetStatus("يتوفر تحديث جديد موثق: v" + r.Manifest.version + " — افتح صفحة التحديثات للتثبيت.");
                    }
                    else
                    {
                        SetUpdatePill(false, "محدّث v" + AppVersion);
                        if (_lblUpdateStatus != null)
                        {
                            _lblUpdateStatus.Foreground = OkGreen;
                            _lblUpdateStatus.Text = "أنت تستخدم أحدث إصدار (" + AppVersion + ") — تم التحقق من التوقيع الرقمي بنجاح.";
                        }
                    }
                }));
            });
        }

        private void OnCheckUpdatesClicked(object sender, RoutedEventArgs e)
        {
            string url = (_txtUpdateServer.Text ?? "").Trim();
            _cfg.UpdateServerUrl = url;
            FrdStorage.Save(_cfg);
            _pendingUpdate = null;
            _btnInstallUpdate.IsEnabled = false;
            _lblUpdateNotes.Visibility = Visibility.Collapsed;
            _lblUpdateStatus.Foreground = TextMuted;
            _lblUpdateStatus.Text = "جاري فحص السيرفر والتحقق من التوقيع الرقمي...";
            SetUpdatePill(null, "فحص التحديثات...");
            SetStatus("جاري فحص التحديثات...");

            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateCheckResult r = FrdUpdater.CheckForUpdates(url, AppVersion);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!r.Ok)
                    {
                        _lblUpdateStatus.Foreground = r.SignatureValid ? WarnAmber : DangerRed;
                        _lblUpdateStatus.Text = r.Error;
                        SetUpdatePill(null, r.SignatureValid ? "تعذّر الاتصال" : "توقيع غير صالح");
                        SetStatus("تعذّر إكمال فحص التحديثات.");
                        return;
                    }
                    if (r.UpdateAvailable)
                    {
                        _pendingUpdate = r.Manifest;
                        _btnInstallUpdate.IsEnabled = true;
                        _lblUpdateStatus.Foreground = OkGreen;
                        _lblUpdateStatus.Text = "يتوفر تحديث جديد موثق بتوقيع RSA-3072: الإصدار " + r.Manifest.version + " (الحالي " + AppVersion + ").";
                        SetUpdatePill(true, "تحديث جديد v" + r.Manifest.version);
                        if (!string.IsNullOrWhiteSpace(r.Manifest.notes))
                        {
                            _lblUpdateNotes.Text = "ملاحظات الإصدار: " + r.Manifest.notes;
                            _lblUpdateNotes.Visibility = Visibility.Visible;
                        }
                        SetStatus("يتوفر تحديث جديد موثق: v" + r.Manifest.version);
                    }
                    else
                    {
                        _lblUpdateStatus.Foreground = OkGreen;
                        _lblUpdateStatus.Text = "أنت تستخدم أحدث إصدار (" + AppVersion + ") — التوقيع الرقمي للسيرفر سليم.";
                        SetUpdatePill(false, "محدّث v" + AppVersion);
                        SetStatus("التطبيق محدّث لأحدث إصدار.");
                    }
                }));
            });
        }

        private void OnInstallUpdateClicked(object sender, RoutedEventArgs e)
        {
            if (_pendingUpdate == null) return;
            UpdateManifest target = _pendingUpdate;
            _btnInstallUpdate.IsEnabled = false;
            _lblUpdateStatus.Foreground = TextMuted;
            _lblUpdateStatus.Text = "جاري تنزيل التحديث والتحقق من بصمة SHA-256...";

            ThreadPool.QueueUserWorkItem(delegate
            {
                bool restart = false;
                string err = null;
                try { FrdUpdater.DownloadAndStageUpdate(target, AppendLog, out restart); }
                catch (Exception ex) { err = ex.Message; AppendLog("[خطأ التحديث] " + ex.Message); }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (err != null)
                    {
                        _lblUpdateStatus.Foreground = DangerRed;
                        _lblUpdateStatus.Text = "فشل التحديث (تم الحفاظ على النسخة الحالية): " + err;
                        _btnInstallUpdate.IsEnabled = true;
                        SetStatus("فشل تثبيت التحديث.");
                        return;
                    }
                    _lblUpdateStatus.Foreground = OkGreen;
                    _lblUpdateStatus.Text = restart
                        ? "تم توثيق التحديث بنجاح! جاري إعادة تشغيل FRD..."
                        : "تم تثبيت التحديث والتحقق منه بنجاح.";
                    if (restart) Close();
                }));
            });
        }

        // =====================================================================
        //  DATA
        // =====================================================================

        private void LoadConfigToControls()
        {
            _txtGameDir.Text = _cfg.GameDir ?? "";
            ValidateGameDir();

            string ap = _cfg.ActiveProfile ?? "";
            if (ap.IndexOf("Silent", StringComparison.OrdinalIgnoreCase) >= 0) _rbSilent.IsChecked = true;
            else if (ap.IndexOf("160Hz", StringComparison.OrdinalIgnoreCase) >= 0) _rbPeak.IsChecked = true;
            else _rbSmooth.IsChecked = true;

            SelectCombo(_cmbConsole, _cfg.ConsoleModel);
            SelectCombo(_cmbResolution, _cfg.Resolution);
            SelectCombo(_cmbDlssPreset, _cfg.DlssPreset);
            _chkSmartCulling.IsChecked = _cfg.SmartCulling;
            _chkAutoDldsr.IsChecked = _cfg.AutoDldsr;
            _chkSkipIntro.IsChecked = _cfg.SkipIntro;
            _chkAutoMin.IsChecked = _cfg.AutoMinimize;
            _chkDisableAllMods.IsChecked = _cfg.DisableMods;
            _chkPerfOverlay.IsChecked = _cfg.PerfOverlay;
            _chkFramePacing.IsChecked = _cfg.FramePacing;
            _chkRainFix.IsChecked = _cfg.RainFix;

            SelectCombo(_cmbSubrender, _cfg.SubrenderWorkers.ToString());
            SelectCombo(_cmbThinThreads, _cfg.ThinThreads.ToString());
            SelectCombo(_cmbDstorageGb, _cfg.DstorageCacheGb.ToString());
            SelectCombo(_cmbDsInput, _cfg.DsInput);
            SelectCombo(_cmbDsTriggers, _cfg.DsTriggerStrength);
            _chkDsHaptics.IsChecked = _cfg.DsHaptics;
            if (_txtUpdateServer != null) _txtUpdateServer.Text = FrdUpdater.ResolveServerUrl(_cfg);

            SelectCombo(_cmbUpscaler, GetSetting("upscaler", "dlss"));
            SelectCombo(_cmbUpscalerMode, GetSetting("upscaler_mode", "quality"));
            SelectCombo(_cmbFrameRate, GetSetting("frame_rate", "60"));
            SelectCombo(_cmbFrameGenerator, GetSetting("frame_generator", "dlss"));
            SelectCombo(_cmbFrameGen, GetSetting("frame_generation", "2x"));
            SelectCombo(_cmbReflex, GetSetting("reflex", "on"));
            _chkFrameWarp.IsChecked = GetSetting("frame_warp", "off") == "on";
            _chkRayRecon.IsChecked = GetSetting("ray_reconstruction", "off") == "on";
            SelectCombo(_cmbBvh, GetSetting("bvh_quality", "medium"));
            SelectCombo(_cmbSmallCull, GetSetting("small_cull_threshold", "1"));
            SelectCombo(_cmbLodScale, GetSetting("lod_scale", "0.75"));
            SelectCombo(_cmbDrawScale, GetSetting("draw_scale", "90%"));
            SelectCombo(_cmbCrowd, GetSetting("crowd_density", "85%"));
            SelectCombo(_cmbTraffic, GetSetting("traffic_density", "85%"));
            _chkMotionBlur.IsChecked = GetSetting("motion_blur", "off") == "on";
            _chkHeatHaze.IsChecked = GetSetting("heat_haze", "off") == "on";
        }

        private string GetSetting(string key, string fallback)
        {
            string v;
            if (_cfg.Settings != null && _cfg.Settings.TryGetValue(key, out v) && !string.IsNullOrEmpty(v)) return v;
            return fallback;
        }

        private void OnProfileChosen(string key)
        {
            if (_loading) return;
            _cfg.GameDir = (_txtGameDir.Text ?? "").Trim();
            _cfg.ApplyPreset(key);
            _loading = true;
            try { LoadConfigToControls(); }
            finally { _loading = false; }
            FrdStorage.Save(_cfg);
            RefreshDashboard();
            SetStatus("تم تفعيل البروفايل: " + _cfg.ActiveProfile);
        }

        public void SaveControlsToConfig()
        {
            _cfg.GameDir = (_txtGameDir.Text ?? "").Trim();
            _cfg.ConsoleModel = GetCombo(_cmbConsole, "series-s");
            _cfg.Resolution = GetCombo(_cmbResolution, "2560x1440");
            _cfg.DlssPreset = GetCombo(_cmbDlssPreset, "K");
            _cfg.SmartCulling = _chkSmartCulling.IsChecked == true;
            _cfg.AutoDldsr = _chkAutoDldsr.IsChecked == true;
            _cfg.SkipIntro = _chkSkipIntro.IsChecked == true;
            _cfg.AutoMinimize = _chkAutoMin.IsChecked == true;
            _cfg.DisableMods = _chkDisableAllMods.IsChecked == true;
            _cfg.PerfOverlay = _chkPerfOverlay.IsChecked == true;
            _cfg.FramePacing = _chkFramePacing.IsChecked == true;
            _cfg.RainFix = _chkRainFix.IsChecked == true;

            int n;
            if (int.TryParse(GetCombo(_cmbSubrender, "6"), out n)) _cfg.SubrenderWorkers = n;
            if (int.TryParse(GetCombo(_cmbThinThreads, "4"), out n)) _cfg.ThinThreads = n;
            if (int.TryParse(GetCombo(_cmbDstorageGb, "16"), out n)) _cfg.DstorageCacheGb = n;

            _cfg.DsInput = GetCombo(_cmbDsInput, "auto");
            _cfg.DsTriggerStrength = GetCombo(_cmbDsTriggers, "strong");
            _cfg.DsHaptics = _chkDsHaptics.IsChecked == true;
            if (_txtUpdateServer != null) _cfg.UpdateServerUrl = (_txtUpdateServer.Text ?? "").Trim();

            _cfg.Settings["upscaler"] = GetCombo(_cmbUpscaler, "dlss");
            _cfg.Settings["upscaler_mode"] = GetCombo(_cmbUpscalerMode, "quality");
            _cfg.Settings["frame_rate"] = GetCombo(_cmbFrameRate, "60");
            _cfg.Settings["frame_generator"] = GetCombo(_cmbFrameGenerator, "dlss");
            _cfg.Settings["frame_generation"] = GetCombo(_cmbFrameGen, "2x");
            _cfg.Settings["reflex"] = GetCombo(_cmbReflex, "on");
            _cfg.Settings["frame_warp"] = (_chkFrameWarp.IsChecked == true) ? "on" : "off";
            _cfg.Settings["ray_reconstruction"] = (_chkRayRecon.IsChecked == true) ? "on" : "off";
            _cfg.Settings["bvh_quality"] = GetCombo(_cmbBvh, "medium");
            _cfg.Settings["small_cull_threshold"] = GetCombo(_cmbSmallCull, "1");
            string lod = GetCombo(_cmbLodScale, "0.75");
            _cfg.Settings["lod_scale"] = lod;
            _cfg.Settings["grass_lod"] = lod;
            _cfg.Settings["draw_scale"] = GetCombo(_cmbDrawScale, "90%");
            _cfg.Settings["crowd_density"] = GetCombo(_cmbCrowd, "85%");
            _cfg.Settings["traffic_density"] = GetCombo(_cmbTraffic, "85%");
            _cfg.Settings["motion_blur"] = (_chkMotionBlur.IsChecked == true) ? "on" : "off";
            _cfg.Settings["heat_haze"] = (_chkHeatHaze.IsChecked == true) ? "on" : "off";

            FrdStorage.Save(_cfg);
        }

        private void RefreshDashboard()
        {
            if (_tileCpuValue == null) return;
            string cpu = ShortCpu(FrdNative.GetCpuName());
            string cpuVendor = cpu.StartsWith("AMD ", StringComparison.OrdinalIgnoreCase) ? "AMD" : (cpu.StartsWith("Intel", StringComparison.OrdinalIgnoreCase) ? "Intel" : "");
            _tileCpuValue.Text = Regex.Replace(cpu, @"^(AMD|Intel\(R\) Core\(TM\)|Intel)\s+", "", RegexOptions.IgnoreCase);
            _tileCpuSub.Text = Environment.ProcessorCount + " خيط معالجة";

            bool dual;
            string gpu = FrdNative.GetGpuSummary(out dual);
            string gpuName = SplitFirst(gpu);
            string gpuVendor = gpuName.StartsWith("NVIDIA", StringComparison.OrdinalIgnoreCase) ? "NVIDIA" : "";
            _tileGpuValue.Text = Regex.Replace(gpuName, @"^(NVIDIA\s+GeForce|NVIDIA|AMD Radeon\(TM\)|AMD)\s+", "", RegexOptions.IgnoreCase);
            string gpuRest = SplitRest(gpu);
            _tileGpuSub.Text = gpuRest.Length > 0 ? gpuRest : "Direct3D 12";

            FrdNative.DEVMODEW d = FrdNative.GetCurrentDisplay();
            FrdNative.DEVMODEW dl;
            bool dldsr = FrdNative.FindDisplayMode(2560, 1440, 165, out dl);
            _tileDispValue.FlowDirection = FlowDirection.LeftToRight;
            _tileDispValue.TextAlignment = TextAlignment.Right;
            _tileDispValue.Text = d.dmPelsWidth + " × " + d.dmPelsHeight;
            _tileDispSub.Text = dldsr
                ? "1440p DLDSR متاحة"
                : (d.dmPelsWidth < 2560
                    ? "NVIDIA DSR غير متاح؛ أعلى وضع ظاهر " + d.dmPelsWidth + "×" + d.dmPelsHeight + " @ " + d.dmDisplayFrequency + "Hz"
                    : "دقة الشاشة الأصلية @ " + d.dmDisplayFrequency + "Hz");

            string profileName = _rbSilent.IsChecked == true ? "هادئ وبارد" : (_rbPeak.IsChecked == true ? "أقصى سلاسة" : "متوازن");
            _heroProfileChip.Text = "البروفايل: " + profileName + "  •  " + GetSetting("frame_rate", "60") + " أساسي × DLSS " + GetSetting("frame_generation", "2x");

            bool gameOk = IsGameDirValid();
            if (_activeProcess != null && !_activeProcess.HasExited)
            {
                _heroTitle.Text = "اللعبة تعمل الآن";
                _heroSub.Text = "يمكنك متابعة المخرجات من صفحة سجل المحرك.";
            }
            else if (gameOk)
            {
                _heroTitle.Text = "جاهز للانطلاق";
                _heroSub.Text = "الدقة " + GetCombo(_cmbResolution, _cfg.Resolution) + " • " + GetCombo(_cmbConsole, _cfg.ConsoleModel) + " • DLSS " + GetSetting("upscaler_mode", "quality");
            }
            else
            {
                _heroTitle.Text = "خطوة واحدة وتبدأ";
                _heroSub.Text = "اختر مجلد اللعبة من الأسفل، وبعدها اضغط تشغيل.";
            }
        }

        // =====================================================================
        //  GAME / ENGINE
        // =====================================================================

        private void BrowseGameFolder(object sender, RoutedEventArgs e)
        {
            System.Windows.Forms.OpenFileDialog dlg = new System.Windows.Forms.OpenFileDialog();
            dlg.Title = "اختر ملف اللعبة game_scarlett_master.exe";
            dlg.Filter = "game_scarlett_master.exe|game_scarlett_master.exe|Executables (*.exe)|*.exe";
            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                _txtGameDir.Text = Path.GetDirectoryName(dlg.FileName);
                SaveControlsToConfig();
                RefreshDashboard();
            }
        }

        private bool IsGameDirValid()
        {
            string dir = (_txtGameDir.Text ?? "").Trim();
            return dir.Length > 0 && File.Exists(Path.Combine(dir, "game_scarlett_master.exe"));
        }

        private bool ValidateGameDir()
        {
            if (_lblGameStatus == null) return false;
            string dir = (_txtGameDir.Text ?? "").Trim();
            if (dir.Length == 0)
            {
                SetGameStatus("\uE7BA", "لم يتم اختيار مجلد اللعبة بعد.", WarnAmber);
                return false;
            }
            if (IsGameDirValid())
            {
                SetGameStatus("\uE73E", "تم العثور على game_scarlett_master.exe", OkGreen);
                return true;
            }
            SetGameStatus("\uE711", "لا يوجد game_scarlett_master.exe في هذا المجلد.", DangerRed);
            return false;
        }

        private void SetGameStatus(string glyph, string text, Brush color)
        {
            _lblGameIcon.Text = glyph;
            _lblGameIcon.Foreground = color;
            _lblGameStatus.Text = text;
            _lblGameStatus.Foreground = color;
        }

        private void ConfigureEngineEnvironment(ProcessStartInfo psi, bool isPlay)
        {
            psi.EnvironmentVariables["LARP_LOG"] = "info";
            psi.EnvironmentVariables["NO_COLOR"] = "1";
            psi.EnvironmentVariables["LARP_GAME_DIR"] = _cfg.GameDir;
            psi.EnvironmentVariables["LARP_DATA_DIR"] = FrdPaths.DataDir;
            psi.EnvironmentVariables["LARP_CACHE_DIR"] = FrdPaths.CacheDir;
            psi.EnvironmentVariables["LARP_SHADER_REPLACE"] = FrdPaths.ShaderReplaceDir;
            psi.EnvironmentVariables["LARP_DLSS_PATH"] = Path.Combine(FrdPaths.EngineRoot, "dlss");
            psi.EnvironmentVariables["LARP_FSR_PATH"] = Path.Combine(FrdPaths.EngineRoot, "fsr");
            psi.EnvironmentVariables["LARP_XESS_PATH"] = Path.Combine(FrdPaths.EngineRoot, "xess");
            string slDir = Path.Combine(FrdPaths.EngineRoot, "streamline");
            if (File.Exists(Path.Combine(slDir, "sl.interposer.dll"))) psi.EnvironmentVariables["LARP_STREAMLINE_DIR"] = slDir;

            psi.EnvironmentVariables["LARP_MNK_BINDINGS"] = FrdPaths.BindingsIni;
            string launchResolution = _cfg.Resolution;
            if (isPlay)
            {
                FrdNative.DEVMODEW current = FrdNative.GetCurrentDisplay();
                string[] requested = (launchResolution ?? "").Split('x');
                uint requestedWidth, requestedHeight;
                if (requested.Length == 2 && uint.TryParse(requested[0], out requestedWidth)
                    && uint.TryParse(requested[1], out requestedHeight)
                    && current.dmPelsWidth > 0 && current.dmPelsHeight > 0
                    && (requestedWidth > current.dmPelsWidth || requestedHeight > current.dmPelsHeight)
                    && (requestedWidth != current.dmPelsWidth || requestedHeight != current.dmPelsHeight))
                {
                    launchResolution = current.dmPelsWidth + "x" + current.dmPelsHeight;
                    AppendLog("[FRD] وضع " + _cfg.Resolution + " غير مفعّل في تعريف الشاشة؛ أستخدم " + launchResolution + " حتى لا تُقص الصورة.");
                }
            }
            psi.EnvironmentVariables["LARP_RESOLUTION"] = launchResolution;
            psi.EnvironmentVariables["LARP_RT"] = "hardware";
            psi.EnvironmentVariables["LARP_ULTRAWIDE"] = _cfg.Ultrawide ? "1" : "0";
            if (FrdHardware.IsNvidiaAdapter())
            {
                psi.EnvironmentVariables["LARP_HOST_NVIDIA"] = "1";
                psi.EnvironmentVariables["LARP_HOST_MAX_WAVE"] = "32";
            }
            if (_cfg.DlssPreset != "default") psi.EnvironmentVariables["LARP_DLSS_PRESET"] = _cfg.DlssPreset;
            if (_cfg.SubrenderWorkers >= 5 && _cfg.SubrenderWorkers <= 8) psi.EnvironmentVariables["LARP_SUBRENDER_WORKERS"] = _cfg.SubrenderWorkers.ToString();
            psi.EnvironmentVariables["LARP_DSTORAGE_CACHE_GB"] = _cfg.DstorageCacheGb.ToString();
            psi.EnvironmentVariables["LARP_PERF_OVERLAY"] = _cfg.PerfOverlay ? "1" : "0";
            psi.EnvironmentVariables["LARP_FRAME_PACING"] = _cfg.FramePacing ? "1" : "0";
            psi.EnvironmentVariables["LARP_FRAME_WAITABLE_TIMER"] = "1";
            psi.EnvironmentVariables["LARP_RAIN_FIX"] = _cfg.RainFix ? "1" : "0";
            psi.EnvironmentVariables["LARP_LAZY_PIPELINES"] = "0";
            if (_cfg.DisableMods) psi.EnvironmentVariables["LARP_NO_MODS"] = "1";

            psi.EnvironmentVariables["LARP_CULL_FIRST"] = "1";
            if (_cfg.SmartCulling)
            {
                psi.EnvironmentVariables["LARP_ADAPTIVE_MIP_LIMITS"] = "1";
                psi.EnvironmentVariables["LARP_INFLATE_CACHE_MB"] = _cfg.InflateCacheMb.ToString();
            }
            psi.EnvironmentVariables["LARP_CORES"] = "fast";
            psi.EnvironmentVariables["LARP_AUDIO_CORES"] = "primary";
            psi.EnvironmentVariables["LARP_THIN_THREADS"] = _cfg.ThinThreads.ToString();
            psi.EnvironmentVariables["LARP_THIN_STREAM_YIELD"] = "1";
            psi.EnvironmentVariables["LARP_COPY_SLAB_REUSE"] = "1";

            if (isPlay && _cfg.DsInput == "native")
            {
                psi.EnvironmentVariables["LARP_DUALSENSE"] = "native";
                psi.EnvironmentVariables["LARP_DS_SDL"] = "0";
            }
            else if (isPlay && _cfg.DsInput == "sdl")
            {
                psi.EnvironmentVariables["LARP_DUALSENSE"] = "auto";
                psi.EnvironmentVariables["LARP_DS_SDL"] = "1";
            }
            psi.EnvironmentVariables["LARP_DS_TRIGGER_STRENGTH"] = _cfg.DsTriggerStrength;
            if (!_cfg.DsHaptics) psi.EnvironmentVariables["LARP_DS_HAPTICS"] = "0";
        }

        private void OnPlayClicked(object sender, RoutedEventArgs e)
        {
            if (_activeProcess != null && !_activeProcess.HasExited)
            {
                try { _activeProcess.Kill(); } catch { }
                return;
            }
            SaveControlsToConfig();
            if (!ValidateGameDir())
            {
                MessageBox.Show(this, "اختر مجلد اللعبة الذي يحتوي على game_scarlett_master.exe أولاً.", "FRD Engine", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!File.Exists(FrdPaths.CoreExe))
            {
                MessageBox.Show(this, "لم يتم العثور على Engine\\FRD-Core.exe.", "FRD Engine", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            if (!FrdRuntimes.AllCoreRuntimesVerified())
            {
                if (MessageBox.Show(this, "بعض مكتبات التشغيل ناقصة. تريد تحميلها الآن؟", "FRD Engine", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    SelectTab(4);
                    OnRepairRuntimesClicked(null, null);
                }
                return;
            }

            FrdNative.PinHighPerfGpu();
            _displaySwitched = false;
            if (_cfg.AutoDldsr && _cfg.Resolution == "2560x1440")
            {
                _originalDisplay = FrdNative.GetCurrentDisplay();
                if (_originalDisplay.dmPelsWidth != 2560 || _originalDisplay.dmPelsHeight != 1440)
                {
                    FrdNative.DEVMODEW target;
                    if (FrdNative.FindDisplayMode(2560, 1440, 165, out target) && FrdNative.ApplyDisplayMode(target))
                    {
                        _displaySwitched = true;
                        AppendLog(string.Format("[FRD] الشاشة على DLDSR 2560x1440 @ {0}Hz.", target.dmDisplayFrequency));
                    }
                }
            }

            string gameExe = Path.Combine(_cfg.GameDir, "game_scarlett_master.exe");
            StringBuilder args = new StringBuilder();
            args.Append("run \"").Append(gameExe).Append("\" --execute --console ").Append(_cfg.ConsoleModel);
            if (_cfg.SkipIntro) args.Append(" -- -skipToIIS");
            StartEngineProcess(args.ToString(), true);
            if (_cfg.AutoMinimize) WindowState = WindowState.Minimized;
        }

        private void OnPrepareShadersClicked(object sender, RoutedEventArgs e)
        {
            if (_activeProcess != null && !_activeProcess.HasExited) return;
            SaveControlsToConfig();
            if (!ValidateGameDir())
            {
                MessageBox.Show(this, "اختر مجلد اللعبة أولاً.", "FRD Engine", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            SelectTab(7);
            StartEngineProcess("prepare-shaders \"" + _cfg.GameDir + "\" --pipelines", false);
        }

        private void StartEngineProcess(string args, bool isPlay)
        {
            ProcessStartInfo psi = new ProcessStartInfo(FrdPaths.CoreExe, args);
            psi.WorkingDirectory = FrdPaths.EngineRoot;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            ConfigureEngineEnvironment(psi, isPlay);

            AppendLog("[FRD] FRD-Core.exe " + args);
            Process p = new Process();
            p.StartInfo = psi;
            p.EnableRaisingEvents = true;
            p.OutputDataReceived += delegate(object s, DataReceivedEventArgs ev) { if (!string.IsNullOrEmpty(ev.Data)) AppendLog(FrdReEngine.SanitizeLog(ev.Data)); };
            p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs ev) { if (!string.IsNullOrEmpty(ev.Data)) AppendLog(FrdReEngine.SanitizeLog(ev.Data)); };
            p.Exited += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    RestoreDisplayIfNeeded();
                    SetButtonContent(_btnPlay, "\uE768", "تشغيل اللعبة");
                    _btnPlay.SetResourceReference(StyleProperty, "FrdPrimaryButton");
                    _btnPrepare.IsEnabled = true;
                    if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                    int code = 0;
                    try { code = p.ExitCode; } catch { }
                    _activeProcess = null;
                    SetEngineState(false);
                    RefreshDashboard();
                    SetStatus("انتهت جلسة المحرك (رمز الخروج " + code + ").");
                }));
            };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            _activeProcess = p;

            if (isPlay)
            {
                SetButtonContent(_btnPlay, "\uE71A", "إيقاف اللعبة");
                _btnPlay.SetResourceReference(StyleProperty, "FrdDangerButton");
            }
            _btnPrepare.IsEnabled = false;
            SetEngineState(true);
            RefreshDashboard();
            SetStatus(isPlay ? "اللعبة قيد التشغيل..." : "جاري تحضير المظللات...");
        }

        private void RestoreDisplayIfNeeded()
        {
            if (!_displaySwitched) return;
            FrdNative.ApplyDisplayMode(_originalDisplay);
            _displaySwitched = false;
            AppendLog(string.Format("[FRD] استعادة دقة سطح المكتب {0}x{1} @ {2}Hz.", _originalDisplay.dmPelsWidth, _originalDisplay.dmPelsHeight, _originalDisplay.dmDisplayFrequency));
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            RestoreDisplayIfNeeded();
            try { SaveControlsToConfig(); } catch { }
        }

        private void SetEngineState(bool running)
        {
            _engineDot.Fill = running ? OkGreen : TextDim;
            _engineText.Text = running ? "المحرك يعمل" : "المحرك متوقف";
            _engineText.Foreground = running ? B("#86EFAC") : TextMuted;
        }

        // =====================================================================
        //  MODS / RUNTIMES / PC SETUP / RE
        // =====================================================================

        private void RefreshModsList()
        {
            if (_modsListPanel == null) return;
            _modsListPanel.Children.Clear();
            FrdPaths.EnsureDirectories();

            List<KeyValuePair<string, bool>> items = new List<KeyValuePair<string, bool>>();
            foreach (string f in Directory.GetFiles(FrdPaths.ModsDir))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".dll" || ext == ".asi") items.Add(new KeyValuePair<string, bool>(f, true));
            }
            foreach (string f in Directory.GetFiles(FrdPaths.DisabledModsDir))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".dll" || ext == ".asi") items.Add(new KeyValuePair<string, bool>(f, false));
            }

            if (items.Count == 0)
            {
                _modsListPanel.Children.Add(CreateEmptyState("\uEA86", "لا توجد إضافات حالياً", "اضغط إضافة لاختيار ملف .dll أو .asi"));
                return;
            }

            foreach (KeyValuePair<string, bool> item in items)
            {
                string path = item.Key;
                bool enabled = item.Value;
                string name = Path.GetFileName(path);
                Border row = CreateRow();
                Grid g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(CreateIconBadge("\uEA86", enabled ? AccentCyan : TextDim));
                StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
                info.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, Foreground = enabled ? TextPrimary : TextMuted, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left });
                info.Children.Add(new TextBlock { Text = enabled ? "مفعّلة" : "معطّلة", FontSize = 11.5, Foreground = enabled ? OkGreen : TextDim });
                Grid.SetColumn(info, 1);
                g.Children.Add(info);
                Button toggle = CreateButton(enabled ? "تعطيل" : "تفعيل", enabled ? "FrdSecondaryButton" : "FrdPrimaryButton", null);
                toggle.Click += delegate
                {
                    string dst = enabled ? Path.Combine(FrdPaths.DisabledModsDir, name) : Path.Combine(FrdPaths.ModsDir, name);
                    if (File.Exists(dst)) File.Delete(dst);
                    File.Move(path, dst);
                    RefreshModsList();
                };
                Grid.SetColumn(toggle, 2);
                g.Children.Add(toggle);
                row.Child = g;
                _modsListPanel.Children.Add(row);
            }
        }

        public void RefreshRuntimeStatus(bool async)
        {
            SetRuntimePill(null);
            WaitCallback work = delegate
            {
                bool[] ok = new bool[FrdRuntimes.Components.Length];
                for (int i = 0; i < ok.Length; i++) ok[i] = FrdRuntimes.IsComponentVerified(FrdRuntimes.Components[i]);
                Action apply = delegate { _runtimeOk = ok; RenderRuntimes(); };
                if (async) Dispatcher.BeginInvoke(apply); else apply();
            };
            if (async) ThreadPool.QueueUserWorkItem(work); else work(null);
        }

        private void RenderRuntimes()
        {
            int okCount = 0;
            _runtimesPanel.Children.Clear();
            for (int i = 0; i < FrdRuntimes.Components.Length; i++)
            {
                RuntimeComponentInfo c = FrdRuntimes.Components[i];
                bool ok = _runtimeOk != null && _runtimeOk[i];
                if (ok) okCount++;
                Border row = CreateRow();
                Grid g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(CreateIconBadge("\uE7B8", ok ? OkGreen : WarnAmber));
                StackPanel left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
                left.Children.Add(new TextBlock { Text = c.Title, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left });
                left.Children.Add(new TextBlock { Text = "Engine\\" + c.RelativeFile + "   SHA-256 " + c.ExpectedSha256.Substring(0, 12) + "…", FontSize = 11, Foreground = TextDim, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left });
                Grid.SetColumn(left, 1);
                g.Children.Add(left);
                Border chip = CreateStatusChip(ok ? "موثقة" : "ناقصة", ok ? OkGreen : WarnAmber);
                Grid.SetColumn(chip, 2);
                g.Children.Add(chip);
                row.Child = g;
                _runtimesPanel.Children.Add(row);
            }
            int total = FrdRuntimes.Components.Length;
            SetRuntimePill(okCount == total);
            if (_tileRtValue != null)
            {
                _tileRtValue.Text = okCount + " / " + total + " موثقة";
                _tileRtSub.Text = okCount == total ? "كل المكتبات جاهزة" : "افتح صفحة المكتبات للإصلاح";
            }
        }

        private void SetRuntimePill(bool? ok)
        {
            if (_runtimePill == null) return;
            if (ok == null)
            {
                _runtimePill.Background = Tint(TextMuted, 0.10);
                _runtimePill.BorderBrush = Tint(TextMuted, 0.35);
                _runtimePillDot.Fill = TextMuted;
                _runtimePillText.Foreground = TextMuted;
                _runtimePillText.Text = "جاري فحص المكتبات";
                if (_tileRtValue != null) { _tileRtValue.Text = "جاري الفحص..."; _tileRtSub.Text = "SHA-256"; }
                return;
            }
            SolidColorBrush col = ok.Value ? OkGreen : WarnAmber;
            _runtimePill.Background = Tint(col, 0.12);
            _runtimePill.BorderBrush = Tint(col, 0.45);
            _runtimePillDot.Fill = col;
            _runtimePillText.Foreground = ok.Value ? B("#86EFAC") : B("#FCD34D");
            _runtimePillText.Text = ok.Value ? "المكتبات موثقة" : "مكتبات ناقصة";
        }

        private void OnRepairRuntimesClicked(object sender, RoutedEventArgs e)
        {
            SetStatus("جاري فحص وتحميل المكتبات...");
            SetRuntimePill(null);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = null;
                try { FrdRuntimes.RepairMissingRuntimes(delegate(string msg) { AppendLog(msg); }); }
                catch (Exception ex) { err = ex.Message; AppendLog("[خطأ] " + ex.Message); }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    RefreshRuntimeStatus(true);
                    SetStatus(err == null ? "اكتمل فحص المكتبات." : "تعذّر تحميل مكتبة: " + err);
                }));
            });
        }

        private void RefreshPcSetupPanel()
        {
            if (_pcSetupPanel == null) return;
            _pcSetupPanel.Children.Clear();

            bool dual;
            string gpu = FrdNative.GetGpuSummary(out dual);
            bool pinned = FrdNative.IsHighPerfGpuPinned();
            bool hags = FrdNative.IsHagsEnabled();
            FrdNative.MEMORYSTATUSEX mem = new FrdNative.MEMORYSTATUSEX();
            FrdNative.GlobalMemoryStatusEx(mem);
            double ramGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
            double commitGb = mem.ullTotalPageFile / (1024.0 * 1024.0 * 1024.0);
            FrdNative.DEVMODEW cur = FrdNative.GetCurrentDisplay();
            FrdNative.DEVMODEW dl;
            bool dldsr = FrdNative.FindDisplayMode(2560, 1440, 165, out dl);

            AddCheckRow("\uE950", "المعالج", ShortCpu(FrdNative.GetCpuName()), true, "متوافق");
            AddCheckRow("\uE7F4", "كرت الشاشة", gpu, true, "جاهز");
            AddCheckRow("\uE945", "تثبيت المحرك على الكرت الأقوى", dual ? "يوجد كرت مدمج + كرت منفصل" : "كرت واحد", pinned, pinned ? "مثبّت" : "يحتاج تثبيت");
            AddCheckRow("\uE9F5", "جدولة الكرت بالعتاد (HAGS)", "مطلوبة لتوليد الإطارات DLSS", hags, hags ? "مفعّلة" : "غير مفعّلة");
            AddCheckRow("\uE964", "الذاكرة والـ Pagefile", string.Format("RAM {0:F0} GB  •  المجموع مع Pagefile {1:F0} GB", ramGb, commitGb), commitGb >= 30.0, commitGb >= 30.0 ? "كافية" : "يُفضّل زيادتها");
            AddCheckRow("\uE7F8", "الشاشة و DLDSR", string.Format("الحالية {0}×{1} @ {2}Hz", cur.dmPelsWidth, cur.dmPelsHeight, cur.dmDisplayFrequency), dldsr || cur.dmPelsWidth >= 2560, dldsr ? "DLDSR متاحة" : "فعّل DSR 2.25x من لوحة NVIDIA");
            if (cur.dmDisplayFrequency > 0 && cur.dmDisplayFrequency < 120)
                AddCheckRow("\uE916", "تردد الشاشة", "الشاشة تدعم 165Hz لكنها تعمل حالياً على " + cur.dmDisplayFrequency + "Hz", false, "غيّره من إعدادات العرض");
        }

        private void AddCheckRow(string glyph, string title, string detail, bool ok, string badge)
        {
            Border row = CreateRow();
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(CreateIconBadge(glyph, ok ? AccentCyan : WarnAmber));
            StackPanel left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            left.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary });
            left.Children.Add(new TextBlock { Text = detail, FontSize = 11.5, Foreground = TextMuted, TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(left, 1);
            g.Children.Add(left);
            UIElement chip = CreateStatusChip(badge, ok ? OkGreen : WarnAmber);
            Grid.SetColumn(chip, 2);
            g.Children.Add(chip);
            row.Child = g;
            _pcSetupPanel.Children.Add(row);
        }

        private void OnApplyPcSetupClicked(object sender, RoutedEventArgs e)
        {
            FrdNative.PinHighPerfGpu();
            if (File.Exists(FrdPaths.CoreExe))
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(FrdPaths.CoreExe, "nvprofile");
                    psi.WorkingDirectory = FrdPaths.EngineRoot;
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    using (Process p = Process.Start(psi)) { p.WaitForExit(5000); }
                }
                catch { }
            }
            RefreshPcSetupPanel();
            SetStatus("تم تثبيت المحرك على كرت RTX 5070.");
        }

        private void OnReInspectFile(object sender, RoutedEventArgs e)
        {
            System.Windows.Forms.OpenFileDialog dlg = new System.Windows.Forms.OpenFileDialog();
            dlg.InitialDirectory = FrdPaths.EngineRoot;
            dlg.Filter = "PE64 (*.exe;*.dll)|*.exe;*.dll|All Files (*.*)|*.*";
            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) RunReAsync(dlg.FileName, false);
        }

        private void OnReInspectShader(object sender, RoutedEventArgs e)
        {
            System.Windows.Forms.OpenFileDialog dlg = new System.Windows.Forms.OpenFileDialog();
            dlg.InitialDirectory = FrdPaths.ShaderReplaceDir;
            dlg.Filter = "Shader Containers (*.dxil;*.sgd5;*.bin)|*.dxil;*.sgd5;*.bin|All Files (*.*)|*.*";
            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) RunReAsync(dlg.FileName, false);
        }

        private void OnReCensus(object sender, RoutedEventArgs e)
        {
            string target = (_txtGameDir.Text ?? "").Trim();
            if (target.Length == 0 || !Directory.Exists(target))
            {
                System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog();
                fbd.Description = "اختر مجلد اللعبة";
                if (fbd.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                target = fbd.SelectedPath;
            }
            RunReAsync(target, true);
        }

        private void RunReAsync(string target, bool isFolder)
        {
            _txtReOutput.Text = "جاري الفحص: " + target + " ...";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string res;
                try { res = isFolder ? FrdReEngine.AnalyzeFolderCensus(target, AppendLog) : FrdReEngine.AnalyzeFile(target, AppendLog); }
                catch (Exception ex) { res = "خطأ أثناء التحليل: " + ex.Message; }
                Dispatcher.BeginInvoke(new Action(delegate { _txtReOutput.Text = res; SetStatus("اكتمل الفحص وحُفظ التقرير في Reports."); }));
            });
        }

        private void AppendLog(string line)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_txtConsole == null) return;
                _txtConsole.AppendText(line + "\r\n");
                _txtConsole.ScrollToEnd();
            }));
        }

        private void SetStatus(string text)
        {
            if (_footerStatus != null) _footerStatus.Text = text;
        }

        // =====================================================================
        //  UI FACTORY
        // =====================================================================

        private static ScrollViewer CreateScroll()
        {
            return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 8, 0) };
        }

        private static Border CreateCard()
        {
            return new Border
            {
                Background = BgCard,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(22, 18, 22, 18),
                Margin = new Thickness(0, 0, 0, 14)
            };
        }

        private static Border CreateRow()
        {
            return new Border
            {
                Background = BgRow,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 10, 14, 10),
                Margin = new Thickness(0, 0, 0, 8)
            };
        }

        private static UIElement CreatePageHeader(string title, string subtitle)
        {
            StackPanel sp = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 25, FontWeight = FontWeights.Bold, Foreground = TextPrimary });
            if (subtitle != null)
                sp.Children.Add(new TextBlock { Text = subtitle, FontSize = 13, Foreground = TextMuted, Margin = new Thickness(0, 5, 0, 0), TextWrapping = TextWrapping.Wrap });
            return sp;
        }

        private static UIElement CreateSectionTitle(string glyph, string text, string hint)
        {
            Grid g = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Border ic = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(10), Background = Tint(AccentCyan, 0.14), VerticalAlignment = VerticalAlignment.Top };
            ic.Child = new TextBlock { Text = glyph, FontFamily = new FontFamily(IconFont), FontSize = 15, Foreground = AccentBright, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(ic);
            StackPanel t = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = text, FontSize = 15.5, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary });
            if (hint != null) t.Children.Add(new TextBlock { Text = hint, FontSize = 12, Foreground = TextMuted, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            return g;
        }

        private static TextBlock CreateParagraph(string text)
        {
            return new TextBlock { Text = text, FontSize = 13, Foreground = B("#C3CEDF"), TextWrapping = TextWrapping.Wrap, LineHeight = 21, Margin = new Thickness(0, 0, 0, 8) };
        }

        private static Grid CreateFieldRow(string label, string hint, FrameworkElement control)
        {
            Grid g = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });
            StackPanel l = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            l.Children.Add(new TextBlock { Text = label, FontSize = 13.5, Foreground = TextPrimary, TextWrapping = TextWrapping.Wrap });
            if (hint != null) l.Children.Add(new TextBlock { Text = hint, FontSize = 11.5, Foreground = TextDim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
            g.Children.Add(l);
            Grid.SetColumn(control, 1);
            control.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(control);
            return g;
        }

        private static UIElement CreateStackedField(string label, string hint, FrameworkElement control)
        {
            StackPanel sp = new StackPanel { Margin = new Thickness(8, 0, 8, 10) };
            sp.Children.Add(new TextBlock { Text = label, FontSize = 13, Foreground = TextPrimary });
            if (hint != null) sp.Children.Add(new TextBlock { Text = hint, FontSize = 11.5, Foreground = TextDim, Margin = new Thickness(0, 2, 0, 6), TextTrimming = TextTrimming.CharacterEllipsis });
            sp.Children.Add(control);
            return sp;
        }

        private static CheckBox CreateCheck(string text, string hint)
        {
            CheckBox cb = new CheckBox();
            StackPanel c = new StackPanel();
            c.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 13.5 });
            if (hint != null) c.Children.Add(new TextBlock { Text = hint, TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Foreground = TextDim, Margin = new Thickness(0, 2, 12, 0) });
            cb.Content = c;
            return cb;
        }

        private static ComboBox CreateCombo(string[] items)
        {
            ComboBox cb = new ComboBox();
            foreach (string it in items) cb.Items.Add(it);
            if (items.Length > 0) cb.SelectedIndex = 0;
            return cb;
        }

        private static TextBox CreateTextBox()
        {
            return new TextBox { Height = 38, VerticalContentAlignment = VerticalAlignment.Center, FontSize = 13, FlowDirection = FlowDirection.LeftToRight };
        }

        private static TextBox CreateCodeBox(bool readOnly)
        {
            return new TextBox
            {
                IsReadOnly = readOnly,
                AcceptsReturn = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = B("#060A13"),
                Foreground = B("#D6DEEA"),
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 12.5,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Thickness(14, 12, 14, 12),
                TextWrapping = TextWrapping.NoWrap
            };
        }

        private static Button CreateButton(string text, string styleKey, string glyph)
        {
            Button b = new Button();
            b.SetResourceReference(StyleProperty, styleKey);
            SetButtonContent(b, glyph, text);
            return b;
        }

        private static void SetButtonContent(Button b, string glyph, string text)
        {
            if (glyph == null)
            {
                b.Content = text;
                return;
            }
            StackPanel c = new StackPanel { Orientation = Orientation.Horizontal };
            c.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily(IconFont), FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 9, 0) });
            c.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            b.Content = c;
        }

        private static Border CreateIconBadge(string glyph, SolidColorBrush color)
        {
            Border ic = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(10), Background = Tint(color, 0.14), VerticalAlignment = VerticalAlignment.Center };
            ic.Child = new TextBlock { Text = glyph, FontFamily = new FontFamily(IconFont), FontSize = 15, Foreground = color, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            return ic;
        }

        private static Border CreateStatusChip(string text, SolidColorBrush color)
        {
            Border chip = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 4, 10, 4), Background = Tint(color, 0.12), BorderBrush = Tint(color, 0.35), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center };
            chip.Child = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = color };
            return chip;
        }

        private static UIElement CreateEmptyState(string glyph, string title, string hint)
        {
            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 26, 0, 26) };
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily(IconFont), FontSize = 34, Foreground = TextDim, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = title, FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = TextMuted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) });
            sp.Children.Add(new TextBlock { Text = hint, FontSize = 12, Foreground = TextDim, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
            return sp;
        }

        private static Border CreateStatTile(string glyph, string label, SolidColorBrush accent, out TextBlock value, out TextBlock sub)
        {
            Border tile = new Border { Background = BgCard, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(16, 14, 16, 14), Margin = new Thickness(6) };
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Border ic = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(12), Background = Tint(accent, 0.15), VerticalAlignment = VerticalAlignment.Center };
            ic.Child = new TextBlock { Text = glyph, FontFamily = new FontFamily(IconFont), FontSize = 18, Foreground = accent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(ic);
            StackPanel t = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Foreground = TextMuted });
            value = new TextBlock { FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) };
            sub = new TextBlock { FontSize = 11.5, Foreground = TextDim, TextTrimming = TextTrimming.CharacterEllipsis };
            t.Children.Add(value);
            t.Children.Add(sub);
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            tile.Child = g;
            return tile;
        }

        private static RadioButton CreateProfileCard(string title, string fps, string formula, string desc, string badge)
        {
            RadioButton rb = new RadioButton { GroupName = "frd-profile", Margin = new Thickness(6) };
            rb.SetResourceReference(StyleProperty, "FrdProfileCard");
            StackPanel sp = new StackPanel();
            Grid top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.Children.Add(new TextBlock { Text = title, FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary, VerticalAlignment = VerticalAlignment.Center });
            if (badge != null)
            {
                Border b = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 2, 8, 3), Background = Tint(AccentCyan, 0.18) };
                b.Child = new TextBlock { Text = badge, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = AccentBright };
                Grid.SetColumn(b, 1);
                top.Children.Add(b);
            }
            sp.Children.Add(top);
            StackPanel fpsRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 2), FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Right };
            fpsRow.Children.Add(new TextBlock { Text = fps, FontSize = 34, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            fpsRow.Children.Add(new TextBlock { Text = "FPS", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = AccentBright, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 0, 8) });
            sp.Children.Add(fpsRow);
            sp.Children.Add(new TextBlock { Text = formula, FontSize = 12, Foreground = AccentBright });
            sp.Children.Add(new TextBlock { Text = desc, FontSize = 12, Foreground = TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), LineHeight = 18 });
            rb.Content = sp;
            return rb;
        }

        private UIElement CreateActionTile(string glyph, string title, string sub, RoutedEventHandler onClick)
        {
            Button b = new Button { Margin = new Thickness(6), Padding = new Thickness(16, 14, 16, 14), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            b.SetResourceReference(StyleProperty, "FrdSecondaryButton");
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.Children.Add(CreateIconBadge(glyph, AccentCyan));
            StackPanel t = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold });
            t.Children.Add(new TextBlock { Text = sub, FontSize = 11.5, Foreground = TextMuted, FontWeight = FontWeights.Normal });
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            b.Content = g;
            b.Click += onClick;
            return b;
        }

        private static UIElement CreateKeyChip(string key, string desc)
        {
            Border chip = new Border { Background = BgRow, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 6, 12, 6), Margin = new Thickness(0, 0, 8, 8) };
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            Border k = new Border { Background = B("#16233D"), BorderBrush = B("#2A3C61"), BorderThickness = new Thickness(1, 1, 1, 2), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 10, 0) };
            k.Child = new TextBlock { Text = key, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = AccentBright, FlowDirection = FlowDirection.LeftToRight };
            sp.Children.Add(k);
            sp.Children.Add(new TextBlock { Text = desc, FontSize = 12.5, Foreground = TextPrimary, VerticalAlignment = VerticalAlignment.Center });
            chip.Child = sp;
            return chip;
        }

        private static void SelectCombo(ComboBox cb, string val)
        {
            if (cb == null || val == null) return;
            for (int i = 0; i < cb.Items.Count; i++)
            {
                if (string.Equals(cb.Items[i].ToString(), val, StringComparison.OrdinalIgnoreCase))
                {
                    cb.SelectedIndex = i;
                    return;
                }
            }
        }

        private static string GetCombo(ComboBox cb, string fallback)
        {
            if (cb != null && cb.SelectedItem != null) return cb.SelectedItem.ToString();
            return fallback;
        }

        private static string ShortCpu(string cpu)
        {
            string s = Regex.Replace(cpu ?? "", @"\s+\d+-Core Processor\s*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+Processor\s*$", "", RegexOptions.IgnoreCase);
            return s.Trim();
        }

        private static string SplitFirst(string s)
        {
            int i = (s ?? "").IndexOf(" • ", StringComparison.Ordinal);
            return i >= 0 ? s.Substring(0, i) : (s ?? "");
        }

        private static string SplitRest(string s)
        {
            int i = (s ?? "").IndexOf(" • ", StringComparison.Ordinal);
            return i >= 0 ? s.Substring(i + 3) : "";
        }

        // =====================================================================
        //  Verification helpers
        // =====================================================================

        public void RenderPage(int index, string pngPath)
        {
            SelectTab(index);
            UpdateLayout();
            Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
            UpdateLayout();
            int w = (int)Math.Ceiling(_outer.ActualWidth);
            int h = (int)Math.Ceiling(_outer.ActualHeight);
            RenderTargetBitmap rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                if (FlowDirection == FlowDirection.RightToLeft)
                    dc.PushTransform(new ScaleTransform(-1, 1, w / 2.0, h / 2.0));
                VisualBrush vb = new VisualBrush(_outer);
                dc.DrawRectangle(vb, null, new Rect(0, 0, w, h));
                if (FlowDirection == FlowDirection.RightToLeft)
                    dc.Pop();
            }
            rtb.Render(dv);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = File.Create(pngPath)) enc.Save(fs);
        }
    }

    public static class Program
    {
        private static void WriteCrash(Exception ex)
        {
            try
            {
                FrdPaths.EnsureDirectories();
                File.WriteAllText(Path.Combine(FrdPaths.EngineRoot, "frd-error.log"), DateTime.Now.ToString("o") + "\r\n" + ex, new UTF8Encoding(false));
            }
            catch { }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            bool headless = false;
            try
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--selftest", StringComparison.OrdinalIgnoreCase))
                    {
                        headless = true;
                        FrdMainWindow win = new FrdMainWindow();
                        win.RefreshRuntimeStatus(false);
                        win.SaveControlsToConfig();
                        bool rtOk = FrdRuntimes.AllCoreRuntimesVerified();
                        bool coreOk = File.Exists(FrdPaths.CoreExe);
                        string line = "FRD_SELFTEST_OK | Version=" + FrdMainWindow.AppVersion + " | Core=" + coreOk + " | Runtimes=" + rtOk + " | Pages=" + win.PageCount;
                        File.WriteAllText(Path.Combine(FrdPaths.EngineRoot, "frd-selftest.log"), line + "\r\n", new UTF8Encoding(false));
                        return (coreOk && rtOk) ? 0 : 2;
                    }
                    if (string.Equals(args[i], "--screenshot", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    {
                        headless = true;
                        string dir = args[i + 1];
                        Directory.CreateDirectory(dir);
                        FrdMainWindow win = new FrdMainWindow();
                        win.WindowStartupLocation = WindowStartupLocation.Manual;
                        win.Left = -12000;
                        win.Top = -12000;
                        win.ShowActivated = false;
                        win.ShowInTaskbar = false;
                        win.Show();
                        win.RefreshRuntimeStatus(false);
                        for (int p = 0; p < win.PageCount; p++)
                            win.RenderPage(p, Path.Combine(dir, "page" + p + ".png"));
                        win.Close();
                        return 0;
                    }
                }

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
                {
                    WriteCrash(e.Exception);
                    MessageBox.Show("حدث خطأ غير متوقع:\n" + e.Exception.Message + "\n\nالتفاصيل محفوظة في Engine\\frd-error.log", "FRD Engine", MessageBoxButton.OK, MessageBoxImage.Error);
                    e.Handled = true;
                };
                FrdMainWindow main = new FrdMainWindow();
                main.Loaded += delegate { main.RefreshRuntimeStatus(true); main.CheckUpdatesSilently(); };
                app.Run(main);
                return 0;
            }
            catch (Exception ex)
            {
                WriteCrash(ex);
                if (!headless)
                {
                    try { MessageBox.Show("تعذّر تشغيل FRD:\n" + ex.Message, "FRD Engine", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
                }
                return 3;
            }
        }
    }
}
