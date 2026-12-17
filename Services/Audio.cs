using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Dsp;
using NAudio.Wave;
namespace LegendPixel;

/// <summary>Volume, micro, choix des haut-parleurs. Réagit aux notifications de Windows, sans vérifier en boucle.</summary>
public static class Audio
{
    static MMDeviceEnumerator en; static MMDevice outDev, inDev; static Notify client; static float lastVol = -1; static bool lastMute;
    public static event Action Changed;
    static void UiRun(Action a) => Application.Current?.Dispatcher.BeginInvoke(() => Log.Try(a, "Audio"));
    public static void Start()
    {
        en = new MMDeviceEnumerator(); client = new Notify(); en.RegisterEndpointNotificationCallback(client); Refresh(false);
    }
    static void Refresh(bool notify = true)
    {
        outDev = Default(DataFlow.Render); inDev = Default(DataFlow.Capture); Follow(); if (notify) Changed?.Invoke();
    }
    static MMDevice Default(DataFlow f) { try { return en.HasDefaultAudioEndpoint(f, Role.Multimedia) ? en.GetDefaultAudioEndpoint(f, Role.Multimedia) : null; } catch { return null; } }

    // ---- la vraie sortie
    // Avec VoiceMeeter ou Sonar, la sortie par défaut est une fausse carte son dont le volume ne change rien à ce qu'on entend.
    // On règle donc l'appareil physique dans lequel la table de mixage joue.
    static List<MMDevice> real = new(); static DateTime looked; static string realId;
    static readonly string[] fakes = { "Voicemeeter", "VB-Audio", "Sonar", "Wave Link", "Virtual", "CABLE", "VoiceMod" }, mixers = { "voicemeeter", "steelseriessonar", "wavelink", "audiorouter" };
    static bool Fake(MMDevice d) { try { var n = d.FriendlyName; return fakes.Any(f => n.Contains(f, StringComparison.OrdinalIgnoreCase)); } catch { return false; } }
    static bool Mixed(MMDevice d)
    {
        try { d.AudioSessionManager.RefreshSessions(); var s = d.AudioSessionManager.Sessions; for (int i = 0; i < s.Count; i++) { if (s[i].State != AudioSessionState.AudioSessionStateActive) continue; using var p = System.Diagnostics.Process.GetProcessById((int)s[i].GetProcessID); var n = p.ProcessName.ToLowerInvariant(); if (mixers.Any(n.StartsWith)) return true; } } catch { }
        return false;
    }
    static void Follow()
    {
        looked = DateTime.Now; var l = new List<MMDevice>(); if (outDev != null && Fake(outDev)) try { foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)) if (!Fake(d) && Mixed(d)) l.Add(d); } catch { }
        if (l.Count == 0 && outDev != null) l.Add(outDev); string id = string.Join("|", l.Select(d => d.ID)); if (id == realId && real.Count > 0) return;
        if (real.Count > 0) Log.Try(() => real[0].AudioEndpointVolume.OnVolumeNotification -= OnVol); real = l; realId = id; if (l.Count == 0) return; l[0].AudioEndpointVolume.OnVolumeNotification += OnVol; lastVol = Volume; lastMute = Muted;
    }
    /// <summary>La table de mixage a pu démarrer après nous : on revérifie de temps en temps, seulement quand on touche au son.</summary>
    static void Check() { if ((DateTime.Now - looked).TotalSeconds > 20) { var b = realId; Follow(); if (b != realId) Changed?.Invoke(); } }
    /// <summary>Le nom de l'appareil dont on règle vraiment le volume.</summary>
    public static string RealName { get { Check(); try { return real.Count > 0 ? real[0].FriendlyName : ""; } catch { return ""; } } }
    public static string Glyph => Muted || Volume < .005 ? "\uE74F" : Volume < .34 ? "\uE993" : Volume < .67 ? "\uE994" : "\uE995";
    static void Show() => App.Say(new Toast { Id = "vol", Glyph = Glyph, Level = Muted ? 0 : Volume, Seconds = 1.6, Set = v => { if (Muted && v > 0) Muted = false; Volume = (float)v; } });
    static void OnVol(AudioVolumeNotificationData d)
    {
        float v = d.MasterVolume; bool m = d.Muted; UiRun(() =>
        {
            if (Math.Abs(v - lastVol) < .004 && m == lastMute) return; lastVol = v; lastMute = m; Changed?.Invoke(); if (Settings.Now.VolumePopup) Show();
        });
    }
    /// <summary>Touches son du clavier : AD = muet, AE = moins, AF = plus.</summary>
    public static void Press(int key) { Check(); if (key == 0xAD) Muted = !Muted; else { float v = MathF.Round(Volume * 50) / 50; if (Muted && key == 0xAF) Muted = false; Volume = v + (key == 0xAF ? .02f : -.02f); } lastVol = Volume; lastMute = Muted; Changed?.Invoke(); Show(); }
    public static float Volume { get { try { return real.Count > 0 ? real[0].AudioEndpointVolume.MasterVolumeLevelScalar : 0; } catch { return 0; } } set { foreach (var d in real) Log.Try(() => d.AudioEndpointVolume.MasterVolumeLevelScalar = Math.Clamp(value, 0, 1), "volume"); } }
    public static bool Muted { get { try { return real.Count > 0 && real[0].AudioEndpointVolume.Mute; } catch { return false; } } set { foreach (var d in real) Log.Try(() => d.AudioEndpointVolume.Mute = value, "muet"); } }
    public static void Step(float d) { Check(); if (Muted && d > 0) Muted = false; Volume += d; }
    public static float MicVolume { get { try { return inDev?.AudioEndpointVolume.MasterVolumeLevelScalar ?? 0; } catch { return 0; } } set => Log.Try(() => inDev.AudioEndpointVolume.MasterVolumeLevelScalar = Math.Clamp(value, 0, 1), "micro"); }
    public static bool HasMic => inDev != null;
    public static bool MicMuted { get { try { return inDev?.AudioEndpointVolume.Mute ?? false; } catch { return false; } } }
    /// <summary>Coupe ou rouvre tous les micros du PC, donc dans toutes les applications à la fois.</summary>
    public static void ToggleMic()
    {
        bool mute = !MicMuted; bool any = false;
        foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active)) Log.Try(() =>
        {
            // les sorties virtuelles des tables de mixage ne sont pas de vrais micros
            var n = d.FriendlyName; if (d.ID != inDev?.ID && (n.Contains("Wave Link", StringComparison.OrdinalIgnoreCase) || n.Contains("Stereo Mix", StringComparison.OrdinalIgnoreCase) || n.Contains("Mixage", StringComparison.OrdinalIgnoreCase))) return;
            d.AudioEndpointVolume.Mute = mute; any = true;
        }, "micro");
        if (any) App.Say(new Toast { Id = "mic", Glyph = mute ? "" : "", Title = T(mute ? "Micro coupé partout" : "Micro ouvert"), Small = true, Seconds = 1.6 });
        Changed?.Invoke();
    }
    public static List<(string id, string name, bool current)> Devices(bool mic)
    {
        var cur = (mic ? inDev : outDev)?.ID; var l = new List<(string, string, bool)>(); try { foreach (var d in en.EnumerateAudioEndPoints(mic ? DataFlow.Capture : DataFlow.Render, DeviceState.Active)) l.Add((d.ID, d.FriendlyName, d.ID == cur)); } catch { } return l;
    }
    public static void SetDevice(string id) { var p = (IPolicyConfig)new PolicyConfig(); for (int r = 0; r < 3; r++) p.SetDefaultEndpoint(id, r); }
    /// <summary>Le volume de chaque application en train de jouer du son.</summary>
    public static List<(string name, string path, SimpleAudioVolume vol)> Apps()
    {
        var l = new List<(string n, string p, SimpleAudioVolume v, bool on)>(); void Look(MMDevice d)
        {
            try
            {
                d.AudioSessionManager.RefreshSessions(); var s = d.AudioSessionManager.Sessions; for (int i = 0; i < s.Count; i++) { var x = s[i]; if (x.State == AudioSessionState.AudioSessionStateExpired || x.IsSystemSoundsSession) continue; string n = "", path = ""; try { using var p = System.Diagnostics.Process.GetProcessById((int)x.GetProcessID); n = p.ProcessName; path = p.MainModule?.FileName; } catch { } if (n != "") l.Add((n, path, x.SimpleAudioVolume, x.State == AudioSessionState.AudioSessionStateActive)); }
            }
            catch { }
        }
        // les applis peuvent jouer sur une autre sortie que celle par défaut (SteelSeries Sonar, VoiceMeeter...)
        if (outDev != null) Look(outDev); try { foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)) if (d.ID != outDev?.ID) Look(d); } catch { }
        return l.GroupBy(a => a.n).Select(g => g.OrderByDescending(a => a.on).First()).OrderByDescending(a => a.on).Select(a => (a.n, a.p, a.v)).ToList();
    }
    /// <summary>Le volume de l'application qui joue la musique, et d'elle seule. Cherche aussi sur les autres sorties (VoiceMeeter, casque...).</summary>
    public static List<SimpleAudioVolume> Of(Track t)
    {
        var l = new List<SimpleAudioVolume>(); if (t == null) return l; string id = t.App.ToLowerInvariant(), name = t.AppName.ToLowerInvariant();
        void Look(MMDevice d)
        {
            try
            {
                d.AudioSessionManager.RefreshSessions(); var s = d.AudioSessionManager.Sessions; for (int i = 0; i < s.Count; i++) { var x = s[i]; if (x.IsSystemSoundsSession || x.State == AudioSessionState.AudioSessionStateExpired) continue; string n; try { using var p = System.Diagnostics.Process.GetProcessById((int)x.GetProcessID); n = p.ProcessName.ToLowerInvariant(); } catch { continue; } if (n == name || n.Length > 2 && id.Contains(n)) l.Add(x.SimpleAudioVolume); }
            }
            catch { }
        }
        if (outDev != null) Look(outDev); try { foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)) if (d.ID != outDev?.ID) Look(d); } catch { } return l;
    }
    /// <summary>La sortie sur laquelle joue cette application, ou null.</summary>
    public static MMDevice Plays(MMDeviceEnumerator e, Track t)
    {
        string id = t.App.ToLowerInvariant(), name = t.AppName.ToLowerInvariant(); MMDevice idle = null;
        foreach (var d in e.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)) try { var s = d.AudioSessionManager.Sessions; for (int i = 0; i < s.Count; i++) { var x = s[i]; if (x.IsSystemSoundsSession || x.State == AudioSessionState.AudioSessionStateExpired) continue; string n; using (var p = System.Diagnostics.Process.GetProcessById((int)x.GetProcessID)) n = p.ProcessName.ToLowerInvariant(); if (n != name && (n.Length <= 2 || !id.Contains(n))) continue; if (x.State == AudioSessionState.AudioSessionStateActive) return d; idle ??= d; } } catch { }
        return idle;
    }
    public static float MicLevel { get { try { return inDev.AudioMeterInformation.MasterPeakValue; } catch { return 0; } } }
    class Notify : IMMNotificationClient
    {
        public void OnDefaultDeviceChanged(DataFlow f, Role r, string id) { if (r == Role.Multimedia) UiRun(() => Refresh()); }
        public void OnDeviceStateChanged(string id, DeviceState s) => UiRun(() => Refresh());
        public void OnDeviceAdded(string id) { }
        public void OnDeviceRemoved(string id) { }
        public void OnPropertyValueChanged(string id, PropertyKey k) { }
    }
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfig { }
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig { void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void j(); [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role); }
}

