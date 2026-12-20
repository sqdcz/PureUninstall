using System.Windows;
using PureUninstall.App.Services;
using PureUninstall.Core.Models;
using PureUninstall.Core.Services;

namespace PureUninstall.App;

public partial class App : Application
{
    public static new Window? MainWindow
    {
        get => Current.MainWindow;
        private set => Current.MainWindow = value;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            ReportError(args.Exception);
        };
        OperationLog.IsElevated = AdminHelper.IsAdministrator();
        OperationLog.Write(LogCategory.App, "程序启动", $"v{UpdateChecker.CurrentVersion}",
            LogResult.Info, $"会话 {OperationLog.SessionId}，管理员={(OperationLog.IsElevated ? "是" : "否")}");
        try
        {
            MainWindow = new MainWindow();
            MainWindow.Show();
        }
        catch (Exception ex)
        {
            ReportError(ex);
        }
    }

    private void ReportError(Exception ex)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PureUninstall");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "crash.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        MessageBox.Show($"程序发生错误，需要退出。\n{ex.GetBaseException().Message}",
            "纯净卸载", MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppState.Guard.Stop();
        base.OnExit(e);
    }
}
