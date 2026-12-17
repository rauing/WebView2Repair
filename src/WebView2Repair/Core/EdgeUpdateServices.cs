using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WebView2Repair.Core;

/// <summary>修复过程中临时停止 Microsoft Edge Update 服务，结束后恢复原状态。</summary>
internal sealed class EdgeUpdateServices
{
    private static readonly string[] ServiceNames = ["edgeupdate", "edgeupdatem"];
    private readonly List<string> _stopped = new();

    public void StopAll(AppLog log)
    {
        if (!Elevation.IsElevated())
        {
            log.Info("当前非管理员权限，跳过停止 EdgeUpdate 服务。");
            return;
        }

        var scm = NativeMethods.OpenSCManagerW(null, null, NativeMethods.SC_MANAGER_CONNECT);
        if (scm == IntPtr.Zero)
        {
            log.Info($"OpenSCManager 失败（{Marshal.GetLastWin32Error()}），跳过停止服务。");
            return;
        }

        try
        {
            foreach (var name in ServiceNames)
            {
                var service = NativeMethods.OpenServiceW(scm, name,
                    NativeMethods.SERVICE_STOP | NativeMethods.SERVICE_QUERY_STATUS | NativeMethods.SERVICE_START);
                if (service == IntPtr.Zero)
                {
                    log.Info($"服务 {name} 不存在或无法打开（{Marshal.GetLastWin32Error()}）。");
                    continue;
                }

                try
                {
                    if (!NativeMethods.QueryServiceStatus(service, out var status))
                    {
                        log.Info($"查询服务 {name} 状态失败（{Marshal.GetLastWin32Error()}）。");
                        continue;
                    }

                    if (status.dwCurrentState != NativeMethods.SERVICE_RUNNING)
                    {
                        log.Info($"服务 {name} 当前未运行（状态 {status.dwCurrentState}），无需停止。");
                        continue;
                    }

                    if (!NativeMethods.ControlService(service, NativeMethods.SERVICE_CONTROL_STOP, out _))
                    {
                        log.Info($"停止服务 {name} 失败（{Marshal.GetLastWin32Error()}）。");
                        continue;
                    }

                    // 一旦发出停止请求就记录下来，即使等待超时也会在 Restore 中检查并尝试恢复。
                    _stopped.Add(name);

                    var sw = Stopwatch.StartNew();
                    var stopped = false;
                    while (sw.ElapsedMilliseconds < 10_000)
                    {
                        Thread.Sleep(300);
                        if (NativeMethods.QueryServiceStatus(service, out status) &&
                            status.dwCurrentState == NativeMethods.SERVICE_STOPPED)
                        {
                            stopped = true;
                            break;
                        }
                    }

                    if (stopped)
                        log.Info($"已临时停止服务 {name}。");
                    else
                        log.Info($"等待服务 {name} 停止超时，稍后将尝试恢复。");
                }
                finally
                {
                    NativeMethods.CloseServiceHandle(service);
                }
            }
        }
        finally
        {
            NativeMethods.CloseServiceHandle(scm);
        }
    }

    public void Restore(AppLog log)
    {
        if (_stopped.Count == 0)
            return;

        var scm = NativeMethods.OpenSCManagerW(null, null, NativeMethods.SC_MANAGER_CONNECT);
        if (scm == IntPtr.Zero)
        {
            log.Info($"OpenSCManager 失败（{Marshal.GetLastWin32Error()}），无法恢复 EdgeUpdate 服务。");
            return;
        }

        try
        {
            foreach (var name in _stopped.ToList())
            {
                var service = NativeMethods.OpenServiceW(scm, name,
                    NativeMethods.SERVICE_START | NativeMethods.SERVICE_QUERY_STATUS);
                if (service == IntPtr.Zero)
                {
                    log.Info($"恢复服务 {name} 失败（OpenService {Marshal.GetLastWin32Error()}）。");
                    _stopped.Remove(name);
                    continue;
                }

                try
                {
                    if (NativeMethods.QueryServiceStatus(service, out var status) &&
                        status.dwCurrentState == NativeMethods.SERVICE_RUNNING)
                    {
                        log.Info($"服务 {name} 已在运行。");
                    }
                    else if (NativeMethods.StartServiceW(service, 0, IntPtr.Zero) ||
                             Marshal.GetLastWin32Error() == 1056 /* ERROR_SERVICE_ALREADY_RUNNING */)
                    {
                        var sw = Stopwatch.StartNew();
                        var running = false;
                        while (sw.ElapsedMilliseconds < 8_000)
                        {
                            if (NativeMethods.QueryServiceStatus(service, out status) &&
                                status.dwCurrentState == NativeMethods.SERVICE_RUNNING)
                            {
                                running = true;
                                break;
                            }
                            Thread.Sleep(250);
                        }

                        if (running)
                            log.Info($"已重新启动服务 {name}。");
                        else
                            log.Info($"已请求启动服务 {name}，但尚未进入运行状态（状态 {status.dwCurrentState}）。");
                    }
                    else
                    {
                        log.Info($"重新启动服务 {name} 失败（{Marshal.GetLastWin32Error()}）。");
                    }
                }
                finally
                {
                    NativeMethods.CloseServiceHandle(service);
                }

                _stopped.Remove(name);
            }
        }
        finally
        {
            NativeMethods.CloseServiceHandle(scm);
        }
    }
}