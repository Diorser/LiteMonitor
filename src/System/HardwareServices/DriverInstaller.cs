using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using LiteMonitor.src.Core;
using Debug = System.Diagnostics.Debug;
using LiteMonitor; // 引用 DownloadContext

namespace LiteMonitor.src.SystemServices
{
    public class DriverInstaller
    {
        private static readonly Version RequiredPawnIOVersion = new Version(2, 2, 0, 0);
        private static readonly Version SafeInPlaceUpgradeVersion = new Version(2, 1, 0, 0);
        private const int ErrorAlreadyExists = 183;
        private const int ErrorSuccessRebootRequired = 3010;
        private const int ErrorServiceMarkedForDelete = 1072;

        private readonly Settings _cfg;
        private readonly Action? _onReloadRequired; // 回调：通知主程序重载
        private readonly Action? _onPrepareDriverInstall; // 回调：安装驱动前释放硬件句柄
        private bool _shouldExitAfterDriverOperation;

        // 建议把最快的 Gitee/国内源放在第一个
        private readonly string[] _driverPackageUrls = new[]
        {
            "https://gitee.com/Diorser/LiteMonitor/raw/master/resources/assets/driver.zip",
            "https://litemonitor.cn/update/driver.zip", 
            "https://github.com/Diorser/LiteMonitor/raw/master/resources/assets/driver.zip" 
        };

        // ★★★ [新增] PresentMon 下载源 (FPS 单独下载用) ★★★
        private readonly string[] _presentMonUrls = new[]
        {
            "https://gitee.com/Diorser/LiteMonitor/raw/master/resources/assets/LiteMonitorFPS.exe",
            "https://litemonitor.cn/update/LiteMonitorFPS.exe",
            "https://github.com/Diorser/LiteMonitor/raw/master/resources/assets/LiteMonitorFPS.exe"
        };
        
        // 缓存当前的下载任务，避免并发重复弹窗
        private static Task<bool>? _activeDownloadTask;
        private static readonly SemaphoreSlim _downloadLock = new SemaphoreSlim(1, 1);
        private static bool _pawnIORestartRequiredThisSession;
        private static bool _startupPawnIOCheckCompletedThisSession;
        private static bool _startupPawnIOCheckSawPendingDriver;
        private static bool _runtimeLegacyPawnIOPromptShown;

        private bool IsChinese => LanguageManager.IsZh;

        public DriverInstaller(Settings cfg, Action? onReloadRequired, Action? onPrepareDriverInstall)
        {
            _cfg = cfg;
            _onReloadRequired = onReloadRequired;
            _onPrepareDriverInstall = onPrepareDriverInstall;
        }

        public static bool CheckPawnIOBeforeHardware(Settings cfg)
        {
            PrepareLanguageForDialog(cfg);
            var installer = new DriverInstaller(cfg, null, null);

            try
            {
                return installer.CheckPawnIOBeforeHardwareAsync().GetAwaiter().GetResult();
            }
            finally
            {
                _startupPawnIOCheckCompletedThisSession = true;
            }
        }

        private static void PrepareLanguageForDialog(Settings cfg)
        {
            if (string.IsNullOrEmpty(cfg.Language))
            {
                cfg.Language = LanguageManager.ResolveLangCode(null);
            }

            LanguageManager.Load(cfg.Language);
            cfg.SyncToLanguage();
        }

        private async Task<bool> CheckPawnIOBeforeHardwareAsync()
        {
            var pawnIOCheck = CheckPawnIORequirement();
            _startupPawnIOCheckSawPendingDriver = pawnIOCheck.NeedsInstall;
            if (!pawnIOCheck.NeedsInstall) return true;

            await InstallDriverPackage(needFPS: false, pawnIOCheck, DriverInstallMode.StartupBeforeHardware).ConfigureAwait(false);
            return !_shouldExitAfterDriverOperation;
        }

        // ================================================================
        // ★★★ 公共入口 1：PawnIO 驱动检查 (启动时调用) ★★★
        // ================================================================
        public async Task SmartCheckDriver()
        {
            await EnsureComponents(forceFpsCheck: false);
        }
        
