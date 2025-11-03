using System.Windows;

namespace WaterReminder.App.Interop;

internal static class PrimaryMonitor
{
    public static Rect GetWorkingArea()
    {
        var screen = System.Windows.Forms.Screen.PrimaryScreen;
        if (screen is null)
        {
            return SystemParameters.WorkArea;
        }

        var area = screen.WorkingArea;
        return new Rect(area.Left, area.Top, area.Width, area.Height);
    }
}
