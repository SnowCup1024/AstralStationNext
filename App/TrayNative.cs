using System.Runtime.InteropServices;

namespace AstralStation.Next;

internal static class TrayNative
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct TrayIcon
    {
        public uint Size;
        public nint Window;
        public uint Id, Flags, Message;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, Mask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Title;
        public uint InfoFlags;
        public Guid Guid;
        public nint Balloon;
    }

    internal delegate nint Subclass(nint h, uint message, nuint w, nint l, nuint id, nuint data);
    [DllImport("comctl32")] internal static extern bool SetWindowSubclass(nint h, Subclass proc, nuint id, nuint data);
    [DllImport("comctl32")] internal static extern bool RemoveWindowSubclass(nint h, Subclass proc, nuint id);
    [DllImport("comctl32")] internal static extern nint DefSubclassProc(nint h, uint message, nuint w, nint l);
    [DllImport("shell32", CharSet = CharSet.Unicode)] internal static extern bool Shell_NotifyIconW(uint action, ref TrayIcon icon);
    [DllImport("user32", CharSet = CharSet.Unicode)] internal static extern uint RegisterWindowMessage(string message);
    [DllImport("shell32", CharSet = CharSet.Unicode)] internal static extern nint ExtractIcon(nint instance, string file, uint index);
    [DllImport("user32")] internal static extern bool DestroyIcon(nint icon);
    [DllImport("user32")] internal static extern bool IsIconic(nint h);
    [DllImport("user32")] internal static extern bool ShowWindow(nint h, int mode);
    [DllImport("user32")] internal static extern bool SetForegroundWindow(nint h);
    [DllImport("user32")] internal static extern nint CreatePopupMenu();
    [DllImport("user32")] internal static extern bool DestroyMenu(nint menu);
    [DllImport("user32")] internal static extern bool GetCursorPos(out System.Drawing.Point point);
    [DllImport("user32", CharSet = CharSet.Unicode)] internal static extern bool AppendMenu(nint menu, uint flags, nuint id, string text);
    [DllImport("user32")] internal static extern int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint h, nint rect);
}
