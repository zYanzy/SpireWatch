using System.Runtime.InteropServices;

namespace SpireWatch.Viewer;

internal static class GameWindow
{
    internal static Rectangle ClientBounds(nint handle)
    {
        if (!GetClientRect(handle, out var rectangle))
        {
            return Rectangle.Empty;
        }

        var origin = new NativePoint();
        return ClientToScreen(handle, ref origin)
            ? new Rectangle(origin.X, origin.Y, rectangle.Right, rectangle.Bottom)
            : Rectangle.Empty;
    }

    [DllImport("user32.dll")]
    internal static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetForegroundWindow(nint handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsIconic(nint handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    internal static extern nint SendMessage(nint handle, int message, nint wParam, nint lParam);

    internal static void BeginDragMove(nint handle)
    {
        const int WmNcLButtonDown = 0x00A1;
        const nint HtCaption = 2;
        ReleaseCapture();
        SendMessage(handle, WmNcLButtonDown, HtCaption, 0);
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(nint handle, out NativeRect rectangle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClientToScreen(nint handle, ref NativePoint point);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }
}
