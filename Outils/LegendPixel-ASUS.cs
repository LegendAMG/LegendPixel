// Mini-programme de LegendPixel : rend invisible la bulle ASUS (mode Silent / Performance / Turbo...), ou la remet.
// Windows interdit de toucher cette fenetre sans droits admin. Il fait sa retouche puis se ferme : rien ne reste ouvert, aucun fichier ASUS n'est modifie.
//   LegendPixel-ASUS.exe                cache la bulle (jusqu'au prochain demarrage du PC)
//   LegendPixel-ASUS.exe demarrage      pareil, mais attend d'abord que le programme ASUS soit lance (utilise par la tache Windows)
//   LegendPixel-ASUS.exe remettre       la remet comme avant
//   LegendPixel-ASUS.exe installer      permanent : se copie dans Program Files et cree la tache Windows "LegendPixel ASUS"
//   LegendPixel-ASUS.exe desinstaller   enleve la tache et la copie, et remet la bulle
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
[assembly: System.Reflection.AssemblyTitle("LegendPixel - cacher la bulle ASUS")]
static class P
{
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr Get(IntPtr h, int i);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW", SetLastError = true)] static extern IntPtr Set(IntPtr h, int i, IntPtr v);
    [DllImport("user32", SetLastError = true)] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint f);
    [DllImport("user32")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint f);
    const string Task = "LegendPixel ASUS";
    static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LegendPixel"); } }
    static string Exe { get { return Path.Combine(Dir, "LegendPixel-ASUS.exe"); } }
    static IntPtr Find() { return FindWindowEx(IntPtr.Zero, IntPtr.Zero, "CNewOsd", "ATKOSD2"); }
    static bool Hidden(IntPtr h) { uint k, f; byte a; return GetLayeredWindowAttributes(h, out k, out a, out f) && a == 0 && (f & 2) != 0; }

    // 0 = fait, 2 = bulle introuvable, 5 = refuse par Windows, 6 = tache non creee
    static int Main(string[] a)
    {
        switch (a.Length > 0 ? a[0] : "")
        {
            case "": return Hide();
            case "remettre": return Show();
            case "demarrage": return Wait();
            case "installer": return Install();
            case "desinstaller": Schtasks("/delete /f /tn \"" + Task + "\""); Show(); try { File.Delete(Exe); Directory.Delete(Dir); } catch { } return 0;
        }
        return 1;
    }
    // Enlever puis remettre ce style efface le dessin. Avec une opacite fixe de 0, les dessins suivants d'ASUS sont ignores.
    static void Reset(IntPtr h) { long s = Get(h, -20).ToInt64() | 0x80000; Set(h, -20, new IntPtr(s & ~0x80000L)); Set(h, -20, new IntPtr(s)); }
    static int Hide() { var h = Find(); if (h == IntPtr.Zero) return 2; if (Hidden(h)) return 0; Reset(h); return SetLayeredWindowAttributes(h, 0, 0, 2) ? 0 : 5; }
    static int Show() { var h = Find(); if (h == IntPtr.Zero) return 2; Reset(h); return Hidden(h) ? 5 : 0; }
    // Au demarrage, le programme ASUS arrive parfois apres nous : on l'attend 5 minutes au plus, puis on verifie encore 20 s qu'il n'a pas refait sa fenetre.
    static int Wait()
    {
        int r = 2; for (int i = 0; i < 300 && (r = Hide()) == 2; i++) Thread.Sleep(1000);
        for (int i = 0; i < 10 && r == 0; i++) { Thread.Sleep(2000); r = Hide(); if (r == 2) r = 0; }
        return r;
    }
    static int Install()
    {
        // Program Files : seul un administrateur peut y remplacer le fichier, donc personne d'autre ne peut detourner la tache.
        Directory.CreateDirectory(Dir); File.Copy(Process.GetCurrentProcess().MainModule.FileName, Exe, true);
        string sid = WindowsIdentity.GetCurrent().User.Value, xml = Path.Combine(Dir, "tache.xml");
        File.WriteAllText(xml, "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">"
            + "<RegistrationInfo><Description>Cache la bulle ASUS (mode du PC) : LegendPixel affiche la sienne. Se ferme tout seul.</Description></RegistrationInfo>"
            + "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + sid + "</UserId></LogonTrigger></Triggers>"
            + "<Principals><Principal id=\"Author\"><UserId>" + sid + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>"
            + "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT10M</ExecutionTimeLimit></Settings>"
            + "<Actions Context=\"Author\"><Exec><Command>\"" + Exe + "\"</Command><Arguments>demarrage</Arguments></Exec></Actions></Task>", Encoding.Unicode);
        bool ok = Schtasks("/create /f /tn \"" + Task + "\" /xml \"" + xml + "\""); File.Delete(xml); if (!ok) return 6;
        Show(); Thread.Sleep(300); return Schtasks("/run /tn \"" + Task + "\"") ? 0 : 6; // on remet la bulle, puis la tache la cache : ca prouve qu'elle marche
    }
    static bool Schtasks(string args) { using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args) { UseShellExecute = false, CreateNoWindow = true })) { p.WaitForExit(); return p.ExitCode == 0; } }
}