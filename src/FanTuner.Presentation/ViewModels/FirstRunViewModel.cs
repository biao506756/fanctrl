using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FanTuner.Application;
using FanTuner.Domain.Enums;
using FanTuner.Application.Runtime;
using FanTuner.Presentation.Services;
using System.Diagnostics;
using System.Windows;

namespace FanTuner.Presentation.ViewModels;

public sealed partial class FirstRunViewModel : ObservableObject
{
    private readonly AppSettingsService _settings;
    private readonly StartupRegistrationService _startup;

    public FirstRunViewModel(AppSettingsService settings, StartupRegistrationService startup)
    {
        _settings = settings;
        _startup = startup;
    }

    [ObservableProperty]
    private string _versionText = "0.2.0";

    [ObservableProperty]
    private string _adminStatusText = "检测中…";

    [ObservableProperty]
    private string _pawnIoStatusText = "检测中…";

    [ObservableProperty]
    private string _hardwareStatusText = "正在检测硬件…";

    [ObservableProperty]
    private string _fanSummaryText = string.Empty;

    [ObservableProperty]
    private string _configPathText = string.Empty;

    [ObservableProperty]
    private bool _isAdminOk;

    [ObservableProperty]
    private bool _isPawnIoOk;

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    private bool _startMinimized = true;

    public void Load(RuntimeEnvironmentStatus environment, ControlEngine engine, string versionText)
    {
        VersionText = versionText;
        ConfigPathText = environment.ConfigDirectory;

        IsAdminOk = environment.IsAdministrator;
        AdminStatusText = environment.AdminDisplay;

        IsPawnIoOk = environment.IsPawnIoInstalled;
        PawnIoStatusText = environment.PawnIoDisplay;

        var capability = engine.Capability;
        HardwareStatusText = capability?.Summary ?? "硬件能力未知，可在「视图 → 硬件诊断」中查看详情";

        var fanCount = engine.Zones.Sum(z => z.Fans.Count(f => f.IsControllable && !f.IsGpu));
        FanSummaryText = fanCount > 0
            ? $"已识别 {fanCount} 路可控风扇通道"
            : "暂未识别可控风扇 — 请确认 PawnIO、管理员权限与主板兼容性";

        if (capability?.MappingTier == HardwareMappingTier.Verified)
            FanSummaryText += " · 主板映射已验证";
        else if (capability?.MappingTier == HardwareMappingTier.Fallback)
            FanSummaryText += " · 使用 fallback 映射（未完全验证）";

        StartWithWindows = _settings.StartWithWindows;
        StartMinimized = _settings.StartMinimized;
    }

    [RelayCommand]
    private void OpenPawnIoDownload()
    {
        try
        {
            Process.Start(new ProcessStartInfo(RuntimeEnvironmentChecker.Check().PawnIoHelpUrl)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"无法打开浏览器：{ex.Message}",
                "FanTuner",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    public bool TryComplete()
    {
        if (!IsAdminOk)
        {
            System.Windows.MessageBox.Show(
                "FanTuner 需要管理员权限才能控制主板风扇。\n\n请右键程序图标，选择「以管理员身份运行」。",
                "需要管理员权限",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }

        _settings.StartWithWindows = StartWithWindows;
        _settings.StartMinimized = StartMinimized;
        _settings.HasCompletedFirstRun = true;
        _settings.FirstRunCompletedVersion = VersionText;

        if (StartWithWindows)
        {
            var ok = _startup.TrySync(true, StartupRegistrationService.GetExecutablePath(), StartMinimized);
            if (!ok)
            {
                System.Windows.MessageBox.Show(
                    "无法创建开机启动计划任务。\n\n请稍后在「设置」中重试，或以管理员身份运行安装程序。",
                    "计划任务",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                _settings.StartWithWindows = false;
                StartWithWindows = false;
            }
        }

        return true;
    }
}
