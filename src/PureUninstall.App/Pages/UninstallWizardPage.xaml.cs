using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using PureUninstall.App.Helpers;
using PureUninstall.App.Services;
using PureUninstall.Core.Models;
using PureUninstall.Core.Services;

namespace PureUninstall.App.Pages;

public sealed partial class UninstallWizardPage : UserControl
{
    public ObservableCollection<ResidualItem> Residuals { get; } = new();
    private readonly UninstallRequest _request;
    private readonly CancellationTokenSource _cts = new();
    private string? _backupId;

    public UninstallWizardPage(UninstallRequest request)
    {
        _request = request;
        InitializeComponent();
        ResidualList.ItemsSource = Residuals;
        Loaded += OnLoaded;
        Unloaded += (_, _) => _cts.Cancel();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        TitleText.Text = _request.ForceMode
            ? $"强制删除：{_request.App.DisplayName}"
            : $"卸载：{_request.App.DisplayName}";
        SubtitleText.Text = _request.ForceMode
            ? "跳过卸载程序，扫描后由你选择要清理的残留"
            : "先运行软件自带的卸载程序，完成后扫描残留";
        BackupHint.Text = AppState.Settings.BackupBeforeDelete
            ? "仅文件和注册表可从备份还原" : "当前已关闭备份，清理后无法还原";
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        var ct = _cts.Token;
        var window = (MainWindow)Application.Current.MainWindow;
        window.SetOperationActive(true);
        RunningPanel.Visibility = Visibility.Visible;
        try
        {
            if (!_request.ForceMode)
            {
                AppState.RequestAppsRefresh = true;
                var outcome = await Uninstaller.RunAsync(
                    _request.App, AppState.Settings.QuietUninstall, TimeSpan.FromHours(1), ct,
                    log: m => Dispatcher.BeginInvoke(() => RunningStatus.Text = m));
                ct.ThrowIfCancellationRequested();
                if (outcome.Cancelled) { GoBack(); return; }
                if (!outcome.Success)
                {
                    await new WpfContentDialog
                    {
                        Title = "卸载未正常完成",
                        Content = (outcome.Error ?? $"退出码 {outcome.ExitCode}") + "\n已停止清理，请先确认软件的安装状态。",
                        CloseButtonText = "返回"
                    }.ShowAsync();
                    GoBack();
                    return;
                }
            }
            RunningStatus.Text = "正在扫描残留…";
            var scanProgress = new Progress<string>(m => RunningStatus.Text = m);
            var residuals = await ResidualScanner.ScanAsync(
                _request.App, AppState.Settings.AggressiveScan, scanProgress, ct);
            ct.ThrowIfCancellationRequested();
            RunningPanel.Visibility = Visibility.Collapsed;
            ChecklistPanel.Visibility = Visibility.Visible;
            Residuals.Clear();
            foreach (var r in residuals) Residuals.Add(r);
            UpdateChecklistSummary();
            if (Residuals.Count == 0)
            {
                DoneSummary.Text = "没有发现残留，清理完成";
                DoneBackup.Text = "";
                OpenBackupDirButton.Visibility = Visibility.Collapsed;
                ChecklistPanel.Visibility = Visibility.Collapsed;
                DonePanel.Visibility = Visibility.Visible;
            }
        }
        catch (OperationCanceledException)
        {
            GoBack();
        }
        catch (Exception ex)
        {
            var dlg = new WpfContentDialog
            {
                Title = "出错了",
                Content = ex.Message,
                CloseButtonText = "返回",
            };
            await dlg.ShowAsync();
            GoBack();
        }
        finally
        {
            window.SetOperationActive(false);
        }
    }

    private void OnResidualChecked(object sender, RoutedEventArgs e) => UpdateChecklistSummary();

    private void UpdateChecklistSummary()
    {
        var selected = Residuals.Where(r => r.Selected).ToList();
        var bytes = selected.Where(r => r.SizeBytes > 0).Sum(r => r.SizeBytes);
        CleanButton.IsEnabled = selected.Count > 0;
        ChecklistSummary.Text = $"发现 {Residuals.Count} 项残留，已选 {selected.Count} 项"
            + (bytes > 0 ? $"（约 {AppEntry.FormatBytes(bytes)}）" : "");
    }

    private void OnSelectAllClick(object sender, RoutedEventArgs e)
    {
        foreach (var r in Residuals) r.Selected = true;
        ResidualList.Items.Refresh();
        UpdateChecklistSummary();
    }

    private void OnSelectNoneClick(object sender, RoutedEventArgs e)
    {
        foreach (var r in Residuals) r.Selected = false;
        ResidualList.Items.Refresh();
        UpdateChecklistSummary();
    }

    private async void OnCleanClick(object sender, RoutedEventArgs e)
    {
        var selected = Residuals.Where(r => r.Selected).ToList();
        ChecklistPanel.Visibility = Visibility.Collapsed;
        CleaningPanel.Visibility = Visibility.Visible;
        var window = (MainWindow)Application.Current.MainWindow;
        window.SetOperationActive(true);
        AppState.RequestAppsRefresh = true;
        try
        {
            if (selected.Count > 0 && AppState.Settings.BackupBeforeDelete)
            {
                CleaningStatus.Text = "备份中…";
                var manifest = await BackupManager.CreateForCleanupAsync(
                    _request.App, selected,
                    new Progress<string>(m => CleaningStatus.Text = m), _cts.Token);
                _backupId = manifest.Id;
            }
            if (selected.Count > 0)
            {
                CleaningStatus.Text = "清理中…";
                var result = await ResidualCleaner.DeleteAsync(
                    selected, new Progress<string>(m => CleaningStatus.Text = m), _cts.Token);
                DoneSummary.Text = result.Failed == 0
                    ? $"清理完成：删除 {result.Removed} 项残留"
                    : $"清理完成：删除 {result.Removed} 项，{result.Failed} 项失败";
            }
            else
            {
                DoneSummary.Text = "未选择任何残留，已跳过清理";
                DoneBackup.Text = "";
            }
            if (_backupId is not null)
                DoneBackup.Text = $"备份位置：{BackupManager.BackupRoot}\\{_backupId}";
            OpenBackupDirButton.Visibility = _backupId is null ? Visibility.Collapsed : Visibility.Visible;
        }
        catch (Exception ex)
        {
            DoneSummary.Text = "清理出错";
            DoneBackup.Text = ex.Message;
        }
        finally
        {
            window.SetOperationActive(false);
        }
        CleaningPanel.Visibility = Visibility.Collapsed;
        DonePanel.Visibility = Visibility.Visible;
    }

    private void OnSkipClick(object sender, RoutedEventArgs e)
    {
        ChecklistPanel.Visibility = Visibility.Collapsed;
        DoneSummary.Text = "已跳过残留清理";
        DoneBackup.Text = "";
        OpenBackupDirButton.Visibility = Visibility.Collapsed;
        DonePanel.Visibility = Visibility.Visible;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        _cts.Cancel();
    }

    private void OnDoneClick(object sender, RoutedEventArgs e)
    {
        AppState.RequestAppsRefresh = true;
        GoBack();
    }

    private void OnOpenBackupDirClick(object sender, RoutedEventArgs e)
    {
        if (_backupId is null) return;
        var dir = Path.Combine(BackupManager.BackupRoot, _backupId);
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
        }
        catch
        {
            // explorer missing - ignore
        }
    }

    private void GoBack()
    {
        ((MainWindow)Application.Current.MainWindow).FinishWizard(this);
    }
}
