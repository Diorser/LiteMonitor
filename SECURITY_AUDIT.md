# LiteMonitor Security Audit Report

- **Repository / Branch**: `LiteMonitor` (`audit/security`, based on commit `3b91b5c`)
- **Application Version**: `1.3.7` (`LiteMonitor.Updater` `1.2.5.0`)
- **Audit Date**: 2026-12-19
- **Auditor Scope**: Read-only security audit of build configuration, source code (`src/`, `LiteMonitor.Updater/`), regression tests (`test/`), bundled binaries/archives (`resources/`), NuGet dependencies, network/WebServer surfaces, and filesystem/registry/process/driver/P/Invoke operations.

---

## 1. Executive Summary & Verdict

### Verdict: **PASS WITH FINDINGS** *(No malicious code, backdoors, or obfuscated payloads detected)*

A full, independent inspection of the LiteMonitor repository (`LiteMonitor.sln`, all C# sources, MSBuild project files, manifests, JSON plugin/language/theme definitions, test suites, and bundled binaries/archives) confirms:

1. **No Malicious Code / Backdoors / Obfuscation**: Zero backdoors, covert C2 channels, credential stealers, obfuscated payloads, hidden MSBuild pre/post-build scripts, or unauthorized persistence mechanisms exist anywhere in the codebase or bundled assets.
2. **Legitimate Elevated Functionality**: Privileged operations (`requireAdministrator` in `app.manifest`, `PawnIO_setup.exe` driver installation, `LiteMonitorFPS.exe` ETW session capture, `schtasks.exe` logon task creation, `EmptyWorkingSet`, `shutdown`, and `explorer.exe` restart) are transparent, user-triggered or hardware-monitoring-required behaviors consistent with LiteMonitor's documented feature set.
3. **TLS Verification Restored**: A repository-wide scan confirmed that prior TLS certificate-validation bypasses documented in `test/发版审查/审查结论.txt` were completely removed in commit `3b91b5c`. All HTTP clients (`UpdateChecker`, `UpdateDialog`, `NetworkSpeedTester`, `PluginExecutor`, `CryptoNative`, `CityCodeResolver`) use the system default certificate validation.
4. **Hardening Findings (Non-Malicious)**: The audit identified **4 Medium**, **4 Low**, and **4 Informational** security/supply-chain hardening opportunities—primarily around unpinned/unsigned binary downloads in `DriverInstaller`/`UpdateDialog`, ZipSlip path-validation gaps in `DriverInstaller.ExtractZipPackage`, the optional LAN WebServer's HTTP/auth/DOM-XSS surface, and an external operational credential exposure noted in `test/发版审查/审查结论.txt`.

---

## 2. Audit Methodology & Scope

The audit covered five domains inside the isolated `audit/security` worktree:
1. **Build, Project, Manifest & Test Files**: Inspected `LiteMonitor.sln`, `LiteMonitor.csproj`, `LiteMonitor.Updater/LiteMonitor.Updater.csproj`, `app.manifest`, `Properties/Resources.resx`, `resources/version.json`, and all 4 test projects under `test/**` for MSBuild hooks (`BeforeBuild`/`AfterBuild`/`Exec`), hidden scripts (`.ps1`/`.bat`/`.cmd`/`.sh`/`.vbs`/`.py`), serialized blobs, or leaked secrets. Checked git history for removed scripts or `.gitignore` changes.
2. **Bundled Binaries & Archives**: Computed SHA-256 hashes, checked Authenticode signatures (`Get-AuthenticodeSignature`), extracted PE metadata/imports/PDB strings, verified `resources/assets/driver.zip` archive integrity, and cross-checked `resources/LiteMonitor.Updater.exe` against `LiteMonitor.Updater/Program.cs` and git commit `f1b3117`.
3. **Dependencies**: Audited `LibreHardwareMonitorLib 0.9.6` and `System.Text.Json 9.0.10`.
4. **Network & WebServer Surfaces**: Audited `UpdateChecker.cs`, `UpdateDialog.cs`, `DriverInstaller.cs`, `NetworkSpeedTester.cs`, `CityCodeResolver.cs`, `CryptoNative.cs`, `PluginExecutor.cs`, `PluginProcessor.cs`, all 12 `resources/plugins/*.json`, `LiteWebServer.cs`, `WebSessionManager.cs`, `WebPageContent.cs`, and `WebActions.cs`.
5. **Filesystem, Registry, Process, Driver & P/Invoke Operations**: Audited `Program.cs`, `AutoStart.cs`, `DriverInstaller.cs`, `LiteMonitor.Updater/Program.cs`, `SystemActions.cs`, `SystemOptimizer.cs`, `FpsCounter.cs`, `SettingsHelper.cs`, `TrafficLogger.cs`, `HardwareHistoryLogger.cs`, `InfoService.cs`, `PerformanceCounterManager.cs`, `MainFormWinHelper.cs`, and `TaskbarWinHelper.cs`.

---

## 3. Dependency & Binary Integrity Table

### 3.1 Bundled Binaries & Archives

| Asset Path | Size (Bytes) | SHA-256 | Authenticode Status | Metadata / Verification Result |
|---|---:|---|---|---|
| `resources/LiteMonitor.Updater.exe` | 165,996 | `A1F03DF2E859B7AF8C6CCED9A414308EEC4C3EF45D3A5069CBEA2842FD8CB2C4` | `NotSigned` | .NET 8 single-file apphost (`FileVersion 1.2.5.0`, `ProductVersion 1.0.0+e6be6129fd623b33384693f132576490d2224458`). Cross-checked against `LiteMonitor.Updater/Program.cs` and commit `f1b3117`: embedded `LiteMonitor.Updater.dll`, standard CRT/Win32 imports, and UTF-16 strings (`_update_tmp`, `update_success`, `update_error.log`) match source. |
| `resources/assets/LiteMonitorFPS.exe` | 377,856 | `EE4EBA300A521B16291B7ACE14D95EFB9FA149B0EF1D31B15DF4EE345C4E002B` | `NotSigned` | Native x64 binary; PDB string `D:\etw\PresentMon\build\Release\PresentMon-1.9.2-x64.pdb`. Imports only `advapi32.dll`, `KERNEL32.dll`, `ntdll.dll`, `SHELL32.dll`, `shlwapi.dll`, `tdh.dll`, `user32.dll` (zero networking DLLs). Genuine Intel PresentMon 1.9.2 ETW wrapper. |
| `resources/assets/PawnIO_setup.exe` | 3,410,960 | `1F519A22E47187F70A1379A948CA604981C4FCF694F4E65B734AAA74A9FBA3032` | `Valid` (`CN=namazso.eu, O=namazso, L=Debrecen, C=HU`) | `FileVersion 2.2.0.0`, issued by `GLOBALTRUST 2015 CODESIGNING 1`. Official signed PawnIO driver installer used by LibreHardwareMonitorLib 0.9.6. |
| `resources/assets/driver.zip` | 3,275,802 | `1A4FE44796F80590C949557230B099D62157D13F5AAB490A91967CA4761EF042` | N/A (ZIP) | Contains **exactly 2 entries**: `LiteMonitorFPS.exe` (SHA-256 `EE4EBA...`) and `PawnIO_setup.exe` (SHA-256 `1F519A...`). Byte-for-byte identical to the standalone files in `resources/assets/`. |

### 3.2 NuGet Dependencies (`LiteMonitor.csproj:21-24`)

| Package | Version | Project | Security & Trust Assessment |
|---|---|---|---|
| `LibreHardwareMonitorLib` | `0.9.6` | `LiteMonitor.csproj` | Widely used open-source hardware sensor library. Requires admin privileges and PawnIO kernel driver (`PawnIO_setup.exe`) for low-level CPU/MB sensor access. |
| `System.Text.Json` | `9.0.10` | `LiteMonitor.csproj` | Official Microsoft .NET 9 servicing release (`9.0.10`) for JSON parsing/serialization. |
| *(none)* | — | `LiteMonitor.Updater.csproj` | Zero external NuGet dependencies; uses only BCL APIs (`System.IO.Compression`, `System.Diagnostics`, `System.Text`). |

---

## 4. Network & Endpoint Inventory

### 4.1 Core Updater, Driver & Speed Test Endpoints

| Component | File:Line | Endpoints / Domains | Protocol | Purpose & Notes |
|---|---|---|---|---|
| App Update Check | `src/System/UpdateChecker.cs:38-49` | `litemonitor.cn/update/version.json`, `gitee.com/Diorser/LiteMonitor/raw/master/resources/version.json`, `raw.githubusercontent.com/Diorser/LiteMonitor/master/resources/version.json` | HTTPS | Fetches version manifest with 3s timeout per mirror; system TLS validation enabled. |
| App Update ZIP | `src/System/UpdateChecker.cs:54-65`, `src/UI/UpdateDialog.cs:209-293` | `gitee.com/Diorser/LiteMonitor/releases/...`, `litemonitor.cn/update/...`, `github.com/Diorser/LiteMonitor/releases/...` | HTTPS | Downloads `LiteMonitor_v{0}-win-x64.zip`; system TLS validation enabled, no hash/signature verification. |
| Driver & FPS Download | `src/System/HardwareServices/DriverInstaller.cs:30-43` | `gitee.com/Diorser/LiteMonitor/raw/master/resources/assets/{driver.zip,LiteMonitorFPS.exe}`, `litemonitor.cn/update/{driver.zip,LiteMonitorFPS.exe}`, `github.com/Diorser/LiteMonitor/raw/master/resources/assets/{driver.zip,LiteMonitorFPS.exe}` | HTTPS | Downloads `driver.zip` or `LiteMonitorFPS.exe` on demand; checks `>=300KB` + `"MZ"` only. |
| Network Speed Test | `src/Core/NetworkSpeedTester.cs:29-72` | Huaweicloud, Aliyun, TUNA, Cloudflare, Bandwagonhost, HGC, Vultr, Clouvider (**HTTPS**); DMIT, Misaka, Seednet, ReliableSite (**HTTP**) | HTTPS / **HTTP** | Bandwidth measurement only (random upload payload, discarded download stream). |

### 4.2 Native Plugin Handlers & Built-in Plugin Templates (`resources/plugins/*.json`)

| Plugin / Handler | File:Line | Endpoints / Domains | Protocol | Region / Data Flow |
|---|---|---|---|---|
| `CityCodeResolver` | `src/Plugins/Native/CityCodeResolver.cs:15` | `https://litemonitor.cn/update/CityCode.json` | HTTPS | China city code lookup table for `Weather.json`. |
| `CryptoNative` | `src/Plugins/Native/CryptoNative.cs:187-190` | `api.bybit.com`, `api.gateio.ws`, `api.binance.com`, `www.okx.com` | HTTPS | Direct exchange spot tickers; falls back to `https://crypto.litemonitor.cn/?symbol=...` (`Crypto.json:40`). |
| `Bilibili.json` | `resources/plugins/Bilibili.json:25` | `https://api.bilibili.com/x/web-interface/card?mid={{vmid}}` | HTTPS | Public Bilibili follower count. |
| `Crypto.json` | `resources/plugins/Crypto.json:40` | `native://crypto?...&fallback=https://crypto.litemonitor.cn/?symbol={{symbol}}` | HTTPS | Crypto prices via `CryptoNative`. |
| `Exchange.json` | `resources/plugins/Exchange.json:33` | `https://api.frankfurter.app/latest?from={{from}}&to={{to}}` | HTTPS | Global currency exchange rates. |
| `GitHub.json` | `resources/plugins/GitHub.json:38` | `https://api.github.com/repos/{{repo_path}}` | HTTPS | GitHub repo stars/forks/issues. |
| `Hitokoto.json` | `resources/plugins/Hitokoto.json:34` | `https://v1.hitokoto.cn/?c={{category}}&encode=json` | HTTPS | Random Chinese quote API. |
| `Holiday.json` | `resources/plugins/Holiday.json:16` | `https://timor.tech/api/holiday/next` | HTTPS | Chinese public holiday API; falls back to `native://newyear` (`NewYearNative.cs`). |
| `ProxyLatency.json` | `resources/plugins/ProxyLatency.json:21,33` | `http://www.gstatic.com/generate_204`, `http://wifi.vivo.com.cn/generate_204` | **HTTP** | Captive-portal 204 latency probe (supports user-configured local proxy). |
| `PublicIP.json` | `resources/plugins/PublicIP.json:16` | `https://whois.pconline.com.cn/ipJson.jsp?json=true` | HTTPS | Public IPv4 lookup (GBK response). |
| `Stock.json` | `resources/plugins/Stock.json:38,71` | `https://proxy.finance.qq.com/...`, `http://qt.gtimg.cn/q={{code ?? query}}` | HTTPS / **HTTP** | Stock search (HTTPS) + quote feed (**HTTP**, GBK). |
| `UniversalAPI.json` | `resources/plugins/UniversalAPI.json:53` | `{{target_url}}` | User-defined | Generic user-configured JSON endpoint. |
| `Weather.json` | `resources/plugins/Weather.json:42,76,86` | `https://whois.pconline.com.cn/...`, `native://citycode?...`, `http://t.weather.itboy.net/api/weather/city/{{city_code}}` | HTTPS / **HTTP** | IP geolocation (HTTPS) + China weather API (**HTTP**). |
| `WeiboHot.json` | `resources/plugins/WeiboHot.json:16` | `https://weibo.com/ajax/side/hotSearch` | HTTPS | Weibo hot search top item. |

### 4.3 Local WebServer & WebSocket Surface

- **Listener**: `src/System/WebServer/LiteWebServer.cs:53-62` — binds `IPAddress.IPv6Any` (`DualMode = true`) or `IPAddress.Any` on `Settings.WebServerPort` (default `5000`, disabled by default: `WebServerEnabled = false` in `Settings.cs:141-142`).
- **Endpoints**: `GET /` (HTML dashboard), `GET /api/snapshot` (JSON snapshot), `WS /` (1 Hz broadcast loop).
- **Security Controls Present**: 5s request-header read deadline and 8KB header limit (`WebSessionManager.cs:92-105`), strict header parsing rejecting duplicate `Sec-WebSocket-Key` / `Upgrade` headers and requiring 16-byte base64 key (`WebSessionManager.cs:125-149, 400-401`), single-parameter URL-decoded `?pwd=` check rejecting duplicate `pwd` parameters (`WebSessionManager.cs:191-212`).

---

## 5. Security Findings & Remediation Recommendations

*(Sorted by severity. Note: No `Critical` vulnerabilities or malicious behaviors were found.)*

### Medium-1: Downloaded Updates and Driver/FPS Executables Lack Hash Pinning or Authenticode Verification
- **Evidence**:
  - `src/System/HardwareServices/DriverInstaller.cs:656-672` (`IsValidExecutable`): Only verifies `FileInfo.Length >= 300 * 1024` and `"MZ"` magic bytes (`0x4D, 0x5A`).
  - `src/System/HardwareServices/DriverInstaller.cs:216-222, 325-331, 696`: Extracts and executes `PawnIO_setup.exe` with `Verb = "runas"` (and `LiteMonitorFPS.exe` as admin in `FpsCounter.cs:336`) without verifying Authenticode signature (`WinVerifyTrust` / `X509Certificate`) or SHA-256 hash.
  - `src/UI/UpdateDialog.cs:209-309`, `src/System/UpdateChecker.cs:339-408`, `LiteMonitor.Updater/Program.cs:57-98`: Downloads `update.zip` from `litemonitor.cn` / `gitee.com` / `github.com`, immediately extracts `LiteMonitor.Updater.exe` (`UpdateChecker.cs:393`), and launches it elevated (`UpdateDialog.cs:409,414`) without verifying a manifest SHA-256 digest or Authenticode signature.
- **Risk**: Although HTTPS with system TLS validation is enforced, compromise of any mirror host (e.g., `litemonitor.cn` CDN or Gitee mirror) or a malicious `version.json` response could supply a trojanized `update.zip`, `driver.zip`, or `LiteMonitorFPS.exe` that runs with Administrator privileges.
- **Recommended Remediation**:
  1. Add a `"sha256"` field to `version.json` (and pin expected SHA-256 hashes or Authenticode signer thumbprint for `PawnIO_setup.exe` / `LiteMonitorFPS.exe` in `DriverInstaller`).
  2. Verify the SHA-256 digest of downloaded ZIPs/EXEs before extraction or execution, and verify `PawnIO_setup.exe` Authenticode signature (`Valid` + expected signer thumbprint/subject `namazso.eu`) via WinTrust / `X509Certificate2`.

### Medium-2: Missing ZipSlip Path-Traversal Guard in `DriverInstaller.ExtractZipPackage`
- **Evidence**: `src/System/HardwareServices/DriverInstaller.cs:274-292`
  ```csharp
  string destPath = Path.Combine(targetDir, entry.FullName);
  ...
  entry.ExtractToFile(destPath, true);
  ```
- **Risk**: Unlike .NET 8 `ZipFile.ExtractToDirectory` (used in `LiteMonitor.Updater/Program.cs:153,158`), calling `entry.ExtractToFile(Path.Combine(targetDir, entry.FullName), true)` directly does **not** guard against `../` path traversal entries in a malicious/compromised `driver.zip`. Additionally, directory entries (`entry.FullName.EndsWith("/")`) are not skipped.
- **Recommended Remediation**: Skip directory entries (`string.IsNullOrEmpty(entry.Name)`) and enforce canonical path containment before extraction:
  ```csharp
  string fullTargetDir = Path.GetFullPath(targetDir) + Path.DirectorySeparatorChar;
  string fullDestPath = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));
  if (!fullDestPath.StartsWith(fullTargetDir, StringComparison.OrdinalIgnoreCase))
      throw new InvalidDataException($"Blocked unsafe zip entry: {entry.FullName}");
  ```

### Medium-3: WebServer Authentication, Cleartext Transport, and Permissive CORS (`Access-Control-Allow-Origin: *`)
- **Evidence**:
  - `src/System/WebServer/LiteWebServer.cs:53-62`: Listens on all interfaces (`IPAddress.IPv6Any` / `IPAddress.Any`) over unencrypted HTTP/WS.
  - `src/Core/Settings.cs:143`: `WebServerPassword` defaults to `""` (unauthenticated) and is stored in plaintext in `settings.json`.
  - `src/System/WebServer/WebSessionManager.cs:191-212`: Password is transmitted in URL query string (`?pwd=...`) without brute-force rate limiting or constant-time comparison, and stored in browser `localStorage` (`WebPageContent.cs:291,339`).
  - `src/System/WebServer/WebSessionManager.cs:216`: `SendHttpResponse` unconditionally sets `Access-Control-Allow-Origin: *` (and formats every status line as `HTTP/1.1 {code} OK`, even for `401` / `404`).
- **Risk**:
  - On shared/untrusted networks, cleartext `?pwd=` traffic exposes the password and telemetry (`HOST`, local IP, running metrics).
  - With `Access-Control-Allow-Origin: *` and empty default password, any arbitrary webpage visited by the user can `fetch("http://localhost:5000/api/snapshot")` and read host telemetry cross-origin.
  - Unthrottled `?pwd=` allows fast brute-forcing of weak LAN passwords.
- **Recommended Remediation**: Remove `Access-Control-Allow-Origin: *` (or restrict to same-origin), add a simple per-IP or global exponential backoff/lockout after repeated failed auth attempts, prefer `Authorization` header / HMAC challenge or PBKDF2-hashed stored password, and fix HTTP reason phrases (`401 Unauthorized`, `404 Not Found`).

### Medium-4: DOM XSS Sink via Unescaped `innerHTML` in `WebPageContent.cs`
- **Evidence**: `src/System/WebServer/WebPageContent.cs:465, 471, 506-509, 535-539, 569-575`:
  ```javascript
  div.innerHTML = `<div class='card-head'>${grp.name}</div>${content}`;
  ...
  el.innerHTML = `<div class='dash-lbl'>${item.n}</div><div class='dash-val'>--</div>`;
  ```
- **Risk**: Group names (`grp.name`) and item names (`item.n`) are interpolated directly into `innerHTML`. If a user imports an untrusted plugin/config or a third-party plugin API populates a dynamic label (e.g., `Bilibili.json` `up_name`, `GitHub.json` `repo_name`, `Stock.json` `name`) containing HTML/JavaScript, viewing the WebServer page executes arbitrary JS in the dashboard origin (capable of reading `localStorage.getItem('ws_pwd')`). (Values `item.v` / `item.u` are safely assigned via `innerText` at lines 520, 549-550, 586-587.)
- **Recommended Remediation**: Build DOM elements with `document.createElement` + `.textContent` / `.innerText` (or escape `<>&"'` via an `escapeHtml()` helper) for `${grp.name}`, `${grp.core.n}`, and `${item.n}`.

### Low-1: Untrusted Process-Name Termination in `LiteMonitor.Updater` & `FpsCounter`
- **Evidence**:
  - `LiteMonitor.Updater/Program.cs:261-293` (`WaitExit`): Kills all processes matching `"LiteMonitor"` without checking `MainModule.FileName` against `baseDir` (whereas `UpdateChecker.PreUpdateUpdater` at `src/System/UpdateChecker.cs:359-363` properly checks `StartsWith(baseDir)`).
  - `src/System/HardwareServices/FpsCounter.cs:550` (`ForceKillZombies`): Kills all processes named `"LiteMonitorFPS"` regardless of executable path.
- **Risk**: If another unrelated process on the system happens to be named `LiteMonitor.exe` or `LiteMonitorFPS.exe`, it could be terminated.
- **Recommended Remediation**: Validate `proc.MainModule?.FileName` starts with `baseDir` / `AssetDir` (inside a `try/catch` for protected processes) before calling `Kill()`.

### Low-2: Unvalidated URL Scheme in `UpdateDialog` Changelog Link Handler
- **Evidence**: `src/UI/UpdateDialog.cs:61, 86-96`: `rtbChangelog.DetectUrls = true` passes clicked `e.LinkText` directly to `Process.Start(new ProcessStartInfo { FileName = e.LinkText, UseShellExecute = true })`.
- **Risk**: If a remote `version.json` changelog contains a `file://`, `ms-msdt:`, or custom protocol URI and the user clicks it, Windows `ShellExecute` invokes the associated handler.
- **Recommended Remediation**: Parse `Uri.TryCreate(e.LinkText, UriKind.Absolute, out var uri)` and allow only `Uri.UriSchemeHttps` and `Uri.UriSchemeHttp`.

### Low-3: Cleartext HTTP Endpoints in `NetworkSpeedTester` and Built-in Plugins
- **Evidence**:
  - `src/Core/NetworkSpeedTester.cs:39, 40, 63, 67` (`http://la-cn2-gia.lg.dmit.io/...`, `http://hk-main.lg.misaka.io/...`, `http://seednet-ty1...`, `http://los-angeles-ca-speedtest...`).
  - `resources/plugins/Stock.json:71` (`http://qt.gtimg.cn/q=...`), `resources/plugins/Weather.json:86` (`http://t.weather.itboy.net/api/weather/city/...`), `resources/plugins/ProxyLatency.json:21,33` (`http://www.gstatic.com/generate_204`, `http://wifi.vivo.com.cn/generate_204`).
- **Risk**: Plaintext HTTP traffic is observable and modifiable by on-path network attackers (could spoof weather/stock display values or skew speedtest results). Note that `ProxyLatency.json` intentionally uses HTTP 204 endpoints for minimal handshake latency.
- **Recommended Remediation**: Upgrade `Stock.json` (`https://qt.gtimg.cn/...` if supported by upstream), `Weather.json`, and `NetworkSpeedTester.cs` nodes to HTTPS where supported by the upstream endpoints.

### Low-4: Missing Project Content File & Elevated Temp Cleanup Hygiene
- **Evidence**:
  - `LiteMonitor.csproj:47-49`: `<Content Include="使用说明(必读).txt">` references a file missing from the repository root, which can cause build/publish warnings or failures in strict packaging environments.
  - `src/UI/Helpers/SystemActions.cs:94-146` (`CleanTempFilesAsync`): Deletes files/folders inside `Path.GetTempPath()` while running elevated (`requireAdministrator`). Note also `DriverInstaller.GetPawnIOInstallationInfo()` (`DriverInstaller.cs:533-548`) reads HKLM uninstall command lines and executes them elevated (`line 692`)—safe when HKLM ACLs are intact, though validating the target binary path/signature adds defense-in-depth.
- **Recommended Remediation**: Remove or guard the missing `<Content Include="使用说明(必读).txt">` entry in `LiteMonitor.csproj` (outside audit-only scope). In `CleanTempFilesAsync`, skip reparse points (`FileAttributes.ReparsePoint`) to prevent junction redirection attacks.

### Info-1: External Release Script Credential Exposure Documented in `test/发版审查/审查结论.txt`
- **Evidence**: `test/发版审查/审查结论.txt:64` notes:
  > *"本地被 Git 忽略的 NewAutoPublish.ps1 存有硬编码访问凭据，且脚本先推送清单再上传包。它未被运行或纳入提交；应轮换这些凭据、改为环境变量或凭据管理器，并调整发布顺序后再使用。"*
- **Verification**: Neither `NewAutoPublish.ps1` nor any hardcoded tokens/passwords exist in the current working tree or git commit history (`git log --all` checked). `.gitignore` was untracked in commit `c9b8cc6`.
- **Recommendation**: Ensure the upstream maintainer has rotated any credentials that were stored in that local `NewAutoPublish.ps1` file, and restore a `.gitignore` covering build outputs (`bin/`, `obj/`) and local publish scripts.

### Info-2: Unused `GetPathHash` (MD5) Method in `LiteMonitor.Updater`
- **Evidence**: `LiteMonitor.Updater/Program.cs:196-204` defines `private static string GetPathHash(string path)` using `MD5.Create()`, which is never called anywhere.
- **Recommendation**: Remove dead code during routine maintenance.

### Info-3: `requireAdministrator` Manifest & System Actions
- **Evidence**: `app.manifest:19` sets `requestedExecutionLevel level="requireAdministrator"`. `SystemActions.cs:18-50`, `SystemOptimizer.cs:14-15`, `InfoService.cs:56-57`, `PerformanceCounterManager.cs:354`, `MainFormWinHelper.cs:193-199`, `TaskbarWinHelper.cs:71-85` use standard Win32 P/Invoke (`user32.dll`, `kernel32.dll`, `shell32.dll`, `psapi.dll`, `dwmapi.dll`).
- **Assessment**: Expected and clean for hardware/ETW monitoring and portable config writes in `AppContext.BaseDirectory`.

### Info-4: Atomic Persistence for Config and Telemetry Logs
- **Evidence**: `SettingsHelper.cs:125-140`, `TrafficLogger.cs:82-97`, `HardwareHistoryLogger.cs:307-322` write to `.tmp`, back up to `.bak`, and atomically replace via `File.Move(..., true)` under `_ioLock`.
- **Assessment**: Well-implemented corruption protection.

---

## 6. Verification Summary

- **Repo-wide static scan** (`src/`, `LiteMonitor.Updater/`, `Properties/`, `resources/`, `test/`): Zero `ServerCertificateCustomValidationCallback`, `DangerousAcceptAnyServerCertificateValidator`, `Assembly.Load`, obfuscated `FromBase64String` payloads, or hidden build hooks found.
- **Binary & Archive Integrity**: `driver.zip` contents match standalone `LiteMonitorFPS.exe` and `PawnIO_setup.exe` SHA-256 hashes 1:1; `PawnIO_setup.exe` Authenticode signature is `Valid`; `LiteMonitorFPS.exe` imports no networking DLLs and contains the PresentMon 1.9.2 PDB reference; `LiteMonitor.Updater.exe` matches `LiteMonitor.Updater/Program.cs` (`1.2.5.0`, commit `f1b3117`).
- **Conclusion**: Repository is **safe and free of malicious code** (`PASS WITH FINDINGS`).
