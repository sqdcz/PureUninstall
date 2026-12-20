using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using PureUninstall.App.Pages;
using PureUninstall.App.Services;
using PureUninstall.Core.Services;

namespace PureUninstall.App;

public partial class MainWindow : Window
{
    private readonly AppsPage _apps;
    private bool _collapsed;

    public MainWindow()
    {
        InitializeComponent();
        ApplyTheme();
        AdminBanner.Visibility = AdminHelper.IsAdministrator() ? Visibility.Collapsed : Visibility.Visible;
        _apps = new AppsPage();
        AppState.QueueChanged += UpdateBatchBadge;
        SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
        Closed += (_, _) =>
        {
            SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
            AppState.QueueChanged -= UpdateBatchBadge;
        };
        UpdateBatchBadge();
        NavView.SelectedIndex = 0;
    }

    private void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (AppState.Settings.Theme == "Default")
            Dispatcher.InvokeAsync(ApplyTheme);
    }

    public void ApplyTheme()
    {
        bool dark = AppState.Settings.Theme switch
        {
            "Light" => false,
            "Dark" => true,
            _ => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                     "AppsUseLightTheme", 1) is 0
        };

        void Brush(string key, string light, string night)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? night : light));
            brush.Freeze();
            Application.Current.Resources[key] = brush;
        }

        Brush("Surface", "#FFFFFF", "#202020");
        Brush("Ink", "#1B1B1B", "#F7F7F7");
        Brush("Card", "#F6F7FA", "#2B2B2B");
        Brush("Field", "#FFFFFF", "#333333");
        Brush("Stroke", "#17000000", "#27FFFFFF");
        Brush("Hover", "#0C000000", "#18FFFFFF");
        Brush("Selection", "#E4F2FC", "#23455D");
        Brush("Accent", "#0067B3", "#65BCF5");
        Brush("OnAccent", "#FFFFFF", "#10212B");
        Brush("Shade", "#D9FFFFFF", "#DB202020");
    }

    private void OnTogglePane(object sender, RoutedEventArgs e)
    {
        _collapsed = !_collapsed;
        UpdatePane();
    }

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e) => UpdatePane();

    private void UpdatePane()
    {
        if (Sidebar is null) return;
        Sidebar.Width = _collapsed || ActualWidth < 990 ? 48 : Math.Clamp(ActualWidth - 858, 132, 320);
    }

    private void UpdateBatchBadge()
    {
        int count = AppState.BatchQueue.Count;
        BatchItem.Content = count == 0 ? "批量卸载" : $"批量卸载  ({count})";
    }

    private void OnNavSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        Host.Content = NavView.SelectedIndex switch
        {
            1 => new BatchPage(),
            2 => new BackupsPage(),
            3 => new TracePage(),
            4 => new PersistencePage(),
            5 => new GuardPage(),
            6 => new LogsPage(),
            7 => new SettingsPage(),
            _ => _apps
        };
    }

    internal async void OpenWizard(UninstallRequest request)
    {
        if (!request.ForceMode)
        {
            var confirm = new Helpers.WpfContentDialog
            {
                Title = "确认卸载",
                Content = $"即将卸载「{request.App.DisplayName}」。卸载完成后，可逐项选择需要清理的残留。",
                PrimaryButtonText = "卸载"
            };
            if (await confirm.ShowAsync() != Helpers.WpfDialogResult.Primary) return;
        }
        Host.Content = new UninstallWizardPage(request);
    }

    internal void FinishWizard(UninstallWizardPage wizard)
    {
        if (!ReferenceEquals(Host.Content, wizard)) return;
        Host.Content = _apps;
    }

    internal void SetOperationActive(bool active)
    {
        NavView.IsEnabled = !active;
        AdminBanner.IsEnabled = !active;
    }

    private void OnRestartAdmin(object sender, RoutedEventArgs e)
    {
        if (AdminHelper.RestartAsAdmin()) Application.Current.Shutdown();
    }
}