        /// <summary>
        /// 核心统一检查逻辑：防止并发弹窗，智能判断下载策略
        /// </summary>
        private async Task<bool> EnsureComponents(bool forceFpsCheck)
        {
            await _downloadLock.WaitAsync();
            try
            {
                if (_activeDownloadTask != null && !_activeDownloadTask.IsCompleted)
                {
                    return await _activeDownloadTask;
                }

                var pawnIOCheck = CheckPawnIORequirement();
                string fpsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "LiteMonitorFPS.exe");
                bool isFpsEnabled = _cfg.IsAnyEnabled("FPS");
                bool isFpsValid = IsValidExecutable(fpsPath);
                
                // 只要 FPS 开启且文件无效，或者被强制检查且文件无效，就需要处理
                bool needFPS = forceFpsCheck || (isFpsEnabled && !isFpsValid);

                if (pawnIOCheck.NeedsInstall && _startupPawnIOCheckSawPendingDriver)
                {
                    if (needFPS && !isFpsValid)
                    {
                        _activeDownloadTask = InstallFpsComponent();
                        return await _activeDownloadTask;
                    }

                    return false;
                }

                bool blockRuntimePawnIO = IsLegacyPawnIOUpgrade(pawnIOCheck);
                if (blockRuntimePawnIO && _startupPawnIOCheckCompletedThisSession)
                {
                    if (!_runtimeLegacyPawnIOPromptShown && !_startupPawnIOCheckSawPendingDriver)
                    {
                        _runtimeLegacyPawnIOPromptShown = true;
                        ShowMessageBox(
                            LanguageManager.T("UI.PawnIOLegacyRuntimeMsg"),
                            LanguageManager.T("UI.RestartAppTitle"),
                            MessageBoxIcon.Information);
                    }

                    if (needFPS && !isFpsValid)
                    {
                        _activeDownloadTask = InstallFpsComponent();
                        return await _activeDownloadTask;
                    }

                    return false;
                }

                if (pawnIOCheck.NeedsInstall && _pawnIORestartRequiredThisSession)
                    return false;

                if (pawnIOCheck.NeedsInstall || (needFPS && !isFpsValid))
                {
                    _activeDownloadTask = pawnIOCheck.NeedsInstall
                        ? InstallDriverPackage(needFPS, pawnIOCheck, DriverInstallMode.Runtime)
                        : InstallFpsComponent();
                    
                    return await _activeDownloadTask;
                }
                
                return true;
            }
            finally
            {
                _downloadLock.Release();
            }
        }

        // ================================================================
        // ★★★ 公共入口 2：PresentMon 检查 (FPS功能调用/启动调用) ★★★
        // ================================================================
        public async Task<bool> CheckAndDownloadPresentMon(bool silent = false)
        {
            return await EnsureComponents(forceFpsCheck: true);
        }

        // ----------------------------------------------------------------
        // 模块化安装流程
        // ----------------------------------------------------------------

        /// <summary>
        /// 流程 A: 仅安装 FPS 组件
        /// </summary>
        private async Task<bool> InstallFpsComponent()
        {
            string targetPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "LiteMonitorFPS.exe");
            
            var context = new DownloadContext
            {
                Title = LanguageManager.T("UI.FpsMissingTitle"),
                Description = LanguageManager.T("UI.FpsMissingDesc"),
                Urls = _presentMonUrls,
                SavePath = targetPath,
                ActionButtonText = "Install",
                VersionLabel = LanguageManager.T("UI.FpsMissingVerLabel")
            };

            if (!await ShowDownloadDialog(context)) return false;

            // ★★★ [新增] 下载后校验 ★★★
            if (!IsValidExecutable(targetPath))
            {
                try { File.Delete(targetPath); } catch { }
                ShowMessageBox(LanguageManager.T("UI.DownloadVerifyFailed"),
                               LanguageManager.T("UI.VerificationFailedTitle"), MessageBoxIcon.Error);
                return false;
            }

