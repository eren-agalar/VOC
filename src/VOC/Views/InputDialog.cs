using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace VOC.Views;

/// <summary>Tek satırlık metin isteyen basit modal pencere.</summary>
public static class InputDialog
{
    public static string? Show(string title, string prompt, string initial = "", string placeholder = "")
    {
        var win = new Wpf.Ui.Controls.FluentWindow
        {
            Title = title,
            Width = 520,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Application.Current.MainWindow,
            ExtendsContentIntoTitleBar = true,
            WindowBackdropType = Wpf.Ui.Controls.WindowBackdropType.Mica,
            ShowInTaskbar = false,
        };
        var box = new Wpf.Ui.Controls.TextBox { Text = initial, PlaceholderText = placeholder, Margin = new Thickness(0, 8, 0, 16) };
        var ok = new Wpf.Ui.Controls.Button { Content = "Tamam", Appearance = Wpf.Ui.Controls.ControlAppearance.Primary, IsDefault = true, MinWidth = 96 };
        var cancel = new Wpf.Ui.Controls.Button { Content = "Vazgeç", IsCancel = true, MinWidth = 96, Margin = new Thickness(8, 0, 0, 0) };
        string? result = null;
        ok.Click += (_, _) => { result = box.Text.Trim(); win.DialogResult = true; };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var panel = new StackPanel { Margin = new Thickness(24, 12, 24, 24) };
        panel.Children.Add(new Wpf.Ui.Controls.TitleBar { Title = title, ShowMaximize = false, ShowMinimize = false, Margin = new Thickness(-24, -12, -24, 8) });
        panel.Children.Add(new Wpf.Ui.Controls.TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(box);
        panel.Children.Add(buttons);
        win.Content = panel;
        win.Loaded += (_, _) => { box.Focus(); box.SelectAll(); Keyboard.Focus(box); };
        return win.ShowDialog() == true && !string.IsNullOrWhiteSpace(result) ? result : null;
    }
}
