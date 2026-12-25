using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace FrdApp
{
    public class FrdConfig
    {
        public string GameDir { get; set; }
        public string ActiveProfile { get; set; }
        public string ConsoleModel { get; set; }
        public string Resolution { get; set; }
        public string DlssPreset { get; set; }
        public string PrepareMode { get; set; }
        public int SubrenderWorkers { get; set; }
        public int ThinThreads { get; set; }
        public int DstorageCacheGb { get; set; }
        public int InflateCacheMb { get; set; }
        public bool SkipIntro { get; set; }
        public bool AutoMinimize { get; set; }
        public bool AutoDldsr { get; set; }
        public bool SmartCulling { get; set; }
        public bool Ultrawide { get; set; }
        public bool DisableMods { get; set; }
        public bool PerfOverlay { get; set; }
        public bool AsyncCompute { get; set; }
        public bool AllowTearing { get; set; }
        public bool Vsync { get; set; }
        public bool RainFix { get; set; }
        public bool FramePacing { get; set; }
        public string UiLanguage { get; set; }
        public string DsInput { get; set; }
        public string DsTriggerStrength { get; set; }
        public bool DsHaptics { get; set; }
        public Dictionary<string, string> Settings { get; set; }

        public FrdConfig()
        {
            GameDir = "";
            ActiveProfile = "FRD - سلس وبارد (120 FPS + إخفاء ذكي)";
            ConsoleModel = "series-s";
            Resolution = "2560x1440";
            DlssPreset = "K";
            PrepareMode = "full";
            SubrenderWorkers = 6;
            ThinThreads = 4;
            DstorageCacheGb = 8;
            InflateCacheMb = 1024;
            SkipIntro = true;
            AutoMinimize = true;
            AutoDldsr = true;
            SmartCulling = true;
            Ultrawide = false;
            DisableMods = false;
            PerfOverlay = false;
            AsyncCompute = true;
            AllowTearing = true;
            Vsync = false;
            RainFix = true;
            FramePacing = true;
            UiLanguage = "ar";
            DsInput = "auto";
            DsTriggerStrength = "strong";
            DsHaptics = true;
            Settings = CreateSmoothSettings();
        }

        public static Dictionary<string, string> CreateSmoothSettings()
        {
            Dictionary<string, string> s = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            s["display_mode"] = "borderless";
            s["hdr"] = "off";
            s["frame_rate"] = "60";
            s["upscaler"] = "dlss";
            s["upscaler_mode"] = "quality";
            s["upscaler_sharpening"] = "0.2";
            s["upscaler_sharpener"] = "rcas";
            s["ray_reconstruction"] = "off";
            s["neural_rendering"] = "off";
            s["frame_generation"] = "2x";
            s["frame_generator"] = "dlss";
            s["reflex"] = "on";
            s["frame_warp"] = "off";
            s["texture_detail"] = "full";
            s["bvh_quality"] = "medium";
            s["small_cull_threshold"] = "1";
            s["lod_scale"] = "0.75";
            s["grass_lod"] = "0.75";
            s["draw_scale"] = "90%";
            s["local_shadow_quality"] = "medium";
            s["volumetrics_quality"] = "medium";
            s["crowd_density"] = "85%";
            s["traffic_density"] = "85%";
            s["motion_blur"] = "off";
            s["heat_haze"] = "off";
            s["depth_of_field"] = "on";
            s["vignette"] = "on";
            s["perf_alerts"] = "auto";
            s["panel_scale"] = "100%";
            return s;
        }

        public void ApplyPreset(string presetKey)
        {
            if (Settings == null) Settings = CreateSmoothSettings();
            if (presetKey == "Silent")
            {
                ActiveProfile = "FRD - تبريد فائق وإخفاء أقصى (Silent 120 FPS)";
                ConsoleModel = "series-s";
                SubrenderWorkers = 6;
                ThinThreads = 4;
                Settings["frame_rate"] = "40";
                Settings["frame_generation"] = "3x";
                Settings["frame_generator"] = "dlss";
                Settings["upscaler"] = "dlss";
                Settings["upscaler_mode"] = "balanced";
                Settings["reflex"] = "on";
                Settings["bvh_quality"] = "low";
                Settings["small_cull_threshold"] = "2";
                Settings["lod_scale"] = "0.5";
                Settings["grass_lod"] = "0.5";
                Settings["draw_scale"] = "80%";
                Settings["local_shadow_quality"] = "low";
                Settings["crowd_density"] = "75%";
                Settings["traffic_density"] = "75%";
            }
            else if (presetKey == "Peak")
            {
                ActiveProfile = "FRD - أقصى سلاسة 160Hz (DLDSR Peak)";
                ConsoleModel = "series-s";
                SubrenderWorkers = 8;
                ThinThreads = 6;
                Settings["frame_rate"] = "40";
                Settings["frame_generation"] = "4x";
                Settings["frame_generator"] = "dlss";
                Settings["upscaler"] = "dlss";
                Settings["upscaler_mode"] = "quality";
                Settings["reflex"] = "on";
                Settings["bvh_quality"] = "medium";
                Settings["small_cull_threshold"] = "1";
                Settings["lod_scale"] = "0.75";
                Settings["grass_lod"] = "0.75";
                Settings["draw_scale"] = "90%";
                Settings["local_shadow_quality"] = "medium";
                Settings["crowd_density"] = "90%";
                Settings["traffic_density"] = "90%";
            }
            else
            {
                ActiveProfile = "FRD - سلس وبارد (120 FPS + إخفاء ذكي)";
                ConsoleModel = "series-s";
                SubrenderWorkers = 6;
                ThinThreads = 4;
                Dictionary<string, string> def = CreateSmoothSettings();
                foreach (KeyValuePair<string, string> kv in def)
                {
                    Settings[kv.Key] = kv.Value;
                }
            }
            FrdHardware.ApplyNvidiaTuning(this);
        }
    }

    public static class FrdHardware
    {
        public static bool IsNvidiaAdapter()
        {
            bool dual;
            string gpu = FrdNative.GetGpuSummary(out dual) ?? "";
            return gpu.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0
                || gpu.IndexOf("RTX ", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsBuiltInProfile(string profile)
        {
            string name = profile ?? "";
            return name.StartsWith("FRD - NVIDIA RTX", StringComparison.OrdinalIgnoreCase)
                || name.IndexOf("FRD - سلس وبارد", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("FRD - تبريد فائق", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("FRD - أقصى سلاسة", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool Set(FrdConfig cfg, string key, string value)
        {
            string old;
            if (cfg.Settings.TryGetValue(key, out old) && string.Equals(old, value, StringComparison.OrdinalIgnoreCase))
                return false;
            cfg.Settings[key] = value;
            return true;
        }

        public static bool ApplyNvidiaTuning(FrdConfig cfg)
        {
            if (cfg == null || !IsNvidiaAdapter()) return false;
            bool dual;
            string gpu = FrdNative.GetGpuSummary(out dual) ?? "";
            string upper = gpu.ToUpperInvariant();
            if (upper.IndexOf("RTX ", StringComparison.Ordinal) < 0) return false;
            if (cfg.Settings == null)
                cfg.Settings = FrdConfig.CreateSmoothSettings();

            bool changed = false;
            bool highTier = upper.Contains("RTX 5070") || upper.Contains("RTX 5080") || upper.Contains("RTX 5090")
                || upper.Contains("RTX 4070") || upper.Contains("RTX 4080") || upper.Contains("RTX 4090");
            bool rtx50 = upper.Contains("RTX 50");
            bool frameGenerationCapable = rtx50 || upper.Contains("RTX 40");

            FrdNative.DEVMODEW current = FrdNative.GetCurrentDisplay();
            string resolution = current.dmPelsWidth >= 1280 && current.dmPelsHeight >= 720
                ? current.dmPelsWidth + "x" + current.dmPelsHeight
                : "1920x1080";
            bool dldsr = false;
            if (current.dmPelsWidth < 2560 || current.dmPelsHeight < 1440)
            {
                FrdNative.DEVMODEW mode;
                if (FrdNative.FindDisplayMode(2560, 1440, current.dmDisplayFrequency, out mode))
                {
                    resolution = "2560x1440";
                    dldsr = current.dmPelsWidth != 2560 || current.dmPelsHeight != 1440;
                }
            }

            string profilePrefix = upper.Contains("RTX 5070") ? "FRD - NVIDIA RTX 5070" : "FRD - NVIDIA RTX";
            if (cfg.ActiveProfile == null || !cfg.ActiveProfile.StartsWith(profilePrefix, StringComparison.OrdinalIgnoreCase))
            {
                string old = cfg.ActiveProfile ?? "FRD - سلس وبارد";
                cfg.ActiveProfile = profilePrefix + " | " + old;
                changed = true;
            }
            if (cfg.ConsoleModel != (highTier ? "series-x" : "series-s"))
            {
                cfg.ConsoleModel = highTier ? "series-x" : "series-s";
                changed = true;
            }
            if (cfg.Resolution != resolution) { cfg.Resolution = resolution; changed = true; }
            if (cfg.AutoDldsr != dldsr) { cfg.AutoDldsr = dldsr; changed = true; }
            if (cfg.DlssPreset != (rtx50 ? "K" : "default")) { cfg.DlssPreset = rtx50 ? "K" : "default"; changed = true; }
            if (cfg.SubrenderWorkers != 6) { cfg.SubrenderWorkers = 6; changed = true; }
            if (cfg.ThinThreads != 4) { cfg.ThinThreads = 4; changed = true; }
            if (cfg.DstorageCacheGb != 8) { cfg.DstorageCacheGb = 8; changed = true; }
            if (cfg.InflateCacheMb != 1024) { cfg.InflateCacheMb = 1024; changed = true; }
            if (!cfg.SmartCulling) { cfg.SmartCulling = true; changed = true; }
            if (!cfg.AsyncCompute) { cfg.AsyncCompute = true; changed = true; }
            if (cfg.Vsync) { cfg.Vsync = false; changed = true; }
            if (!cfg.AllowTearing) { cfg.AllowTearing = true; changed = true; }

            string[] size = resolution.Split('x');
            uint outputWidth, outputHeight;
            bool fhdOrLower = size.Length == 2 && uint.TryParse(size[0], out outputWidth)
                && uint.TryParse(size[1], out outputHeight) && outputWidth <= 1920 && outputHeight <= 1080;
            changed |= Set(cfg, "upscaler", "dlss");
            changed |= Set(cfg, "upscaler_mode", fhdOrLower ? "native" : "quality");
            changed |= Set(cfg, "frame_generator", "dlss");
            if (!frameGenerationCapable) changed |= Set(cfg, "frame_generation", "off");
            changed |= Set(cfg, "reflex", "on");
            changed |= Set(cfg, "ray_reconstruction", "off");
            changed |= Set(cfg, "frame_warp", "off");
            changed |= Set(cfg, "texture_detail", "full");
            changed |= Set(cfg, "bvh_quality", "medium");
            changed |= Set(cfg, "small_cull_threshold", "1");
            changed |= Set(cfg, "lod_scale", "0.75");
            changed |= Set(cfg, "grass_lod", "0.75");
            changed |= Set(cfg, "draw_scale", "90%");
            changed |= Set(cfg, "local_shadow_quality", "low");
            changed |= Set(cfg, "volumetrics_quality", "medium");
            changed |= Set(cfg, "crowd_density", "75%");
            changed |= Set(cfg, "traffic_density", "70%");
            if (!cfg.Settings.ContainsKey("frame_rate")) changed |= Set(cfg, "frame_rate", "60");
            if (frameGenerationCapable && !cfg.Settings.ContainsKey("frame_generation"))
                changed |= Set(cfg, "frame_generation", "2x");
            return changed;
        }
    }

    public static class FrdPaths
    {
        public static readonly string AppRoot = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
        public static readonly string EngineRoot = Path.Combine(AppRoot, "Engine");
        public static readonly string CoreExe = Path.Combine(EngineRoot, "FRD-Core.exe");
        public static readonly string ConfigJson = Path.Combine(EngineRoot, "frd-config.json");
        public static readonly string DataDir = Path.Combine(EngineRoot, "data");
        public static readonly string SettingsIni = Path.Combine(DataDir, "7952987A", "settings.ini");
        public static readonly string BindingsIni = Path.Combine(DataDir, "bindings.ini");
        public static readonly string CacheDir = Path.Combine(EngineRoot, "cache");
        public static readonly string ShaderReplaceDir = Path.Combine(EngineRoot, "shader-replace");
        public static readonly string ModsDir = Path.Combine(EngineRoot, "mods");
        public static readonly string DisabledModsDir = Path.Combine(ModsDir, "disabled");
        public static readonly string ProfilesDir = Path.Combine(AppRoot, "Profiles");
        public static readonly string ReportsDir = Path.Combine(AppRoot, "Reports");

        public static void EnsureDirectories()
        {
            Directory.CreateDirectory(EngineRoot);
            Directory.CreateDirectory(Path.Combine(DataDir, "7952987A"));
            Directory.CreateDirectory(Path.Combine(CacheDir, "shaders"));
            Directory.CreateDirectory(ModsDir);
            Directory.CreateDirectory(DisabledModsDir);
            Directory.CreateDirectory(ProfilesDir);
            Directory.CreateDirectory(ReportsDir);
        }
    }

    public static class FrdStorage
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static FrdConfig Load()
        {
            FrdPaths.EnsureDirectories();
            FrdConfig cfg = new FrdConfig();
            if (File.Exists(FrdPaths.ConfigJson))
            {
                try
                {
                    string json = File.ReadAllText(FrdPaths.ConfigJson, Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    FrdConfig loaded = ser.Deserialize<FrdConfig>(json);
                    if (loaded != null)
                    {
                        if (loaded.Settings == null || loaded.Settings.Count == 0)
                            loaded.Settings = FrdConfig.CreateSmoothSettings();
                        if (json.IndexOf("\"FramePacing\"", StringComparison.OrdinalIgnoreCase) < 0)
                            loaded.FramePacing = true;
                        if (string.IsNullOrWhiteSpace(loaded.UiLanguage))
                            loaded.UiLanguage = "ar";
                        else
                            loaded.UiLanguage = loaded.UiLanguage.Trim().ToLowerInvariant() == "en" ? "en" : "ar";
                        cfg = loaded;
                    }
                }
                catch { }
            }
            if (File.Exists(FrdPaths.SettingsIni))
            {
                try
                {
                    string[] lines = File.ReadAllLines(FrdPaths.SettingsIni, Encoding.UTF8);
                    foreach (string raw in lines)
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#") || line.StartsWith("["))
                            continue;
                        int eq = line.IndexOf('=');
                        if (eq > 0)
                        {
                            string k = line.Substring(0, eq).Trim();
                            string v = line.Substring(eq + 1).Trim();
                            int comment = v.IndexOf(';');
                            if (comment >= 0) v = v.Substring(0, comment).Trim();
                            if (k.Length > 0 && v.Length > 0)
                                cfg.Settings[k] = v;
                        }
                    }
                }
                catch { }
            }
            else
            {
                Save(cfg);
            }
            if (FrdHardware.IsBuiltInProfile(cfg.ActiveProfile) && FrdHardware.ApplyNvidiaTuning(cfg))
                Save(cfg);
            EnsureDefaultBindings();
            return cfg;
        }

        public static void Save(FrdConfig cfg)
        {
            FrdPaths.EnsureDirectories();
            JavaScriptSerializer ser = new JavaScriptSerializer();
            string json = ser.Serialize(cfg);
            File.WriteAllText(FrdPaths.ConfigJson, FormatJson(json) + "\r\n", Utf8NoBom);

            StringBuilder ini = new StringBuilder();
            ini.AppendLine("; ===================================================================");
            ini.AppendLine("; FRD Standalone Engine Settings — Auto-Managed by FRD.exe");
            ini.AppendLine("; Active Profile: " + cfg.ActiveProfile);
            ini.AppendLine("; ===================================================================");
            ini.AppendLine();
            foreach (KeyValuePair<string, string> kv in cfg.Settings)
            {
                if (!string.Equals(kv.Key, "resolution", StringComparison.OrdinalIgnoreCase))
                {
                    ini.AppendLine(kv.Key + " = " + kv.Value);
                }
            }
            File.WriteAllText(FrdPaths.SettingsIni, ini.ToString(), Utf8NoBom);
        }

        private static void EnsureDefaultBindings()
        {
            if (File.Exists(FrdPaths.BindingsIni))
            {
                try
                {
                    string text = File.ReadAllText(FrdPaths.BindingsIni, Encoding.UTF8);
                    if (text.IndexOf("; FRD Mouse & Keyboard Controls Configuration", StringComparison.OrdinalIgnoreCase) < 0)
                        return;
                    string[] lines = text.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
                    bool changed = false;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        int equals = lines[i].IndexOf('=');
                        if (equals <= 0 || !lines[i].Substring(0, equals).Trim().Equals("AimSensitivity", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (lines[i].Substring(equals + 1).Trim().Equals("1.0", StringComparison.Ordinal))
                        {
                            lines[i] = "AimSensitivity = 0.0015";
                            changed = true;
                        }
                    }
                    if (changed)
                        File.WriteAllText(FrdPaths.BindingsIni, string.Join(Environment.NewLine, lines), Utf8NoBom);
                }
                catch { }
                return;
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# FRD keyboard and mouse controls. Save to reload while playing.");
            sb.AppendLine("# Restart to change Enabled, NativeAim, MenuMouse or prompt icons.");
            sb.AppendLine("Sensitivity = 0.135");
            sb.AppendLine("NativeAim = 1");
            sb.AppendLine("AimSensitivity = 0.0015");
            sb.AppendLine("InvertY = 0");
            sb.AppendLine("MenuMouse = 1");
            sb.AppendLine("Prompts = auto");
            sb.AppendLine("AutoPadLayout = 1");
            sb.AppendLine("KeyboardDriving = 1");
            sb.AppendLine("VehicleAutoCenter = auto");
            sb.AppendLine("NativeActions = 1");
            sb.AppendLine("WheelWeaponSwitch = 1");
            sb.AppendLine("Headlights = H");
            sb.AppendLine("QuickThrow = G");
            sb.AppendLine("SwitchShoulder = X");
            sb.AppendLine("Dive = Ctrl");
            sb.AppendLine("VehicleAim = Mouse2");
            sb.AppendLine("Horn = N");
            sb.AppendLine("Handbrake = Space");
            sb.AppendLine("AircraftYawLeft = Q");
            sb.AppendLine("AircraftYawRight = E");
            sb.AppendLine("AircraftPitchForward = Shift");
            sb.AppendLine("AircraftPitchBack = Ctrl");
            sb.AppendLine("AircraftGear = G");
            sb.AppendLine("Focus = CapsLock, Mouse4");
            sb.AppendLine("RightStickMouse = Alt");
            sb.AppendLine("MoveUp = W");
            sb.AppendLine("MoveDown = S");
            sb.AppendLine("MoveLeft = A");
            sb.AppendLine("MoveRight = D");
            sb.AppendLine("Sprint = none");
            sb.AppendLine("SprintMode = tap");
            sb.AppendLine("RT = Mouse1");
            sb.AppendLine("LT = Mouse2");
            sb.AppendLine("A = Shift, Enter");
            sb.AppendLine("B = R, Backspace");
            sb.AppendLine("X = Space, X");
            sb.AppendLine("Y = F");
            sb.AppendLine("LB = Tab");
            sb.AppendLine("RB = Q, Mouse5");
            sb.AppendLine("LS = Ctrl");
            sb.AppendLine("RS = C, Mouse3");
            sb.AppendLine("Menu = Esc");
            sb.AppendLine("View = V");
            sb.AppendLine("DpadUp = Up");
            sb.AppendLine("DpadDown = Down");
            sb.AppendLine("DpadLeft = Left");
            sb.AppendLine("DpadRight = E, Right");
            sb.AppendLine("LookUp = I");
            sb.AppendLine("LookDown = K");
            sb.AppendLine("LookLeft = J");
            sb.AppendLine("LookRight = L");
            File.WriteAllText(FrdPaths.BindingsIni, sb.ToString(), Utf8NoBom);
        }

        private static string FormatJson(string json)
        {
            StringBuilder sb = new StringBuilder();
            int indent = 0;
            bool inQuotes = false;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"' && (i == 0 || json[i - 1] != '\\'))
                {
                    inQuotes = !inQuotes;
                    sb.Append(ch);
                }
                else if (!inQuotes)
                {
                    if (ch == '{' || ch == '[')
                    {
                        sb.Append(ch);
                        sb.Append("\r\n");
                        indent++;
                        sb.Append(new string(' ', indent * 2));
                    }
                    else if (ch == '}' || ch == ']')
                    {
                        sb.Append("\r\n");
                        indent = Math.Max(0, indent - 1);
                        sb.Append(new string(' ', indent * 2));
                        sb.Append(ch);
                    }
                    else if (ch == ',')
                    {
                        sb.Append(ch);
                        sb.Append("\r\n");
                        sb.Append(new string(' ', indent * 2));
                    }
                    else if (ch == ':')
                    {
                        sb.Append(": ");
                    }
                    else
                    {
                        sb.Append(ch);
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }

    public static class FrdNative
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DEVMODEW
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public ushort dmSpecVersion;
            public ushort dmDriverVersion;
            public ushort dmSize;
            public ushort dmDriverExtra;
            public uint dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public uint dmDisplayOrientation;
            public uint dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public ushort dmLogPixels;
            public uint dmBitsPerPel;
            public uint dmPelsWidth;
            public uint dmPelsHeight;
            public uint dmDisplayFlags;
            public uint dmDisplayFrequency;
            public uint dmICMMethod;
            public uint dmICMIntent;
            public uint dmMediaType;
            public uint dmDitherType;
            public uint dmReserved1;
            public uint dmReserved2;
            public uint dmPanningWidth;
            public uint dmPanningHeight;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
            public MEMORYSTATUSEX()
            {
                this.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool EnumDisplaySettingsW(string lpszDeviceName, int iModeNum, ref DEVMODEW lpDevMode);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int ChangeDisplaySettingsExW(string lpszDeviceName, ref DEVMODEW lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        public const int ENUM_CURRENT_SETTINGS = -1;
        public const uint DM_PELSWIDTH = 0x00080000;
        public const uint DM_PELSHEIGHT = 0x00100000;
        public const uint DM_DISPLAYFREQUENCY = 0x00400000;
        public const uint CDS_FULLSCREEN = 0x00000004;

        public static DEVMODEW GetCurrentDisplay()
        {
            DEVMODEW dm = new DEVMODEW();
            dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODEW));
            EnumDisplaySettingsW(null, ENUM_CURRENT_SETTINGS, ref dm);
            return dm;
        }

        public static bool FindDisplayMode(uint width, uint height, uint preferredHz, out DEVMODEW best)
        {
            best = new DEVMODEW();
            best.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODEW));
            DEVMODEW probe = new DEVMODEW();
            probe.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODEW));
            bool found = false;
            int idx = 0;
            while (EnumDisplaySettingsW(null, idx++, ref probe))
            {
                if (probe.dmPelsWidth == width && probe.dmPelsHeight == height && probe.dmBitsPerPel >= 32)
                {
                    if (!found ||
                        (probe.dmDisplayFrequency == preferredHz && best.dmDisplayFrequency != preferredHz) ||
                        (best.dmDisplayFrequency != preferredHz && probe.dmDisplayFrequency > best.dmDisplayFrequency))
                    {
                        best = probe;
                        found = true;
                    }
                }
            }
            return found;
        }

        public static bool ApplyDisplayMode(DEVMODEW mode)
        {
            mode.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY;
            return ChangeDisplaySettingsExW(null, ref mode, IntPtr.Zero, CDS_FULLSCREEN, IntPtr.Zero) == 0;
        }

        public static string GetCpuName()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("ProcessorNameString");
                        if (v != null) return v.ToString().Trim();
                    }
                }
            }
            catch { }
            return "x86-64 Processor (" + Environment.ProcessorCount + " Threads)";
        }

        public static string GetGpuSummary(out bool hasDualGpu)
        {
            hasDualGpu = false;
            List<string> gpus = new List<string>();
            string primary = "Direct3D 12 GPU";
            try
            {
                using (RegistryKey cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (cls != null)
                    {
                        foreach (string sub in cls.GetSubKeyNames())
                        {
                            if (sub.Length == 4 && char.IsDigit(sub[0]))
                            {
                                using (RegistryKey gk = cls.OpenSubKey(sub))
                                {
                                    if (gk != null)
                                    {
                                        object descObj = gk.GetValue("DriverDesc");
                                        object verObj = gk.GetValue("DriverVersion");
                                        if (descObj != null)
                                        {
                                            string desc = descObj.ToString().Trim();
                                            string ver = verObj != null ? verObj.ToString().Trim() : "";
                                            gpus.Add(desc + (ver.Length > 0 ? " (" + ver + ")" : ""));
                                            if (desc.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                desc.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0)
                                            {
                                                primary = desc + (ver.Length > 0 ? " • Driver " + FormatNvidiaVersion(ver) : "");
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            if (gpus.Count > 1) hasDualGpu = true;
            else if (gpus.Count == 1 && primary == "Direct3D 12 GPU") primary = gpus[0];
            return primary;
        }

        private static string FormatNvidiaVersion(string wddm)
        {
            string[] parts = wddm.Split('.');
            if (parts.Length == 4 && parts[2].Length >= 1 && parts[3].Length == 4)
            {
                string tail = parts[2].Substring(parts[2].Length - 1) + parts[3];
                if (tail.Length == 5)
                    return tail.Substring(0, 3) + "." + tail.Substring(3, 2);
            }
            return wddm;
        }

        public static bool IsHighPerfGpuPinned()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue(FrdPaths.CoreExe);
                        if (v != null && v.ToString().IndexOf("GpuPreference=2", StringComparison.OrdinalIgnoreCase) >= 0)
                            return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static bool PinHighPerfGpu()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences"))
                {
                    if (k != null)
                    {
                        k.SetValue(FrdPaths.CoreExe, "GpuPreference=2;", RegistryValueKind.String);
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static bool IsHagsEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("HwSchMode");
                        if (v != null && Convert.ToInt32(v) == 2) return true;
                    }
                }
            }
            catch { }
            return false;
        }
    }

    public class RuntimeComponentInfo
    {
        public string Id;
        public string Title;
        public string RelativeFile;
        public string ExpectedSha256;
        public string DownloadUrl;
        public string ArchiveEntry;

        public RuntimeComponentInfo(string id, string title, string relFile, string sha256, string url, string entry)
        {
            Id = id;
            Title = title;
            RelativeFile = relFile;
            ExpectedSha256 = sha256;
            DownloadUrl = url;
            ArchiveEntry = entry;
        }
    }

    public static class FrdRuntimes
    {
        public static readonly RuntimeComponentInfo[] Components = new RuntimeComponentInfo[]
        {
            new RuntimeComponentInfo(
                "D3D12",
                "Microsoft Direct3D 12 Agility SDK 1.620.2",
                @"D3D12\D3D12Core.dll",
                "70A6D47D335B4A15180544C01A35B84474522A369DC582D85FE057313A3AEAA0",
                "https://api.nuget.org/v3-flatcontainer/microsoft.direct3d.d3d12/1.620.2/microsoft.direct3d.d3d12.1.620.2.nupkg",
                "build/native/bin/x64/D3D12Core.dll"),
            new RuntimeComponentInfo(
                "DLSS",
                "NVIDIA DLSS Super Resolution 310.9.16",
                @"dlss\nvngx_dlss.dll",
                "D00B5B0AB29C3CA101B70C3A5ECB3A01B7EF33766A3383A28A18623083E6123E",
                "https://github.com/NVIDIA/DLSS/raw/9981c6350dc58c0ce21f024fd65e31e851c31689/lib/Windows_x86_64/rel/nvngx_dlss.dll",
                null),
            new RuntimeComponentInfo(
                "DLSSRR",
                "NVIDIA DLSS Ray Reconstruction 310.9.16",
                @"dlss\nvngx_dlssd.dll",
                "B49435AE346F227FEAFE7BBE937D88277EA0EE7323975EC06488F377FDB46CEE",
                "https://github.com/NVIDIA/DLSS/raw/9981c6350dc58c0ce21f024fd65e31e851c31689/lib/Windows_x86_64/rel/nvngx_dlssd.dll",
                null),
            new RuntimeComponentInfo(
                "LATEWARP",
                "NVIDIA Reflex 2 Frame Warp 310.7",
                @"dlss\nvngx_latewarp.dll",
                "4CD075C1602458F731480DB39C8C84965FB15C36E77C5ECC3304A6C199A893D2",
                "https://github.com/skuza-oss/vodka-runtimes/releases/download/latewarp-310.7/nvngx_latewarp.dll",
                null),
            new RuntimeComponentInfo(
                "STREAMLINE",
                "NVIDIA Streamline Frame Generation 2.14.16",
                @"streamline\sl.interposer.dll",
                "B1D7395AEBD7B9722841D64DCF7433680020B6A8E421F851C16D5BA0C2182EDF",
                "https://github.com/NVIDIA-RTX/Streamline/releases/download/v2.14.16/streamline-sdk-v2.14.16.zip",
                "bin/x64/sl.interposer.dll")
        };

        public static string ComputeSha256(string path)
        {
            using (FileStream fs = File.OpenRead(path))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(fs);
                return BitConverter.ToString(hash).Replace("-", "").ToUpperInvariant();
            }
        }

        public static bool IsComponentVerified(RuntimeComponentInfo c)
        {
            string full = Path.Combine(FrdPaths.EngineRoot, c.RelativeFile);
            if (!File.Exists(full)) return false;
            try
            {
                return string.Equals(ComputeSha256(full), c.ExpectedSha256, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static bool AllCoreRuntimesVerified()
        {
            for (int i = 0; i < Components.Length; i++)
            {
                if (!IsComponentVerified(Components[i])) return false;
            }
            return true;
        }

        public static void RepairMissingRuntimes(Action<string> log)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            foreach (RuntimeComponentInfo c in Components)
            {
                if (IsComponentVerified(c))
                {
                    log("[✔] المكتبة موثقة وسليمة: " + c.Title);
                    continue;
                }
                log("[↓] جاري تحميل وتوثيق: " + c.Title + " ...");
                string targetPath = Path.Combine(FrdPaths.EngineRoot, c.RelativeFile);
                Directory.CreateDirectory(Path.GetDirectoryName(targetPath));
                string tempFile = Path.Combine(Path.GetTempPath(), "frd-rt-" + Guid.NewGuid().ToString("N"));
                try
                {
                    using (WebClient wc = new WebClient())
                    {
                        wc.DownloadFile(c.DownloadUrl, tempFile);
                    }
                    if (c.ArchiveEntry != null)
                    {
                        using (ZipArchive zip = ZipFile.OpenRead(tempFile))
                        {
                            if (c.Id == "STREAMLINE")
                            {
                                string[] slFiles = new string[] {
                                    "sl.interposer.dll", "sl.common.dll", "sl.dlss_g.dll",
                                    "sl.reflex.dll", "sl.pcl.dll", "nvngx_dlssg.dll"
                                };
                                foreach (string sf in slFiles)
                                {
                                    ZipArchiveEntry entry = zip.GetEntry("bin/x64/" + sf);
                                    if (entry != null)
                                    {
                                        string dst = Path.Combine(FrdPaths.EngineRoot, "streamline", sf);
                                        entry.ExtractToFile(dst, true);
                                    }
                                }
                            }
                            else
                            {
                                ZipArchiveEntry entry = zip.GetEntry(c.ArchiveEntry);
                                if (entry == null) throw new InvalidOperationException("Archive entry missing: " + c.ArchiveEntry);
                                entry.ExtractToFile(targetPath, true);
                            }
                        }
                    }
                    else
                    {
                        if (File.Exists(targetPath)) File.Delete(targetPath);
                        File.Move(tempFile, targetPath);
                    }

                    if (!IsComponentVerified(c))
                        throw new InvalidOperationException("فشل التحقق من بصمة SHA-256 للمكتبة: " + c.Title);

                    log("[✔] تم تثبيت وتوثيق: " + c.Title);
                }
                finally
                {
                    if (File.Exists(tempFile)) { try { File.Delete(tempFile); } catch { } }
                }
            }
        }
    }

    public static class FrdReEngine
    {
        public static string AnalyzeFile(string filePath, Action<string> log)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("======================================================================");
            sb.AppendLine("  FRD REVERSE-ENGINEERING & BINARY DECODER STUDIO — v1.0");
            sb.AppendLine("======================================================================");
            sb.AppendLine("الهدف     : " + filePath);
            FileInfo fi = new FileInfo(filePath);
            sb.AppendLine("الحجم     : " + fi.Length.ToString("N0") + " بايت");
            string sha256 = FrdRuntimes.ComputeSha256(filePath);
            sb.AppendLine("SHA-256   : " + sha256);

            string ext = fi.Extension.ToLowerInvariant();
            if (ext == ".dxil" || ext == ".sgd5" || ext == ".bin")
            {
                sb.AppendLine("\n--- فحص وفك حاوية المظللات (FRD Shader Container Unpacker) ---");
                sb.AppendLine(RunCoreCapture("shader-info \"" + filePath + "\""));
                return SaveReport("Shader", fi.Name, sb.ToString(), log);
            }

            byte[] bytes = File.ReadAllBytes(filePath);
            if (bytes.Length > 0x100 && bytes[0] == 0x4D && bytes[1] == 0x5A)
            {
                int peOff = BitConverter.ToInt32(bytes, 0x3C);
                if (peOff > 0 && peOff + 24 < bytes.Length)
                {
                    ushort machine = BitConverter.ToUInt16(bytes, peOff + 4);
                    ushort numSec = BitConverter.ToUInt16(bytes, peOff + 6);
                    uint ts = BitConverter.ToUInt32(bytes, peOff + 8);
                    ushort optSize = BitConverter.ToUInt16(bytes, peOff + 20);
                    int optOff = peOff + 24;
                    ushort magic = BitConverter.ToUInt16(bytes, optOff);
                    int pdataFuncs = 0;
                    if (magic == 0x20B && optOff + 144 <= bytes.Length)
                    {
                        uint excSize = BitConverter.ToUInt32(bytes, optOff + 112 + 24 + 4);
                        pdataFuncs = (int)(excSize / 12);
                    }
                    DateTime compileUtc = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(ts);
                    sb.AppendLine(string.Format("المعمارية : 0x{0:X4}  |  تاريخ البناء: {1:yyyy-MM-dd HH:mm:ss} UTC", machine, compileUtc));
                    sb.AppendLine("دوال x64  : " + pdataFuncs.ToString("N0") + " دالة مكتشفة في جدول .pdata");
                    sb.AppendLine("\n--- تحليل الأقسام وإنتروبيا التشفير/الضغط (Shannon Entropy) ---");
                    sb.AppendLine(string.Format("{0,-10} {1,-12} {2,12} {3,12} {4,-10} {5,8}  {6}",
                        "Section", "RVA", "VirtSize", "RawSize", "Perm", "Entropy", "Assessment"));
                    sb.AppendLine(new string('-', 82));

                    int secTable = optOff + optSize;
                    int clzero = 0, rdpru = 0, monitorx = 0, mwaitx = 0, clwb = 0;

                    for (int s = 0; s < numSec; s++)
                    {
                        int off = secTable + (s * 40);
                        if (off + 40 > bytes.Length) break;
                        string name = Encoding.ASCII.GetString(bytes, off, 8).TrimEnd('\0');
                        uint vSize = BitConverter.ToUInt32(bytes, off + 8);
                        uint rva = BitConverter.ToUInt32(bytes, off + 12);
                        uint rawSize = BitConverter.ToUInt32(bytes, off + 16);
                        uint rawPtr = BitConverter.ToUInt32(bytes, off + 20);
                        uint chars = BitConverter.ToUInt32(bytes, off + 36);

                        bool isExec = (chars & 0x20000000) != 0;
                        bool isRead = (chars & 0x40000000) != 0;
                        bool isWrite = (chars & 0x80000000) != 0;
                        string perm = (isRead ? "R" : "-") + (isWrite ? "W" : "-") + (isExec ? "X" : "-") + ((isExec && isWrite) ? "!" : "");

                        double ent = ComputeEntropy(bytes, (int)rawPtr, (int)rawSize);
                        string state = ent >= 7.20 ? "Packed/Encrypted" : (ent >= 6.0 ? "Native Code/Dense" : "Standard Data");
                        sb.AppendLine(string.Format("{0,-10} 0x{1:X8}   {2,12:N0} {3,12:N0} {4,-10} {5,8:F2}  {6}",
                            name, rva, vSize, rawSize, perm, ent, state));

                        if (isExec && rawSize >= 4 && rawPtr + rawSize <= bytes.Length)
                        {
                            int end = (int)(rawPtr + rawSize - 3);
                            for (int k = (int)rawPtr; k <= end; k++)
                            {
                                if (bytes[k] == 0x0F && bytes[k + 1] == 0x01)
                                {
                                    byte op = bytes[k + 2];
                                    if (op == 0xFC) clzero++;
                                    else if (op == 0xFD) rdpru++;
                                    else if (op == 0xFA) monitorx++;
                                    else if (op == 0xFB) mwaitx++;
                                }
                                else if (bytes[k] == 0x66 && bytes[k + 1] == 0x0F && bytes[k + 2] == 0xAE && k + 3 < rawPtr + rawSize)
                                {
                                    if (((bytes[k + 3] >> 3) & 7) == 6) clwb++;
                                }
                            }
                        }
                    }

                    sb.AppendLine("\n--- مسح تعليمات معالج الكونسول Zen 2 الخاصة ---");
                    sb.AppendLine(string.Format("clzero={0}  |  clwb={1}  |  rdpru={2}  |  monitorx={3}  |  mwaitx={4}",
                        clzero, clwb, rdpru, monitorx, mwaitx));
                }
            }

            sb.AppendLine("\n--- تفاصيل الاستيراد والتصدير والرموز (FRD-Core Binary Inspect) ---");
            sb.AppendLine(RunCoreCapture("inspect \"" + filePath + "\""));
            return SaveReport("Inspect", fi.Name, sb.ToString(), log);
        }

        public static string AnalyzeFolderCensus(string folderPath, Action<string> log)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("======================================================================");
            sb.AppendLine("  FRD IMPORT COVERAGE CENSUS — فحص تغطية دوال النظام للمجلد");
            sb.AppendLine("======================================================================");
            sb.AppendLine("المجلد : " + folderPath);
            sb.AppendLine();
            sb.AppendLine(RunCoreCapture("census \"" + folderPath + "\" --missing"));
            return SaveReport("Census", Path.GetFileName(folderPath.TrimEnd('\\', '/')), sb.ToString(), log);
        }

        private static string SaveReport(string kind, string targetName, string content, Action<string> log)
        {
            FrdPaths.EnsureDirectories();
            string clean = SanitizeLog(content);
            string safe = "";
            foreach (char c in targetName)
            {
                safe += (char.IsLetterOrDigit(c) || c == '.' || c == '-') ? c : '_';
            }
            string reportFile = Path.Combine(FrdPaths.ReportsDir, string.Format("FRD-{0}-{1}-{2:yyyyMMdd-HHmmss}.txt", kind, safe, DateTime.Now));
            File.WriteAllText(reportFile, clean, new UTF8Encoding(false));
            if (log != null) log("[✔] تم حفظ تقرير الهندسة العكسية: " + reportFile);
            return clean;
        }

        public static string SanitizeLog(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            return raw
                .Replace("INFO vodka: vodka build", "INFO frd-core: FRD Engine runtime")
                .Replace("VODKA-BUILD-ID:", "FRD-CORE-ID:")
                .Replace("vodka.exe", "FRD-Core.exe");
        }

        private static string RunCoreCapture(string args)
        {
            if (!File.Exists(FrdPaths.CoreExe)) return "FRD-Core.exe غير موجود في Engine\\";
            ProcessStartInfo psi = new ProcessStartInfo(FrdPaths.CoreExe, args);
            psi.WorkingDirectory = FrdPaths.EngineRoot;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;

            using (Process p = Process.Start(psi))
            {
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                p.WaitForExit();
                return SanitizeLog((stdout + "\r\n" + stderr).Trim());
            }
        }

        private static double ComputeEntropy(byte[] data, int offset, int length)
        {
            if (length <= 0 || offset < 0 || offset + length > data.Length) return 0.0;
            long[] counts = new long[256];
            int step = Math.Max(1, length / 524288);
            long sampled = 0;
            for (int i = offset; i < offset + length; i += step)
            {
                counts[data[i]]++;
                sampled++;
            }
            double ent = 0.0;
            for (int b = 0; b < 256; b++)
            {
                if (counts[b] > 0)
                {
                    double p = (double)counts[b] / (double)sampled;
                    ent -= p * (Math.Log(p) / Math.Log(2.0));
                }
            }
            return ent;
        }
    }
}
