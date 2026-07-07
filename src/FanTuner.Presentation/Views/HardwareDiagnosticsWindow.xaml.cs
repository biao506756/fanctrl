using FanTuner.Presentation.Services;
using FanTuner.Presentation.ViewModels;
using System.Windows;
using Wpf.Ui.Controls;

namespace FanTuner.Presentation.Views;

public partial class HardwareDiagnosticsWindow : FluentWindow
{
    private readonly HardwareDiagnosticsViewModel _viewModel;

    public HardwareDiagnosticsWindow(HardwareDiagnosticsViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        AppIconProvider.ApplyToWindow(this);
        DataContext = viewModel;
        Loaded += (_, _) => _viewModel.RefreshCommand.Execute(null);
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
