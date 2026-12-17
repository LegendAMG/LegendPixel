using System.Runtime.InteropServices;
using System.Windows.Interop;
namespace LegendPixel;

/// <summary>
/// Ferme les menus quand on clique ailleurs. La barre et l'île ne prennent jamais le focus (pour ne pas sortir d'un jeu),
/// donc Windows ne les prévient pas de ces clics : un crochet souris le fait, et il n'existe que pendant qu'un menu est ouvert.
/// </summary>
public static class ClickAway
{
    static readonly List<(FrameworkElement root, Action close)> open = new(); static IntPtr hook, before; static readonly Native.HookProc proc = Hook;
    [DllImport("user32")] static extern IntPtr WindowFromPoint(long p); [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, int f);
    public static bool Any => open.Count > 0;
    public static void Add(FrameworkElement root, Action close) { Remove(root); if (open.Count == 0) { var f = Native.GetForegroundWindow(); if (Native.Pid(f) != Environment.ProcessId) before = f; } open.Add((root, close)); if (hook == IntPtr.Zero) hook = Native.SetWindowsHookEx(14, proc, Native.GetModuleHandle(null), 0); }
    public static void Remove(FrameworkElement root) { open.RemoveAll(o => o.root == root); if (open.Count == 0 && hook != IntPtr.Zero) { Native.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; later = null; } }
    static List<(FrameworkElement root, Action close)> later;
    static IntPtr Hook(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0 && (int)w is 0x201 or 0x204 or 0x207 or 0x20B) Clicked(GetAncestor(WindowFromPoint(Marshal.ReadInt64(l)), 2));
        else if (code >= 0 && later != null && (int)w is 0x202 or 0x205 or 0x208 or 0x20C) { var g = later; later = null; if (g != null) Shut(g, 50); } return Native.CallNextHookEx(hook, code, w, l);
    }
    /// <summary>Un menu ouvert prend le clavier : on le rend au jeu ou à l'appli d'avant, sauf si le clic vient d'en activer une autre.</summary>
    static async void Back()
    {
        await Task.Delay(120); var f = Native.GetForegroundWindow(); if (open.Count > 0 || before == IntPtr.Zero || !Native.IsWindowVisible(before)) return;
        if (f == IntPtr.Zero || Native.Pid(f) == Environment.ProcessId && ((Native.GetWindowLongPtr(f, -20).ToInt64() & 0x08000000) != 0 || Native.Title(f) == "")) Native.SetForegroundWindow(before);
    }
    /// <summary>Le clic garde ouvert le menu touché et ceux d'en dessous, et ferme les autres.</summary>
    static void Clicked(IntPtr at)
    {
        int keep = open.FindLastIndex(o => PresentationSource.FromVisual(o.root) is HwndSource s && s.Handle == at); var gone = open.Skip(keep + 1).Reverse().ToList(); later = null; if (gone.Count == 0) return;
        // clic sur la barre ou l'île : fermer tout de suite le menu Démarrer (la fenêtre active) annulerait le clic en cours. On attend que le bouton soit relâché, et l'icône touchée s'ouvre du premier coup
        if (Native.Pid(at) == Environment.ProcessId && (Native.GetWindowLongPtr(at, -20).ToInt64() & 0x08000000) != 0) later = gone; else Shut(gone, 0);
    }
    static void Shut(List<(FrameworkElement root, Action close)> gone, int wait) => Application.Current.Dispatcher.BeginInvoke(async () => { if (wait > 0) await Task.Delay(wait); foreach (var (r, c) in gone) if (open.Any(o => o.root == r)) Log.Try(c, "Fermeture d'un menu"); if (open.Count == 0) Back(); });
}
