using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace WebView2Repair.Core;

public sealed record RepairProgress(int Step, int TotalSteps, string Message);

public sealed class RepairResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = "";
    public string? InstalledVersion { get; init; }
    public string? LogPath { get; init; }
    public string? BackupDirectory { get; init; }
}

public static class RepairEngine
{
    public const int TotalSteps = 8;
    private const string InstallerUrl = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";

    public static RepairResult Run(Action<RepairProgress> progress)
    {
        using var log = new AppLog();
        var services = new EdgeUpdateServices();
        var backupDir = log.CreateBackupDirectory();
        try
        {
            log.Info("========== WebView2 修复开始 ==========");
            log.Info($"OS: {Environment.OSVersion.VersionString}; 64BitOS={Environment.Is64BitOperatingSystem}; 64BitProcess={Environment.Is64BitProcess}; Elevated={Elevation.IsElevated()}");
            if (!Elevation.IsElevated())
                return new RepairResult { Success = false, Message = Loc.T("err_admin_required"), LogPath = log.LogPath, BackupDirectory = backupDir };

            // 1. 检测
            progress(new RepairProgress(1, TotalSteps, Loc.T("progress_detect")));
            var before = WebView2Detector.Detect();
            log.Info("修复前状态：\n" + before.Summary);
            LogDetailedState(before, log);
            SaveStateSnapshot(before, backupDir, log);

            // 2. 备份
            progress(new RepairProgress(2, TotalSteps, Loc.T("progress_backup")));
            BackupRegistry(log, backupDir);

            // 3. 结束占用进程
            progress(new RepairProgress(3, TotalSteps, Loc.T("progress_kill")));
            KillWebView2Processes(log);

            // 4. 尝试官方卸载
            progress(new RepairProgress(4, TotalSteps, Loc.T("progress_uninstall")));
            TryUninstall(log, before);

            // 5. 清理残留
            progress(new RepairProgress(5, TotalSteps, Loc.T("progress_cleanup")));
            services.StopAll(log);
            try
            {
                CleanupRegistry(log);
                CleanupDirectories(before, log);
            }
            finally
            {
                services.Restore(log);
            }

            // 6. 下载并验签
            progress(new RepairProgress(6, TotalSteps, Loc.T("progress_download")));
            var installerPath = DownloadAndVerifyInstaller(log);

            // 7. 安装
            progress(new RepairProgress(7, TotalSteps, Loc.T("progress_install")));
            try
            {
                RunInstaller(installerPath, log);
            }
            finally
            {
                TryDeleteFile(installerPath, log);
            }

            // 8. 验证
            progress(new RepairProgress(8, TotalSteps, Loc.T("progress_verify")));
            var after = WaitForHealthy(TimeSpan.FromSeconds(90), log);
            if (after.Status == RuntimeStatus.Healthy && !string.IsNullOrWhiteSpace(after.InstalledVersion))
            {
                var message = Loc.F("result_success", after.InstalledVersion);
                log.Info("修复成功：" + message);
                return new RepairResult
                {
                    Success = true,
                    Message = message,
                    InstalledVersion = after.InstalledVersion,
                    LogPath = log.LogPath,
                    BackupDirectory = backupDir
                };
            }

            log.Info("修复后仍未检测到完整安装：" + after.Summary);
            return new RepairResult
            {
                Success = false,
                Message = Loc.F("result_failed_not_detected", after.Summary),
                LogPath = log.LogPath,
                BackupDirectory = backupDir
            };
        }
        catch (Exception ex)
        {
            log.Info("修复失败（异常）：" + ex);
            return new RepairResult
            {
                Success = false,
                Message = ex.Message,
                LogPath = log.LogPath,
                BackupDirectory = backupDir
            };
        }
        finally
        {
            services.Restore(log);
            log.Info("========== WebView2 修复结束 ==========");
        }
    }

    private static void LogDetailedState(DetectionResult state, AppLog log)
    {
        foreach (var r in state.All)
        {
            log.Info($"  [{r.Probe.ShortName}] exists={r.KeyExists} pv={r.Version} valid={r.IsValidVersion} fileExists={r.FileExists} location={r.Location} silentUninstall={r.SilentUninstall}");
        }
        foreach (var dir in state.ResidualDirectories)
            log.Info("  残留目录: " + dir);
    }

