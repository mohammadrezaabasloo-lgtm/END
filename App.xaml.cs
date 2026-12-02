using System.Windows;
using WallcretePM.Data;
namespace WallcretePM;
public partial class App : Application
{
 protected override void OnStartup(StartupEventArgs e)
 {
  base.OnStartup(e);
  ShutdownMode=ShutdownMode.OnExplicitShutdown;
  try { Database.Initialize(); var login=new LoginWindow(); if(login.ShowDialog()!=true || login.User is null){Shutdown();return;} var main=new MainWindow(login.User); MainWindow=main; ShutdownMode=ShutdownMode.OnMainWindowClose; main.Show(); }
  catch(Exception ex){MessageBox.Show("خطا در راه‌اندازی سامانه:\n"+ex.Message,"والکریت PM",MessageBoxButton.OK,MessageBoxImage.Error);Shutdown();}
 }
}
