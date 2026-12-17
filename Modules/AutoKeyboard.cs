using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
namespace LegendPixel;

/// <summary>Auto Keyboard : pour l'instant un auto-clic. Choisis le délai entre chaque clic, le bouton et la touche qui lance et arrête.</summary>
public class AutoKeyboardModule : Module
{
    public override string Id => "auto"; public override string Title => "Auto Keyboard"; public override string Icon => "\uE765"; public override int Order => 90; public override Size Size => new(600, 250);
    static Settings S => Settings.Now; static readonly DispatcherTimer count = new() { Interval = TimeSpan.FromSeconds(1) }; static int left; static AutoKeyboardModule me;
    static string KeyName => S.Hotkeys.GetValueOrDefault("click", "");
    public override void Start()
    {
        me = this; count.Tick += (_, _) => { if (--left <= 0) { count.Stop(); Run(); } else Notify(); };
        Microsoft.Win32.SystemEvents.SessionSwitch += (_, e) => { if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) Application.Current?.Dispatcher.BeginInvoke(Halt); };
    }
    public override void Stop() => AutoClick.Stop();

    /// <summary>La touche : lance tout de suite, ou arrête.</summary>
    public static void Toggle() { if (me == null) return; if (AutoClick.On || count.IsEnabled) me.Halt(); else me.Run(); }
    void Run()
    {
        count.Stop(); AutoClick.Start(); Activities.Set(new("click", "\uE962", () => AutoClick.Count.ToString("N0", L.Culture) + " " + T("clics"), 55, Id, Colors.LimeGreen));
        App.Say(new Toast { Id = "click", Glyph = "\uE962", Title = T("Auto-clic lancé") + " · " + S.ClickMs + " ms" + (KeyName != "" ? " · " + KeyName + " " + T("pour arrêter") : ""), Small = true, Seconds = 2.5 }); Notify();
    }
    void Halt()
    {
        bool was = AutoClick.On; count.Stop(); AutoClick.Stop(); Activities.Clear("click"); if (was) App.Say(new Toast { Id = "click", Glyph = "\uE71A", Title = T("Auto-clic arrêté") + " · " + AutoClick.Count.ToString("N0", L.Culture) + " " + T("clics"), Small = true, Seconds = 2 }); Notify();
    }

    public override FrameworkElement Build() => Rebuild(View);
    static string Clicks(double n, string per) => n.ToString("0.#", L.Culture) + " " + T((n < 2 ? "clic par " : "clics par ") + per);
    static string Pace(int ms) => (ms >= 1000 ? (ms / 1000.0).ToString("0.###", L.Culture) + " s" : ms + " ms") + " · " + (ms <= 1000 ? Clicks(1000.0 / ms, "seconde") : Clicks(60000.0 / ms, "minute"));
    UIElement View()
    {
        bool on = AutoClick.On, wait = count.IsEnabled;
        // à gauche : lancer et arrêter
        var face = wait ? (UIElement)Ui.Text(left + "", 40, "OnAccent", true) : Ui.Icon(on ? "\uE71A" : "\uE768", 32, on || wait ? "OnAccent" : "Fg"); if (face is FrameworkElement ff) { ff.HorizontalAlignment = HorizontalAlignment.Center; ff.VerticalAlignment = VerticalAlignment.Center; }
        var big = new Border { Width = 104, Height = 104, CornerRadius = new(52), Child = face, HorizontalAlignment = HorizontalAlignment.Center }; big.SetResourceReference(Border.BackgroundProperty, on || wait ? "Accent" : "Tile");
        Ui.Click(big, () => { if (AutoClick.On || count.IsEnabled) { Halt(); return; } left = 3; count.Start(); Notify(); });
        var st = Ui.Text(T(on ? "En marche" : wait ? "Place ta souris..." : "Arrêté"), 13, "Fg", true); st.HorizontalAlignment = HorizontalAlignment.Center; var n = Ui.Dim("", 12); n.HorizontalAlignment = HorizontalAlignment.Center;
        if (on) Ui.Live(n, 250, () => n.Text = AutoClick.Count.ToString("N0", L.Culture) + " " + T("clics")); else n.Text = wait ? "" : T("Démarre après 3 s");
        var play = Ui.Stack(Orientation.Vertical, 7, big, st, n); play.Width = 140; play.VerticalAlignment = VerticalAlignment.Center;

        // à droite : les réglages
        var pace = Ui.Dim(Pace(S.ClickMs), 12); pace.VerticalAlignment = VerticalAlignment.Center; TextBox box = null; DispatcherTimer soon = null; int typed = 0;
        void Set(int ms) { S.ClickMs = ms; pace.Text = Pace(ms); Settings.Touch(false); }
        // en pleine frappe, « 1 » puis « 10 » puis « 1000 » : on attend la fin avant d'appliquer, sinon ça cliquerait très vite un instant
        void Commit() { soon?.Stop(); if (typed != 0) Set(typed); typed = 0; }
        box = Ui.Input("1000", S.ClickMs + "", _ => Commit(), v => { var d = new string(v.Where(char.IsDigit).ToArray()); soon?.Stop(); if (d == "" || !long.TryParse(d, out var x)) { typed = 0; return; } typed = (int)Math.Clamp(x, AutoClick.Min, AutoClick.Max); if (x < AutoClick.Min) pace.Text = T("Minimum") + " " + AutoClick.Min + " ms"; soon ??= Wait(Commit); soon.Start(); });
        box.Width = 100; box.FontSize = 16; box.TextAlignment = TextAlignment.Right; box.MaxLength = 8; box.LostKeyboardFocus += (_, _) => Commit(); box.PreviewMouseWheel += (_, e) => { e.Handled = true; int step = S.ClickMs >= 1000 ? 100 : S.ClickMs >= 100 ? 10 : 1; Set(Math.Clamp(S.ClickMs + Math.Sign(e.Delta) * step, AutoClick.Min, AutoClick.Max)); box.Text = S.ClickMs + ""; };
        var ms0 = Ui.Text("ms", 14, "Fg", true); ms0.VerticalAlignment = VerticalAlignment.Center;
        var chips = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var v in new[] { 10, 50, 100, 250, 500, 1000, 5000 }) { var vv = v; var c = Ui.Chip(v >= 1000 ? v / 1000 + " s" : v + "", S.ClickMs == v, () => { typed = 0; soon?.Stop(); Set(vv); Notify(); }); c.Margin = new(0, 0, 5, 0); chips.Children.Add(c); }
        var who = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var (id, t) in new[] { ("gauche", "Gauche"), ("droit", "Droit"), ("milieu", "Milieu") }) { var i = id; var c = Ui.Chip(T(t), S.ClickButton == i, () => { S.ClickButton = i; Settings.Touch(false); Notify(); }); c.Margin = new(0, 0, 5, 0); who.Children.Add(c); }
        var key = SettingsWindow.KeyBox("click"); key.Width = 130; FrameworkElement Lab(string t) { var l = Ui.Dim(T(t), 12); l.Width = 72; l.VerticalAlignment = VerticalAlignment.Center; return l; }
        var keys = Ui.Stack(Orientation.Horizontal, 8, Lab("Touche"), key, Ui.Dim(App.HotkeyFailed("click") ? T("Déjà prise par une autre appli") : T("lance et arrête"), 12)); foreach (FrameworkElement x in keys.Children) x.VerticalAlignment = VerticalAlignment.Center;
        var set = Ui.Stack(Orientation.Vertical, 11, Ui.Text(T("Délai entre chaque clic"), 14, "Fg", true), Ui.Stack(Orientation.Horizontal, 8, box, ms0, pace), chips, Ui.Stack(Orientation.Horizontal, 8, Lab("Bouton"), who), keys); set.VerticalAlignment = VerticalAlignment.Center;
        return Ui.Cols("auto,*", 22, play, set);
    }
    static DispatcherTimer Wait(Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; t.Tick += (_, _) => { t.Stop(); a(); }; return t; }
}

