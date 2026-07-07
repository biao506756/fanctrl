using FanTuner.Presentation.Services;
using FanTuner.Presentation.ViewModels;
using System.Windows;
using Wpf.Ui.Controls;

namespace FanTuner.Presentation;

public partial class MainWindow : FluentWindow
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        AppIconProvider.ApplyToWindow(this);
        DataContext = viewModel;
    }

    public void SetShell(ShellViewModel shell)
    {
        MainMenu.DataContext = shell;
    }

    private void ChannelCurveEditor_CurveChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.NotifyChannelCurveChanged();
    }

    private void GlobalCurveEditor_CurveChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.OnGlobalCurveChanged();
    }
}