            return true;
        }

        /// <summary>
        /// 流程 B: 安装完整驱动包 (包含 PawnIO 和可选的 FPS)
        /// </summary>
        private async Task<bool> InstallDriverPackage(bool needFPS, PawnIOCheckResult pawnIOCheck, DriverInstallMode mode)
        {
            string tempZip = Path.Combine(Path.GetTempPath(), $"LiteMonitor_Drivers_{Guid.NewGuid()}.zip");
            string targetDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources");
            
            try 
            {
                // 1. 准备并下载
                var context = new DownloadContext
                {
                    Title = GetPawnIODialogTitle(pawnIOCheck),
                    Description = GetPawnIODialogDescription(pawnIOCheck),
                    Urls = _driverPackageUrls,
                    SavePath = tempZip,
                    ActionButtonText = "Install",
                    VersionLabel = GetPawnIOVersionLabel(pawnIOCheck)
                };

                if (!await ShowDownloadDialog(context)) return false;

                // 2. 解压
                if (!ExtractZipPackage(tempZip, targetDir)) return false;

                // 3. 安装 PawnIO，FPS 组件已在解压步骤中处理完成
                return await ProcessPawnIOInstallation(targetDir, pawnIOCheck, mode);
            }
            finally
            {
                try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
            }
        }

        // ----------------------------------------------------------------
        // 基础服务方法 (原子操作)
        // ----------------------------------------------------------------

        private bool ExtractZipPackage(string zipPath, string targetDir)
        {
            try
            {
                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                
                using (ZipArchive archive = ZipFile.OpenRead(zipPath))
                {
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string destPath = Path.Combine(targetDir, entry.FullName);
                        
                        // 智能跳过逻辑：FPS 组件如果存在且有效则不覆盖
                        if (entry.Name.Equals("LiteMonitorFPS.exe", StringComparison.OrdinalIgnoreCase) && IsValidExecutable(destPath))
                        {
                            Debug.WriteLine($"[DriverInstaller] Skipped {entry.Name} (already valid)");
                            continue; 
                        }

                        // 确保父目录存在
                        string? entryDir = Path.GetDirectoryName(destPath);
                        if (!string.IsNullOrEmpty(entryDir) && !Directory.Exists(entryDir))
                            Directory.CreateDirectory(entryDir);

                        try
                        {
                            entry.ExtractToFile(destPath, true);
                        }
                        catch (IOException) when (entry.Name.Equals("LiteMonitorFPS.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            // 忽略 FPS 文件锁定错误
                            Debug.WriteLine($"[DriverInstaller] Could not overwrite {entry.Name} (file locked). Keeping existing version.");
                        }
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                ShowMessageBox(string.Format(LanguageManager.T("UI.DriverExtractFailed"), ex.Message), 
                               LanguageManager.T("UI.ExtractionFailedTitle"), MessageBoxIcon.Error);
                return false;
            }
        }

        private async Task<bool> ProcessPawnIOInstallation(string searchDir, PawnIOCheckResult pawnIOCheck, DriverInstallMode mode)
        {
            // 查找安装包
            string[] possibleNames = { "PawnIO_setup.exe", "pawnio.exe", "PawnIO.exe" };
            string setupPath = "";
            foreach(var name in possibleNames)
            {
                 string p = Path.Combine(searchDir, name);
                 if(File.Exists(p)) { setupPath = p; break; }
            }

            if (string.IsNullOrEmpty(setupPath)) return false;

            // 校验
            if (!IsValidExecutable(setupPath))
            {
                ShowMessageBox(LanguageManager.T("UI.PawnIOVerifyFailed"), 
                               LanguageManager.T("UI.VerificationFailedTitle"), MessageBoxIcon.Error);
                try { File.Delete(setupPath); } catch { }
                return false;
            }

            bool isLegacyUpgrade = IsLegacyPawnIOUpgrade(pawnIOCheck);
            bool legacyUninstalled = false;

            if (isLegacyUpgrade)
            {
                if (mode != DriverInstallMode.StartupBeforeHardware)
                {
                    Debug.WriteLine("[DriverInstaller] Legacy PawnIO detected while running; skipping uninstall upgrade.");
                    return false;
                }

                DriverOperationResult uninstallResult = await PrepareLegacyPawnIOUpgrade(pawnIOCheck).ConfigureAwait(false);
                if (uninstallResult == DriverOperationResult.RestartRequired ||
                    uninstallResult == DriverOperationResult.ServiceMarkedForDelete)
                {
                    _pawnIORestartRequiredThisSession = true;
                    _shouldExitAfterDriverOperation = true;
                    try { File.Delete(setupPath); } catch { }
                    ShowPawnIORestartRequiredMessage(LanguageManager.T("UI.PawnIOLegacyReboot"));
                    return false;
                }

                if (uninstallResult != DriverOperationResult.Success)
                {
                    ShowMessageBox(
                        LanguageManager.T("UI.PawnIOUninstallFailed"),
                        LanguageManager.T("UI.DriverUpdateFailedTitle"),
                        MessageBoxIcon.Warning);
                    return false;
                }

                legacyUninstalled = true;
                await Task.Delay(1500).ConfigureAwait(false);
            }
            else if (mode == DriverInstallMode.Runtime)
            {
                // 安装驱动前先关闭硬件监控树，减少当前进程占用旧驱动句柄的概率。
                _onPrepareDriverInstall?.Invoke();
                await Task.Delay(1000).ConfigureAwait(false);
            }

            // 尝试静默安装
            DriverOperationResult installResult = await RunPawnIOInstaller(setupPath, silent: true);
            
            if (installResult == DriverOperationResult.RestartRequired)
            {
                _pawnIORestartRequiredThisSession = true;
                if (mode == DriverInstallMode.StartupBeforeHardware)
                    _shouldExitAfterDriverOperation = true;
                try { File.Delete(setupPath); } catch { }
                ShowPawnIORestartRequiredMessage(LanguageManager.T("UI.PawnIOUpdateReboot"));
                return true;
            }

            if (installResult == DriverOperationResult.ServiceMarkedForDelete)
            {
                _pawnIORestartRequiredThisSession = true;
                if (mode == DriverInstallMode.StartupBeforeHardware)
                    _shouldExitAfterDriverOperation = true;
                ShowPawnIORestartRequiredMessage(LanguageManager.T("UI.PawnIOPendingReboot"));
                return false;
            }

            if (installResult == DriverOperationResult.AlreadyExists)
            {
                if (legacyUninstalled || mode == DriverInstallMode.StartupBeforeHardware)
                {
                    _pawnIORestartRequiredThisSession = true;
                    _shouldExitAfterDriverOperation = true;
                    ShowPawnIORestartRequiredMessage(LanguageManager.T("UI.PawnIOOldRetained"));
                }
                else
                {
                    ShowMessageBox(
                        LanguageManager.T("UI.PawnIOInUseRestart"),
                        LanguageManager.T("UI.RestartAppTitle"),
                        MessageBoxIcon.Warning);
                }

                return false;
            }

            if (installResult == DriverOperationResult.Failed)
            {
                if (legacyUninstalled)
                {
                    _shouldExitAfterDriverOperation = true;
                    ShowMessageBox(
                        LanguageManager.T("UI.PawnIOReinstallAfterReboot"),
                        LanguageManager.T("UI.DriverUpdateIncompleteTitle"),
                        MessageBoxIcon.Warning);
                    return false;
                }

                // 失败处理：引导手动安装
                string msg = LanguageManager.T("UI.PawnIOManualPrompt");
                
                if (MessageBox.Show(msg, LanguageManager.T("UI.HelpTitle"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    DriverOperationResult manualResult = await RunPawnIOInstaller(setupPath, silent: false);
                    
                    if (manualResult == DriverOperationResult.RestartRequired)
                    {
                        _pawnIORestartRequiredThisSession = true;
                        if (mode == DriverInstallMode.StartupBeforeHardware)
                            _shouldExitAfterDriverOperation = true;
                        try { File.Delete(setupPath); } catch { }
                        ShowPawnIORestartRequiredMessage(LanguageManager.T("UI.PawnIOInstallReboot"));
                        return true;
                    }

                    if (manualResult == DriverOperationResult.ServiceMarkedForDelete)
                    {
                        _pawnIORestartRequiredThisSession = true;
                        if (mode == DriverInstallMode.StartupBeforeHardware)
                            _shouldExitAfterDriverOperation = true;
                        ShowPawnIORestartRequiredMessage(LanguageManager.T("UI.PawnIOPendingReboot"));
                        return false;
                    }

                    if (manualResult == DriverOperationResult.Success || IsPawnIOReadyAfterInstall())
                    {
                        ShowMessageBox(LanguageManager.T("UI.PawnIOInstalledRestartApp"), 
                                       LanguageManager.T("UI.InstallSuccessTitle"), MessageBoxIcon.Information);
                        try { File.Delete(setupPath); } catch { }
                        _onReloadRequired?.Invoke();
                        return true;
                    }
                    else
                    {
                        ShowMessageBox(LanguageManager.T("UI.DriverNotDetected"), 
                                       LanguageManager.T("UI.NotCompletedTitle"), MessageBoxIcon.Warning);
                    }
                }

                _onReloadRequired?.Invoke();
                return false;
            }
            else
            {
                // 成功处理
                try { File.Delete(setupPath); } catch { }
                ShowMessageBox(LanguageManager.T("UI.PawnIOInstalledSuccess"), 
                               LanguageManager.T("UI.SuccessTitle"), MessageBoxIcon.Information);
                _onReloadRequired?.Invoke();
                return true;
            }
        }

        private bool IsPawnIORequiredByConfig()
        {
            return _cfg.IsAnyEnabled("CPU");
        }

        private bool IsLegacyPawnIOUpgrade(PawnIOCheckResult pawnIOCheck)
        {
            return pawnIOCheck.Status == PawnIOCheckStatus.Outdated &&
                   pawnIOCheck.Installation.Version != null &&
                   pawnIOCheck.Installation.Version < SafeInPlaceUpgradeVersion;
        }

        private PawnIOCheckResult CheckPawnIORequirement()
        {
            var info = GetPawnIOInstallationInfo();
            if (!IsPawnIORequiredByConfig())
                return new PawnIOCheckResult(PawnIOCheckStatus.NotRequired, info);

            if (!info.Installed)
                return new PawnIOCheckResult(PawnIOCheckStatus.Missing, info);

            if (info.Version != null && info.Version < RequiredPawnIOVersion)
                return new PawnIOCheckResult(PawnIOCheckStatus.Outdated, info);

            return new PawnIOCheckResult(PawnIOCheckStatus.Ready, info);
        }

        private PawnIOInstallationInfo GetPawnIOInstallationInfo()
        {
            bool installed = false;
            string? firstVersionText = null;

            try
            {
                string keyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO";
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    using var key = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view).OpenSubKey(keyPath);
                    if (key == null) continue;

                    installed = true;
                    string? versionText = key.GetValue("DisplayVersion") as string;
                    string? quietUninstall = key.GetValue("QuietUninstallString") as string;
                    string? uninstall = key.GetValue("UninstallString") as string;
                    if (string.IsNullOrWhiteSpace(firstVersionText)) firstVersionText = versionText;

                    if (TryParseVersion(versionText, out var version))
                        return new PawnIOInstallationInfo(true, version, versionText, quietUninstall, uninstall);
                }
            }
            catch { }

            return new PawnIOInstallationInfo(installed, null, firstVersionText, null, null);
        }

        private bool IsPawnIOReadyAfterInstall()
        {
            var info = GetPawnIOInstallationInfo();
            if (!info.Installed) return false;

            // 版本号缺失时沿用旧逻辑，避免把已安装驱动误判为失败。
            return info.Version == null || info.Version >= RequiredPawnIOVersion;
        }

        private bool TryParseVersion(string? versionText, out Version? version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(versionText)) return false;
            return Version.TryParse(versionText.Trim(), out version);
        }

        private async Task<DriverOperationResult> PrepareLegacyPawnIOUpgrade(PawnIOCheckResult pawnIOCheck)
        {
            string? uninstallCommand = pawnIOCheck.Installation.QuietUninstallString ?? pawnIOCheck.Installation.UninstallString;
            if (string.IsNullOrWhiteSpace(uninstallCommand)) return DriverOperationResult.Failed;

            return await RunPawnIOUninstaller(uninstallCommand).ConfigureAwait(false);
        }

        private async Task<DriverOperationResult> RunPawnIOUninstaller(string commandLine)
        {
            if (!TrySplitCommandLine(commandLine, out string fileName, out string arguments))
                return DriverOperationResult.Failed;

            if (!arguments.Contains("-silent", StringComparison.OrdinalIgnoreCase))
                arguments = string.IsNullOrWhiteSpace(arguments) ? "-silent" : $"{arguments} -silent";

            return await RunPawnIOProcess(fileName, arguments, silent: true, checkReadyAfterExit: false).ConfigureAwait(false);
        }

        private static bool TrySplitCommandLine(string commandLine, out string fileName, out string arguments)
        {
            fileName = "";
            arguments = "";
            commandLine = commandLine.Trim();
            if (string.IsNullOrWhiteSpace(commandLine)) return false;

            if (commandLine[0] == '"')
            {
                int endQuote = commandLine.IndexOf('"', 1);
                if (endQuote <= 1) return false;

                fileName = commandLine.Substring(1, endQuote - 1);
                arguments = commandLine.Substring(endQuote + 1).Trim();
                return !string.IsNullOrWhiteSpace(fileName);
            }

            int firstSpace = commandLine.IndexOf(' ');
            if (firstSpace < 0)
            {
                fileName = commandLine;
                return true;
            }

            fileName = commandLine.Substring(0, firstSpace);
            arguments = commandLine.Substring(firstSpace + 1).Trim();
            return !string.IsNullOrWhiteSpace(fileName);
        }

        private string GetPawnIODialogTitle(PawnIOCheckResult check)
        {
            if (check.Status == PawnIOCheckStatus.Outdated)
                return LanguageManager.T("UI.PawnIOOutdatedTitle");

            return LanguageManager.T("UI.PawnIOMissingTitle");
        }

        private string GetPawnIODialogDescription(PawnIOCheckResult check)
        {
            if (check.Status == PawnIOCheckStatus.Outdated)
            {
                string currentVersion = GetInstalledPawnIOVersionText(check);
                return string.Format(LanguageManager.T("UI.PawnIOOutdatedDesc"), currentVersion, RequiredPawnIOVersion);
            }

            return LanguageManager.T("UI.PawnIOMissingDesc");
        }

        private string GetPawnIOVersionLabel(PawnIOCheckResult check)
        {
            if (check.Status == PawnIOCheckStatus.Outdated)
                return string.Format(LanguageManager.T("UI.PawnIOUpdateVerLabel"), RequiredPawnIOVersion);

            return LanguageManager.T("UI.PawnIOInstallVerLabel");
        }

        private string GetInstalledPawnIOVersionText(PawnIOCheckResult check)
        {
            if (!string.IsNullOrWhiteSpace(check.Installation.VersionText)) return check.Installation.VersionText!;
            if (check.Installation.Version != null) return check.Installation.Version.ToString();
            return LanguageManager.T("UI.Unknown");
        }

        private bool IsValidExecutable(string path)
        {
            if (!File.Exists(path)) return false;
            try
            {
                var info = new FileInfo(path);
                if (info.Length < 300 * 1024) return false;
                
                // 简单的 PE 头检查 "MZ"
                using var fs = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                if (fs.Length < 64) return false;
                var buffer = new byte[2];
                fs.Read(buffer, 0, 2);
                return buffer[0] == 0x4D && buffer[1] == 0x5A;
            }
            catch { return false; }
        }

        private async Task<DriverOperationResult> RunPawnIOInstaller(string installerPath, bool silent = true)
        {
            string arguments = silent ? "-install -silent" : "";
            return await RunPawnIOProcess(installerPath, arguments, silent, checkReadyAfterExit: true);
        }

        private async Task<DriverOperationResult> RunPawnIOProcess(string fileName, string arguments, bool silent, bool checkReadyAfterExit)
        {
            int maxRetries = 3;
            for (int i = 0; i < maxRetries; i++)
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = fileName,
                        Arguments = arguments,
                        UseShellExecute = true,
                        Verb = "runas",
                        WindowStyle = silent ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal
                    };

                    var proc = Process.Start(psi);
                    if (proc != null)
                    {
                        await proc.WaitForExitAsync();
                        Debug.WriteLine($"[DriverInstaller] {Path.GetFileName(fileName)} exit code: {proc.ExitCode}");

                        if (silent && proc.ExitCode == ErrorAlreadyExists)
                            return DriverOperationResult.AlreadyExists;
                        
                        if (silent && proc.ExitCode == ErrorSuccessRebootRequired)
                            return DriverOperationResult.RestartRequired;

                        if (silent && proc.ExitCode == ErrorServiceMarkedForDelete)
                            return DriverOperationResult.ServiceMarkedForDelete;

                        // 1. 优先判断 ExitCode。新版 PawnIO CLI 返回 DOS 错误码，0 表示操作成功。
                        if (silent && proc.ExitCode == 0 && !checkReadyAfterExit)
                            return DriverOperationResult.Success;

                        if (silent && proc.ExitCode == 0 && IsPawnIOReadyAfterInstall())
                            return DriverOperationResult.Success;
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[DriverInstaller] Attempt {i + 1} failed: {ex.Message}");
                }

                // 2. 等待 2 秒后检查注册表 (解决安装延迟或ExitCode不准的问题)
                await Task.Delay(2000);
                if (checkReadyAfterExit && IsPawnIOReadyAfterInstall())
                {
                    Debug.WriteLine("[DriverInstaller] Verified installation via registry.");
                    return DriverOperationResult.Success;
                }
                
                // 如果是手动模式，只尝试一次，不进行循环重试（用户关闭窗口算结束）
                if (!silent) break;

                // 准备重试
                if (i < maxRetries - 1)
                {
                    Debug.WriteLine("[DriverInstaller] Retrying installation...");
                }
            }
            return DriverOperationResult.Failed;
        }

        private void ShowPawnIORestartRequiredMessage(string description)
        {
            ShowMessageBox(description + "\n" + LanguageManager.T("UI.RestartWindowsMsg"),
                LanguageManager.T("UI.RestartRequiredTitle"),
                MessageBoxIcon.Information);
        }

        private enum DriverOperationResult
        {
            Failed,
            Success,
            AlreadyExists,
            RestartRequired,
            ServiceMarkedForDelete
        }

        private enum DriverInstallMode
        {
            Runtime,
            StartupBeforeHardware
        }

        private enum PawnIOCheckStatus
        {
            NotRequired,
            Missing,
            Outdated,
            Ready
        }

        private sealed class PawnIOCheckResult
        {
            public PawnIOCheckResult(PawnIOCheckStatus status, PawnIOInstallationInfo installation)
            {
                Status = status;
                Installation = installation;
            }

            public PawnIOCheckStatus Status { get; }
            public PawnIOInstallationInfo Installation { get; }
            public bool NeedsInstall => Status == PawnIOCheckStatus.Missing || Status == PawnIOCheckStatus.Outdated;
        }

        private sealed class PawnIOInstallationInfo
        {
            public PawnIOInstallationInfo(bool installed, Version? version, string? versionText, string? quietUninstallString, string? uninstallString)
            {
                Installed = installed;
                Version = version;
                VersionText = versionText;
                QuietUninstallString = quietUninstallString;
                UninstallString = uninstallString;
            }

            public bool Installed { get; }
            public Version? Version { get; }
            public string? VersionText { get; }
            public string? QuietUninstallString { get; }
            public string? UninstallString { get; }
        }

        private void ShowMessageBox(string msg, string title, MessageBoxIcon icon)
        {
            MessageBox.Show(msg, title, MessageBoxButtons.OK, icon);
        }

        /// <summary>
        /// 在 UI 线程显示下载对话框
        /// </summary>
        private Task<bool> ShowDownloadDialog(DownloadContext context)
        {
            var tcs = new TaskCompletionSource<bool>();

            void Show()
            {
                try
                {
                    using var dlg = new UpdateDialog(context, _cfg);
                    var result = dlg.ShowDialog();
                    tcs.TrySetResult(result == DialogResult.OK);
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            }

            // ... (STA 线程处理逻辑保持不变，只需调用新的 Show)
            if (Application.OpenForms.Count > 0)
            {
                var form = Application.OpenForms[0];
                if (form != null && !form.IsDisposed && form.IsHandleCreated)
                {
                    if (form.InvokeRequired) form.Invoke(new Action(Show));
                    else Show();
                    return tcs.Task;
                }
            }
            
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            {
                Show();
            }
            else
            {
                var thread = new Thread(() => Show());
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                thread.Join();
            }

            return tcs.Task;
        }


    }
}