/// <summary>Le moteur : un fil qui dort entre deux clics grâce au minuteur précis de Windows. Il n'existe que pendant que l'auto-clic tourne.</summary>
public static class AutoClick
{
    public const int Min = 10, Max = 3_600_000; static Thread thread; static ManualResetEvent stop; static long n;
    public static bool On => thread != null; public static long Count => Interlocked.Read(ref n);
    /// <summary>Pour les tests : reçoit les clics à la place de Windows.</summary>
    public static Action<bool> Fake;
    public static void Start()
    {
        if (thread != null) return; Interlocked.Exchange(ref n, 0); var s = stop = new(false); thread = new Thread(() => { try { Loop(s); } catch (Exception e) { Log.Write("Auto-clic : " + e.Message); } }) { IsBackground = true, Name = "Auto-clic", Priority = ThreadPriority.AboveNormal }; thread.Start();
    }
    public static void Stop() { var t = thread; if (t == null) return; thread = null; stop.Set(); t.Join(300); }

    static void Loop(ManualResetEvent stop)
    {
        using var timer = new Precise(); var both = new WaitHandle[] { stop, timer }; bool Sleep(double ms) { if (ms <= 0) return !stop.WaitOne(0); timer.Set(ms); return WaitHandle.WaitAny(both) == 1; }
        var w = Stopwatch.StartNew(); double next = 0;
        while (true)
        {
            int ms = Math.Clamp(Settings.Now.ClickMs, Min, Max); var (down, up) = Settings.Now.ClickButton switch { "droit" => (8u, 16u), "milieu" => (32u, 64u), _ => (2u, 4u) };
            // jamais sur LegendPixel lui-même : on peut toujours cliquer sur Arrêter
            if (!Mine()) { bool sent = Send(down), go = Sleep(Math.Clamp(ms * .4, 1, 25)); Send(up); if (sent) Interlocked.Increment(ref n); if (!go) return; } // le bouton est toujours relâché avant de finir
            next += ms; double now = w.Elapsed.TotalMilliseconds; if (next < now) next = now; // un retard n'est pas rattrapé en rafale
            // un long délai est découpé, pour qu'un délai raccourci en cours de route s'applique vite
            while (next - w.Elapsed.TotalMilliseconds is var d && d > 0) { if (!Sleep(Math.Min(d, 500))) return; int m2 = Math.Clamp(Settings.Now.ClickMs, Min, Max); if (m2 != ms) { next += m2 - ms; ms = m2; } }
            if (stop.WaitOne(0)) return;
        }
    }
    static bool Mine() { if (Fake != null) return false; return Native.GetCursorPos(out var p) && Native.Pid(WindowFromPoint(((long)p.Y << 32) | (uint)p.X)) == Environment.ProcessId; }
    static readonly MOUSE[] one = new MOUSE[1];
    static bool Send(uint flags) { if (Fake != null) { Fake(flags is 2 or 8 or 32); return true; } one[0] = new MOUSE { flags = flags }; return SendInput(1, one, Marshal.SizeOf<MOUSE>()) == 1; }
    /// <summary>Un mouvement nul : vérifie que Windows accepte nos clics, sans rien bouger.</summary>
    public static bool Probe() => SendInput(1, new[] { new MOUSE { flags = 1 } }, Marshal.SizeOf<MOUSE>()) == 1;
    [StructLayout(LayoutKind.Sequential)] struct MOUSE { public uint type, pad; public int dx, dy; public uint data, flags, time; public UIntPtr extra; }
    [DllImport("user32")] static extern uint SendInput(uint n, MOUSE[] i, int cb);
    [DllImport("user32")] static extern IntPtr WindowFromPoint(long p);

    /// <summary>Minuteur Windows précis à la milliseconde près, sans faire tourner le processeur.</summary>
    class Precise : WaitHandle
    {
        [DllImport("kernel32")] static extern IntPtr CreateWaitableTimerExW(IntPtr a, IntPtr n, uint f, uint access); [DllImport("kernel32")] static extern bool SetWaitableTimer(SafeWaitHandle h, in long due, int period, IntPtr cb, IntPtr arg, bool resume);
        public Precise() { var h = CreateWaitableTimerExW(0, 0, 2, 0x1F0003); if (h == 0) h = CreateWaitableTimerExW(0, 0, 0, 0x1F0003); SafeWaitHandle = new(h, true); } // 2 = haute précision (Windows 10 1803 et après)
        public void Set(double ms) { long due = -(long)(ms * 10000); SetWaitableTimer(SafeWaitHandle, due, 0, 0, 0, false); }
    }
}