/// <summary>
/// Quelle application est en appel. Windows ne tient plus toujours à jour sa note « micro utilisé par », alors on regarde les flux audio ouverts :
/// une appli qui écoute un micro, ou une appli d'appel qui joue du son en continu (en appel mais micro relâché).
/// </summary>
public static class CallWatch
{
    static MMDeviceEnumerator en; static List<MMDevice> mics, outs; static DateTime at; static readonly Dictionary<int, string> names = new(); static string last; static int seen;
    static readonly string[] calls = { "Discord", "DiscordCanary", "DiscordPTB", "ms-teams", "Teams", "Zoom", "Slack", "WhatsApp", "WhatsApp.Root", "Skype", "Telegram", "Signal", "Webex", "CiscoCollabHost", "Guilded", "ts3client_win64", "TeamSpeak", "mumble", "Viber", "Element", "Messenger", "LINE", "WeChat", "Weixin", "RingCentral", "Jitsi Meet", "PhoneExperienceHost" };
    // un navigateur qui tient le micro : Meet, Messenger, Discord web...
    static readonly string[] webs = { "chrome", "msedge", "firefox", "brave", "opera", "opera_gx", "vivaldi", "arc", "zen" };
    // tout le reste (jeux avec chat vocal comme Roblox, enregistreurs, tables de mixage) peut garder le micro ouvert sans être un appel
    static bool Is(string n) => calls.Contains(n, StringComparer.OrdinalIgnoreCase);
    static bool Web(string n) => webs.Contains(n, StringComparer.OrdinalIgnoreCase);
    static string Name(int pid) { if (names.TryGetValue(pid, out var n)) return n; try { using var p = System.Diagnostics.Process.GetProcessById(pid); n = p.ProcessName; } catch { n = ""; } if (names.Count > 60) names.Clear(); return names[pid] = n; }
    static IEnumerable<string> Active(List<MMDevice> l)
    {
        foreach (var d in l) { var r = new List<string>(); try { var m = d.AudioSessionManager; m.RefreshSessions(); var s = m.Sessions; for (int i = 0; i < s.Count; i++) { using var x = s[i]; if (x.State == AudioSessionState.AudioSessionStateActive) r.Add(Name((int)x.GetProcessID)); } } catch { at = default; } foreach (var n in r) yield return n; }
    }
    /// <summary>À appeler toutes les quelques secondes, hors du fil de l'interface.</summary>
    public static string Find(Func<string, bool> skip)
    {
        if ((DateTime.Now - at).TotalSeconds > 60) { names.Clear(); en ??= new(); foreach (var d in (mics ?? new()).Concat(outs ?? new())) d.Dispose(); mics = en.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active).ToList(); outs = en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).ToList(); at = DateTime.Now; }
        bool Good(string n) => (Is(n) || Web(n)) && !skip(n);
        var m = Active(mics).Where(Good).OrderByDescending(Is).FirstOrDefault(); if (m != null) { last = m; seen = 0; return m; }
        // micro relâché : le son d'une appli d'appel doit durer, pour ne pas confondre avec une notification
        var o = Active(outs).FirstOrDefault(n => Is(n) && Good(n)); if (o == null) { last = null; seen = 0; return null; } if (o == last) return o; if (++seen >= 4) return last = o; return null;
    }
}

