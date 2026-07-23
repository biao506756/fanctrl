using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FanTuner.Application;
using FanTuner.Presentation.Models;
using FanTuner.Presentation.Services;
using FanTuner.Presentation.Views;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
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
        OverlayShowCpuClock = _settings.OverlayShowCpuClock;
        OverlayShowGpuTemp = _settings.OverlayShowGpuTemp;
        OverlayShowGpuPower = _settings.OverlayShowGpuPower;
        OverlayShowFanAverage = _settings.OverlayShowFanAverage;
        OverlayShowPump = _settings.OverlayShowPump;
        OverlayShowFanSummary = _settings.OverlayShowFanSummary;
        _suppressSave = false;
        _services.GetRequiredService<OverlayViewModel>().RefreshDisplayOptions();
    }

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    private bool _startMinimized;

    [ObservableProperty]
    private bool _overlayVisible;

    [ObservableProperty]
    private OverlayMode _overlayMode = OverlayMode.Compact;

    [ObservableProperty]
    private bool _overlayShowCpuClock = true;

    [ObservableProperty]
    private bool _overlayShowGpuTemp = true;

    [ObservableProperty]
    private bool _overlayShowGpuPower = true;

    [ObservableProperty]
    private bool _overlayShowFanAverage = true;

    [ObservableProperty]
    private bool _overlayShowPump = true;

    [ObservableProperty]
    private bool _overlayShowFanSummary = true;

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

    partial void OnOverlayShowCpuClockChanged(bool value) => PersistOverlayDisplay(nameof(OverlayShowCpuClock), value);
    partial void OnOverlayShowGpuTempChanged(bool value) => PersistOverlayDisplay(nameof(OverlayShowGpuTemp), value);
    partial void OnOverlayShowGpuPowerChanged(bool value) => PersistOverlayDisplay(nameof(OverlayShowGpuPower), value);
    partial void OnOverlayShowFanAverageChanged(bool value) => PersistOverlayDisplay(nameof(OverlayShowFanAverage), value);
    partial void OnOverlayShowPumpChanged(bool value) => PersistOverlayDisplay(nameof(OverlayShowPump), value);
    partial void OnOverlayShowFanSummaryChanged(bool value) => PersistOverlayDisplay(nameof(OverlayShowFanSummary), value);

    private void PersistOverlayDisplay(string property, bool value)
    {
        if (_suppressSave)
            return;

        switch (property)
        {
            case nameof(OverlayShowCpuClock): _settings.OverlayShowCpuClock = value; break;
            case nameof(OverlayShowGpuTemp): _settings.OverlayShowGpuTemp = value; break;
            case nameof(OverlayShowGpuPower): _settings.OverlayShowGpuPower = value; break;
            case nameof(OverlayShowFanAverage): _settings.OverlayShowFanAverage = value; break;
            case nameof(OverlayShowPump): _settings.OverlayShowPump = value; break;
            case nameof(OverlayShowFanSummary): _settings.OverlayShowFanSummary = value; break;
        }

        _services.GetRequiredService<OverlayViewModel>().RefreshDisplayOptions();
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
    private void ShowSystemInfo()
    {
        var window = _services.GetRequiredService<SystemInfoWindow>();
        window.Owner = _mainWindow;
        window.Show();
        window.Activate();
    }

    [RelayCommand]
    private void OptimizePerformance()
    {
        try
        {
            // Switch to High Performance power plan
            var psi = new ProcessStartInfo("powercfg", "/setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c")
            {
                UseShellExecute = true,
                Verb = "runas",         // requires admin
                WindowStyle = ProcessWindowStyle.Hidden
            };
            Process.Start(psi);

            // Apply aggressive fan preset for performance
            _profileManager.UpdateMode(Domain.Enums.ControlMode.Curve);
            _profileManager.UpdateGlobalCurve(FanTuner.Domain.Services.DefaultFanCurves.CreateAggressiveCurve());
            _profileManager.SyncGlobalControlToChannels();
            _ = _profileManager.PersistAsync();

            System.Windows.MessageBox.Show(
                "✅ 已切换到「高性能」电源计划\n✅ 已应用激进风扇曲线（50°C → 60%, 70°C → 100%）\n\n建议配合监控浮窗观察温度变化。",
                "性能优化",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"部分设置失败：{ex.Message}\n\n请以管理员身份运行 FanTuner 后重试。",
                "性能优化",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    private void Exit()
    {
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
