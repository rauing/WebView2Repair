using Microsoft.Win32;

namespace WebView2Repair.Core;

public enum RuntimeStatus
{
    Healthy,
    Broken,
    Residual,
    NotInstalled
}

public sealed class RegProbe
{
    public string Label { get; init; } = "";
    public string ViewTag { get; init; } = "";
    public bool IsPerUser { get; init; }
    public RegistryHive Hive { get; init; }
    public RegistryView View { get; init; }
    public string ClientsPath { get; init; } = "";
    public string ClientStatePath { get; init; } = "";
    public string DisplayPrefix { get; init; } = "";
    public string ShortName { get; init; } = "";
    public string? RegViewArg { get; init; }

    public string DisplayClientsPath => $@"{DisplayPrefix}\Microsoft\EdgeUpdate\Clients\{WebView2Detector.WebView2ClientGuid}";
    public string DisplayClientsKeyForRegExe => $@"{(Hive == RegistryHive.LocalMachine ? "HKLM" : "HKCU")}\{(IsPerUser ? "Software" : "SOFTWARE")}\Microsoft\EdgeUpdate\Clients\{WebView2Detector.WebView2ClientGuid}";
    public string DisplayClientStateKeyForRegExe => $@"{(Hive == RegistryHive.LocalMachine ? "HKLM" : "HKCU")}\{(IsPerUser ? "Software" : "SOFTWARE")}\Microsoft\EdgeUpdate\ClientState\{WebView2Detector.WebView2ClientGuid}";
}

public sealed class RegistrationInfo
{
    public RegProbe Probe { get; init; } = null!;
    public bool KeyExists { get; set; }
    public string Version { get; set; } = "";
    public string Location { get; set; } = "";
    public string SilentUninstall { get; set; } = "";
    public Version? ParsedVersion { get; set; }
    public bool IsValidVersion { get; set; }
    public bool FileExists { get; set; }
    public string? ExePath { get; set; }

    public string ScopeDisplay => Probe.IsPerUser ? Loc.T("scope_user") : Loc.T("scope_machine");
}

public sealed class DetectionResult
{
    public List<RegistrationInfo> All { get; } = new();
    public List<RegistrationInfo> Registrations => All.Where(x => x.KeyExists).ToList();
    public List<string> ResidualDirectories { get; } = new();
    public RuntimeStatus Status { get; set; }
    public string? InstalledVersion { get; set; }
    public string StatusTitle { get; set; } = "";
    public string StatusDetail { get; set; } = "";
    public string Summary { get; set; } = "";
}

public static class WebView2Detector
{
    public const string WebView2ClientGuid = "{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
    public const string ClientsSubKey = @"SOFTWARE\Microsoft\EdgeUpdate\Clients\" + WebView2ClientGuid;
    public const string ClientStateSubKey = @"SOFTWARE\Microsoft\EdgeUpdate\ClientState\" + WebView2ClientGuid;
    public const string UserClientsSubKey = @"Software\Microsoft\EdgeUpdate\Clients\" + WebView2ClientGuid;
    public const string UserClientStateSubKey = @"Software\Microsoft\EdgeUpdate\ClientState\" + WebView2ClientGuid;

    public static IReadOnlyList<RegProbe> GetProbes()
    {
        var probes = new List<RegProbe>();
        if (Environment.Is64BitOperatingSystem)
        {
            probes.Add(new RegProbe
            {
                Label = "机器级",
                ViewTag = "32 位视图",
                IsPerUser = false,
                Hive = RegistryHive.LocalMachine,
                View = RegistryView.Registry32,
                ClientsPath = ClientsSubKey,
                ClientStatePath = ClientStateSubKey,
                DisplayPrefix = @"HKLM\SOFTWARE\WOW6432Node",
                ShortName = "Machine32",
                RegViewArg = "/reg:32"
            });
            probes.Add(new RegProbe
            {
                Label = "机器级",
                ViewTag = "64 位视图",
                IsPerUser = false,
                Hive = RegistryHive.LocalMachine,
                View = RegistryView.Registry64,
                ClientsPath = ClientsSubKey,
                ClientStatePath = ClientStateSubKey,
                DisplayPrefix = @"HKLM\SOFTWARE",
                ShortName = "Machine64",
                RegViewArg = "/reg:64"
            });
        }
        else
        {
            probes.Add(new RegProbe
            {
                Label = "机器级",
                ViewTag = "",
                IsPerUser = false,
                Hive = RegistryHive.LocalMachine,
                View = RegistryView.Default,
                ClientsPath = ClientsSubKey,
                ClientStatePath = ClientStateSubKey,
                DisplayPrefix = @"HKLM\SOFTWARE",
                ShortName = "Machine32",
                RegViewArg = null
            });
        }

        probes.Add(new RegProbe
        {
            Label = "当前用户",
            ViewTag = "",
            IsPerUser = true,
            Hive = RegistryHive.CurrentUser,
            View = RegistryView.Default,
            ClientsPath = UserClientsSubKey,
            ClientStatePath = UserClientStateSubKey,
            DisplayPrefix = @"HKCU\Software",
            ShortName = "User",
            RegViewArg = null
        });
        return probes;
    }

