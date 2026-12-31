using System.Windows;

namespace RightSideUp;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var window = new MainWindow(e.Args.Length == 0 ? null : e.Args[0]);
        window.Show();
    }
}
