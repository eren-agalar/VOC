using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using LibVLCSharp.WPF;

namespace VOC.Controls;

/// <summary>
/// LibVLCSharp'ın VideoView'u görüntüyü bir Win32 "static" alt penceresine çizer. Video pencereyle aynı
/// en-boy oranında değilse kalan şeritlerde bu pencerenin varsayılan (açık renk) arka planı görünür.
/// Sınıf rengini değiştirmek uygulamadaki başka pencereleri de etkileyeceğinden, yalnız bu pencere
/// alt sınıflanıp arka planı siyah boyanır.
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
    public static void Attach(VideoView view)
    {
        view.Loaded += (_, _) => view.Dispatcher.BeginInvoke(() => Apply(view), DispatcherPriority.Loaded);
        if (view.IsLoaded) view.Dispatcher.BeginInvoke(() => Apply(view), DispatcherPriority.Loaded);
    }

    private static void Apply(VideoView view)
    {
        view.ApplyTemplate();
        if (view.Template?.FindName("PART_PlayerHost", view) is not HwndHost host || host.Handle == IntPtr.Zero) return;
        var hwnd = host.Handle;
        if (!Attached.Add(hwnd)) return;
        SetWindowSubclass(hwnd, Proc, UIntPtr.Zero, UIntPtr.Zero);
        InvalidateRect(hwnd, IntPtr.Zero, true);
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
