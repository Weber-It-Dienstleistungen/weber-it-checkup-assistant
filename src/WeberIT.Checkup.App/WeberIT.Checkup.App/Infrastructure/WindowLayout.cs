using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace WeberIT.Checkup.App.Infrastructure;

/// <summary>Monitorgrenzen in Pixeln, WPF-Größen in geräteunabhängigen Einheiten.</summary>
internal static class WindowLayout
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RectPx { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Info { public int Size; public RectPx Monitor, Work; public uint Flags; }
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref Info info);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RectPx rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after,
        int x, int y, int width, int height, uint flags);

    internal static void Register() => EventManager.RegisterClassHandler(typeof(Window),
        FrameworkElement.LoadedEvent, new RoutedEventHandler(Attach));

    internal static (double Width, double Height) Limits(int width, int height, double dx, double dy) =>
        (Math.Floor(width / dx), Math.Floor(height / dy));

    private static void Attach(object sender, RoutedEventArgs args)
    {
        if (sender is not Window window || !ReferenceEquals(window, args.OriginalSource)) return;
        var source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
        if (source is null) return;
        var minWidth = window.MinWidth;
        var minHeight = window.MinHeight;
        var maxWidth = window.MaxWidth;
        var maxHeight = window.MaxHeight;

        void Fit()
        {
            if (!window.IsVisible || source.IsDisposed || window.WindowState == WindowState.Minimized) return;
            var handle = source.Handle;
            var info = new Info { Size = Marshal.SizeOf<Info>() };
            if (!GetMonitorInfo(MonitorFromWindow(handle, 2), ref info)) return;
            var work = info.Work;
            var dpi = VisualTreeHelper.GetDpi(window);
            var (width, height) = Limits(work.Right - work.Left, work.Bottom - work.Top,
                dpi.DpiScaleX, dpi.DpiScaleY);
            if (width <= 0 || height <= 0) return;
            window.MinWidth = Math.Min(minWidth, width);
            window.MinHeight = Math.Min(minHeight, height);
            // Windows reserviert beim Maximieren selbst den nicht sichtbaren Fensterrahmen.
            if (window.WindowState == WindowState.Maximized)
            {
                window.MaxWidth = maxWidth;
                window.MaxHeight = maxHeight;
                return;
            }
            window.MaxWidth = Math.Min(maxWidth, width);
            window.MaxHeight = Math.Min(maxHeight, height);
            if (!GetWindowRect(handle, out var rect)) return;
            var w = Math.Min(rect.Right - rect.Left, work.Right - work.Left);
            var h = Math.Min(rect.Bottom - rect.Top, work.Bottom - work.Top);
            var x = Math.Clamp(rect.Left, work.Left, work.Right - w);
            var y = Math.Clamp(rect.Top, work.Top, work.Bottom - h);
            if (rect.Left != x || rect.Top != y || rect.Right != x+w || rect.Bottom != y+h)
                SetWindowPos(handle, IntPtr.Zero, x, y, w, h, 0x0014); // NOZORDER | NOACTIVATE
        }
        void Schedule() => window.Dispatcher.InvokeAsync(Fit, DispatcherPriority.Loaded);
        source.AddHook((IntPtr hwnd, int message, IntPtr w, IntPtr l, ref bool handled) =>
        {
            // Ende einer Verschiebung, geänderte Arbeitsfläche, Auflösung oder Monitor-DPI
            if (message is 0x0232 or 0x001A or 0x007E or 0x02E0) Schedule();
            return IntPtr.Zero;
        });
        window.StateChanged += (_, _) => Schedule();
        Fit();
    }
}
