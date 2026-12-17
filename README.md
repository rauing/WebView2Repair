# WebView2 运行时修复工具

Microsoft Edge WebView2 运行时一键修复工具。面向普通用户：当 WebView2 出现安装损坏、卸载失败、重装失败等问题时，双击运行，点击一次“一键修复”，自动完成清理与从微软官方重新安装。

- 单一 32 位（x86）可执行文件，在 Windows 10/11 的 x64 与 x86 系统上均可运行。
- .NET 10 NativeAOT 编译，无运行时依赖，单文件约 4.4 MB。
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

全过程日志写入 `%ProgramData%\WebView2Repair\logs\repair-<时间戳>.log`，修复结果弹窗中会显示日志与备份路径。

## 使用

1. 双击 `WebView2Repair.exe`，界面会显示当前 WebView2 状态；右上角可切换中文 / English。
2. 点击“一键修复”（英文界面为 “Repair Now”），阅读确认提示后继续。
3. 在 UAC 提权窗口中允许管理员权限（修复需要写注册表与 Program Files）。
4. 等待下载与安装完成，按提示查看结果。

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