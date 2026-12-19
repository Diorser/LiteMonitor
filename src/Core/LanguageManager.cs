using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace LiteMonitor.src.Core
{
    public static class LanguageManager
    {
        public static string CurrentLang { get; private set; } = "zh";
        public static bool IsZh => CurrentLang.StartsWith("zh", StringComparison.OrdinalIgnoreCase);

        private static Dictionary<string, string> _texts = new(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> _enFallbackTexts = new(StringComparer.OrdinalIgnoreCase);
        private static bool _enFallbackLoaded = false;

        // ★★★ 1. 新增：用户自定义覆盖字典 ★★★
        private static Dictionary<string, string> _overrides = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, string> _displayNames = new(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, HashSet<string>>? _allLangValuesCache;
        private static readonly object _allLangCacheLock = new object();

        private static readonly Dictionary<string, string> _defaultDisplayNames = new(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = "English (en-US)",
            ["pt-br"] = "Português (pt-BR)",
            ["zh"] = "简体中文",
            ["zh-tw"] = "繁體中文",
            ["ja"] = "日本語",
            ["ko"] = "한국어",
            ["fr"] = "Français",
            ["de"] = "Deutsch",
            ["es"] = "Español",
            ["ru"] = "Русский"
        };

        private static readonly Dictionary<string, string> _builtinEnFallback = new(StringComparer.OrdinalIgnoreCase)
        {
            ["UI.FatalErrorTitle"] = "LiteMonitor Crash",
            ["UI.FatalErrorBody"] = "A fatal error occurred!\nError log saved to: {0}\n\nReason: {1}",
            ["UI.ErrorTitle"] = "Error",
            ["UI.AutoStartNetworkPath"] = "Windows Task Scheduler does not support running from a network path.\nPlease move LiteMonitor to a local drive.",
            ["UI.AutoStartFailed"] = "Failed to configure auto-start: {0}",
            ["UI.SecurityWarningTitle"] = "Security Warning",
            ["UI.DeadlockPrevented"] = "To prevent all interactive entry points from being locked out (hidden or click-through + hidden tray icon), the tray icon has been forced visible.",
            ["UI.AllHiddenWarning"] = "To prevent LiteMonitor from becoming unreachable, you cannot hide [Main Panel], [Tray Icon], and [Taskbar] all at the same time.",
            ["UI.OpenSettingsFailed"] = "Failed to open settings: {0}",
            ["UI.FirewallLinkText"] = "Connection Issue?",
            ["UI.FirewallGuideTitle"] = "Connection Fix Guide",
            ["UI.FirewallGuideBody"] = "If you clicked 'Cancel' or closed the firewall permission dialog on first launch, your mobile device will not be able to connect to the web page.\n\nThe firewall settings have been opened for you. Please follow these steps:\n------------------------------\n1. [Critical] Click 'Allow an app or feature through Windows Defender Firewall' on the top-left.\n2. Click the 'Change settings' button (if greyed out).\n3. Find 'LiteMonitor' in the list.\n4. Check all three boxes:\n   - Name [LiteMonitor]\n   - [Private]\n   - [Public]\n5. Click [OK] at the bottom to save.",
            ["UI.DisplayPrefix"] = "Display ",
            ["UI.MainDisplayBadge"] = " [Main]",
            ["UI.NewVersionFound"] = "🔄New version (v{0})",
            ["UI.CalibrationPrompt"] = "First launch of {0}.\n\nSet the actual maximum value for accurate progress bar display.\n\nGo to settings now?\n\nSelect \"No\" to skip permanently. App will auto-learn max value in high-load scenarios (e.g., gaming).",
            ["UI.WebServerStartFailed"] = "Web Server Failed: {0}",
            ["UI.UpdatedToLatest"] = "🎉 Software updated to the latest version!",
            ["UI.CleanupTitle"] = "System Cleanup",
            ["UI.CleanupComplete"] = "Cleanup complete!\nDeleted {0} files/folders\nFreed space: {1}",
            ["UI.OpenUrlFailed"] = "Cannot open link: {0}",
            ["UI.RefreshIconsFailed"] = "Failed to refresh icon cache: {0}",
            ["UI.CleanTempFailed"] = "Failed to clean temp files: {0}",
            ["UI.OpenTaskMgrFailed"] = "Failed to open Task Manager: {0}",
            ["UI.RestartExplorerFailed"] = "Failed to restart Explorer: {0}",
            ["UI.ShutdownFailed"] = "Shutdown command failed: {0}",
            ["UI.AboutDescription"] = "A lightweight open-source hardware monitor.\n© 2025 Diorser / LiteMonitor Project",
            ["UI.Website"] = "Website",
            ["UI.VersionPrefix"] = "Version",
            ["UI.UpdateCheckTitle"] = "Update Check",
            ["UI.UpdateCheckFailedTitle"] = "Update Check Failed",
            ["UI.UpdateServerUnreachable"] = "Unable to connect to update server, please try again later.",
            ["UI.UpdateAlreadyLatest"] = "Already the latest version: v{0}\nRelease date: {1}",
            ["UI.UpdateCheckFailedMsg"] = "Update check failed, possibly due to network issues.",
            ["UI.NewVersionTitle"] = "New Version!",
            ["UI.UpdateDescriptionTemplate"] = "Changelog:\n{0}\nRelease Date:\n{1}\n\nWebsite: https://litemonitor.cn\nGitHub: https://github.com/Diorser/LiteMonitor",
            ["UI.Ready"] = "Ready",
            ["UI.Cancel"] = "Cancel",
            ["UI.Close"] = "Close",
            ["UI.UpdateNow"] = "Update",
            ["UI.InstallNow"] = "Install",
            ["UI.Retry"] = "Retry",
            ["UI.ConnectingServer"] = "Connecting to server...",
            ["UI.SwitchingMirror"] = "Switching mirror...",
            ["UI.DownloadCanceled"] = "Download Canceled",
            ["UI.DownloadFailed"] = "Download failed:\n{0}",
            ["UI.ConfirmTitle"] = "Confirmation",
            ["UI.CancelDownloadConfirm"] = "Download in progress. Are you sure you want to cancel?",
            ["UI.FileMissingTitle"] = "File Missing",
            ["UI.UpdaterNotFound"] = "Updater not found, please reinstall.\nSearch Path: {0}",
            ["UI.OpenLinkFailed"] = "Cannot open link: {0}\nError: {1}",
            ["UI.StartUpdaterFailed"] = "Failed to start updater:\n{0}",
            ["UI.NewVersionBanner"] = "New Version!",
            ["UI.RestartRequiredTitle"] = "Restart Required",
            ["UI.RestartAppTitle"] = "Restart LiteMonitor Required",
            ["UI.PawnIOLegacyRuntimeMsg"] = "An older PawnIO driver was detected. LiteMonitor will not uninstall the driver while running.\nPlease restart LiteMonitor and complete the driver update during startup.",
            ["UI.FpsMissingTitle"] = "FPS Monitor Component Missing",
            ["UI.FpsMissingDesc"] = "FPS Monitor Component Missing.\nLiteMonitor needs to download an additional component to support FPS monitoring.\nClick 'Install' to proceed.",
            ["UI.FpsMissingVerLabel"] = "Install FPS Component",
            ["UI.VerificationFailedTitle"] = "Verification Failed",
            ["UI.DownloadVerifyFailed"] = "Downloaded file verification failed.",
            ["UI.ExtractionFailedTitle"] = "Extraction Failed",
            ["UI.DriverExtractFailed"] = "Failed to extract driver package: {0}",
            ["UI.PawnIOVerifyFailed"] = "PawnIO installer verification failed.",
            ["UI.PawnIOLegacyReboot"] = "The old PawnIO driver started uninstalling, but Windows needs a restart before installing the new driver.",
            ["UI.PawnIOUninstallFailed"] = "Failed to uninstall the old PawnIO driver. The new driver will not be installed now.\nPlease restart Windows and open LiteMonitor again.",
            ["UI.DriverUpdateFailedTitle"] = "Driver Update Failed",
            ["UI.PawnIOUpdateReboot"] = "PawnIO driver update completed, but Windows needs a restart before it takes effect.",
            ["UI.PawnIOPendingReboot"] = "PawnIO is still in a pending driver update state. Windows needs a restart before installing the new driver.",
            ["UI.PawnIOOldRetained"] = "The old PawnIO driver is still retained by Windows, so the new driver cannot be installed yet.",
            ["UI.PawnIOInUseRestart"] = "An older PawnIO driver already exists and cannot be upgraded while LiteMonitor is running.\nPlease restart LiteMonitor so the driver can be updated before hardware monitoring starts.",
            ["UI.DriverUpdateIncompleteTitle"] = "Driver Update Incomplete",
            ["UI.PawnIOReinstallAfterReboot"] = "The old PawnIO driver was uninstalled, but the new driver installation failed.\nPlease restart Windows and open LiteMonitor again.",
            ["UI.PawnIOManualPrompt"] = "PawnIO driver installation failed.\nLaunch manual installation now?",
            ["UI.HelpTitle"] = "Help",
            ["UI.PawnIOInstallReboot"] = "PawnIO driver installation completed, but Windows needs a restart before it takes effect.",
            ["UI.InstallSuccessTitle"] = "Success",
            ["UI.PawnIOInstalledRestartApp"] = "PawnIO driver installed. Please restart.",
            ["UI.NotCompletedTitle"] = "Not Completed",
            ["UI.DriverNotDetected"] = "Driver not detected. Please restart.",
            ["UI.SuccessTitle"] = "Success",
            ["UI.PawnIOInstalledSuccess"] = "PawnIO driver installed!\nCPU temperature monitoring will be restored automatically.",
            ["UI.PawnIOOutdatedTitle"] = "PawnIO Driver Update Available",
            ["UI.PawnIOMissingTitle"] = "PawnIO Driver Missing",
            ["UI.PawnIOOutdatedDesc"] = "Current PawnIO driver version is {0}. Please update to {1}.\nOlder drivers may cause abnormal CPU temperature, frequency, or power readings.\nClick 'Install' to update.",
            ["UI.PawnIOMissingDesc"] = "LiteMonitor needs to install the PawnIO driver to monitor CPU temperature, frequency, and power consumption.\nClick 'Install' to install.",
            ["UI.PawnIOUpdateVerLabel"] = "Update PawnIO Driver to {0}",
            ["UI.PawnIOInstallVerLabel"] = "Install PawnIO Driver",
            ["UI.Unknown"] = "Unknown",
            ["UI.RestartWindowsMsg"] = "Please restart Windows before opening LiteMonitor again.",
            ["Traffic.Title"] = "Traffic Statistics",
            ["Traffic.CurrentSession"] = "Current Session",
            ["Traffic.TodayTotal"] = "Today Total",
            ["Traffic.UploadLabel"] = "↑ Upload",
            ["Traffic.DownloadLabel"] = "↓ Download",
            ["Traffic.ViewLabel"] = "View:",
            ["Traffic.Day"] = "Day",
            ["Traffic.Week"] = "Week",
            ["Traffic.Month"] = "Month",
            ["Traffic.Quarter"] = "Quarter",
            ["Traffic.Year"] = "Year",
            ["Traffic.ColPeriod"] = "Period",
            ["Traffic.ColUp"] = "Upload",
            ["Traffic.ColDown"] = "Download",
            ["Traffic.ColTotal"] = "Total",
            ["Traffic.ColRatio"] = "Ratio",
            ["Traffic.Loading"] = "Loading...",
            ["Traffic.NoData"] = "No Data",
            ["Traffic.ModeDay"] = "Daily",
            ["Traffic.ModeWeek"] = "Weekly",
            ["Traffic.ModeMonth"] = "Monthly",
            ["Traffic.ModeQuarter"] = "Quarterly",
            ["Traffic.ModeYear"] = "Yearly",
            ["Traffic.SummaryTemplate"] = "{0} Total:  ↑ {1}    ↓ {2}    (Σ {3})",
            ["SpeedTest.Title"] = "🌐 Network Speed Test",
            ["SpeedTest.Waiting"] = "Waiting...",
            ["SpeedTest.InternetLabel"] = "Internet",
            ["SpeedTest.Exit"] = "Exit",
            ["SpeedTest.Retry"] = "Retry",
            ["SpeedTest.Started"] = "🚀 Speed Test Started...",
            ["SpeedTest.MeasuringLocal"] = "Measuring network traffic...",
            ["SpeedTest.Connecting"] = "Connecting to server...",
            ["SpeedTest.DownloadStarting"] = "▶ Download Test Starting...",
            ["SpeedTest.DownloadComplete"] = "✅ Download Test Complete",
            ["SpeedTest.UploadStarting"] = "▶ Upload Test Starting...",
            ["SpeedTest.UploadComplete"] = "✅ Upload Test Complete",
            ["SpeedTest.Complete"] = "🎯 Speed Test Complete",
            ["SpeedTest.Downloading"] = "Downloading... ({0}s)",
            ["SpeedTest.Uploading"] = "Uploading... ({0}s)",
            ["SpeedTest.ConnectingShort"] = "Connecting...",
            ["HardwareInfo.Title"] = "LiteMonitor - Hardware Info",
            ["HardwareInfo.SearchPlaceholder"] = "Search sensor name...",
            ["HardwareInfo.CopyName"] = "Copy Name",
            ["HardwareInfo.CopyId"] = "Copy ID",
            ["HardwareInfo.CopyValue"] = "Copy Value",
            ["HardwareInfo.ExpandAll"] = "Expand All",
            ["HardwareInfo.CollapseAll"] = "Collapse All",
            ["HardwareInfo.ColSensor"] = "Sensor",
            ["HardwareInfo.ColMax"] = "Max",
            ["HardwareInfo.ColValue"] = "Value",
            ["HardwareInfo.Initializing"] = "Initializing...",
            ["HardwareInfo.HwCpu"] = "💻 [CPU]",
            ["HardwareInfo.HwGpu"] = "🎮 [GPU]",
            ["HardwareInfo.HwMemory"] = "💾 [Memory]",
            ["HardwareInfo.HwMotherboard"] = "⌨ [Motherboard]",
            ["HardwareInfo.HwStorage"] = "💽 [Storage]",
            ["HardwareInfo.HwNetwork"] = "🌐 [Network]",
            ["HardwareInfo.HwSuperIO"] = "📟 [SuperIO]",
            ["HardwareInfo.HwCooler"] = "❄️ [Cooler]",
            ["HardwareInfo.SensorTemp"] = "🌡️ [Temperature]",
            ["HardwareInfo.SensorLoad"] = "⌛ [Load]",
            ["HardwareInfo.SensorFan"] = "🌀 [Fan]",
            ["HardwareInfo.SensorPower"] = "⚡ [Power]",
            ["HardwareInfo.SensorClock"] = "⏱️ [Clock]",
            ["HardwareInfo.SensorControl"] = "🎛️ [Control]",
            ["HardwareInfo.SensorVoltage"] = "🔋 [Voltage]",
            ["HardwareInfo.SensorData"] = "📈 [Data]",
            ["HardwareInfo.SensorSmallData"] = "📶 [SmallData]",
            ["HardwareInfo.SensorThroughput"] = "🚀 [Throughput]",
            ["HardwareInfo.SensorLevel"] = "📉 [Level]",
            ["HardwareInfo.SensorFactor"] = "🔢 [Factor]",
            ["HardwareInfo.SensorTiming"] = "⏱️ [Timing]",
            ["Trend.Title"] = "Monitor History",
            ["Trend.NoHistory"] = "No history",
            ["Trend.Group"] = "Group",
            ["Trend.Temp"] = "Temp",
            ["Trend.Load"] = "Load",
            ["Trend.Power"] = "Power",
            ["Trend.Clock"] = "Clock",
            ["Trend.Range"] = "Range",
            ["Trend.Range1h"] = "1h",
            ["Trend.Range24h"] = "24h",
            ["Trend.Range7d"] = "7d",
            ["Trend.ExportCsv"] = "Export CSV",
            ["Trend.ColMetric"] = "Metric",
            ["Trend.ColLatest"] = "Latest",
            ["Trend.ColAvg"] = "Average",
            ["Trend.ColMax"] = "Max",
            ["Trend.ColMin"] = "Min",
            ["Trend.ColSamples"] = "Samples",
            ["Trend.NoEnabledMetrics"] = "No enabled metrics in this group",
            ["Trend.ExportTitle"] = "Export Hardware Trends",
            ["Trend.TitleTemp"] = "Temperature Trend",
            ["Trend.TitleLoad"] = "Load Trend",
            ["Trend.TitlePower"] = "Power Trend",
            ["Trend.TitleClock"] = "Clock Trend",
            ["Trend.TitleFps"] = "FPS Trend",
            ["Trend.TitleDefault"] = "Hardware Trend",
            ["ThemeEd.TabColors"] = " Colors ",
            ["ThemeEd.TabFont"] = " Font ",
            ["ThemeEd.TabLayout"] = " Layout ",
            ["ThemeEd.Delete"] = "Delete Theme",
            ["ThemeEd.Copy"] = "Copy Theme",
            ["ThemeEd.Rename"] = "Rename Theme",
            ["ThemeEd.New"] = "New Theme",
            ["ThemeEd.LoadError"] = "Failed to load theme:\n{0}",
            ["ThemeEd.CornerNote"] = "Note: Corner radius preview is unsupported and only applies on Windows 10.",
            ["ThemeEd.CornerRadius"] = "CornerRadius (px)",
            ["ThemeEd.RowHeight"] = "RowHeight (px)",
            ["ThemeEd.Padding"] = "Padding (px)",
            ["ThemeEd.GroupRadius"] = "GroupRadius (px)",
            ["ThemeEd.GroupPadding"] = "GroupPadding (px)",
            ["ThemeEd.GroupSpacing"] = "GroupSpacing (px)",
            ["ThemeEd.GroupBottom"] = "GroupBottom (px)",
            ["ThemeEd.ItemGap"] = "ItemGap (px)",
            ["ThemeEd.GroupTitleOffset"] = "GroupTitleOffset (px)",
            ["ThemeEd.FontFamily"] = "Font Family",
            ["ThemeEd.ValueFont"] = "Value Font",
            ["ThemeEd.TitleSize"] = "Title Size (pt)",
            ["ThemeEd.GroupSize"] = "GroupTitle Size (pt)",
            ["ThemeEd.ItemSize"] = "Item Size (pt)",
            ["ThemeEd.ValueSize"] = "Value Size (pt)",
            ["ThemeEd.Bold"] = "Bold",
            ["ThemeEd.Background"] = "Background",
            ["ThemeEd.GroupBackground"] = "GroupBackground",
            ["ThemeEd.TextTitle"] = "TextTitle",
            ["ThemeEd.TextGroup"] = "TextGroup",
            ["ThemeEd.TextPrimary"] = "TextPrimary",
            ["ThemeEd.ValueSafe"] = "ValueSafe",
            ["ThemeEd.ValueWarn"] = "ValueWarn",
            ["ThemeEd.ValueCrit"] = "ValueCrit",
            ["ThemeEd.BarBackground"] = "BarBackground",
            ["ThemeEd.BarLow"] = "BarLow",
            ["ThemeEd.BarMid"] = "BarMid",
            ["ThemeEd.BarHigh"] = "BarHigh",
            ["ThemeEd.Save"] = "Save Theme",
            ["ThemeEd.SavedPrompt"] = "Saved Theme: {0}\n\nApply this theme now?",
            ["ThemeEd.SaveSuccessTitle"] = "Save Success",
            ["ThemeEd.SaveFailed"] = "Save Failed:\n{0}",
            ["ThemeEd.ErrorTitle"] = "Error",
            ["ThemeEd.NewPrompt"] = "New Theme Name:",
            ["ThemeEd.RenamePrompt"] = "Rename Theme Name:",
            ["ThemeEd.CopyPrompt"] = "Copy Theme Name:",
            ["ThemeEd.DeleteConfirm"] = "Delete Theme: {0}?",
            ["ThemeEd.ConfirmTitle"] = "Confirm",
            ["ThemeEd.OK"] = "OK",
            ["ThemeEd.Cancel"] = "Cancel",
            ["ThemeEd.RenderError"] = "Render Error:\n{0}",
            ["ThemeEd.ErrNotFound"] = "Theme not found: {0}",
            ["ThemeEd.ErrParse"] = "Failed to parse theme JSON: {0}",
            ["ThemeEd.ErrAlreadyExists"] = "Theme already exists: {0}",
            ["ThemeEd.ErrSrcMissing"] = "Source theme missing: {0}",
            ["ThemeEd.ErrDstExists"] = "Target theme already exists: {0}",
            ["Web.Runtime"] = "RUNTIME",
            ["Web.AuthTitle"] = "Password",
            ["Web.AuthPlaceholder"] = "Enter Password...",
            ["Web.AuthConnect"] = "Connect",
            ["Web.AuthWrong"] = "Wrong Password",
            ["Web.AuthBtnTitle"] = "Enter Password",
            ["Web.Live"] = "LIVE",
            ["Web.Offline"] = "OFFLINE",
            ["Web.Connecting"] = "CONNECTING"
        };

        private static string LangDir
        {
            get
            {
                var dir = Path.Combine(AppContext.BaseDirectory, "resources/lang");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static bool HasLangFile(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return false;
            var dir = Path.Combine(AppContext.BaseDirectory, "resources/lang");
            return File.Exists(Path.Combine(dir, $"{code}.json"));
        }

        public static string ResolveLangCode(string? langCode)
        {
            if (string.IsNullOrWhiteSpace(langCode))
            {
                var culture = CultureInfo.CurrentUICulture;
                string uiName = culture.Name;

                if (uiName.StartsWith("pt", StringComparison.OrdinalIgnoreCase))
                    return HasLangFile("pt-br") ? "pt-br" : "en";
                if (uiName.StartsWith("en", StringComparison.OrdinalIgnoreCase))
                    return "en";
                if (uiName.Equals("zh-TW", StringComparison.OrdinalIgnoreCase) ||
                    uiName.Equals("zh-HK", StringComparison.OrdinalIgnoreCase) ||
                    uiName.Equals("zh-MO", StringComparison.OrdinalIgnoreCase) ||
                    uiName.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase))
                    return HasLangFile("zh-tw") ? "zh-tw" : "zh";
                if (uiName.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                    return "zh";

                string twoLetter = culture.TwoLetterISOLanguageName.ToLowerInvariant();
                return HasLangFile(twoLetter) ? twoLetter : "en";
            }

            string normalized = langCode.Trim().Replace('_', '-').ToLowerInvariant();
            if (normalized == "en" || normalized.StartsWith("en-"))
                return "en";
            if (normalized == "pt" || normalized == "pt-br" || normalized.StartsWith("pt-"))
                return "pt-br";
            if (normalized == "zh-tw" || normalized == "zh-hk" || normalized == "zh-mo" || normalized.StartsWith("zh-hant"))
                return "zh-tw";
            if (normalized == "zh" || normalized == "zh-cn" || normalized == "zh-sg" || normalized.StartsWith("zh-hans") || normalized.StartsWith("zh-"))
                return "zh";

            if (HasLangFile(normalized))
                return normalized;

            int dash = normalized.IndexOf('-');
            if (dash > 0)
            {
                string prefix = normalized.Substring(0, dash);
                if (HasLangFile(prefix))
                    return prefix;
            }

            return "en";
        }

        public static CultureInfo GetCulture()
        {
            switch (CurrentLang.ToLowerInvariant())
            {
                case "en": return CultureInfo.GetCultureInfo("en-US");
                case "pt-br": return CultureInfo.GetCultureInfo("pt-BR");
                case "zh": return CultureInfo.GetCultureInfo("zh-CN");
                case "zh-tw": return CultureInfo.GetCultureInfo("zh-TW");
                case "ja": return CultureInfo.GetCultureInfo("ja-JP");
                case "ko": return CultureInfo.GetCultureInfo("ko-KR");
                case "fr": return CultureInfo.GetCultureInfo("fr-FR");
                case "de": return CultureInfo.GetCultureInfo("de-DE");
                case "es": return CultureInfo.GetCultureInfo("es-ES");
                case "ru": return CultureInfo.GetCultureInfo("ru-RU");
                default:
                    try { return CultureInfo.GetCultureInfo(CurrentLang); }
                    catch { return CultureInfo.CurrentUICulture; }
            }
        }

        public static string GetDisplayName(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return "";
            string resolved = ResolveLangCode(code);
            if (_displayNames.TryGetValue(resolved, out var cached)) return cached;

            string? metaName = null;
            try
            {
                var dir = Path.Combine(AppContext.BaseDirectory, "resources/lang");
                var path = Path.Combine(dir, $"{resolved}.json");
                if (File.Exists(path))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(path));
                    if (doc.RootElement.TryGetProperty("Meta", out var meta) &&
                        meta.ValueKind == JsonValueKind.Object &&
                        meta.TryGetProperty("LanguageName", out var nameProp) &&
                        nameProp.ValueKind == JsonValueKind.String)
                    {
                        metaName = nameProp.GetString();
                    }
                }
            }
            catch { }

            string display = !string.IsNullOrWhiteSpace(metaName)
                ? metaName
                : (_defaultDisplayNames.TryGetValue(resolved, out var fallback) ? fallback : resolved.ToUpperInvariant());

            _displayNames[resolved] = display;
            return display;
        }

        public static bool HasKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return _overrides.ContainsKey(key) || _texts.ContainsKey(key);
        }

        public static bool MatchesAnyLanguageValue(string key, string? value)
        {
            if (string.IsNullOrEmpty(key) || value == null) return false;

            if (_texts.TryGetValue(key, out var cur) && string.Equals(cur, value, StringComparison.Ordinal))
                return true;
            if (_enFallbackTexts.TryGetValue(key, out var enVal) && string.Equals(enVal, value, StringComparison.Ordinal))
                return true;

            var cache = GetOrBuildAllLangValuesCache();
            return cache.TryGetValue(key, out var set) && set.Contains(value);
        }

        private static Dictionary<string, HashSet<string>> GetOrBuildAllLangValuesCache()
        {
            lock (_allLangCacheLock)
            {
                if (_allLangValuesCache != null) return _allLangValuesCache;

                var map = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    var dir = Path.Combine(AppContext.BaseDirectory, "resources/lang");
                    if (Directory.Exists(dir))
                    {
                        foreach (var file in Directory.EnumerateFiles(dir, "*.json"))
                        {
                            try
                            {
                                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                                foreach (var kv in Flatten(doc.RootElement))
                                {
                                    if (!map.TryGetValue(kv.Key, out var set))
                                    {
                                        set = new HashSet<string>(StringComparer.Ordinal);
                                        map[kv.Key] = set;
                                    }
                                    set.Add(kv.Value);
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }

                _allLangValuesCache = map;
                return _allLangValuesCache;
            }
        }

        public static void Load(string langCode)
        {
            string resolved = ResolveLangCode(langCode);

            // [优化] 如果请求的语言与当前已加载语言一致，且字典不为空，则跳过加载
            // 使用 OrdinalIgnoreCase 忽略大小写差异 (如 "zh" vs "ZH")
            if (string.Equals(CurrentLang, resolved, StringComparison.OrdinalIgnoreCase) && _texts.Count > 0)
            {
                return;
            }

            try
            {
                var path = Path.Combine(LangDir, $"{resolved}.json");
                if (!File.Exists(path) && !string.Equals(resolved, "en", StringComparison.OrdinalIgnoreCase))
                {
                    var enPath = Path.Combine(LangDir, "en.json");
                    if (File.Exists(enPath))
                    {
                        Console.WriteLine($"[LanguageManager] Missing lang file: {resolved}.json, falling back to en");
                        resolved = "en";
                        path = enPath;
                    }
                }

                if (!File.Exists(path))
                {
                    Console.WriteLine($"[LanguageManager] Missing lang file: {resolved}.json");
                    return;
                }

                var json = File.ReadAllText(path);
                using var doc = JsonDocument.Parse(json);
                _texts = Flatten(doc.RootElement);
                CurrentLang = resolved;

                if (string.Equals(resolved, "en", StringComparison.OrdinalIgnoreCase))
                {
                    _enFallbackTexts = _texts;
                    _enFallbackLoaded = true;
                }
                else
                {
                    EnsureEnglishFallbackLoaded();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[LanguageManager] Load failed: {ex.Message}");
            }
        }

        private static void EnsureEnglishFallbackLoaded()
        {
            if (_enFallbackLoaded) return;
            _enFallbackLoaded = true;
            try
            {
                var enPath = Path.Combine(AppContext.BaseDirectory, "resources/lang", "en.json");
                if (File.Exists(enPath))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(enPath));
                    _enFallbackTexts = Flatten(doc.RootElement);
                }
            }
            catch { }
        }

        // ★★★ 2. 新增：注入/清除覆盖的方法 ★★★
        public static void SetOverride(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (string.IsNullOrEmpty(value))
            {
                if (_overrides.ContainsKey(key)) _overrides.Remove(key);
            }
            else
            {
                _overrides[key] = value;
            }
        }

        public static void ClearOverrides() => _overrides.Clear();

        public static bool TryGet(string key, out string value)
        {
            if (string.IsNullOrEmpty(key))
            {
                value = "";
                return false;
            }
            if (_overrides.TryGetValue(key, out var overrideVal))
            {
                value = overrideVal;
                return true;
            }
            if (_texts.TryGetValue(key, out var val))
            {
                value = val;
                return true;
            }
            value = "";
            return false;
        }

        // [新增] 获取原始翻译值（这是基础逻辑）
        public static string GetOriginal(string key)
        {
            // 1. 查原始字典
            if (_texts.TryGetValue(key, out var val)) return val;

            // 2. 查英文 JSON 回退与内置新 UI 键回退
            EnsureEnglishFallbackLoaded();
            if (_enFallbackTexts.TryGetValue(key, out var enVal)) return enVal;
            if (_builtinEnFallback.TryGetValue(key, out var builtinVal)) return builtinVal;

            // 3. 没找到则回退到 Key 的后缀
            int dot = key.IndexOf('.');
            return dot >= 0 ? key[(dot + 1)..] : key;
        }

        public static string T(string key)
        {
            // 1. 优先检查用户自定义覆盖
            if (_overrides.TryGetValue(key, out var overrideVal)) return UIUtils.Intern(overrideVal);

            // 2. 没有覆盖，就直接复用基础逻辑并驻留结果
            return UIUtils.Intern(GetOriginal(key));
        }

        // ★★★ 优化: Intern 驻留 Key 字符串，防止 Items.CPU.XXX 重复 ★★★
        private static Dictionary<string, string> Flatten(JsonElement element, string prefix = "")
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in element.EnumerateObject())
            {
                // 同样驻留 Key
                string fullKey = string.IsNullOrEmpty(prefix) ? prop.Name : $"{prefix}.{prop.Name}";
                if (prop.Value.ValueKind == JsonValueKind.Object)
                {
                    foreach (var kv in Flatten(prop.Value, fullKey))
                        dict[kv.Key] = kv.Value;
                }
                else
                {
                    dict[UIUtils.Intern(fullKey)] = prop.Value.GetString() ?? "";
                }
            }
            return dict;
        }
    }
}
