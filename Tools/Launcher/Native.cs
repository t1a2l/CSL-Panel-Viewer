using System.Runtime.InteropServices;

namespace CSLPanelViewer;

/// <summary>Windows' own functions, for the window of a view: it belongs to another program.</summary>
static class Native
{
    const uint WmActivate = 0x6;
    const uint WmKeyDown = 0x100;

    /// <summary>The window that a view has put in this control, or 0 as long as there is none.</summary>
    public static nint ChildOf(Control holder) => FindWindowEx(holder.Handle, 0, null, null);

    public static void Focus(nint window) => SetFocus(window);

    public static void Move(nint window, Size size) => MoveWindow(window, 0, 0, size.Width, size.Height, true);

    /// <summary>A Unity window inside another one ignores the mouse without it.</summary>
    public static void Activate(nint window) => SendMessage(window, WmActivate, 1, 0);

    public static void PressKey(nint window, Keys key) => PostMessage(window, WmKeyDown, (nint)key, (nint)(MapVirtualKey((uint)key, 0) << 16 | 1));

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint FindWindowEx(nint parent, nint after, string cls, string title);

    [DllImport("user32.dll")]
    static extern nint SetFocus(nint window);

    [DllImport("user32.dll")]
    static extern bool PostMessage(nint window, uint message, nint w, nint l);

    [DllImport("user32.dll")]
    static extern uint MapVirtualKey(uint code, uint type);

    [DllImport("user32.dll")]
    static extern nint SendMessage(nint window, uint message, nint w, nint l);

    [DllImport("user32.dll")]
    static extern bool MoveWindow(nint window, int x, int y, int w, int h, bool repaint);
}
