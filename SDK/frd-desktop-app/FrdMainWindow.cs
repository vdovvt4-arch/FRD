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
[assembly: AssemblyDescription("FRD Engine — Bilingual Control Center & Signed Updater")]
[assembly: AssemblyCompany("Forde_Reter")]
[assembly: AssemblyProduct("FRD Engine")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Forde_Reter (vdovvt32-hub)")]
[assembly: AssemblyVersion("1.5.0.0")]
[assembly: AssemblyFileVersion("1.5.0.0")]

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
        public const string AppVersion = "1.5.0";
        private const string OfficialSiteUrl = "https://frd-update-server.orde-eter-ot.workers.dev";
        private const string OfficialRepoUrl = "https://github.com/vdovvt32-hub/FRD";
        private const string IconFont = "Segoe MDL2 Assets";

        private FrdConfig _cfg;
        private Process _activeProcess;
        private bool _displaySwitched;
        private FrdNative.DEVMODEW _originalDisplay;
        private bool _loading;
        private bool[] _runtimeOk;
        private bool? _lastUpdateAvail;
        private UpdateManifest _pendingUpdate;
        private int _selectedTabIndex;
        private string _consoleHistory = "";

        // Shell
        private Border _outer;
        private Button _btnMax;
        private Button _btnLang;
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

        // Controls (locked structured presets — no raw text editing)
        private ComboBox _cmbDsInput, _cmbDsTriggers, _cmbMouseSens;
        private CheckBox _chkDsHaptics, _chkMenuMouse, _chkKeyboardDriving;

        // Other pages
        private StackPanel _modsListPanel;
        private CheckBox _chkDisableAllMods;
        private StackPanel _runtimesPanel;
        private StackPanel _pcSetupPanel;
        private TextBox _txtReOutput;
        private TextBox _txtConsole;

        // Updates & About (strictly locked — no editable URLs)
        private TextBlock _lblUpdateStatus;
        private TextBlock _lblUpdateNotes;
        private Button _btnInstallUpdate;

        // Palette — Midnight Studio + Vice City Dusk Accents
        private static readonly SolidColorBrush BgMain = B("#060913");
        private static readonly SolidColorBrush BgSidebar = B("#090E1D");
        private static readonly SolidColorBrush BgCard = B("#0D1426");
        private static readonly SolidColorBrush BgRow = B("#090F1E");
        private static readonly SolidColorBrush BorderSubtle = B("#1B2847");
        private static readonly SolidColorBrush AccentCyan = B("#0EA5E9");
        private static readonly SolidColorBrush AccentBright = B("#38BDF8");
        private static readonly SolidColorBrush VicePink = B("#FF2E93");
        private static readonly SolidColorBrush ViceCoral = B("#FF7A45");
        private static readonly SolidColorBrush AccentViolet = B("#818CF8");
        private static readonly SolidColorBrush TextPrimary = B("#F1F5F9");
        private static readonly SolidColorBrush TextMuted = B("#94A3B8");
        private static readonly SolidColorBrush TextDim = B("#64748B");
        private static readonly SolidColorBrush OkGreen = B("#22C55E");
        private static readonly SolidColorBrush WarnAmber = B("#F59E0B");
        private static readonly SolidColorBrush DangerRed = B("#EF4444");

        private bool IsAr
        {
            get { return _cfg == null || !string.Equals(_cfg.UiLanguage, "en", StringComparison.OrdinalIgnoreCase); }
        }

        private string T(string ar, string en)
        {
            return IsAr ? ar : en;
        }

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
            Width = 1220;
            Height = 810;
            MinWidth = 1040;
            MinHeight = 690;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            Background = BgMain;
            Foreground = TextPrimary;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            NumberSubstitution.SetSubstitution(this, NumberSubstitutionMethod.European);

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 52;
            chrome.ResizeBorderThickness = new Thickness(6);
            chrome.GlassFrameThickness = new Thickness(0);
            chrome.CornerRadius = new CornerRadius(0);
            chrome.UseAeroCaptionButtons = false;
            WindowChrome.SetWindowChrome(this, chrome);

            LoadWindowIcon();
            RebuildAllUi(0);

            Closing += OnWindowClosing;
            StateChanged += delegate
            {
                bool max = WindowState == WindowState.Maximized;
                if (_outer != null) _outer.Padding = max ? new Thickness(7) : new Thickness(0);
                if (_btnMax != null) _btnMax.Content = max ? "\uE923" : "\uE922";
            };
        }

        public void SetLanguage(string lang)
        {
            string normalized = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ar";
            if (_cfg != null) _cfg.UiLanguage = normalized;
            int keepTab = _selectedTabIndex;
            if (_txtConsole != null) _consoleHistory = _txtConsole.Text ?? "";
            try { SaveControlsToConfig(); } catch { }
            RebuildAllUi(keepTab);
        }

        private void ToggleLanguage()
        {
            SetLanguage(IsAr ? "en" : "ar");
        }

        private void RebuildAllUi(int tabIndex)
        {
            FlowDirection = IsAr ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            _navItems.Clear();
            _pages.Clear();
            _pageNames.Clear();

            BuildLayout();

            _loading = true;
            LoadConfigToControls();
            _loading = false;

            RefreshModsList();
            RefreshPcSetupPanel();
            RefreshDashboard();

            if (_runtimeOk != null) RenderRuntimes();
            ApplyUpdateVisualState();
            SelectTab(tabIndex);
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
        //  VICE CITY VECTOR ARTWORK (Native WPF Paths — Sharp at any DPI)
        // =====================================================================

        private static UIElement CreateVicePalmBadge(double size)
        {
            Border badge = new Border
            {
                Width = size,
                Height = size,
                CornerRadius = new CornerRadius(size * 0.28),
                ClipToBounds = true,
                FlowDirection = FlowDirection.LeftToRight,
                BorderBrush = Tint(B("#FFFFFF"), 0.22),
                BorderThickness = new Thickness(1),
                Background = new LinearGradientBrush(C("#FF2E93"), C("#1E1B4B"), new Point(0, 0), new Point(1, 1))
            };
            Viewbox vb = new Viewbox { Stretch = Stretch.Uniform };
            Canvas cv = new Canvas { Width = 40, Height = 40 };

            // Sliced sunset orb
            System.Windows.Shapes.Ellipse sun = new System.Windows.Shapes.Ellipse
            {
                Width = 24,
                Height = 24,
                Fill = new LinearGradientBrush(C("#FFD166"), C("#FF2E93"), new Point(0.5, 0), new Point(0.5, 1))
            };
            Canvas.SetLeft(sun, 8);
            Canvas.SetTop(sun, 7);
            cv.Children.Add(sun);

            // Horizon scanline slices
            double[] cuts = new double[] { 22.5, 25.5, 28.2 };
            for (int i = 0; i < cuts.Length; i++)
            {
                System.Windows.Shapes.Rectangle cut = new System.Windows.Shapes.Rectangle { Width = 28, Height = 1.4, Fill = B("#1A1338") };
                Canvas.SetLeft(cut, 6);
                Canvas.SetTop(cut, cuts[i]);
                cv.Children.Add(cut);
            }

            // Palm silhouette
            System.Windows.Shapes.Path palm = new System.Windows.Shapes.Path
            {
                Fill = B("#070A17"),
                Data = Geometry.Parse(
                    "M 17,36 C 17.5,29 19,23 21,17 L 23.2,17.4 C 21.4,23.4 20.3,29.5 20.2,36 Z " +
                    "M 21.8,17.2 C 17,13.5 11.5,14.2 8.5,17.2 C 12.5,16.2 17,16.5 21,18.2 Z " +
                    "M 22,16.8 C 18.5,10.8 13.5,9.5 10,11 C 14,11.4 18,13.2 21.4,17.2 Z " +
                    "M 22.3,16.8 C 23,10.5 27.5,8.5 31.8,10.2 C 27.8,10.8 24.5,13 22.6,17.2 Z " +
                    "M 22.6,17.3 C 27,13.5 32.5,14 35,17.4 C 31,16.2 26.8,16.5 22.5,18.3 Z " +
                    "M 22.4,18 C 26.5,17.6 30.8,19.8 32.5,23 C 29.2,20.8 25.8,19.5 22,19 Z")
            };
            cv.Children.Add(palm);

            // Neon cyan horizon line
            System.Windows.Shapes.Rectangle horizon = new System.Windows.Shapes.Rectangle { Width = 40, Height = 2, Fill = B("#00E5FF"), Opacity = 0.85 };
            Canvas.SetLeft(horizon, 0);
            Canvas.SetTop(horizon, 34);
            cv.Children.Add(horizon);

            vb.Child = cv;
            badge.Child = vb;
            return badge;
        }

        private UIElement CreateViceHeroPanorama()
        {
            // Crisp architectural Vice City coastal dusk horizon (non-intrusive, positioned behind hero content)
            Viewbox vb = new Viewbox
            {
                Width = 390,
                Height = 175,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(60, -10, 0, -24),
                Opacity = 0.36,
                IsHitTestVisible = false,
                FlowDirection = FlowDirection.LeftToRight
            };

            Canvas cv = new Canvas { Width = 430, Height = 185, ClipToBounds = true };

            // 1. Sliced Synthwave / Miami Dusk Sun
            System.Windows.Shapes.Ellipse sunGlow = new System.Windows.Shapes.Ellipse
            {
                Width = 176,
                Height = 176,
                Opacity = 0.25,
                Fill = new RadialGradientBrush(C("#FF2E93"), Colors.Transparent)
            };
            Canvas.SetLeft(sunGlow, 126);
            Canvas.SetTop(sunGlow, -8);
            cv.Children.Add(sunGlow);

            System.Windows.Shapes.Ellipse sun = new System.Windows.Shapes.Ellipse
            {
                Width = 122,
                Height = 122,
                Fill = new LinearGradientBrush(C("#FFC857"), C("#FF2E93"), new Point(0.5, 0), new Point(0.5, 1))
            };
            Canvas.SetLeft(sun, 153);
            Canvas.SetTop(sun, 22);
            cv.Children.Add(sun);

            // Sun horizontal bands
            double[] sliceY = new double[] { 92, 102, 111, 119, 126, 132 };
            double[] sliceH = new double[] { 2.4, 3.2, 4.0, 4.8, 5.5, 6.2 };
            for (int i = 0; i < sliceY.Length; i++)
            {
                System.Windows.Shapes.Rectangle band = new System.Windows.Shapes.Rectangle { Width = 140, Height = sliceH[i], Fill = B("#11132B") };
                Canvas.SetLeft(band, 144);
                Canvas.SetTop(band, sliceY[i]);
                cv.Children.Add(band);
            }

            // 2. Ocean Drive / Biscayne Bay Skyline Silhouette
            System.Windows.Shapes.Path skyline = new System.Windows.Shapes.Path
            {
                Fill = B("#090D1E"),
                Data = Geometry.Parse(
                    "M 0,145 L 28,145 L 28,122 L 48,122 L 48,134 L 62,134 L 62,102 L 86,102 L 86,145 " +
                    "L 102,145 L 102,114 L 122,114 L 122,145 L 146,145 L 146,126 L 165,126 L 165,145 " +
                    "L 262,145 L 262,118 L 284,118 L 284,96 L 306,96 L 306,128 L 322,128 L 322,108 " +
                    "L 346,108 L 346,145 L 368,145 L 368,124 L 392,124 L 392,145 L 430,145 L 430,185 L 0,185 Z")
            };
            cv.Children.Add(skyline);

            // 3. Tall Left Miami Palm Tree Silhouette
            System.Windows.Shapes.Path palmLeft = new System.Windows.Shapes.Path
            {
                Fill = B("#060915"),
                Data = Geometry.Parse(
                    "M 104,152 C 107,118 116,86 131,58 L 136,59.5 C 122,88 115,119 113,152 Z " +
                    "M 133,59 C 110,44 85,46 68,59 C 87,53 111,54 131,62 Z " +
                    "M 134,58 C 118,34 94,27 74,34 C 95,35 115,44 132,60 Z " +
                    "M 135,57 C 135,32 154,21 177,26 C 157,30 143,41 136,59 Z " +
                    "M 136,59 C 158,43 184,46 199,61 C 180,54 157,55 135,63 Z " +
                    "M 135,62 C 156,60 176,70 187,86 C 170,75 153,67 134,65 Z " +
                    "M 131,62 C 112,62 93,72 82,88 C 98,77 114,69 132,65 Z")
            };
            cv.Children.Add(palmLeft);

            // 4. Leaning Right Miami Palm Tree Silhouette
            System.Windows.Shapes.Path palmRight = new System.Windows.Shapes.Path
            {
                Fill = B("#060915"),
                Data = Geometry.Parse(
                    "M 332,152 C 327,125 318,100 305,78 L 301,79.5 C 313,101 320,126 324,152 Z " +
                    "M 303,79 C 285,66 264,68 250,79 C 266,74 285,75 302,82 Z " +
                    "M 303,78 C 292,58 273,53 257,59 C 274,60 289,67 302,80 Z " +
                    "M 304,78 C 306,57 322,49 340,54 C 324,57 312,66 305,80 Z " +
                    "M 305,80 C 323,68 344,71 356,83 C 340,77 322,78 305,83 Z")
            };
            cv.Children.Add(palmRight);

            // 5. Neon Horizon & Bay Water Reflection Lines
            System.Windows.Shapes.Rectangle horizonCyan = new System.Windows.Shapes.Rectangle { Width = 430, Height = 1.6, Fill = B("#00E5FF"), Opacity = 0.75 };
            Canvas.SetLeft(horizonCyan, 0);
            Canvas.SetTop(horizonCyan, 145);
            cv.Children.Add(horizonCyan);

            double[] refW = new double[] { 112, 86, 62, 38 };
            double[] refY = new double[] { 151, 157, 163, 169 };
            for (int i = 0; i < refW.Length; i++)
            {
                System.Windows.Shapes.Rectangle r = new System.Windows.Shapes.Rectangle
                {
                    Width = refW[i],
                    Height = 1.8,
                    RadiusX = 1,
                    RadiusY = 1,
                    Fill = (i % 2 == 0) ? B("#FF2E93") : B("#00E5FF"),
                    Opacity = 0.65 - (i * 0.12)
                };
                Canvas.SetLeft(r, 214 - (refW[i] / 2.0));
                Canvas.SetTop(r, refY[i]);
                cv.Children.Add(r);
            }

            vb.Child = cv;
            return vb;
        }

        // =====================================================================
        //  SHELL
        // =====================================================================

        private void BuildLayout()
        {
            _outer = new Border
            {
                Background = BgMain,
                BorderBrush = B("#1A2542"),
                BorderThickness = new Thickness(1),
                Padding = (WindowState == WindowState.Maximized) ? new Thickness(7) : new Thickness(0)
            };

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(256) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // ---- Title bar ----
            Border titleBar = new Border { Background = BgSidebar, BorderBrush = BorderSubtle, BorderThickness = new Thickness(0, 0, 0, 1) };
            Grid.SetColumnSpan(titleBar, 2);
            Grid tg = new Grid();
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(256) });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 16, 0) };
            UIElement viceLogo = CreateVicePalmBadge(30);
            brand.Children.Add(viceLogo);

            StackPanel brandTitles = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0), FlowDirection = FlowDirection.LeftToRight };
            StackPanel nameRow = new StackPanel { Orientation = Orientation.Horizontal };
            nameRow.Children.Add(new TextBlock { Text = "FRD ENGINE", FontWeight = FontWeights.Black, FontSize = 13.5, Foreground = TextPrimary });
            nameRow.Children.Add(new TextBlock { Text = "v" + AppVersion, FontSize = 11, Foreground = TextDim, Margin = new Thickness(6, 2, 0, 0) });
            brandTitles.Children.Add(nameRow);
            brandTitles.Children.Add(new TextBlock { Text = "VICE EDITION", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = VicePink, Opacity = 0.9 });
            brand.Children.Add(brandTitles);
            Grid.SetColumn(brand, 0);
            tg.Children.Add(brand);

            _pageTitle = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = TextMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24, 0, 24, 0) };
            Grid.SetColumn(_pageTitle, 1);
            tg.Children.Add(_pageTitle);

            // Language switcher button (AR <-> EN)
            _btnLang = new Button
            {
                Height = 30,
                MinHeight = 30,
                Padding = new Thickness(12, 3, 12, 3),
                Margin = new Thickness(4, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Background = B("#121B33"),
                BorderBrush = B("#2C3E6B"),
                Content = IsAr ? "EN  •  English" : "AR  •  العربية",
                ToolTip = T("التبديل إلى الواجهة الإنجليزية", "Switch interface to Arabic")
            };
            _btnLang.SetResourceReference(StyleProperty, "FrdSecondaryButton");
            _btnLang.FontSize = 11.5;
            _btnLang.Click += delegate { ToggleLanguage(); };
            WindowChrome.SetIsHitTestVisibleInChrome(_btnLang, true);
            Grid.SetColumn(_btnLang, 2);
            tg.Children.Add(_btnLang);

            // Update status pill
            _updatePill = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 5, 12, 5), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 5, 0), BorderThickness = new Thickness(1) };
            StackPanel updSp = new StackPanel { Orientation = Orientation.Horizontal };
            _updatePillDot = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _updatePillText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            updSp.Children.Add(_updatePillDot);
            updSp.Children.Add(_updatePillText);
            _updatePill.Child = updSp;
            _updatePill.Cursor = Cursors.Hand;
            _updatePill.MouseLeftButtonUp += delegate { SelectTab(8); };
            WindowChrome.SetIsHitTestVisibleInChrome(_updatePill, true);
            Grid.SetColumn(_updatePill, 3);
            tg.Children.Add(_updatePill);

            // Runtime verification pill
            _runtimePill = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 5, 12, 5), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 12, 0), BorderThickness = new Thickness(1) };
            StackPanel pillSp = new StackPanel { Orientation = Orientation.Horizontal };
            _runtimePillDot = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _runtimePillText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            pillSp.Children.Add(_runtimePillDot);
            pillSp.Children.Add(_runtimePillText);
            _runtimePill.Child = pillSp;
            _runtimePill.Cursor = Cursors.Hand;
            _runtimePill.MouseLeftButtonUp += delegate { SelectTab(4); };
            WindowChrome.SetIsHitTestVisibleInChrome(_runtimePill, true);
            Grid.SetColumn(_runtimePill, 4);
            tg.Children.Add(_runtimePill);

            // Window buttons
            StackPanel winBtns = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
            Button btnMin = new Button { Content = "\uE921" };
            btnMin.SetResourceReference(StyleProperty, "FrdChromeButton");
            btnMin.Click += delegate { WindowState = WindowState.Minimized; };
            _btnMax = new Button { Content = (WindowState == WindowState.Maximized) ? "\uE923" : "\uE922" };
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
            Grid.SetColumn(winBtns, 5);
            tg.Children.Add(winBtns);

            titleBar.Child = tg;
            Grid.SetRow(titleBar, 0);
            root.Children.Add(titleBar);

            // ---- Sidebar ----
            Border sidebar = new Border
            {
                Background = BgSidebar,
                BorderBrush = BorderSubtle,
                BorderThickness = IsAr ? new Thickness(0, 0, 1, 0) : new Thickness(0, 0, 1, 0),
                Padding = new Thickness(14, 16, 14, 14)
            };
            DockPanel sideDock = new DockPanel { LastChildFill = false };

            StackPanel navStack = new StackPanel();
            navStack.Children.Add(new TextBlock { Text = T("القائمة الرئيسية", "MAIN MENU"), FontSize = 11, Foreground = TextDim, FontWeight = FontWeights.Bold, Margin = new Thickness(10, 0, 10, 8) });
            DockPanel.SetDock(navStack, Dock.Top);

            Grid pagesHost = new Grid { Margin = new Thickness(28, 22, 28, 16) };

            AddNavPage(navStack, pagesHost, "\uE80F", T("الرئيسية واللعب", "Home & Play"), BuildPlayPage());
            AddNavPage(navStack, pagesHost, "\uE790", T("الرسوميات والأداء", "Graphics & Performance"), BuildGraphicsPage());
            AddNavPage(navStack, pagesHost, "\uE7FC", T("التحكم والأزرار", "Controls & Input"), BuildControlsPage());
            AddNavPage(navStack, pagesHost, "\uEA86", T("الإضافات", "Mods Manager"), BuildModsPage());
            AddNavPage(navStack, pagesHost, "\uE7B8", T("مكتبات التشغيل", "Runtime Libraries"), BuildRuntimesPage());
            AddNavPage(navStack, pagesHost, "\uE713", T("إعداد الجهاز", "PC Diagnostics"), BuildPcSetupPage());
            navStack.Children.Add(new TextBlock { Text = T("أدوات متقدمة", "ADVANCED"), FontSize = 11, Foreground = TextDim, FontWeight = FontWeights.Bold, Margin = new Thickness(10, 12, 10, 8) });
            AddNavPage(navStack, pagesHost, "\uEBE8", T("الهندسة العكسية", "RE Studio"), BuildReStudioPage());
            AddNavPage(navStack, pagesHost, "\uE756", T("سجل المحرك", "Engine Log"), BuildConsolePage());
            AddNavPage(navStack, pagesHost, "\uE895", T("التحديثات وحول FRD", "Updates & About"), BuildAboutPage());
            sideDock.Children.Add(navStack);

            StackPanel sideBottom = new StackPanel();
            DockPanel.SetDock(sideBottom, Dock.Bottom);
            Border sysCard = new Border { Background = BgCard, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(13, 10, 13, 10), Margin = new Thickness(0, 0, 0, 10) };
            StackPanel sysSp = new StackPanel();
            sysSp.Children.Add(new TextBlock { Text = T("عتاد الجهاز", "DETECTED HARDWARE"), FontSize = 10.5, Foreground = VicePink, FontWeight = FontWeights.Bold });
            bool dual;
            string gpuFull = FrdNative.GetGpuSummary(out dual);
            sysSp.Children.Add(new TextBlock { Text = ShortCpu(FrdNative.GetCpuName()), FontSize = 12, Foreground = TextPrimary, Margin = new Thickness(0, 5, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, FlowDirection = FlowDirection.LeftToRight, TextAlignment = IsAr ? TextAlignment.Right : TextAlignment.Left });
            sysSp.Children.Add(new TextBlock { Text = SplitFirst(gpuFull), FontSize = 12, Foreground = TextMuted, Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, FlowDirection = FlowDirection.LeftToRight, TextAlignment = IsAr ? TextAlignment.Right : TextAlignment.Left });
            sysCard.Child = sysSp;
            sideBottom.Children.Add(sysCard);

            Button btnSaveAll = CreateButton(T("حفظ الإعدادات", "Save Settings"), "FrdSecondaryButton", "\uE74E");
            btnSaveAll.Height = 38;
            btnSaveAll.Click += delegate { SaveControlsToConfig(); RefreshDashboard(); SetStatus(T("تم حفظ الإعدادات بنجاح.", "Settings saved.")); };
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
            _footerStatus = new TextBlock { Text = T("جاهز.", "Ready."), FontSize = 12, Foreground = TextMuted, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            fg.Children.Add(_footerStatus);

            StackPanel engSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _engineDot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Fill = (_activeProcess != null && !_activeProcess.HasExited) ? OkGreen : TextDim, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _engineText = new TextBlock
            {
                Text = (_activeProcess != null && !_activeProcess.HasExited) ? T("المحرك يعمل", "Engine Running") : T("المحرك متوقف", "Engine Idle"),
                FontSize = 12,
                Foreground = TextMuted,
                VerticalAlignment = VerticalAlignment.Center
            };
            engSp.Children.Add(_engineDot);
            engSp.Children.Add(_engineText);
            engSp.Children.Add(new TextBlock { Text = "  •  FRD " + AppVersion + "  •  VODKA 0.9.0", FontSize = 11.5, Foreground = TextDim, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight });
            Grid.SetColumn(engSp, 1);
            fg.Children.Add(engSp);
            footer.Child = fg;
            root.Children.Add(footer);

            _outer.Child = root;
            Content = _outer;

            SetRuntimePill(null);
            SetUpdatePill(null, null);
        }

        private void AddNavPage(StackPanel navStack, Grid pagesHost, string glyph, string title, UIElement page)
        {
            int idx = _pages.Count;
            RadioButton rb = new RadioButton { GroupName = "frd-nav" };
            rb.SetResourceReference(StyleProperty, "FrdNavItem");
            StackPanel c = new StackPanel { Orientation = Orientation.Horizontal };
            c.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily(IconFont), FontSize = 15.5, Width = 28, VerticalAlignment = VerticalAlignment.Center });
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
            _selectedTabIndex = index;
            if (_navItems[index].IsChecked == true) ShowPage(index);
            else _navItems[index].IsChecked = true;
        }

        private void ShowPage(int index)
        {
            _selectedTabIndex = index;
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

            // ---- Vice City Hero Banner ----
            LinearGradientBrush heroGrad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            heroGrad.GradientStops.Add(new GradientStop(C("#0C1834"), 0.0));
            heroGrad.GradientStops.Add(new GradientStop(C("#191338"), 0.58));
            heroGrad.GradientStops.Add(new GradientStop(C("#2A1233"), 1.0));

            Border hero = new Border
            {
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(28, 24, 28, 24),
                Margin = new Thickness(0, 0, 0, 14),
                BorderThickness = new Thickness(1),
                BorderBrush = B("#2E2856"),
                ClipToBounds = true,
                Background = heroGrad
            };

            Grid hg = new Grid();
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Top thin Vice neon horizon rule
            Border topNeon = new Border
            {
                Height = 2,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(-28, -24, -28, 0),
                Background = new LinearGradientBrush(C("#00E5FF"), C("#FF2E93"), new Point(0, 0), new Point(1, 0)),
                Opacity = 0.85
            };
            Grid.SetColumnSpan(topNeon, 2);
            hg.Children.Add(topNeon);

            // Vice City Palm & Sunset Vector Artwork
            UIElement viceScene = CreateViceHeroPanorama();
            Grid.SetColumnSpan(viceScene, 2);
            hg.Children.Add(viceScene);

            StackPanel heroText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Border kicker = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 3, 10, 4),
                Background = Tint(VicePink, 0.16),
                BorderBrush = Tint(VicePink, 0.40),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            _heroProfileChip = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = B("#F9A8D4") };
            kicker.Child = _heroProfileChip;
            heroText.Children.Add(kicker);

            _heroTitle = new TextBlock { Text = T("جاهز للانطلاق", "Ready to Launch"), FontSize = 29, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 10, 0, 0) };
            heroText.Children.Add(_heroTitle);
            _heroSub = new TextBlock { FontSize = 13.5, Foreground = B("#C3CFE4"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 20, 0) };
            heroText.Children.Add(_heroSub);
            Grid.SetColumn(heroText, 0);
            hg.Children.Add(heroText);

            StackPanel heroBtns = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = 246 };
            _btnPlay = CreateButton(T("تشغيل اللعبة", "PLAY GAME"), "FrdVicePlayButton", "\uE768");
            _btnPlay.Height = 56;
            _btnPlay.FontSize = 16;
            _btnPlay.Effect = new DropShadowEffect { Color = C("#E11D74"), BlurRadius = 22, ShadowDepth = 0, Opacity = 0.45 };
            _btnPlay.Click += OnPlayClicked;
            heroBtns.Children.Add(_btnPlay);

            _btnPrepare = CreateButton(T("تحضير المظللات مسبقاً", "Pre-warm Shader Cache"), "FrdSecondaryButton", "\uE945");
            _btnPrepare.Height = 40;
            _btnPrepare.Margin = new Thickness(0, 10, 0, 0);
            _btnPrepare.Background = Tint(B("#090E1D"), 0.72);
            _btnPrepare.BorderBrush = Tint(B("#FFFFFF"), 0.18);
            _btnPrepare.Click += OnPrepareShadersClicked;
            heroBtns.Children.Add(_btnPrepare);
            Grid.SetColumn(heroBtns, 1);
            hg.Children.Add(heroBtns);
            hero.Child = hg;
            sp.Children.Add(hero);

            // ---- Stat tiles ----
            UniformGrid tiles = new UniformGrid { Columns = 4, Margin = new Thickness(-6, 0, -6, 8) };
            tiles.Children.Add(CreateStatTile("\uE950", T("المعالج", "Processor"), AccentCyan, out _tileCpuValue, out _tileCpuSub));
            tiles.Children.Add(CreateStatTile("\uE7F4", T("كرت الشاشة", "Graphics Card"), VicePink, out _tileGpuValue, out _tileGpuSub));
            tiles.Children.Add(CreateStatTile("\uE7F8", T("الشاشة", "Display"), ViceCoral, out _tileDispValue, out _tileDispSub));
            tiles.Children.Add(CreateStatTile("\uE7B8", T("مكتبات التشغيل", "Runtimes"), OkGreen, out _tileRtValue, out _tileRtSub));
            sp.Children.Add(tiles);

            // ---- Game folder (LOCKED read-only display — changed only via Browse button) ----
            Border gameCard = CreateCard();
            StackPanel gs = new StackPanel();
            gs.Children.Add(CreateSectionTitle("\uE8B7", T("مجلد اللعبة", "Game Directory"),
                T("اختر المجلد الذي يضم game_scarlett_master.exe عبر زر الاستعراض.", "Select the folder containing game_scarlett_master.exe using Browse.")));
            Grid folderGrid = new Grid();
            folderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            folderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _txtGameDir = CreateTextBox();
            _txtGameDir.IsReadOnly = true;
            _txtGameDir.Focusable = false;
            _txtGameDir.Cursor = Cursors.Arrow;
            folderGrid.Children.Add(_txtGameDir);

            Button btnBrowse = CreateButton(T("استعراض...", "Browse..."), "FrdPrimaryButton", "\uE838");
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
            ps.Children.Add(CreateSectionTitle("\uE945", T("بروفايلات الأداء", "Performance Profiles"),
                T("ضبط فوري لمعدل الإطارات الأساسي ومضاعف DLSS ومستوى الإخفاء.", "One-click presets tuning base framerate, DLSS Frame Generation, and culling.")));
            UniformGrid pg = new UniformGrid { Columns = 3, Margin = new Thickness(-6, 0, -6, 0) };
            _rbSmooth = CreateProfileCard(
                T("متوازن", "Balanced Smooth"), "120",
                T("60 أساسي × DLSS 2x", "60 Base × DLSS 2x"),
                T("سلاسة ثابتة مع حرارة واستهلاك منخفض. الخيار الموصى به.", "Consistent pacing with cool thermals. Recommended for daily play."),
                T("موصى به", "Recommended"));
            _rbSilent = CreateProfileCard(
                T("هادئ وبارد", "Silent & Cool"), "120",
                T("40 أساسي × DLSS 3x", "40 Base × DLSS 3x"),
                T("أقل ضغط على المعالج والكرت ومراوح هادئة مع إخفاء أعلى.", "Lowest CPU/GPU load and quiet acoustics with aggressive distant culling."),
                null);
            _rbPeak = CreateProfileCard(
                T("أقصى سلاسة", "Vice Peak 160"), "160",
                T("40 أساسي × DLSS 4x", "40 Base × DLSS 4x"),
                T("أعلى معدل إطارات لشاشات 165Hz+ باستخدام توليد DLSS الرباعي.", "Maximum motion fluidity for 165Hz+ displays via 4x Multi-Frame Generation."),
                null);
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
            qs.Children.Add(CreateSectionTitle("\uE9E9", T("إعدادات سريعة", "Quick Settings"), null));
            UniformGrid combos = new UniformGrid { Columns = 2, Margin = new Thickness(-8, 0, -8, 6) };
            _cmbConsole = CreateCombo(new string[] { "series-s", "series-x" });
            combos.Children.Add(CreateStackedField(T("نموذج الكونسول", "Target Console Profile"), T("Series S أخف على الذاكرة، Series X لتفاصيل أعلى", "Series S uses less VRAM; Series X enables higher base detail"), _cmbConsole));
            _cmbResolution = CreateCombo(new string[] { "2560x1440", "1920x1080", "3840x2160", "3440x1440", "2560x1600", "1664x936", "1280x720" });
            combos.Children.Add(CreateStackedField(T("دقة العرض", "Output Resolution"), T("يختار 1440p تلقائياً عند تفعيل NVIDIA DLDSR", "Uses 1440p automatically when NVIDIA DLDSR 2.25x is enabled"), _cmbResolution));
            qs.Children.Add(combos);

            UniformGrid toggles = new UniformGrid { Columns = 2 };
            _chkSmartCulling = CreateCheck(T("الإخفاء الذكي وكاش الكاميرا", "Smart Frustum Culling"), T("فلترة رسم مبكرة خارج زاوية الكاميرا", "Early draw filtering and bounded 1 GB inflate cache"));
            _chkAutoDldsr = CreateCheck(T("تبديل DLDSR تلقائياً", "Auto-switch DLDSR"), T("ينقل الشاشة لـ 1440p أثناء اللعب ويعيدها عند الخروج", "Switches display to 1440p on launch and restores on exit"));
            _chkSkipIntro = CreateCheck(T("تخطي المقدمة", "Skip Intro Videos"), T("دخول مباشر وسريع للقائمة الرئيسية", "Jump straight to the main screen on startup"));
            _chkAutoMin = CreateCheck(T("تصغير النافذة أثناء اللعب", "Minimize While Playing"), T("تصغير FRD تلقائياً عند إقلاع المحرك", "Minimize FRD window automatically once gameplay begins"));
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
            sp.Children.Add(CreatePageHeader(
                T("الرسوميات والأداء", "Graphics & Performance"),
                T("تحكم دقيق برفع الدقة وتوليد الإطارات وتنظيم التوقيت وتوزيع خيوط المعالج.", "Fine-grained control over upscaling, Frame Generation, frame pacing, and CPU threading.")));

            Border c1 = CreateCard();
            StackPanel s1 = new StackPanel();
            s1.Children.Add(CreateSectionTitle("\uE7B3", T("رفع الدقة وتوليد الإطارات", "Upscaling & Frame Generation"), T("دعم كامل لـ DLSS 4 و Streamline و Reflex على كروت RTX.", "Full DLSS 4 Transformer, Streamline MFG, and NVIDIA Reflex integration.")));
            _cmbUpscaler = CreateCombo(new string[] { "dlss", "fsr", "xess", "off" });
            s1.Children.Add(CreateFieldRow(T("محرك رفع الدقة", "Upscaler Backend"), null, _cmbUpscaler));
            _cmbUpscalerMode = CreateCombo(new string[] { "quality", "balanced", "performance", "ultra quality", "native", "ultra performance" });
            s1.Children.Add(CreateFieldRow(T("جودة رفع الدقة", "Upscaler Quality Mode"), T("Quality أصفى صورة، Native لتفعيل DLAA", "Quality for sharp image; Native enables full-res DLAA"), _cmbUpscalerMode));
            _cmbDlssPreset = CreateCombo(new string[] { "K", "J", "M", "L", "E", "default" });
            s1.Children.Add(CreateFieldRow(T("نموذج DLSS", "DLSS Model Preset"), T("K هو نموذج Transformer الأحدث", "Preset K selects the latest Transformer model"), _cmbDlssPreset));
            _cmbFrameRate = CreateCombo(new string[] { "60", "40", "30", "20" });
            s1.Children.Add(CreateFieldRow(T("سقف الإطارات الأساسية", "Native Base FPS Cap"), T("سقف أقل يخفض الحرارة والتوليد يضاعف السلاسة", "Lower base cap reduces heat while FG multiplies smoothness"), _cmbFrameRate));
            _cmbFrameGenerator = CreateCombo(new string[] { "dlss", "fsr", "xess" });
            s1.Children.Add(CreateFieldRow(T("مولّد الإطارات", "Frame Generator"), null, _cmbFrameGenerator));
            _cmbFrameGen = CreateCombo(new string[] { "off", "2x", "3x", "4x" });
            s1.Children.Add(CreateFieldRow(T("مضاعف التوليد", "Frame Generation Multiplier"), T("2x إلى 4x على كروت RTX 50", "2x up to 4x Multi-Frame Generation on RTX 50 series"), _cmbFrameGen));
            _cmbReflex = CreateCombo(new string[] { "on", "boost", "off" });
            s1.Children.Add(CreateFieldRow(T("استجابة NVIDIA Reflex", "NVIDIA Reflex Low Latency"), T("يقلل زمن استجابة الماوس واليد", "Minimizes render queue latency"), _cmbReflex));
            UniformGrid t1 = new UniformGrid { Columns = 2 };
            _chkFrameWarp = CreateCheck("Reflex 2 Frame Warp", T("تجريبي — تحديث زاوية الكاميرا لحظياً", "Experimental late-stage camera warp"));
            _chkRayRecon = CreateCheck("DLSS Ray Reconstruction", T("تنعيم انعكاسات وإضاءة تتبع الأشعة", "AI denoiser for ray-traced reflections & shadows"));
            t1.Children.Add(_chkFrameWarp);
            t1.Children.Add(_chkRayRecon);
            s1.Children.Add(t1);
            c1.Child = s1;
            sp.Children.Add(c1);

            Border c2 = CreateCard();
            StackPanel s2 = new StackPanel();
            s2.Children.Add(CreateSectionTitle("\uE7B5", T("مدى الرسم وكثافة المدينة", "World Detail & City Density"), T("تخفيف العناصر البعيدة لتقليل ضغط المعالج والذاكرة.", "Tune distant geometry and crowd/traffic budgets.")));
            _cmbBvh = CreateCombo(new string[] { "low", "medium", "high", "ultra" });
            s2.Children.Add(CreateFieldRow(T("جودة هياكل تتبع الأشعة (BVH)", "Ray Tracing BVH Quality"), null, _cmbBvh));
            _cmbSmallCull = CreateCombo(new string[] { "0", "0.5", "1", "2", "4" });
            s2.Children.Add(CreateFieldRow(T("إخفاء المجسمات الصغيرة", "Small Object Cull Threshold"), T("قيمة أعلى = إخفاء أسرع للتفاصيل الدقيقة البعيدة", "Higher value culls tiny distant props earlier"), _cmbSmallCull));
            _cmbLodScale = CreateCombo(new string[] { "0.5", "0.75", "1", "1.5" });
            s2.Children.Add(CreateFieldRow(T("مدى تفاصيل المجسمات والعشب", "Geometry & Foliage LOD Scale"), null, _cmbLodScale));
            _cmbDrawScale = CreateCombo(new string[] { "60%", "70%", "80%", "90%", "100%", "125%" });
            s2.Children.Add(CreateFieldRow(T("مقياس مسافة الرسم", "Draw Distance Scale"), null, _cmbDrawScale));
            _cmbCrowd = CreateCombo(new string[] { "50%", "65%", "75%", "85%", "100%", "125%" });
            s2.Children.Add(CreateFieldRow(T("كثافة المشاة", "Pedestrian Density"), null, _cmbCrowd));
            _cmbTraffic = CreateCombo(new string[] { "50%", "65%", "75%", "85%", "100%", "125%" });
            s2.Children.Add(CreateFieldRow(T("كثافة المركبات", "Traffic Density"), null, _cmbTraffic));
            c2.Child = s2;
            sp.Children.Add(c2);

            Border c3 = CreateCard();
            StackPanel s3 = new StackPanel();
            s3.Children.Add(CreateSectionTitle("\uE950", T("المعالج والتوقيت والمؤثرات (VODKA 0.9.0)", "CPU Threading, Pacing & FX (VODKA 0.9.0)"), null));
            _cmbSubrender = CreateCombo(new string[] { "6", "7", "8", "5", "0" });
            s3.Children.Add(CreateFieldRow(T("خيوط تسجيل الرسم", "Subrender Worker Threads"), T("6 توازن مثالي على Ryzen 7 9800X3D، 0 = تلقائي", "6 balances thermals on 9800X3D; 0 = automatic"), _cmbSubrender));
            _cmbThinThreads = CreateCombo(new string[] { "4", "6", "8", "2" });
            s3.Children.Add(CreateFieldRow(T("خيوط ترجمة أوامر D3D12", "D3D12 Command Translator Threads"), null, _cmbThinThreads));
            _cmbDstorageGb = CreateCombo(new string[] { "16", "24", "32", "8" });
            s3.Children.Add(CreateFieldRow(T("حجم كاش DirectStorage (GB)", "DirectStorage Disk Cache (GB)"), null, _cmbDstorageGb));
            UniformGrid t3 = new UniformGrid { Columns = 3 };
            _chkFramePacing = CreateCheck(T("تنظيم الإطارات السلس", "Smooth Frame Pacing"), T("يمنع تذبذب وقت الإطار (0.9.0)", "Adaptive frame pacer (0.9.0)"));
            _chkRainFix = CreateCheck(T("إصلاح المطر والسماء", "Rain & Sky Weather Fix"), T("مفعّل افتراضياً في 0.9.0", "Matches sky lighting to rain"));
            _chkMotionBlur = CreateCheck(T("ضبابية الحركة", "Motion Blur"), null);
            _chkHeatHaze = CreateCheck(T("سراب الحرارة", "Heat Haze"), null);
            _chkPerfOverlay = CreateCheck(T("لوحة الأداء F9", "F9 Performance Overlay"), null);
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
            sp.Children.Add(CreatePageHeader(
                T("التحكم والأزرار", "Controls & Input"),
                T("إعدادات يد DualSense، حساسية الماوس والكيبورد، واختصارات التحكم داخل اللعبة.", "DualSense controller tuning, safe Mouse & Keyboard presets, and in-game hotkeys.")));

            Border c1 = CreateCard();
            StackPanel s1 = new StackPanel();
            s1.Children.Add(CreateSectionTitle("\uE7FC", T("يد التحكم (DualSense / Gamepad)", "Controller & DualSense"), null));
            _cmbDsInput = CreateCombo(new string[] { "auto", "native", "sdl" });
            s1.Children.Add(CreateFieldRow(T("وضع قراءة اليد", "PlayStation Input Backend"), T("اختر sdl في حال عدم استجابة يد DualSense", "Switch to sdl if wireless DualSense input is not detected"), _cmbDsInput));
            _cmbDsTriggers = CreateCombo(new string[] { "strong", "medium", "weak", "off" });
            s1.Children.Add(CreateFieldRow(T("مقاومة أزرار L2 / R2 التكيفية", "Adaptive Trigger Resistance"), null, _cmbDsTriggers));
            _chkDsHaptics = CreateCheck(T("الاهتزاز التفاعلي الدقيق (Haptics)", "DualSense Haptic Feedback"), null);
            s1.Children.Add(_chkDsHaptics);
            c1.Child = s1;
            sp.Children.Add(c1);

            // Structured safe M&K options (replaces raw editable text editor so user cannot corrupt bindings)
            Border cMk = CreateCard();
            StackPanel sMk = new StackPanel();
            sMk.Children.Add(CreateSectionTitle("\uE962", T("الماوس والكيبورد", "Mouse & Keyboard Presets"),
                T("ضبط آمن ومباشر بدون تعديل نصي يدوي على ملفات النظام.", "Safe structured presets — protects configuration files from manual syntax errors.")));
            _cmbMouseSens = CreateCombo(new string[] { "0.100", "0.135", "0.180", "0.240" });
            sMk.Children.Add(CreateFieldRow(T("حساسية حركة الكاميرا بالماوس", "Mouse Look Sensitivity"), T("0.135 هي القيمة القياسية المتوازنة", "0.135 is the balanced default"), _cmbMouseSens));
            UniformGrid mkToggles = new UniformGrid { Columns = 2 };
            _chkMenuMouse = CreateCheck(T("مؤشر الماوس داخل القوائم", "Menu Mouse Cursor"), T("تفعيل تحريك المؤشر داخل القوائم والخريطة", "Enable native cursor control in pause menus"));
            _chkKeyboardDriving = CreateCheck(T("تحسين قيادة المركبات بالكيبورد", "Enhanced Keyboard Driving"), T("توجيه سلس وتوسيط تلقائي للكاميرا", "Smooth steering curve and auto-centering"));
            mkToggles.Children.Add(_chkMenuMouse);
            mkToggles.Children.Add(_chkKeyboardDriving);
            sMk.Children.Add(mkToggles);

            StackPanel mkBtns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            Button btnApplyMk = CreateButton(T("تطبيق ضبط الماوس والكيبورد", "Apply Mouse & Keyboard Preset"), "FrdPrimaryButton", "\uE73E");
            btnApplyMk.Click += delegate
            {
                ApplyStructuredBindingsPreset(false);
                SetStatus(T("تم تحديث ضبط الماوس والكيبورد بأمان.", "Mouse & Keyboard preset applied."));
            };
            Button btnResetMk = CreateButton(T("استعادة الأزرار الافتراضية", "Restore Default Bindings"), "FrdSecondaryButton", "\uE777");
            btnResetMk.Margin = new Thickness(10, 0, 0, 0);
            btnResetMk.Click += delegate
            {
                ApplyStructuredBindingsPreset(true);
                LoadBindingsPresetToControls();
                SetStatus(T("تمت استعادة الأزرار الافتراضية.", "Default bindings restored."));
            };
            mkBtns.Children.Add(btnApplyMk);
            mkBtns.Children.Add(btnResetMk);
            sMk.Children.Add(mkBtns);
            cMk.Child = sMk;
            sp.Children.Add(cMk);

            Border c2 = CreateCard();
            StackPanel s2 = new StackPanel();
            s2.Children.Add(CreateSectionTitle("\uE765", T("اختصارات داخل اللعبة", "In-Game Hotkeys Reference"), null));
            WrapPanel keys = new WrapPanel();
            string[][] shortcuts = IsAr
                ? new string[][]
                {
                    new string[] { "F5", "تبديل المشي" }, new string[] { "F6", "قفل الماوس" }, new string[] { "F7", "منظور الشخص الأول" },
                    new string[] { "F8", "توسيط كاميرا المركبة" }, new string[] { "F9", "لوحة الأداء" }, new string[] { "F10", "قائمة الإعدادات الحية" },
                    new string[] { "F11", "إخفاء التنبيهات" }, new string[] { "Alt+Enter", "ملء الشاشة" },
                    new string[] { "WASD", "الحركة والقيادة" }, new string[] { "Space", "فرامل يد / قفز" }, new string[] { "Tab", "عجلة الأسلحة" }
                }
                : new string[][]
                {
                    new string[] { "F5", "Toggle Walk" }, new string[] { "F6", "Lock Mouse" }, new string[] { "F7", "First-Person View" },
                    new string[] { "F8", "Center Vehicle Cam" }, new string[] { "F9", "Performance Overlay" }, new string[] { "F10", "Live Settings Menu" },
                    new string[] { "F11", "Hide Alerts" }, new string[] { "Alt+Enter", "Fullscreen" },
                    new string[] { "WASD", "Move & Drive" }, new string[] { "Space", "Handbrake / Jump" }, new string[] { "Tab", "Weapon Wheel" }
                };
            foreach (string[] s in shortcuts) keys.Children.Add(CreateKeyChip(s[0], s[1]));
            s2.Children.Add(keys);
            c2.Child = s2;
            sp.Children.Add(c2);

            sv.Content = sp;
            return sv;
        }

        private UIElement BuildModsPage()
        {
            ScrollViewer sv = CreateScroll();
            StackPanel sp = new StackPanel();
            sp.Children.Add(CreatePageHeader(
                T("إدارة الإضافات (Mods)", "Mods Manager"),
                T("تفعيل وتعطيل إضافات .dll و .asi داخل Engine\\mods.", "Enable or disable trusted .dll and .asi plugins inside Engine\\mods.")));

            Border c = CreateCard();
            StackPanel s = new StackPanel();
            Grid bar = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _chkDisableAllMods = CreateCheck(T("تعطيل كل الإضافات مؤقتاً", "Disable All Mods Temporarily"), T("تشغيل نظيف لاختبار الاستقرار", "Clean launch for troubleshooting"));
            _chkDisableAllMods.Margin = new Thickness(0);
            bar.Children.Add(_chkDisableAllMods);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button btnAdd = CreateButton(T("إضافة ملف", "Add Mod"), "FrdPrimaryButton", "\uE710");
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
            Button btnRefresh = CreateButton(T("تحديث القائمة", "Refresh"), "FrdSecondaryButton", "\uE72C");
            btnRefresh.Margin = new Thickness(8, 0, 0, 0);
            btnRefresh.Click += delegate { RefreshModsList(); };
            btns.Children.Add(btnAdd);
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
            sp.Children.Add(CreatePageHeader(
                T("مكتبات التشغيل الموثقة", "Verified Runtime Libraries"),
                T("فحص بصمة SHA-256 لمكتبات Microsoft و NVIDIA الرسمية قبل تشغيل المحرك.", "Cryptographic SHA-256 verification of official Microsoft & NVIDIA runtime binaries.")));
            Border c = CreateCard();
            StackPanel s = new StackPanel();
            _runtimesPanel = new StackPanel();
            _runtimesPanel.Children.Add(new TextBlock { Text = T("جاري الفحص...", "Checking runtimes..."), Foreground = TextMuted, Margin = new Thickness(0, 4, 0, 4) });
            s.Children.Add(_runtimesPanel);
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            Button btnRepair = CreateButton(T("فحص وتحميل المكتبات الناقصة", "Verify & Repair Missing Libraries"), "FrdPrimaryButton", "\uE90F");
            btnRepair.Height = 42;
            btnRepair.Click += OnRepairRuntimesClicked;
            Button btnRecheck = CreateButton(T("إعادة الفحص", "Re-check"), "FrdSecondaryButton", "\uE72C");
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
            sp.Children.Add(CreatePageHeader(
                T("إعداد وفحص الجهاز", "PC Setup & Diagnostics"),
                T("تحقق من جاهزية الكرت، جدولة العتاد HAGS، الذاكرة، ودقة DLDSR.", "Automatic checks for GPU pinning, HAGS scheduling, virtual memory, and DLDSR.")));
            Border c = CreateCard();
            StackPanel s = new StackPanel();
            _pcSetupPanel = new StackPanel();
            s.Children.Add(_pcSetupPanel);
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            Button btnApply = CreateButton(T("تثبيت المحرك على كرت الشاشة الرئيسي وتحديث بروفايل NVIDIA", "Pin High-Performance GPU & Apply NVIDIA Profile"), "FrdPrimaryButton", "\uE945");
            btnApply.Height = 42;
            btnApply.Click += OnApplyPcSetupClicked;
            Button btnRecheck = CreateButton(T("إعادة الفحص", "Re-check"), "FrdSecondaryButton", "\uE72C");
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

            UIElement header = CreatePageHeader(
                T("استوديو الهندسة العكسية", "Reverse Engineering Studio"),
                T("فحص ملفات PE64 التنفيذية، إنتروبيا الأقسام، وحاويات المظللات (للقراءة فقط).", "Read-only inspection of PE64 headers, section Shannon entropy, and DXIL/SGD5 shader containers."));
            g.Children.Add(header);

            UniformGrid actions = new UniformGrid { Columns = 3, Margin = new Thickness(-6, 0, -6, 10) };
            actions.Children.Add(CreateActionTile("\uE7C3", T("فحص ملف تنفيذي", "Inspect PE64 Binary"), ".exe / .dll", OnReInspectFile));
            actions.Children.Add(CreateActionTile("\uE943", T("فحص حاوية مظللات", "Inspect Shader Pack"), ".dxil / .sgd5", OnReInspectShader));
            actions.Children.Add(CreateActionTile("\uE9D9", T("تغطية دوال اللعبة", "Game Import Census"), "Import Census", OnReCensus));
            Grid.SetRow(actions, 1);
            g.Children.Add(actions);

            _txtReOutput = CreateCodeBox(true);
            _txtReOutput.Text = T("جاهز — اختر أداة الفحص من الأعلى.", "Ready — select an inspection tool above.");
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
            head.Children.Add(CreatePageHeader(
                T("سجل المحرك المباشر", "Live Engine Output"),
                T("مخرجات FRD-Core الحية أثناء اللعب أو تحضير المظللات.", "Real-time stdout/stderr stream from FRD-Core (VODKA 0.9.0).")));
            StackPanel bar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) };
            Button bCopy = CreateButton(T("نسخ", "Copy"), "FrdSecondaryButton", "\uE8C8");
            bCopy.Click += delegate { try { Clipboard.SetText(_txtConsole.Text ?? ""); SetStatus(T("تم نسخ السجل.", "Log copied.")); } catch { } };
            Button bClear = CreateButton(T("مسح", "Clear"), "FrdSecondaryButton", "\uE74D");
            bClear.Margin = new Thickness(8, 0, 0, 0);
            bClear.Click += delegate { _txtConsole.Clear(); _consoleHistory = ""; };
            bar.Children.Add(bCopy);
            bar.Children.Add(bClear);
            Grid.SetColumn(bar, 1);
            head.Children.Add(bar);
            g.Children.Add(head);

            _txtConsole = CreateCodeBox(true);
            _txtConsole.Foreground = B("#7DD3FC");
            _txtConsole.Text = _consoleHistory.Length > 0
                ? _consoleHistory
                : "[FRD " + AppVersion + " • VODKA 0.9.0] " + T("جاهز.", "Ready.") + "\r\n";
            Grid.SetRow(_txtConsole, 1);
            g.Children.Add(_txtConsole);
            return g;
        }

        private UIElement BuildAboutPage()
        {
            ScrollViewer sv = CreateScroll();
            StackPanel sp = new StackPanel();
            sp.Children.Add(CreatePageHeader(
                T("التحديثات وحول FRD", "Updates & About FRD"),
                T("تحديثات رسمية موقّعة رقمياً (RSA-3072 + SHA-256) ومعلومات حقوق الملكية.", "Cryptographically signed updates (RSA-3072 + SHA-256) and licensing information.")));

            // Strictly locked update card — ONLY Check & Install buttons, ZERO editable URLs or links
            Border cUpd = CreateCard();
            StackPanel sUpd = new StackPanel();
            sUpd.Children.Add(CreateSectionTitle("\uE895",
                T("التحديثات الرسمية المحمية", "Protected Official Updates"),
                T("يتصل التطبيق تلقائياً بالسيرفر الرسمي المدمج ويتحقق من التوقيع الرقمي RSA-3072 وبصمة SHA-256 قبل التثبيت.",
                  "Connected to the built-in official update server with mandatory RSA-3072 signature and SHA-256 verification.")));

            _lblUpdateStatus = CreateParagraph(
                T("الإصدار الحالي: " + AppVersion + " — اضغط «التحقق من التحديثات» لفحص وجود إصدار أحدث.",
                  "Current Version: " + AppVersion + " — click 'Check for Updates' to query the official release channel."));
            sUpd.Children.Add(_lblUpdateStatus);

            _lblUpdateNotes = new TextBlock { FontSize = 12.5, Foreground = TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10), Visibility = Visibility.Collapsed };
            sUpd.Children.Add(_lblUpdateNotes);

            StackPanel ub = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            Button bCheckUpd = CreateButton(T("التحقق من التحديثات", "Check for Updates"), "FrdPrimaryButton", "\uE72C");
            bCheckUpd.Height = 42;
            bCheckUpd.Click += OnCheckUpdatesClicked;

            _btnInstallUpdate = CreateButton(T("تثبيت التحديث الآن", "Install Update Now"), "FrdVicePlayButton", "\uE896");
            _btnInstallUpdate.Height = 42;
            _btnInstallUpdate.Margin = new Thickness(10, 0, 0, 0);
            _btnInstallUpdate.IsEnabled = (_pendingUpdate != null);
            _btnInstallUpdate.Click += OnInstallUpdateClicked;
            ub.Children.Add(bCheckUpd);
            ub.Children.Add(_btnInstallUpdate);
            sUpd.Children.Add(ub);
            cUpd.Child = sUpd;
            sp.Children.Add(cUpd);

            // Brand & Copyright Card with Vice emblem
            Border c1 = CreateCard();
            StackPanel s1 = new StackPanel();
            Grid brandHead = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            brandHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            brandHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            brandHead.Children.Add(CreateVicePalmBadge(42));
            StackPanel bt = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            bt.Children.Add(new TextBlock { Text = "FRD Engine " + AppVersion + " — Vice Edition", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = TextPrimary, HorizontalAlignment = HorizontalAlignment.Left });
            bt.Children.Add(new TextBlock { Text = "Copyright © 2026 Forde_Reter (vdovvt32-hub)", FontSize = 12, Foreground = VicePink, HorizontalAlignment = HorizontalAlignment.Left });
            Grid.SetColumn(bt, 1);
            brandHead.Children.Add(bt);
            s1.Children.Add(brandHead);

            s1.Children.Add(CreateParagraph(
                T("مركز تحكم وتشغيل ثنائي اللغة (عربي / إنجليزي) مصمم لأعلى سلاسة واستقرار مع بروفايلات أداء، تبديل DLDSR تلقائي، إدارة المكتبات والإضافات، وتحديثات موقّعة رقمياً.",
                  "Bilingual (Arabic / English) Windows x64 control center engineered for high-framerate stability, automatic DLDSR switching, SHA-256 runtime management, and RSA-3072 signed updates.")));
            s1.Children.Add(CreateParagraph(
                T("جميع الحقوق لتعديلات وإضافات FRD محفوظة لـ Forde_Reter.",
                  "All rights to original FRD Engine contributions reserved by Forde_Reter.")));

            StackPanel linksRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            Button bSite = CreateButton(T("الموقع الرسمي", "Official Website"), "FrdSecondaryButton", "\uE774");
            bSite.Click += delegate { try { Process.Start(OfficialSiteUrl); } catch { } };
            Button bRepo = CreateButton("GitHub", "FrdSecondaryButton", "\uE943");
            bRepo.Margin = new Thickness(10, 0, 0, 0);
            bRepo.Click += delegate { try { Process.Start(OfficialRepoUrl); } catch { } };
            linksRow.Children.Add(bSite);
            linksRow.Children.Add(bRepo);
            s1.Children.Add(linksRow);
            c1.Child = s1;
            sp.Children.Add(c1);

            Border c2 = CreateCard();
            StackPanel s2 = new StackPanel();
            s2.Children.Add(CreateSectionTitle("\uE8A5", T("التراخيص والمصادر المفتوحة", "Open-Source Licenses"), null));
            s2.Children.Add(CreateParagraph(
                T("نواة التوافق Engine\\FRD-Core.exe مبنية على مشروع VODKA 0.9.0 مفتوح المصدر (المشتق من larp) والمرخّص بموجب GPL-3.0-or-later.",
                  "The compatibility core Engine\\FRD-Core.exe is based on open-source VODKA 0.9.0 (derived from larp), licensed under GPL-3.0-or-later.")));
            s2.Children.Add(CreateParagraph(
                T("مكتبات Direct3D 12 Agility SDK و NVIDIA DLSS و Streamline مملوكة لشركاتها ويتم التحقق منها محلياً ببصمة SHA-256.",
                  "Direct3D 12 Agility SDK, NVIDIA DLSS, and Streamline belong to their respective owners and are verified locally via SHA-256.")));
            Button bLic = CreateButton(T("عرض نص ترخيص GPL-3.0", "View GPL-3.0 License"), "FrdSecondaryButton", "\uE8A5");
            bLic.HorizontalAlignment = HorizontalAlignment.Left;
            bLic.Margin = new Thickness(0, 6, 0, 0);
            bLic.Click += delegate
            {
                string lic = Path.Combine(FrdPaths.EngineRoot, "LICENSE");
                if (File.Exists(lic)) Process.Start("notepad.exe", "\"" + lic + "\"");
            };
            s2.Children.Add(bLic);
            c2.Child = s2;
            sp.Children.Add(c2);

            sv.Content = sp;
            return sv;
        }

        // =====================================================================
        //  UPDATES
        // =====================================================================

        private void ApplyUpdateVisualState()
        {
            if (_lastUpdateAvail == null)
            {
                SetUpdatePill(null, T("فحص التحديثات", "Update Check"));
                return;
            }
            if (_lastUpdateAvail.Value && _pendingUpdate != null)
            {
                SetUpdatePill(true, T("تحديث v" + _pendingUpdate.version, "Update v" + _pendingUpdate.version));
                if (_btnInstallUpdate != null) _btnInstallUpdate.IsEnabled = true;
                if (_lblUpdateStatus != null)
                {
                    _lblUpdateStatus.Foreground = OkGreen;
                    _lblUpdateStatus.Text = T(
                        "يتوفر تحديث رسمي موثق بتوقيع RSA-3072: الإصدار " + _pendingUpdate.version + " (الحالي " + AppVersion + ").",
                        "Verified RSA-3072 signed update available: v" + _pendingUpdate.version + " (current v" + AppVersion + ").");
                }
                if (_lblUpdateNotes != null && !string.IsNullOrWhiteSpace(_pendingUpdate.notes))
                {
                    _lblUpdateNotes.Text = T("ملاحظات الإصدار: ", "Release notes: ") + _pendingUpdate.notes;
                    _lblUpdateNotes.Visibility = Visibility.Visible;
                }
            }
            else
            {
                SetUpdatePill(false, T("محدّث v" + AppVersion, "Up to date v" + AppVersion));
                if (_lblUpdateStatus != null)
                {
                    _lblUpdateStatus.Foreground = OkGreen;
                    _lblUpdateStatus.Text = T(
                        "أنت تستخدم أحدث إصدار رسمي (" + AppVersion + ") — التوقيع الرقمي سليم.",
                        "You are running the latest official release (v" + AppVersion + ") — signature verified.");
                }
            }
        }

        public void SetUpdatePill(bool? available, string label)
        {
            if (_updatePill == null) return;
            if (available == null)
            {
                _updatePill.Background = Tint(TextMuted, 0.10);
                _updatePill.BorderBrush = Tint(TextMuted, 0.28);
                _updatePillDot.Fill = TextMuted;
                _updatePillText.Foreground = TextMuted;
                _updatePillText.Text = string.IsNullOrEmpty(label) ? T("فحص التحديثات...", "Checking updates...") : label;
                return;
            }
            SolidColorBrush col = available.Value ? VicePink : OkGreen;
            _updatePill.Background = Tint(col, available.Value ? 0.18 : 0.12);
            _updatePill.BorderBrush = Tint(col, available.Value ? 0.65 : 0.45);
            _updatePillDot.Fill = col;
            _updatePillText.Foreground = available.Value ? B("#FBCFE8") : B("#86EFAC");
            _updatePillText.Text = label;
        }

        public void CheckUpdatesSilently()
        {
            SetUpdatePill(null, T("فحص التحديثات...", "Checking updates..."));
            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateCheckResult r = FrdUpdater.CheckForUpdates(null, AppVersion);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!r.Ok)
                    {
                        SetUpdatePill(null, r.SignatureValid ? T("السيرفر غير متصل", "Offline") : T("توقيع مرفوض", "Bad Signature"));
                        if (_lblUpdateStatus != null)
                        {
                            _lblUpdateStatus.Foreground = r.SignatureValid ? WarnAmber : DangerRed;
                            _lblUpdateStatus.Text = IsAr ? r.Error : (r.ErrorEn ?? r.Error);
                        }
                        return;
                    }
                    _lastUpdateAvail = r.UpdateAvailable;
                    _pendingUpdate = r.UpdateAvailable ? r.Manifest : null;
                    ApplyUpdateVisualState();
                    if (r.UpdateAvailable)
                        SetStatus(T("يتوفر تحديث جديد موثق: v" + r.Manifest.version, "Verified update available: v" + r.Manifest.version));
                }));
            });
        }

        private void OnCheckUpdatesClicked(object sender, RoutedEventArgs e)
        {
            _pendingUpdate = null;
            _lastUpdateAvail = null;
            if (_btnInstallUpdate != null) _btnInstallUpdate.IsEnabled = false;
            if (_lblUpdateNotes != null) _lblUpdateNotes.Visibility = Visibility.Collapsed;
            _lblUpdateStatus.Foreground = TextMuted;
            _lblUpdateStatus.Text = T("جاري الاتصال بالسيرفر الرسمي والتحقق من التوقيع الرقمي...", "Contacting official update server and verifying RSA-3072 signature...");
            SetUpdatePill(null, T("فحص التحديثات...", "Checking updates..."));
            SetStatus(T("جاري التحقق من التحديثات...", "Checking for updates..."));

            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateCheckResult r = FrdUpdater.CheckForUpdates(null, AppVersion);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!r.Ok)
                    {
                        _lblUpdateStatus.Foreground = r.SignatureValid ? WarnAmber : DangerRed;
                        _lblUpdateStatus.Text = IsAr ? r.Error : (r.ErrorEn ?? r.Error);
                        SetUpdatePill(null, r.SignatureValid ? T("تعذّر الاتصال", "Connection failed") : T("توقيع مرفوض", "Bad Signature"));
                        SetStatus(T("تعذّر إكمال فحص التحديثات.", "Update check failed."));
                        return;
                    }
                    _lastUpdateAvail = r.UpdateAvailable;
                    _pendingUpdate = r.UpdateAvailable ? r.Manifest : null;
                    ApplyUpdateVisualState();
                    SetStatus(r.UpdateAvailable
                        ? T("يتوفر تحديث جديد موثق: v" + r.Manifest.version, "Verified update available: v" + r.Manifest.version)
                        : T("التطبيق محدّث لأحدث إصدار.", "FRD Engine is up to date."));
                }));
            });
        }

        private void OnInstallUpdateClicked(object sender, RoutedEventArgs e)
        {
            if (_pendingUpdate == null) return;
            UpdateManifest target = _pendingUpdate;
            _btnInstallUpdate.IsEnabled = false;
            _lblUpdateStatus.Foreground = TextMuted;
            _lblUpdateStatus.Text = T("جاري تنزيل التحديث الموثق والتحقق من بصمة SHA-256...", "Downloading signed update and verifying SHA-256 checksum...");

            ThreadPool.QueueUserWorkItem(delegate
            {
                bool restart = false;
                string err = null;
                try { FrdUpdater.DownloadAndStageUpdate(target, AppendLog, out restart); }
                catch (Exception ex) { err = ex.Message; AppendLog("[Update Error] " + ex.Message); }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (err != null)
                    {
                        _lblUpdateStatus.Foreground = DangerRed;
                        _lblUpdateStatus.Text = T("فشل التحديث (تم الحفاظ على النسخة الحالية): ", "Update failed (current version preserved): ") + err;
                        _btnInstallUpdate.IsEnabled = true;
                        SetStatus(T("فشل تثبيت التحديث.", "Update installation failed."));
                        return;
                    }
                    _lblUpdateStatus.Foreground = OkGreen;
                    _lblUpdateStatus.Text = restart
                        ? T("تم توثيق التحديث بنجاح! جاري إعادة تشغيل FRD...", "Update verified! Restarting FRD Engine...")
                        : T("تم تثبيت التحديث بنجاح.", "Update installed successfully.");
                    if (restart) Close();
                }));
            });
        }

        // =====================================================================
        //  DATA & BINDINGS PRESETS
        // =====================================================================

        private void LoadBindingsPresetToControls()
        {
            if (_cmbMouseSens == null) return;
            string sens = "0.135";
            bool menuMouse = true;
            bool kbDrive = true;
            if (File.Exists(FrdPaths.BindingsIni))
            {
                try
                {
                    string[] lines = File.ReadAllLines(FrdPaths.BindingsIni, Encoding.UTF8);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i].Trim();
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = line.Substring(0, eq).Trim();
                        string v = line.Substring(eq + 1).Trim();
                        if (k.Equals("Sensitivity", StringComparison.OrdinalIgnoreCase)) sens = v;
                        else if (k.Equals("MenuMouse", StringComparison.OrdinalIgnoreCase)) menuMouse = (v != "0");
                        else if (k.Equals("KeyboardDriving", StringComparison.OrdinalIgnoreCase)) kbDrive = (v != "0");
                    }
                }
                catch { }
            }
            SelectCombo(_cmbMouseSens, sens);
            if (_chkMenuMouse != null) _chkMenuMouse.IsChecked = menuMouse;
            if (_chkKeyboardDriving != null) _chkKeyboardDriving.IsChecked = kbDrive;
        }

        private void ApplyStructuredBindingsPreset(bool resetDefault)
        {
            if (resetDefault && File.Exists(FrdPaths.BindingsIni))
            {
                try { File.Delete(FrdPaths.BindingsIni); } catch { }
                FrdStorage.Load();
                return;
            }
            string sens = GetCombo(_cmbMouseSens, "0.135");
            string mm = (_chkMenuMouse != null && _chkMenuMouse.IsChecked == true) ? "1" : "0";
            string kd = (_chkKeyboardDriving != null && _chkKeyboardDriving.IsChecked == true) ? "1" : "0";

            if (!File.Exists(FrdPaths.BindingsIni)) FrdStorage.Load();
            try
            {
                string[] lines = File.ReadAllLines(FrdPaths.BindingsIni, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    int eq = lines[i].IndexOf('=');
                    if (eq <= 0) continue;
                    string k = lines[i].Substring(0, eq).Trim();
                    if (k.Equals("Sensitivity", StringComparison.OrdinalIgnoreCase)) lines[i] = "Sensitivity = " + sens;
                    else if (k.Equals("MenuMouse", StringComparison.OrdinalIgnoreCase)) lines[i] = "MenuMouse = " + mm;
                    else if (k.Equals("KeyboardDriving", StringComparison.OrdinalIgnoreCase)) lines[i] = "KeyboardDriving = " + kd;
                }
                File.WriteAllLines(FrdPaths.BindingsIni, lines, new UTF8Encoding(false));
            }
            catch { }
        }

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
            LoadBindingsPresetToControls();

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
            SetStatus(T("تم تفعيل البروفايل: ", "Activated profile: ") + _cfg.ActiveProfile);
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
            ApplyStructuredBindingsPreset(false);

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
            _tileCpuValue.Text = Regex.Replace(cpu, @"^(AMD|Intel\(R\) Core\(TM\)|Intel)\s+", "", RegexOptions.IgnoreCase);
            _tileCpuSub.Text = Environment.ProcessorCount + T(" خيط معالجة", " Threads");

            bool dual;
            string gpu = FrdNative.GetGpuSummary(out dual);
            string gpuName = SplitFirst(gpu);
            _tileGpuValue.Text = Regex.Replace(gpuName, @"^(NVIDIA\s+GeForce|NVIDIA|AMD Radeon\(TM\)|AMD)\s+", "", RegexOptions.IgnoreCase);
            string gpuRest = SplitRest(gpu);
            _tileGpuSub.Text = gpuRest.Length > 0 ? gpuRest : "Direct3D 12";

            FrdNative.DEVMODEW d = FrdNative.GetCurrentDisplay();
            FrdNative.DEVMODEW dl;
            bool dldsr = FrdNative.FindDisplayMode(2560, 1440, 165, out dl);
            _tileDispValue.FlowDirection = FlowDirection.LeftToRight;
            _tileDispValue.TextAlignment = IsAr ? TextAlignment.Right : TextAlignment.Left;
            _tileDispValue.Text = d.dmPelsWidth + " × " + d.dmPelsHeight;
            _tileDispSub.Text = dldsr
                ? T("1440p DLDSR متاحة", "1440p DLDSR Ready")
                : (d.dmPelsWidth < 2560
                    ? T("تردد " + d.dmDisplayFrequency + "Hz (فعّل DSR لـ 1440p)", d.dmDisplayFrequency + "Hz Native (Enable DSR for 1440p)")
                    : T("دقة أصلية @ " + d.dmDisplayFrequency + "Hz", "Native @ " + d.dmDisplayFrequency + "Hz"));

            string profileName = _rbSilent.IsChecked == true
                ? T("هادئ وبارد", "Silent & Cool")
                : (_rbPeak.IsChecked == true ? T("أقصى سلاسة", "Vice Peak") : T("متوازن", "Balanced"));
            _heroProfileChip.Text = T(
                "البروفايل: " + profileName + "  •  " + GetSetting("frame_rate", "60") + " أساسي × DLSS " + GetSetting("frame_generation", "2x"),
                "Profile: " + profileName + "  •  " + GetSetting("frame_rate", "60") + " Base × DLSS " + GetSetting("frame_generation", "2x"));

            bool gameOk = IsGameDirValid();
            if (_activeProcess != null && !_activeProcess.HasExited)
            {
                _heroTitle.Text = T("اللعبة قيد التشغيل", "Game Session Active");
                _heroSub.Text = T("يمكنك متابعة سجل المحرك المباشر من القائمة الجانبية.", "Monitor live runtime telemetry from the Engine Log tab.");
            }
            else if (gameOk)
            {
                _heroTitle.Text = T("جاهز للانطلاق", "Ready to Launch");
                _heroSub.Text = T(
                    "الدقة " + GetCombo(_cmbResolution, _cfg.Resolution) + " • " + GetCombo(_cmbConsole, _cfg.ConsoleModel) + " • DLSS " + GetSetting("upscaler_mode", "quality"),
                    "Output " + GetCombo(_cmbResolution, _cfg.Resolution) + " • " + GetCombo(_cmbConsole, _cfg.ConsoleModel) + " • DLSS " + GetSetting("upscaler_mode", "quality"));
            }
            else
            {
                _heroTitle.Text = T("خطوة واحدة وتبدأ", "One Step to Launch");
                _heroSub.Text = T("اضغط «استعراض» بالأسفل لاختيار مجلد اللعبة، ثم اضغط تشغيل.", "Click 'Browse' below to select your game folder, then hit PLAY GAME.");
            }
        }

        // =====================================================================
        //  GAME / ENGINE
        // =====================================================================

        private void BrowseGameFolder(object sender, RoutedEventArgs e)
        {
            System.Windows.Forms.OpenFileDialog dlg = new System.Windows.Forms.OpenFileDialog();
            dlg.Title = T("اختر ملف اللعبة game_scarlett_master.exe", "Select game_scarlett_master.exe");
            dlg.Filter = "game_scarlett_master.exe|game_scarlett_master.exe|Executables (*.exe)|*.exe";
            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                _txtGameDir.Text = System.IO.Path.GetDirectoryName(dlg.FileName);
                SaveControlsToConfig();
                ValidateGameDir();
                RefreshDashboard();
            }
        }

        private bool IsGameDirValid()
        {
            string dir = (_txtGameDir.Text ?? "").Trim();
            return dir.Length > 0 && File.Exists(System.IO.Path.Combine(dir, "game_scarlett_master.exe"));
        }

        private bool ValidateGameDir()
        {
            if (_lblGameStatus == null) return false;
            string dir = (_txtGameDir.Text ?? "").Trim();
            if (dir.Length == 0)
            {
                SetGameStatus("\uE7BA", T("لم يتم اختيار مجلد اللعبة بعد.", "No game directory selected yet."), WarnAmber);
                return false;
            }
            if (IsGameDirValid())
            {
                SetGameStatus("\uE73E", T("تم التحقق من وجود game_scarlett_master.exe", "Verified game_scarlett_master.exe"), OkGreen);
                return true;
            }
            SetGameStatus("\uE711", T("الملف game_scarlett_master.exe غير موجود في هذا المجلد.", "game_scarlett_master.exe was not found in this folder."), DangerRed);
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
            psi.EnvironmentVariables["LARP_DLSS_PATH"] = System.IO.Path.Combine(FrdPaths.EngineRoot, "dlss");
            psi.EnvironmentVariables["LARP_FSR_PATH"] = System.IO.Path.Combine(FrdPaths.EngineRoot, "fsr");
            psi.EnvironmentVariables["LARP_XESS_PATH"] = System.IO.Path.Combine(FrdPaths.EngineRoot, "xess");
            string slDir = System.IO.Path.Combine(FrdPaths.EngineRoot, "streamline");
            if (File.Exists(System.IO.Path.Combine(slDir, "sl.interposer.dll"))) psi.EnvironmentVariables["LARP_STREAMLINE_DIR"] = slDir;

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
                    && (requestedWidth > current.dmPelsWidth || requestedHeight > current.dmPelsHeight))
                {
                    launchResolution = current.dmPelsWidth + "x" + current.dmPelsHeight;
                    AppendLog("[FRD] Display mode " + _cfg.Resolution + " inactive; falling back to " + launchResolution + ".");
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
                MessageBox.Show(this,
                    T("اختر مجلد اللعبة الذي يحتوي على game_scarlett_master.exe أولاً.", "Please select your game directory containing game_scarlett_master.exe first."),
                    "FRD Engine", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!File.Exists(FrdPaths.CoreExe))
            {
                MessageBox.Show(this,
                    T("لم يتم العثور على Engine\\FRD-Core.exe.", "Engine\\FRD-Core.exe is missing."),
                    "FRD Engine", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            if (!FrdRuntimes.AllCoreRuntimesVerified())
            {
                if (MessageBox.Show(this,
                    T("بعض مكتبات التشغيل الأساسية ناقصة. هل تريد تحميلها وتوثيقها الآن؟", "Some required runtime libraries are missing. Download and verify them now?"),
                    "FRD Engine", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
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
                        AppendLog(string.Format("[FRD] Switched display to DLDSR 2560x1440 @ {0}Hz.", target.dmDisplayFrequency));
                    }
                }
            }

            string gameExe = System.IO.Path.Combine(_cfg.GameDir, "game_scarlett_master.exe");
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
                MessageBox.Show(this, T("اختر مجلد اللعبة أولاً.", "Select your game folder first."), "FRD Engine", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                    SetButtonContent(_btnPlay, "\uE768", T("تشغيل اللعبة", "PLAY GAME"));
                    _btnPlay.SetResourceReference(StyleProperty, "FrdVicePlayButton");
                    _btnPrepare.IsEnabled = true;
                    if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                    int code = 0;
                    try { code = p.ExitCode; } catch { }
                    _activeProcess = null;
                    SetEngineState(false);
                    RefreshDashboard();
                    SetStatus(T("انتهت جلسة المحرك (رمز الخروج " + code + ").", "Engine session exited (code " + code + ")."));
                }));
            };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            _activeProcess = p;

            if (isPlay)
            {
                SetButtonContent(_btnPlay, "\uE71A", T("إيقاف اللعبة", "STOP GAME"));
                _btnPlay.SetResourceReference(StyleProperty, "FrdDangerButton");
            }
            _btnPrepare.IsEnabled = false;
            SetEngineState(true);
            RefreshDashboard();
            SetStatus(isPlay ? T("اللعبة قيد التشغيل...", "Game is running...") : T("جاري تحضير المظللات...", "Pre-warming shader cache..."));
        }

        private void RestoreDisplayIfNeeded()
        {
            if (!_displaySwitched) return;
            FrdNative.ApplyDisplayMode(_originalDisplay);
            _displaySwitched = false;
            AppendLog(string.Format("[FRD] Restored desktop display {0}x{1} @ {2}Hz.", _originalDisplay.dmPelsWidth, _originalDisplay.dmPelsHeight, _originalDisplay.dmDisplayFrequency));
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            RestoreDisplayIfNeeded();
            try { SaveControlsToConfig(); } catch { }
        }

        private void SetEngineState(bool running)
        {
            if (_engineDot != null) _engineDot.Fill = running ? OkGreen : TextDim;
            if (_engineText != null)
            {
                _engineText.Text = running ? T("المحرك يعمل", "Engine Running") : T("المحرك متوقف", "Engine Idle");
                _engineText.Foreground = running ? B("#86EFAC") : TextMuted;
            }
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
                string ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".dll" || ext == ".asi") items.Add(new KeyValuePair<string, bool>(f, true));
            }
            foreach (string f in Directory.GetFiles(FrdPaths.DisabledModsDir))
            {
                string ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".dll" || ext == ".asi") items.Add(new KeyValuePair<string, bool>(f, false));
            }

            if (items.Count == 0)
            {
                _modsListPanel.Children.Add(CreateEmptyState("\uEA86",
                    T("لا توجد إضافات مثبتة حالياً", "No Mods Installed"),
                    T("اضغط «إضافة ملف» لاختيار إضافة .dll أو .asi", "Click 'Add Mod' to install a .dll or .asi plugin")));
                return;
            }

            foreach (KeyValuePair<string, bool> item in items)
            {
                string path = item.Key;
                bool enabled = item.Value;
                string name = System.IO.Path.GetFileName(path);
                Border row = CreateRow();
                Grid g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(CreateIconBadge("\uEA86", enabled ? AccentCyan : TextDim));
                StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
                info.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, Foreground = enabled ? TextPrimary : TextMuted, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = IsAr ? HorizontalAlignment.Right : HorizontalAlignment.Left });
                info.Children.Add(new TextBlock { Text = enabled ? T("مفعّلة", "Enabled") : T("معطّلة", "Disabled"), FontSize = 11.5, Foreground = enabled ? OkGreen : TextDim });
                Grid.SetColumn(info, 1);
                g.Children.Add(info);
                Button toggle = CreateButton(enabled ? T("تعطيل", "Disable") : T("تفعيل", "Enable"), enabled ? "FrdSecondaryButton" : "FrdPrimaryButton", null);
                toggle.Click += delegate
                {
                    string dst = enabled ? System.IO.Path.Combine(FrdPaths.DisabledModsDir, name) : System.IO.Path.Combine(FrdPaths.ModsDir, name);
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
            if (_runtimesPanel == null) return;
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
                StackPanel left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
                left.Children.Add(new TextBlock { Text = c.Title, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = IsAr ? HorizontalAlignment.Right : HorizontalAlignment.Left });
                left.Children.Add(new TextBlock { Text = "Engine\\" + c.RelativeFile + "   SHA-256 " + c.ExpectedSha256.Substring(0, 12) + "…", FontSize = 11, Foreground = TextDim, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = IsAr ? HorizontalAlignment.Right : HorizontalAlignment.Left });
                Grid.SetColumn(left, 1);
                g.Children.Add(left);
                Border chip = CreateStatusChip(ok ? T("موثقة", "Verified") : T("ناقصة", "Missing"), ok ? OkGreen : WarnAmber);
                Grid.SetColumn(chip, 2);
                g.Children.Add(chip);
                row.Child = g;
                _runtimesPanel.Children.Add(row);
            }
            int total = FrdRuntimes.Components.Length;
            SetRuntimePill(okCount == total);
            if (_tileRtValue != null)
            {
                _tileRtValue.Text = okCount + " / " + total + T(" موثقة", " Verified");
                _tileRtSub.Text = okCount == total ? T("كل المكتبات جاهزة", "All SHA-256 OK") : T("افتح المكتبات للإصلاح", "Open Runtimes to repair");
            }
        }

        private void SetRuntimePill(bool? ok)
        {
            if (_runtimePill == null) return;
            if (ok == null)
            {
                _runtimePill.Background = Tint(TextMuted, 0.10);
                _runtimePill.BorderBrush = Tint(TextMuted, 0.30);
                _runtimePillDot.Fill = TextMuted;
                _runtimePillText.Foreground = TextMuted;
                _runtimePillText.Text = T("فحص المكتبات...", "Checking Runtimes...");
                if (_tileRtValue != null) { _tileRtValue.Text = T("جاري الفحص...", "Checking..."); _tileRtSub.Text = "SHA-256"; }
                return;
            }
            SolidColorBrush col = ok.Value ? OkGreen : WarnAmber;
            _runtimePill.Background = Tint(col, 0.12);
            _runtimePill.BorderBrush = Tint(col, 0.45);
            _runtimePillDot.Fill = col;
            _runtimePillText.Foreground = ok.Value ? B("#86EFAC") : B("#FCD34D");
            _runtimePillText.Text = ok.Value ? T("المكتبات موثقة", "Runtimes Verified") : T("مكتبات ناقصة", "Runtimes Missing");
        }

        private void OnRepairRuntimesClicked(object sender, RoutedEventArgs e)
        {
            SetStatus(T("جاري فحص وتحميل المكتبات الرسمية...", "Downloading and verifying runtimes..."));
            SetRuntimePill(null);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = null;
                try { FrdRuntimes.RepairMissingRuntimes(delegate(string msg) { AppendLog(msg); }); }
                catch (Exception ex) { err = ex.Message; AppendLog("[Error] " + ex.Message); }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    RefreshRuntimeStatus(true);
                    SetStatus(err == null ? T("اكتمل توثيق المكتبات.", "All runtimes verified.") : T("تعذّر تحميل مكتبة: ", "Failed: ") + err);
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

            AddCheckRow("\uE950", T("المعالج", "Processor"), ShortCpu(FrdNative.GetCpuName()), true, T("متوافق", "Ready"));
            AddCheckRow("\uE7F4", T("كرت الشاشة", "Graphics Adapter"), gpu, true, T("جاهز", "Active"));
            AddCheckRow("\uE945", T("تثبيت الكرت المنفصل عالي الأداء", "High-Performance GPU Preference"),
                dual ? T("تم اكتشاف كرت مدمج + منفصل", "Hybrid iGPU + dGPU detected") : T("كرت منفصل واحد", "Single discrete GPU"),
                pinned, pinned ? T("مثبّت", "Pinned") : T("يحتاج تثبيت", "Pin Recommended"));
            AddCheckRow("\uE9F5", T("جدولة الكرت بالعتاد (HAGS)", "Hardware-Accelerated GPU Scheduling"),
                T("ضرورية لتوليد الإطارات DLSS", "Required for DLSS Frame Generation"),
                hags, hags ? T("مفعّلة", "Enabled") : T("غير مفعّلة", "Disabled"));
            AddCheckRow("\uE964", T("الذاكرة وملف Pagefile", "System RAM & Pagefile Commit"),
                string.Format("RAM {0:F0} GB  •  Commit {1:F0} GB", ramGb, commitGb),
                commitGb >= 30.0, commitGb >= 30.0 ? T("ممتازة", "Sufficient") : T("يُفضّل زيادتها", "Increase Pagefile"));
            AddCheckRow("\uE7F8", T("دقة العرض و NVIDIA DLDSR", "Display Mode & NVIDIA DLDSR"),
                string.Format("{0}×{1} @ {2}Hz", cur.dmPelsWidth, cur.dmPelsHeight, cur.dmDisplayFrequency),
                dldsr || cur.dmPelsWidth >= 2560, dldsr ? T("1440p جاهزة", "DLDSR Ready") : T("دقة قياسية", "Standard"));
        }

        private void AddCheckRow(string glyph, string title, string detail, bool ok, string badge)
        {
            Border row = CreateRow();
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(CreateIconBadge(glyph, ok ? AccentCyan : WarnAmber));
            StackPanel left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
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
            SetStatus(T("تم تثبيت الكرت الرئيسي وتحديث بروفايل NVIDIA.", "High-performance GPU pinned & NVIDIA profile configured."));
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
                fbd.Description = T("اختر مجلد اللعبة", "Select game directory");
                if (fbd.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                target = fbd.SelectedPath;
            }
            RunReAsync(target, true);
        }

        private void RunReAsync(string target, bool isFolder)
        {
            _txtReOutput.Text = T("جاري التحليل: ", "Analyzing: ") + target + " ...";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string res;
                try { res = isFolder ? FrdReEngine.AnalyzeFolderCensus(target, AppendLog) : FrdReEngine.AnalyzeFile(target, AppendLog); }
                catch (Exception ex) { res = "Error: " + ex.Message; }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _txtReOutput.Text = res;
                    SetStatus(T("اكتمل الفحص وحُفظ التقرير في Reports.", "Analysis complete; report saved to Reports."));
                }));
            });
        }

        private void AppendLog(string line)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _consoleHistory += line + "\r\n";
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
                CornerRadius = new CornerRadius(15),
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
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(12, 10, 14, 10),
                Margin = new Thickness(0, 0, 0, 8)
            };
        }

        private static UIElement CreatePageHeader(string title, string subtitle)
        {
            StackPanel sp = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 24, FontWeight = FontWeights.Bold, Foreground = TextPrimary });
            if (subtitle != null)
                sp.Children.Add(new TextBlock { Text = subtitle, FontSize = 13, Foreground = TextMuted, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
            return sp;
        }

        private static UIElement CreateSectionTitle(string glyph, string text, string hint)
        {
            Grid g = new Grid { Margin = new Thickness(0, 0, 0, 15) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Border ic = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(10),
                Background = Tint(VicePink, 0.14),
                BorderBrush = Tint(VicePink, 0.30),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Top
            };
            ic.Child = new TextBlock { Text = glyph, FontFamily = new FontFamily(IconFont), FontSize = 15, Foreground = B("#F472B6"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(ic);
            StackPanel t = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = text, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary });
            if (hint != null) t.Children.Add(new TextBlock { Text = hint, FontSize = 12, Foreground = TextMuted, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            return g;
        }

        private static TextBlock CreateParagraph(string text)
        {
            return new TextBlock { Text = text, FontSize = 13, Foreground = B("#C6D2E3"), TextWrapping = TextWrapping.Wrap, LineHeight = 21, Margin = new Thickness(0, 0, 0, 8) };
        }

        private static Grid CreateFieldRow(string label, string hint, FrameworkElement control)
        {
            Grid g = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) });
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
            c.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 13 });
            if (hint != null) c.Children.Add(new TextBlock { Text = hint, TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Foreground = TextDim, Margin = new Thickness(0, 2, 12, 0) });
            cb.Content = c;
            return cb;
        }

        private static ComboBox CreateCombo(string[] items)
        {
            ComboBox cb = new ComboBox { FlowDirection = FlowDirection.LeftToRight };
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
                Background = B("#050811"),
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
            c.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily(IconFont), FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            c.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            b.Content = c;
        }

        private static Border CreateIconBadge(string glyph, SolidColorBrush color)
        {
            Border ic = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(10), Background = Tint(color, 0.14), BorderBrush = Tint(color, 0.28), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center };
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
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily(IconFont), FontSize = 32, Foreground = TextDim, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = TextMuted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) });
            sp.Children.Add(new TextBlock { Text = hint, FontSize = 12, Foreground = TextDim, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
            return sp;
        }

        private static Border CreateStatTile(string glyph, string label, SolidColorBrush accent, out TextBlock value, out TextBlock sub)
        {
            Border tile = new Border { Background = BgCard, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(15), Padding = new Thickness(15, 13, 15, 13), Margin = new Thickness(6) };
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Border ic = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(11), Background = Tint(accent, 0.15), BorderBrush = Tint(accent, 0.30), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center };
            ic.Child = new TextBlock { Text = glyph, FontFamily = new FontFamily(IconFont), FontSize = 17, Foreground = accent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(ic);
            StackPanel t = new StackPanel { Margin = new Thickness(11, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Foreground = TextMuted });
            value = new TextBlock { FontSize = 14, FontWeight = FontWeights.Bold, Foreground = TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) };
            sub = new TextBlock { FontSize = 11.5, Foreground = TextDim, TextTrimming = TextTrimming.CharacterEllipsis };
            t.Children.Add(value);
            t.Children.Add(sub);
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            tile.Child = g;
            return tile;
        }

        private RadioButton CreateProfileCard(string title, string fps, string formula, string desc, string badge)
        {
            RadioButton rb = new RadioButton { GroupName = "frd-profile", Margin = new Thickness(6) };
            rb.SetResourceReference(StyleProperty, "FrdProfileCard");
            StackPanel sp = new StackPanel();
            Grid top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.Children.Add(new TextBlock { Text = title, FontSize = 14.5, FontWeight = FontWeights.Bold, Foreground = TextPrimary, VerticalAlignment = VerticalAlignment.Center });
            if (badge != null)
            {
                Border b = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 2, 8, 3), Background = Tint(VicePink, 0.20), BorderBrush = Tint(VicePink, 0.45), BorderThickness = new Thickness(1) };
                b.Child = new TextBlock { Text = badge, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = B("#F9A8D4") };
                Grid.SetColumn(b, 1);
                top.Children.Add(b);
            }
            sp.Children.Add(top);
            StackPanel fpsRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 10, 0, 2),
                FlowDirection = FlowDirection.LeftToRight,
                HorizontalAlignment = IsAr ? HorizontalAlignment.Right : HorizontalAlignment.Left
            };
            fpsRow.Children.Add(new TextBlock { Text = fps, FontSize = 33, FontWeight = FontWeights.Black, Foreground = Brushes.White });
            fpsRow.Children.Add(new TextBlock { Text = "FPS", FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = AccentBright, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 0, 7) });
            sp.Children.Add(fpsRow);
            sp.Children.Add(new TextBlock { Text = formula, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = B("#F472B6") });
            sp.Children.Add(new TextBlock { Text = desc, FontSize = 12, Foreground = TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), LineHeight = 18 });
            rb.Content = sp;
            return rb;
        }

        private UIElement CreateActionTile(string glyph, string title, string sub, RoutedEventHandler onClick)
        {
            Button b = new Button { Margin = new Thickness(6), Padding = new Thickness(16, 13, 16, 13), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            b.SetResourceReference(StyleProperty, "FrdSecondaryButton");
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.Children.Add(CreateIconBadge(glyph, VicePink));
            StackPanel t = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold });
            t.Children.Add(new TextBlock { Text = sub, FontSize = 11.5, Foreground = TextMuted, FontWeight = FontWeights.Normal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = IsAr ? HorizontalAlignment.Right : HorizontalAlignment.Left });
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
            Border k = new Border { Background = B("#17203B"), BorderBrush = B("#2E3F6E"), BorderThickness = new Thickness(1, 1, 1, 2), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 10, 0) };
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
                File.WriteAllText(System.IO.Path.Combine(FrdPaths.EngineRoot, "frd-error.log"), DateTime.Now.ToString("o") + "\r\n" + ex, new UTF8Encoding(false));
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
                        win.SetLanguage("en");
                        win.SetLanguage("ar");
                        win.SaveControlsToConfig();
                        bool rtOk = FrdRuntimes.AllCoreRuntimesVerified();
                        bool coreOk = File.Exists(FrdPaths.CoreExe);
                        string line = "FRD_SELFTEST_OK | Version=" + FrdMainWindow.AppVersion + " | Core=" + coreOk + " | Runtimes=" + rtOk + " | Pages=" + win.PageCount + " | Bilingual=True";
                        File.WriteAllText(System.IO.Path.Combine(FrdPaths.EngineRoot, "frd-selftest.log"), line + "\r\n", new UTF8Encoding(false));
                        return (coreOk && rtOk) ? 0 : 2;
                    }
                    if (string.Equals(args[i], "--screenshot", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    {
                        headless = true;
                        string dir = args[i + 1];
                        string lang = (i + 2 < args.Length) ? args[i + 2] : "ar";
                        Directory.CreateDirectory(dir);
                        FrdMainWindow win = new FrdMainWindow();
                        win.SetLanguage(lang);
                        win.WindowStartupLocation = WindowStartupLocation.Manual;
                        win.Left = -12000;
                        win.Top = -12000;
                        win.ShowActivated = false;
                        win.ShowInTaskbar = false;
                        win.Show();
                        win.RefreshRuntimeStatus(false);
                        win.SetUpdatePill(false, lang == "en" ? ("Up to date v" + FrdMainWindow.AppVersion) : ("محدّث v" + FrdMainWindow.AppVersion));
                        for (int p = 0; p < win.PageCount; p++)
                            win.RenderPage(p, System.IO.Path.Combine(dir, "page" + p + ".png"));
                        win.Close();
                        return 0;
                    }
                }

                bool createdNew;
                using (Mutex mutex = new Mutex(true, @"Local\FRD_Engine_SingleInstance_Mutex", out createdNew))
                {
                    if (!createdNew)
                        return 0;

                    Application app = new Application();
                    app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                    app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
                    {
                        WriteCrash(e.Exception);
                        MessageBox.Show("Unexpected error:\n" + e.Exception.Message + "\n\nSaved to Engine\\frd-error.log", "FRD Engine", MessageBoxButton.OK, MessageBoxImage.Error);
                        e.Handled = true;
                    };
                    FrdMainWindow main = new FrdMainWindow();
                    main.Loaded += delegate { main.RefreshRuntimeStatus(true); main.CheckUpdatesSilently(); };
                    app.Run(main);
                    return 0;
                }
            }
            catch (Exception ex)
            {
                WriteCrash(ex);
                if (!headless)
                {
                    try { MessageBox.Show("Failed to start FRD Engine:\n" + ex.Message, "FRD Engine", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
                }
                return 3;
            }
        }
    }
}
