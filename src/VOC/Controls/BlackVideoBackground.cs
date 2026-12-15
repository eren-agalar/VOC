using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using LibVLCSharp.WPF;

namespace VOC.Controls;

/// <summary>
/// Win32 taşıyıcısını siyah tutar. Oynatma sırasında VLC bunun üstünde kendi pencerelerini
/// oluşturduğundan görüntü dışında kalan şeritler de denetimlerin altında siyah çizilir.
/// </summary>
public static class BlackVideoBackground
{
    private const uint WM_ERASEBKGND = 0x0014;
    private const uint WM_PAINT = 0x000F;
    private const uint WM_NCDESTROY = 0x0082;
    private const int BLACK_BRUSH = 4;

    private delegate IntPtr SubclassProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr refData);

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int L, T, R, B; }

    [StructLayout(LayoutKind.Sequential)]
    private struct PAINTSTRUCT
    {
        public IntPtr hdc; public bool fErase; public RECT rcPaint; public bool fRestore; public bool fIncUpdate;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] rgbReserved;
    }

    [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc proc, UIntPtr id, UIntPtr refData);
    [DllImport("comctl32.dll")] private static extern bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc proc, UIntPtr id);
    [DllImport("comctl32.dll")] private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] private static extern int FillRect(IntPtr hdc, ref RECT r, IntPtr brush);
    [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT ps);
    [DllImport("user32.dll")] private static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT ps);
    [DllImport("user32.dll")] private static extern bool InvalidateRect(IntPtr hWnd, IntPtr rect, bool erase);
    [DllImport("gdi32.dll")] private static extern IntPtr GetStockObject(int obj);

    private static readonly SubclassProc Proc = WndProc; // GC'nin toplamaması için statik tutulur
    private static readonly HashSet<IntPtr> Attached = new();

    /// <summary>VideoView yüklendiğinde (ve yeniden oluşturulduğunda) video penceresine siyah arka plan uygular.</summary>
    public static void Attach(VideoView view, Border margins)
    {
        var tracker = new MarginTracker(view, margins);
        view.Loaded += (_, _) => view.Dispatcher.BeginInvoke(tracker.Start, DispatcherPriority.Loaded);
        view.Unloaded += (_, _) => tracker.Stop();
        if (view.IsLoaded) view.Dispatcher.BeginInvoke(tracker.Start, DispatcherPriority.Loaded);
    }

    private sealed class MarginTracker(VideoView view, Border margins)
    {
        private const uint EVENT_OBJECT_SHOW = 0x8002, EVENT_OBJECT_LOCATIONCHANGE = 0x800B, GW_CHILD = 5;
        private delegate void WinEventProc(nint hook, uint evt, nint hwnd, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")] private static extern nint SetWinEventHook(uint first, uint last, nint module, WinEventProc proc, int process, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
        [DllImport("user32.dll")] private static extern bool IsChild(nint parent, nint hwnd);
        [DllImport("user32.dll")] private static extern nint GetWindow(nint hwnd, uint command);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out RECT rect);

        private nint _host, _show, _move;
        private WinEventProc? _callback; // Yerel olay dinleyicileri kayıtlıyken temsilciyi canlı tut.
        private bool _queued;

        public void Start()
        {
            if (!view.IsLoaded || _host != 0) return;
            view.ApplyTemplate();
            if (view.Template?.FindName("PART_PlayerHost", view) is not HwndHost host || host.Handle == 0) return;
            _host = host.Handle;
            if (Attached.Add(_host))
            {
                SetWindowSubclass(_host, Proc, UIntPtr.Zero, UIntPtr.Zero);
                InvalidateRect(_host, IntPtr.Zero, true);
            }

            // VLC görüntü alanını WPF yerleşiminden sonra kendi iş parçacığında boyutlandırır.
            // Yalnız bu sürecin pencere olaylarını UI iş parçacığında dinle.
            _callback = OnWinEvent;
            _show = SetWinEventHook(EVENT_OBJECT_SHOW, EVENT_OBJECT_SHOW, 0, _callback, Environment.ProcessId, 0, 0);
            _move = SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE, 0, _callback, Environment.ProcessId, 0, 0);
            Update();
        }

        public void Stop()
        {
            if (_show != 0) UnhookWinEvent(_show);
            if (_move != 0) UnhookWinEvent(_move);
            _show = _move = _host = 0;
        }

        private void OnWinEvent(nint hook, uint evt, nint hwnd, int obj, int child, uint thread, uint time)
        {
            if (obj != 0 || _queued || _host == 0 || view.Dispatcher.HasShutdownStarted ||
                (hwnd != _host && !IsChild(_host, hwnd))) return;
            _queued = true;
            view.Dispatcher.BeginInvoke(Update, DispatcherPriority.Render);
        }

        private void Update()
        {
            _queued = false;
            if (_host == 0) return;
            // Static → VLC video main → VLC video output. Son pencere gerçek görüntü alanıdır.
            var container = GetWindow(_host, GW_CHILD);
            var output = container == 0 ? 0 : GetWindow(container, GW_CHILD);
            if (output == 0 || !GetWindowRect(_host, out var outer) || !GetWindowRect(output, out var inner)
                || inner.R <= inner.L || inner.B <= inner.T || inner.R <= outer.L || inner.L >= outer.R
                || inner.B <= outer.T || inner.T >= outer.B)
            {
                margins.BorderThickness = default;
                return;
            }
            var dpi = VisualTreeHelper.GetDpi(view);
            margins.BorderThickness = new Thickness(
                Math.Max(0, inner.L - outer.L) / dpi.DpiScaleX,
                Math.Max(0, inner.T - outer.T) / dpi.DpiScaleY,
                Math.Max(0, outer.R - inner.R) / dpi.DpiScaleX,
                Math.Max(0, outer.B - inner.B) / dpi.DpiScaleY);
        }
    }

    private static IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr refData)
    {
        switch (msg)
        {
            case WM_ERASEBKGND:
            {
                GetClientRect(hWnd, out var r);
                FillRect(wParam, ref r, GetStockObject(BLACK_BRUSH));
                return 1;
            }
            case WM_PAINT:
            {
                var hdc = BeginPaint(hWnd, out var ps);
                GetClientRect(hWnd, out var r);
                FillRect(hdc, ref r, GetStockObject(BLACK_BRUSH));
                EndPaint(hWnd, ref ps);
                return IntPtr.Zero;
            }
            case WM_NCDESTROY:
                RemoveWindowSubclass(hWnd, Proc, UIntPtr.Zero);
                Attached.Remove(hWnd);
                break;
        }
        return DefSubclassProc(hWnd, msg, wParam, lParam);
    }
}
