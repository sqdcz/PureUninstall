using System.Windows.Input;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using PureUninstall.App.Helpers;
using PureUninstall.App.Services;
using PureUninstall.App.ViewModels;
using PureUninstall.Core.Models;
using PureUninstall.Core.Services;

namespace PureUninstall.App.Pages;

public sealed partial class AppsPage : UserControl
{
    private readonly List<AppItemViewModel> _all = new();
    private string _query = "";
    private string _filter = "全部类型";
    private string _sort = "按名称";
    private bool _loaded;

    public AppsPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (!_loaded || AppState.RequestAppsRefresh)
        {
            AppState.RequestAppsRefresh = false;
            _loaded = true;
            await LoadAsync();
        }
    }

    private async Task LoadAsync()
    {
        if (LoadingOverlay.Visibility == Visibility.Visible) return;
        AppsList.UnselectAll();
        AppsList.IsEnabled = false;
        LoadingOverlay.Visibility = Visibility.Visible;
        try
        {
            var win32 = await Task.Run(() => InstalledApps.EnumerateWin32());
            var uwp = await Task.Run(() => UwpApps.Enumerate());
            _all.Clear();
            _all.AddRange(win32.Concat(uwp).Select(a => new AppItemViewModel(a)));
            ApplyFilter();
            _ = LoadIconsAsync();
        }
        catch (Exception ex)
        {
            _loaded = false;
            SelectionText.Text = "读取失败，请重试";
            OperationLog.Write(LogCategory.App, "读取软件列表", "", LogResult.Failed, ex.Message);
        }
        finally
        {
            AppsList.IsEnabled = true;
            LoadingOverlay.Visibility = Visibility.Collapsed;
        }
    }

    private async Task LoadIconsAsync()
    {
        // 图标解析要读注册表/扫安装目录，必须并行 + 限流，否则一屏 150 个软件会卡很久
        using var gate = new SemaphoreSlim(8);
        var tasks = _all.Select(async vm =>
        {
            await gate.WaitAsync();
            try
            {
                // IconExtractor 内部已按 DisplayIcon → 卸载程序 → 安装目录主程序 → UWP 清单 logo 逐级回退
                var png = await Task.Run(() => IconExtractor.GetIconFile(vm.Entry, 32));
                if (png is null) return;
                var icon = new BitmapImage();
                icon.BeginInit();
                icon.CacheOption = BitmapCacheOption.OnLoad;
                icon.UriSource = new Uri(png);
                icon.DecodePixelWidth = 48;
                icon.EndInit();
                vm.IconImage = icon;
            }
            catch (Exception) { /* A broken icon must not interrupt the list. */ }
            finally
            {
                gate.Release();
            }
        });
        await Task.WhenAll(tasks);
    }

    private void ApplyFilter()
    {
        if (SelectionText is null) return;
        IEnumerable<AppItemViewModel> q = _all;
        if (!string.IsNullOrWhiteSpace(_query))
            q = q.Where(v => v.DisplayName.Contains(_query, StringComparison.OrdinalIgnoreCase)
                          || (v.Entry.Publisher?.Contains(_query, StringComparison.OrdinalIgnoreCase) ?? false));
        if (_filter == "传统安装") q = q.Where(v => v.Entry.Kind == AppKind.Win32);
        else if (_filter == "MSI 安装") q = q.Where(v => v.Entry.Kind == AppKind.Msi);
        else if (_filter == "应用商店") q = q.Where(v => v.Entry.Kind == AppKind.Uwp);
        q = _sort switch
        {
            "按大小" => q.OrderByDescending(v => v.Entry.EstimatedSizeKb),
            "按安装日期" => q.OrderByDescending(v => v.Entry.InstallDate ?? DateTimeOffset.MinValue),
            _ => q.OrderBy(v => v.DisplayName, StringComparer.OrdinalIgnoreCase),
        };
        AppsList.ItemsSource = q.ToList();
        UpdateCount();
    }

    private void UpdateCount()
    {
        int count = AppsList.SelectedItems.Count;
        SelectionText.Text = count > 0 ? $"已选 {count} 个"
            : AppsList.Items.Count == _all.Count ? $"共 {_all.Count} 个软件"
            : $"显示 {AppsList.Items.Count} / {_all.Count} 个软件";
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        _query = SearchBox.Text ?? "";
        ApplyFilter();
    }

    private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (FilterCombo.SelectedItem is ComboBoxItem item) _filter = item.Content as string ?? "全部类型";
        ApplyFilter();
    }

    private void OnSortChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SortCombo.SelectedItem is ComboBoxItem item) _sort = item.Content as string ?? "按名称";
        ApplyFilter();
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        await LoadAsync();
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var count = AppsList.SelectedItems.Count;
        UninstallButton.IsEnabled = count == 1;
        BatchAddButton.IsEnabled = count >= 1;
        ForceDeleteButton.IsEnabled = count == 1;
        DetailsButton.IsEnabled = count == 1;
        UpdateCount();
    }

    private List<AppEntry> SelectedEntries() =>
        AppsList.SelectedItems.OfType<AppItemViewModel>().Select(v => v.Entry).ToList();

    private void OnOpenWizard(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.OriginalSource is DependencyObject source
            && ItemsControl.ContainerFromElement(AppsList, source) is ListViewItem)
            OpenWizard(false);
    }

    private void OnUninstallClick(object sender, RoutedEventArgs e) => OpenWizard(false);

    private void OnForceDeleteClick(object sender, RoutedEventArgs e) => OpenWizard(true);

    private void OpenWizard(bool force)
    {
        if (AppsList.SelectedItems.Count != 1 || AppsList.SelectedItem is not AppItemViewModel item) return;
        ((MainWindow)Application.Current.MainWindow).OpenWizard(new UninstallRequest(item.Entry, force));
    }

    private void OnAddToBatchClick(object sender, RoutedEventArgs e)
    {
        AppState.AddToBatch(SelectedEntries());
        SelectionText.Text = $"已加入 {AppState.BatchQueue.Count} 个到批量队列";
    }

    private async void OnDetailsClick(object sender, RoutedEventArgs e)
    {
        var entry = SelectedEntries().FirstOrDefault();
        if (entry is null) return;
        var panel = new StackPanel();
        void Row(string label, string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 8, 0, 2), Opacity = 0.6, FontSize = 12 });
            panel.Children.Add(new TextBox { Text = value, IsReadOnly = true, TextWrapping = TextWrapping.Wrap });
        }
        Row("类型", entry.KindText);
        Row("版本", entry.DisplayVersion);
        Row("厂商", entry.Publisher);
        Row("大小", entry.SizeText);
        Row("安装日期", entry.InstallDate?.ToString("yyyy-MM-dd"));
        Row("安装位置", entry.InstallLocation);
        Row("卸载命令", entry.UninstallString);
        Row("安静卸载命令", entry.QuietUninstallString);
        Row("注册表位置", entry.RegistryKeyPath);
        var dialog = new WpfContentDialog
        {
            Title = entry.DisplayName,
            Content = panel,
            CloseButtonText = "关闭",
        };
        await dialog.ShowAsync();
    }
}
