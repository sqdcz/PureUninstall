using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PureUninstall.App.Helpers;

internal enum WpfDialogResult { None, Primary, Close }
internal enum WpfDialogButton { Primary, Close }

internal sealed class WpfContentDialog
{
    public string Title { get; set; } = "";
    public object? Content { get; set; }
    public string? PrimaryButtonText { get; set; }
    public string? CloseButtonText { get; set; }
    public WpfDialogButton DefaultButton { get; set; } = WpfDialogButton.Close;
    public object? XamlRoot { get; set; }

    public Task<WpfDialogResult> ShowAsync()
    {
        var win = new Window
        {
            Title = Title, Owner = Application.Current.MainWindow,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = 540, SizeToContent = SizeToContent.Height, MaxHeight = SystemParameters.WorkArea.Height - 60,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
            Style = Application.Current.TryFindResource("WindowStyle") as Style
        };
        var root = new DockPanel { Margin = new Thickness(24) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        if (PrimaryButtonText is not null)
        {
            var primary = new Button { Content = PrimaryButtonText, MinWidth = 92, Margin = new Thickness(0,0,8,0), IsDefault = DefaultButton == WpfDialogButton.Primary };
            primary.Style = Application.Current.TryFindResource("AccentButtonStyle") as Style;
            primary.Click += (_, _) => { win.DialogResult = true; };
            buttons.Children.Add(primary);
        }
        var close = new Button { Content = CloseButtonText ?? "关闭", MinWidth = 92, IsCancel = true, IsDefault = DefaultButton == WpfDialogButton.Close };
        close.Click += (_, _) => win.DialogResult = false;
        buttons.Children.Add(close);
        root.Children.Add(buttons);
        var body = Content as UIElement ?? new TextBlock { Text = Content?.ToString() ?? "", TextWrapping = TextWrapping.Wrap };
        root.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 520 });
        win.Content = root;
        bool? result = win.ShowDialog();
        return Task.FromResult(result == true ? WpfDialogResult.Primary : WpfDialogResult.Close);
    }
}
