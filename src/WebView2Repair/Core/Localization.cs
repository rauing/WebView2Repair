using System.Text;

namespace WebView2Repair.Core;

public enum AppLanguage
{
    ChineseSimplified,
    English
}

public static class Loc
{
    public static AppLanguage Current { get; private set; } = AppLanguage.English;

    private static readonly Dictionary<string, string> Zh = new()
    {
        ["app_title"] = "WebView2 运行时修复工具",
        ["heading"] = "WebView2 运行时修复工具",
        ["subtitle"] = "修复损坏或无法卸载的 Microsoft Edge WebView2 运行时",
        ["status_label"] = "当前状态",
        ["status_detecting"] = "正在检测…",
        ["idle_hint"] = "点击“一键修复”，将自动清理并按需从微软官方重新安装。",
        ["btn_repair"] = "一键修复",
        ["btn_repairing"] = "正在修复…",
        ["repair_preparing"] = "正在准备修复…",
        ["footer_hint"] = "需要管理员权限 · 自动备份注册表 · 日志位于 ProgramData\\WebView2Repair",
        ["lang_zh"] = "中文",
        ["lang_en"] = "EN",

        ["confirm_title"] = "确认修复",
        ["confirm_body"] = "一键修复将执行以下操作：\n\n1. 关闭正在使用 WebView2 的程序；\n2. 卸载并清理损坏的 Microsoft Edge WebView2 运行时（仅 WebView2 相关的注册表项与安装目录）；\n3. 从微软官方下载并重新安装运行时。\n\n当前状态：\n{0}\n\n是否继续？",
        ["status_unknown"] = "未知",
        ["result_repair_success_title"] = "修复成功",
        ["result_repair_failed_title"] = "修复失败",
        ["result_repair_incomplete"] = "修复未完成：",
        ["result_log_label"] = "日志：",
        ["result_backup_label"] = "备份：",
        ["repair_error_prefix"] = "修复过程中发生未处理的错误：",

        ["err_register_window"] = "窗口类注册失败，程序无法启动。",
        ["err_create_window"] = "主窗口创建失败，程序无法启动。",
        ["err_repair_in_progress_close"] = "修复正在进行中，请等待完成后再关闭窗口。",
        ["err_elevation_denied"] = "未获得管理员权限，无法执行修复。",
        ["err_admin_required"] = "需要管理员权限才能执行修复。",

        ["scope_user"] = "当前用户",
        ["scope_machine"] = "机器级",
        ["status_healthy"] = "已安装且完整",
        ["status_healthy_detail"] = "可正常使用",
        ["status_healthy_version"] = "版本 {0}",
        ["status_reg_invalid"] = "安装登记异常",
        ["status_reg_invalid_detail"] = "需要清理残留登记后重新安装",
        ["status_damaged"] = "安装已损坏",
        ["status_damaged_detail"] = "版本 {0} · 程序文件缺失，需要修复",
        ["status_residual"] = "存在残留文件",
        ["status_residual_detail"] = "未检测到完整可用的 WebView2 运行时",
        ["status_not_installed"] = "未安装 WebView2 运行时",
        ["status_not_installed_detail"] = "点击一键修复将从微软官方下载并安装",

        ["progress_detect"] = "正在检测 WebView2 状态…",
        ["progress_backup"] = "正在备份注册表…",
        ["progress_kill"] = "正在关闭占用 WebView2 的进程…",
        ["progress_uninstall"] = "正在卸载旧的 WebView2 运行时…",
        ["progress_cleanup"] = "正在清理残留文件与注册表…",
        ["progress_download"] = "正在下载并验证微软官方安装程序…",
        ["progress_install"] = "正在安装 Microsoft Edge WebView2（可能需要几分钟）…",
        ["progress_verify"] = "正在验证修复结果…",

        ["result_success"] = "已为您重新安装 Microsoft Edge WebView2 运行时，版本 {0}。",
        ["result_failed_not_detected"] = "安装程序已运行，但仍未检测到完整的 WebView2 运行时。\n{0}",
        ["err_download_verify_prefix"] = "下载的安装程序未通过微软签名验证：{0}",
        ["err_download_failed"] = "无法从微软官方获取 WebView2 安装程序，请检查网络连接后重试。\n{0}",
        ["err_start_installer"] = "无法启动下载的 WebView2 安装程序。",

        ["verify_file_missing"] = "文件不存在",
        ["verify_size_abnormal"] = "文件大小异常（{0} 字节）",
        ["verify_company_mismatch"] = "版本信息中的公司名称不是 Microsoft Corporation（{0}）",
        ["verify_product_mismatch"] = "版本信息中的产品名称异常（{0} / {1}）",
        ["verify_no_signature"] = "无法读取数字签名：{0}",
        ["verify_signer_mismatch"] = "签名者不是 Microsoft Corporation：{0}",
        ["verify_trust_failed"] = "WinVerifyTrust 校验失败（0x{0:X8}）",
        ["verify_exception"] = "验签异常：{0}",
        ["verify_valid"] = "签名有效；签名者：{0}；产品：{1}；文件版本：{2}"
    };

