using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Only our own transparent, nonactivating window is created. The target app
// never receives messages, mouse events or keyboard input from this overlay.
internal sealed class Hint : NativeWindow, IDisposable
{
    const int WS_POPUP = unchecked((int)0x80000000);
    const int WS_EX_LAYERED = 0x80000, WS_EX_TOPMOST = 8, WS_EX_TOOLWINDOW = 0x80,
        WS_EX_NOACTIVATE = 0x08000000, WS_EX_TRANSPARENT = 0x20;
    [StructLayout(LayoutKind.Sequential, Pack=1)]
    struct Blend
    {
        internal byte Op, Flags, Opacity, Alpha;
    }
    [DllImport("gdi32.dll", SetLastError=true)] static extern IntPtr CreateCompatibleDC(IntPtr source);
    [DllImport("gdi32.dll", SetLastError=true)] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll", SetLastError=true)]
    static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr dest, ref Point position, ref Size extent,
        IntPtr src, ref Point origin, uint key, ref Blend blend, uint flags);
    [DllImport("user32.dll", SetLastError=true)]
    static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);

    internal bool Visible { get { return Handle != IntPtr.Zero; } }

    internal static Point Place(Rectangle anchor, Rectangle area, Size size, int gap)
    {
        int x = anchor.X + (anchor.Width-size.Width)/2;
        x = Math.Max(area.Left+2, Math.Min(x, area.Right-2-size.Width));
        int y = anchor.Top-gap-size.Height;
        if (y < area.Top+2) y = anchor.Bottom+gap;
        y = Math.Max(area.Top+2, Math.Min(y, area.Bottom-2-size.Height));
        return new Point(x, y);
    }

    internal void Show(Rectangle anchor, string message)
    {
        Hide();
        var area = Screen.FromRectangle(anchor).WorkingArea;
        CreateHandle(new CreateParams {
            Caption = message, Style = WS_POPUP,
            ExStyle = WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT,
            X = anchor.X, Y = anchor.Y, Width = 1, Height = 1
        });
        try
        {
            int dpi = Math.Max(96, (int)Native.GetDpiForWindow(Handle));
            using (var image = Bubble.Render(message,dpi,area.Width-4))
            {
                var location = Place(anchor,area,image.Size,1);
                PaintLayer(image,location);
                // SWP_SHOWWINDOW | SWP_NOACTIVATE | SWP_NOSIZE | SWP_NOMOVE.
                if (!SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x53))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }
        catch { Hide(); throw; }
    }

    void PaintLayer(Bitmap image, Point position)
    {
        var dc = CreateCompatibleDC(IntPtr.Zero);
        if (dc == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        IntPtr bitmap = IntPtr.Zero, previous = IntPtr.Zero;
        try
        {
            bitmap = image.GetHbitmap(Color.FromArgb(0));
            previous = SelectObject(dc,bitmap);
            if (previous == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
            var blend = new Blend { Opacity = 255, Alpha = 1 };
            var size = image.Size;
            var origin = Point.Empty;
            if (!UpdateLayeredWindow(Handle,IntPtr.Zero,ref position,ref size,dc,ref origin,0,ref blend,2))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally
        {
            if (previous != IntPtr.Zero) SelectObject(dc,previous);
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }

    internal void Hide()
    {
        if (Visible) DestroyHandle();
    }

    public void Dispose() { Hide(); }
}