    private static void SaveStateSnapshot(DetectionResult state, string backupDir, AppLog log)
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine($"64 位系统: {Environment.Is64BitOperatingSystem}；32 位进程: {!Environment.Is64BitProcess}");
            sb.AppendLine(state.Summary);
            sb.AppendLine();
            foreach (var r in state.All)
                sb.AppendLine($"[{r.Probe.ShortName}] exists={r.KeyExists} pv={r.Version} fileExists={r.FileExists} location={r.Location}");
            foreach (var dir in state.ResidualDirectories)
                sb.AppendLine("残留目录: " + dir);
            File.WriteAllText(Path.Combine(backupDir, "state.txt"), sb.ToString(), new UTF8Encoding(false));
        }
        catch (Exception ex)
        {
            log.Info("写入状态快照失败：" + ex.Message);
        }
    }

    private static void BackupRegistry(AppLog log, string backupDir)
    {
        var regExe = Path.Combine(Environment.SystemDirectory, "reg.exe");
        var exported = 0;
        foreach (var probe in WebView2Detector.GetProbes())
        {
            exported += BackupOneKey(log, regExe, probe, probe.ClientsPath, probe.DisplayClientsKeyForRegExe,
                $"{probe.ShortName}_Clients.reg", backupDir);
            exported += BackupOneKey(log, regExe, probe, probe.ClientStatePath, probe.DisplayClientStateKeyForRegExe,
                $"{probe.ShortName}_ClientState.reg", backupDir);
        }
        log.Info($"注册表备份完成，共导出 {exported} 项到：{backupDir}");
    }

    private static int BackupOneKey(AppLog log, string regExe, RegProbe probe, string subPath,
        string keyForReg, string fileName, string backupDir)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(probe.Hive, probe.View);
            using var key = baseKey.OpenSubKey(subPath, false);
            if (key is null)
                return 0;
        }
        catch
        {
            return 0;
        }

        var outPath = Path.Combine(backupDir, fileName);
        var args = $"export \"{keyForReg}\" \"{outPath}\" /y";
        if (!string.IsNullOrEmpty(probe.RegViewArg))
            args += " " + probe.RegViewArg;

        var result = RunHiddenProcess(regExe, args, 30_000, log);
        if (result.ExitCode == 0 && File.Exists(outPath))
        {
            log.Info($"已备份：{keyForReg} -> {outPath}");
            return 1;
        }

        log.Info($"备份失败（退出码 {result.ExitCode}）：{keyForReg} {result.StdErr.Trim()}");
        return 0;
    }

    private static void KillWebView2Processes(AppLog log)
    {
        for (var round = 0; round < 2; round++)
        {
            Process[] processes;
            try
            {
                processes = Process.GetProcessesByName("msedgewebview2");
            }
            catch (Exception ex)
            {
                log.Info("枚举 msedgewebview2 进程失败：" + ex.Message);
                return;
            }

            if (processes.Length == 0)
            {
                log.Info("未发现 msedgewebview2.exe 进程。");
                return;
            }

            log.Info($"发现 {processes.Length} 个 msedgewebview2.exe 进程（第 {round + 1} 轮）。");
            foreach (var p in processes)
            {
                try
                {
                    log.Info($"结束进程 PID={p.Id}");
                    p.Kill();
                }
                catch (Exception ex)
                {
                    log.Info($"结束进程 PID={p.Id} 失败：{ex.Message}");
                }
                finally
                {
                    p.Dispose();
                }
            }

            Thread.Sleep(800);
        }
    }

    private static void TryUninstall(AppLog log, DetectionResult before)
    {
        var commands = new List<(string Exe, string Args)>();
        foreach (var reg in before.Registrations.Where(r => r.IsValidVersion))
        {
            if (!TryGetUninstallCommand(reg, out var exe, out var args))
                continue;
            if (!commands.Any(c => string.Equals(c.Exe, exe, StringComparison.OrdinalIgnoreCase) &&
                                   string.Equals(c.Args, args, StringComparison.Ordinal)))
            {
                commands.Add((exe, args));
            }
        }

        if (commands.Count == 0)
        {
            log.Info("未找到可用的官方卸载程序 setup.exe，直接进入残留清理。");
            return;
        }

        foreach (var (exe, args) in commands)
        {
            log.Info($"执行官方卸载程序：\"{exe}\" {args}");
            var result = RunHiddenProcess(exe, args, 180_000, log);
            log.Info($"卸载程序退出码：{result.ExitCode}" +
                     (string.IsNullOrWhiteSpace(result.StdOut) ? "" : $"；输出：{result.StdOut.Trim()}") +
                     (string.IsNullOrWhiteSpace(result.StdErr) ? "" : $"；错误：{result.StdErr.Trim()}"));
        }
    }

    private static bool TryGetUninstallCommand(RegistrationInfo reg, out string exe, out string args)
    {
        exe = "";
        args = "";

        if (!string.IsNullOrWhiteSpace(reg.SilentUninstall) &&
            TrySplitCommandLine(reg.SilentUninstall, out var silentExe, out var silentArgs))
        {
            using (new FsRedirectionScope())
            {
                if (File.Exists(silentExe))
                {
                    exe = silentExe;
                    args = silentArgs;
                    return true;
                }
            }
        }

        if (string.IsNullOrWhiteSpace(reg.Location) || string.IsNullOrWhiteSpace(reg.Version))
            return false;

        using (new FsRedirectionScope())
        {
            var setup = Path.Combine(reg.Location, reg.Version, "Installer", "setup.exe");
            if (!File.Exists(setup))
                return false;

            exe = setup;
            args = reg.Probe.IsPerUser
                ? "--uninstall --msedgewebview --verbose-logging --force-uninstall"
                : "--uninstall --msedgewebview --system-level --verbose-logging --force-uninstall";
            return true;
        }
    }

    private static bool TrySplitCommandLine(string commandLine, out string exe, out string args)
    {
        exe = "";
        args = "";
        var text = commandLine.Trim();
        if (text.Length == 0)
            return false;

        if (text.StartsWith('"'))
        {
            var end = text.IndexOf('"', 1);
            if (end < 0)
                return false;
            exe = text[1..end];
            args = text[(end + 1)..].Trim();
            return exe.Length > 0;
        }

        var exeIndex = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIndex > 0)
        {
            var cut = exeIndex + 4;
            exe = text[..cut].Trim();
            args = text[cut..].Trim();
            return true;
        }

        var space = text.IndexOf(' ');
        if (space < 0)
        {
            exe = text;
            args = "";
        }
        else
        {
            exe = text[..space];
            args = text[(space + 1)..].Trim();
        }
        return exe.Length > 0;
    }

    private static void CleanupRegistry(AppLog log)
    {
        var removed = 0;
        foreach (var probe in WebView2Detector.GetProbes())
        {
            foreach (var (path, kind, display) in new[]
                     {
                         (probe.ClientsPath, "Clients", probe.DisplayPrefix + @"\Microsoft\EdgeUpdate\Clients\" + WebView2Detector.WebView2ClientGuid),
                         (probe.ClientStatePath, "ClientState", probe.DisplayPrefix + @"\Microsoft\EdgeUpdate\ClientState\" + WebView2Detector.WebView2ClientGuid)
                     })
            {
                try
                {
                    using var baseKey = RegistryKey.OpenBaseKey(probe.Hive, probe.View);
                    using (var existing = baseKey.OpenSubKey(path, false))
                    {
                        if (existing is null)
                            continue;
                    }
                    baseKey.DeleteSubKeyTree(path, false);
                    removed++;
                    log.Info($"已删除注册表项：{display}（{probe.ShortName}）");
                }
                catch (Exception ex)
                {
                    log.Info($"删除注册表项失败 {probe.ShortName}/{kind}：{ex.Message}");
                }
            }
        }
        log.Info($"注册表清理完成，共删除 {removed} 项。");
    }

    private static void CleanupDirectories(DetectionResult before, AppLog log)
    {
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var reg in before.Registrations)
        {
            if (string.IsNullOrWhiteSpace(reg.Location))
                continue;
            try
            {
                var location = Path.GetFullPath(reg.Location.Trim()).TrimEnd('\\');
                const string suffix = @"\Application";
                if (location.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    var root = location[..^suffix.Length].TrimEnd('\\');
                    if (WebView2Detector.IsAllowedWebViewRoot(root))
                        targets.Add(location);
                    else
                        log.Info($"跳过不在白名单内的目录：{location}");
                }
            }
            catch (Exception ex)
            {
                log.Info("解析安装目录失败：" + ex.Message);
            }
        }

        using (new FsRedirectionScope())
        {
            foreach (var root in WebView2Detector.GetDefaultRoots())
            {
                try
                {
                    // 仅清理运行时目录 Application，保留 Microsoft\EdgeWebView\User Data 等应用数据。
                    var appDir = Path.Combine(root, "Application");
                    if (Directory.Exists(appDir))
                        targets.Add(appDir);
                }
                catch
                {
                    // 忽略
                }
            }

            foreach (var dir in targets)
                DeleteDirectoryRobust(dir, log);
        }
    }

    private static void DeleteDirectoryRobust(string dir, AppLog log)
    {
        if (!Directory.Exists(dir))
            return;

        log.Info("删除目录：" + dir);
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                ClearAttributes(dir);
                Directory.Delete(dir, recursive: true);
                log.Info("目录已删除：" + dir);
                return;
            }
            catch (Exception ex)
            {
                log.Info($"删除目录失败（第 {attempt} 次）：{ex.Message}");
                Thread.Sleep(400);
            }
        }

        try
        {
            var old = dir + ".old." + DateTime.Now.ToString("yyyyMMddHHmmss");
            Directory.Move(dir, old);
            var scheduled = NativeMethods.MoveFileExW(old, null, 0x4 /* MOVEFILE_DELAY_UNTIL_REBOOT */);
            if (scheduled)
                log.Info("目录被占用，已重命名并计划在重启后删除：" + old);
            else
                log.Info($"目录被占用，已重命名为 {old}，但计划重启后删除失败（{Marshal.GetLastWin32Error()}）。");
        }
        catch (Exception ex)
        {
            log.Info("重命名残留目录失败：" + ex.Message);
        }
    }

    private static void ClearAttributes(string dir)
    {
        try
        {
            foreach (var sub in Directory.EnumerateDirectories(dir, "*", SearchOption.AllDirectories))
            {
                try { File.SetAttributes(sub, FileAttributes.Directory); } catch { }
            }
            foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            {
                try { File.SetAttributes(file, FileAttributes.Normal); } catch { }
            }
        }
        catch
        {
            // 忽略个别文件/目录的属性修改失败
        }
    }

    private static string DownloadAndVerifyInstaller(AppLog log)
    {
        var dir = Path.Combine(Path.GetTempPath(), "WebView2Repair");
        Directory.CreateDirectory(dir);
        var target = Path.Combine(dir, $"MicrosoftEdgeWebview2Setup_{DateTime.Now:yyyyMMddHHmmss}.exe");

        Exception? lastError = null;
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                log.Info($"下载官方引导程序（第 {attempt} 次）：{InstallerUrl}");
                using (var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5)))
                using (var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan })
                {
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("WebView2Repair/1.0");
                    using var response = client.GetAsync(InstallerUrl, HttpCompletionOption.ResponseHeadersRead, cts.Token).GetAwaiter().GetResult();
                    response.EnsureSuccessStatusCode();
                    log.Info($"HTTP {(int)response.StatusCode}，最终地址：{response.RequestMessage?.RequestUri}");
                    using var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None);
                    using var input = response.Content.ReadAsStreamAsync(cts.Token).GetAwaiter().GetResult();
                    input.CopyToAsync(output, cts.Token).GetAwaiter().GetResult();
                }

                var fileInfo = new FileInfo(target);
                log.Info($"下载完成：{target}（{fileInfo.Length} 字节）");

                if (!InstallerVerifier.Verify(target, out var detail))
                {
                    TryDeleteFile(target, log);
                    throw new InvalidOperationException(Loc.F("err_download_verify_prefix", detail));
                }

                log.Info("安装程序验签通过：" + detail);
                return target;
            }
            catch (Exception ex)
            {
                lastError = ex;
                log.Info($"下载或验签失败：{ex.Message}");
                TryDeleteFile(target, log);
                if (attempt < 2)
                    Thread.Sleep(1500);
            }
        }

        throw new InvalidOperationException(Loc.F("err_download_failed", lastError?.Message), lastError);
    }

    private static void RunInstaller(string installerPath, AppLog log)
    {
        var psi = new ProcessStartInfo
        {
            FileName = installerPath,
            Arguments = "/silent /install",
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(installerPath) ?? Path.GetTempPath()
        };

        log.Info($"启动安装程序：\"{installerPath}\" /silent /install");
        using var process = Process.Start(psi);
        if (process is null)
            throw new InvalidOperationException(Loc.T("err_start_installer"));

        log.Info($"安装程序已启动，PID={process.Id}，等待安装完成…");
        if (!process.WaitForExit(20 * 60 * 1000))
        {
            log.Info("等待安装程序超时（20 分钟），结束安装进程并继续检测安装结果。");
            try { process.Kill(entireProcessTree: true); } catch (Exception ex) { log.Info("结束安装程序进程失败：" + ex.Message); }
            return;
        }

        log.Info($"安装程序退出码：{process.ExitCode}");
    }

    private static DetectionResult WaitForHealthy(TimeSpan maxWait, AppLog log)
    {
        var sw = Stopwatch.StartNew();
        var last = WebView2Detector.Detect();
        while (true)
        {
            log.Info($"复检：{last.Status}，版本={last.InstalledVersion ?? "无"}");
            if (last.Status == RuntimeStatus.Healthy)
                return last;
            if (sw.Elapsed >= maxWait)
                return last;
            Thread.Sleep(3000);
            last = WebView2Detector.Detect();
        }
    }

    private static void TryDeleteFile(string path, AppLog log)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex)
        {
            log.Info("清理临时安装程序失败：" + ex.Message);
        }
    }

    private static (int ExitCode, string StdOut, string StdErr) RunHiddenProcess(
        string fileName, string arguments, int timeoutMs, AppLog log)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var process = Process.Start(psi);
            if (process is null)
                return (-1, "", "无法启动进程");

            var outTask = process.StandardOutput.ReadToEndAsync();
            var errTask = process.StandardError.ReadToEndAsync();

            var exited = process.WaitForExit(timeoutMs);
            if (!exited)
            {
                log.Info($"等待进程超时（{timeoutMs} ms）：{Path.GetFileName(fileName)}");
                try { process.Kill(entireProcessTree: true); } catch { }
            }

            string stdout = "";
            string stderr = "";
            try { stdout = outTask.GetAwaiter().GetResult(); } catch { }
            try { stderr = errTask.GetAwaiter().GetResult(); } catch { }
            return (exited ? process.ExitCode : -1, stdout, stderr);
        }
        catch (Exception ex)
        {
            return (-1, "", ex.Message);
        }
    }
}

public static class Diagnostics
{
    public static string BuildDiagnoseText()
    {
        var d = WebView2Detector.Detect();
        var sb = new StringBuilder();
        sb.AppendLine("WebView2Repair 诊断信息");
        sb.AppendLine("时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine($"OS: {Environment.OSVersion.VersionString} (64BitOS={Environment.Is64BitOperatingSystem}, 64BitProcess={Environment.Is64BitProcess})");
        sb.AppendLine($"Elevated: {Elevation.IsElevated()}");
        sb.AppendLine($"Status: {d.Status}");
        sb.AppendLine($"InstalledVersion: {d.InstalledVersion ?? "(none)"}");
        sb.AppendLine("Summary:");
        sb.AppendLine(d.Summary);
        sb.AppendLine("Probes:");
        foreach (var r in d.All)
        {
            sb.AppendLine($"  [{r.Probe.ShortName}] view={r.Probe.View} exists={r.KeyExists} pv={r.Version} valid={r.IsValidVersion} fileExists={r.FileExists} location={r.Location} silentUninstall={r.SilentUninstall}");
        }
        sb.AppendLine("ResidualDirs:");
        foreach (var dir in d.ResidualDirectories)
            sb.AppendLine("  " + dir);
        return sb.ToString();
    }
}