    private static readonly Dictionary<string, string> En = new()
    {
        ["app_title"] = "WebView2 Runtime Repair Tool",
        ["heading"] = "WebView2 Runtime Repair",
        ["subtitle"] = "Repair broken or unremovable Microsoft Edge WebView2 Runtime",
        ["status_label"] = "Current status",
        ["status_detecting"] = "Detecting…",
        ["idle_hint"] = "Click Repair Now to clean up and reinstall from Microsoft as needed.",
        ["btn_repair"] = "Repair Now",
        ["btn_repairing"] = "Repairing…",
        ["repair_preparing"] = "Preparing repair…",
        ["footer_hint"] = "Admin rights required · Registry backup · Logs in ProgramData\\WebView2Repair",
        ["lang_zh"] = "中文",
        ["lang_en"] = "EN",

        ["confirm_title"] = "Confirm Repair",
        ["confirm_body"] = "Repair Now will perform the following actions:\n\n1. Close programs that are using WebView2.\n2. Uninstall and clean up the broken Microsoft Edge WebView2 Runtime (only WebView2-related registry entries and installation folders).\n3. Download and reinstall the runtime from Microsoft.\n\nCurrent status:\n{0}\n\nContinue?",
        ["status_unknown"] = "Unknown",
        ["result_repair_success_title"] = "Repair Succeeded",
        ["result_repair_failed_title"] = "Repair Failed",
        ["result_repair_incomplete"] = "Repair did not complete:",
        ["result_log_label"] = "Log: ",
        ["result_backup_label"] = "Backup: ",
        ["repair_error_prefix"] = "An unhandled error occurred during repair: ",

        ["err_register_window"] = "Failed to register the window class. The application cannot start.",
        ["err_create_window"] = "Failed to create the main window. The application cannot start.",
        ["err_repair_in_progress_close"] = "Repair is in progress. Please wait until it finishes before closing the window.",
        ["err_elevation_denied"] = "Administrator privileges were not granted. Repair cannot continue.",
        ["err_admin_required"] = "Administrator privileges are required to run the repair.",

        ["scope_user"] = "Current user",
        ["scope_machine"] = "Machine",
        ["status_healthy"] = "Installed and intact",
        ["status_healthy_detail"] = "Ready to use",
        ["status_healthy_version"] = "Version {0}",
        ["status_reg_invalid"] = "Invalid installation registration",
        ["status_reg_invalid_detail"] = "Clean up the leftover registration and reinstall",
        ["status_damaged"] = "Installation is damaged",
        ["status_damaged_detail"] = "Version {0} · Program files missing, repair required",
        ["status_residual"] = "Leftover files found",
        ["status_residual_detail"] = "No complete WebView2 Runtime was detected",
        ["status_not_installed"] = "WebView2 Runtime is not installed",
        ["status_not_installed_detail"] = "Click Repair Now to download and install it from Microsoft",

        ["progress_detect"] = "Detecting WebView2 status…",
        ["progress_backup"] = "Backing up registry…",
        ["progress_kill"] = "Closing processes using WebView2…",
        ["progress_uninstall"] = "Uninstalling the old WebView2 Runtime…",
        ["progress_cleanup"] = "Cleaning up leftover files and registry entries…",
        ["progress_download"] = "Downloading and verifying the official Microsoft installer…",
        ["progress_install"] = "Installing Microsoft Edge WebView2 (may take a few minutes)…",
        ["progress_verify"] = "Verifying repair result…",

        ["result_success"] = "Microsoft Edge WebView2 Runtime has been reinstalled. Version {0}.",
        ["result_failed_not_detected"] = "The installer has finished, but a complete WebView2 Runtime was still not detected.\n{0}",
        ["err_download_verify_prefix"] = "The downloaded installer failed Microsoft signature verification: {0}",
        ["err_download_failed"] = "Failed to obtain the WebView2 installer from Microsoft. Check your network connection and try again.\n{0}",
        ["err_start_installer"] = "Failed to start the downloaded WebView2 installer.",

        ["verify_file_missing"] = "File does not exist",
        ["verify_size_abnormal"] = "Unexpected file size ({0} bytes)",
        ["verify_company_mismatch"] = "Company name in version info is not Microsoft Corporation ({0})",
        ["verify_product_mismatch"] = "Product name in version info is invalid ({0} / {1})",
        ["verify_no_signature"] = "Cannot read digital signature: {0}",
        ["verify_signer_mismatch"] = "Signer is not Microsoft Corporation: {0}",
        ["verify_trust_failed"] = "WinVerifyTrust verification failed (0x{0:X8})",
        ["verify_exception"] = "Signature verification error: {0}",
        ["verify_valid"] = "Signature valid; signer: {0}; product: {1}; file version: {2}"
    };

