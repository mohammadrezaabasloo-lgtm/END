using System.Windows;
using WallcretePM.Data;
namespace WallcretePM;
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try { Database.Initialize(); }
        catch (Exception ex) { MessageBox.Show("خطا در راه‌اندازی پایگاه داده:\n" + ex.Message, "Wallcrete PM", MessageBoxButton.OK, MessageBoxImage.Error); Shutdown(); }
    }
}
