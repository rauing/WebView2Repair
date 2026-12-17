using System.Runtime.InteropServices;
using System.Text;
using WebView2Repair.Core;

namespace WebView2Repair.UI;

internal sealed class MainWindow : IDisposable
{
    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private const int IdcTitle = 1000;
    private const int IdcButtonRepair = 1001;
    private const int IdcStatus = 1002;
    private const int IdcHint = 1003;

    private const uint WmAppProgress = NativeMethods.WM_APP + 1;
    private const uint WmAppDone = NativeMethods.WM_APP + 2;
    private const uint WmAppAutoStart = NativeMethods.WM_APP + 3;

    private const int PbmSetPos = 0x0402;
    private const int PbmSetRange32 = 0x0406;

    private readonly bool _autoRepair;
    private readonly WndProcDelegate _wndProc;

    private IntPtr _hwnd;
    private IntPtr _hTitle;
    private IntPtr _hStatus;
    private IntPtr _hProgress;
    private IntPtr _hButton;
    private IntPtr _hHint;
    private IntPtr _hWhiteBrush;
    private IntPtr _fontTitle;
    private IntPtr _fontBody;
    private IntPtr _fontButton;
    private IntPtr _fontSmall;

    private float _scale = 1f;
    private uint _dpi = 96;
    private bool _repairing;
    private DetectionResult? _detection;
    private volatile string _progressText = "";
    private volatile int _progressStep;
    private volatile int _progressTotal = RepairEngine.TotalSteps;
    private volatile RepairResult? _result;

    public MainWindow(bool autoRepair)
    {
        _autoRepair = autoRepair;
        _wndProc = WndProc;
    }

    public int Run()
    {
        var hInstance = NativeMethods.GetModuleHandleW(null);
        const string className = "WebView2RepairMainWindow";
        var wc = new NativeMethods.WNDCLASSEXW
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEXW>(),
            style = 0,
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            cbClsExtra = 0,
            cbWndExtra = 0,
            hInstance = hInstance,
            hIcon = LoadAppIcon(),
            hCursor = NativeMethods.LoadCursorW(IntPtr.Zero, (IntPtr)32512),
            hbrBackground = NativeMethods.GetStockObject(NativeMethods.WHITE_BRUSH),
            lpszMenuName = null,
            lpszClassName = className,
            hIconSm = LoadAppIcon()
        };

        if (NativeMethods.RegisterClassExW(ref wc) == 0)
        {
            NativeMethods.MessageBoxW(IntPtr.Zero, "窗口类注册失败，程序无法启动。", "WebView2 运行时修复工具",
                (uint)(NativeMethods.MB_OK | NativeMethods.MB_ICONERROR));
            return 1;
        }

        try
        {
            _dpi = NativeMethods.GetDpiForSystem();
        }
        catch
        {
            _dpi = 96;
        }
        if (_dpi < 72 || _dpi > 480) _dpi = 96;
        _scale = _dpi / 96f;

        const uint style = NativeMethods.WS_OVERLAPPED | NativeMethods.WS_CAPTION | NativeMethods.WS_SYSMENU | NativeMethods.WS_MINIMIZEBOX;
        var rect = new NativeMethods.RECT { Left = 0, Top = 0, Right = S(560), Bottom = S(326) };
        NativeMethods.AdjustWindowRectEx(ref rect, style, false, 0);
        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        var x = Math.Max(0, (NativeMethods.GetSystemMetrics(NativeMethods.SM_CXSCREEN) - width) / 2);
        var y = Math.Max(0, (NativeMethods.GetSystemMetrics(NativeMethods.SM_CYSCREEN) - height) / 2);

        _hwnd = NativeMethods.CreateWindowExW(0, className, "WebView2 运行时修复工具", style,
            x, y, width, height, IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);
        if (_hwnd == IntPtr.Zero)
        {
            NativeMethods.MessageBoxW(IntPtr.Zero, "主窗口创建失败，程序无法启动。", "WebView2 运行时修复工具",
                (uint)(NativeMethods.MB_OK | NativeMethods.MB_ICONERROR));
            return 1;
        }

        NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_SHOW);
        NativeMethods.UpdateWindow(_hwnd);
        NativeMethods.SetFocus(_hButton);

        while (true)
        {
            var ret = NativeMethods.GetMessageW(out var msg, IntPtr.Zero, 0, 0);
            if (ret <= 0)
                break;
            NativeMethods.TranslateMessage(ref msg);
            NativeMethods.DispatchMessageW(ref msg);
        }
        return 0;
    }

    private static IntPtr LoadAppIcon()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exe))
            {
                var icon = NativeMethods.ExtractIconW(IntPtr.Zero, exe, 0);
                if (icon != IntPtr.Zero)
                    return icon;
            }
        }
        catch
        {
            // 忽略，使用系统默认图标
        }
        return NativeMethods.LoadIconW(IntPtr.Zero, (IntPtr)32512);
    }

    private int S(int value) => (int)Math.Round(value * _scale);

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case NativeMethods.WM_CREATE:
                _hwnd = hWnd;
                CreateControls(hWnd);
                if (_autoRepair)
                    NativeMethods.PostMessageW(hWnd, WmAppAutoStart, IntPtr.Zero, IntPtr.Zero);
                return IntPtr.Zero;

            case NativeMethods.WM_COMMAND:
                if ((int)(wParam.ToInt64() & 0xFFFF) == IdcButtonRepair)
                {
                    OnRepairClicked();
                    return IntPtr.Zero;
                }
                break;

            case NativeMethods.WM_CTLCOLORSTATIC:
            {
                var hdc = wParam;
                NativeMethods.SetBkMode(hdc, 1 /* TRANSPARENT */);
                NativeMethods.SetBkColor(hdc, 0x00FFFFFF);
                var id = (int)(lParam.ToInt64() & 0xFFFF);
                uint color = id == IdcTitle ? 0x001A1A1Au : id == IdcHint ? 0x00666666u : 0x00262626u;
                NativeMethods.SetTextColor(hdc, color);
                return _hWhiteBrush;
            }

            case WmAppAutoStart:
                StartRepairInProcess();
                return IntPtr.Zero;

            case WmAppProgress:
                UpdateProgressUi();
                return IntPtr.Zero;

            case WmAppDone:
                OnRepairFinished();
                return IntPtr.Zero;

            case NativeMethods.WM_CLOSE:
                if (_repairing)
                {
                    NativeMethods.MessageBoxW(hWnd, "修复正在进行中，请等待完成后再关闭窗口。", "WebView2 运行时修复工具",
                        (uint)(NativeMethods.MB_OK | NativeMethods.MB_ICONINFORMATION));
                    return IntPtr.Zero;
                }
                NativeMethods.DestroyWindow(hWnd);
                return IntPtr.Zero;

            case NativeMethods.WM_DESTROY:
                NativeMethods.PostQuitMessage(0);
                return IntPtr.Zero;
        }

        return NativeMethods.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    private void CreateControls(IntPtr hWnd)
    {
        var hInstance = NativeMethods.GetModuleHandleW(null);
        var icc = new NativeMethods.INITCOMMONCONTROLSEX
        {
            dwSize = (uint)Marshal.SizeOf<NativeMethods.INITCOMMONCONTROLSEX>(),
            dwICC = NativeMethods.ICC_PROGRESS_CLASS
        };
        NativeMethods.InitCommonControlsEx(ref icc);

        _hWhiteBrush = NativeMethods.GetStockObject(NativeMethods.WHITE_BRUSH);
        _fontTitle = CreateUiFont(20f, NativeMethods.FW_SEMIBOLD);
        _fontBody = CreateUiFont(10.5f, NativeMethods.FW_NORMAL);
        _fontButton = CreateUiFont(12f, NativeMethods.FW_SEMIBOLD);
        _fontSmall = CreateUiFont(9f, NativeMethods.FW_NORMAL);

        const uint staticStyle = NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE | NativeMethods.SS_LEFT | NativeMethods.SS_NOPREFIX;

        _hTitle = CreateControl(hWnd, "STATIC", "WebView2 运行时修复工具", staticStyle,
            28, 20, 504, 40, _fontTitle, IdcTitle);

        _hStatus = CreateControl(hWnd, "STATIC", "正在检测 WebView2 状态…", staticStyle,
            28, 72, 504, 120, _fontBody, IdcStatus);

        _hProgress = NativeMethods.CreateWindowExW(0, "msctls_progress32", "", NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE,
            S(28), S(202), S(504), S(12), hWnd, (IntPtr)1004, hInstance, IntPtr.Zero);
        NativeMethods.SendMessageW(_hProgress, PbmSetRange32, IntPtr.Zero, (IntPtr)100);
        NativeMethods.SendMessageW(_hProgress, PbmSetPos, IntPtr.Zero, IntPtr.Zero);

        _hButton = CreateControl(hWnd, "BUTTON", "一键修复",
            NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE | NativeMethods.WS_TABSTOP | NativeMethods.BS_DEFPUSHBUTTON,
            28, 228, 504, 44, _fontButton, IdcButtonRepair);

        _hHint = CreateControl(hWnd, "STATIC", "修复将关闭正在使用 WebView2 的程序，并清理损坏的运行时后从微软官方重新安装。", staticStyle,
            28, 284, 504, 22, _fontSmall, IdcHint);

        try
        {
            _detection = WebView2Detector.Detect();
            SetWindowTextSafe(_hStatus, BuildIdleStatus(_detection));
        }
        catch (Exception ex)
        {
            SetWindowTextSafe(_hStatus, "检测 WebView2 状态时出错：" + ex.Message);
        }
    }

    private IntPtr CreateControl(IntPtr parent, string className, string text, uint style,
        int x, int y, int width, int height, IntPtr font, int id)
    {
        var hInstance = NativeMethods.GetModuleHandleW(null);
        var ctrl = NativeMethods.CreateWindowExW(0, className, text, style,
            S(x), S(y), S(width), S(height), parent, (IntPtr)id, hInstance, IntPtr.Zero);
        if (ctrl != IntPtr.Zero && font != IntPtr.Zero)
            NativeMethods.SendMessageW(ctrl, NativeMethods.WM_SETFONT, font, (IntPtr)1);
        return ctrl;
    }

    private IntPtr CreateUiFont(float pointSize, int weight)
    {
        var height = -(int)Math.Round(pointSize * _dpi / 72.0);
        return NativeMethods.CreateFontW(height, 0, 0, 0, weight,
            0, 0, 0, 1 /* DEFAULT_CHARSET */, 0, 0, 5 /* CLEARTYPE_QUALITY */, 0, "Microsoft YaHei UI");
    }

    private static string BuildIdleStatus(DetectionResult? d)
    {
        if (d is null)
            return "当前状态\n未知";
        return "当前状态\n" + d.Summary;
    }

    private static void SetWindowTextSafe(IntPtr hwnd, string text)
    {
        if (hwnd != IntPtr.Zero)
            NativeMethods.SetWindowTextW(hwnd, text);
    }

    private void OnRepairClicked()
    {
        if (_repairing)
            return;

        var summary = _detection?.Summary ?? "未知";
        var confirm = "一键修复将执行以下操作：\n\n" +
                      "1. 关闭正在使用 WebView2 的程序；\n" +
                      "2. 卸载并清理损坏的 Microsoft Edge WebView2 运行时（仅 WebView2 相关的注册表项与安装目录）；\n" +
                      "3. 从微软官方下载并重新安装运行时。\n\n" +
                      "当前状态：\n" + summary + "\n\n是否继续？";

        var ret = NativeMethods.MessageBoxW(_hwnd, confirm, "确认修复",
            (uint)(NativeMethods.MB_YESNO | NativeMethods.MB_ICONWARNING | NativeMethods.MB_DEFBUTTON2));
        if (ret != NativeMethods.IDYES)
            return;

        if (Elevation.IsElevated())
        {
            StartRepairInProcess();
            return;
        }

        if (!Elevation.RelaunchElevated("--repair"))
        {
            NativeMethods.MessageBoxW(_hwnd, "未获得管理员权限，无法执行修复。", "WebView2 运行时修复工具",
                (uint)(NativeMethods.MB_OK | NativeMethods.MB_ICONERROR));
            return;
        }

        NativeMethods.DestroyWindow(_hwnd);
    }

    private void StartRepairInProcess()
    {
        if (_repairing)
            return;

        if (!Elevation.IsElevated())
        {
            NativeMethods.MessageBoxW(_hwnd, "需要管理员权限才能执行修复。", "WebView2 运行时修复工具",
                (uint)(NativeMethods.MB_OK | NativeMethods.MB_ICONERROR));
            return;
        }

        _repairing = true;
        _result = null;
        _progressStep = 0;
        _progressTotal = RepairEngine.TotalSteps;
        _progressText = "正在准备修复…";

        NativeMethods.EnableWindow(_hButton, false);
        SetWindowTextSafe(_hButton, "正在修复…");
        SetWindowTextSafe(_hStatus, _progressText);
        NativeMethods.SendMessageW(_hProgress, PbmSetPos, IntPtr.Zero, IntPtr.Zero);

        var thread = new Thread(RepairThreadProc)
        {
            IsBackground = true,
            Name = "WebView2RepairWorker"
        };
        thread.Start();
    }

    private void RepairThreadProc()
    {
        RepairResult result;
        try
        {
            result = RepairEngine.Run(p =>
            {
                _progressText = p.Message;
                _progressStep = p.Step;
                _progressTotal = p.TotalSteps;
                if (_hwnd != IntPtr.Zero)
                    NativeMethods.PostMessageW(_hwnd, WmAppProgress, IntPtr.Zero, IntPtr.Zero);
            });
        }
        catch (Exception ex)
        {
            result = new RepairResult
            {
                Success = false,
                Message = "修复过程中发生未处理的错误：" + ex.Message
            };
        }

        _result = result;
        if (_hwnd != IntPtr.Zero)
            NativeMethods.PostMessageW(_hwnd, WmAppDone, IntPtr.Zero, IntPtr.Zero);
    }

    private void UpdateProgressUi()
    {
        var step = _progressStep;
        var total = _progressTotal <= 0 ? RepairEngine.TotalSteps : _progressTotal;
        var pos = Math.Clamp(step * 100 / total, 0, 100);
        NativeMethods.SendMessageW(_hProgress, PbmSetPos, (IntPtr)pos, IntPtr.Zero);
        var text = _progressText;
        if (!string.IsNullOrEmpty(text))
            SetWindowTextSafe(_hStatus, text);
    }

    private void OnRepairFinished()
    {
        _repairing = false;
        NativeMethods.EnableWindow(_hButton, true);
        SetWindowTextSafe(_hButton, "一键修复");
        NativeMethods.SendMessageW(_hProgress, PbmSetPos, (IntPtr)100, IntPtr.Zero);

        try
        {
            _detection = WebView2Detector.Detect();
        }
        catch
        {
            // 忽略刷新失败
        }

        var result = _result;
        if (result is null)
        {
            SetWindowTextSafe(_hStatus, BuildIdleStatus(_detection));
            return;
        }

        var detail = new StringBuilder();
        if (result.Success)
        {
            detail.AppendLine(result.Message);
        }
        else
        {
            detail.AppendLine("修复未完成：");
            detail.AppendLine(result.Message);
        }
        if (!string.IsNullOrWhiteSpace(result.LogPath))
            detail.AppendLine("日志：" + result.LogPath);
        if (!string.IsNullOrWhiteSpace(result.BackupDirectory))
            detail.AppendLine("备份：" + result.BackupDirectory);

        NativeMethods.MessageBoxW(_hwnd, detail.ToString().TrimEnd(),
            result.Success ? "修复成功" : "修复失败",
            (uint)(NativeMethods.MB_OK | (result.Success ? NativeMethods.MB_ICONINFORMATION : NativeMethods.MB_ICONERROR)));

        SetWindowTextSafe(_hStatus, BuildIdleStatus(_detection));
    }

    public void Dispose()
    {
        DeleteFont(ref _fontTitle);
        DeleteFont(ref _fontBody);
        DeleteFont(ref _fontButton);
        DeleteFont(ref _fontSmall);
    }

    private static void DeleteFont(ref IntPtr font)
    {
        if (font != IntPtr.Zero)
        {
            NativeMethods.DeleteObject(font);
            font = IntPtr.Zero;
        }
    }
}