    public static void Initialize()
    {
        Current = TryLoadSaved() ?? DetectSystemLanguage();
    }

    public static void SetLanguage(AppLanguage language)
    {
        if (Current == language)
            return;
        Current = language;
        Save(language);
    }

    public static AppLanguage DetectSystemLanguage()
    {
        try
        {
            return FromLanguageId(NativeMethods.GetUserDefaultUILanguage());
        }
        catch
        {
            return AppLanguage.English;
        }
    }

    /// <summary>
    /// 仅简体中文（zh-CN / zh-SG）匹配中文界面，其余语言统一默认英语。
    /// </summary>
    public static AppLanguage FromLanguageId(ushort languageId)
    {
        return languageId is 0x0804 or 0x1004
            ? AppLanguage.ChineseSimplified
            : AppLanguage.English;
    }

    public static string T(string key)
    {
        var map = Current == AppLanguage.ChineseSimplified ? Zh : En;
        return map.TryGetValue(key, out var value) ? value : key;
    }

    public static string F(string key, params object?[] args)
    {
        return string.Format(T(key), args);
    }

    private static string SettingsPath
    {
        get
        {
            var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(baseDir))
                baseDir = Path.GetTempPath();
            return Path.Combine(baseDir, "WebView2Repair", "language.txt");
        }
    }

    private static AppLanguage? TryLoadSaved()
    {
        try
        {
            var path = SettingsPath;
            if (!File.Exists(path))
                return null;
            var text = File.ReadAllText(path).Trim().ToLowerInvariant();
            return text switch
            {
                "zh" => AppLanguage.ChineseSimplified,
                "en" => AppLanguage.English,
                _ => null
            };
        }
        catch
        {
            return null;
        }
    }

    private static void Save(AppLanguage language)
    {
        try
        {
            var path = SettingsPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, language == AppLanguage.ChineseSimplified ? "zh" : "en",
                new UTF8Encoding(false));
        }
        catch
        {
            // 语言偏好保存失败不影响使用
        }
    }
}