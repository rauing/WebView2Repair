using System.Text;

namespace WebView2Repair.Core;

public sealed class AppLog : IDisposable
{
    private readonly object _sync = new();
    private StreamWriter? _writer;

    public string LogPath { get; }
    public string BaseDirectory { get; }

    public AppLog()
    {
        BaseDirectory = ResolveBaseDirectory();
        LogPath = Path.Combine(BaseDirectory, "logs", $"repair-{DateTime.Now:yyyyMMdd-HHmmss-fff}.log");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            _writer = new StreamWriter(
                new FileStream(LogPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite),
                new UTF8Encoding(false));
            _writer.AutoFlush = true;
        }
        catch
        {
            _writer = null;
        }
    }

    public static string ResolveBaseDirectory()
    {
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        if (!string.IsNullOrWhiteSpace(programData))
            return Path.Combine(programData, "WebView2Repair");
        return Path.Combine(Path.GetTempPath(), "WebView2Repair");
    }

    public string CreateBackupDirectory()
    {
        var dir = Path.Combine(BaseDirectory, "backup", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        try { Directory.CreateDirectory(dir); }
        catch { dir = Path.Combine(Path.GetTempPath(), "WebView2Repair", "backup", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")); try { Directory.CreateDirectory(dir); } catch { } }
        return dir;
    }

    public void Info(string message)
    {
        lock (_sync)
        {
            try { _writer?.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}"); }
            catch { }
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            try { _writer?.Dispose(); } catch { }
            _writer = null;
        }
    }
}

/// <summary>64 位 Windows 上运行 32 位进程时，临时关闭文件系统重定向。</summary>
internal readonly struct FsRedirectionScope : IDisposable
{
    private readonly bool _changed;
    private readonly IntPtr _oldValue;

    public FsRedirectionScope()
    {
        _changed = false;
        _oldValue = IntPtr.Zero;
        if (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess)
        {
            if (NativeMethods.Wow64DisableWow64FsRedirection(out _oldValue))
                _changed = true;
        }
    }

    public void Dispose()
    {
        if (_changed)
            NativeMethods.Wow64RevertWow64FsRedirection(_oldValue);
    }
}