namespace LegendPixel;

/// <summary>Le panneau ouvert par l'heure et la date : calendrier, agenda, rappels et notifications.</summary>
public class CalendarPanel : Border
{
    DateTime month = DateTime.Today, day = DateTime.Today; readonly ContentControl cal = new() { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    public CalendarPanel(Action close)
    {
        Width = 344; Padding = new(16); CornerRadius = new(18); BorderThickness = new(1); SetResourceReference(BackgroundProperty, "Menu"); SetResourceReference(BorderBrushProperty, "Line");
        var h = Ui.Text("", 30, "Fg", true); var d = Ui.Dim("", 13); Ui.Live(h, 1000, () => { var n = DateTime.Now; h.Text = n.ToString("T", L.Culture); var t = n.ToString("dddd d MMMM yyyy", L.Culture); d.Text = char.ToUpper(t[0]) + t[1..]; });
        var full = Ui.IconBtn("\uE8A7", () => { close(); App.Main.Open("calendar"); }, T("Ouvrir dans l'île"), 13, false, 30); full.VerticalAlignment = VerticalAlignment.Top; Draw();
        var bell = Ui.Cols("*,auto", 8, Ui.Text("Notifications", 13.5, "Fg", true), Ui.IconBtn("\uE713", () => { close(); Native.Key(0x5B, 0x4E); }, T("Notifications et concentration de Windows"), 12, false, 28)); var notes = Module.All.OfType<NotificationsModule>().First().Build(); notes.Height = 170;
        Child = Ui.Stack(Orientation.Vertical, 8, Ui.Cols("*,auto", 8, Ui.Stack(Orientation.Vertical, 0, h, d), full), Ui.Line(), cal, Ui.Line(), bell, notes);
    }
    void Draw()
    {
        var a = Ui.Scroll(CalendarModule.Agenda(day)); a.MaxHeight = 120; a.Margin = new(0, 8, 0, 0); cal.Content = Ui.Stack(Orientation.Vertical, 0, CalendarModule.Month(month, day, x => { day = x; if (x.Month != month.Month) month = x; Draw(); }, n => { month = month.AddMonths(n); Draw(); }), a);
    }
}
