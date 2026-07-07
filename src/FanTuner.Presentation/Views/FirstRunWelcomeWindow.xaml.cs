using FanTuner.Application;
using FanTuner.Application.Runtime;
using FanTuner.Presentation.Services;
using FanTuner.Presentation.ViewModels;
using System.Windows;
using Wpf.Ui.Controls;

namespace FanTuner.Presentation.Views;

public partial class FirstRunWelcomeWindow : FluentWindow
{
    private readonly FirstRunViewModel _viewModel;
    private readonly AppSettingsService _settings;

    public FirstRunWelcomeWindow(
        FirstRunViewModel viewModel,
        AppSettingsService settings)
    {
        _viewModel = viewModel;
        _settings = settings;
        InitializeComponent();
        AppIconProvider.ApplyToWindow(this);
        DataContext = viewModel;
    }

    public void Initialize(RuntimeEnvironmentStatus environment, ControlEngine engine, string versionText)
        => _viewModel.Load(environment, engine, versionText);

    private async void OnContinueClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.TryComplete())
            return;

        await _settings.SaveAsync();
        DialogResult = true;
        Close();
    }

    private void OnExitClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
