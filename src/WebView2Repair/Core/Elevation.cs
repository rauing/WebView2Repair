using System.Security.Principal;

namespace WebView2Repair.Core;

internal static class Elevation
{
    public static bool IsElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static bool RelaunchElevated(string arguments)
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe))
            return false;

        var result = NativeMethods.ShellExecuteW(IntPtr.Zero, "runas", exe, arguments, null, NativeMethods.SW_SHOWNORMAL);
        return result.ToInt64() > 32;
    }
}