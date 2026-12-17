using System.Runtime.InteropServices;
using WebView2Repair.Core;

namespace WebView2Repair.UI;

internal sealed class MainWindow : IDisposable
{
    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private const uint WmAppProgress = NativeMethods.WM_APP + 1;
    private const uint WmAppDone = NativeMethods.WM_APP + 2;
    private const uint WmAppAutoStart = NativeMethods.WM_APP + 3;

    private const uint WM_SETFOCUS = 0x0007;
    private const uint WM_KILLFOCUS = 0x0008;
    private const uint WM_PAINT = 0x000F;
    private const uint WM_ERASEBKGND = 0x0014;
    private const uint WM_SETCURSOR = 0x0020;
    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_TIMER = 0x0113;
    private const uint WM_MOUSEMOVE = 0x0200;
    private const uint WM_LBUTTONDOWN = 0x0201;
    private const uint WM_LBUTTONUP = 0x0202;
    private const uint WM_CAPTURECHANGED = 0x0215;
    private const uint WM_DPICHANGED = 0x02E0;

    // 逻辑坐标（96 DPI）
    private const int WindowWidth = 520;
    private const int WindowHeight = 360;
    private const int ButtonX = 32;
    private const int ButtonY = 250;
    private const int ButtonW = 456;
    private const int ButtonH = 46;
    private const int HeaderTitleW = 372;
    private const int LanguageX = 412;
    private const int LanguageY = 24;
    private const int LanguageW = 76;
    private const int LanguageH = 26;

    private const uint DT_LEFT = 0x0000;
    private const uint DT_CENTER = 0x0001;
    private const uint DT_RIGHT = 0x0002;
    private const uint DT_VCENTER = 0x0004;
    private const uint DT_SINGLELINE = 0x0020;
    private const uint DT_NOPREFIX = 0x0800;
    private const uint DT_END_ELLIPSIS = 0x8000;

    private const uint ColorBackground = 0xFFF5F6F8;
    private const uint ColorCard = 0xFFFFFFFF;
    private const uint ColorCardBorder = 0xFFE3E7ED;
    private const uint ColorTitle = 0xFF171A1F;
    private const uint ColorSubtitle = 0xFF6B7280;
    private const uint ColorLabel = 0xFF8A93A3;
    private const uint ColorDetail = 0xFF6B7280;
    private const uint ColorHint = 0xFF8B93A1;
    private const uint ColorInfo = 0xFF7A8393;
    private const uint ColorProgressText = 0xFF374151;
    private const uint ColorTrack = 0xFFE4E8EF;
    private const uint ColorAccent = 0xFF2563EB;
    private const uint ColorAccentHover = 0xFF1D4ED8;
    private const uint ColorAccentPress = 0xFF1B44B0;
    private const uint ColorAccentDisabled = 0xFFB9CCF5;
    private const uint ColorFocusRing = 0xFFBFDBFE;
    private const uint ColorDotHealthy = 0xFF22C55E;
    private const uint ColorDotWarning = 0xFFF59E0B;
    private const uint ColorDotNeutral = 0xFF9CA3AF;
    private const uint ColorSuccess = 0xFF16A34A;
    private const uint ColorSuccessHover = 0xFF15803D;
    private const uint ColorSuccessPress = 0xFF166534;
    private const uint ColorSuccessBg = 0xFFF0FDF4;
    private const uint ColorSuccessBorder = 0xFF86EFAC;
    private const uint ColorSuccessText = 0xFF166534;
    private const uint ColorSuccessFocus = 0xFFBBF7D0;
    private const uint ColorFailureAccent = 0xFFEF4444;
    private const uint ColorFailureBg = 0xFFFEF2F2;
    private const uint ColorFailureBorder = 0xFFFCA5A5;
    private const uint ColorFailureText = 0xFFB91C1C;

    private readonly bool _autoRepair;
    private readonly WndProcDelegate _wndProc;

