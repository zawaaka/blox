using System;
using System.Drawing;
using System.Runtime.InteropServices;

static class Native
{
    public delegate bool EnumProc(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc f, IntPtr p);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", EntryPoint = "SetWindowLong")] static extern int SetLong32(IntPtr h, int i, int v);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")] static extern IntPtr SetLong64(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, ref Point l);
    [StructLayout(LayoutKind.Sequential)]
    public struct WINDOWPOS { public IntPtr hwnd, after; public int x, y, cx, cy; public uint flags; }
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr h, string app, string id);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct SHFILEINFO
    {
        public IntPtr hIcon; public int iIcon; public uint attr;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path, uint a, ref SHFILEINFO i, uint size, uint flags);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint ExtractIconEx(string f, int index, IntPtr[] large, IntPtr[] small, uint n);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    [StructLayout(LayoutKind.Sequential)]
    struct SHFILEOPSTRUCT64
    {
        public IntPtr hwnd; public uint func; public IntPtr from, to; public ushort flags;
        public int aborted; public IntPtr mappings, title;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct SHFILEOPSTRUCT32
    {
        public IntPtr hwnd; public uint func; public IntPtr from, to; public ushort flags;
        public int aborted; public IntPtr mappings, title;
    }

    [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
    static extern int SHFileOperation64(ref SHFILEOPSTRUCT64 op);

    [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
    static extern int SHFileOperation32(ref SHFILEOPSTRUCT32 op);

    public const uint FO_MOVE = 1, FO_COPY = 2, FO_DELETE = 3, FO_RENAME = 4;

    public static bool FileOp(uint func, string from, string to, ushort flags)
    {
        IntPtr pFrom = Marshal.StringToHGlobalUni(from + "\0");
        IntPtr pTo = to != null ? Marshal.StringToHGlobalUni(to + "\0") : IntPtr.Zero;
        try
        {
            if (IntPtr.Size == 8)
            {
                SHFILEOPSTRUCT64 op = new SHFILEOPSTRUCT64();
                op.func = func; op.from = pFrom; op.to = pTo; op.flags = flags;
                return SHFileOperation64(ref op) == 0 && op.aborted == 0;
            }
            else
            {
                SHFILEOPSTRUCT32 op = new SHFILEOPSTRUCT32();
                op.func = func; op.from = pFrom; op.to = pTo; op.flags = flags;
                return SHFileOperation32(ref op) == 0 && op.aborted == 0;
            }
        }
        finally
        {
            if (pFrom != IntPtr.Zero) Marshal.FreeHGlobal(pFrom);
            if (pTo != IntPtr.Zero) Marshal.FreeHGlobal(pTo);
        }
    }

    public static Bitmap IconFor(string path)
    {
        IntPtr h = IntPtr.Zero;
        if (path.StartsWith("shell:"))
        {
            IntPtr[] large = new IntPtr[1];
            ExtractIconEx("shell32.dll", 31, large, null, 1);
            h = large[0];
        }
        else
        {
            SHFILEINFO i = new SHFILEINFO();
            SHGetFileInfo(path, 0, ref i, (uint)Marshal.SizeOf(i), 0x100);
            h = i.hIcon;
        }
        if (h == IntPtr.Zero) return SystemIcons.Application.ToBitmap();
        try
        {
            using (Icon ico = Icon.FromHandle(h))
                return ico.ToBitmap();
        }
        finally
        {
            DestroyIcon(h);
        }
    }

    public static void SetOwner(IntPtr window, IntPtr owner)
    {
        if (IntPtr.Size == 8) SetLong64(window, -8, owner);
        else SetLong32(window, -8, owner.ToInt32());
    }

    public static IntPtr DesktopIcons()
    {
        IntPtr view = FindWindowEx(FindWindow("Progman", null), IntPtr.Zero, "SHELLDLL_DefView", null);
        if (view == IntPtr.Zero)
            EnumWindows(delegate(IntPtr h, IntPtr p)
            {
                IntPtr v = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (v != IntPtr.Zero) view = v;
                return view == IntPtr.Zero;
            }, IntPtr.Zero);
        return FindWindowEx(view, IntPtr.Zero, "SysListView32", null);
    }
}
