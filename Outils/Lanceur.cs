// Le petit LegendPixel.exe à la racine du zip : il ouvre l'application rangée dans le dossier « app ».
using System; using System.Diagnostics; using System.IO; using System.Reflection; using System.Runtime.InteropServices;
[assembly: AssemblyTitle("LegendPixel")] [assembly: AssemblyProduct("LegendPixel")] [assembly: AssemblyVersion("1.1.0.0")]
static class Lanceur
{
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int MessageBox(IntPtr h, string t, string c, uint k);
    [STAThread] static void Main()
    {
        var f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app", "LegendPixel.exe");
        if (!File.Exists(f)) { MessageBox(IntPtr.Zero, "Extrais d'abord tout le zip, puis relance LegendPixel.exe.\n\nExtract the whole zip first, then run LegendPixel.exe again.", "LegendPixel", 0x30); return; }
        try { Process.Start(new ProcessStartInfo(f) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(f) }); } catch (Exception e) { MessageBox(IntPtr.Zero, e.Message, "LegendPixel", 0x10); }
    }
}
