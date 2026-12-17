[简体中文](#简体中文) | [English](#english)

# WebView2 运行时修复工具

Microsoft Edge WebView2 运行时一键修复工具。面向普通用户：当 WebView2 出现安装损坏、卸载失败、重装失败等问题时，双击运行，点击一次“一键修复”，自动完成清理与从微软官方重新安装。

- 单一 32 位（x86）可执行文件，在 Windows 10/11 的 x64 与 x86 系统上均可运行。
- .NET 10 NativeAOT 编译，无运行时依赖，单文件约 4.5 MB。
- 原生 Win32 界面，不依赖 WebView2 本身（避免“WebView2 坏了导致修复工具也打不开”）。
- 界面支持简体中文 / English，可在右上角随时切换；首次运行跟随 Windows 用户显示语言，非简体中文环境默认英文。
- 不内嵌安装包，安装器每次从微软官方链接在线下载并校验。

## 修复流程

1. 检测机器级（32/64 位注册表视图）与当前用户级 WebView2 安装状态；任一位置存在完整可用的安装即显示“已安装且完整”，不再区分机器级或用户级。
2. 将 WebView2 相关注册表导出备份到 `%ProgramData%\WebView2Repair\backup\<时间戳>`。
3. 结束正在运行的 `msedgewebview2.exe` 等占用进程。
4. 调用已安装的官方 `setup.exe --force-uninstall` 执行卸载；如仍残留，则清理 WebView2 专属 GUID 的注册表项与运行时目录 `Application`（保留 `%LocalAppData%\Microsoft\EdgeWebView\User Data` 等应用数据，不触碰系统自带的 `C:\Windows\System32\Microsoft-Edge-WebView`）。
5. 临时停止 `edgeupdate` / `edgeupdatem` 服务，清理完成后恢复。
6. 从微软官方链接 `https://go.microsoft.com/fwlink/p/?LinkId=2124703` 下载 Microsoft Edge Update Setup，并校验：
   - WinVerifyTrust 数字签名有效；
   - 签名者为 Microsoft Corporation；
   - 文件版本信息中的公司/产品名匹配。
7. 静默执行安装器（`/silent /install`），等待并复检安装结果。

全过程日志写入 `%ProgramData%\WebView2Repair\logs\repair-<时间戳>.log`，修复结果会直接显示在主界面中，并附带日志与备份路径。

## 使用

1. 双击 `WebView2Repair.exe`，界面会显示当前 WebView2 状态与修复说明；右上角可切换中文 / English。
2. 点击“一键修复”（英文界面为 “Repair Now”）后直接开始，无需二次确认。
3. 在 UAC 提权窗口中允许管理员权限（修复需要写注册表与 Program Files）。
4. 等待下载与安装完成，主界面会以醒目的成功卡片显示修复结果，点击“完成”关闭窗口；失败时可直接点击“重试修复”。

### 命令行

```text
WebView2Repair.exe                     启动图形界面
WebView2Repair.exe --diagnose [文件]    只读检测并输出诊断信息（默认写到控制台/临时文件）
WebView2Repair.exe --verify-file <文件> [输出文件]
                                       校验指定安装包的数字签名与产品信息
WebView2Repair.exe --repair            以管理员身份直接开始修复（UAC 重启时使用）
```

## 构建

环境要求：

- .NET SDK 10（已在 10.0.101 上验证）
- Visual Studio 2022/2026 的“使用 C++ 的桌面开发”工作负载（NativeAOT 链接所需）

```powershell
.\build.ps1
```

输出：`artifacts\publish\WebView2Repair.exe`（win-x86 NativeAOT 单文件）。

手动构建：

```powershell
dotnet publish src\WebView2Repair\WebView2Repair.csproj -c Release -r win-x86 -p:PublishAot=true -o artifacts\publish
```

## 关于杀毒软件误报

本工具当前没有代码签名证书，且行为包含“结束进程、删除 WebView2 注册表项与目录、释放并执行下载的安装器”，可能被部分杀毒软件启发式规则误报或触发 SmartScreen 提示。这是无签名修复类工具的常见情况，建议：

- 将文件上传至 VirusTotal 等平台复核；如确认误报，向杀毒厂商提交样本申诉。
- 从本仓库源码自行构建，核对产物哈希后再分发。

程序不会联网访问微软官方链接以外的地址，不包含自启动、驻留、注入等逻辑。

## 测试状态

- 已验证：x86 NativeAOT 编译与启动、Win32 界面显示与 DPI 缩放、只读检测（`--diagnose`）、安装包签名校验（`--verify-file`）。
- 完整修复流程会修改 WebView2 安装，请在虚拟机或可接受重装 WebView2 的测试机上、以管理员身份验证后再用于生产环境。

## 目录结构

```text
src/WebView2Repair/
  Program.cs                 入口与命令行模式
  UI/MainWindow.cs           原生 Win32 界面与提权/进度逻辑
  Core/RepairEngine.cs       修复流程编排
  Core/WebView2Detector.cs   WebView2 状态检测
  Core/InstallerVerifier.cs  安装器签名与产品信息校验
  Core/EdgeUpdateServices.cs Edge Update 服务暂停/恢复
  Core/Elevation.cs          UAC 提权
  Core/AppLog.cs             日志与备份目录
  Core/Localization.cs       简体中文 / English 文案与语言选择
  Core/NativeMethods.cs      Win32 P/Invoke
```

---

# English

One-click repair tool for Microsoft Edge WebView2 Runtime. Designed for end users: when WebView2 is damaged, cannot be uninstalled, or fails to reinstall, double-click the app and click "Repair Now" once. It automatically cleans up the broken runtime and reinstalls it from Microsoft.

- Single 32-bit (x86) executable; runs on both x64 and x86 editions of Windows 10/11.
- Built with .NET 10 NativeAOT, no runtime dependencies, single file about 4.5 MB.
- Native Win32 UI with no dependency on WebView2 itself (so a broken WebView2 won't prevent the repair tool from starting).
- UI supports Simplified Chinese / English, switchable from the top-right corner at any time. On first run it follows the Windows display language and defaults to English outside Simplified Chinese locales.
- Installer is not bundled; it is downloaded and verified from the official Microsoft link on every repair.

## Repair Process

1. Detect WebView2 installations at machine level (32/64-bit registry views) and current-user level. If a complete usable installation exists in any scope, status is shown as "Installed and intact"; machine vs. per-user scope is not emphasized.
2. Back up WebView2-related registry keys to `%ProgramData%\WebView2Repair\backup\<timestamp>`.
3. Terminate running processes using WebView2, such as `msedgewebview2.exe`.
4. Run the installed official `setup.exe --force-uninstall` uninstaller. If residual entries remain, remove the WebView2-specific GUID registry keys and the runtime `Application` directory (keeping app data such as `%LocalAppData%\Microsoft\EdgeWebView\User Data`, and never touching the system-bundled `C:\Windows\System32\Microsoft-Edge-WebView`).
5. Temporarily stop the `edgeupdate` / `edgeupdatem` services and restore them after cleanup.
6. Download Microsoft Edge Update Setup from the official link `https://go.microsoft.com/fwlink/p/?LinkId=2124703` and verify:
   - Valid WinVerifyTrust digital signature;
   - Signer is Microsoft Corporation;
   - Company/product names in file version info match.
7. Run the installer silently (`/silent /install`), wait for completion, and re-check the installation.

The full log is written to `%ProgramData%\WebView2Repair\logs\repair-<timestamp>.log`. The repair result is shown directly in the main window, together with the log and backup paths.

## Usage

1. Double-click `WebView2Repair.exe`; the UI shows the current WebView2 status and a short explanation of what repair does. Use the top-right control to switch between 中文 / English.
2. Click "Repair Now" (or "一键修复" in Chinese) to start immediately; no second confirmation dialog.
3. Approve the UAC elevation prompt (repair needs access to the registry and Program Files).
4. Wait for download and installation to finish. A prominent success card appears in the main window; click "Done" to close it, or "Try Again" if repair failed.

### Command Line

```text
WebView2Repair.exe                     Launch the graphical UI
WebView2Repair.exe --diagnose [file]   Read-only detection and diagnostic output (defaults to console/temp file)
WebView2Repair.exe --verify-file <file> [output file]
                                       Verify the digital signature and product info of a specified installer
WebView2Repair.exe --repair            Start repair directly as administrator (used by UAC relaunch)
```

## Build

Requirements:

- .NET SDK 10 (verified with 10.0.101)
- Visual Studio 2022/2026 "Desktop development with C++" workload (required for NativeAOT linking)

```powershell
.\build.ps1
```

Output: `artifacts\publish\WebView2Repair.exe` (win-x86 NativeAOT single file).

Manual build:

```powershell
dotnet publish src\WebView2Repair\WebView2Repair.csproj -c Release -r win-x86 -p:PublishAot=true -o artifacts\publish
```

## Antivirus False Positives

This tool currently has no code-signing certificate and performs actions such as terminating processes, deleting WebView2 registry keys and directories, and launching a downloaded installer. Some antivirus heuristics may flag it or trigger SmartScreen warnings. This is common for unsigned repair utilities. Recommendations:

- Upload the binary to VirusTotal or similar services for review; if misdetected, submit a false-positive report to the vendor.
- Build from source in this repository and verify the binary hash before distributing.

The program does not connect to any endpoints other than official Microsoft links and contains no auto-start, resident background, or injection logic.

## Test Status

- Verified: x86 NativeAOT build and startup, Win32 UI rendering and DPI scaling, read-only detection (`--diagnose`), and installer signature verification (`--verify-file`).
- The full repair flow modifies the WebView2 installation. Validate as administrator in a VM or on a test machine where reinstalling WebView2 is acceptable before production use.

## Project Structure

```text
src/WebView2Repair/
  Program.cs                 Entry point and command-line modes
  UI/MainWindow.cs           Native Win32 UI, elevation, and progress logic
  Core/RepairEngine.cs       Repair workflow orchestration
  Core/WebView2Detector.cs   WebView2 status detection
  Core/InstallerVerifier.cs  Installer signature and product validation
  Core/EdgeUpdateServices.cs Pause/resume Edge Update services
  Core/Elevation.cs          UAC elevation
  Core/AppLog.cs             Logging and backup directories
  Core/Localization.cs       Simplified Chinese / English strings and language selection
  Core/NativeMethods.cs      Win32 P/Invoke
```