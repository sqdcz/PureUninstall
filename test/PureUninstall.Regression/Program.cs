using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PureUninstall.App;
using PureUninstall.App.Pages;
using PureUninstall.App.Services;
using PureUninstall.App.ViewModels;
using PureUninstall.Core.Models;
using PureUninstall.Core.Services;

internal static class Program
{
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
        Console.WriteLine($"PASS {label}");
    }

    [STAThread]
    private static void Main()
    {
        CheckEngine().GetAwaiter().GetResult();
        var app = new App();
        app.InitializeComponent();
        AppState.Settings = new AppSettings { Theme = "Light", AggressiveScan = true };
        var window = new MainWindow
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -20000, ShowActivated = false, ShowInTaskbar = false
        };
        // Pump WPF events without running the production App.OnStartup.
        window.Show();
        try
        {
            CheckPages(window);
        }
        finally
        {
            window.Close();
        }
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.InvokeAsync(() => frame.Continue = false, DispatcherPriority.ApplicationIdle);
        Dispatcher.PushFrame(frame);
    }

    private static void CheckPages(MainWindow window)
    {
        var nav = (ListBox)window.FindName("NavView");
        var host = (ContentControl)window.FindName("Host");
        var apps = (AppsPage)host.Content;
        var list = (ListView)apps.FindName("AppsList");
        var search = (TextBox)apps.FindName("SearchBox");
        var deadline = DateTime.UtcNow.AddMinutes(2);
        do { Thread.Sleep(50); Pump(); } while (list.Items.Count == 0 && DateTime.UtcNow < deadline);
        int total = list.Items.Count;
        Check(total > 0 && list.ItemContainerGenerator.ContainerFromIndex(0) is ListViewItem { ActualHeight: > 30 },
            "software list has realized rows");
        var first = (AppItemViewModel)list.Items[0];
        search.Text = Guid.NewGuid().ToString();
        Check(list.Items.Count == 0, "empty search result");
        search.Text = first.DisplayName;
        Check(list.Items.Contains(first), "search by name");
        search.Clear();
        Check(list.Items.Count == total, "clear search");
        var filter = (ComboBox)apps.FindName("FilterCombo");
        filter.SelectedIndex = 2;
        Check(list.Items.Cast<AppItemViewModel>().All(a => a.Entry.Kind == AppKind.Msi), "MSI filter");
        filter.SelectedIndex = 0;
        list.SelectedIndex = 0;
        Check(((Button)apps.FindName("DetailsButton")).IsEnabled, "selection enables details");
        AppState.AddToBatch([first.Entry, first.Entry]);
        Type[] pages = [typeof(AppsPage), typeof(BatchPage), typeof(BackupsPage), typeof(TracePage),
            typeof(PersistencePage), typeof(GuardPage), typeof(LogsPage), typeof(SettingsPage)];
        for (int i = 0; i < pages.Length; i++)
        {
            nav.SelectedIndex = i;
            Pump();
            Check(host.Content.GetType() == pages[i], pages[i].Name);
            if (host.Content is BatchPage batch)
                Check(((ListView)batch.FindName("QueueList")).Items.Count == 1, "queue binding and deduplication");
        }
        Check(AppState.Settings.AggressiveScan && AppState.Settings.BackupBeforeDelete, "opening pages preserves settings");
        AppState.Settings.Theme = "Dark";
        window.ApplyTheme();
        nav.SelectedIndex = 0;
        Pump();
        Check(((SolidColorBrush)list.Foreground).Color.R > 200 && list.Items.Count == total, "dark theme and cached list");
        var wizard = new UninstallWizardPage(new UninstallRequest(new AppEntry(), true));
        wizard.Residuals.Add(new ResidualItem { Path = "sample" });
        Check(((ListView)wizard.FindName("ResidualList")).Items.Count == 1, "wizard checklist binding without executing it");
    }

    private static async Task CheckEngine()
    {
        string id = Guid.NewGuid().ToString("N");
        var app = new AppEntry { DisplayName = "PureUninstallTest_" + id, Id = id };
        var result = await BatchUninstaller.RunAsync([app], new BatchOptions());
        Check(result.Single() is { Outcome.Success: false, RemovedCount: 0, BackupId: null }
            && result[0].Note?.Contains("跳过") == true, "missing uninstall command skips cleanup");

        var dir = Directory.CreateTempSubdirectory("PureUninstallRegression-");
        string path = Path.Combine(dir.FullName, "sample.txt");
        try
        {
            await File.WriteAllTextAsync(path, id);
            var item = new ResidualItem { Kind = ResidualKind.File, Path = path };
            var missing = new ResidualItem { Kind = ResidualKind.File, Path = path + ".missing", Selected = false };
            var a = await BackupManager.CreateForCleanupAsync(app, [item, missing]);
            var b = await BackupManager.CreateForCleanupAsync(app, [item]);
            Check(a.Id != b.Id && a.Items.Count == 1, "unique backups and unchecked file excluded");
            await File.WriteAllTextAsync(path, "changed");
            var restore = await BackupManager.RestoreAsync(a.Id);
            Check(restore.Restored == 1 && await File.ReadAllTextAsync(path) == id, "temporary file backup and restore");
            missing.Selected = true;
            bool stopped = false;
            try { await BackupManager.CreateForCleanupAsync(app, [item, missing]); }
            catch (IOException) { stopped = true; }
            Check(stopped && File.Exists(path), "incomplete backup blocks cleanup");
        }
        finally
        {
            foreach (var entry in BackupManager.ListBackups().Where(b => b.AppId == id && b.AppName == app.DisplayName))
                BackupManager.DeleteBackup(entry.Id);
            File.Delete(path);
            dir.Delete();
        }
    }
}
