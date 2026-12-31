using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace RightSideUp;

public partial class MainWindow
{
    private bool dark;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private void ThemeClick(object sender, RoutedEventArgs e) => ApplyTheme(!dark);

    private void ApplyTheme(bool useDark)
    {
        dark = useDark;
        void Set(string name, string light, string night)
        {
            var color = (Color)ColorConverter.ConvertFromString(dark ? night : light);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            Resources[name] = brush;
        }
        Set("Ink",       "#183330", "#ECF5F2");
        Set("Muted",     "#526963", "#AAC1BB");
        Set("Desk",      "#EAF0EE", "#151B1C");
        Set("Panel",     "#FCFDFC", "#202A2B");
        Set("Field",     "#EEF3F1", "#313F40");
        Set("Hover",     "#DAE9E4", "#364C4B");
        Set("Line",      "#D4DEDA", "#374647");
        Set("Accent",    "#10685F", "#80D9B7");
        Set("AccentInk", "#FFFFFF", "#123730");
        Set("Focus",     "#C87D34", "#F2BA77");
        ThemeButton.ToolTip = dark ? "Use light theme" : "Use dark theme";
        ThemeIcon.Data = Geometry.Parse(dark
            ? "M12.7 9 A3.7 3.7 0 1 1 5.3 9 A3.7 3.7 0 1 1 12.7 9 M9 1 V2.5 M9 15.5 V17 M1 9 H2.5 M15.5 9 H17 M3.4 3.4 L4.5 4.5 M13.5 13.5 L14.6 14.6 M14.6 3.4 L13.5 4.5 M4.5 13.5 L3.4 14.6"
            : "M15.8 10.5 A7 7 0 1 1 7.5 2.2 A6.2 6.2 0 0 0 15.8 10.5 Z");
        int enabled = dark ? 1 : 0;
        DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref enabled, sizeof(int));
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        const string settings = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        bool preferDark = false;
        try { preferDark = Registry.GetValue(settings, "AppsUseLightTheme", 1) is 0; }
        catch (System.Security.SecurityException) { }
        catch (UnauthorizedAccessException) { }
        ApplyTheme(preferDark);
    }
}
