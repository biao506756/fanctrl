using FanTuner.Presentation.Models;
using FanTuner.Presentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System.Windows;

namespace FanTuner.Presentation.Services;

public sealed class OverlayWindowService : IDisposable
{
    private readonly OverlayViewModel _viewModel;
    private readonly AppSettingsService _settings;
    private readonly IServiceProvider _serviceProvider;
    private OverlayWindow? _window;

    public OverlayWindowService(
        OverlayViewModel viewModel,
        AppSettingsService settings,
        IServiceProvider serviceProvider)
    {
        _viewModel = viewModel;
        _settings = settings;
        _serviceProvider = serviceProvider;
    }

    public bool IsVisible => _window?.IsVisible == true;

    public void Show()
    {
        EnsureWindow();
        ApplySettings();
        _window!.Show();
        _settings.OverlayVisible = true;
    }

    public void Hide()
    {
        if (_window is null)
            return;

        SavePosition();
        _window.Hide();
        _settings.OverlayVisible = false;
    }

    public void Toggle()
    {
        if (IsVisible)
            Hide();
        else
            Show();
    }

    public void SetMode(OverlayMode mode)
    {
        _settings.OverlayMode = mode;
        _window?.ApplyMode(mode);
    }

    public void SetOpacity(double opacity)
    {
        _settings.OverlayOpacity = Math.Clamp(opacity, 0.7, 1.0);
        if (_window is not null)
            _window.Opacity = _settings.OverlayOpacity;
    }

    public void ApplySettings()
    {
        EnsureWindow();
        _window!.Left = _settings.OverlayLeft;
        _window!.Top = _settings.OverlayTop;
        _window.Opacity = _settings.OverlayOpacity;
        _window.ApplyMode(_settings.OverlayMode);
    }

    private void EnsureWindow()
    {
        if (_window is not null)
            return;

        _window = new OverlayWindow(_viewModel, _settings, this, _serviceProvider.GetRequiredService<ShellViewModel>());
        _window.Closed += (_, _) => { _settings.OverlayVisible = false; };
    }

    private void SavePosition()
    {
        if (_window is null)
            return;

        _settings.OverlayLeft = _window.Left;
        _settings.OverlayTop = _window.Top;
    }

    public void SaveState()
    {
        if (_window?.IsVisible == true)
            SavePosition();
    }

    public void Dispose()
    {
        SaveState();
        _window?.Close();
        _window = null;
    }
}