/// <summary>
/// Niveaux sonores pour le visualiseur. N'écoute que lorsqu'un visualiseur est à l'écran, et de préférence la sortie où joue la musique,
/// pour que le jeu ou Discord ne fassent pas danser les barres à sa place.
/// </summary>
public static class AudioLevels
{
    const int N = 2048; static int users, gen; static WasapiLoopbackCapture cap; static readonly float[] ring = new float[N], spec = new float[N / 2]; static readonly Complex[] buf = new Complex[N]; static int at, since, rate = 48000; static float loud; static DateTime alive, tried; static readonly Dictionary<int, (float[] hi, DateTime at)> scale = new();
    public static float Peak => loud;
    public static void Use() { if (++users > 1) return; alive = DateTime.Now; Start(); }
    static void Start()
    {
        int g = ++gen; tried = DateTime.Now; var t = Media.Now; Task.Run(() => Log.Try(() =>
        {
            using var en = new MMDeviceEnumerator(); var d = t == null ? null : Audio.Plays(en, t); var c = d != null ? new WasapiLoopbackCapture(d) : new WasapiLoopbackCapture(); var f = c.WaveFormat; if (f.BitsPerSample != 32 || g != gen) { c.Dispose(); return; } int ch = f.Channels; rate = f.SampleRate;
            c.DataAvailable += (_, e) => { var s = MemoryMarshal.Cast<byte, float>(e.Buffer.AsSpan(0, e.BytesRecorded)); for (int i = 0; i + ch <= s.Length; i += ch) { ring[at] = (s[i] + (ch > 1 ? s[i + 1] : s[i])) * .5f; at = (at + 1) & (N - 1); if (++since >= N / 2) { since = 0; Step(); } } };
            var old = Interlocked.Exchange(ref cap, c); Drop(old); c.StartRecording(); if (users == 0 || g != gen) { if (Interlocked.CompareExchange(ref cap, null, c) == c) Drop(c); }
        }, "Visualiseur"));
    }
    static void Drop(WasapiLoopbackCapture c) { if (c != null) Log.Try(() => { c.StopRecording(); c.Dispose(); }); }
    static void Step()
    {
        float e = 0; for (int i = 0; i < N; i++) { float x = ring[(at + i) & (N - 1)]; e = Math.Max(e, Math.Abs(x)); buf[i].X = x * (float)FastFourierTransform.HannWindow(i, N); buf[i].Y = 0; }
        loud = e; if (e < 1e-5f) { Array.Clear(spec); return; } alive = DateTime.Now; FastFourierTransform.FFT(true, 11, buf); for (int k = 0; k < N / 2; k++) spec[k] = MathF.Sqrt(buf[k].X * buf[k].X + buf[k].Y * buf[k].Y);
    }
    public static void Release() { if (--users > 0) return; users = 0; gen++; var c = Interlocked.Exchange(ref cap, null); Array.Clear(spec); scale.Clear(); if (c != null) Task.Run(() => Drop(c)); }
    /// <summary>Remplit les barres de 0 à 1, des graves aux aigus. Chaque barre a sa propre échelle : toutes bougent, même sur un morceau très grave ou très bas.</summary>
    public static void Bands(float[] o)
    {
        int n = o.Length; var now = DateTime.Now; if ((now - alive).TotalSeconds > 4 && (now - tried).TotalSeconds > 8 && users > 0 && Media.Now?.Playing == true) Start(); // silence alors que ça joue : la musique a changé de sortie
        if (!scale.TryGetValue(n, out var s)) { s = (new float[n], now); Array.Fill(s.hi, -200); } float fall = (float)Math.Min(.2, (now - s.at).TotalSeconds) * 1.6f; scale[n] = (s.hi, now); bool quiet = loud < 1e-5f;
        for (int i = 0; i < n; i++)
        {
            double f0 = 45 * Math.Pow(200, (double)i / n), f1 = 45 * Math.Pow(200, (i + 1.0) / n); int a = Math.Max(1, (int)(f0 * N / rate)), b = Math.Max(a + 1, (int)(f1 * N / rate)); float m = 0; for (int k = a; k < b && k < N / 2; k++) m = Math.Max(m, spec[k]);
            float db = 20 * MathF.Log10(m + 1e-8f); s.hi[i] = Math.Max(Math.Max(s.hi[i] - fall, db), -105); o[i] = quiet ? 0 : MathF.Pow(Math.Clamp((db - s.hi[i] + 17) / 17, 0, 1), 1.6f);
        }
    }
}
