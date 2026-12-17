using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Interop;
namespace LegendPixel;

/// <summary>Tous les appels directs à Windows. En général tu n'as pas besoin de toucher à ce fichier.</summary>
public static unsafe class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; public int Width => Right - Left; public int Height => Bottom - Top; public bool Contains(POINT p) => p.X >= Left && p.X < Right && p.Y >= Top && p.Y < Bottom; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice; }
    public delegate bool EnumWindowsProc(IntPtr h, IntPtr l);
    public delegate bool MonitorProc(IntPtr m, IntPtr dc, ref RECT r, IntPtr l);
    public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint f);
    [DllImport("user32")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32")] public static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32")] public static extern bool EnumWindows(EnumWindowsProc p, IntPtr l);
    [DllImport("user32")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc p, IntPtr l);
    [DllImport("user32")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFOEX i);
    [DllImport("shcore")] public static extern int GetDpiForMonitor(IntPtr m, int t, out uint x, out uint y);
    [DllImport("user32")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32")] public static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32")] public static extern IntPtr SetParent(IntPtr c, IntPtr p);
    [DllImport("user32")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int k);
    [DllImport("user32")] public static extern short GetKeyState(int k);
    [DllImport("user32")] public static extern void keybd_event(byte vk, byte sc, uint f, UIntPtr e);
    [DllImport("user32")] public static extern void mouse_event(uint f, int x, int y, int d, UIntPtr e);
    [DllImport("user32")] public static extern uint SendInput(uint n, INPUT[] i, int cb);
    [DllImport("user32")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint t);
    [DllImport("user32")] public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32")] public static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);
    [DllImport("user32")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32", CharSet = CharSet.Unicode)] public static extern IntPtr CreateDC(string drv, string dev, string o, IntPtr i);
    [DllImport("gdi32")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32")] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO bi, uint u, out IntPtr bits, IntPtr s, uint o);
    [DllImport("gdi32")] public static extern int SetStretchBltMode(IntPtr dc, int m);
    [DllImport("gdi32")] public static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, uint rop);
    [DllImport("gdi32")] public static extern bool SetDeviceGammaRamp(IntPtr dc, ushort* ramp);
    [DllImport("dwmapi")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int cb);
    [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int cb);
    [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT v, int cb);
    [DllImport("dwmapi")] public static extern int DwmRegisterThumbnail(IntPtr d, IntPtr s, out IntPtr t);
    [DllImport("dwmapi")] public static extern int DwmUnregisterThumbnail(IntPtr t);
    [DllImport("dwmapi")] public static extern int DwmUpdateThumbnailProperties(IntPtr t, ref THUMBPROPS p);
    [DllImport("kernel32")] public static extern bool GlobalMemoryStatusEx(ref MEMSTATUS m);
    [DllImport("powrprof")] public static extern uint PowerSetActiveOverlayScheme(Guid g);
    [DllImport("powrprof")] public static extern uint PowerGetEffectiveOverlayScheme(out Guid g);
    [DllImport("shell32", CharSet = CharSet.Unicode, PreserveSig = false)] public static extern void SHCreateItemFromParsingName(string p, IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory o);

    [StructLayout(LayoutKind.Sequential)] public struct BITMAPINFO { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPels, biYPels, biClrUsed, biClrImportant; public int c0; }
    [StructLayout(LayoutKind.Sequential)] public struct THUMBPROPS { public int dwFlags; public RECT rcDestination, rcSource; public byte opacity; public int fVisible, fSourceClientAreaOnly; }
    [StructLayout(LayoutKind.Sequential)] public struct MEMSTATUS { public uint len, load; public ulong total, avail, tp, ap, tv, av, ex; }
    [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public KEYBD ki; }
    [StructLayout(LayoutKind.Sequential, Size = 32)] public struct KEYBD { public ushort vk, scan; public uint flags, time; public UIntPtr extra; }
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItemImageFactory { [PreserveSig] int GetImage(long size, int flags, out IntPtr hbm); }

    public const int GWL_EXSTYLE = -20, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80, WS_EX_TRANSPARENT = 0x20;
    public static readonly IntPtr TOPMOST = new(-1), NOTOPMOST = new(-2), BOTTOM = new(1);
    public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
    /// <summary>Remettre l'île ou la barre au premier plan la ferait passer devant son propre menu : tant qu'un menu est ouvert, on garde l'ordre des fenêtres.</summary>
    public static uint KeepMenus => Ui.OpenMenus > 0 ? SWP_NOZORDER : 0;

    public static IntPtr Handle(Window w) => new WindowInteropHelper(w).EnsureHandle();
    public static void ExStyle(IntPtr h, int add, int remove = 0) => SetWindowLongPtr(h, GWL_EXSTYLE, (IntPtr)((GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64() | (uint)add) & ~(long)(uint)remove));
    public static string ClassName(IntPtr h) { var s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }
    public static string Title(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static int Pid(IntPtr h) { GetWindowThreadProcessId(h, out var p); return (int)p; }
    public static string ProcessName(IntPtr h) { try { using var p = System.Diagnostics.Process.GetProcessById(Pid(h)); return p.ProcessName; } catch { return ""; } }
    public static bool Cloaked(IntPtr h) { DwmGetWindowAttribute(h, 14, out int c, 4); return c != 0; }
    public static void RoundCorners(IntPtr h, int kind = 2) { DwmSetWindowAttribute(h, 33, ref kind, 4); }
    public static void DarkTitle(IntPtr h, bool dark) { int v = dark ? 1 : 0; DwmSetWindowAttribute(h, 20, ref v, 4); }

    public static void Key(params byte[] vks)
    {
        foreach (var v in vks) keybd_event(v, 0, Ext(v), UIntPtr.Zero);
        foreach (var v in vks.Reverse()) keybd_event(v, 0, Ext(v) | 2, UIntPtr.Zero);
    }
    static uint Ext(byte v) => v is >= 0x21 and <= 0x2E or 0x5B or (>= 0xAD and <= 0xB7) ? 1u : 0u;
    public static void TypeText(string s)
    {
        var l = new List<INPUT>();
        foreach (var c in s) { l.Add(new INPUT { type = 1, ki = new KEYBD { scan = c, flags = 4 } }); l.Add(new INPUT { type = 1, ki = new KEYBD { scan = c, flags = 6 } }); }
        SendInput((uint)l.Count, l.ToArray(), Marshal.SizeOf<INPUT>());
    }

    /// <summary>Copie une zone d'écran, réduite à w x h, en pixels BGRA.</summary>
    public static int[] Grab(int x, int y, int sw, int sh, int w, int h)
    {
        var sdc = GetDC(IntPtr.Zero); var mdc = CreateCompatibleDC(sdc);
        var bi = new BITMAPINFO { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
        var bmp = CreateDIBSection(mdc, ref bi, 0, out var bits, IntPtr.Zero, 0);
        var old = SelectObject(mdc, bmp);
        SetStretchBltMode(mdc, sw == w ? 3 : 4);
        StretchBlt(mdc, 0, 0, w, h, sdc, x, y, sw, sh, 0x00CC0020);
        var r = new int[w * h]; Marshal.Copy(bits, r, 0, r.Length);
        SelectObject(mdc, old); DeleteObject(bmp); DeleteDC(mdc); ReleaseDC(IntPtr.Zero, sdc);
        for (int i = 0; i < r.Length; i++) r[i] |= unchecked((int)0xFF000000);
        return r;
    }
    public static BitmapSource GrabBitmap(RECT r)
    {
        var px = Grab(r.Left, r.Top, r.Width, r.Height, r.Width, r.Height);
        var b = BitmapSource.Create(r.Width, r.Height, 96, 96, PixelFormats.Bgr32, null, px, r.Width * 4); b.Freeze(); return b;
    }
    /// <summary>Image d'une fenêtre, même cachée derrière d'autres.</summary>
    public static BitmapSource WindowShot(IntPtr h)
    {
        if (!GetWindowRect(h, out var r) || r.Width < 2 || r.Height < 2) return null;
        var sdc = GetDC(IntPtr.Zero); var mdc = CreateCompatibleDC(sdc);
        var bi = new BITMAPINFO { biSize = 40, biWidth = r.Width, biHeight = -r.Height, biPlanes = 1, biBitCount = 32 };
        var bmp = CreateDIBSection(mdc, ref bi, 0, out _, IntPtr.Zero, 0); var old = SelectObject(mdc, bmp);
        PrintWindow(h, mdc, 2); SelectObject(mdc, old);
        var src = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        var f = new FormatConvertedBitmap(src, PixelFormats.Bgr32, null, 0); f.Freeze();
        DeleteObject(bmp); DeleteDC(mdc); ReleaseDC(IntPtr.Zero, sdc); return f;
    }

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ImageSource> thumbs = new();
    /// <summary>Icône ou miniature de n'importe quel fichier ou application (shell:AppsFolder\...).</summary>
    public static ImageSource ShellImage(string path, int size, bool iconOnly = false)
    {
        var key = path + "|" + size + iconOnly;
        if (thumbs.TryGetValue(key, out var hit)) return hit;
        try
        {
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out var f);
            if (f.GetImage(((long)size << 32) | (uint)size, iconOnly ? 4 : 0, out var hbm) != 0) return null;
            var img = FromHBitmap(hbm); DeleteObject(hbm);
            Marshal.ReleaseComObject(f);
            if (thumbs.Count > 600) thumbs.Clear();
            return thumbs[key] = img;
        }
        catch { return null; }
    }
    public static void DropImages() => thumbs.Clear();
    [StructLayout(LayoutKind.Sequential)] struct DIBSECTION { public int t, w, h, wb; public short p, bpp; public IntPtr bits; public int biSize, biWidth, biHeight; public fixed byte rest[64]; }
    [DllImport("gdi32")] static extern int GetDIBits(IntPtr dc, IntPtr b, uint start, uint lines, [Out] int[] px, ref BITMAPINFO bi, uint use);
    [DllImport("gdi32")] static extern int GetObject(IntPtr h, int c, out DIBSECTION b);
    static BitmapSource FromHBitmap(IntPtr hbm)
    {
        // conserve la transparence, que l'import standard de WPF perd
        GetObject(hbm, 104, out var buf);
        if (buf.bpp == 32 && buf.bits != IntPtr.Zero)
        {
            // GetObject ne dit pas toujours vrai sur le sens de l'image (les miniatures sortaient à l'envers) : on laisse Windows la remettre à l'endroit
            var px = new int[buf.w * buf.h]; var bi = new BITMAPINFO { biSize = 40, biWidth = buf.w, biHeight = -buf.h, biPlanes = 1, biBitCount = 32 }; var dc = GetDC(IntPtr.Zero); GetDIBits(dc, hbm, 0, (uint)buf.h, px, ref bi, 0); ReleaseDC(IntPtr.Zero, dc);
            bool alpha = px.Any(p => (p >> 24) != 0);
            // Windows rend les icônes en transparence simple et les miniatures en transparence déjà mélangée : une couleur plus forte que sa transparence trahit la première. Les confondre crénelle les contours.
            bool straight = alpha && px.Any(p => { int a = (int)((uint)p >> 24); return (p & 255) > a || (p >> 8 & 255) > a || (p >> 16 & 255) > a; });
            BitmapSource s = BitmapSource.Create(buf.w, buf.h, 96, 96, !alpha ? PixelFormats.Bgr32 : straight ? PixelFormats.Bgra32 : PixelFormats.Pbgra32, null, px, buf.w * 4); if (straight) s = new FormatConvertedBitmap(s, PixelFormats.Pbgra32, null, 0); s = new CachedBitmap(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); s.Freeze(); return s;
        }
        var b = Imaging.CreateBitmapSourceFromHBitmap(hbm, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); b.Freeze(); return b;
    }

    public record Monitor(IntPtr H, RECT Bounds, RECT Work, bool Primary, string Name, double Dpi);
    public static List<Monitor> Monitors()
    {
        var l = new List<Monitor>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr m, IntPtr dc, ref RECT r, IntPtr p) => { l.Add(MonitorOf(m)); return true; }, IntPtr.Zero);
        return l.OrderByDescending(m => m.Primary).ThenBy(m => m.Bounds.Left).ToList();
    }
    public static Monitor MonitorOf(IntPtr m)
    {
        var i = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() }; GetMonitorInfo(m, ref i);
        GetDpiForMonitor(m, 0, out var dx, out _);
        return new(m, i.rcMonitor, i.rcWork, (i.dwFlags & 1) != 0, i.szDevice, Math.Max(96, dx) / 96.0);
    }

    static readonly HashSet<string> shellClasses = new() { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "XamlExplorerHostIslandWindow", "Windows.UI.Core.CoreWindow", "ForegroundStaging", "MultitaskingViewFrame" };
    public static bool IsShell(IntPtr h) => shellClasses.Contains(ClassName(h));
    /// <summary>La fenêtre au premier plan remplit-elle tout cet écran ?</summary>
    public static bool IsFullscreen(Monitor m, out IntPtr fg)
    {
        fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || Pid(fg) == Environment.ProcessId || IsShell(fg)) return false;
        if (MonitorFromWindow(fg, 2) != m.H) return false;
        GetWindowRect(fg, out var r);
        long style = GetWindowLongPtr(fg, -16).ToInt64(); // une fenêtre simplement agrandie garde sa barre de titre
        return r.Left <= m.Bounds.Left && r.Top <= m.Bounds.Top && r.Right >= m.Bounds.Right && r.Bottom >= m.Bounds.Bottom && !(IsZoomed(fg) && (style & 0x00C00000) == 0x00C00000);
    }
}
