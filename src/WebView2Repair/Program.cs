using System.Runtime.Versioning;
using System.Text;
using WebView2Repair.Core;
using WebView2Repair.UI;

[assembly: SupportedOSPlatform("windows")]

namespace WebView2Repair;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Loc.Initialize();

        // 开发/排障用：把当前 WebView2 检测状态写入文件，不修改系统。
        if (args.Length > 0 && args[0].Equals("--diagnose", StringComparison.OrdinalIgnoreCase))
        {
            var outPath = args.Length > 1
                ? args[1]
                : Path.Combine(Path.GetTempPath(), "WebView2Repair_diagnose.txt");
            try
            {
                var text = Diagnostics.BuildDiagnoseText();
                File.WriteAllText(outPath, text, new UTF8Encoding(false));
                return 0;
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(outPath, "ERROR: " + ex, new UTF8Encoding(false)); } catch { }
                return 1;
            }
        }

        // 开发/自测用：校验指定文件是否带有有效的 Microsoft 签名。
        if (args.Length > 2 && args[0].Equals("--verify-file", StringComparison.OrdinalIgnoreCase))
        {
            var ok = false;
            var detail = "";
            try
            {
                ok = InstallerVerifier.Verify(args[1], out detail);
            }
            catch (Exception ex)
            {
                detail = ex.ToString();
            }
            try
            {
                File.WriteAllText(args[2], (ok ? "OK\n" : "FAIL\n") + detail, new UTF8Encoding(false));
            }
            catch
            {
                // 忽略写入失败
            }
            return ok ? 0 : 1;
        }

        var autoRepair = args.Any(a => a.Equals("--repair", StringComparison.OrdinalIgnoreCase));
        if (autoRepair && !Elevation.IsElevated())
        {
            NativeMethods.MessageBoxW(IntPtr.Zero, Loc.T("err_admin_required"), Loc.T("app_title"),
                (uint)(NativeMethods.MB_OK | NativeMethods.MB_ICONERROR));
            return 1;
        }

        using var window = new MainWindow(autoRepair);
        return window.Run();
    }
}