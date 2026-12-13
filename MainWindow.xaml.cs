using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;
using LibreHardwareMonitor.Hardware;

namespace FPS160Tuner;

public partial class MainWindow : Window
{
    // ---------- state ----------
    readonly string _backupRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "STS Tuner", "Backups");
    string BaselineDir => Path.Combine(_backupRoot, "Baseline_Original");

    bool _busy;
    bool _presetReady;
    bool _safetyLocked = true;
    int _estimatedWatts;
    int _recommendedPsu;
    int _refreshHz = 240;
    readonly HashSet<string> _selectedGames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Valorant", "Counter-Strike 2", "Fortnite", "Apex Legends", "Call of Duty: Warzone", "Roblox"
    };

    sealed class GameDef
    {
        public required string Name;
        public required string Sub;
        public required string Settings;
        public required string Category;
        public bool Heavy;
    }

    static readonly List<string> CategoryOrder = new()
    {
        "Tactical FPS",
        "Hero & Arena FPS",
        "Battle Royale & Extraction",
        "Survival & Sandbox",
        "Sports & Racing",
        "Fighters",
        "MOBA, MMO & Strategy",
        "Co-op & Casual"
    };

    static readonly List<GameDef> GameDefs = new()
    {
        new() { Name = "Valorant", Sub = "VCT Champions Tour", Category = "Tactical FPS", Heavy = false, Settings =
            "Display: Fullscreen, V-Sync OFF, FPS limit OFF or 300\nGraphics: everything LOW, Shadows OFF\nAnti-Aliasing: MSAA 2x or None  ·  Improve Clarity ON\nMultithreaded Rendering ON  ·  Raw Input ON" },
        new() { Name = "Counter-Strike 2", Sub = "Perfect World / Premier", Category = "Tactical FPS", Heavy = false, Settings =
            "Everything LOW / Disabled. Shadows: Low. Models/Textures: Low\nEffects & Shaders: Low  ·  FSR: OFF (native is faster when CPU-bound)\nMulticore Rendering ON  ·  V-Sync OFF\nDips in smokes? Drop render res to 1728x1080 — pros do." },
        new() { Name = "Fortnite", Sub = "FNCS / World Cup", Category = "Battle Royale & Extraction", Heavy = false, Settings =
            "Video: Performance Mode (Alpha) — lightest on GPU and PSU\nResolution 100% (lower to 90% only if needed), V-Sync OFF\nView Distance: Far/Epic (competitive standard), rest lowest" },
        new() { Name = "Apex Legends", Sub = "ALGS Championship", Category = "Battle Royale & Extraction", Heavy = true, Settings =
            "Fullscreen, 1440p, V-Sync OFF, FOV 104–110\nTexture Streaming: LOW  ·  Shadows: LOW/OFF  ·  Ambient Occlusion OFF\nAnti-Aliasing: LOW (or OFF)  ·  Effects/Model Detail: LOW\nLaunch option: +fps_max {CAP_H}" },
        new() { Name = "Call of Duty: Warzone", Sub = "Black Ops 6 / CDL", Category = "Battle Royale & Extraction", Heavy = true, Settings =
            "Fullscreen Exclusive, V-Sync OFF (both)\nCompetitive/Basic preset, Textures LOW, Shadows OFF/LOW\nOn-Demand Texture Streaming OFF (big stutter source)\nFSR 3.0 QUALITY only if native dips under target · VRAM target 60%\nCache Spot/Pool ON" },
        new() { Name = "Roblox", Sub = "Sandbox Platform", Category = "Survival & Sandbox", Heavy = false, Settings =
            "Graphics Manual → lowest bars. Turn off player micro-profiler.\n⚠️ HONEST LIMIT: the stock Roblox client hard-caps at 60 FPS.\nNo Windows/AMD tweak breaks that cap. Third-party unlockers exist\nbut are unofficial (account/security risk) — not recommended." },
        new() { Name = "DayZ", Sub = "Survival Shooter", Category = "Survival & Sandbox", Heavy = true, Settings =
            "Video: Fullscreen, V-Sync OFF, FOV 90–100\nTerrain/Objects/View Distance: LOW (1000–1500m), Shadows OFF/LOW\nTextures LOW · Anti-Aliasing OFF/LOW · Post-Processing OFF\nCities hurt FPS most — if you dip, drop Objects to LOW first.\nFPS cap: {CAP_H}" },
        new() { Name = "Rob Run", Sub = "Runner Game", Category = "Survival & Sandbox", Heavy = false, Settings =
            "Fullscreen (or borderless), V-Sync OFF, graphics LOWEST preset\nFPS: highest/unlimited in settings\nNote: if your Rob Run is a Roblox experience, the Roblox\n60 FPS client cap applies — no PC tweak can break it." },
        new() { Name = "Overwatch 2", Sub = "OWCS Championship", Category = "Hero & Arena FPS", Heavy = false, Settings =
            "Render scale 100%, LOW preset, Dynamic Reflections OFF\nEffects/Detail LOW, V-Sync OFF, NVIDIA/AMD reflex equivalent: Anti-Lag ON\nFPS limit: {CAP_E}" },
        new() { Name = "Rocket League", Sub = "RLCS World Championship", Category = "Sports & Racing", Heavy = false, Settings =
            "Quality: Performance, V-Sync OFF, Motion Blur OFF\nEffects: LOW  ·  FPS limit in settings: {CAP_E} or unlimited" },
        new() { Name = "Rainbow Six Siege X", Sub = "Six Invitational", Category = "Tactical FPS", Heavy = false, Settings =
            "LOW preset, Texture Filtering: Anisotropic 16x (cheap, clearer)\nShadows/V effects LOW or OFF, V-Sync OFF, Render Scale 100%\nFPS limit: {CAP_E}" },
        new() { Name = "PUBG", Sub = "PGC Championship", Category = "Battle Royale & Extraction", Heavy = true, Settings =
            "LOW everything, View Distance LOW/Medium, Anti-Aliasing LOW\nV-Sync OFF, Motion Blur OFF, FSR Quality if you need the headroom\nFPS limit: {CAP_H}" },
        new() { Name = "League of Legends", Sub = "Worlds Championship", Category = "MOBA, MMO & Strategy", Heavy = false, Settings =
            "Effect/Shadow quality LOW, V-Sync OFF, Fullscreen, 240Hz picks itself\nA 5700X/7800XT-class PC does 300+ FPS here without trying" },
        new() { Name = "Minecraft", Sub = "Sandbox / Speedrunning", Category = "Survival & Sandbox", Heavy = false, Settings =
            "Graphics: Fast, Smooth Lighting OFF, Particles: Decreased\nRender Distance 8–10 chunks, V-Sync OFF\n(Sodium/Iris modpacks help most on low-end PCs)" },
        new() { Name = "GTA V Enhanced / FiveM", Sub = "Online / RP Servers", Category = "Survival & Sandbox", Heavy = true, Settings =
            "Normal graphics preset, MSAA OFF, FXAA ON, V-Sync OFF\nTexture: Normal/High by VRAM, Shadows: Normal\nFPS limit: {CAP_H} (FiveM servers vary a lot)" },
        new() { Name = "Warframe", Sub = "Co-op Shooter", Category = "Co-op & Casual", Heavy = false, Settings =
            "LOW/Medium preset, Dynamic Resolution OFF at 100%, V-Sync OFF\nParticles/Effects LOW, GPU Particle Cap LOW\nFPS limit: {CAP_E}" },
        new() { Name = "Dota 2", Sub = "The International", Category = "MOBA, MMO & Strategy", Heavy = false, Settings =
            "Display: Fullscreen Exclusive, V-Sync OFF, Refresh 240Hz\nSettings preset: Fastest browse / Effects LOW, Shadows LOW\nTextures: LOW · Anti-Aliasing OFF · Ambient Occlusion OFF\nFPS cap: {CAP_E}" },
        new() { Name = "Halo Infinite", Sub = "HCS Championship", Category = "Hero & Arena FPS", Heavy = true, Settings =
            "Basic preset baseline, then: Shadows LOW, Effects LOW\nResolution Scale 100% (FSR Quality only if under target)\nV-Sync OFF · Motion Blur OFF · FPS limit: {CAP_H}\nMin FPS setting: {CAP_H} (stops spike dips in ranked)" },
        new() { Name = "Street Fighter 6", Sub = "Capcom Cup / EVO", Category = "Fighters", Heavy = false, Settings =
            "Graphics: Performance-priority preset, Shadows/Water LOW\nV-Sync OFF, Blur OFF, Crowd LOW\n180–240Hz feels best for fighting games — keep render scale at 100% if you can" },
        new() { Name = "Tekken 8", Sub = "Tekken World Tour", Category = "Fighters", Heavy = false, Settings =
            "Graphics preset: LOW, Resolution Scaling 100% (FSR/Balanced only if needed)\nShadows OFF/LOW · Ray Tracing OFF · Motion Blur OFF · V-Sync OFF\nFPS limit: {CAP_E}" },
        new() { Name = "EA Sports FC 26", Sub = "FC Pro World Championship", Category = "Sports & Racing", Heavy = false, Settings =
            "Preset: LOW/Custom — Render Quality: Low, Shadows: Low\nV-Sync OFF, FPS limit: {CAP_E} in menus\nNote: online matches lock gameplay FPS by design — that's normal" },
        new() { Name = "World of Warcraft", Sub = "Arena World Championship", Category = "MOBA, MMO & Strategy", Heavy = true, Settings =
            "Graphics preset 2–3 for arenas/raids (preset 7+ is for screenshots)\nShadows LOW · View/Liquid Distance LOW · Spell Density: Low/Medium\nV-Sync OFF · FPS cap: {CAP_H}\nInstanced PvP is CPU-heavy — that's where render scale helps most" },
        new() { Name = "Teamfight Tactics", Sub = "World Championship", Category = "MOBA, MMO & Strategy", Heavy = false, Settings =
            "Effects LOW, V-Sync OFF, Borderless or Fullscreen\nVery light on hardware — a 7800XT-class PC won't break a sweat" },
        new() { Name = "Marvel Rivals", Sub = "Ignite Championship", Category = "Hero & Arena FPS", Heavy = false, Settings =
            "Preset: Performance / Custom LOW — Shadows OFF, Effects LOW\nDisplay: Fullscreen, V-Sync OFF, FPS limit: {CAP_E}\nSuper Sample / DLSS/FSR: Quality only if under target at 100% render" },
        new() { Name = "Delta Force", Sub = "Global Warfare League", Category = "Tactical FPS", Heavy = false, Settings =
            "Graphics: Competitive preset, Shadows LOW, Vegetation LOW\nV-Sync OFF · Anti-Aliasing OFF/LOW · FSR Quality if needed\nFPS limit: {CAP_E}" },
        new() { Name = "THE FINALS", Sub = "Ranked Seasons", Category = "Hero & Arena FPS", Heavy = true, Settings =
            "Preset: LOW baseline, Textures LOW, Effects LOW, Shadows LOW\nV-Sync OFF · Motion Blur OFF · FPS limit: {CAP_H}\nDestruction-heavy maps dip hardest — watch Effects first" },
        new() { Name = "ARC Raiders", Sub = "Extraction Shooter", Category = "Battle Royale & Extraction", Heavy = true, Settings =
            "Preset: LOW, View Distance LOW/Medium, Shadows OFF\nV-Sync OFF · Motion Blur OFF · FPS limit: {CAP_H}\nLoot/spectate clarity > eye candy — low is the competitive baseline" },
        new() { Name = "Battlefield 6", Sub = "Ranked / Portal", Category = "Hero & Arena FPS", Heavy = true, Settings =
            "Graphics preset: LOW/Custom, Terrain/Undergrowth LOW\nV-Sync OFF, Motion Blur OFF, FSR Quality if under target\nFPS limit: {CAP_H} (big maps = heaviest moments)" },
        new() { Name = "Monster Hunter Wilds", Sub = "Co-op Hunts", Category = "Co-op & Casual", Heavy = true, Settings =
            "Graphics preset: LOW/Medium, Hair/Contact Shadows LOW\nFrame generation OFF for ranked-style latency, V-Sync OFF\nFPS limit: {CAP_H}\nDense fights dip — Resolution Scaling 90% is the first lever" },
        new() { Name = "Borderlands 4", Sub = "Co-op Looter Shooter", Category = "Co-op & Casual", Heavy = true, Settings =
            "Preset: LOW, Shadows LOW, Volumetric Fog LOW/OFF\nV-Sync OFF, Motion Blur OFF, FPS limit: {CAP_H}" },
        new() { Name = "R.E.P.O.", Sub = "Co-op Horror", Category = "Co-op & Casual", Heavy = false, Settings =
            "Graphics: LOW, V-Sync OFF, FPS unlimited\nPhysics-heavy moments are CPU spikes — a modern 6+ core handles it" },
        new() { Name = "Grow a Garden", Sub = "Roblox Experience", Category = "Survival & Sandbox", Heavy = false, Settings =
            "Roblox client: Graphics Manual → lowest bars\nMaximize window, V-Sync via client settings\n⚠️ Roblox client hard-caps at 60 FPS — no PC tweak breaks that" },
    };

    sealed class ApplyOptions
    {
        public bool Power, Hags, GameMode, Mmcss, Latency, Visual, Mouse, Services, Telemetry, Extreme;
        public bool Widgets, GameBar, BackgroundApps, FastStartup;
        public bool Fso, Nagle, SearchIndex, Mpo;
        public List<string> StartupNames = new();
    }

    // ---------- snapshot models ----------
    public class RegSnap
    {
        public string Hive { get; set; } = "";
        public string Path { get; set; } = "";
        public string Name { get; set; } = "";
        public bool Exists { get; set; }
        public string Kind { get; set; } = "";
        public string? Value { get; set; }
    }

    public class SvcSnap
    {
        public string Name { get; set; } = "";
        public int? Start { get; set; }
    }

    public class SnapshotData
    {
        public string Label { get; set; } = "";
        public string Kind { get; set; } = "";
        public DateTime Created { get; set; }
        public string Profile { get; set; } = "";
        public List<RegSnap> Registry { get; set; } = new();
        public List<SvcSnap> Services { get; set; } = new();
        public int? PerfEppAc { get; set; }
    }

    sealed record ManagedEntry(string Hive, string Path, string Name);

    static readonly List<string> StartupManagedApps = new()
    {
        "Steam", "Discord", "RiotClient", "EpicGamesLauncher", "Battle.net",
        "Spotify", "com.blitz.app", "RobloxPlayerBeta", "NZXT.CAM"
    };
    static readonly List<ManagedEntry> Managed = BuildManagedList();
    static readonly List<string> ManagedServices = new() { "SysMain", "dmwappushservice", "WSearch" };

    static List<ManagedEntry> BuildManagedList()
    {
        var l = new List<ManagedEntry>();
        void Add(string hive, string path, params string[] names)
        {
            foreach (var n in names) l.Add(new ManagedEntry(hive, path, n));
        }
        Add("LM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode");
        Add("CU", @"Software\Microsoft\GameBar", "AllowAutoGameMode", "AutoGameModeEnabled", "UseNexusForGameBarEnabled", "GamepadNexusChordEnabled");
        Add("CU", @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserModeAccessAllowed");
        Add("LM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled");
        Add("CU", @"System\GameConfigStore", "GameDVR_Enabled", "GameDVR_FSEBehaviorMode", "GameDVR_HonorUserFSEBehaviorMode");
        Add("CU", @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled");
        Add("LM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness", "NetworkThrottlingIndex");
        Add("LM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Priority", "GPU Priority", "Scheduling Category");
        Add("LM", @"SYSTEM\CurrentControlSet\Control\Power", "PowerThrottlingOff");
        Add("LM", @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests");
        Add("LM", @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation");
        Add("CU", @"Control Panel\Keyboard", "KeyRepeatDelay", "KeyRepeatRate");
        Add("LM", @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode");
        Add("CU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled");
        Add("LM", @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode");
        Add("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting");
        Add("CU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency");
        Add("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", "TaskbarDa", "TaskbarMn");
        Add("CU", @"Control Panel\Desktop", "UserPreferencesMask", "MenuShowDelay", "DragFullWindows");
        Add("CU", @"Control Panel\Mouse", "MouseSpeed", "MouseThreshold1", "MouseThreshold2");
        Add("LM", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry");
        Add("CU", @"Software\Microsoft\AdvertisingInfo", "Enabled");
        Add("CU", @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled");
        Add("CU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
            "SilentInstalledAppsEnabled", "PreInstalledAppsEnabled", "OemPreInstalledAppsEnabled",
            "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled",
            "SubscribedContent-338393Enabled", "SubscribedContent-310093Enabled");
        Add("LM", @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", "PublishUserActivities", "UploadUserActivities");
        Add("LM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot");
        Add("CU", @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot");
        foreach (var app in StartupManagedApps)
            l.Add(new ManagedEntry("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", app));
        return l;
    }

    public MainWindow()
    {
        InitializeComponent();
    }

    // ================= system monitor (sensors + render FPS) =================
    Computer? _computer;
    System.Windows.Threading.DispatcherTimer? _sensorTimer;
    int _renderFrames;
    DateTime _renderFpsStart = DateTime.Now;
    bool _cpuTitleSet;
    bool _gpuTitleSet;

    // CPU sensor fallbacks (when LHM SMU/MSR reads unavailable):
    IntPtr _pdhQuery;
    IntPtr _pdhCounter;
    bool _pdhReady;
    int _baseClockMhz;
    float? _mbTempC;
    bool _hvciEnabled;

    [System.Runtime.InteropServices.DllImport("pdh.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int PdhOpenQueryW(string? dataSource, IntPtr reserved, out IntPtr query);
    [System.Runtime.InteropServices.DllImport("pdh.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int PdhAddEnglishCounterW(IntPtr query, string path, IntPtr reserved, out IntPtr counter);
    [System.Runtime.InteropServices.DllImport("pdh.dll")]
    static extern int PdhCollectQueryData(IntPtr query);
    [System.Runtime.InteropServices.DllImport("pdh.dll")]
    static extern int PdhGetFormattedCounterValue(IntPtr counter, uint format, out ulong type, out PdhFmtVal value);
    [System.Runtime.InteropServices.DllImport("pdh.dll")]
    static extern int PdhCloseQuery(IntPtr query);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit, Size = 16)]
    struct PdhFmtVal
    {
        [System.Runtime.InteropServices.FieldOffset(0)] public int CStatus;
        [System.Runtime.InteropServices.FieldOffset(8)] public double DoubleValue;
    }

    float? GetFallbackClockMHz()
    {
        if (!_pdhReady || _baseClockMhz <= 0) return null;
        try
        {
            if (PdhCollectQueryData(_pdhQuery) != 0) return null;
            int err = PdhGetFormattedCounterValue(_pdhCounter, 0x200, out ulong _, out PdhFmtVal val);
            if (err != 0 || val.CStatus != 0 || val.DoubleValue <= 0) return null;
            return (float)(_baseClockMhz * val.DoubleValue / 100.0);
        }
        catch { return null; }
    }

    void StartSensorSystems()
    {
        _sensorTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _sensorTimer.Tick += (s, e) => { if (PageSystem.Visibility == Visibility.Visible) UpdateSensors(); };
        _sensorTimer.Start();
        CompositionTarget.Rendering += OnRenderFrame;
        _ = InitSensorsAsync();
    }

    void OnRenderFrame(object? sender, EventArgs e) => _renderFrames++;

    void InitCpuFallbacks()
    {
        // Is Windows Memory Integrity (HVCI) on? It blocks sensor kernel drivers.
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity");
            if (key?.GetValue("Enabled") is int hvci) _hvciEnabled = hvci != 0;
        }
        catch { }

        try
        {
            using var searcher = new System.Management.ManagementObjectSearcher("SELECT MaxClockSpeed FROM Win32_Processor");
            foreach (System.Management.ManagementBaseObject mo in searcher.Get())
            {
                _baseClockMhz = Convert.ToInt32(mo["MaxClockSpeed"]);
                break;
            }
        }
        catch { }

        // Note: no WMI ACPI-thermal-zone fallback — on desktops that reports ambient/chipset
        // zones (e.g. 17 °C), not CPU die temperature, which would be misleading.

        try
        {
            if (PdhOpenQueryW(null, IntPtr.Zero, out _pdhQuery) == 0 &&
                PdhAddEnglishCounterW(_pdhQuery, @"\Processor Information(_Total)\% Processor Performance", IntPtr.Zero, out _pdhCounter) == 0)
            {
                PdhCollectQueryData(_pdhQuery);
                _pdhReady = true;
            }
        }
        catch { }
    }

    async Task InitSensorsAsync()
    {
        try
        {
            await Task.Run(() =>
            {
                _computer = new Computer
                {
                    IsCpuEnabled = true,
                    IsGpuEnabled = true,
                    IsMemoryEnabled = true,
                    IsMotherboardEnabled = true,
                    IsControllerEnabled = false,
                    IsNetworkEnabled = false,
                    IsStorageEnabled = false
                };
                _computer.Open();
                InitCpuFallbacks();
            });
            TxtMonitorStatus.Text = L("● Live (updates every 1s)", "● Live (aktualisiert jede 1s)", "● Live (обновление каждую 1с)");
            TxtMonitorStatus.Foreground = new SolidColorBrush(Color.FromRgb(0x2B, 0xD5, 0x76));
            UpdateSensors();
        }
        catch (Exception ex)
        {
            TxtMonitorStatus.Text = L("Sensors unavailable (driver blocked?) — use your driver overlay for temps.",
                "Sensoren nicht verfügbar (Treiber blockiert?) — nutze das Treiber-Overlay für Temps.",
                "Датчики недоступны (драйвер заблокирован?) — смотри температуры через оверлей драйвера.");
            Log($"Sensor init failed: {ex.Message}");
        }
    }

    static float? SensorVal(IHardware hw, SensorType type, params string[] nameParts)
    {
        foreach (var s in hw.Sensors)
        {
            if (s.SensorType != type) continue;
            if (nameParts.Length == 0) return s.Value;
            foreach (var p in nameParts)
            {
                if (s.Name.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0) return s.Value;
            }
        }
        return null;
    }

    // 0 means "sensor present but no reading" (e.g. Zen SMU on some boards) — show —, not a fake 0.
    static string FmtTemp(float? v) => v.HasValue && v.Value > 0 ? $"{v.Value:0} °C" : "—";
    static string FmtPct(float? v) => v.HasValue ? $"{v.Value:0}%" : "—";
    static string FmtW(float? v) => v.HasValue && v.Value > 0 ? $"{v.Value:0} W" : "—";
    static string FmtClock(float? v) => !v.HasValue || v.Value <= 0 ? "—" : v.Value >= 1000 ? $"{v.Value / 1000.0:0.00} GHz" : $"{v.Value:0} MHz";

    void UpdateSensors()
    {
        if (_computer == null) return;
        try
        {
            bool cpuTempOk = false;
            foreach (var hw in _computer.Hardware)
            {
                hw.Update();
                if (hw.HardwareType == HardwareType.Cpu)
                {
                    if (!_cpuTitleSet) { CpuCardTitle.Text = hw.Name; _cpuTitleSet = true; }
                    var tempLhm = SensorVal(hw, SensorType.Temperature, "Package") ?? SensorVal(hw, SensorType.Temperature, "Tctl") ?? SensorVal(hw, SensorType.Temperature);
                    float? shownTemp = tempLhm.HasValue && tempLhm.Value > 0 ? tempLhm : _mbTempC;
                    cpuTempOk = shownTemp.HasValue && shownTemp.Value > 0;
                    CpuTempVal.Text = FmtTemp(shownTemp);
                    if (shownTemp.HasValue && shownTemp.Value > 0) CpuTempBar.Value = Math.Min(110, shownTemp.Value);
                    var loadV = SensorVal(hw, SensorType.Load, "CPU Total") ?? SensorVal(hw, SensorType.Load);
                    CpuLoadVal.Text = FmtPct(loadV);
                    var clockLhm = SensorVal(hw, SensorType.Clock);
                    float? shownClock = clockLhm.HasValue && clockLhm.Value > 0 ? clockLhm : GetFallbackClockMHz();
                    CpuClockVal.Text = FmtClock(shownClock);
                    var powerLhm = SensorVal(hw, SensorType.Power, "Package") ?? SensorVal(hw, SensorType.Power);
                    if (powerLhm.HasValue && powerLhm.Value > 0)
                    {
                        CpuPowerVal.Text = FmtW(powerLhm);
                    }
                    else if (loadV.HasValue)
                    {
                        // No readable package-power sensor (SMU/MSR driver blocked):
                        // estimate from load x CPU TDP class. Marked with ~, never presented as measured.
                        double tdpEst = EstimateCpuWatts(ComboText(CpuCombo));
                        double est = 8 + (loadV.Value / 100.0) * (tdpEst * 0.95);
                        CpuPowerVal.Text = $"~{est:0} W";
                    }
                    else
                    {
                        CpuPowerVal.Text = "—";
                    }
                }
                else if (hw.HardwareType == HardwareType.GpuAmd || hw.HardwareType == HardwareType.GpuNvidia || hw.HardwareType == HardwareType.GpuIntel)
                {
                    if (!_gpuTitleSet) { GpuCardTitle.Text = hw.Name; _gpuTitleSet = true; }
                    var coreTemp = SensorVal(hw, SensorType.Temperature, "GPU Core") ?? SensorVal(hw, SensorType.Temperature);
                    var hot = SensorVal(hw, SensorType.Temperature, "Hot Spot", "Hotspot");
                    GpuTempVal.Text = FmtTemp(coreTemp);
                    if (coreTemp.HasValue) GpuTempBar.Value = Math.Min(110, coreTemp.Value);
                    GpuHotspotVal.Text = FmtTemp(hot);
                    GpuLoadVal.Text = FmtPct(SensorVal(hw, SensorType.Load, "GPU Core") ?? SensorVal(hw, SensorType.Load));
                    GpuClockVal.Text = FmtClock(SensorVal(hw, SensorType.Clock, "GPU Core") ?? SensorVal(hw, SensorType.Clock));
                    var vramUsedMb = SensorVal(hw, SensorType.SmallData, "GPU Memory Used");
                    var vramTotalMb = SensorVal(hw, SensorType.SmallData, "GPU Memory Total");
                    GpuVramVal.Text = vramUsedMb.HasValue
                        ? $"{vramUsedMb.Value / 1024.0:0.0} GB" + (vramTotalMb.HasValue ? $" / {vramTotalMb.Value / 1024.0:0} GB" : "")
                        : "—";
                    GpuPowerVal.Text = FmtW(SensorVal(hw, SensorType.Power, "GPU Package", "Package") ?? SensorVal(hw, SensorType.Power));
                }
                else if (hw.HardwareType == HardwareType.Motherboard)
                {
                    var mt = SensorVal(hw, SensorType.Temperature, "CPU");
                    if (mt.HasValue && mt.Value > 0) _mbTempC = mt;
                }
                else if (hw.HardwareType == HardwareType.Memory && hw.Name == "Total Memory")
                {
                    var load = SensorVal(hw, SensorType.Load, "Memory");
                    var used = SensorVal(hw, SensorType.Data, "Used Memory");
                    RamVal.Text = load.HasValue ? $"{load.Value:0}%" + (used.HasValue ? $" ({used.Value:0.0} GB)" : "") : "—";
                }
            }

            TxtCpuSensorNote.Visibility = cpuTempOk ? Visibility.Collapsed : Visibility.Visible;
            if (!cpuTempOk)
            {
                TxtCpuSensorNote.Text = _hvciEnabled
                    ? L("CPU temperature unavailable: Windows Memory Integrity (core isolation) is ON and blocks the hardware sensor driver. You can turn it off in Windows Security → Device security → Core isolation (reduces security), or use the AMD/NVIDIA overlay or HWiNFO for CPU temp. CPU power is estimated from load in that case.",
                        "CPU-Temperatur nicht verfügbar: Die Windows-Speicherintegrität (Kernisolierung) ist AN und blockiert den Hardware-Sensor-Treiber. Du kannst sie in Windows-Sicherheit → Gerätesicherheit → Kernisolierung ausschalten (reduziert die Sicherheit) oder das AMD/NVIDIA-Overlay bzw. HWiNFO für die CPU-Temperatur nutzen. Die CPU-Leistung wird in dem Fall aus der Last geschätzt.",
                        "Температура CPU недоступна: целостность памяти Windows (изоляция ядра) ВКЛ и блокирует драйвер датчиков. Можно выключить в Безопасность Windows → Безопасность устройств → Изоляция ядра (снижает защиту) или использовать оверлей AMD/NVIDIA или HWiNFO для температуры CPU. В этом случае мощность CPU оценивается по нагрузке.")
                    : L("CPU temperature unavailable on this system — the sensor driver/SMU returns no readings on this board/BIOS. Use the AMD/NVIDIA overlay or HWiNFO for CPU temp. CPU power is estimated from load in that case.",
                        "CPU-Temperatur auf diesem System nicht verfügbar — der Sensor-Treiber/die SMU liefert auf diesem Board/BIOS keine Werte. Nutze das AMD/NVIDIA-Overlay oder HWiNFO für die CPU-Temperatur. Die CPU-Leistung wird in dem Fall aus der Last geschätzt.",
                        "Температура CPU на этой системе недоступна — драйвер датчиков/SMU на этой плате/BIOS не отдаёт показания. Для температуры CPU используй оверлей AMD/NVIDIA или HWiNFO. В этом случае мощность CPU оценивается по нагрузке.");
            }

            var now = DateTime.Now;
            double secs = (now - _renderFpsStart).TotalSeconds;
            if (secs >= 1)
            {
                TxtRenderFps.Text = $"{Math.Round(_renderFrames / secs)} FPS";
                _renderFrames = 0;
                _renderFpsStart = now;
            }
        }
        catch { }
    }

    void Window_Closed(object sender, EventArgs e)
    {
        try { _sensorTimer?.Stop(); } catch { }
        try { if (_pdhReady) PdhCloseQuery(_pdhQuery); } catch { }
        try { CompositionTarget.Rendering -= OnRenderFrame; } catch { }
        try { _computer?.Close(); } catch { }
    }

    void RenderUpgradeTips()
    {
        try
        {
            if (UpgradeTipsPanel == null) return;
            UpgradeTipsPanel.Children.Clear();
            var cpu = (ComboText(CpuCombo) ?? "").ToLowerInvariant();
            var ram = (ComboText(RamCombo) ?? "").ToLowerInvariant();
            var mon = ComboText(MonitorCombo) ?? "";
            int tier = GpuTier();
            var tips = new List<(int Prio, string En, string De, string Ru)>();

            if (_safetyLocked)
            {
                tips.Add((1,
                    $"PSU first — you're at ~{_estimatedWatts}W gaming load vs a ~{_recommendedPsu}W+ comfort zone. A 750W Gold (ATX 3.0) is the must-do upgrade before any GPU/CPU power increase.",
                    $"Netzteil zuerst — ~{_estimatedWatts}W Gaming-Last gegenüber ~{_recommendedPsu}W+ Komfortzone. Ein 750W-Gold-Netzteil (ATX 3.0) ist Pflicht vor jeder GPU/CPU-Power-Erhöhung.",
                    $"Сначала БП — нагрузка в играх ~{_estimatedWatts}Вт против комфортных ~{_recommendedPsu}Вт+. БП 750Вт Gold (ATX 3.0) обязателен перед любым повышением мощности GPU/CPU."));
            }

            if (tier <= 1)
            {
                tips.Add((2,
                    "GPU is the bottleneck for 160+ FPS at 1440p in Apex/COD/Fortnite (DX12). Best value jump: RX 7800 XT / RTX 5070 class. On 1080p it can still hold esports titles — decide by your monitor resolution below.",
                    "GPU ist der Flaschenhals für 160+ FPS bei 1440p in Apex/COD/Fortnite (DX12). Bester Wert-Sprung: RX 7800 XT / RTX 5070-Klasse. Bei 1080p hält sie Esports-Titel noch — entscheide nach deiner Auflösung unten.",
                    "Видеокарта — узкое место для 160+ FPS на 1440p в Apex/COD/Fortnite (DX12). Лучший шаг по цене: класс RX 7800 XT / RTX 5070. На 1080p киберспорт она ещё тянет — решай по разрешению монитора ниже."));
            }
            else if (tier == 2)
            {
                tips.Add((3,
                    "GPU is entry-level for 240Hz: fine for esports at 1080p, dips in heavy titles at 1440p. The next tier (7800 XT / 5070 class) is the meaningful jump, not a sidegrade.",
                    "GPU ist Einstieg für 240Hz: okay für Esports bei 1080p, Dips in schweren Titeln bei 1440p. Die nächste Stufe (7800 XT / 5070-Klasse) ist der sinnvolle Sprung, kein Sidegrade.",
                    "Видеокарта начального уровня для 240Гц: ок для киберспорта на 1080p, просадки в тяжёлых играх на 1440p. Следующий класс (7800 XT / 5070) — реальный рывок, не боковой шаг."));
            }

            string[] oldCpus = { "i3-9100f", "i5-9400f", "9600k", "ryzen 3 3100", "ryzen 5 2600", "ryzen 7 2700x", "ryzen 5 3600", "i3-10100f", "i5-10400f", "i5-10600k", "i5-11400f", "i7-9700k", "i9-9900k" };
            if (oldCpus.Any(c => cpu.Contains(c)))
            {
                tips.Add((2,
                    "CPU is aging for stable 240Hz esports (watch dips in CS2 smokes / Fortnite endgame). Budget path staying on DDR4: Ryzen 7 5800X3D. Full platform path: Ryzen 7 9800X3D + DDR5 board/RAM.",
                    "CPU altert für stabile 240Hz-Esports (Dips beobachten: CS2-Smokes, Fortnite-Endgame). Budget-Pfad auf DDR4 bleiben: Ryzen 7 5800X3D. Kompletter Plattform-Wechsel: Ryzen 7 9800X3D + DDR5-Board/RAM.",
                    "Процессор стареет для стабильных 240Гц в киберспорте (следи за просадками: смоки CS2, эндгейм Fortnite). Бюджетный путь на DDR4: Ryzen 7 5800X3D. Полная смена платформы: Ryzen 7 9800X3D + плата и память DDR5."));
            }
            else if (cpu.Contains("ryzen 5 5600") || cpu.Contains("i5-12400") || cpu.Contains("i5-13400") || cpu.Contains("7500f") || cpu.Contains("ryzen 5 7600"))
            {
                tips.Add((4,
                    "CPU is fine for 160–240Hz esports today. Only upgrade when specific games dip — then the 7800X3D/9800X3D class is the jump.",
                    "CPU ist heute okay für 160–240Hz-Esports. Nur upgraden, wenn bestimmte Spiele dippen — dann ist die 7800X3D/9800X3D-Klasse der Sprung.",
                    "Процессор сегодня ок для 160–240Гц в киберспорте. Обновляй только если конкретные игры проседают — тогда прыжок это класс 7800X3D/9800X3D."));
            }

            var resMatch = Regex.Match(mon, @"(\d+)x(\d+)");
            int resW = resMatch.Success && int.TryParse(resMatch.Groups[1].Value, out var rw2) ? rw2 : 2560;
            if (_refreshHz < 144)
            {
                tips.Add((2,
                    "Your monitor is the bottleneck for competitive feel: 60/75Hz caps you no matter the FPS. A 240Hz panel (1080p or 1440p) is the single biggest upgrade for gaming feel.",
                    "Dein Monitor ist der Flaschenhals fürs Competitive-Gefühl: 60/75Hz deckeln dich unabhängig von FPS. Ein 240Hz-Panel (1080p oder 1440p) ist das größte Upgrade fürs Spiele-Gefühl.",
                    "Монитор — узкое место для соревновательного ощущения: 60/75Гц ограничивают при любом FPS. Панель 240Гц (1080p или 1440p) — самый большой апгрейд по ощущениям."));
            }
            else if (resW >= 3840 && tier < 4)
            {
                tips.Add((5,
                    "4K high-refresh needs a top-tier GPU for heavy titles. Either plan a GPU upgrade (7900 XTX / RTX 4080 class+) or use FSR/DLSS Quality in heavy games (see each game card).",
                    "4K mit hoher Hz-Zahl braucht eine Top-GPU für schwere Titel. Plane entweder GPU-Upgrade (7900 XTX / RTX 4080-Klasse+) oder nutze FSR/DLSS Quality in schweren Spielen (siehe jede Spiele-Karte).",
                    "4K с высокой частотой требует топовой GPU для тяжёлых игр. Либо планируй апгрейд видеокарты (класс 7900 XTX / RTX 4080+), либо используй FSR/DLSS Quality в тяжёлых играх (см. карточки игр)."));
            }
            else if (resW <= 1920 && tier >= 4)
            {
                tips.Add((6,
                    "Your GPU has headroom at 1080p — a 1440p 240Hz monitor would actually use it. Optional, not needed for esports clarity.",
                    "Deine GPU hat bei 1080p Spielraum — ein 1440p-240Hz-Monitor würde ihn nutzen. Optional, für Esports-Klarheit nicht nötig.",
                    "У твоей видеокарты запас на 1080p — монитор 1440p 240Гц раскрыл бы его. Опционально, для чёткости в киберспорте не обязательно."));
            }

            if (ram.Contains("2666") || ram.StartsWith("8gb"))
            {
                tips.Add((3,
                    "RAM is holding you back: enable XMP in BIOS first (free), otherwise upgrade to 16–32GB DDR4-3200/3600 (or DDR5 with a new platform).",
                    "RAM bremst dich: erst XMP im BIOS aktivieren (gratis), sonst auf 16–32GB DDR4-3200/3600 upgraden (oder DDR5 mit neuer Plattform).",
                    "Память сдерживает: сначала включи XMP в BIOS (бесплатно), иначе апгрейд до 16–32ГБ DDR4-3200/3600 (или DDR5 с новой платформой)."));
            }
            else if (ram.StartsWith("16gb"))
            {
                tips.Add((6,
                    "16GB is fine for esports; 32GB helps COD/Warzone and big open worlds feel smoother. Cheap upgrade, low priority.",
                    "16GB reicht für Esports; 32GB macht COD/Warzone und große Open Worlds smoother. Günstiges Upgrade, niedrige Priorität.",
                    "16ГБ хватает для киберспорта; 32ГБ сгладят COD/Warzone и большие миры. Дешёвый апгрейд, низкий приоритет."));
            }

            if (tips.Count == 0)
            {
                tips.Add((9,
                    "No obvious bottleneck for 160+ FPS competitive play with this combo. Spend on peripherals (good mouse/mousepad/audio) or save for a future platform jump.",
                    "Kein offensichtlicher Flaschenhals für 160+ FPS Competitive mit dieser Kombi. Investiere in Peripherie (gute Maus/Pad/Audio) oder spare für einen zukünftigen Plattform-Sprung.",
                    "Очевидных узких мест для 160+ FPS в соревновательных играх с этой связкой нет. Вложись в периферию (мышь/коврик/звук) или копи на будущий платформенный рывок."));
            }

            tips.Sort((a, b) => a.Prio.CompareTo(b.Prio));
            // PSU tip alone (prio 1) = "OK with caveats" — the rig runs fine with caps/undervolt.
            // A prio-2 bottleneck (old GPU/CPU/monitor) on top = upgrade soon.
            bool urgent = tips.Any(t => t.Prio == 2);
            bool ready = tips.Count == 1 && tips[0].Prio == 9;
            TxtUpgradeVerdict.Text = ready
                ? L("Verdict: READY ✅", "Fazit: BEREIT ✅", "Вердикт: ГОТОВО ✅")
                : urgent
                    ? L("Verdict: UPGRADE SOON ⚠️", "Fazit: BALD UPGRADEN ⚠️", "Вердикт: СКОРО ОБНОВИТЬ ⚠️")
                    : L("Verdict: OK WITH CAVEATS", "Fazit: OK MIT EINSCHRÄNKUNGEN", "Вердикт: ОК, НО С НЮАНСАМИ");
            TxtUpgradeVerdict.Foreground = new SolidColorBrush(urgent ? Color.FromRgb(0xFF, 0xB0, 0x20) : Color.FromRgb(0x2B, 0xD5, 0x76));

            foreach (var t in tips)
            {
                UpgradeTipsPanel.Children.Add(new TextBlock
                {
                    Text = $"• {L(t.En, t.De, t.Ru)}",
                    FontSize = 13.5,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xD8, 0xD8, 0xE2)),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 0, 4)
                });
            }
        }
        catch { }
    }

    // ================= settings persistence (language + last page) =================
    sealed class AppSettings
    {
        public string Language { get; set; } = "en";
        public string LastPage { get; set; } = "Setup";
        public bool AutoUpdateCheck { get; set; } = true;
    }

    // Public version manifest (gist) — the private repo's releases can't be read
    // unauthenticated, so the app checks this gist and opens the release page.
    // API endpoint (not the raw URL — GitHub CDN caches revision-less raw gist URLs)
    const string UpdateManifestUrl = "https://api.github.com/gists/09edb44376e6da7c97056ff91e143903";
    bool _checkingUpdates;
    bool _updateAvailable;

    AppSettings _settings = new();
    bool _settingsLoaded;

    string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "STS Tuner", "settings.json");

    void LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath));
                if (s != null) _settings = s;
            }
        }
        catch { }
        _settingsLoaded = true;
    }

    void SaveSettings()
    {
        if (!_settingsLoaded) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(_settings));
        }
        catch { }
    }

    static string VersionShort()
    {
        var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        return v == null ? "1.1.1" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    void RefreshVersionStrip()
    {
        TxtVersionStrip.Text = $"STS Tuner v{VersionShort()} · " + L("Backup runs first", "Backup läuft zuerst", "Сначала бэкап");
    }

    void AutoUpdate_ToggleChanged(object sender, RoutedEventArgs e)
    {
        _settings.AutoUpdateCheck = TglAutoUpdate.IsChecked == true;
        SaveSettings();
    }

    void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        _ = CheckForUpdates(manual: true);
    }

    async Task AutoCheckOnStartupAsync()
    {
        try
        {
            await Task.Delay(6000);
            if (_settings.AutoUpdateCheck && !_busy) await CheckForUpdates(manual: false);
        }
        catch { }
    }

    async Task CheckForUpdates(bool manual)
    {
        if (_checkingUpdates) return;
        _checkingUpdates = true;
        try
        {
            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("STS-Tuner-Updater");
            var json = await http.GetStringAsync(UpdateManifestUrl);
            using var doc = JsonDocument.Parse(json);
            var manifestContent = doc.RootElement.GetProperty("files").GetProperty("sts-tuner-update.json").GetProperty("content").GetString();
            using var manifest = JsonDocument.Parse(manifestContent!);
            var latestStr = manifest.RootElement.GetProperty("version").GetString();
            string? url = manifest.RootElement.TryGetProperty("url", out var u) ? u.GetString() : null;
            string? installerUrl = manifest.RootElement.TryGetProperty("installerUrl", out var iu) ? iu.GetString() : null;
            string? installerSha = manifest.RootElement.TryGetProperty("installerSha256", out var ish) ? ish.GetString() : null;
            string? portableUrl = manifest.RootElement.TryGetProperty("portableUrl", out var pu) ? pu.GetString() : null;
            string? portableSha = manifest.RootElement.TryGetProperty("portableSha256", out var psh) ? psh.GetString() : null;
            var current = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            if (Version.TryParse(latestStr, out var latest) && current != null && latest > current)
            {
                _updateAvailable = true;
                TxtUpdateBadge.Text = L("● update available", "● Update verfügbar", "● доступно обновление");
                TxtUpdateBadge.Visibility = Visibility.Visible;
                var res = MessageBox.Show(
                    L($"Update available: v{latestStr}\n\nDownload and install now? The app will restart.",
                      $"Update verfügbar: v{latestStr}\n\nJetzt herunterladen und installieren? Die App startet neu.",
                      $"Доступно обновление: v{latestStr}\n\nСкачать и установить сейчас? Приложение перезапустится."),
                    "STS Tuner", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (res == MessageBoxResult.Yes)
                {
                    bool isInstalled = (Environment.ProcessPath ?? "").IndexOf(@"\Program Files\", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool useInstaller = isInstalled && !string.IsNullOrWhiteSpace(installerUrl);
                    string? assetUrl = useInstaller ? installerUrl : (!string.IsNullOrWhiteSpace(portableUrl) ? portableUrl : installerUrl);
                    string? assetSha = useInstaller ? installerSha : (!string.IsNullOrWhiteSpace(portableUrl) ? portableSha : installerSha);
                    if (!string.IsNullOrWhiteSpace(assetUrl))
                    {
                        _ = StartAutoUpdate(assetUrl, assetSha, useInstaller && assetUrl == installerUrl, latestStr ?? "");
                    }
                    else if (!string.IsNullOrWhiteSpace(url))
                    {
                        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
                    }
                }
            }
            else
            {
                _updateAvailable = false;
                TxtUpdateBadge.Visibility = Visibility.Collapsed;
                if (manual)
                {
                    MessageBox.Show(
                        L($"You're up to date (v{VersionShort()}).",
                          $"Du bist auf dem neuesten Stand (v{VersionShort()}).",
                          $"У тебя актуальная версия (v{VersionShort()})."),
                        "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }
        catch (Exception ex)
        {
            if (manual)
            {
                MessageBox.Show(
                    L($"Update check failed ({ex.Message}). Check your internet connection and try again.",
                      $"Update-Prüfung fehlgeschlagen ({ex.Message}). Prüfe deine Internetverbindung und versuche es erneut.",
                      $"Проверка обновлений не удалась ({ex.Message}). Проверь подключение к интернету и попробуй снова."),
                    "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        finally { _checkingUpdates = false; }
    }

    async Task StartAutoUpdate(string downloadUrl, string? expectedSha, bool useInstaller, string version)
    {
        var destDir = Path.Combine(Path.GetTempPath(), "STS-Updater");
        try { Directory.CreateDirectory(destDir); } catch { }
        var destFile = Path.Combine(destDir, useInstaller ? $"STS-Tuner-Setup-{version}.exe" : "STS Tuner.exe");

        var dlg = new Window
        {
            Title = "STS Tuner — Update",
            Width = 440,
            Height = 170,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ResizeMode = ResizeMode.NoResize,
            Background = new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x16)),
            Foreground = Brushes.White
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        var status = new TextBlock
        {
            Text = L("Preparing update…", "Update wird vorbereitet…", "Подготовка обновления…"),
            TextWrapping = TextWrapping.Wrap
        };
        var bar = new ProgressBar
        {
            Height = 14,
            Minimum = 0,
            Maximum = 100,
            Margin = new Thickness(0, 14, 0, 0),
            Foreground = Brushes.White,
            Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x28))
        };
        var cancelBtn = new Button
        {
            Content = L("Cancel", "Abbrechen", "Отмена"),
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 14, 0, 0),
            Padding = new Thickness(16, 8, 16, 8)
        };
        try { cancelBtn.Style = (Style)FindResource("GhostButton"); } catch { }
        panel.Children.Add(status);
        panel.Children.Add(bar);
        panel.Children.Add(cancelBtn);
        dlg.Content = panel;

        using var cts = new CancellationTokenSource();
        cancelBtn.Click += (s, e) => { try { cts.Cancel(); } catch { } };
        dlg.Closed += (s, e) => { try { cts.Cancel(); } catch { } };
        dlg.Show();

        try
        {
            status.Text = L("Downloading update…", "Update wird heruntergeladen…", "Скачивание обновления…");
            using var http = new System.Net.Http.HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("STS-Tuner-Updater");
            using var resp = await http.GetAsync(downloadUrl, System.Net.Http.HttpCompletionOption.ResponseHeadersRead, cts.Token);
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? -1;
            await using var src = await resp.Content.ReadAsStreamAsync(cts.Token);
            await using (var fs = new FileStream(destFile, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buf = new byte[81920];
                long readTotal = 0;
                int n;
                while ((n = await src.ReadAsync(buf, cts.Token)) > 0)
                {
                    await fs.WriteAsync(buf.AsMemory(0, n), cts.Token);
                    readTotal += n;
                    if (total > 0)
                    {
                        int pct = (int)(100.0 * readTotal / total);
                        bar.Value = pct;
                        status.Text = L($"Downloading… {pct}% ({readTotal / 1048576.0:0.0} / {total / 1048576.0:0.0} MB)",
                            $"Download läuft… {pct}% ({readTotal / 1048576.0:0.0} / {total / 1048576.0:0.0} MB)",
                            $"Скачивание… {pct}% ({readTotal / 1048576.0:0.0} / {total / 1048576.0:0.0} МБ)");
                    }
                }
            }

            status.Text = L("Verifying download…", "Download wird geprüft…", "Проверка загрузки…");
            if (!string.IsNullOrWhiteSpace(expectedSha))
            {
                using var hashStream = File.OpenRead(destFile);
                var actual = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(hashStream));
                if (!actual.Equals(expectedSha.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(L("Checksum mismatch — update aborted, nothing was changed.",
                        "Prüfsumme stimmt nicht überein — Update abgebrochen, nichts wurde geändert.",
                        "Контрольная сумма не совпала — обновление отменено, ничего не изменено."));
                }
            }

            status.Text = L("Restarting to install update…", "Neustart zur Installation…", "Перезапуск для установки обновления…");
            var exePath = Environment.ProcessPath!;
            var helperPath = Path.Combine(destDir, "apply-update.cmd");
            string script;
            if (useInstaller)
            {
                script = "@echo off\r\n" +
                         "timeout /t 2 /nobreak >nul\r\n" +
                         $"\"{destFile}\" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART\r\n" +
                         $"del \"{destFile}\" >nul 2>&1\r\n" +
                         "del \"%~f0\" >nul 2>&1\r\n";
            }
            else
            {
                script = "@echo off\r\n" +
                         "timeout /t 2 /nobreak >nul\r\n" +
                         "set ATTEMPT=0\r\n" +
                         ":copyloop\r\n" +
                         $"copy /Y \"{destFile}\" \"{exePath}\" >nul 2>&1\r\n" +
                         "if not errorlevel 1 goto copied\r\n" +
                         "set /a ATTEMPT+=1\r\n" +
                         "if %ATTEMPT% GEQ 10 goto failed\r\n" +
                         "timeout /t 1 /nobreak >nul\r\n" +
                         "goto copyloop\r\n" +
                         ":copied\r\n" +
                         $"start \"\" \"{exePath}\"\r\n" +
                         $"del \"{destFile}\" >nul 2>&1\r\n" +
                         "del \"%~f0\" >nul 2>&1\r\n" +
                         "exit /b 0\r\n" +
                         ":failed\r\n" +
                         "del \"%~f0\" >nul 2>&1\r\n" +
                         "exit /b 1\r\n";
            }
            File.WriteAllText(helperPath, script);
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{helperPath}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = destDir
            });
            dlg.Close();
            Application.Current.Shutdown();
        }
        catch (OperationCanceledException)
        {
            try { dlg.Close(); } catch { }
        }
        catch (Exception ex)
        {
            try { dlg.Close(); } catch { }
            MessageBox.Show(L($"Update failed ({ex.Message}). Nothing was changed — your current version keeps running.",
                    $"Update fehlgeschlagen ({ex.Message}). Nichts wurde geändert — die aktuelle Version läuft weiter.",
                    $"Обновление не удалось ({ex.Message}). Ничего не изменено — текущая версия продолжает работать."),
                "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // ================= localization (EN / DE / RU) =================
    string _lang = "en";
    bool _detected;
    bool _staticCaptured;
    readonly Dictionary<object, string> _originals = new();
    static readonly Dictionary<string, (string De, string Ru)> _tr = BuildTranslations();

    string L(string en, string de, string ru) => _lang == "de" ? de : _lang == "ru" ? ru : en;

    string Translate(string en)
    {
        if (_lang == "en") return en;
        if (_tr.TryGetValue(en, out var v)) return _lang == "de" ? v.De : v.Ru;
        return en;
    }

    static Dictionary<string, (string, string)> BuildTranslations()
    {
        var d = new Dictionary<string, (string, string)>();
        void Add(string en, string de, string ru) => d[en] = (de, ru);

        Add("⚙ Setup", "⚙ Setup", "⚙ Настройка");
        Add("⚡ Tweaks", "⚡ Tweaks", "⚡ Твики");
        Add("🎮 Games", "🎮 Spiele", "🎮 Игры");
        Add("🔴 AMD Guide", "🔴 AMD Anleitung", "🔴 AMD Гид");
        Add("🟢 NVIDIA Guide", "🟢 NVIDIA Anleitung", "🟢 NVIDIA Гид");
        Add("🛡 Backups", "🛡 Sicherungen", "🛡 Бэкапы");
        Add("Low settings · High FPS · PSU-safe", "Niedrige Einstellungen · Hohe FPS · PSU-sicher", "Низкие настройки · Высокий FPS · Безопасно для БП");

        Add("Build your profile", "Profil erstellen", "Создай профиль");
        Add("Tell the app your hardware and games once. Recommendations, FPS caps and safety limits then adapt to your PC. 160+ FPS at low settings — without cooking a weak PSU.",
            "Sage der App einmal deine Hardware und Spiele. Empfehlungen, FPS-Limits und Sicherheitsgrenzen passen sich dann deinem PC an. 160+ FPS bei niedrigen Einstellungen — ohne ein schwaches Netzteil zu überlasten.",
            "Укажи один раз оборудование и игры. Рекомендации, лимиты FPS и ограничения безопасности подстроятся под твой ПК. 160+ FPS на низких настройках — без перегрузки слабого БП.");
        Add("Your PC, automatically", "Dein PC, automatisch", "Твой ПК, автоматически");
        Add("RECOMMENDED", "EMPFOHLEN", "РЕКОМЕНДУЕТСЯ");
        Add("One click reads your CPU, GPU, RAM and monitor — then you only need to set your PSU (the app can't see it).",
            "Ein Klick liest CPU, GPU, RAM und Monitor aus — dann musst du nur noch dein Netzteil einstellen (die App kann es nicht sehen).",
            "Один клик определит процессор, видеокарту, память и монитор — останется только указать БП (приложение его не видит).");
        Add("🔍  Detect my PC", "🔍  Meinen PC erkennen", "🔍  Определить мой ПК");
        Add("Hardware", "Hardware", "Оборудование");
        Add("Or pick manually below. Don't see your exact part? Type it — the app estimates from what you type.",
            "Oder unten manuell auswählen. Dein Teil nicht dabei? Tippe es ein — die App schätzt anhand deiner Eingabe.",
            "Или выбери вручную ниже. Нет твоего железа? Введи его — приложение оценит по введённому тексту.");
        Add("PROCESSOR (CPU)", "PROZESSOR (CPU)", "ПРОЦЕССОР (CPU)");
        Add("GRAPHICS CARD (GPU)", "GRAFIKKARTE (GPU)", "ВИДЕОКАРТА (GPU)");
        Add("MEMORY (RAM)", "SPEICHER (RAM)", "ПАМЯТЬ (RAM)");
        Add("MONITOR", "MONITOR", "МОНИТОР");
        Add("POWER SUPPLY (PSU) — be honest, this sets your safety limits",
            "NETZTEIL (PSU) — ehrlich sein, das setzt deine Sicherheitslimits",
            "БЛОК ПИТАНИЯ (PSU) — честно, от него зависят лимиты безопасности");
        Add("⚡ Power estimate", "⚡ Leistungsschätzung", "⚡ Оценка мощности");
        Add("Pick a PSU above to see if your combo is comfortably powered.",
            "Wähle oben ein Netzteil, um zu sehen, ob deine Kombi komfortabel versorgt ist.",
            "Выбери БП выше, чтобы убедиться, что мощности хватает с запасом.");
        Add("Your games", "Deine Spiele", "Твои игры");
        Add("Tap every game you play. Your Games page will then show the exact low-settings preset + FPS cap for each one.",
            "Tippe jedes Spiel an, das du spielst. Die Spiele-Seite zeigt dann das genaue Low-Preset + FPS-Limit für jedes Spiel.",
            "Отметь все игры, в которые играешь. Страница игр покажет точный пресет низких настроек + лимит FPS для каждой.");
        Add("Continue to Tweaks  →", "Weiter zu Tweaks  →", "Далее к твикам  →");

        Add("Tweaks & Apply", "Tweaks & Anwenden", "Твики и применение");
        Add("Pick a preset (or fine-tune the switches), then hit Apply. A restore point + full backup are created in the background first — every time.",
            "Wähle ein Preset (oder stelle die Schalter selbst ein) und klicke auf Anwenden. Zuerst werden immer ein Wiederherstellungspunkt + volles Backup erstellt.",
            "Выбери пресет (или настрой переключатели сам) и нажми «Применить». Сначала всегда создаётся точка восстановления + полный бэкап.");
        Add("Preset", "Preset", "Пресет");
        Add("Balanced is the sweet spot for 160+ FPS and is what this PC was tuned with.",
            "Balanced ist der Sweet Spot für 160+ FPS und wurde für diesen PC verwendet.",
            "Balanced — золотая середина для 160+ FPS, именно он настроен на этом ПК.");
        Add("🛡  Safe", "🛡  Safe", "🛡  Безопасный");
        Add("Power plan, Game Mode, visuals, mouse & startup only.",
            "Nur Stromplan, Spielmodus, Visuals, Maus & Autostart.",
            "Только план питания, игровой режим, графика, мышь и автозагрузка.");
        Add("⚡  Balanced", "⚡  Balanced", "⚡  Сбалансированный");
        Add("Safe + HAGS, MMCSS priority, services & telemetry. Recommended.",
            "Safe + HAGS, MMCSS-Priorität, Dienste & Telemetrie. Empfohlen.",
            "Безопасный + HAGS, приоритет MMCSS, службы и телеметрия. Рекомендуется.");
        Add("🔥  Extreme", "🔥  Extreme", "🔥  Экстремальный");
        Add("Balanced + SysMain fully disabled. Needs a strong PSU.",
            "Balanced + SysMain komplett deaktiviert. Braucht ein starkes Netzteil.",
            "Сбалансированный + SysMain полностью отключён. Нужен мощный БП.");
        Add("Current status on this PC", "Aktueller Status auf diesem PC", "Текущий статус на этом ПК");
        Add("Live-read from Windows right now — green means the tweak is active.",
            "Live aus Windows gelesen — grün heißt, der Tweak ist aktiv.",
            "Читается из Windows прямо сейчас — зелёный значит твик активен.");

        Add("Ultimate Performance power plan", "Ultimate Performance Stromplan", "План питания Ultimate Performance");
        Add("100% min CPU state, no core parking, no PCIe/USB power saving while gaming.",
            "100% min. CPU-Zustand, kein Core Parking, keine PCIe/USB-Energiesparmodi beim Spielen.",
            "Минимум CPU 100%, без парковки ядер, без энергосбережения PCIe/USB в играх.");
        Add("Hardware-accelerated GPU scheduling (HAGS)", "Hardware-beschleunigte GPU-Planung (HAGS)", "Аппаратное планирование GPU (HAGS)");
        Add("Lower GPU latency. Takes effect after the reboot the app will offer you.",
            "Niedrigere GPU-Latenz. Wirkt nach dem Neustart, den die App anbieten wird.",
            "Меньшая задержка GPU. Заработает после перезагрузки, которую предложит приложение.");
        Add("Game Mode ON, Game DVR capture OFF", "Spielmodus AN, Game DVR-Aufnahme AUS", "Игровой режим ВКЛ, запись Game DVR ВЫКЛ");
        Add("Stops Windows recording your gameplay in the background and eating GPU.",
            "Verhindert, dass Windows dein Gameplay im Hintergrund aufnimmt und GPU frisst.",
            "Windows перестанет писать геймплей в фоне и жрать видеокарту.");
        Add("Game priority + network throttling OFF", "Spiele-Priorität + Netzwerk-Drosselung AUS", "Приоритет игр + отключение ограничения сети");
        Add("Tells Windows your game comes first for CPU/GPU scheduling. Classic FPS tweak.",
            "Sagt Windows, dass dein Spiel bei CPU/GPU-Planung zuerst kommt. Klassischer FPS-Tweak.",
            "Сообщает Windows, что игра важнее всего при планировании CPU/GPU. Классический FPS-твик.");
        Add("Latency pack", "Latenz-Paket", "Пакет низкой задержки");
        Add("Power throttling OFF + higher timer resolution requests = steadier frametimes.",
            "Power Throttling AUS + höhere Timer-Auflösung = stabilere Frametimes.",
            "Троттлинг питания ВЫКЛ + повышенное разрешение таймера = стабильные фреймтаймы.");
        Add("Visual effects → Best performance", "Visuelle Effekte → Beste Leistung", "Визуальные эффекты → Лучшая производительность");
        Add("Transparency and animations off. Frees a little CPU/GPU for your game.",
            "Transparenz und Animationen aus. Gibt etwas CPU/GPU für dein Spiel frei.",
            "Прозрачность и анимации выключены. Освобождает немного CPU/GPU для игры.");
        Add("Mouse acceleration OFF (raw 1:1 aim)", "Mausbeschleunigung AUS (rohes 1:1-Zielen)", "Ускорение мыши ВЫКЛ (сырьё 1:1)");
        Add("Enhance pointer precision off — your hand movement always matches the crosshair.",
            "„Zeigerbeschleunigung verbessern“ aus — Handbewegung = Fadenkreuz, immer 1:1.",
            "«Повышение точности указателя» выкл — движение руки всегда совпадает с прицелом.");
        Add("Background services trim", "Hintergrunddienste trimmen", "Оптимизация фоновых служб");
        Add("SysMain → Manual (stops disk spikes on SSDs), telemetry push service → Disabled.",
            "SysMain → Manuell (stoppt Festplatten-Spikes auf SSDs), Telemetrie-Push → Deaktiviert.",
            "SysMain → Вручную (убирает всплески диска на NVMe), служба телеметрии → Отключена.");
        Add("Privacy & bloat trim", "Privatsphäre & Bloat trimmen", "Приватность и мусор");
        Add("Telemetry to minimum, ad ID off, suggested-app installs off, Copilot policy off, activity feed off.",
            "Telemetrie auf Minimum, Werbe-ID aus, App-Vorschläge aus, Copilot-Richtlinie aus, Aktivitätsfeed aus.",
            "Телеметрия в минимум, рекламный ID выкл, предложения приложений выкл, Copilot выкл, лента активности выкл.");
        Add("Hide Widgets button (weather/news)", "Widgets-Schaltfläche ausblenden (Wetter/News)", "Скрыть кнопку виджетов (погода/новости)");
        Add("The taskbar Widgets feed keeps reloading in the background. Some Windows builds block this toggle — the app will tell you if so.",
            "Der Widgets-Feed lädt ständig im Hintergrund neu. Manche Windows-Builds blockieren diesen Schalter — die App sagt dir Bescheid.",
            "Лента виджетов постоянно перезагружается в фоне. Некоторые сборки Windows блокируют этот переключатель — приложение предупредит.");
        Add("Xbox Game Bar overlay OFF", "Xbox Game Bar Overlay AUS", "Оверлей Xbox Game Bar ВЫКЛ");
        Add("Disables the Win+G overlay hook that can add input lag. You lose Game Bar recording shortcuts (use Medal/OBS instead).",
            "Deaktiviert den Win+G-Overlay-Hook, der Input-Lag verursachen kann. Du verlierst Game-Bar-Aufnahme-Shortcuts (nutze Medal/OBS).",
            "Отключает перехват оверлея Win+G, который добавляет задержку ввода. Теряются шорткаты записи Game Bar (используй Medal/OBS).");
        Add("Background apps OFF (global)", "Hintergrund-Apps AUS (global)", "Фоновые приложения ВЫКЛ (глобально)");
        Add("Stops Store apps from waking up behind your game. Per-app exceptions still work in Settings.",
            "Stoppt Store-Apps, die hinter deinem Spiel aufwachen. Ausnahmen pro App gehen weiter in den Einstellungen.",
            "Останавливает Store-приложения, просыпающиеся за игрой. Исключения по приложениям работают в настройках.");
        Add("Fast Startup OFF (cleaner boots)", "Schnellstart AUS (sauberere Starts)", "Быстрый запуск ВЫКЛ (чистая загрузка)");
        Add("Windows then cold-boots drivers every restart — fewer phantom GPU/audio issues after updates. Boot takes a few seconds longer.",
            "Windows startet Treiber dann bei jedem Neustart kalt — weniger Phantom-GPU/Audio-Probleme nach Updates. Boot dauert ein paar Sekunden länger.",
            "Windows будет полностью перезагружать драйверы при каждом старте — меньше фантомных проблем GPU/звука после обновлений. Загрузка на пару секунд дольше.");

        Add("Startup apps to disable", "Autostart-Apps deaktivieren", "Отключить автозагрузку приложений");
        Add("These launchers eat RAM/CPU in the background. Turn off auto-start — launch them yourself when you play. Your mouse software (LGHUB) and AMD mic (Noise Suppression) are intentionally NOT in this list.",
            "Diese Launcher fressen RAM/CPU im Hintergrund. Autostart aus — starte sie selbst, wenn du spielst. Deine Maus-Software (LGHUB) und AMD-Mikrofon (Noise Suppression) sind absichtlich NICHT in der Liste.",
            "Эти лаунчеры жрут RAM/CPU в фоне. Отключи автозапуск — запускай сам перед игрой. Софт мыши (LGHUB) и микрофон AMD (Noise Suppression) специально НЕ в списке.");
        Add("Apply (backup runs first — always)", "Anwenden (Backup läuft immer zuerst)", "Применить (сначала всегда бэкап)");
        Add("Optional label for this backup, e.g. “Before Fortnite tweaks”:",
            "Optionales Label für dieses Backup, z. B. „Vor Fortnite-Tweaks“:",
            "Необязательная метка бэкапа, например «Перед твиками Fortnite»:");
        Add("↩  Undo to Original", "↩  Zum Original zurück", "↩  Откатить к оригиналу");
        Add("Open Backups →", "Sicherungen öffnen →", "Открыть бэкапы →");

        Add("Backups & Restore", "Sicherungen & Wiederherstellen", "Бэкапы и восстановление");
        Add("If anything ever feels wrong, restore a backup here and you're back in one click. The Original Baseline was captured before the app ever changed anything on this PC.",
            "Wenn sich etwas falsch anfühlt, stelle hier ein Backup wieder her und du bist mit einem Klick zurück. Die Original-Baseline wurde gespeichert, bevor die App je etwas an diesem PC geändert hat.",
            "Если что-то пойдёт не так, восстанови бэкап здесь в один клик. Оригинальный baseline сохранён до любых изменений приложения на этом ПК.");
        Add("Safety net", "Sicherheitsnetz", "Страховка");
        Add("🛡  Create snapshot now", "🛡  Jetzt Snapshot erstellen", "🛡  Создать снимок сейчас");
        Add("⟳  Refresh list", "⟳  Liste aktualisieren", "⟳  Обновить список");
        Add("⤓  Export Emergency Undo", "⤓  Notfall-Undo exportieren", "⤓  Экспорт экстренного отката");
        Add("Emergency Undo exports a standalone script + registry pack to your Desktop — it works even if this app won't open. Snapshots live in C:\\ProgramData\\STS Tuner\\Backups and are settings snapshots (plus a real Windows restore point is made before every Apply). Only the newest 10 snapshots are kept automatically — the Original Baseline is always kept.",
            "Notfall-Undo exportiert ein eigenständiges Skript + Registry-Pack auf deinen Desktop — funktioniert auch, wenn diese App nicht öffnet. Snapshots liegen in C:\\ProgramData\\STS Tuner\\Backups (dazu kommt vor jedem Anwenden ein echter Windows-Wiederherstellungspunkt). Es werden automatisch nur die neuesten 10 Snapshots behalten — die Original-Baseline bleibt immer erhalten.",
            "Экстренный откат экспортирует отдельный скрипт + пакет реестра на рабочий стол — работает, даже если приложение не откроется. Снимки лежат в C:\\ProgramData\\STS Tuner\\Backups (плюс перед каждым применением создаётся настоящая точка восстановления Windows). Автоматически хранятся только 10 новейших снимков — оригинальный baseline сохраняется всегда.");

        Add("AMD Adrenalin Guide", "AMD Adrenalin Anleitung", "Гид по AMD Adrenalin");
        Add("Driver settings can't be automated safely, so this page walks you through them. Takes about 3 minutes, once.",
            "Treibereinstellungen lassen sich nicht sicher automatisieren, daher führt dich diese Seite durch. Dauert etwa 3 Minuten, einmalig.",
            "Настройки драйвера нельзя безопасно автоматизировать, поэтому эта страница проведёт тебя. Займёт около 3 минут, один раз.");
        Add("🔴  Open AMD Software", "🔴  AMD Software öffnen", "🔴  Открыть AMD Software");
        Add("1 · Global settings (gear icon → Graphics → Global)", "1 · Globale Einstellungen (Zahnrad → Graphics → Global)", "1 · Глобальные настройки (шестерёнка → Graphics → Global)");
        Add("I set the global settings above", "Ich habe die globalen Einstellungen oben gesetzt", "Я задал глобальные настройки выше");
        Add("FreeSync is ON in both Adrenalin AND my monitor menu", "FreeSync ist in Adrenalin UND im Monitor-Menü AN", "FreeSync включён и в Adrenalin, и в меню монитора");
        Add("Smart Access Memory shows ON (or I enabled it in BIOS)", "Smart Access Memory zeigt AN (oder im BIOS aktiviert)", "Smart Access Memory показывает ВКЛ (или включил в BIOS)");
        Add("2 · The safe undervolt (same FPS, less power — essential on a 550W PSU)", "2 · Der sichere Undervolt (gleiche FPS, weniger Strom — essenziell bei 550W PSU)", "2 · Безопасный андервольт (тот же FPS, меньше мощность — обязателен на БП 550Вт)");
        Add("Undervolt applied at 1100 mV / 2500 MHz / −6% power", "Undervolt eingestellt: 1100 mV / 2500 MHz / −6% Power", "Андервольт применён: 1100 мВ / 2500 МГц / −6% мощности");
        Add("Played a full session with no black screens or driver crashes", "Eine volle Session ohne Blackscreens oder Treiberabstürze gespielt", "Отыграл полную сессию без чёрных экранов и падений драйвера");
        Add("3 · BIOS checklist (Gigabyte B550M DS3H style — only if you're comfortable in BIOS)", "3 · BIOS-Checkliste (Gigabyte B550M DS3H-Stil — nur wenn du dich im BIOS wohlfühlst)", "3 · Чек-лист BIOS (стиль Gigabyte B550M DS3H — только если уверен в BIOS)");

        Add("NVIDIA Guide", "NVIDIA Anleitung", "Гид по NVIDIA");
        Add("For GeForce RTX/GTX cards using the NVIDIA App. Mirror of the AMD page — about 3 minutes, once.",
            "Für GeForce RTX/GTX-Karten mit der NVIDIA App. Spiegel der AMD-Seite — etwa 3 Minuten, einmalig.",
            "Для видеокарт GeForce RTX/GTX через NVIDIA App. Зеркало страницы AMD — около 3 минут, один раз.");
        Add("🟢  Open NVIDIA App", "🟢  NVIDIA App öffnen", "🟢  Открыть NVIDIA App");
        Add("1 · Global settings (NVIDIA App → Graphics)", "1 · Globale Einstellungen (NVIDIA App → Graphics)", "1 · Глобальные настройки (NVIDIA App → Graphics)");
        Add("I set the NVIDIA App global settings above", "Ich habe die globalen Einstellungen der NVIDIA App oben gesetzt", "Я задал глобальные настройки NVIDIA App выше");
        Add("NVIDIA Overlay / instant replay is OFF (or I use OBS instead)", "NVIDIA Overlay / Instant Replay ist AUS (oder ich nutze OBS)", "Оверлей NVIDIA / Instant Replay выкл (или использую OBS)");
        Add("G-SYNC is ON in the NVIDIA App AND in my monitor's menu", "G-SYNC ist in der NVIDIA App UND im Monitor-Menü AN", "G-SYNC включён в NVIDIA App и в меню монитора");
        Add("2 · G-SYNC + FPS cap (the smooth, low-lag combo)", "2 · G-SYNC + FPS-Limit (die smoothe Low-Lag-Kombo)", "2 · G-SYNC + лимит FPS (плавная комбо с низкой задержкой)");
        Add("3 · Power & the safe undervolt (RTX 40/50-series)", "3 · Strom & der sichere Undervolt (RTX 40/50er-Serie)", "3 · Питание и безопасный андервольт (серия RTX 40/50)");
        Add("Power mode matches my PSU (Optimal + curve, or Max Performance on 750W+)", "Power-Modus passt zu meinem Netzteil (Optimal + Curve, oder Max Performance bei 750W+)", "Режим питания соответствует моему БП (Optimal + кривая, или Max Performance на 750Вт+)");
        Add("Played a full session with no crashes on the new settings", "Eine volle Session ohne Abstürze mit den neuen Einstellungen gespielt", "Отыграл полную сессию без падений на новых настройках");
        Add("4 · Per-game overrides that actually matter", "4 · Pro-Spiel-Overrides, die wirklich zählen", "4 · Настройки по играм, которые реально важны");

        Add("More common tweaks (optional)", "Weitere gängige Tweaks (optional)", "Ещё распространённые твики (опционально)");
        Add("Disable Fullscreen Optimizations (global)", "Fullscreen-Optimierungen deaktivieren (global)", "Отключить оптимизации полноэкранного режима (глобально)");
        Add("Forces legacy fullscreen for all games. Usually better per-game (right-click exe → Compatibility) — global can hurt alt-tab/multi-monitor setups.",
            "Erzwingt Legacy-Fullscreen für alle Spiele. Meist besser pro Spiel (Rechtsklick auf exe → Kompatibilität) — global kann Alt-Tab/Multi-Monitor stören.",
            "Принудительный классический полноэкранный режим для всех игр. Обычно лучше по каждой игре (правый клик по exe → Совместимость) — глобально может мешать Alt+Tab/нескольким мониторам.");
        Add("Disable Nagle's algorithm (network)", "Nagle-Algorithmus deaktivieren (Netzwerk)", "Отключить алгоритм Нейгла (сеть)");
        Add("Sets TcpAckFrequency/TCPNoDelay=1 on your adapters. Fringe tweak — can raise packet rate/CPU on some systems. Off by default.",
            "Setzt TcpAckFrequency/TCPNoDelay=1 auf deinen Adaptern. Nischen-Tweak — kann Paketrate/CPU auf manchen Systemen erhöhen. Standardmäßig aus.",
            "Ставит TcpAckFrequency/TCPNoDelay=1 на твоих адаптерах. Спорный твик — может повысить частоту пакетов/нагрузку CPU на некоторых системах. По умолчанию выкл.");
        Add("Windows Search indexing → Manual", "Windows-Suche-Indizierung → Manuell", "Индексирование Windows Search → Вручную");
        Add("Stops background indexing spikes while gaming. Windows Search still works, it just indexes on demand more slowly.",
            "Stoppt Hintergrund-Indizierungs-Spikes beim Spielen. Die Windows-Suche funktioniert weiter, indiziert nur langsamer auf Abruf.",
            "Убирает всплески фонового индексирования в играх. Поиск Windows продолжит работать, просто индексирует по запросу медленнее.");
        Add("MPO fix (OverlayTestMode=0)", "MPO-Fix (OverlayTestMode=0)", "Фикс MPO (OverlayTestMode=0)");
        Add("Disables Multiplane Overlay — a common fix for alt-tab stutter/flicker on NVIDIA/AMD. Can affect video playback on some systems.",
            "Deaktiviert Multiplane Overlay — ein gängiger Fix für Alt-Tab-Stottern/Flackern bei NVIDIA/AMD. Kann Video-Wiedergabe auf manchen Systemen beeinflussen.",
            "Отключает Multiplane Overlay — распространённый фикс статтеров/мерцания при Alt+Tab на NVIDIA/AMD. Может влиять на видео на некоторых системах.");
        Add("Fullscreen optimizations…", "Fullscreen-Optimierungen…", "Оптимизации полноэкранного режима…");
        Add("MPO fix…", "MPO-Fix…", "Фикс MPO…");
        Add("Search indexing…", "Such-Indizierung…", "Индексирование поиска…");
        Add("Nagle's algorithm…", "Nagle-Algorithmus…", "Алгоритм Нейгла…");

        Add("📊 System", "📊 System", "📊 Система");
        Add("System Monitor & Upgrade Tips", "System-Monitor & Upgrade-Tipps", "Монитор системы и советы по апгрейду");
        Add("Live temperatures, load and clocks from hardware sensors — plus honest upgrade hints based on the profile you picked in Setup. Values update every second while this page is open.",
            "Live-Temperaturen, Last und Taktraten von Hardware-Sensoren — plus ehrliche Upgrade-Hinweise basierend auf deinem Profil aus dem Setup. Werte aktualisieren jede Sekunde, während diese Seite offen ist.",
            "Живые температуры, нагрузка и частоты с датчиков железа — плюс честные подсказки по апгрейду из профиля в настройке. Значения обновляются каждую секунду, пока открыта эта страница.");
        Add("🌡 Live sensors", "🌡 Live-Sensoren", "🌡 Живые датчики");
        Add("Starting sensors…", "Sensoren starten…", "Запуск датчиков…");
        Add("Temperature", "Temperatur", "Температура");
        Add("Load", "Last", "Нагрузка");
        Add("Clock", "Takt", "Частота");
        Add("Power", "Leistung", "Мощность");
        Add("Hotspot", "Hotspot", "Горячая точка");
        Add("RAM load: ", "RAM-Last: ", "Нагрузка RAM: ");
        Add("   ·   App render FPS: ", "   ·   App-Render-FPS: ", "   ·   FPS рендера приложения: ");
        Add("🎮 Seeing FPS in-game", "🎮 FPS im Spiel sehen", "🎮 Как видеть FPS в игре");
        Add("AMD: press Ctrl+Shift+O in-game for the Adrenalin overlay (FPS + temps). NVIDIA: Alt+R opens the NVIDIA overlay with FPS/temps. Steam: Settings → Game → In-game FPS counter. The monitor above is for checking temps/load between sessions (Alt+Tab) — games run fullscreen, so use the driver overlay while playing.",
            "AMD: Ctrl+Shift+O im Spiel drücken für das Adrenalin-Overlay (FPS + Temps). NVIDIA: Alt+R öffnet das NVIDIA-Overlay mit FPS/Temps. Steam: Einstellungen → Spiel → FPS-Zähler im Spiel. Der Monitor oben ist zum Prüfen zwischen Sessions (Alt+Tab) — Spiele laufen im Vollbild, nutze im Spiel das Treiber-Overlay.",
            "AMD: нажми Ctrl+Shift+O в игре для оверлея Adrenalin (FPS + температуры). NVIDIA: Alt+R открывает оверлей NVIDIA с FPS/температурами. Steam: Настройки → Игра → Счётчик FPS в игре. Монитор выше — для проверки температур/нагрузки между сессиями (Alt+Tab) — игры идут на весь экран, в игре используй оверлей драйвера.");
        Add("🔼 Upgrade tips", "🔼 Upgrade-Tipps", "🔼 Советы по апгрейду");
        Add("Based on the hardware you selected in Setup. Check socket/board/RAM compatibility before buying — prices and models are examples, not ads.",
            "Basierend auf der Hardware, die du im Setup gewählt hast. Prüfe vor dem Kauf Sockel/Board/RAM-Kompatibilität — Preise und Modelle sind Beispiele, keine Werbung.",
            "На основе железа, выбранного в настройке. Перед покупкой проверь совместимость сокета/платы/памяти — цены и модели являются примерами, а не рекламой.");

        Add("☑ Select all", "☑ Alle auswählen", "☑ Выбрать все");
        Add("☑ Deselect all", "☑ Auswahl aufheben", "☑ Снять выбор");
        Add("🗑 Delete selected", "🗑 Ausgewählte löschen", "🗑 Удалить выбранное");

        Add("▶ Measure screen FPS (10s)", "▶ Bildschirm-FPS messen (10s)", "▶ Измерить FPS экрана (10с)");
        Add("Not measured yet — start a borderless/windowed game on the main monitor, then measure.",
            "Noch nicht gemessen — starte ein Borderless-/Fenster-Spiel auf dem Hauptmonitor, dann messen.",
            "Пока не замерено — запусти игру в безрамочном/оконном режиме на главном мониторе, затем измерь.");

        Add("Check updates", "Nach Updates suchen", "Проверить обновления");
        Add("● update available", "● Update verfügbar", "● доступно обновление");
        Add("Check for updates automatically on startup", "Beim Start automatisch nach Updates suchen", "Автоматически проверять обновления при запуске");

        Add("Your game plan", "Dein Spielplan", "Твой план по играм");

        // progress labels
        string[][] progressLabels = {
            new[]{"Starting…","Startet…","Запуск…"},
            new[]{"Creating Windows restore point…","Windows-Wiederherstellungspunkt wird erstellt…","Создаётся точка восстановления Windows…"},
            new[]{"Restore point done","Wiederherstellungspunkt fertig","Точка восстановления готова"},
            new[]{"Backing up your settings…","Einstellungen werden gesichert…","Бэкап настроек…"},
            new[]{"Backup done ✓","Backup fertig ✓","Бэкап готов ✓"},
            new[]{"Done ✓","Fertig ✓","Готово ✓"},
            new[]{"Applying power plan…","Stromplan wird angewendet…","Применяется план питания…"},
            new[]{"Enabling HAGS…","HAGS wird aktiviert…","Включается HAGS…"},
            new[]{"Game Mode / DVR…","Spielmodus / DVR…","Игровой режим / DVR…"},
            new[]{"Game priority (MMCSS)…","Spiele-Priorität (MMCSS)…","Приоритет игр (MMCSS)…"},
            new[]{"Latency pack…","Latenz-Paket…","Пакет задержки…"},
            new[]{"Visual effects…","Visuelle Effekte…","Визуальные эффекты…"},
            new[]{"Widgets button…","Widgets-Schaltfläche…","Кнопка виджетов…"},
            new[]{"Game Bar overlay…","Game Bar Overlay…","Оверлей Game Bar…"},
            new[]{"Background apps…","Hintergrund-Apps…","Фоновые приложения…"},
            new[]{"Fast Startup…","Schnellstart…","Быстрый запуск…"},
            new[]{"Mouse raw input…","Maus-Rohdaten…","Сырой ввод мыши…"},
            new[]{"Background services…","Hintergrunddienste…","Фоновые службы…"},
            new[]{"Privacy & bloat trim…","Privatsphäre & Bloat trimmen…","Приватность и мусор…"},
            new[]{"Verifying tweaks…","Tweaks werden verifiziert…","Проверка твиков…"},
            new[]{"Starting undo…","Undo startet…","Запуск отката…"},
            new[]{"Restoring your settings…","Einstellungen werden wiederhergestellt…","Восстановление настроек…"},
            new[]{"Restored ✓","Wiederhergestellt ✓","Восстановлено ✓"},
        };
        foreach (var row in progressLabels) Add(row[0], row[1], row[2]);

        return d;
    }

    void CaptureStaticTexts(DependencyObject root)
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is TextBlock tb && !string.IsNullOrWhiteSpace(tb.Text) && !_originals.ContainsKey(tb))
                _originals[tb] = tb.Text;
            else if (child is Button b && b.Content is string s && !string.IsNullOrWhiteSpace(s) && !_originals.ContainsKey(b))
                _originals[b] = s;
            else if (child is CheckBox cb && cb.Content is string s2 && !string.IsNullOrWhiteSpace(s2) && !_originals.ContainsKey(cb))
                _originals[cb] = s2;
            CaptureStaticTexts(child);
        }
    }

    void Lang_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is Button b && b.Tag is string lang) ApplyLanguage(lang);
        }
        catch (Exception ex)
        {
            Log($"Language switch failed ({_lang}): {ex.Message}");
            TxtFooter.Text = $"Language switch failed: {ex.Message}";
        }
    }

    void ApplyLanguage(string lang)
    {
        _lang = lang;
        _settings.Language = lang;
        SaveSettings();
        if (!_staticCaptured)
        {
            CaptureStaticTexts(this);
            _staticCaptured = true;
        }
        foreach (var kv in _originals)
        {
            var tr = Translate(kv.Value);
            if (kv.Key is TextBlock tb) tb.Text = tr;
            else if (kv.Key is Button btn) btn.Content = tr;
            else if (kv.Key is CheckBox cb) cb.Content = tr;
        }

        // long guide bodies (named elements, concise translations)
        AmdBody1.Text = L(
            "Radeon Anti-Lag: ON  ·  Radeon Boost: OFF  ·  Radeon Chill: OFF\nWait for Vertical Refresh: Always Off  ·  Frame Rate Target Control: OFF\nOpenGL Triple Buffering: OFF  ·  Texture Filtering Quality: Performance\nTessellation Mode: OFF  ·  Surface Format Optimization: ON\nRadeon Image Sharpening: ON at 70–80%  ·  Virtual Super Resolution: OFF\nFreeSync: ON (also enable Adaptive-Sync in your monitor's own menu!)\nSmart Access Memory: ON — if it says OFF, enable Resizable BAR + 4G Decoding in BIOS (worth ~5–10%).",
            "Radeon Anti-Lag: ON  ·  Radeon Boost: AUS  ·  Radeon Chill: AUS\nWait for Vertical Refresh: Always Off  ·  Frame Rate Target Control: AUS\nOpenGL Triple Buffering: AUS  ·  Texture Filtering Quality: Performance\nTessellation Mode: AUS  ·  Surface Format Optimization: ON\nRadeon Image Sharpening: ON bei 70–80%  ·  Virtual Super Resolution: AUS\nFreeSync: ON (auch Adaptive-Sync im Monitor-Menü aktivieren!)\nSmart Access Memory: ON — bei AUS im BIOS Resizable BAR + 4G Decoding aktivieren (ca. 5–10% wert).",
            "Radeon Anti-Lag: ON  ·  Radeon Boost: ВЫКЛ  ·  Radeon Chill: ВЫКЛ\nWait for Vertical Refresh: Always Off  ·  Frame Rate Target Control: ВЫКЛ\nOpenGL Triple Buffering: ВЫКЛ  ·  Texture Filtering Quality: Performance\nTessellation Mode: ВЫКЛ  ·  Surface Format Optimization: ON\nRadeon Image Sharpening: ON на 70–80%  ·  Virtual Super Resolution: ВЫКЛ\nFreeSync: ON (также включи Adaptive-Sync в меню монитора!)\nSmart Access Memory: ON — если показывает ВЫКЛ, включи Resizable BAR + 4G Decoding в BIOS (даёт ~5–10%).");
        AmdBody2.Text = L(
            "Performance → Tuning → GPU Tuning: Manual → Advanced Control\n• Max Frequency: 2500 MHz\n• GPU Voltage: 1100 mV  (start here — don't go lower on day one)\n• Memory: LEAVE STOCK — do not overclock VRAM on a weak PSU\n• Power Limit: −6%\n• Fan: ~30% @50°C, 45% @65°C, 60% @75°C (keep hotspot < 95°C)\n\nAfter several crash-free days you may try 1075 mV. Any black screen/driver timeout? Go back up one step (1125 mV). Whole-PC restart instead? Set Power Limit −10%, cap FPS at 237, and upgrade the PSU soon. Never test with FurMark on a budget PSU.",
            "Performance → Tuning → GPU Tuning: Manual → Advanced Control\n• Max Frequency: 2500 MHz\n• GPU Voltage: 1100 mV  (hier starten — am ersten Tag nicht tiefer gehen)\n• Memory: STOCK LASSEN — keine VRAM-Übertaktung bei schwachem Netzteil\n• Power Limit: −6%\n• Fan: ~30% @50°C, 45% @65°C, 60% @75°C (Hotspot < 95°C halten)\n\nNach mehreren absturzfreien Tagen kannst du 1075 mV versuchen. Blackscreen/Treiber-Timeout? Einen Schritt zurück (1125 mV). Stattdessen PC-Neustart? Power Limit −10%, FPS auf 237 deckeln und Netzteil bald upgraden. Niemals mit FurMark auf Budget-Netzteil testen.",
            "Performance → Tuning → GPU Tuning: Manual → Advanced Control\n• Max Frequency: 2500 МГц\n• GPU Voltage: 1100 мВ  (начни здесь — в первый день ниже не иди)\n• Memory: ОСТАВЬ СТОКОВОЙ — не разгоняй VRAM на слабом БП\n• Power Limit: −6%\n• Fan: ~30% @50°C, 45% @65°C, 60% @75°C (hotspot < 95°C)\n\nПосле нескольких дней без падений попробуй 1075 мВ. Чёрный экран/тайм-аут драйвера? Шаг назад (1125 мВ). Перезагрузка всего ПК? Power Limit −10%, лимит FPS 237 и скоро замени БП. Никогда не тестируй FurMark на бюджетном БП.");
        AmdBody3.Text = L(
            "• XMP Profile 1: ON (your RAM should already run its rated speed)\n• Above 4G Decoding + ReBAR: ON (enables Smart Access Memory)\n• PBO: leave Auto/Disabled on a 550W PSU. Do NOT raise PPT/TDC/EDC above stock (88W/60A/90A on a 5700X)\n• Leave C-states on Auto (helps idle power)",
            "• XMP Profile 1: ON (dein RAM sollte schon mit Nennspeed laufen)\n• Above 4G Decoding + ReBAR: ON (aktiviert Smart Access Memory)\n• PBO: Auto/Disabled bei 550W-Netzteil lassen. PPT/TDC/EDC NICHT über Stock heben (88W/60A/90A beim 5700X)\n• C-States auf Auto lassen (hilft im Idle)",
            "• XMP Profile 1: ON (память уже должна работать на номинальной скорости)\n• Above 4G Decoding + ReBAR: ON (включает Smart Access Memory)\n• PBO: оставь Auto/Disabled на БП 550Вт. НЕ поднимай PPT/TDC/EDC выше стока (88Вт/60A/90A на 5700X)\n• C-states оставь на Auto (помогает в простое)");
        NvBody1.Text = L(
            "Low Latency Mode: Ultra (global) — or Reflex in-game, see below\nMax Frame Rate: OFF (use the in-game limiter instead)\nVertical Sync: OFF globally (ON only if you use G-SYNC + cap below refresh — then cap in-game)\nPreferred Refresh Rate: Highest available\nTexture Filtering Quality: Performance\nShader Cache Size: Unlimited (stops recompute stutters; uses some SSD space)\nTriple Buffering: OFF (OpenGL only)\nSmooth Motion / Frame Generation: OFF for competitive (fake frames add latency)\nNVIDIA Overlay (Alt+Z recording): OFF if you don't record — capture hooks cost FPS\nPower Management Mode: see PSU note below",
            "Low Latency Mode: Ultra (global) — oder Reflex im Spiel, siehe unten\nMax Frame Rate: AUS (nutze stattdessen das In-Game-Limit)\nVertical Sync: global AUS (nur AN bei G-SYNC + Cap unter Refresh — dann Cap im Spiel)\nPreferred Refresh Rate: Höchste verfügbare\nTexture Filtering Quality: Performance\nShader Cache Size: Unlimited (stoppt Recompute-Stotter; nutzt etwas SSD-Platz)\nTriple Buffering: AUS (nur OpenGL)\nSmooth Motion / Frame Generation: AUS für Competitive (Fake Frames addieren Latenz)\nNVIDIA Overlay (Alt+Z Recording): AUS, wenn du nicht aufnimmst — Capture-Hooks kosten FPS\nPower Management Mode: siehe PSU-Hinweis unten",
            "Low Latency Mode: Ultra (глобально) — или Reflex в игре, см. ниже\nMax Frame Rate: ВЫКЛ (используй лимитер в игре)\nVertical Sync: глобально ВЫКЛ (ВКЛ только с G-SYNC + кап ниже частоты — тогда кап в игре)\nPreferred Refresh Rate: Максимально доступная\nTexture Filtering Quality: Performance\nShader Cache Size: Unlimited (убирает статтеры пересчёта; занимает место на SSD)\nTriple Buffering: ВЫКЛ (только OpenGL)\nSmooth Motion / Frame Generation: ВЫКЛ для соревновательных игр (фейковые кадры добавляют задержку)\nNVIDIA Overlay (запись Alt+Z): ВЫКЛ, если не записываешь — хуки захвата стоят FPS\nPower Management Mode: см. примечание по БП ниже");
        NvBody2.Text = L(
            "1. Display → Set up G-SYNC: Enable, Fullscreen mode, check both displays if you have two\n2. Monitor OSD: Adaptive-Sync / G-SYNC Compatible = ON\n3. In-game: V-Sync OFF, cap FPS 3 below your refresh (237 on 240Hz)\n4. Global V-Sync: leave OFF in the app (the cap does the work)\nNo G-SYNC panel? Just cap FPS in-game and run V-Sync OFF — tearing at 240Hz is minor.",
            "1. Display → Set up G-SYNC: Enable, Fullscreen mode, beide Displays anhaken, falls du zwei hast\n2. Monitor-OSD: Adaptive-Sync / G-SYNC Compatible = ON\n3. Im Spiel: V-Sync AUS, FPS 3 unter Refresh deckeln (237 bei 240Hz)\n4. Global V-Sync: in der App AUS lassen (das Cap macht die Arbeit)\nKein G-SYNC-Panel? Einfach FPS im Spiel deckeln und V-Sync AUS — Tearing bei 240Hz ist minimal.",
            "1. Display → Set up G-SYNC: Enable, Fullscreen mode, отметь оба дисплея, если их два\n2. Меню монитора: Adaptive-Sync / G-SYNC Compatible = ON\n3. В игре: V-Sync ВЫКЛ, лимит FPS на 3 ниже частоты (237 на 240Гц)\n4. Глобальный V-Sync: оставь ВЫКЛ в приложении (работает лимит)\nНет панели G-SYNC? Просто лимитируй FPS в игре и держи V-Sync ВЫКЛ — тиринг на 240Гц малозаметен.");
        NvBody3.Text = L(
            "Strong known-good PSU (750W+): Power Management = Prefer Maximum Performance is fine.\nWeak / unknown PSU (like a 550W Bronze): keep Power Management on Optimal,\nstock power limit, and use a VOLTAGE CURVE instead:\n• Open MSI Afterburner (or NVIDIA App OC) → Curve Editor\n• Flatten the curve at or below stock voltage — e.g. RTX 4070: ~950–1000mV @ 2600–2700MHz; RTX 4070 Ti/Super-class: ~975–1025mV @ 2650–2750MHz (start conservative, your card differs)\n• Memory: LEAVE STOCK. No power-limit increase. Ever.\n• Test in-game 2–3 sessions. Driver/black-screen crashes = raise the voltage one step.\n• Whole-PC restarts = PSU is tripping: power limit −10%, cap FPS, upgrade PSU.\nNever use FurMark/power-virus tests on a budget PSU.",
            "Starkes bekanntes Netzteil (750W+): Power Management = Prefer Maximum Performance ist okay.\nSchwaches/unbekanntes Netzteil (wie ein 550W Bronze): Power Management auf Optimal lassen,\nStock-Power-Limit behalten und stattdessen VOLTAGE CURVE nutzen:\n• MSI Afterburner öffnen (oder NVIDIA App OC) → Curve Editor\n• Curve bei oder unter Stock-Spannung abflachen — z. B. RTX 4070: ~950–1000mV @ 2600–2700MHz; RTX 4070 Ti/Super-Klasse: ~975–1025mV @ 2650–2750MHz (konservativ starten, deine Karte ist anders)\n• Memory: STOCK LASSEN. Kein Power-Limit erhöhen. Nie.\n• 2–3 Sessions im Spiel testen. Treiber-/Blackscreen-Abstürze = Spannung einen Schritt hoch.\n• PC-Neustarts = Netzteil löst aus: Power Limit −10%, FPS deckeln, Netzteil upgraden.\nNiemals FurMark/Power-Virus-Tests auf Budget-Netzteil.",
            "Мощный надёжный БП (750Вт+): Power Management = Prefer Maximum Performance подойдёт.\nСлабый/неизвестный БП (например 550Вт Bronze): держи Power Management на Optimal,\nстандартный лимит мощности и используй VOLTAGE CURVE:\n• Открой MSI Afterburner (или NVIDIA App OC) → Curve Editor\n• Выровняй кривую на уровне стокового напряжения или ниже — напр. RTX 4070: ~950–1000мВ @ 2600–2700МГц; класс RTX 4070 Ti/Super: ~975–1025мВ @ 2650–2750МГц (начинай консервативно, твоя карта отличается)\n• Memory: ОСТАВЬ СТОКОВОЙ. Никакого повышения лимита мощности. Никогда.\n• Протестируй 2–3 сессии в играх. Падения драйвера/чёрные экраны = подними напряжение на шаг.\n• Перезагрузки всего ПК = срабатывает БП: лимит −10%, кап FPS, замени БП.\nНикогда не запускай FurMark/«power virus» на бюджетном БП.");
        NvBody4.Text = L(
            "• Reflex: ON + BOOST if your FPS stays above refresh, otherwise just ON\n• DLSS: OFF for competitive native play; DLSS Quality only if you need the headroom at 1440p+. DLSS Frame Generation: OFF (latency)\n• Reflex Analyzer / PnP latency tools: nice-to-have, not required\n• NVIDIA App per-game \"Optimal Settings\" scanner: ignore it — it optimises for pretty, not FPS",
            "• Reflex: ON + BOOST, wenn deine FPS über Refresh bleiben, sonst nur ON\n• DLSS: AUS für natives Competitive-Spiel; DLSS Quality nur, wenn du den Headroom bei 1440p+ brauchst. DLSS Frame Generation: AUS (Latenz)\n• Reflex Analyzer / PnP-Latenz-Tools: nett zu haben, nicht nötig\n• NVIDIA App „Optimal Settings“-Scanner pro Spiel: ignorieren — optimiert auf hübsch, nicht auf FPS",
            "• Reflex: ON + BOOST, если FPS держится выше частоты, иначе просто ON\n• DLSS: ВЫКЛ для соревновательной игры нативно; DLSS Quality только если нужен запас на 1440p+. DLSS Frame Generation: ВЫКЛ (задержка)\n• Reflex Analyzer / инструменты PnP-задержки: приятный бонус, не обязателень\n• Сканер «Optimal Settings» в NVIDIA App по играм: игнорируй — оптимизирует под красоту, не под FPS");

        // dynamic texts refresh in the new language
        SetBusy(_busy);
        UpdateEstimator();
        RefreshStatus();
        RenderGameChips();
        UpdateGamesCount();
        RenderGamesPlan();
        RenderBackups();
        RenderUpgradeTips();
        if (_computer != null)
            TxtMonitorStatus.Text = L("● Live (updates every 1s)", "● Live (aktualisiert jede 1s)", "● Live (обновление каждую 1с)");
        RefreshVersionStrip();
        if (_updateAvailable)
        {
            TxtUpdateBadge.Text = L("● update available", "● Update verfügbar", "● доступно обновление");
            TxtUpdateBadge.Visibility = Visibility.Visible;
        }
        if (PageSystem.Visibility == Visibility.Visible) UpdateSensors();
        if (_detected)
            TxtDetectStatus.Text = L("✅ Detected! Now just confirm your PSU below.", "✅ Erkannt! Bitte nur noch dein Netzteil unten bestätigen.", "✅ Обнаружено! Теперь подтверди блок питания ниже.");

        LangEn.Style = (Style)FindResource(_lang == "en" ? "PrimaryButton" : "GhostButton");
        LangDe.Style = (Style)FindResource(_lang == "de" ? "PrimaryButton" : "GhostButton");
        LangRu.Style = (Style)FindResource(_lang == "ru" ? "PrimaryButton" : "GhostButton");
    }

    // ================= lifecycle =================
    async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        CaptureStaticTexts(this);
        _staticCaptured = true;
        LoadSettings();
        RefreshVersionStrip();
        if (_settings.Language is "de" or "ru") ApplyLanguage(_settings.Language);

        // fallbacks in case detection fails
        SetComboText(CpuCombo, "AMD Ryzen 7 5700X");
        SetComboText(GpuCombo, "AMD Radeon RX 7800 XT");
        SetComboText(RamCombo, "32GB DDR4-3200");
        SetComboText(MonitorCombo, "2560x1440 240Hz");
        SetComboText(PsuCombo, "550W — Unknown / Bronze");

        RenderGameChips();
        SetAllToggles(true);
        _presetReady = true;
        PresetBalanced.IsChecked = true;

        Log("STS Tuner started. Tip: use Setup → Detect my PC for your exact parts.");
        StartSensorSystems();
        await Task.Run(MigrateLegacyBackups);
        await EnsureBaselineAsync();
        await AutoDetectAsync();
        SyncTogglesFromSystem();
        RefreshStatus();
        UpdateEstimator();
        RenderBackups();
        var startPage = _settings.LastPage is "Setup" or "Tweaks" or "Backups" or "Amd" or "Nv" or "System" or "Games"
            ? _settings.LastPage : "Setup";
        ShowPage(startPage);
        _ = AutoCheckOnStartupAsync();
        TxtFooter.Text = "Profile loaded. Backups are stored in C:\\ProgramData\\STS Tuner\\Backups";
    }

    void SetAllToggles(bool v)
    {
        TglPower.IsChecked = v; TglHags.IsChecked = v; TglGameMode.IsChecked = v;
        TglMmcss.IsChecked = v; TglLatency.IsChecked = v; TglVisual.IsChecked = v;
        TglMouse.IsChecked = v; TglServices.IsChecked = v; TglTelemetry.IsChecked = v;
        TglWidgets.IsChecked = v; TglGameBar.IsChecked = v; TglBackgroundApps.IsChecked = v; TglFastStartup.IsChecked = v;
        StSteam.IsChecked = v; StDiscord.IsChecked = v; StRiot.IsChecked = v;
        StEpic.IsChecked = v; StBattle.IsChecked = v; StSpotify.IsChecked = v;
        StBlitz.IsChecked = v; StRoblox.IsChecked = v; StNzxt.IsChecked = v;
    }

    void SyncTogglesFromSystem()
    {
        TglHags.IsChecked = GetInt("LM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode") == 2;
        TglGameMode.IsChecked = GetInt("CU", @"Software\Microsoft\GameBar", "AutoGameModeEnabled") == 1;
        TglMmcss.IsChecked = GetInt("LM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Priority") == 6;
        TglLatency.IsChecked = GetInt("LM", @"SYSTEM\CurrentControlSet\Control\Power", "PowerThrottlingOff") == 1;
        TglVisual.IsChecked = GetInt("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting") == 2;
        TglTelemetry.IsChecked = GetInt("LM", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry") == 1;
        TglWidgets.IsChecked = GetInt("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa") == 0;
        TglGameBar.IsChecked = GetInt("CU", @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled") == 0;
        TglBackgroundApps.IsChecked = GetInt("CU", @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserModeAccessAllowed") == 0;
        TglFastStartup.IsChecked = GetInt("LM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled") == 0;
        TglAutoUpdate.IsChecked = _settings.AutoUpdateCheck;
        TglFso.IsChecked = GetInt("CU", @"System\GameConfigStore", "GameDVR_FSEBehaviorMode") == 2;
        var nagleFirst = GetNagleEntries().FirstOrDefault(e => e.Name == "TCPNoDelay");
        TglNagle.IsChecked = nagleFirst != null && GetInt(nagleFirst.Hive, nagleFirst.Path, nagleFirst.Name) == 1;
        TglSearchIndex.IsChecked = ServiceStart("WSearch") == 3;
        TglMpo.IsChecked = GetInt("LM", @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode") == 0;
        TglServices.IsChecked = (ServiceStart("SysMain") ?? 2) != 2;
        TglPower.IsChecked = ReadPerfEpp() == 0;
        var ms = GetString("CU", @"Control Panel\Mouse", "MouseSpeed");
        TglMouse.IsChecked = ms == "0";
        SetStartupCheck(StSteam, "Steam"); SetStartupCheck(StDiscord, "Discord");
        SetStartupCheck(StRiot, "RiotClient"); SetStartupCheck(StEpic, "EpicGamesLauncher");
        SetStartupCheck(StBattle, "Battle.net"); SetStartupCheck(StSpotify, "Spotify");
        SetStartupCheck(StBlitz, "com.blitz.app"); SetStartupCheck(StRoblox, "RobloxPlayerBeta");
        SetStartupCheck(StNzxt, "NZXT.CAM");
    }

    void SetStartupCheck(CheckBox cb, string runName)
    {
        var v = GetValue("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", runName);
        cb.IsChecked = v is byte[] b && b.Length > 0 && b[0] == 3;
    }

    // ================= navigation =================
    void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tag) ShowPage(tag);
    }

    void ShowPage(string tag)
    {
        PageSetup.Visibility = tag == "Setup" ? Visibility.Visible : Visibility.Collapsed;
        PageTweaks.Visibility = tag == "Tweaks" ? Visibility.Visible : Visibility.Collapsed;
        PageBackups.Visibility = tag == "Backups" ? Visibility.Visible : Visibility.Collapsed;
        PageAmd.Visibility = tag == "Amd" ? Visibility.Visible : Visibility.Collapsed;
        PageNv.Visibility = tag == "Nv" ? Visibility.Visible : Visibility.Collapsed;
        PageSystem.Visibility = tag == "System" ? Visibility.Visible : Visibility.Collapsed;
        PageGames.Visibility = tag == "Games" ? Visibility.Visible : Visibility.Collapsed;

        var sel = (Style)FindResource("NavButtonSelected");
        var norm = (Style)FindResource("NavButton");
        NavSetup.Style = tag == "Setup" ? sel : norm;
        NavTweaks.Style = tag == "Tweaks" ? sel : norm;
        NavBackups.Style = tag == "Backups" ? sel : norm;
        NavAmd.Style = tag == "Amd" ? sel : norm;
        NavNv.Style = tag == "Nv" ? sel : norm;
        NavSystem.Style = tag == "System" ? sel : norm;
        NavGames.Style = tag == "Games" ? sel : norm;

        if (tag == "Tweaks") { RefreshStatus(); PageTweaks.ScrollToTop(); }
        if (tag == "Backups") { RenderBackups(); PageBackups.ScrollToTop(); }
        if (tag == "Games") { RenderGamesPlan(); PageGames.ScrollToTop(); }
        if (tag == "Amd") PageAmd.ScrollToTop();
        if (tag == "Nv") PageNv.ScrollToTop();
        if (tag == "System") { PageSystem.ScrollToTop(); UpdateSensors(); RenderUpgradeTips(); }
        if (tag == "Setup") PageSetup.ScrollToTop();

        _settings.LastPage = tag;
        SaveSettings();
    }

    // ================= logging / busy =================
    void Log(string msg)
    {
        void Write()
        {
            LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\n");
            LogBox.ScrollToEnd();
            TxtFooter.Text = msg;
        }
        if (Dispatcher.CheckAccess()) Write(); else Dispatcher.Invoke(Write);
    }

    void SetBusy(bool busy)
    {
        _busy = busy;
        ApplyBtn.IsEnabled = !busy;
        UndoBtn.IsEnabled = !busy;
        BtnManualBackup.IsEnabled = !busy;
        DetectBtn.IsEnabled = !busy;
        SelAllBtn.IsEnabled = !busy;
        UpdateDeleteBtn();
        ApplyBtn.Content = busy
            ? L("⏳  Working… (backup first!)", "⏳  Arbeitet… (Backup zuerst!)", "⏳  Работает… (сначала бэкап!)")
            : L("⚡  APPLY TWEAKS", "⚡  TWEAKS ANWENDEN", "⚡  ПРИМЕНИТЬ ТВИКИ");
    }

    DateTime _progressStart = DateTime.MinValue;
    readonly HashSet<string> _selectedBackupDirs = new(StringComparer.OrdinalIgnoreCase);

    void SetProgress(int pct, string label)
    {
        void Write()
        {
            if (pct <= 0) _progressStart = DateTime.Now;
            ApplyProgressPanel.Visibility = Visibility.Visible;
            ApplyProgress.Value = pct;
            string eta = "";
            if (pct >= 100) eta = " · done ✓";
            else if (pct >= 10 && _progressStart != DateTime.MinValue)
            {
                double elapsed = (DateTime.Now - _progressStart).TotalSeconds;
                if (elapsed > 2)
                {
                    double remaining = elapsed / (pct / 100.0) - elapsed;
                    if (remaining >= 1) eta = $" · ≈{Math.Ceiling(remaining)}s left";
                }
            }
            ApplyProgressText.Text = $"{Translate(label)}  ·  {pct}%{eta}";
        }
        if (Dispatcher.CheckAccess()) Write(); else Dispatcher.Invoke(Write);
    }

    void HideProgressDelayed()
    {
        _ = Task.Delay(1800).ContinueWith(_ =>
        {
            try { Dispatcher.Invoke(() => ApplyProgressPanel.Visibility = Visibility.Collapsed); } catch { }
        });
    }

    // ================= registry helpers =================
    static RegistryKey Root(string hive) => hive == "LM" ? Registry.LocalMachine : Registry.CurrentUser;

    static object? GetValue(string hive, string path, string name)
    {
        try
        {
            using var k = Root(hive).OpenSubKey(path);
            if (k == null) return null;
            try { _ = k.GetValueKind(name); }
            catch { return null; }
            return k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }
        catch { return null; }
    }

    static int? GetInt(string hive, string path, string name)
    {
        var v = GetValue(hive, path, name);
        if (v is int i) return i;
        if (v is long l) return (int)l;
        if (v is string s && int.TryParse(s, out var p)) return p;
        return null;
    }

    static string? GetString(string hive, string path, string name)
    {
        var v = GetValue(hive, path, name);
        return v?.ToString();
    }

    static void SetReg(string hive, string path, string name, object value, RegistryValueKind kind)
    {
        using var k = Root(hive).CreateSubKey(path, true);
        k.SetValue(name, value, kind);
    }

    static void SetDword(string hive, string path, string name, int v) =>
        SetReg(hive, path, name, v, RegistryValueKind.DWord);

    static int? ServiceStart(string svc)
    {
        return GetInt("LM", $@"SYSTEM\CurrentControlSet\Services\{svc}", "Start");
    }

    // ================= process helpers =================
    static string RunCmd(string file, params string[] args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = file,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi);
        if (p == null) return "";
        var t1 = p.StandardOutput.ReadToEndAsync();
        var t2 = p.StandardError.ReadToEndAsync();
        p.WaitForExit();
        try { return (t1.Result + t2.Result).Trim(); } catch { return ""; }
    }

    static bool RunCmdTimeout(string file, int timeoutMs, params string[] args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = file,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi);
        if (p == null) return false;
        var t1 = p.StandardOutput.ReadToEndAsync();
        var t2 = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(timeoutMs))
        {
            try { p.Kill(); } catch { }
            return false;
        }
        try { _ = t1.Result; _ = t2.Result; } catch { }
        return p.ExitCode == 0;
    }

    static string RunPowerShell(string script)
    {
        return RunCmd("powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", script);
    }

    static int? ReadPerfEpp()
    {
        try
        {
            var output = RunCmd("powercfg", "/qh", "SCHEME_CURRENT", "SUB_PROCESSOR");
            var lines = output.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim() == "GUID Alias: PERFEPP")
                {
                    for (int j = i + 1; j < Math.Min(i + 8, lines.Length); j++)
                    {
                        var m = Regex.Match(lines[j], @"Current AC Power Setting Index:\s*0x([0-9a-fA-F]+)");
                        if (m.Success) return Convert.ToInt32(m.Groups[1].Value, 16);
                    }
                }
            }
        }
        catch { }
        return null;
    }

    // ================= detection =================
    async void Detect_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        SetBusy(true);
        try { await AutoDetectAsync(); }
        finally { SetBusy(false); }
    }

    async Task AutoDetectAsync()
    {
        TxtDetectStatus.Text = L("Detecting…", "Erkennung läuft…", "Определение…");
        Log("Detecting your hardware…");
        var data = await Task.Run(() =>
        {
            var script =
                "$cpu=((Get-CimInstance Win32_Processor | Select-Object -First 1).Name).Trim();" +
                "$vcs=@(Get-CimInstance Win32_VideoController);" +
                "$bad=@('parsec','virtual','indirect','remote','basic display');" +
                "$phys=@($vcs | Where-Object { $n=$_.Name; $isBad=$false; foreach($b in $bad){ if($n -like \"*$b*\"){$isBad=$true} }; -not $isBad });" +
                "if($phys.Count -eq 0){ $phys=$vcs };" +
                "$vc=$phys | Sort-Object { [uint64]$_.AdapterRAM } -Descending | Select-Object -First 1;" +
                "if(-not $vc -and $vcs.Count -gt 0){ $vc=$vcs[0] };" +
                "$gpu=if($vc){$vc.Name}else{''};" +
                "$cs=Get-CimInstance Win32_ComputerSystem;" +
                "$ramGB=[math]::Round($cs.TotalPhysicalMemory/1GB);" +
                "$mem=Get-CimInstance Win32_PhysicalMemory | Select-Object -First 1;" +
                "$monVc=$vcs | Where-Object { $_.CurrentHorizontalResolution } | Sort-Object { [int64]$_.CurrentHorizontalResolution * [int64]$_.CurrentRefreshRate } -Descending | Select-Object -First 1;" +
                "if(-not $monVc){ $monVc=$vc };" +
                "$mon=''; if($monVc -and $monVc.CurrentHorizontalResolution){ $mon=\"$($monVc.CurrentHorizontalResolution)x$($monVc.CurrentVerticalResolution) $($monVc.CurrentRefreshRate)Hz\" };" +
                "\"CPU=$cpu\"; \"GPU=$gpu\"; \"RAMGB=$ramGB\"; \"RAMSPEED=$($mem.ConfiguredClockSpeed)\"; \"MON=$mon\"";
            return RunPowerShell(script);
        });

        string? cpu = null, gpu = null, mon = null;
        int ramGb = 0, ramSpeed = 0;
        foreach (var line in data.Split('\n').Select(s => s.Trim()))
        {
            if (line.StartsWith("CPU=")) cpu = line[4..].Trim();
            else if (line.StartsWith("GPU=")) gpu = line[4..].Trim();
            else if (line.StartsWith("RAMGB=")) int.TryParse(line[6..], out ramGb);
            else if (line.StartsWith("RAMSPEED=")) int.TryParse(line[9..], out ramSpeed);
            else if (line.StartsWith("MON=")) mon = line[4..].Trim();
        }

        bool ok = false;
        if (!string.IsNullOrWhiteSpace(cpu)) { SetComboText(CpuCombo, CleanName(cpu)); ok = true; }
        if (!string.IsNullOrWhiteSpace(gpu) && !IsVirtualAdapter(gpu)) { SetComboText(GpuCombo, CleanName(gpu).Replace("GeForce ", "")); ok = true; }
        if (ramGb > 0)
        {
            var kind = ramSpeed >= 4800 ? "DDR5" : "DDR4";
            SetComboText(RamCombo, $"{ramGb}GB {kind}-{ramSpeed}");
            ok = true;
        }
        if (!string.IsNullOrWhiteSpace(mon) && char.IsDigit(mon[0])) { SetComboText(MonitorCombo, mon); ok = true; }

        _detected = ok;
        TxtDetectStatus.Text = ok
            ? L("✅ Detected! Now just confirm your PSU below.", "✅ Erkannt! Bitte nur noch dein Netzteil unten bestätigen.", "✅ Обнаружено! Теперь подтверди блок питания ниже.")
            : L("Detection failed — pick manually below.", "Erkennung fehlgeschlagen — unten manuell auswählen.", "Не удалось определить — выбери вручную ниже.");
        Log(ok ? $"Detected: {ComboText(CpuCombo)} · {ComboText(GpuCombo)} · {ComboText(RamCombo)} · {ComboText(MonitorCombo)}"
               : "Auto-detect returned nothing (WMI issue). Manual dropdowns still work.");
        UpdateEstimator();
        RenderGamesPlan();
    }

    static bool IsVirtualAdapter(string name)
    {
        var l = name.ToLowerInvariant();
        return l.Contains("parsec") || l.Contains("virtual") || l.Contains("indirect") || l.Contains("remote") || l.Contains("basic display");
    }

    static string CleanName(string s)
    {
        s = Regex.Replace(s, @"\(R\)|\(TM\)|\(C\)", "");
        s = Regex.Replace(s, @"\s+", " ").Trim();
        s = Regex.Replace(s, @"CPU$", "").Trim();
        return s;
    }

    static void SetComboText(ComboBox combo, string text)
    {
        foreach (ComboBoxItem item in combo.Items)
        {
            if ((item.Content?.ToString() ?? "") == text) { combo.SelectedItem = item; return; }
        }
        // Fuzzy: pick the longest existing entry that is a prefix of the detected
        // name (or vice versa) — keeps detected parts inside the sorted list
        // instead of appending a duplicate at the bottom.
        ComboBoxItem? best = null;
        int bestLen = 11; // require a meaningful prefix match
        foreach (ComboBoxItem item in combo.Items)
        {
            var c = item.Content?.ToString() ?? "";
            if (c.Length <= bestLen) continue;
            if (text.StartsWith(c, StringComparison.OrdinalIgnoreCase) || c.StartsWith(text, StringComparison.OrdinalIgnoreCase))
            {
                best = item;
                bestLen = c.Length;
            }
        }
        if (best != null) { combo.SelectedItem = best; return; }
        combo.Items.Add(new ComboBoxItem { Content = text });
        combo.SelectedIndex = combo.Items.Count - 1;
    }

    static string ComboText(ComboBox combo)
    {
        if (combo.SelectedItem is ComboBoxItem item) return item.Content?.ToString() ?? "";
        return combo.Text ?? "";
    }

    // ================= estimator / safety =================
    void Hardware_Changed(object sender, RoutedEventArgs e)
    {
        UpdateEstimator();
    }

    static int EstimateCpuWatts(string t)
    {
        t = t.ToLowerInvariant();
        if (t.Contains("14900")) return 150;
        if (t.Contains("14700")) return 125;
        if (t.Contains("13600") || t.Contains("12600") || t.Contains("14600")) return 125;
        if (t.Contains("9950")) return 170;
        if (t.Contains("285k")) return 150;
        if (t.Contains("265k") || t.Contains("245k")) return 125;
        if (t.Contains("x3d")) return 120;
        if (t.Contains("9700k")) return 95;
        if (t.Contains("9600k")) return 95;
        if (t.Contains("9700") || t.Contains("9600")) return 65;
        if (t.Contains("5950")) return 140;
        if (t.Contains("5900")) return 105;
        if (t.Contains("13900") || t.Contains("12900")) return 150;
        if (t.Contains("13700") || t.Contains("12700")) return 125;
        if (t.Contains("11600k") || t.Contains("10600k")) return 125;
        if (t.Contains("9900")) return 125;
        if (t.Contains("3600x")) return 95;
        if (t.Contains("2700x")) return 105;
        if (t.Contains("5700g") || t.Contains("5600g")) return 65;
        if (t.Contains("3600")) return 65;
        if (t.Contains("2600")) return 65;
        if (t.Contains("5500")) return 65;
        if (t.Contains("3100") || t.Contains("3200g")) return 65;
        if (t.Contains("11400") || t.Contains("10400")) return 65;
        if (t.Contains("10100") || t.Contains("13100") || t.Contains("9100") || t.Contains("9400")) return 60;
        if (t.Contains("7950")) return 170;
        if (t.Contains("7800x3d") || t.Contains("5800x3d")) return 120;
        if (t.Contains("5800x")) return 110;
        if (t.Contains("7700")) return 105;
        if (t.Contains("7600")) return 90;
        if (t.Contains("5700x")) return 90;
        if (t.Contains("5600")) return 65;
        if (t.Contains("12400") || t.Contains("13400") || t.Contains("14400")) return 65;
        if (t.Contains("7500f")) return 65;
        if (t.Contains("12100")) return 60;
        return 105;
    }

    static int EstimateGpuWatts(string t)
    {
        t = t.ToLowerInvariant();
        if (t.Contains("uhd graphics") || t.Contains("iris") || t.Contains("integrated")) return 15;
        if (t.Contains("5090")) return 575;
        if (t.Contains("5080")) return 360;
        if (t.Contains("5070 ti")) return 300;
        if (t.Contains("9070 xt")) return 304;
        if (t.Contains("9070")) return 220;
        if (t.Contains("5060 ti")) return 180;
        if (t.Contains("5060")) return 145;
        if (t.Contains("b580")) return 190;
        if (t.Contains("7700 xt")) return 245;
        if (t.Contains("7900 gre")) return 260;
        if (t.Contains("7600 xt")) return 190;
        if (t.Contains("7600")) return 165;
        if (t.Contains("3080 ti")) return 350;
        if (t.Contains("3080")) return 320;
        if (t.Contains("2080 ti")) return 250;
        if (t.Contains("2080 super")) return 215;
        if (t.Contains("2080")) return 215;
        if (t.Contains("2070 super")) return 215;
        if (t.Contains("2070")) return 175;
        if (t.Contains("2060 super")) return 185;
        if (t.Contains("2060")) return 160;
        if (t.Contains("1080 ti")) return 250;
        if (t.Contains("1080")) return 180;
        if (t.Contains("1070 ti")) return 180;
        if (t.Contains("1070")) return 150;
        if (t.Contains("1060")) return 120;
        if (t.Contains("1660 ti") || t.Contains("1660 super")) return 125;
        if (t.Contains("1650 super")) return 100;
        if (t.Contains("3050")) return 130;
        if (t.Contains("vega 64")) return 295;
        if (t.Contains("vega 56")) return 210;
        if (t.Contains("5700 xt")) return 225;
        if (t.Contains("5700")) return 180;
        if (t.Contains("5600 xt")) return 150;
        if (t.Contains("5500 xt")) return 130;
        if (t.Contains("580")) return 185;
        if (t.Contains("4090")) return 450;
        if (t.Contains("7900 xtx")) return 355;
        if (t.Contains("4080")) return 320;
        if (t.Contains("7900 xt")) return 315;
        if (t.Contains("6800 xt")) return 300;
        if (t.Contains("4070 ti")) return 285;
        if (t.Contains("7800 xt")) return 263;
        if (t.Contains("6800")) return 250;
        if (t.Contains("6750")) return 250;
        if (t.Contains("6700")) return 230;
        if (t.Contains("3070 ti")) return 290;
        if (t.Contains("3070")) return 220;
        if (t.Contains("5070")) return 250;
        if (t.Contains("4070")) return 200;
        if (t.Contains("4060 ti")) return 165;
        if (t.Contains("3060 ti")) return 200;
        if (t.Contains("3060")) return 170;
        if (t.Contains("a770") || t.Contains("a750")) return 225;
        if (t.Contains("6650")) return 120;
        if (t.Contains("6600")) return 132;
        if (t.Contains("1660")) return 120;
        if (t.Contains("1650")) return 75;
        return 220;
    }

    int GpuTier()
    {
        var t = (ComboText(GpuCombo) ?? "").ToLowerInvariant();
        if (t.Contains("4090") || t.Contains("4080") || t.Contains("7900 xtx") || t.Contains("5090") || t.Contains("5080")) return 5;
        if (t.Contains("7800 xt") || t.Contains("7900 xt") || t.Contains("7900 gre") || t.Contains("7700 xt") || t.Contains("9070") || t.Contains("4070") || t.Contains("6800") || t.Contains("5070") || t.Contains("3080") || t.Contains("2080 ti")) return 4;
        if (t.Contains("6750") || t.Contains("6700") || t.Contains("3070") || t.Contains("4060 ti") || t.Contains("5060 ti") || t.Contains("b580") || t.Contains("2080") || t.Contains("2070") || t.Contains("1080 ti") || t.Contains("5700 xt") || t.Contains("vega 64") || t.Contains("7600 xt")) return 3;
        if (t.Contains("6650") || t.Contains("6600") || t.Contains("3060") || t.Contains("5060") || t.Contains("2060") || t.Contains("1660 ti") || t.Contains("1070") || t.Contains("5600 xt") || t.Contains("vega 56") || t.Contains("7600")) return 2;
        if (t.Contains("1660") || t.Contains("1650") || t.Contains("6500") || t.Contains("1060") || t.Contains("5500 xt") || t.Contains("580") || t.Contains("uhd graphics") || t.Contains("iris")) return 1;
        return 3;
    }

    void UpdateEstimator()
    {
        try
        {
            var cpuW = EstimateCpuWatts(ComboText(CpuCombo) ?? "");
            var gpuW = EstimateGpuWatts(ComboText(GpuCombo) ?? "");
            _estimatedWatts = cpuW + gpuW + 70;
            _recommendedPsu = (int)(Math.Ceiling(_estimatedWatts * 1.45 / 50.0) * 50);

            var monText = ComboText(MonitorCombo) ?? "";
            var hzMatch = Regex.Match(monText, @"(\d+)\s*Hz");
            _refreshHz = hzMatch.Success && int.TryParse(hzMatch.Groups[1].Value, out var hz) && hz > 0 ? hz : 240;

            var psuText = ComboText(PsuCombo) ?? "";
            var psuMatch = Regex.Match(psuText, @"(\d{3,4})");
            int? psuW = psuMatch.Success && int.TryParse(psuMatch.Groups[1].Value, out var pw) ? pw : null;
            // "Unknown / Bronze" and "not sure" count as unknown quality.
            // A named-brand Bronze (e.g. "750W — Bronze (known brand)") is judged on wattage alone.
            bool qualityUnknown = psuText.IndexOf("Unknown", StringComparison.OrdinalIgnoreCase) >= 0
                               || psuText.IndexOf("not sure", StringComparison.OrdinalIgnoreCase) >= 0
                               || psuW == null;

            _safetyLocked = qualityUnknown || psuW == null || psuW < _recommendedPsu;

            TxtPowerEstimate.Text = L($"≈ {_estimatedWatts}W gaming · recommended {_recommendedPsu}W+",
                $"≈ {_estimatedWatts}W beim Spielen · empfohlen {_recommendedPsu}W+",
                $"≈ {_estimatedWatts}Вт в играх · рекомендуется {_recommendedPsu}Вт+");
            PowerBar.Maximum = Math.Max(1000, _recommendedPsu * 1.2);
            PowerBar.Value = _estimatedWatts;

            if (_safetyLocked)
            {
                var psuLabel = psuW == null ? L("unknown", "unbekannt", "неизвестно") : psuW + "W";
                var qualLabel = qualityUnknown ? L(", unknown/bronze", ", unbekannt/Bronze", ", неизвестный/bronze") : "";
                TxtSafetyNote.Text = L(
                    $"⚠️ Safety Mode ON — Extreme preset locked. Your PSU ({psuLabel}{qualLabel}) is below the ~{_recommendedPsu}W comfort zone for this CPU+GPU, or its quality is unknown. Balanced tweaks are still fine (they barely draw extra power), but use the undervolt guide and an FPS cap instead of raising power limits. A 750W+ Gold PSU unlocks Extreme.",
                    $"⚠️ Sicherheitsmodus AN — Extreme-Preset gesperrt. Dein Netzteil ({psuLabel}{qualLabel}) liegt unter der ~{_recommendedPsu}W-Komfortzone für diese CPU+GPU, oder seine Qualität ist unbekannt. Balanced-Tweaks sind weiterhin okay (kaum Mehrverbrauch), aber nutze Undervolt-Anleitung und FPS-Cap statt Power-Limits zu erhöhen. Ein 750W+ Gold-Netzteil schaltet Extreme frei.",
                    $"⚠️ Режим безопасности ВКЛ — пресет Extreme заблокирован. Твой БП ({psuLabel}{qualLabel}) ниже комфортной зоны ~{_recommendedPsu}Вт для этой связки CPU+GPU, либо его качество неизвестно. Сбалансированные твики по-прежнему подходят (почти без доп. мощности), но используй андервольт и кап FPS вместо повышения лимитов. БП 750Вт+ Gold разблокирует Extreme.");
                PowerCard.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
                SideSafetyText.Text = L("ON — Extreme locked 🔒", "AN — Extreme gesperrt 🔒", "ВКЛ — Extreme заблокирован 🔒");
                TxtAmdSafety.Text = L("⚠️ PSU Safety Mode is ON for your profile: do the undervolt (1100mV) FIRST. Do not raise the GPU power limit. Cap heavy games just under your refresh rate.",
                    "⚠️ PSU-Sicherheitsmodus ist für dein Profil AN: zuerst Undervolt (1100mV). GPU-Power-Limit nicht erhöhen. Schwere Spiele knapp unter Refresh-Rate deckeln.",
                    "⚠️ Режим безопасности БП включён для твоего профиля: сначала андервольт (1100мВ). Не повышай лимит мощности GPU. Капи тяжёлые игры чуть ниже частоты обновления.");
                TxtNvSafety.Text = L("⚠️ PSU Safety Mode is ON: set Power Management to Optimal (not Maximum Performance), keep the power limit stock, and cap heavy games just under your refresh rate. The voltage curve below is the safe way to cut power.",
                    "⚠️ PSU-Sicherheitsmodus ist AN: Power Management auf Optimal setzen (nicht Maximum Performance), Stock-Power-Limit behalten und schwere Spiele knapp unter Refresh-Rate deckeln. Die Voltage Curve unten ist der sichere Weg, Strom zu sparen.",
                    "⚠️ Режим безопасности БП включён: поставь Power Management на Optimal (не Maximum Performance), держи стоковый лимит и капи тяжёлые игры чуть ниже частоты. Кривая напряжения ниже — безопасный способ снизить мощность.");
                ExtremeNote.Text = L("🔒 Extreme is locked while Safety Mode is on. Pick a 750W+ known-brand PSU in Setup to unlock it.",
                    "🔒 Extreme ist gesperrt, solange der Sicherheitsmodus an ist. Wähle im Setup ein 750W+-Netzteil einer bekannten Marke, um es freizuschalten.",
                    "🔒 Extreme заблокирован, пока включён режим безопасности. Выбери в настройках надёжный БП на 750Вт+, чтобы разблокировать.");
            }
            else
            {
                TxtSafetyNote.Text = L($"✅ Comfortable headroom: ~{_estimatedWatts}W estimated load on a {psuW}W PSU (recommended {_recommendedPsu}W+). All presets unlocked.",
                    $"✅ Komfortabler Spielraum: ~{_estimatedWatts}W geschätzte Last auf einem {psuW}W-Netzteil (empfohlen {_recommendedPsu}W+). Alle Presets freigeschaltet.",
                    $"✅ Комфортный запас: ~{_estimatedWatts}Вт расчётной нагрузки на БП {psuW}Вт (рекомендуется {_recommendedPsu}Вт+). Все пресеты разблокированы.");
                PowerCard.BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x6B, 0x3F));
                SideSafetyText.Text = L("OFF — all presets unlocked ✅", "AUS — alle Presets freigeschaltet ✅", "ВЫКЛ — все пресеты разблокированы ✅");
                TxtAmdSafety.Text = L("Your PSU has comfortable headroom for this hardware. The undervolt is still recommended — same FPS, less heat and noise.",
                    "Dein Netzteil hat komfortabel Spielraum für diese Hardware. Undervolt bleibt empfohlen — gleiche FPS, weniger Hitze und Lärm.",
                    "Твоему БП хватает запаса с запасом для этого железа. Андервольт всё равно рекомендуется — тот же FPS, меньше тепла и шума.");
                TxtNvSafety.Text = L("Your PSU has comfortable headroom for this hardware. Prefer Maximum Performance is fine here; the voltage curve still buys quieter/cooler gaming if you want it.",
                    "Dein Netzteil hat komfortabel Spielraum für diese Hardware. Prefer Maximum Performance ist hier okay; die Voltage Curve bringt bei Wunsch ruhigeres/kühleres Spielen.",
                    "Твоему БП хватает запаса для этого железа. Prefer Maximum Performance здесь подойдёт; кривая напряжения по желанию даст более тихую/прохладную игру.");
                ExtremeNote.Text = "";
            }
            SidePowerText.Text = L($"Load ≈{_estimatedWatts}W · Rec. {_recommendedPsu}W+",
                                 $"Last ≈{_estimatedWatts}W · Empf. {_recommendedPsu}W+",
                                 $"Нагрузка ≈{_estimatedWatts}Вт · Рекоменд. {_recommendedPsu}Вт+") +
                                 ((ComboText(RamCombo) ?? "").Contains("2666") ? L(" · RAM note: 2666MHz usually = XMP off, enable it in BIOS for free FPS.", " · RAM-Hinweis: 2666MHz heißt meist XMP aus — im BIOS für gratis FPS aktivieren.", " · Память: 2666МГц обычно = XMP выкл, включи в BIOS для бесплатного FPS.") : "");

            PresetExtreme.IsEnabled = !_safetyLocked;
            if (_safetyLocked && PresetExtreme.IsChecked == true)
            {
                _presetReady = false;
                PresetBalanced.IsChecked = true;
                _presetReady = true;
            }

            RenderUpgradeTips();
        }
        catch { }
    }

    int CapHeavy => _refreshHz >= 60 ? _refreshHz - 3 : _refreshHz;
    int CapEsports => _refreshHz >= 200 ? 300 : _refreshHz;

    // ================= games =================
    void RenderGameChips()
    {
        GamesGrid.Children.Clear();
        var style = (Style)FindResource("PickCard");
        var headerStyle = (Style)FindResource("SectionHead");
        foreach (var category in CategoryOrder)
        {
            var inCat = GameDefs.Where(g => g.Category == category).ToList();
            if (inCat.Count == 0) continue;

            var header = new TextBlock
            {
                Text = CategoryDisplay(category).ToUpperInvariant(),
                Style = headerStyle,
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF)),
                Margin = new Thickness(0, 14, 0, 8)
            };
            GamesGrid.Children.Add(header);

            var grid = new UniformGrid { Columns = 4 };
            foreach (var def in inCat)
            {
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = def.Name, FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });
                sp.Children.Add(new TextBlock { Text = def.Sub, FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(0xAB, 0xAB, 0xB8)), TextWrapping = TextWrapping.Wrap });
                var cb = new CheckBox
                {
                    Style = style,
                    Content = sp,
                    Tag = def.Name,
                    IsChecked = _selectedGames.Contains(def.Name)
                };
                cb.Checked += GameChip_Changed;
                cb.Unchecked += GameChip_Changed;
                grid.Children.Add(cb);
            }
            GamesGrid.Children.Add(grid);
        }
        UpdateGamesCount();
    }

    void GameChip_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox cb && cb.Tag is string name)
        {
            if (cb.IsChecked == true) _selectedGames.Add(name); else _selectedGames.Remove(name);
            UpdateGamesCount();
            RenderGamesPlan();
        }
    }

    void UpdateGamesCount()
    {
        TxtGamesCount.Text = L($"· {_selectedGames.Count} selected", $"· {_selectedGames.Count} ausgewählt", $"· выбрано {_selectedGames.Count}");
        TxtGamesSubtitle.Text = _selectedGames.Count == 0
            ? L("Nothing selected yet — go to Setup and tap your games.", "Noch nichts ausgewählt — gehe zu Setup und tippe deine Spiele an.", "Пока ничего не выбрано — открой «Настройка» и отметь игры.")
            : L($"Settings for your {_selectedGames.Count} game(s), tuned for {_refreshHz}Hz + your PSU profile. Copy any preset straight into the game.",
                $"Einstellungen für deine {_selectedGames.Count} Spiel(e), abgestimmt auf {_refreshHz}Hz + dein PSU-Profil. Kopiere jedes Preset direkt ins Spiel.",
                $"Настройки для твоих {_selectedGames.Count} игр(ы), под {_refreshHz}Гц + твой профиль БП. Копируй любой пресет прямо в игру.");
    }

    string CategoryDisplay(string cat)
    {
        return cat switch
        {
            "Tactical FPS" => L("Tactical FPS", "Taktische FPS", "Тактические FPS"),
            "Hero & Arena FPS" => L("Hero & Arena FPS", "Helden- & Arena-FPS", "Герои и арена FPS"),
            "Battle Royale & Extraction" => L("Battle Royale & Extraction", "Battle Royale & Extraktion", "Battle Royale и добыча"),
            "Survival & Sandbox" => L("Survival & Sandbox", "Überleben & Sandbox", "Выживание и песочница"),
            "Sports & Racing" => L("Sports & Racing", "Sport & Rennen", "Спорт и гонки"),
            "Fighters" => L("Fighters", "Kampfspiele", "Файтинги"),
            "MOBA, MMO & Strategy" => L("MOBA, MMO & Strategy", "MOBA, MMO & Strategie", "MOBA, MMO и стратегии"),
            "Co-op & Casual" => L("Co-op & Casual", "Koop & Casual", "Кооп и казуальные"),
            _ => cat
        };
    }

    string VendorName()
    {
        var t = ComboText(GpuCombo).ToLowerInvariant();
        if (t.Contains("nvidia") || t.Contains("geforce") || t.Contains("rtx") || t.Contains("gtx")) return "NVIDIA";
        if (t.Contains("amd") || t.Contains("radeon")) return "AMD Radeon";
        if (t.Contains("intel") || t.Contains("arc")) return "Intel Arc";
        return "your GPU";
    }

    string LatencyLine()
    {
        return VendorName() switch
        {
            "NVIDIA" => L("Latency: NVIDIA Reflex ON in-game (+Boost only if FPS stays above refresh). Frame Generation OFF for competitive.",
                "Latenz: NVIDIA Reflex im Spiel ON (+Boost nur, wenn FPS über Refresh bleibt). Frame Generation AUS für Competitive.",
                "Задержка: NVIDIA Reflex ON в игре (+Boost только если FPS выше частоты). Frame Generation ВЫКЛ для соревновательных игр."),
            "AMD Radeon" => L("Latency: Radeon Anti-Lag ON (Anti-Lag+ only where listed and stable). Frame generation OFF for competitive.",
                "Latenz: Radeon Anti-Lag ON (Anti-Lag+ nur wo gelistet und stabil). Frame Generation AUS für Competitive.",
                "Задержка: Radeon Anti-Lag ON (Anti-Lag+ только где указан и стабилен). Frame Generation ВЫКЛ для соревновательных игр."),
            "Intel Arc" => L("Latency: XeSS Frame Generation OFF for competitive. V-Sync OFF, cap FPS in-game.",
                "Latenz: XeSS Frame Generation AUS für Competitive. V-Sync AUS, FPS im Spiel deckeln.",
                "Задержка: XeSS Frame Generation ВЫКЛ для соревновательных игр. V-Sync ВЫКЛ, кап FPS в игре."),
            _ => L("Latency: enable your GPU vendor's low-latency mode in-game (Reflex / Anti-Lag). Frame generation OFF for competitive.",
                "Latenz: Aktiviere den Low-Latency-Modus deines GPU-Herstellers im Spiel (Reflex / Anti-Lag). Frame Generation AUS für Competitive.",
                "Задержка: включи игровой режим низкой задержки производителя GPU (Reflex / Anti-Lag). Frame Generation ВЫКЛ для соревновательных игр.")
        };
    }

    string RenderLine()
    {
        var mon = ComboText(MonitorCombo);
        int tier = GpuTier();
        var resMatch = Regex.Match(mon ?? "", @"(\d+)x(\d+)");
        int resW = resMatch.Success && int.TryParse(resMatch.Groups[1].Value, out var rw) ? rw : 2560;
        if (resW >= 3840)
        {
            return tier >= 5
                ? L($"Render at {mon}: 100% for esports titles, ~85% (FSR/DLSS Quality) for heavy games — even top-tier cards feel 4K in Apex/COD.",
                    $"Render bei {mon}: 100% für Esports-Titel, ~85% (FSR/DLSS Quality) für schwere Spiele — selbst Top-Karten spüren 4K in Apex/COD.",
                    $"Рендер на {mon}: 100% для киберспортивных игр, ~85% (FSR/DLSS Quality) для тяжёлых — даже топовые карты чувствуют 4K в Apex/COD.")
                : L($"Render at {mon}: 100% only for esports titles; use FSR/DLSS Quality (~85% render) or a lower in-game resolution for heavy games — native 4K competitive needs a top-tier GPU.",
                    $"Render bei {mon}: 100% nur für Esports-Titel; FSR/DLSS Quality (~85% Render) oder niedrigere In-Game-Auflösung für schwere Spiele — natives 4K-Competitive braucht eine Top-GPU.",
                    $"Рендер на {mon}: 100% только для киберспортивных игр; FSR/DLSS Quality (~85% рендера) или меньшее разрешение в игре для тяжёлых — нативное 4K для соревнований требует топовой GPU.");
        }
        if (tier >= 4) return L($"Render: native 100% at {mon} — your GPU tier has headroom, keep it sharp.",
            $"Render: nativ 100% bei {mon} — deine GPU-Klasse hat Spielraum, scharf bleiben.",
            $"Рендер: нативные 100% на {mon} — у твоего класса GPU есть запас, держи чёткость.");
        if (tier == 3) return L($"Render: native 100% with the competitive preset first at {mon}; only drop in-game render scale to ~90% if dips go under target.",
            $"Render: erst nativ 100% mit Competitive-Preset bei {mon}; In-Game-Render-Skala nur auf ~90% senken, wenn Dips unter das Ziel fallen.",
            $"Рендер: сначала нативные 100% с соревновательным пресетом на {mon}; снижай масштаб рендера в игре до ~90% только если просадки ниже цели.");
        if (tier == 2) return L($"Render: use 1080p or 85–90% in-game render scale — native {mon} will dip in heavy scenes on this tier.",
            $"Render: 1080p oder 85–90% In-Game-Render-Skala nutzen — natives {mon} wird auf dieser Klasse in schweren Szenen dippen.",
            $"Рендер: используй 1080p или масштаб рендера в игре 85–90% — нативное {mon} будет проседать в тяжёлых сценах на этом классе.");
        return L($"Render: use 1080p / ~75% render scale — 160+ at native {mon} is unrealistic for heavy titles on this GPU tier.",
            $"Render: 1080p / ~75% Render-Skala nutzen — 160+ bei nativem {mon} ist für schwere Titel auf dieser GPU-Klasse unrealistisch.",
            $"Рендер: используй 1080p / масштаб ~75% — 160+ на нативном {mon} нереалистично для тяжёлых игр на этом классе GPU.");
    }

    string FpsBadge(GameDef def, out SolidColorBrush color)
    {
        if (def.Name == "Roblox")
        {
            color = new SolidColorBrush(Color.FromRgb(0xFF, 0xB0, 0x20));
            return L("⚠️ 60 FPS HARD CAP", "⚠️ 60 FPS HARTES LIMIT", "⚠️ ЛИМИТ 60 FPS");
        }
        int tier = GpuTier();
        if (tier >= 4)
        {
            color = new SolidColorBrush(Color.FromRgb(0x2B, 0xD5, 0x76));
            return L("160+ FPS LIKELY ✅", "160+ FPS WAHRSCHEINLICH ✅", "160+ FPS ВЕРОЯТНО ✅");
        }
        if (tier == 3)
        {
            color = new SolidColorBrush(Color.FromRgb(0xFF, 0xB0, 0x20));
            return def.Heavy
                ? L("160+ POSSIBLE — MAY DIP ⚠️", "160+ MÖGLICH — KANN DIPPEN ⚠️", "160+ ВОЗМОЖНО — МОГУТ БЫТЬ ПРОСАДКИ ⚠️")
                : L("160+ FPS LIKELY ✅", "160+ FPS WAHRSCHEINLICH ✅", "160+ FPS ВЕРОЯТНО ✅");
        }
        if (tier == 2)
        {
            color = new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x93));
            return def.Heavy
                ? L("160+ HARD AT 1440P — USE 1080P ⚠️", "160+ SCHWER BEI 1440P — 1080P NUTZEN ⚠️", "160+ ТЯЖЕЛО НА 1440P — ИСПОЛЬЗУЙ 1080P ⚠️")
                : L("160+ POSSIBLE AT 1080P ⚠️", "160+ MÖGLICH BEI 1080P ⚠️", "160+ ВОЗМОЖНО НА 1080P ⚠️");
        }
        color = new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x93));
        return L("160+ NEEDS LOW RES / OLD-CARD LIMITS ⚠️", "160+ BRAUCHT NIEDRIGE AUFLÖSUNG / ALTE KARTE ⚠️", "160+ НУЖНО НИЗКОЕ РАЗРЕШЕНИЕ / СТАРАЯ КАРТА ⚠️");
    }

    void RenderGamesPlan()
    {
        try
        {
            GamesPlanPanel.Children.Clear();
            var cardStyle = (Style)FindResource("Card");
            var selected = GameDefs
                .Select((g, i) => new { Game = g, Idx = i })
                .Where(x => _selectedGames.Contains(x.Game.Name))
                .OrderBy(x => CategoryOrder.IndexOf(x.Game.Category))
                .ThenBy(x => x.Idx)
                .Select(x => x.Game)
                .ToList();
            if (selected.Count == 0)
            {
                var empty = new Border { Style = cardStyle };
                empty.Child = new TextBlock { Text = L("No games selected yet. Go to Setup Profile and tap the games you play.", "Noch keine Spiele ausgewählt. Gehe zu Setup Profile und tippe die Spiele an, die du spielst.", "Игры пока не выбраны. Открой «Настройка» и отметь свои игры."), Foreground = new SolidColorBrush(Color.FromRgb(0x9B, 0x9B, 0xA8)), FontSize = 14 };
                GamesPlanPanel.Children.Add(empty);
                return;
            }

            // Universal card — computed from YOUR gpu tier / monitor / PSU profile
            var universal = new Border { Style = cardStyle, BorderBrush = new SolidColorBrush(Color.FromRgb(0x73, 0x73, 0x73)) };
            var usp = new StackPanel();
            usp.Children.Add(new TextBlock { Text = L("⚡ Universal competitive setup (from your profile)", "⚡ Universelles Competitive-Setup (aus deinem Profil)", "⚡ Универсальная соревновательная настройка (из твоего профиля)"), FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8) });
            var syncName = VendorName() == "NVIDIA" ? "G-SYNC" : "FreeSync";
            var universalText =
                L($"• Fullscreen Exclusive where available (borderless/windowed costs latency)\n• V-Sync OFF everywhere — {syncName} + the in-game cap handles tearing\n• {LatencyLine()}\n• {RenderLine()}\n• Caps on your {_refreshHz}Hz panel: heavy games {CapHeavy} FPS · esports/CPU-bound {CapEsports} FPS",
                  $"• Fullscreen Exclusive, wo verfügbar (Borderless/Windowed kostet Latenz)\n• V-Sync überall AUS — {syncName} + In-Game-Cap regelt Tearing\n• {LatencyLine()}\n• {RenderLine()}\n• Caps auf deinem {_refreshHz}Hz-Panel: schwere Spiele {CapHeavy} FPS · Esports/CPU-limitiert {CapEsports} FPS",
                  $"• Полноэкранный исключительный режим, где доступен (безрамочный/оконный добавляет задержку)\n• V-Sync везде ВЫКЛ — {syncName} + кап в игре решают тиринг\n• {LatencyLine()}\n• {RenderLine()}\n• Капы на твоей {_refreshHz}Гц панели: тяжёлые игры {CapHeavy} FPS · киберспорт/CPU-bound {CapEsports} FPS") +
                (_safetyLocked ? L("\n• PSU Safety Mode is ON: stock GPU power limit — the cap matters more than a few % of clocks.",
                    "\n• PSU-Sicherheitsmodus ist AN: Stock-GPU-Power-Limit — das Cap zählt mehr als ein paar % Takt.",
                    "\n• Режим безопасности БП включён: стоковый лимит мощности GPU — кап важнее пары процентов частот.") : "");
            usp.Children.Add(new TextBlock { Text = universalText, FontSize = 13.5, Foreground = new SolidColorBrush(Color.FromRgb(0xD8, 0xD8, 0xE2)), TextWrapping = TextWrapping.Wrap });
            universal.Child = usp;
            GamesPlanPanel.Children.Add(universal);

            foreach (var def in selected)
            {
                var badgeText = FpsBadge(def, out var badgeColor);
                var cap = def.Heavy ? CapHeavy : CapEsports;
                var settings = def.Settings.Replace("{CAP_H}", CapHeavy.ToString()).Replace("{CAP_E}", CapEsports.ToString());
                var dynLines = new List<string> { LatencyLine(), RenderLine() };
                if (_safetyLocked) dynLines.Add(L("PSU Safety: keep the GPU power limit stock (undervolt / voltage-curve guide) — power spikes matter more than small clock gains.",
                    "PSU-Sicherheit: GPU-Power-Limit auf Stock lassen (Undervolt-/Voltage-Curve-Anleitung) — Power-Spikes zählen mehr als kleine Taktgewinne.",
                    "Безопасность БП: держи стоковый лимит мощности GPU (гайд по андервольту/кривой) — всплески мощности важнее малого прироста частот."));
                var fullText = $"{def.Name}\n{settings}\n{string.Join("\n", dynLines)}\nFPS cap suggestion: {cap}";

                var sp = new StackPanel();
                var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
                head.Children.Add(new TextBlock { Text = def.Name, FontSize = 19, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
                var badge = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1B, 0x24)),
                    BorderBrush = badgeColor,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(9, 3, 9, 3),
                    Margin = new Thickness(12, 2, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                badge.Child = new TextBlock { Text = badgeText, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = badgeColor };
                head.Children.Add(badge);
                sp.Children.Add(head);
                sp.Children.Add(new TextBlock { Text = settings, FontSize = 13.5, Foreground = new SolidColorBrush(Color.FromRgb(0xD8, 0xD8, 0xE2)), TextWrapping = TextWrapping.Wrap });
                foreach (var dyn in dynLines)
                {
                    sp.Children.Add(new TextBlock
                    {
                        Text = dyn,
                        FontSize = 12.5,
                        Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0xC9, 0xC9)),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 4, 0, 0)
                    });
                }
                sp.Children.Add(new TextBlock
                {
                    Text = L($"🎯 FPS cap: {cap}  (heavier games sit just under your {_refreshHz}Hz for FreeSync/G-SYNC + PSU safety)",
                        $"🎯 FPS-Cap: {cap}  (schwere Spiele knapp unter deinen {_refreshHz}Hz für FreeSync/G-SYNC + PSU-Sicherheit)",
                        $"🎯 Кап FPS: {cap}  (тяжёлые игры чуть ниже твоих {_refreshHz}Гц для FreeSync/G-SYNC + безопасности БП)"),
                    FontSize = 12.5,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xD4, 0xD4, 0xD4)),
                    Margin = new Thickness(0, 8, 0, 0)
                });
                var copyBtn = new Button
                {
                    Content = L("⧉  Copy these settings", "⧉  Diese Einstellungen kopieren", "⧉  Копировать эти настройки"),
                    Style = (Style)FindResource("GhostButton"),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 10, 0, 0),
                    Tag = fullText
                };
                copyBtn.Click += CopyGame_Click;
                sp.Children.Add(copyBtn);

                var card = new Border { Style = cardStyle, Child = sp };
                GamesPlanPanel.Children.Add(card);
            }
        }
        catch { }
    }

    void CopyGame_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is Button b && b.Tag is string text)
            {
                Clipboard.SetText(text);
                TxtFooter.Text = "Settings copied to clipboard — paste them into your game's notes/chat to yourself.";
                Log("Copied a game preset to the clipboard.");
            }
        }
        catch { }
    }

    // ================= preset =================
    void Preset_Checked(object sender, RoutedEventArgs e)
    {
        if (!_presetReady) return;
        if (PresetExtreme.IsChecked == true && _safetyLocked)
        {
            ExtremeNote.Text = L("🔒 Locked by PSU Safety Mode. Balanced is selected instead.", "🔒 Durch PSU-Sicherheitsmodus gesperrt. Balanced ist stattdessen gewählt.", "🔒 Заблокировано режимом безопасности БП. Выбран Balanced.");
            PresetBalanced.IsChecked = true;
            return;
        }
        if (PresetSafe.IsChecked == true)
        {
            TglPower.IsChecked = true; TglHags.IsChecked = false; TglGameMode.IsChecked = true;
            TglMmcss.IsChecked = false; TglLatency.IsChecked = false; TglVisual.IsChecked = true;
            TglMouse.IsChecked = true; TglServices.IsChecked = false; TglTelemetry.IsChecked = false;
            TglWidgets.IsChecked = false; TglGameBar.IsChecked = false; TglBackgroundApps.IsChecked = false; TglFastStartup.IsChecked = false;
            TglFso.IsChecked = false; TglNagle.IsChecked = false; TglSearchIndex.IsChecked = false; TglMpo.IsChecked = false;
            Log("Preset: Safe (power, Game Mode, visuals, mouse, startup).");
        }
        else if (PresetBalanced.IsChecked == true)
        {
            SetAllToggles(true);
            TglFso.IsChecked = false; TglNagle.IsChecked = false; TglSearchIndex.IsChecked = false; TglMpo.IsChecked = false;
            Log("Preset: Balanced (recommended).");
        }
        else if (PresetExtreme.IsChecked == true)
        {
            SetAllToggles(true);
            TglFso.IsChecked = true; TglNagle.IsChecked = true; TglSearchIndex.IsChecked = true; TglMpo.IsChecked = true;
            Log("Preset: Extreme (Balanced + SysMain fully disabled).");
        }
    }

    // ================= status pills =================
    static void SetPill(Border pill, TextBlock text, bool ok, string label)
    {
        text.Text = (ok ? "● " : "○ ") + label;
        text.Foreground = ok ? new SolidColorBrush(Color.FromRgb(0x7D, 0xF0, 0xA8)) : new SolidColorBrush(Color.FromRgb(0xC9, 0xC9, 0xD4));
        pill.BorderBrush = ok ? new SolidColorBrush(Color.FromRgb(0x1E, 0x6B, 0x3F)) : new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x44));
    }

    void RefreshStatus()
    {
        try
        {
            SetPill(PillPower, PillPowerText, ReadPerfEpp() == 0, L("Power: Ultimate lean", "Strom: Ultimate pur", "Питание: Ultimate lean"));
            SetPill(PillHags, PillHagsText, GetInt("LM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode") == 2, "HAGS");
            bool gm = GetInt("CU", @"Software\Microsoft\GameBar", "AutoGameModeEnabled") == 1 && GetInt("CU", @"System\GameConfigStore", "GameDVR_Enabled") == 0;
            SetPill(PillGameMode, PillGameModeText, gm, L("Game Mode + DVR off", "Spielmodus + DVR aus", "Игровой режим + DVR выкл"));
            SetPill(PillMmcss, PillMmcssText, GetInt("LM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Priority") == 6, L("Game priority", "Spiele-Priorität", "Приоритет игр"));
            SetPill(PillVisual, PillVisualText, GetInt("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting") == 2, L("Visual effects", "Visuelle Effekte", "Визуальные эффекты"));
            int? sm = ServiceStart("SysMain");
            SetPill(PillSysMain, PillSysMainText, sm != 2, $"SysMain ({(sm == 3 ? L("Manual", "Manuell", "Вручную") : sm == 4 ? L("Disabled", "Deaktiviert", "Отключено") : L("Auto", "Automatisch", "Авто"))})");
            var sv = GetValue("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", "Steam");
            SetPill(PillStartup, PillStartupText, sv is byte[] b && b.Length > 0 && b[0] == 3, L("Steam autostart", "Steam-Autostart", "Автозапуск Steam"));
        }
        catch { }
    }

    // ================= snapshots / backups =================
    static string PrettifyProfile(string profile)
    {
        try
        {
            var parts = new List<string>();
            foreach (var raw in profile.Split('|'))
            {
                var part = raw.Trim();
                var eq = part.IndexOf('=');
                if (eq <= 0) { if (part.Length > 0) parts.Add(part); continue; }
                var key = part[..eq].Trim();
                var val = part[(eq + 1)..].Trim();
                if (key is "Est" or "Rec" or "SafetyLocked") continue;
                if (key == "Games") val = val.Trim('[', ']');
                if (val.Length > 0) parts.Add(val);
            }
            return string.Join("  ·  ", parts);
        }
        catch { return profile; }
    }

    static string Sanitize(string s)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '-');
        s = s.Trim();
        return string.IsNullOrWhiteSpace(s) ? "backup" : s;
    }

    string GetProfileString()
    {
        return $"CPU={ComboText(CpuCombo)} | GPU={ComboText(GpuCombo)} | RAM={ComboText(RamCombo)} | Monitor={ComboText(MonitorCombo)} | PSU={ComboText(PsuCombo)} | Est={_estimatedWatts}W Rec={_recommendedPsu}W SafetyLocked={_safetyLocked} | Games=[{string.Join(",", _selectedGames)}]";
    }

    static List<ManagedEntry> GetNagleEntries()
    {
        var list = new List<ManagedEntry>();
        try
        {
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Ethernet &&
                    ni.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211)
                    continue;
                var guid = ni.Id;
                if (!guid.StartsWith("{")) guid = "{" + guid + "}";
                var path = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + guid;
                list.Add(new ManagedEntry("LM", path, "TcpAckFrequency"));
                list.Add(new ManagedEntry("LM", path, "TCPNoDelay"));
            }
        }
        catch { }
        return list;
    }

    SnapshotData CaptureSnapshot(string label, string kind, string profile)
    {
        var data = new SnapshotData { Label = label, Kind = kind, Created = DateTime.Now, Profile = profile, PerfEppAc = ReadPerfEpp() };
        foreach (var e in Managed.Concat(GetNagleEntries()))
        {
            var snap = new RegSnap { Hive = e.Hive, Path = e.Path, Name = e.Name, Exists = false, Kind = "", Value = null };
            try
            {
                using var k = Root(e.Hive).OpenSubKey(e.Path);
                if (k != null)
                {
                    try
                    {
                        var vk = k.GetValueKind(e.Name);
                        var v = k.GetValue(e.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                        snap.Exists = true;
                        snap.Kind = vk.ToString();
                        snap.Value = vk switch
                        {
                            RegistryValueKind.Binary => v is byte[] bytes ? Convert.ToBase64String(bytes) : null,
                            RegistryValueKind.MultiString => v is string[] arr ? string.Join("\u001f", arr) : v?.ToString(),
                            RegistryValueKind.DWord => (v is int iv ? iv : Convert.ToInt32(v)).ToString(CultureInfo.InvariantCulture),
                            RegistryValueKind.QWord => (v is long lv ? lv : Convert.ToInt64(v)).ToString(CultureInfo.InvariantCulture),
                            _ => v?.ToString()
                        };
                    }
                    catch { }
                }
            }
            catch { }
            data.Registry.Add(snap);
        }
        foreach (var svc in ManagedServices)
            data.Services.Add(new SvcSnap { Name = svc, Start = ServiceStart(svc) });
        return data;
    }

    void WriteSnapshot(string dir, SnapshotData data, bool exportRegs, Action<int>? exportPct = null)
    {
        Directory.CreateDirectory(dir);
        var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path.Combine(dir, "snapshot.json"), json);
        File.WriteAllText(Path.Combine(dir, "manifest.json"), json);
        File.WriteAllText(Path.Combine(dir, "profile.txt"), data.Profile);
        var sb = new StringBuilder();
        sb.AppendLine($"Label: {data.Label}");
        sb.AppendLine($"Kind: {data.Kind}");
        sb.AppendLine($"Created: {data.Created:G}");
        sb.AppendLine($"Profile: {data.Profile}");
        foreach (var s in data.Services) sb.AppendLine($"Service {s.Name}: Start={s.Start}");
        File.WriteAllText(Path.Combine(dir, "services-and-info.txt"), sb.ToString());

        if (exportRegs)
        {
            var exportKeys = new List<ManagedEntry>();
            var seen = new HashSet<string>();
            foreach (var e in Managed)
            {
                var key = e.Hive + "|" + e.Path;
                if (seen.Add(key)) exportKeys.Add(e);
            }
            int idx = 0;
            foreach (var e in exportKeys)
            {
                idx++;
                var hk = e.Hive == "LM" ? "HKLM" : "HKCU";
                var file = Path.Combine(dir, $"reg-{idx:D2}-{Sanitize(e.Path)}.reg");
                try { RunCmd("reg", "export", $"{hk}\\{e.Path}", file, "/y"); } catch { }
                exportPct?.Invoke(exportKeys.Count == 0 ? 100 : (int)(100.0 * idx / exportKeys.Count));
            }
        }
        else
        {
            File.WriteAllText(Path.Combine(dir, "README.txt"),
                "This baseline was created from the known pre-tweak defaults (tweaks were already detected on this PC). snapshot.json is authoritative; .reg exports were skipped on purpose.");
        }
        File.WriteAllText(Path.Combine(dir, "DONE.txt"), DateTime.Now.ToString("G"));
    }

    async Task<string?> CreateSnapshotAsync(string label, string kind, Action<int, string>? progress = null, int pStart = 0, int pEnd = 100)
    {
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var dirName = $"{stamp}-{Sanitize(label)}-{Guid.NewGuid().ToString("N")[..6]}";
        var finalDir = Path.Combine(_backupRoot, dirName);
        var tmpDir = finalDir + ".tmp-" + Guid.NewGuid().ToString("N")[..6];
        try
        {
            Directory.CreateDirectory(_backupRoot);
            var profile = GetProfileString(); // UI thread only — WPF controls can't be read from Task.Run
            await Task.Run(() =>
            {
                progress?.Invoke(pStart, "Backing up your settings…");
                var data = CaptureSnapshot(label, kind, profile);
                WriteSnapshot(tmpDir, data, exportRegs: true,
                    exportPct: pct => progress?.Invoke(pStart + (pEnd - pStart) * pct / 100, "Backing up your settings…"));
                Directory.Move(tmpDir, finalDir);
                progress?.Invoke(pEnd, "Backup done ✓");
            });
            // Retention: keep newest 10 snapshots; Original Baseline is always kept.
            try
            {
                var snaps = ListBackups().Where(b => b.Data.Kind != "Baseline").OrderByDescending(b => b.Data.Created).ToList();
                foreach (var old in snaps.Skip(10))
                {
                    try { Directory.Delete(old.Dir, true); Log($"Pruned old backup (keeping newest 10): {Path.GetFileName(old.Dir)}"); } catch { }
                }
            }
            catch { }

            Log($"Backup created: {kind} — {label}");
            return finalDir;
        }
        catch (Exception ex)
        {
            Log($"⚠️ Backup FAILED ({ex.Message}). Nothing was changed.");
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
            return null;
        }
    }

    void MigrateLegacyBackups()
    {
        // Older builds stored backups under "FPS BOOST" / "160FPS Tuner". Copy them to the
        // STS Tuner folder so nobody loses their Original Baseline in a rename.
        try
        {
            if (File.Exists(Path.Combine(BaselineDir, "snapshot.json"))) return;
            var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            foreach (var legacyName in new[] { "FPS BOOST", "160FPS Tuner" })
            {
                var legacyRoot = Path.Combine(programData, legacyName, "Backups");
                if (!Directory.Exists(legacyRoot)) continue;
                Directory.CreateDirectory(_backupRoot);
                foreach (var file in Directory.GetFiles(legacyRoot, "*", SearchOption.AllDirectories))
                {
                    var rel = Path.GetRelativePath(legacyRoot, file);
                    var dest = Path.Combine(_backupRoot, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    if (!File.Exists(dest)) File.Copy(file, dest);
                }
                if (File.Exists(Path.Combine(BaselineDir, "snapshot.json"))) break;
            }
            Log("Migrated your existing backups from an older app folder.");
        }
        catch (Exception ex)
        {
            Log("Backup migration skipped: " + ex.Message);
        }
    }

    async Task EnsureBaselineAsync()
    {
        try
        {
            if (File.Exists(Path.Combine(BaselineDir, "snapshot.json")))
            {
                Log("Original Baseline backup found — your way-back point is safe.");
                return;
            }
            Directory.CreateDirectory(_backupRoot);
            Log("Creating your Original Baseline backup in the background (one-time)…");

            int score = 0;
            if (GetInt("LM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode") == 2) score++;
            if (GetInt("CU", @"System\GameConfigStore", "GameDVR_Enabled") == 0) score++;
            if (GetInt("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting") == 2) score++;
            if (GetInt("LM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness") == 0) score++;

            var tmpDir = BaselineDir + ".tmp-" + Guid.NewGuid().ToString("N")[..6];
            var profile = GetProfileString(); // UI thread only
            await Task.Run(() =>
            {
                SnapshotData data;
                bool export;
                if (score >= 3)
                {
                    data = BuildDefaultBaselineData(profile);
                    export = false;
                }
                else
                {
                    data = CaptureSnapshot("Original Baseline", "Baseline", profile);
                    export = true;
                }
                data.Label = "Original Baseline";
                data.Kind = "Baseline";
                WriteSnapshot(tmpDir, data, exportRegs: export);
                Directory.Move(tmpDir, BaselineDir);
            });
            Log(score >= 3
                ? "Original Baseline created from pre-tweak defaults (tweaks were already active on this PC, so the current settings were NOT saved as 'original')."
                : "Original Baseline created from your current (untouched) settings.");
        }
        catch (Exception ex)
        {
            Log($"⚠️ Could not create the Original Baseline: {ex.Message}. Apply will still back up before changing anything.");
        }
    }

    SnapshotData BuildDefaultBaselineData(string profile)
    {
        var d = new SnapshotData
        {
            Label = "Original Baseline",
            Kind = "Baseline",
            Created = DateTime.Now,
            Profile = profile + " | baseline source: known pre-tweak defaults",
            PerfEppAc = 10
        };
        void V(string hive, string path, string name, string kind, string? val)
            => d.Registry.Add(new RegSnap { Hive = hive, Path = path, Name = name, Exists = val != null, Kind = val == null ? "" : kind, Value = val });
        void Absent(string hive, string path, string name) => V(hive, path, name, "", null);
        void Dw(string hive, string path, string name, int val) => V(hive, path, name, "DWord", val.ToString(CultureInfo.InvariantCulture));

        Absent("LM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode");
        Dw("CU", @"Software\Microsoft\GameBar", "AllowAutoGameMode", 1);
        Dw("CU", @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1);
        Dw("CU", @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0);
        Dw("CU", @"Software\Microsoft\GameBar", "GamepadNexusChordEnabled", 0);
        Absent("CU", @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserModeAccessAllowed");
        Dw("LM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 1);
        Dw("CU", @"System\GameConfigStore", "GameDVR_Enabled", 1);
        Dw("CU", @"System\GameConfigStore", "GameDVR_FSEBehaviorMode", 0);
        Dw("CU", @"System\GameConfigStore", "GameDVR_HonorUserFSEBehaviorMode", 0);
        Dw("LM", @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 2);
        V("CU", @"Control Panel\Keyboard", "KeyRepeatDelay", "String", "400");
        V("CU", @"Control Panel\Keyboard", "KeyRepeatRate", "String", "31");
        Absent("LM", @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode");
        Absent("CU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled");
        Absent("LM", @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode");
        Absent("CU", @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled");
        Dw("LM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness", 20);
        Dw("LM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NetworkThrottlingIndex", 10);
        Dw("LM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Priority", 2);
        Dw("LM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "GPU Priority", 8);
        V("LM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Scheduling Category", "String", "Medium");
        Absent("LM", @"SYSTEM\CurrentControlSet\Control\Power", "PowerThrottlingOff");
        Absent("LM", @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests");
        Dw("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 3);
        Dw("CU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1);
        Dw("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 0);
        Absent("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa");
        Absent("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarMn");
        Absent("CU", @"Control Panel\Desktop", "UserPreferencesMask");
        Absent("CU", @"Control Panel\Desktop", "MenuShowDelay");
        Absent("CU", @"Control Panel\Desktop", "DragFullWindows");
        V("CU", @"Control Panel\Mouse", "MouseSpeed", "String", "0");
        V("CU", @"Control Panel\Mouse", "MouseThreshold1", "String", "0");
        V("CU", @"Control Panel\Mouse", "MouseThreshold2", "String", "0");
        Absent("LM", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry");
        Absent("CU", @"Software\Microsoft\AdvertisingInfo", "Enabled");
        Absent("CU", @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled");
        foreach (var n in new[] { "SilentInstalledAppsEnabled", "PreInstalledAppsEnabled", "OemPreInstalledAppsEnabled", "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled", "SubscribedContent-338393Enabled", "SubscribedContent-310093Enabled" })
            Absent("CU", @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", n);
        Absent("LM", @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed");
        Absent("LM", @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities");
        Absent("LM", @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities");
        Absent("LM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot");
        Absent("CU", @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot");

        var startupPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        void Startup(string app, byte first)
        {
            var bytes = new byte[12]; bytes[0] = first;
            d.Registry.Add(new RegSnap { Hive = "CU", Path = startupPath, Name = app, Exists = true, Kind = "Binary", Value = Convert.ToBase64String(bytes) });
        }
        Startup("Steam", 2);
        Startup("Discord", 3); Startup("RiotClient", 3); Startup("EpicGamesLauncher", 3);
        Startup("Battle.net", 3); Startup("Spotify", 3); Startup("com.blitz.app", 3);
        Startup("RobloxPlayerBeta", 3);
        Absent("CU", startupPath, "NZXT.CAM");

        foreach (var e in GetNagleEntries())
            d.Registry.Add(new RegSnap { Hive = e.Hive, Path = e.Path, Name = e.Name, Exists = false, Kind = "", Value = null });
        d.Services.Add(new SvcSnap { Name = "SysMain", Start = 2 });
        d.Services.Add(new SvcSnap { Name = "dmwappushservice", Start = 3 });
        d.Services.Add(new SvcSnap { Name = "WSearch", Start = 2 });
        return d;
    }

    SnapshotData? ReadSnapshot(string dir)
    {
        try
        {
            var f = Path.Combine(dir, "snapshot.json");
            if (!File.Exists(f)) return null;
            return JsonSerializer.Deserialize<SnapshotData>(File.ReadAllText(f));
        }
        catch { return null; }
    }

    void RestoreData(SnapshotData data, Action<int, string>? progress = null, int pStart = 45, int pEnd = 85)
    {
        // Older snapshots may miss keys added by newer app versions. Fill those gaps
        // with known pre-tweak defaults so a restore is always complete.
        try
        {
            var defaults = BuildDefaultBaselineData("");
            var have = new HashSet<string>(data.Registry.Select(r => $"{r.Hive}|{r.Path}|{r.Name}"));
            foreach (var d in defaults.Registry)
            {
                if (!have.Contains($"{d.Hive}|{d.Path}|{d.Name}"))
                    data.Registry.Add(d);
            }
        }
        catch { }

        for (int ri = 0; ri < data.Registry.Count; ri++)
        {
            var r = data.Registry[ri];
            if (progress != null && data.Registry.Count > 0)
                progress(pStart + (pEnd - pStart) * ri / data.Registry.Count, "Restoring your settings…");
            try
            {
                if (!r.Exists)
                {
                    using var k = Root(r.Hive).OpenSubKey(r.Path, true);
                    if (k != null) { try { k.DeleteValue(r.Name, false); } catch { } }
                    continue;
                }
                object value;
                RegistryValueKind kind;
                switch (r.Kind)
                {
                    case "DWord": kind = RegistryValueKind.DWord; value = int.Parse(r.Value ?? "0", CultureInfo.InvariantCulture); break;
                    case "QWord": kind = RegistryValueKind.QWord; value = long.Parse(r.Value ?? "0", CultureInfo.InvariantCulture); break;
                    case "Binary": kind = RegistryValueKind.Binary; value = r.Value == null ? Array.Empty<byte>() : Convert.FromBase64String(r.Value); break;
                    case "MultiString": kind = RegistryValueKind.MultiString; value = (r.Value ?? "").Split('\u001f'); break;
                    case "ExpandString": kind = RegistryValueKind.ExpandString; value = r.Value ?? ""; break;
                    default: kind = RegistryValueKind.String; value = r.Value ?? ""; break;
                }
                SetReg(r.Hive, r.Path, r.Name, value, kind);
            }
            catch (Exception ex) { Log($"Restore skipped {r.Hive}\\{r.Path}\\{r.Name}: {ex.Message}"); }
        }

        foreach (var s in data.Services)
        {
            if (s.Start == null) continue;
            var mode = s.Start.Value switch { 2 => "auto", 3 => "demand", 4 => "disabled", _ => "demand" };
            try { RunCmd("sc", "config", s.Name, "start=", mode); } catch { }
            try { RunCmd("sc", s.Start.Value == 2 ? "start" : "stop", s.Name); } catch { }
        }

        if (data.PerfEppAc.HasValue)
        {
            try { RunCmd("powercfg", "/setacvalueindex", "SCHEME_CURRENT", "SUB_PROCESSOR", "PERFEPP", data.PerfEppAc.Value.ToString()); RunCmd("powercfg", "/setactive", "SCHEME_CURRENT"); } catch { }
        }
    }

    List<(string Dir, SnapshotData Data)> ListBackups()
    {
        var list = new List<(string, SnapshotData)>();
        try
        {
            if (!Directory.Exists(_backupRoot)) return list;
            foreach (var dir in Directory.GetDirectories(_backupRoot))
            {
                if (dir.Contains(".tmp-")) continue;
                var data = ReadSnapshot(dir);
                if (data != null) list.Add((dir, data));
            }
        }
        catch { }
        return list
            .OrderByDescending(x => x.Item2.Kind == "Baseline" ? 1 : 0)
            .ThenByDescending(x => x.Item2.Created)
            .ToList();
    }

    void RenderBackups()
    {
        try
        {
            BackupList.Children.Clear();
            var cardStyle = (Style)FindResource("Card");
            var backups = ListBackups();
            if (backups.Count == 0)
            {
                var b = new Border { Style = cardStyle };
                b.Child = new TextBlock { Text = L("No backups yet. The Original Baseline and the first pre-Apply snapshot appear here automatically.", "Noch keine Sicherungen. Die Original-Baseline und der erste Pre-Apply-Snapshot erscheinen hier automatisch.", "Бэкапов пока нет. Оригинальный baseline и первый снимок перед применением появятся здесь автоматически."), Foreground = new SolidColorBrush(Color.FromRgb(0x9B, 0x9B, 0xA8)), FontSize = 14, TextWrapping = TextWrapping.Wrap };
                BackupList.Children.Add(b);
                UpdateDeleteBtn();
                return;
            }
            _selectedBackupDirs.IntersectWith(backups.Select(b => b.Dir));
            foreach (var (dir, data) in backups)
            {
                bool isBaseline = data.Kind == "Baseline";
                var sp = new StackPanel();
                var head = new StackPanel { Orientation = Orientation.Horizontal };
                if (!isBaseline)
                {
                    var selCb = new CheckBox
                    {
                        Style = (Style)FindResource("ToggleSwitch"),
                        IsChecked = _selectedBackupDirs.Contains(dir),
                        Tag = dir,
                        Margin = new Thickness(0, 0, 10, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    selCb.Checked += BackupSelect_Changed;
                    selCb.Unchecked += BackupSelect_Changed;
                    head.Children.Add(selCb);
                }
                head.Children.Add(new TextBlock { Text = isBaseline ? "🛡  " : "📦  ", FontSize = 16 });
                head.Children.Add(new TextBlock { Text = data.Label, FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
                var badge = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x26, 0x26, 0x26)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(8, 2, 8, 2),
                    Margin = new Thickness(10, 1, 0, 0)
                };
                badge.Child = new TextBlock { Text = data.Kind.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF)) };
                head.Children.Add(badge);
                sp.Children.Add(head);
                sp.Children.Add(new TextBlock
                {
                    Text = $"{data.Created:G}" + (string.IsNullOrWhiteSpace(data.Profile) ? "" : $"\n{PrettifyProfile(data.Profile)}"),
                    Style = (Style)FindResource("SmallMuted"),
                    Margin = new Thickness(0, 6, 0, 0)
                });
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
                var restoreBtn = new Button
                {
                    Content = isBaseline
                        ? L("↩  Restore to Original", "↩  Zum Original wiederherstellen", "↩  Восстановить оригинал")
                        : L("↩  Restore this backup", "↩  Dieses Backup wiederherstellen", "↩  Восстановить этот бэкап"),
                    Style = (Style)FindResource("PrimaryButton"),
                    Tag = dir,
                    Padding = new Thickness(14, 8, 14, 8)
                };
                restoreBtn.Click += RestoreBackup_Click;
                row.Children.Add(restoreBtn);
                if (!isBaseline)
                {
                    var delBtn = new Button
                    {
                        Content = L("Delete", "Löschen", "Удалить"),
                        Style = (Style)FindResource("GhostButton"),
                        Tag = dir,
                        Margin = new Thickness(10, 0, 0, 0),
                        Padding = new Thickness(14, 8, 14, 8)
                    };
                    delBtn.Click += DeleteBackup_Click;
                    row.Children.Add(delBtn);
                }
                else
                {
                    row.Children.Add(new TextBlock { Text = L("Baseline can never be deleted by the app.", "Baseline kann von der App nie gelöscht werden.", "Baseline нельзя удалить через приложение."), Style = (Style)FindResource("SmallMuted"), Margin = new Thickness(12, 8, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                }
                sp.Children.Add(row);
                var card = new Border { Style = cardStyle, Child = sp };
                if (isBaseline) card.BorderBrush = new SolidColorBrush(Color.FromRgb(0x73, 0x73, 0x73));
                BackupList.Children.Add(card);
            }
            UpdateDeleteBtn();
        }
        catch { }
    }

    void UpdateDeleteBtn()
    {
        try
        {
            int n = _selectedBackupDirs.Count(d => Directory.Exists(d));
            DeleteSelectedBtn.IsEnabled = n > 0 && !_busy;
            DeleteSelectedBtn.Content = n == 0
                ? L("🗑 Delete selected", "🗑 Ausgewählte löschen", "🗑 Удалить выбранное")
                : L($"🗑 Delete selected ({n})", $"🗑 Ausgewählte löschen ({n})", $"🗑 Удалить выбранное ({n})");

            var selectable = ListBackups().Where(b => b.Data.Kind != "Baseline").Select(b => b.Dir).ToList();
            bool allSelected = selectable.Count > 0 && selectable.All(d => _selectedBackupDirs.Contains(d));
            SelAllBtn.Content = allSelected
                ? L("☑ Deselect all", "☑ Auswahl aufheben", "☑ Снять выбор")
                : L("☑ Select all", "☑ Alle auswählen", "☑ Выбрать все");
        }
        catch { }
    }

    void BackupSelect_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox cb && cb.Tag is string dir)
        {
            if (cb.IsChecked == true) _selectedBackupDirs.Add(dir);
            else _selectedBackupDirs.Remove(dir);
            UpdateDeleteBtn();
        }
    }

    void SelectAllBackups_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var selectable = ListBackups().Where(b => b.Data.Kind != "Baseline").Select(b => b.Dir).ToList();
        bool allSelected = selectable.Count > 0 && selectable.All(d => _selectedBackupDirs.Contains(d));
        _selectedBackupDirs.Clear();
        if (!allSelected)
        {
            foreach (var d in selectable) _selectedBackupDirs.Add(d);
        }
        RenderBackups();
    }

    void DeleteSelected_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var dirs = _selectedBackupDirs.Where(d => Directory.Exists(d)).ToList();
        if (dirs.Count == 0) return;
        var msg = L($"Delete {dirs.Count} backup(s)?\n\nThe Original Baseline is always kept. This cannot be undone.",
            $"{dirs.Count} Sicherung(en) löschen?\n\nDie Original-Baseline bleibt immer erhalten. Das kann nicht rückgängig gemacht werden.",
            $"Удалить {dirs.Count} бэкап(ов)?\n\nОригинальный baseline всегда сохраняется. Это нельзя отменить.");
        if (MessageBox.Show(msg, "STS Tuner", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

        int ok = 0;
        foreach (var dir in dirs)
        {
            try { Directory.Delete(dir, true); ok++; }
            catch (Exception ex) { Log($"Delete failed for {Path.GetFileName(dir)}: {ex.Message}"); }
        }
        _selectedBackupDirs.Clear();
        RenderBackups();
        Log($"Deleted {ok} backup(s) (Baseline kept).");
    }

    async void ManualBackup_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            var dir = await CreateSnapshotAsync("Manual snapshot", "Manual");
            if (dir != null) { RenderBackups(); MessageBox.Show("Snapshot created.\n\n" + dir, "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Information); }
            else MessageBox.Show("Backup failed — see the log on the Tweaks page. Nothing was changed.", "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { SetBusy(false); }
    }

    void RefreshBackups_Click(object sender, RoutedEventArgs e) => RenderBackups();

    void DeleteBackup_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string dir) return;
        if (dir.Contains("Baseline_Original"))
        {
            MessageBox.Show("The Original Baseline is protected and can't be deleted by the app.", "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show("Delete this backup permanently?", "STS Tuner", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { Directory.Delete(dir, true); Log("Backup deleted: " + Path.GetFileName(dir)); }
        catch (Exception ex) { Log("Delete failed: " + ex.Message); }
        RenderBackups();
    }

    async void RestoreBackup_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || sender is not Button b || b.Tag is not string dir) return;
        var data = ReadSnapshot(dir);
        if (data == null) { MessageBox.Show("That backup's data file is missing/corrupt. Pick another one.", "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        if (MessageBox.Show($"Restore \"{data.Label}\" from {data.Created:G}?\n\nA safety snapshot of your current settings is taken first.", "STS Tuner — Restore", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        SetBusy(true);
        try
        {
            await CreateSnapshotAsync("Before restore", "PreRestore");
            await Task.Run(() => RestoreData(data));
            SyncTogglesFromSystem();
            RefreshStatus();
            RenderBackups();
            Log($"Restored: {data.Label} ({data.Created:G})");
            PromptReboot("Restore complete. Reboot now so services / HAGS / power settings fully take effect?");
        }
        finally { SetBusy(false); }
    }

    void PromptReboot(string message)
    {
        if (MessageBox.Show(message, "STS Tuner", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            Log("Rebooting in 10 seconds… (shutdown /r /t 10)");
            try { Process.Start(new ProcessStartInfo("shutdown", "/r /t 10") { UseShellExecute = false, CreateNoWindow = true }); } catch { }
        }
    }

    void ExportEmergency_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                $"STS-Tuner-Emergency-Undo-{stamp}");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "Undo-STS-Tuner-Tweaks.ps1"), EmergencyUndoScript);
            File.WriteAllText(Path.Combine(dir, "README.txt"),
                "EMERGENCY UNDO — STS Tuner\r\n" +
                "============================\r\n" +
                "Use this ONLY if the app itself won't open.\r\n\r\n" +
                "1. Right-click Undo-STS-Tuner-Tweaks.ps1 → Run with PowerShell\r\n" +
                "   (or: powershell -ExecutionPolicy Bypass -File Undo-STS-Tuner-Tweaks.ps1 as Administrator)\r\n" +
                "2. Reboot.\r\n\r\n" +
                "It restores the known pre-tweak defaults. Your full backups also live in\r\n" +
                "C:\\ProgramData\\STS Tuner\\Backups (snapshot.json + .reg files).\r\n");
            if (Directory.Exists(BaselineDir))
            {
                var baselineRegs = Path.Combine(dir, "BaselineRegs");
                Directory.CreateDirectory(baselineRegs);
                foreach (var f in Directory.GetFiles(BaselineDir, "*.reg"))
                    File.Copy(f, Path.Combine(baselineRegs, Path.GetFileName(f)), true);
                var snap = Path.Combine(BaselineDir, "snapshot.json");
                if (File.Exists(snap)) File.Copy(snap, Path.Combine(baselineRegs, "snapshot.json"), true);
            }
            Log("Emergency Undo exported to: " + dir);
            MessageBox.Show("Emergency Undo pack created on your Desktop:\n\n" + dir, "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Information);
            try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true }); } catch { }
        }
        catch (Exception ex)
        {
            MessageBox.Show("Export failed: " + ex.Message, "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    const string EmergencyUndoScript = """
# Emergency Undo for STS Tuner - restores known pre-tweak defaults. Run as Administrator.
$ErrorActionPreference = 'Continue'
function Set-Dword($Path,$Name,$Val){ if(!(Test-Path $Path)){ New-Item -Path $Path -Force | Out-Null }; Set-ItemProperty -Path $Path -Name $Name -Value $Val -Type DWord -Force }
function Del-Val($Path,$Name){ if(Test-Path $Path){ Remove-ItemProperty -Path $Path -Name $Name -ErrorAction SilentlyContinue } }

powercfg /setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PERFEPP 10
powercfg /setactive SCHEME_CURRENT | Out-Null
Del-Val "HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers" "HwSchMode"
Set-Dword "HKCU:\System\GameConfigStore" "GameDVR_Enabled" 1
Del-Val "HKCU:\Software\Microsoft\Windows\CurrentVersion\GameDVR" "AppCaptureEnabled"
Set-Dword "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile" "SystemResponsiveness" 20
reg add "HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile" /v NetworkThrottlingIndex /t REG_DWORD /d 10 /f | Out-Null
$g="HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games"
Set-Dword $g "Priority" 2; Set-Dword $g "GPU Priority" 8
Set-ItemProperty -Path $g -Name "Scheduling Category" -Value "Medium" -Type String -Force
Del-Val "HKLM:\SYSTEM\CurrentControlSet\Control\Power" "PowerThrottlingOff"
Del-Val "HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\kernel" "GlobalTimerResolutionRequests"
Set-Dword "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects" "VisualFXSetting" 3
Set-Dword "HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize" "EnableTransparency" 1
Del-Val "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" "TaskbarDa"
Del-Val "HKCU:\Control Panel\Desktop" "UserPreferencesMask"
Del-Val "HKCU:\Control Panel\Desktop" "MenuShowDelay"
Del-Val "HKCU:\Control Panel\Desktop" "DragFullWindows"
$approved="HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"
New-ItemProperty -Path $approved -Name "Steam" -Value ([byte[]](2,0,0,0,0,0,0,0,0,0,0,0)) -PropertyType Binary -Force | Out-Null
Del-Val $approved "NZXT.CAM"
Del-Val "HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection" "AllowTelemetry"
Del-Val "HKCU:\Software\Microsoft\AdvertisingInfo" "Enabled"
Del-Val "HKLM:\SOFTWARE\Policies\Microsoft\Windows\System" "EnableActivityFeed"
Del-Val "HKLM:\SOFTWARE\Policies\Microsoft\Windows\System" "PublishUserActivities"
Del-Val "HKLM:\SOFTWARE\Policies\Microsoft\Windows\System" "UploadUserActivities"
Del-Val "HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot" "TurnOffWindowsCopilot"
Del-Val "HKCU:\Software\Policies\Microsoft\Windows\WindowsCopilot" "TurnOffWindowsCopilot"
Del-Val "HKCU:\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications" "GlobalUserModeAccessAllowed"
Set-Dword "HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Power" "HiberbootEnabled" 1
Set-Service SysMain -StartupType Automatic -ErrorAction SilentlyContinue
Start-Service SysMain -ErrorAction SilentlyContinue
Set-Service dmwappushservice -StartupType Manual -ErrorAction SilentlyContinue
Write-Host "UNDO DONE. Please reboot." -ForegroundColor Green
""";

    // ================= apply =================
    ApplyOptions CaptureOptions()
    {
        var names = new List<string>();
        if (StSteam.IsChecked == true) names.Add("Steam");
        if (StDiscord.IsChecked == true) names.Add("Discord");
        if (StRiot.IsChecked == true) names.Add("RiotClient");
        if (StEpic.IsChecked == true) names.Add("EpicGamesLauncher");
        if (StBattle.IsChecked == true) names.Add("Battle.net");
        if (StSpotify.IsChecked == true) names.Add("Spotify");
        if (StBlitz.IsChecked == true) names.Add("com.blitz.app");
        if (StRoblox.IsChecked == true) names.Add("RobloxPlayerBeta");
        if (StNzxt.IsChecked == true) names.Add("NZXT.CAM");
        return new ApplyOptions
        {
            Power = TglPower.IsChecked == true,
            Hags = TglHags.IsChecked == true,
            GameMode = TglGameMode.IsChecked == true,
            Mmcss = TglMmcss.IsChecked == true,
            Latency = TglLatency.IsChecked == true,
            Visual = TglVisual.IsChecked == true,
            Mouse = TglMouse.IsChecked == true,
            Services = TglServices.IsChecked == true,
            Telemetry = TglTelemetry.IsChecked == true,
            Widgets = TglWidgets.IsChecked == true,
            GameBar = TglGameBar.IsChecked == true,
            BackgroundApps = TglBackgroundApps.IsChecked == true,
            FastStartup = TglFastStartup.IsChecked == true,
            Fso = TglFso.IsChecked == true,
            Nagle = TglNagle.IsChecked == true,
            SearchIndex = TglSearchIndex.IsChecked == true,
            Mpo = TglMpo.IsChecked == true,
            Extreme = PresetExtreme.IsChecked == true,
            StartupNames = names
        };
    }

    void ApplyAll(ApplyOptions o, Action<int, string>? progress = null)
    {
        int totalUnits =
            (o.Power ? 1 : 0) + (o.Hags ? 1 : 0) + (o.GameMode ? 1 : 0) + (o.Mmcss ? 1 : 0) +
            (o.Latency ? 1 : 0) + (o.Visual ? 1 : 0) + (o.Widgets ? 1 : 0) + (o.GameBar ? 1 : 0) +
            (o.BackgroundApps ? 1 : 0) + (o.FastStartup ? 1 : 0) + (o.Mouse ? 1 : 0) +
            (o.Services ? 1 : 0) + (o.Telemetry ? 1 : 0) + (o.Fso ? 1 : 0) + (o.Nagle ? 1 : 0) +
            (o.SearchIndex ? 1 : 0) + (o.Mpo ? 1 : 0) + o.StartupNames.Count;
        int doneUnits = 0;
        void Tick(string label)
        {
            if (progress == null) return;
            int pct = totalUnits == 0 ? 75 : 35 + (int)(40.0 * doneUnits / totalUnits);
            progress(pct, label);
            doneUnits++;
        }

        if (o.Power)
        {
            Tick("Applying power plan…");
            Log("Power: Ultimate Performance, min CPU 100%, PERFEPP 0, no parking, PCIe saving OFF…");
            RunCmd("powercfg", "/setactive", "206eb2ef-d353-4cac-a597-434e14acd90d");
            RunCmd("powercfg", "/setacvalueindex", "SCHEME_CURRENT", "SUB_PROCESSOR", "PROCTHROTTLEMIN", "100");
            RunCmd("powercfg", "/setacvalueindex", "SCHEME_CURRENT", "SUB_PROCESSOR", "PROCTHROTTLEMAX", "100");
            RunCmd("powercfg", "/setacvalueindex", "SCHEME_CURRENT", "SUB_PROCESSOR", "PERFEPP", "0");
            RunCmd("powercfg", "/setacvalueindex", "SCHEME_CURRENT", "SUB_PROCESSOR", "CPMINCORES", "100");
            RunCmd("powercfg", "/setacvalueindex", "SCHEME_CURRENT", "SUB_PCIEXPRESS", "ASPM", "0");
            RunCmd("powercfg", "/setacvalueindex", "SCHEME_CURRENT", "SUB_DISK", "DISKIDLE", "0");
            RunCmd("powercfg", "/setacvalueindex", "SCHEME_CURRENT", "SUB_USB", "USBSELECTIVESUSPEND", "0");
            RunCmd("powercfg", "/setacvalueindex", "SCHEME_CURRENT", "SUB_SLEEP", "RTCWAKE", "0");
            RunCmd("powercfg", "/setactive", "SCHEME_CURRENT");
        }
        if (o.Hags)
        {
            Tick("Enabling HAGS…");
            Log("HAGS: ON (takes effect after reboot).");
            SetDword("LM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2);
        }
        if (o.GameMode)
        {
            Tick("Game Mode / DVR…");
            Log("Game Mode ON, Game DVR capture OFF.");
            SetDword("CU", @"Software\Microsoft\GameBar", "AllowAutoGameMode", 1);
            SetDword("CU", @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1);
            SetDword("CU", @"System\GameConfigStore", "GameDVR_Enabled", 0);
            SetDword("CU", @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0);
        }
        if (o.Mmcss)
        {
            Tick("Game priority (MMCSS)…");
            Log("Game priority: High, network throttling OFF.");
            SetDword("LM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness", 0);
            SetReg("LM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NetworkThrottlingIndex", -1, RegistryValueKind.DWord);
            var games = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games";
            SetDword("LM", games, "Priority", 6);
            SetDword("LM", games, "GPU Priority", 8);
            SetReg("LM", games, "Scheduling Category", "High", RegistryValueKind.String);
        }
        if (o.Latency)
        {
            Tick("Latency pack…");
            Log("Latency pack: power throttling OFF, timer requests ON.");
            SetDword("LM", @"SYSTEM\CurrentControlSet\Control\Power", "PowerThrottlingOff", 1);
            SetDword("LM", @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests", 1);
            SetDword("LM", @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 0x26);
            SetReg("CU", @"Control Panel\Keyboard", "KeyRepeatDelay", "0", RegistryValueKind.String);
            SetReg("CU", @"Control Panel\Keyboard", "KeyRepeatRate", "31", RegistryValueKind.String);
        }
        if (o.Visual)
        {
            Tick("Visual effects…");
            Log("Visual effects: Best performance.");
            SetDword("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 2);
            SetDword("CU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0);
            SetDword("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 0);
            SetReg("CU", @"Control Panel\Desktop", "UserPreferencesMask", new byte[] { 0x90, 0x12, 0x03, 0x80, 0x10, 0x00, 0x00, 0x00 }, RegistryValueKind.Binary);
            SetReg("CU", @"Control Panel\Desktop", "MenuShowDelay", "0", RegistryValueKind.String);
            SetReg("CU", @"Control Panel\Desktop", "DragFullWindows", "0", RegistryValueKind.String);
        }
        if (o.Widgets)
        {
            Tick("Widgets button…");
            try
            {
                SetDword("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", 0);
                SetDword("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarMn", 0);
                Log("Widgets button hidden (best effort).");
            }
            catch (Exception ex)
            {
                Log($"Widgets toggle blocked by Windows ({ex.Message}) — turn it off manually: Settings → Personalization → Taskbar → Widgets.");
            }
        }
        if (o.GameBar)
        {
            Tick("Game Bar overlay…");
            Log("Xbox Game Bar overlay OFF.");
            SetDword("CU", @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0);
            SetDword("CU", @"Software\Microsoft\GameBar", "GamepadNexusChordEnabled", 0);
        }
        if (o.BackgroundApps)
        {
            Tick("Background apps…");
            Log("Background apps (global) OFF.");
            SetDword("CU", @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserModeAccessAllowed", 0);
        }
        if (o.FastStartup)
        {
            Tick("Fast Startup…");
            Log("Fast Startup OFF (cleaner boots).");
            SetDword("LM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0);
        }
        if (o.Mouse)
        {
            Tick("Mouse raw input…");
            Log("Mouse acceleration OFF.");
            SetReg("CU", @"Control Panel\Mouse", "MouseSpeed", "0", RegistryValueKind.String);
            SetReg("CU", @"Control Panel\Mouse", "MouseThreshold1", "0", RegistryValueKind.String);
            SetReg("CU", @"Control Panel\Mouse", "MouseThreshold2", "0", RegistryValueKind.String);
        }
        if (o.Services)
        {
            var sysMainMode = o.Extreme ? "disabled" : "demand";
            Tick("Background services…");
            Log($"Services: SysMain → {sysMainMode}, dmwappushservice → Disabled.");
            try { RunCmd("sc", "config", "SysMain", "start=", sysMainMode); } catch { }
            try { RunCmd("sc", "stop", "SysMain"); } catch { }
            try { RunCmd("sc", "config", "dmwappushservice", "start=", "disabled"); } catch { }
            try { RunCmd("sc", "stop", "dmwappushservice"); } catch { }
        }
        if (o.Telemetry)
        {
            Tick("Privacy & bloat trim…");
            Log("Privacy trim: telemetry minimum, ads/suggestions/Copilot policies off.");
            SetDword("LM", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 1);
            SetDword("CU", @"Software\Microsoft\AdvertisingInfo", "Enabled", 0);
            SetDword("CU", @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0);
            var cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
            foreach (var n in new[] { "SilentInstalledAppsEnabled", "PreInstalledAppsEnabled", "OemPreInstalledAppsEnabled", "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled", "SubscribedContent-338393Enabled", "SubscribedContent-310093Enabled" })
                SetDword("CU", cdm, n, 0);
            SetDword("LM", @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 0);
            SetDword("LM", @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0);
            SetDword("LM", @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", 0);
            SetDword("LM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1);
            SetDword("CU", @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1);
            SetDword("LM", @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0);
            SetDword("CU", @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", 0);
        }
        if (o.Fso)
        {
            Tick("Fullscreen optimizations…");
            Log("Fullscreen optimizations OFF (global).");
            SetDword("CU", @"System\GameConfigStore", "GameDVR_FSEBehaviorMode", 2);
            SetDword("CU", @"System\GameConfigStore", "GameDVR_HonorUserFSEBehaviorMode", 1);
        }
        if (o.Mpo)
        {
            Tick("MPO fix…");
            Log("MPO disabled (OverlayTestMode=0).");
            SetDword("LM", @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 0);
        }
        if (o.Nagle)
        {
            Tick("Nagle's algorithm…");
            Log("Nagle's algorithm disabled on all adapters.");
            foreach (var e in GetNagleEntries())
                SetDword(e.Hive, e.Path, e.Name, 1);
        }
        if (o.SearchIndex)
        {
            Tick("Search indexing…");
            Log("Windows Search indexing → Manual.");
            try { RunCmd("sc", "config", "WSearch", "start=", "demand"); } catch { }
            try { RunCmd("sc", "stop", "WSearch"); } catch { }
        }
        foreach (var app in o.StartupNames)
        {
            Tick($"Startup: {app}…");
            try
            {
                SetReg("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", app,
                    new byte[] { 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
                Log($"Startup disabled: {app}");
            }
            catch (Exception ex) { Log($"Startup {app} failed: {ex.Message}"); }
        }
    }

    (int Pass, List<string> Failures) VerifyApplied(ApplyOptions o, Action<int, string>? progress = null)
    {
        int pass = 0;
        var fails = new List<string>();
        int totalChecks =
            (o.Power ? 1 : 0) + (o.Hags ? 1 : 0) + (o.GameMode ? 2 : 0) + (o.Mmcss ? 1 : 0) +
            (o.Latency ? 2 : 0) + (o.Visual ? 1 : 0) + (o.Mouse ? 1 : 0) + (o.Services ? 1 : 0) +
            (o.Telemetry ? 1 : 0) + (o.GameBar ? 1 : 0) + (o.BackgroundApps ? 1 : 0) +
            (o.FastStartup ? 1 : 0) + (o.Fso ? 1 : 0) + (o.Mpo ? 1 : 0) + (o.Nagle ? 1 : 0) +
            (o.SearchIndex ? 1 : 0) + o.StartupNames.Count;
        int doneChecks = 0;
        void Chk(bool ok, string label)
        {
            if (ok) pass++; else fails.Add(label);
            doneChecks++;
            if (progress != null && totalChecks > 0)
                progress(75 + (int)(15.0 * doneChecks / totalChecks), "Verifying tweaks…");
        }

        if (o.Power) Chk(ReadPerfEpp() == 0, "Power PERFEPP");
        if (o.Hags) Chk(GetInt("LM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode") == 2, "HAGS");
        if (o.GameMode)
        {
            Chk(GetInt("CU", @"Software\Microsoft\GameBar", "AutoGameModeEnabled") == 1, "Game Mode");
            Chk(GetInt("CU", @"System\GameConfigStore", "GameDVR_Enabled") == 0, "Game DVR off");
        }
        if (o.Mmcss) Chk(GetInt("LM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Priority") == 6, "MMCSS priority");
        if (o.Latency)
        {
            Chk(GetInt("LM", @"SYSTEM\CurrentControlSet\Control\Power", "PowerThrottlingOff") == 1, "PowerThrottlingOff");
            Chk(GetInt("LM", @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation") == 0x26, "Foreground priority");
        }
        if (o.Visual) Chk(GetInt("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting") == 2, "Visual effects");
        if (o.Mouse) Chk(GetString("CU", @"Control Panel\Mouse", "MouseSpeed") == "0", "Mouse accel");
        if (o.Services) Chk(ServiceStart("SysMain") == (o.Extreme ? 4 : 3), "SysMain mode");
        if (o.Telemetry) Chk(GetInt("LM", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry") == 1, "Telemetry");
        // Widgets is best-effort only (some builds block the value) — deliberately not verified.
        if (o.GameBar) Chk(GetInt("CU", @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled") == 0, "Game Bar overlay off");
        if (o.BackgroundApps) Chk(GetInt("CU", @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserModeAccessAllowed") == 0, "Background apps off");
        if (o.FastStartup) Chk(GetInt("LM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled") == 0, "Fast Startup off");
        if (o.Fso) Chk(GetInt("CU", @"System\GameConfigStore", "GameDVR_FSEBehaviorMode") == 2, "Fullscreen optimizations off");
        if (o.Mpo) Chk(GetInt("LM", @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode") == 0, "MPO fix");
        if (o.Nagle)
        {
            var nagleEntries = GetNagleEntries().Where(e => e.Name == "TCPNoDelay").ToList();
            Chk(nagleEntries.Count == 0 || nagleEntries.All(e => GetInt(e.Hive, e.Path, e.Name) == 1), "Nagle off");
        }
        if (o.SearchIndex) Chk(ServiceStart("WSearch") == 3, "Search indexing manual");
        foreach (var app in o.StartupNames)
        {
            var v = GetValue("CU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", app);
            Chk(v is byte[] b && b.Length > 0 && b[0] == 3, "Startup " + app);
        }
        return (pass, fails);
    }

    async void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var opts = CaptureOptions();
        if (!opts.Power && !opts.Hags && !opts.GameMode && !opts.Mmcss && !opts.Latency && !opts.Visual &&
            !opts.Mouse && !opts.Services && !opts.Telemetry && !opts.Widgets && !opts.GameBar &&
            !opts.BackgroundApps && !opts.FastStartup && !opts.Fso && !opts.Nagle && !opts.SearchIndex &&
            !opts.Mpo && opts.StartupNames.Count == 0)
        {
            MessageBox.Show("Nothing is switched on. Pick a preset or enable at least one tweak.", "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show("A Windows restore point + settings backup will be created first (background), then the selected tweaks are applied and verified.\n\nContinue?", "STS Tuner — Apply", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        SetBusy(true);
        SetProgress(0, "Starting…");
        string? backupDir = null;
        try
        {
            SetProgress(5, "Creating Windows restore point…");
            Log("Step 1/4: creating Windows restore point…");
            await Task.Run(() =>
            {
                bool ok = RunCmdTimeout("powershell", 90000, "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command",
                    "Enable-ComputerRestore -Drive 'C:\\' -ErrorAction SilentlyContinue; Checkpoint-Computer -Description 'STS Tuner' -RestorePointType MODIFY_SETTINGS");
                Log(ok ? "Windows restore point created." : "Restore point skipped/failed (Windows allows ~1/day) — settings backup below still protects you.");
            });

            SetProgress(12, "Restore point done");
            Log("Step 2/4: creating settings backup in the background…");
            var label = string.IsNullOrWhiteSpace(TxtBackupLabel.Text) ? "Before tweaks" : TxtBackupLabel.Text.Trim();
            backupDir = await CreateSnapshotAsync(label, "PreApply", (p, l) => SetProgress(p, l), 15, 35);
            if (backupDir == null)
            {
                MessageBox.Show("Backup FAILED — nothing was changed. Free up disk space in C:\\ProgramData\\STS Tuner\\Backups and try again.", "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            Log("Backup done: " + backupDir);
            SetProgress(35, "Backup done ✓");

            // Double confirmation: tweaks are only applied after the backup exists AND you accept a second time.
            if (MessageBox.Show("Backup created ✓\n\nReally apply the selected tweaks now?\n(You can restore this backup anytime from the Backups page.)", "STS Tuner — Confirm apply", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                Log("Apply cancelled at second confirmation — no tweaks were changed. The backup was kept.");
                return;
            }

            Log("Step 3/4: applying tweaks…");
            await Task.Run(() => ApplyAll(opts, (p, l) => SetProgress(p, l)));

            Log("Step 4/4: verifying every value…");
            var (pass, fails) = await Task.Run(() => VerifyApplied(opts, (p, l) => SetProgress(p, l)));
            foreach (var f in fails) Log("❌ Verify failed: " + f);
            Log($"Verify: {pass} passed, {fails.Count} failed.");

            if (fails.Count > 0)
            {
                if (MessageBox.Show($"{fails.Count} tweak(s) failed verification:\n• {string.Join("\n• ", fails)}\n\nRoll back to the backup taken just now?", "STS Tuner", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes && backupDir != null)
                {
                    var data = ReadSnapshot(backupDir);
                    if (data != null) await Task.Run(() => RestoreData(data));
                    Log("Rolled back to the pre-Apply backup.");
                }
            }
            else
            {
                await CreateSnapshotAsync("After tweaks", "PostApply", (p, l) => SetProgress(p, l), 90, 99);
            }

            SyncTogglesFromSystem();
            RefreshStatus();
            RenderBackups();
            SetProgress(100, "Done ✓");
            Log("Done. Settings are live (HAGS needs the reboot below).");
            if (opts.Hags)
                PromptReboot("Tweaks applied and verified ✅\n\nHAGS needs a reboot to activate. Reboot now?");
            else
                MessageBox.Show("Tweaks applied and verified ✅", "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            Log("Error during Apply: " + ex.Message);
            MessageBox.Show("Something went wrong: " + ex.Message + "\n\nYour pre-Apply backup (if created) is in the Backups page.", "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { SetBusy(false); HideProgressDelayed(); }
    }

    async void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (MessageBox.Show("Restore this PC to the Original Baseline?\n\nA snapshot of your current settings is taken first, so even this undo is undoable.", "STS Tuner — Undo", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        SetBusy(true);
        SetProgress(0, "Starting undo…");
        try
        {
            await CreateSnapshotAsync("Before undo", "PreUndo", (p, l) => SetProgress(p, l), 5, 40);
            var baseline = ReadSnapshot(BaselineDir);
            if (baseline == null)
            {
                Log("No valid Baseline found — restoring known pre-tweak defaults instead.");
                baseline = BuildDefaultBaselineData(GetProfileString());
            }
            await Task.Run(() => RestoreData(baseline, (p, l) => SetProgress(p, l)));
            SyncTogglesFromSystem();
            RefreshStatus();
            RenderBackups();
            SetProgress(100, "Restored ✓");
            Log("Restored to Original Baseline.");
            PromptReboot("Restored to original settings ✅ Reboot now so services/HAGS fully revert?");
        }
        finally { SetBusy(false); HideProgressDelayed(); }
    }

    // ================= AMD =================
    void OpenAmd_Click(object sender, RoutedEventArgs e)
    {
        var candidates = new[]
        {
            @"C:\Program Files\AMD\CNext\CNext\RadeonSoftware.exe",
            @"C:\Program Files\AMD\CNext\CNext\cncmd.exe"
        };
        foreach (var c in candidates)
        {
            if (File.Exists(c))
            {
                try { Process.Start(new ProcessStartInfo(c) { UseShellExecute = true }); Log("Opened AMD Software."); return; }
                catch { }
            }
        }
        MessageBox.Show("AMD Software wasn't found at the usual location.\nOpen it from your Start menu: search \"AMD Software\".", "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // ================= NVIDIA =================
    void OpenNv_Click(object sender, RoutedEventArgs e)
    {
        var candidates = new[]
        {
            @"C:\Program Files\NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe",
            @"C:\Program Files\NVIDIA Corporation\NVIDIA GeForce Experience\NVIDIA GeForce Experience.exe",
            @"C:\Program Files (x86)\NVIDIA Corporation\NVIDIA GeForce Experience\NVIDIA GeForce Experience.exe"
        };
        foreach (var c in candidates)
        {
            if (File.Exists(c))
            {
                try { Process.Start(new ProcessStartInfo(c) { UseShellExecute = true }); Log("Opened NVIDIA App."); return; }
                catch { }
            }
        }
        MessageBox.Show("NVIDIA App wasn't found at the usual location.\nOpen it from your Start menu: search \"NVIDIA App\" (older drivers: \"NVIDIA Control Panel\").", "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
