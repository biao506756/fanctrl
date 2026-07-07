using System.IO;
using FanTuner.Presentation.Services;
using System.Windows;
using Wpf.Ui.Controls;

namespace FanTuner.Presentation.Views;

public partial class AboutWindow : FluentWindow
{
    public AboutWindow(string version)
    {
        InitializeComponent();
        AppIconProvider.ApplyToWindow(this);
        VersionText.Text = $"版本 {version}";
        RuntimeText.Text = $".NET {Environment.Version}";
        var logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "FanTuner", "logs");
        LogPathText.Text = $"日志目录：{logPath}";
    }

    private void OnOkClick(object sender, RoutedEventArgs e) => Close();
}
