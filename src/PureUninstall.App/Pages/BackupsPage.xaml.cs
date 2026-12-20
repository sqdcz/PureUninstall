using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using PureUninstall.App.Helpers;
using PureUninstall.App.Services;
using PureUninstall.Core.Services;

namespace PureUninstall.App.Pages;

public sealed partial class BackupsPage : UserControl
{
    public ObservableCollection<BackupManifest> Backups { get; } = new();

    public BackupsPage()
    {
        InitializeComponent();
        DataContext = this;
        Loaded += OnLoaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        Refresh();
    }

    private void Refresh()
    {
        Backups.Clear();
        foreach (var backup in BackupManager.ListBackups())
            Backups.Add(backup);
        StatusText.Text = Backups.Count == 0
            ? "暂无备份。可在设置里开启删除前自动备份。"
            : $"共 {Backups.Count} 个备份";
    }

    private async void OnRestoreClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: BackupManifest manifest }) return;
        int available = manifest.Items.Count(i => !i.BackupFailed && i.BackupPath != null);
        if (available == 0) { StatusText.Text = "这条记录没有可还原的文件或注册表快照。"; return; }
        var dialog = new WpfContentDialog
        {
            Title = "确认还原",
            Content = $"将还原「{manifest.AppName}」的 {available} 项备份（注册表重新导入 + 文件拷回原位置）。",
            PrimaryButtonText = "还原",
            CloseButtonText = "取消",
            DefaultButton = WpfDialogButton.Close,
        };
        if (await dialog.ShowAsync() != WpfDialogResult.Primary) return;
        StatusText.Text = "正在还原…";
        BackupsList.IsEnabled = false;
        var window = (MainWindow)Application.Current.MainWindow;
        window.SetOperationActive(true);
        try
        {
            var result = await BackupManager.RestoreAsync(manifest.Id);
            StatusText.Text = result.Failed == 0
                ? $"还原完成：{result.Restored} 项"
                : $"还原完成：{result.Restored} 项成功，{result.Failed} 项失败（{string.Join("; ", result.Errors.Take(3))}）";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"还原失败: {ex.Message}";
        }
        finally
        {
            BackupsList.IsEnabled = true;
            window.SetOperationActive(false);
        }
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: BackupManifest manifest }) return;
        var dialog = new WpfContentDialog
        {
            Title = "确认删除备份",
            Content = $"将永久删除「{manifest.AppName}」的备份（{manifest.Items.Count} 项），删除后无法还原。",
            PrimaryButtonText = "删除",
            CloseButtonText = "取消",
            DefaultButton = WpfDialogButton.Close,
        };
        if (await dialog.ShowAsync() != WpfDialogResult.Primary) return;
        bool deleted = BackupManager.DeleteBackup(manifest.Id);
        Refresh();
        StatusText.Text = deleted
            ? $"已删除备份 {manifest.Id}"
            : "删除失败（可能被占用）";
    }
}