    private IntPtr _hwnd;
    private IntPtr _fontTitle;
    private IntPtr _fontSubtitle;
    private IntPtr _fontLabel;
    private IntPtr _fontStatus;
    private IntPtr _fontResult;
    private IntPtr _fontDetail;
    private IntPtr _fontInfo;
    private IntPtr _fontButton;
    private IntPtr _fontSmall;
    private IntPtr _fontToggle;

    private float _scale = 1f;
    private uint _dpi = 96;

    private bool _repairing;
    private bool _hover;
    private bool _langHover;
    private bool _pressed;
    private bool _focused;
    private bool _trackingLeave;

    private DetectionResult? _detection;
    private volatile string _progressText = "";
    private volatile int _progressStep;
    private volatile int _progressTotal = RepairEngine.TotalSteps;
    private volatile RepairResult? _result;
    private float _progressTarget;
    private float _progressShown;

    public MainWindow(bool autoRepair)
    {
        _autoRepair = autoRepair;
        _wndProc = WndProc;
    }

    public int Run()
    {
        Gfx.Startup();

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
            hbrBackground = IntPtr.Zero,
            lpszMenuName = null,
            lpszClassName = className,
            hIconSm = LoadAppIcon()
        };

        if (NativeMethods.RegisterClassExW(ref wc) == 0)
        {
            NativeMethods.MessageBoxW(IntPtr.Zero, Loc.T("err_register_window"), Loc.T("app_title"),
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
        CreateFonts();

        const uint style = NativeMethods.WS_OVERLAPPED | NativeMethods.WS_CAPTION | NativeMethods.WS_SYSMENU | NativeMethods.WS_MINIMIZEBOX;
        var rect = new NativeMethods.RECT { Left = 0, Top = 0, Right = S(WindowWidth), Bottom = S(WindowHeight) };
        NativeMethods.AdjustWindowRectEx(ref rect, style, false, 0);
        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        var x = Math.Max(0, (NativeMethods.GetSystemMetrics(NativeMethods.SM_CXSCREEN) - width) / 2);
        var y = Math.Max(0, (NativeMethods.GetSystemMetrics(NativeMethods.SM_CYSCREEN) - height) / 2);

        try
        {
            _hwnd = NativeMethods.CreateWindowExW(0, className, Loc.T("app_title"), style,
                x, y, width, height, IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);
            if (_hwnd == IntPtr.Zero)
            {
                NativeMethods.MessageBoxW(IntPtr.Zero, Loc.T("err_create_window"), Loc.T("app_title"),
                    (uint)(NativeMethods.MB_OK | NativeMethods.MB_ICONERROR));
                return 1;
            }

            NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_SHOW);
            NativeMethods.UpdateWindow(_hwnd);
            NativeMethods.SetFocus(_hwnd);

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
        finally
        {
            Dispose();
        }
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
    private float S(float value) => value * _scale;

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case NativeMethods.WM_CREATE:
                _hwnd = hWnd;
                try
                {
                    _detection = WebView2Detector.Detect();
                }
                catch
                {
                    _detection = null;
                }
                if (_autoRepair)
                    NativeMethods.PostMessageW(hWnd, WmAppAutoStart, IntPtr.Zero, IntPtr.Zero);
                return IntPtr.Zero;

            case WM_ERASEBKGND:
                return (IntPtr)1;

            case WM_PAINT:
                Paint(hWnd);
                return IntPtr.Zero;

            case WM_DPICHANGED:
            {
                var newDpi = (uint)((wParam.ToInt64() >> 16) & 0xFFFF);
                if (newDpi >= 72 && newDpi <= 480)
                {
                    _dpi = newDpi;
                    _scale = _dpi / 96f;
                    RecreateFonts();
                    if (lParam != IntPtr.Zero)
                    {
                        var suggested = Marshal.PtrToStructure<NativeMethods.RECT>(lParam);
                        NativeMethods.SetWindowPos(hWnd, IntPtr.Zero, suggested.Left, suggested.Top,
                            suggested.Right - suggested.Left, suggested.Bottom - suggested.Top,
                            0x0004 /* SWP_NOZORDER */ | 0x0010 /* SWP_NOACTIVATE */);
                    }
                    Gfx.InvalidateRect(hWnd, IntPtr.Zero, false);
                }
                return IntPtr.Zero;
            }

            case WM_SETFOCUS:
                _focused = true;
                Gfx.InvalidateRect(hWnd, IntPtr.Zero, false);
                return IntPtr.Zero;

            case WM_KILLFOCUS:
                _focused = false;
                Gfx.InvalidateRect(hWnd, IntPtr.Zero, false);
                return IntPtr.Zero;

            case WM_MOUSEMOVE:
            {
                if (!_trackingLeave)
                {
                    var tme = new Gfx.TRACKMOUSEEVENT
                    {
                        cbSize = Marshal.SizeOf<Gfx.TRACKMOUSEEVENT>(),
                        dwFlags = 0x00000002, // TME_LEAVE
                        hwndTrack = hWnd,
                        dwHoverTime = 0
                    };
                    Gfx.TrackMouseEvent(ref tme);
                    _trackingLeave = true;
                }
                var hit = IsButtonHit(lParam);
                var langHit = !_repairing && IsLanguageArea(lParam);
                if (hit != _hover)
                {
                    _hover = hit;
                    Gfx.InvalidateRect(hWnd, IntPtr.Zero, false);
                }
                if (langHit != _langHover)
                {
                    _langHover = langHit;
                    Gfx.InvalidateRect(hWnd, IntPtr.Zero, false);
                }
                return IntPtr.Zero;
            }

            case 0x02A3: // WM_MOUSELEAVE
                _trackingLeave = false;
                if (_hover || _langHover)
                {
                    _hover = false;
                    _langHover = false;
                    Gfx.InvalidateRect(hWnd, IntPtr.Zero, false);
                }
                return IntPtr.Zero;

            case WM_LBUTTONDOWN:
                if (!_repairing && TryGetLanguageHit(lParam, out var language))
                {
                    SwitchLanguage(language);
                    return IntPtr.Zero;
                }
                if (IsButtonHit(lParam))
                {
                    _pressed = true;
                    Gfx.SetCapture(hWnd);
                    Gfx.InvalidateRect(hWnd, IntPtr.Zero, false);
                }
                return IntPtr.Zero;

            case WM_LBUTTONUP:
                if (_pressed)
                {
                    _pressed = false;
                    Gfx.ReleaseCapture();
                    var hit = IsButtonHit(lParam);
                    Gfx.InvalidateRect(hWnd, IntPtr.Zero, false);
                    if (hit)
                    {
                        NativeMethods.SetFocus(hWnd);
                        OnPrimaryClicked();
                    }
                }
                return IntPtr.Zero;

            case WM_CAPTURECHANGED:
                if (_pressed)
                {
                    _pressed = false;
                    Gfx.InvalidateRect(hWnd, IntPtr.Zero, false);
                }
                return IntPtr.Zero;

            case WM_SETCURSOR:
                if (((lParam.ToInt64() & 0xFFFF) == 1 /* HTCLIENT */) && (_hover || _langHover) && !_repairing)
                {
                    NativeMethods.SetCursor(NativeMethods.LoadCursorW(IntPtr.Zero, (IntPtr)32649 /* IDC_HAND */));
                    return (IntPtr)1;
                }
                break;

            case WM_KEYDOWN:
                if (!_repairing && (wParam.ToInt64() == 0x0D /* VK_RETURN */ || wParam.ToInt64() == 0x20 /* VK_SPACE */))
                {
                    OnPrimaryClicked();
                    return IntPtr.Zero;
                }
                break;

            case WM_TIMER:
                if (wParam.ToInt64() == 1)
                {
                    var diff = _progressTarget - _progressShown;
                    if (Math.Abs(diff) < 0.15f)
                    {
                        _progressShown = _progressTarget;
                        Gfx.KillTimer(hWnd, (IntPtr)1);
                    }
                    else
                    {
                        _progressShown += diff * 0.22f;
                    }
                    Gfx.InvalidateRect(hWnd, IntPtr.Zero, false);
                    return IntPtr.Zero;
                }
                break;

            case WmAppProgress:
            {
                var total = _progressTotal <= 0 ? RepairEngine.TotalSteps : _progressTotal;
                var target = Math.Clamp(_progressStep * 100f / total, 0f, 100f);
                if (target > 0f && target < 3f) target = 3f;
                _progressTarget = target;
                Gfx.SetTimer(hWnd, (IntPtr)1, 16, IntPtr.Zero);
                return IntPtr.Zero;
            }

            case WmAppAutoStart:
                StartRepairInProcess();
                return IntPtr.Zero;

            case WmAppDone:
                OnRepairFinished();
                return IntPtr.Zero;

            case NativeMethods.WM_COMMAND:
                return IntPtr.Zero;

            case NativeMethods.WM_CLOSE:
                if (_repairing)
                {
                    NativeMethods.MessageBoxW(hWnd, Loc.T("err_repair_in_progress_close"), Loc.T("app_title"),
                        (uint)(NativeMethods.MB_OK | NativeMethods.MB_ICONINFORMATION));
                    return IntPtr.Zero;
                }
                NativeMethods.DestroyWindow(hWnd);
                return IntPtr.Zero;

            case NativeMethods.WM_DESTROY:
                Gfx.KillTimer(hWnd, (IntPtr)1);
                NativeMethods.PostQuitMessage(0);
                return IntPtr.Zero;
        }

        return NativeMethods.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    private bool IsButtonHit(IntPtr lParam)
    {
        if (_repairing)
            return false;
        var packed = lParam.ToInt64();
        var x = unchecked((short)(packed & 0xFFFF));
        var y = unchecked((short)((packed >> 16) & 0xFFFF));
        return x >= S(ButtonX) && x < S(ButtonX + ButtonW) && y >= S(ButtonY) && y < S(ButtonY + ButtonH);
    }

    private bool IsLanguageArea(IntPtr lParam)
    {
        var packed = lParam.ToInt64();
        var x = unchecked((short)(packed & 0xFFFF));
        var y = unchecked((short)((packed >> 16) & 0xFFFF));
        return x >= S(LanguageX) && x < S(LanguageX + LanguageW) &&
               y >= S(LanguageY) && y < S(LanguageY + LanguageH);
    }

    private bool TryGetLanguageHit(IntPtr lParam, out AppLanguage language)
    {
        language = Loc.Current;
        if (!IsLanguageArea(lParam))
            return false;
        var packed = lParam.ToInt64();
        var x = unchecked((short)(packed & 0xFFFF));
        var lx = S(LanguageX);
        var mid = lx + S(LanguageW) / 2;
        language = x < mid ? AppLanguage.ChineseSimplified : AppLanguage.English;
        return true;
    }

    private void SwitchLanguage(AppLanguage language)
    {
        if (_repairing || language == Loc.Current)
            return;
        Loc.SetLanguage(language);
        try
        {
            _detection = WebView2Detector.Detect();
        }
        catch
        {
            // 忽略刷新失败
        }
        if (_hwnd != IntPtr.Zero)
            NativeMethods.SetWindowTextW(_hwnd, CurrentWindowTitle());
        Gfx.InvalidateRect(_hwnd, IntPtr.Zero, false);
    }

    private bool ResultShown => !_repairing && _result is not null;
    private bool SuccessShown => ResultShown && _result!.Success;
    private bool FailureShown => ResultShown && !_result!.Success;

    private string CurrentWindowTitle()
    {
        return SuccessShown
            ? Loc.T("result_repair_success_title") + " - " + Loc.T("app_title")
            : Loc.T("app_title");
    }

    private static string FirstLine(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "";
        var trimmed = text.Trim();
        var index = trimmed.IndexOfAny(new[] { '\r', '\n' });
        return index >= 0 ? trimmed[..index].TrimEnd() : trimmed;
    }

    private uint StatusDotColor()
    {
        if (_detection is null)
            return ColorDotNeutral;
        return _detection.Status switch
        {
            RuntimeStatus.Healthy => ColorDotHealthy,
            RuntimeStatus.Broken => ColorDotWarning,
            RuntimeStatus.Residual => ColorDotWarning,
            _ => ColorDotNeutral
        };
    }

    private void Paint(IntPtr hWnd)
    {
        if (!Gfx.GetClientRect(hWnd, out var rc))
            return;
        var width = rc.Right - rc.Left;
        var height = rc.Bottom - rc.Top;
        Gfx.RenderDoubleBuffered(hWnd, width, height, (hdc, cw, ch) => PaintContent(hdc, cw, ch));
    }

    private void PaintContent(IntPtr hdc, int clientWidth, int clientHeight)
    {
        var g = Gfx.BeginGraphics(hdc);
        var resultShown = ResultShown;
        var successShown = SuccessShown;
        var failureShown = FailureShown;

        // 背景与卡片
        Gfx.FillRect(g, 0, 0, clientWidth, clientHeight, ColorBackground);
        int cardX = S(32), cardY = S(92), cardW = S(456), cardH = S(94);
        uint cardFill = successShown ? ColorSuccessBg : failureShown ? ColorFailureBg : ColorCard;
        uint cardBorder = successShown ? ColorSuccessBorder : failureShown ? ColorFailureBorder : ColorCardBorder;
        Gfx.FillRound(g, cardX, cardY, cardW, cardH, S(12f), cardFill);
        Gfx.DrawRound(g, cardX, cardY, cardW, cardH, S(12f), cardBorder, Math.Max(1f, S(1f)));

        // 状态 / 结果图标
        if (successShown)
        {
            float iconSize = S(18f);
            float iconX = S(44f), iconY = cardY + S(33f);
            Gfx.FillCircle(g, iconX, iconY, iconSize, ColorSuccess);
            float stroke = Math.Max(1.8f, S(2.2f));
            Gfx.DrawLine(g, iconX + iconSize * 0.25f, iconY + iconSize * 0.52f,
                iconX + iconSize * 0.43f, iconY + iconSize * 0.70f, 0xFFFFFFFF, stroke);
            Gfx.DrawLine(g, iconX + iconSize * 0.43f, iconY + iconSize * 0.70f,
                iconX + iconSize * 0.77f, iconY + iconSize * 0.31f, 0xFFFFFFFF, stroke);
        }
        else if (failureShown)
        {
            float iconSize = S(18f);
            float iconX = S(44f), iconY = cardY + S(33f);
            Gfx.FillCircle(g, iconX, iconY, iconSize, ColorFailureAccent);
            float stroke = Math.Max(1.8f, S(2.2f));
            Gfx.DrawLine(g, iconX + iconSize / 2f, iconY + iconSize * 0.23f,
                iconX + iconSize / 2f, iconY + iconSize * 0.58f, 0xFFFFFFFF, stroke);
            Gfx.FillCircle(g, iconX + iconSize / 2f - S(1.2f), iconY + iconSize * 0.67f, S(2.4f), 0xFFFFFFFF);
        }
        else
        {
            int dotSize = S(10);
            Gfx.FillCircle(g, S(48f), cardY + S(37f), dotSize, StatusDotColor());
        }

        // 按钮
        int bx = S(ButtonX), by = S(ButtonY), bw = S(ButtonW), bh = S(ButtonH);
        if (!_repairing && _focused)
            Gfx.DrawRound(g, bx - S(3f), by - S(3f), bw + S(6f), bh + S(6f), S(13f),
                successShown ? ColorSuccessFocus : ColorFocusRing, S(1.5f));

        uint buttonBase = successShown ? ColorSuccess : ColorAccent;
        uint buttonHover = successShown ? ColorSuccessHover : ColorAccentHover;
        uint buttonPress = successShown ? ColorSuccessPress : ColorAccentPress;
        uint buttonFill = _repairing
            ? ColorAccentDisabled
            : _pressed
                ? buttonPress
                : _hover
                    ? buttonHover
                    : buttonBase;
        Gfx.FillRound(g, bx, by, bw, bh, S(10f), buttonFill);

        // 语言切换
        int lx = S(LanguageX), ly = S(LanguageY), lw = S(LanguageW), lh = S(LanguageH);
        Gfx.FillRound(g, lx, ly, lw, lh, S(8f), ColorTrack);
        var selectedSegment = Loc.Current == AppLanguage.ChineseSimplified ? 0 : 1;
        var innerPad = S(2f);
        var segmentWidth = (lw - innerPad * 2f) / 2f;
        Gfx.FillRound(g, lx + innerPad + selectedSegment * segmentWidth, ly + innerPad,
            segmentWidth, lh - innerPad * 2f, S(6f), ColorAccent);

        // 进度条
        var percent = 0;
        if (_repairing)
        {
            int trackX = S(32), trackY = S(230), trackW = S(456), trackH = S(8);
            Gfx.FillRound(g, trackX, trackY, trackW, trackH, trackH / 2f, ColorTrack);
            percent = (int)Math.Round(_progressShown);
            if (percent > 0)
            {
                double ratio = Math.Clamp(_progressShown / 100f, 0.0, 1.0);
                int fillW = (int)Math.Round(trackW * ratio);
                if (fillW < trackH) fillW = trackH;
                if (fillW > trackW) fillW = trackW;
                Gfx.FillRound(g, trackX, trackY, fillW, trackH, trackH / 2f, ColorAccent);
            }
        }

        Gfx.EndGraphics(g);

        // 文字（GDI，ClearType）
        NativeMethods.SetBkMode(hdc, 1 /* TRANSPARENT */);

        DrawTextBlock(hdc, _fontTitle, Loc.T("heading"), ColorTitle,
            S(32), S(21), S(HeaderTitleW), S(36), DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);

        DrawTextBlock(hdc, _fontSubtitle, Loc.T("subtitle"), ColorSubtitle,
            S(32), S(58), S(456), S(20), DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX | DT_END_ELLIPSIS);

        // 语言切换文字
        var midX = lx + lw / 2;
        var zhSelected = Loc.Current == AppLanguage.ChineseSimplified;
        DrawTextBlock(hdc, _fontToggle, Loc.T("lang_zh"), zhSelected ? 0xFFFFFFFF : ColorSubtitle,
            lx, ly, midX - lx, lh, DT_CENTER | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
        DrawTextBlock(hdc, _fontToggle, Loc.T("lang_en"), zhSelected ? ColorSubtitle : 0xFFFFFFFF,
            midX, ly, lx + lw - midX, lh, DT_CENTER | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);

        // 卡片文字
        DrawTextBlock(hdc, _fontLabel, resultShown ? Loc.T("result_label") : Loc.T("status_label"), ColorLabel,
            S(48), cardY + S(11), S(300), S(18), DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);

        string statusTitle;
        string statusDetail;
        uint titleColor;
        IntPtr titleFont;
        if (successShown)
        {
            statusTitle = Loc.T("result_repair_success_title");
            var version = _detection?.InstalledVersion ?? _result?.InstalledVersion ?? "";
            statusDetail = string.IsNullOrWhiteSpace(version)
                ? Loc.T("result_success_detail_no_version")
                : Loc.F("result_success_detail", version);
            titleColor = ColorSuccessText;
            titleFont = _fontResult;
        }
        else if (failureShown)
        {
            statusTitle = Loc.T("result_repair_failed_title");
            statusDetail = FirstLine(_result?.Message);
            titleColor = ColorFailureText;
            titleFont = _fontResult;
        }
        else
        {
            statusTitle = _detection?.StatusTitle ?? Loc.T("status_detecting");
            statusDetail = _detection?.StatusDetail ?? "";
            titleColor = ColorTitle;
            titleFont = _fontStatus;
        }
        DrawTextBlock(hdc, titleFont, statusTitle, titleColor,
            S(68), cardY + S(28), S(400), S(30), DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX | DT_END_ELLIPSIS);
        DrawTextBlock(hdc, _fontDetail, statusDetail, ColorDetail,
            S(68), cardY + S(57), S(400), S(20), DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX | DT_END_ELLIPSIS);

        // 进度说明 / 修复说明 / 结果信息
        if (_repairing)
        {
            var msg = string.IsNullOrEmpty(_progressText) ? Loc.T("repair_preparing") : _progressText;
            DrawTextBlock(hdc, _fontInfo, msg, ColorProgressText,
                S(32), S(202), S(380), S(20), DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX | DT_END_ELLIPSIS);
            DrawTextBlock(hdc, _fontInfo, percent + "%", ColorAccent,
                S(420), S(202), S(68), S(20), DT_RIGHT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
        }
        else if (resultShown)
        {
            var logText = string.IsNullOrWhiteSpace(_result?.LogPath)
                ? ""
                : Loc.T("result_log_label") + _result!.LogPath;
            var backupText = string.IsNullOrWhiteSpace(_result?.BackupDirectory)
                ? ""
                : Loc.T("result_backup_label") + _result!.BackupDirectory;
            DrawTextBlock(hdc, _fontSmall, logText, ColorDetail,
                S(32), S(194), S(456), S(18), DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX | DT_END_ELLIPSIS);
            DrawTextBlock(hdc, _fontSmall, backupText, ColorHint,
                S(32), S(216), S(456), S(18), DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX | DT_END_ELLIPSIS);
        }
        else
        {
            DrawTextBlock(hdc, _fontInfo, Loc.T("repair_info_line1"), ColorProgressText,
                S(32), S(194), S(456), S(20), DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX | DT_END_ELLIPSIS);
            DrawTextBlock(hdc, _fontSmall, Loc.T("repair_info_line2"), ColorHint,
                S(32), S(218), S(456), S(18), DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX | DT_END_ELLIPSIS);
        }

        // 按钮文字
        var buttonText = _repairing
            ? Loc.T("btn_repairing")
            : successShown
                ? Loc.T("btn_done")
                : failureShown
                    ? Loc.T("btn_retry")
                    : Loc.T("btn_repair");
        DrawTextBlock(hdc, _fontButton, buttonText, 0xFFFFFFFF,
            bx, by, bw, bh, DT_CENTER | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);

        // 底部提示
        DrawTextBlock(hdc, _fontSmall, Loc.T("footer_hint"), ColorHint,
            S(32), S(312), S(456), S(18), DT_CENTER | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX | DT_END_ELLIPSIS);
    }

    private static void DrawTextBlock(IntPtr hdc, IntPtr font, string text, uint argb,
        int x, int y, int width, int height, uint format)
    {
        if (string.IsNullOrEmpty(text) || font == IntPtr.Zero)
            return;
        var rect = new NativeMethods.RECT { Left = x, Top = y, Right = x + width, Bottom = y + height };
        var oldFont = Gfx.SelectObject(hdc, font);
        NativeMethods.SetTextColor(hdc, Gfx.Rgb(argb));
        Gfx.DrawTextW(hdc, text, text.Length, ref rect, format);
        if (oldFont != IntPtr.Zero)
            Gfx.SelectObject(hdc, oldFont);
    }

    private void CreateFonts()
    {
        _fontTitle = CreateUiFont(20f, NativeMethods.FW_SEMIBOLD);
        _fontSubtitle = CreateUiFont(9.5f, NativeMethods.FW_NORMAL);
        _fontLabel = CreateUiFont(9f, NativeMethods.FW_NORMAL);
        _fontStatus = CreateUiFont(12.5f, NativeMethods.FW_SEMIBOLD);
        _fontResult = CreateUiFont(14.5f, NativeMethods.FW_SEMIBOLD);
        _fontDetail = CreateUiFont(9f, NativeMethods.FW_NORMAL);
        _fontInfo = CreateUiFont(9.5f, NativeMethods.FW_NORMAL);
        _fontButton = CreateUiFont(12f, NativeMethods.FW_SEMIBOLD);
        _fontSmall = CreateUiFont(8.5f, NativeMethods.FW_NORMAL);
        _fontToggle = CreateUiFont(8.5f, NativeMethods.FW_SEMIBOLD);
    }

    private void RecreateFonts()
    {
        DisposeFonts();
        CreateFonts();
    }

    private IntPtr CreateUiFont(float pointSize, int weight)
    {
        var height = -(int)Math.Round(pointSize * _dpi / 72.0);
        return NativeMethods.CreateFontW(height, 0, 0, 0, weight,
            0, 0, 0, 1 /* DEFAULT_CHARSET */, 0, 0, 5 /* CLEARTYPE_QUALITY */, 0, "Microsoft YaHei UI");
    }

    private void OnPrimaryClicked()
    {
        if (_repairing)
            return;

        if (_result is not null)
        {
            if (_result.Success)
            {
                NativeMethods.DestroyWindow(_hwnd);
                return;
            }
            _result = null;
            Gfx.InvalidateRect(_hwnd, IntPtr.Zero, false);
        }

        OnRepairClicked();
    }

    private void OnRepairClicked()
    {
        if (_repairing)
            return;

        if (Elevation.IsElevated())
        {
            StartRepairInProcess();
            return;
        }

        if (!Elevation.RelaunchElevated("--repair"))
        {
            NativeMethods.MessageBoxW(_hwnd, Loc.T("err_elevation_denied"), Loc.T("app_title"),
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
            NativeMethods.MessageBoxW(_hwnd, Loc.T("err_admin_required"), Loc.T("app_title"),
                (uint)(NativeMethods.MB_OK | NativeMethods.MB_ICONERROR));
            return;
        }

        _repairing = true;
        _hover = false;
        _langHover = false;
        _pressed = false;
        _result = null;
        _progressStep = 0;
        _progressTotal = RepairEngine.TotalSteps;
        _progressText = Loc.T("repair_preparing");
        _progressShown = 0f;
        _progressTarget = 0f;
        if (_hwnd != IntPtr.Zero)
            NativeMethods.SetWindowTextW(_hwnd, Loc.T("app_title"));
        Gfx.SetTimer(_hwnd, (IntPtr)1, 16, IntPtr.Zero);
        Gfx.InvalidateRect(_hwnd, IntPtr.Zero, false);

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
                Message = Loc.T("repair_error_prefix") + ex.Message
            };
        }

        _result = result;
        if (_hwnd != IntPtr.Zero)
            NativeMethods.PostMessageW(_hwnd, WmAppDone, IntPtr.Zero, IntPtr.Zero);
    }

    private void OnRepairFinished()
    {
        _repairing = false;
        _pressed = false;
        Gfx.KillTimer(_hwnd, (IntPtr)1);
        _progressShown = 0f;
        _progressTarget = 0f;

        try
        {
            _detection = WebView2Detector.Detect();
        }
        catch
        {
            // 忽略刷新失败
        }

        if (_hwnd != IntPtr.Zero)
            NativeMethods.SetWindowTextW(_hwnd, CurrentWindowTitle());
        Gfx.InvalidateRect(_hwnd, IntPtr.Zero, false);
        NativeMethods.UpdateWindow(_hwnd);
    }

    public void Dispose()
    {
        DisposeFonts();
    }

    private void DisposeFonts()
    {
        DeleteFont(ref _fontTitle);
        DeleteFont(ref _fontSubtitle);
        DeleteFont(ref _fontLabel);
        DeleteFont(ref _fontStatus);
        DeleteFont(ref _fontResult);
        DeleteFont(ref _fontDetail);
        DeleteFont(ref _fontInfo);
        DeleteFont(ref _fontButton);
        DeleteFont(ref _fontSmall);
        DeleteFont(ref _fontToggle);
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