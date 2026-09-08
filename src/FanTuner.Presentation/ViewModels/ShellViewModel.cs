using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FanTuner.Application;
using FanTuner.Presentation.Models;
using FanTuner.Presentation.Services;
using FanTuner.Presentation.Views;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using System.Windows;

namespace FanTuner.Presentation.ViewModels;

public partial class ShellViewModel : ObservableObject
{
    private readonly AppSettingsService _settings;
    private readonly ProfileManager _profileManager;
    private readonly StartupRegistrationService _startup;
    private readonly OverlayWindowService _overlay;
    private readonly MainWindow _mainWindow;
    private readonly IServiceProvider _services;
    private bool _suppressSave;

    public ShellViewModel(
        AppSettingsService settings,
        ProfileManager profileManager,
        StartupRegistrationService startup,
        OverlayWindowService overlay,
        MainWindow mainWindow,
        IServiceProvider services)
    {
        _settings = settings;
        _profileManager = profileManager;
        _startup = startup;
        _overlay = overlay;
        _mainWindow = mainWindow;
        _services = services;
    }

    public void LoadFromSettings()
    {
        _suppressSave = true;
        StartWithWindows = _settings.StartWithWindows;
        StartMinimized = _settings.StartMinimized;
        OverlayVisible = _settings.OverlayVisible;
        OverlayMode = _settings.OverlayMode;
        _suppressSave = false;
    }

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    private bool _startMinimized;

    [ObservableProperty]
    private bool _overlayVisible;

    [ObservableProperty]
    private OverlayMode _overlayMode = OverlayMode.Compact;

    public string VersionText { get; } = GetVersionText();

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_suppressSave)
            return;

        _settings.StartWithWindows = value;
        var ok = _startup.TrySync(value, StartupRegistrationService.GetExecutablePath(), StartMinimized);
        if (!ok && value)
        {
            _suppressSave = true;
            StartWithWindows = false;
            _settings.StartWithWindows = false;
            _suppressSave = false;
            System.Windows.MessageBox.Show(
                "无法创建开机启动计划任务。\n\n请以管理员身份运行 FanTuner 后重试。",
                "计划任务",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        _ = _settings.SaveAsync();
    }

    partial void OnStartMinimizedChanged(bool value)
    {
        if (_suppressSave)
            return;

        _settings.StartMinimized = value;
        if (StartWithWindows)
            _startup.TrySync(true, StartupRegistrationService.GetExecutablePath(), value);

        _ = _settings.SaveAsync();
    }

    partial void OnOverlayVisibleChanged(bool value)
    {
        if (_suppressSave)
            return;

        if (value)
            _overlay.Show();
        else
            _overlay.Hide();

        _settings.OverlayVisible = value;
        _ = _settings.SaveAsync();
    }

    partial void OnOverlayModeChanged(OverlayMode value)
    {
        if (_suppressSave)
            return;

        _settings.OverlayMode = value;
        _overlay.SetMode(value);
        _ = _settings.SaveAsync();
    }

    [RelayCommand]
    private void MinimizeToTray()
    {
        _mainWindow.Hide();
        _mainWindow.WindowState = WindowState.Minimized;
    }

    [RelayCommand]
    private void ShowDiagnostics()
    {
        var window = _services.GetRequiredService<HardwareDiagnosticsWindow>();
        window.Owner = _mainWindow;
        window.Show();
        window.Activate();
    }

    [RelayCommand]
    private void Exit()
    {
        if (System.Windows.Application.Current is App app)
            app.RequestShutdown();
        else
            System.Windows.Application.Current.Shutdown();
    }

    [RelayCommand]
    private void ShowAbout()
    {
        var about = new AboutWindow(VersionText)
        {
            Owner = _mainWindow
        };
        about.ShowDialog();
    }

    [RelayCommand]
    private void SetOverlayModeCompact() => OverlayMode = OverlayMode.Compact;

    [RelayCommand]
    private void SetOverlayModePanel() => OverlayMode = OverlayMode.Panel;

    public void SyncOverlayVisible(bool visible)
    {
        _suppressSave = true;
        OverlayVisible = visible;
        _settings.OverlayVisible = visible;
        _suppressSave = false;
    }

    public async Task PersistOnExitAsync()
    {
        _overlay.SaveState();
        await _profileManager.PersistAsync();
        await _settings.SaveAsync();
    }

    private static string GetVersionText()
    {
        var asm = Assembly.GetExecutingAssembly();
        var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var version = asm.GetName().Version;
        return info ?? version?.ToString() ?? "0.2.0";
    }
}