    public static DetectionResult Detect()
    {
        var result = new DetectionResult();
        foreach (var probe in GetProbes())
        {
            var info = ReadRegistration(probe);
            result.All.Add(info);
        }

        using (new FsRedirectionScope())
        {
            foreach (var root in GetDefaultRoots())
            {
                try
                {
                    // 只检查运行时所在的 Application 子目录，避免把 %LocalAppData%\Microsoft\EdgeWebView\User Data 误判为残留。
                    var appDir = Path.Combine(root, "Application");
                    if (Directory.Exists(appDir))
                        result.ResidualDirectories.Add(appDir);
                }
                catch
                {
                    // 忽略单个路径的访问错误
                }
            }
        }

        var valid = result.All.Where(x => x.KeyExists && x.IsValidVersion).ToList();
        var invalid = result.All.Where(x => x.KeyExists && !x.IsValidVersion).ToList();
        var complete = valid.Where(x => x.FileExists).ToList();

        // 对依赖 WebView2 的程序来说，机器级或当前用户级只要有一份可用的完整安装即可。
        if (complete.Count > 0)
            result.Status = RuntimeStatus.Healthy;
        else if (valid.Count > 0 || invalid.Count > 0)
            result.Status = RuntimeStatus.Broken;
        else if (result.ResidualDirectories.Count > 0)
            result.Status = RuntimeStatus.Residual;
        else
            result.Status = RuntimeStatus.NotInstalled;

        result.InstalledVersion = complete.Select(x => x.Version).FirstOrDefault()
                                  ?? valid.Select(x => x.Version).FirstOrDefault();

        (result.StatusTitle, result.StatusDetail) = BuildStatusText(result, complete, valid);
        result.Summary = string.IsNullOrWhiteSpace(result.StatusDetail)
            ? result.StatusTitle
            : result.StatusTitle + "\n" + result.StatusDetail;
        return result;
    }

    private static RegistrationInfo ReadRegistration(RegProbe probe)
    {
        var info = new RegistrationInfo { Probe = probe };
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(probe.Hive, probe.View);
            using var key = baseKey.OpenSubKey(probe.ClientsPath, writable: false);
            if (key is null)
            {
                info.KeyExists = false;
                return info;
            }

            info.KeyExists = true;
            info.Version = (key.GetValue("pv") as string)?.Trim() ?? "";
            info.Location = (key.GetValue("location") as string)?.Trim() ?? "";
            info.SilentUninstall = (key.GetValue("SilentUninstall") as string)?.Trim() ?? "";

            if (Version.TryParse(info.Version, out var parsed) && parsed > new Version(0, 0, 0, 0))
            {
                info.ParsedVersion = parsed;
                info.IsValidVersion = true;
                CheckFiles(info);
            }
        }
        catch
        {
            info.KeyExists = false;
        }
        return info;
    }

    private static void CheckFiles(RegistrationInfo info)
    {
        using var _ = new FsRedirectionScope();
        if (string.IsNullOrWhiteSpace(info.Location))
            return;

        try
        {
            var exact = Path.Combine(info.Location, info.Version, "msedgewebview2.exe");
            if (IsUsableExe(exact))
            {
                info.FileExists = true;
                info.ExePath = exact;
                return;
            }

            if (Directory.Exists(info.Location))
            {
                foreach (var dir in Directory.EnumerateDirectories(info.Location))
                {
                    var candidate = Path.Combine(dir, "msedgewebview2.exe");
                    if (IsUsableExe(candidate))
                    {
                        info.FileExists = true;
                        info.ExePath = candidate;
                        return;
                    }
                }
            }
        }
        catch
        {
            // 忽略检查错误，按文件缺失处理
        }
    }

    private static bool IsUsableExe(string path)
    {
        try
        {
            var info = new FileInfo(path);
            // 正常 msedgewebview2.exe 有数 MB，过小的文件视为被截断或损坏。
            return info.Exists && info.Length >= 500_000;
        }
        catch
        {
            return false;
        }
    }

    private static (string Title, string Detail) BuildStatusText(
        DetectionResult result, List<RegistrationInfo> complete, List<RegistrationInfo> valid)
    {
        switch (result.Status)
        {
            case RuntimeStatus.Healthy:
            {
                var version = complete.Select(x => x.Version).FirstOrDefault() ?? result.InstalledVersion ?? "";
                return (Loc.T("status_healthy"),
                    string.IsNullOrWhiteSpace(version) ? Loc.T("status_healthy_detail") : Loc.F("status_healthy_version", version));
            }
            case RuntimeStatus.Broken:
            {
                var version = valid.Select(x => x.Version).FirstOrDefault();
                return string.IsNullOrWhiteSpace(version)
                    ? (Loc.T("status_reg_invalid"), Loc.T("status_reg_invalid_detail"))
                    : (Loc.T("status_damaged"), Loc.F("status_damaged_detail", version));
            }
            case RuntimeStatus.Residual:
                return (Loc.T("status_residual"), Loc.T("status_residual_detail"));
            default:
                return (Loc.T("status_not_installed"), Loc.T("status_not_installed_detail"));
        }
    }

    public static List<string> GetDefaultRoots()
    {
        var bases = new List<string>();
        void Add(string? p)
        {
            if (!string.IsNullOrWhiteSpace(p))
                bases.Add(p!);
        }

        Add(Environment.GetEnvironmentVariable("ProgramFiles(x86)"));
        Add(Environment.GetEnvironmentVariable("ProgramW6432"));
        Add(Environment.GetEnvironmentVariable("ProgramFiles"));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

        var roots = new List<string>();
        foreach (var b in bases)
        {
            try
            {
                var root = Path.GetFullPath(Path.Combine(b, "Microsoft", "EdgeWebView")).TrimEnd('\\');
                if (!roots.Contains(root, StringComparer.OrdinalIgnoreCase))
                    roots.Add(root);
            }
            catch
            {
                // 忽略无效环境变量
            }
        }
        return roots;
    }

    public static bool IsAllowedWebViewRoot(string path)
    {
        try
        {
            var full = Path.GetFullPath(path).TrimEnd('\\');
            foreach (var root in GetDefaultRoots())
            {
                if (string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        catch
        {
            // 忽略
        }
        return false;
    }
}