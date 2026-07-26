using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FanTuner.Application;
using FanTuner.Application.Profiles;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;
using FanTuner.HAL.Abstractions;
using FanTuner.Presentation.Models;
using FanTuner.Presentation.Services;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;

namespace FanTuner.Presentation.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ControlEngine _controlEngine;
    private readonly ProfileManager _profileManager;

    public HistoryViewModel History { get; }

    [ObservableProperty]
    private string _statusText = "正在初始化硬件…";

    [ObservableProperty]
    private float _cpuTemperature;

    [ObservableProperty]
    private string _cpuTemperatureLabel = "CCD 平均";

    [ObservableProperty]
    private byte _manualDuty = 50;

    [ObservableProperty]
    private ControlModeOption? _selectedModeOption;

    [ObservableProperty]
    private float _averageFanSpeed;

    [ObservableProperty]
    private bool _hasValidFanSpeed;

    [ObservableProperty]
    private int _fanCount;

    [ObservableProperty]
    private string _cpuClockDisplay = "—";

    [ObservableProperty]
    private string _cpuLoadDisplay = "—";

    [ObservableProperty]
    private string _cpuPowerDisplay = "—";

    [ObservableProperty]
    private string _gpuPowerDisplay = "—";

    [ObservableProperty]
    private string _hardwareCapabilityText = "检测中…";

    [ObservableProperty]
    private string _safetyBannerText = string.Empty;

    [ObservableProperty]
    private bool _showSafetyBanner;

    [ObservableProperty]
    private FanChannelViewModel? _selectedChannel;

    [ObservableProperty]
    private string? _selectedProfileName;

    [ObservableProperty]
    private ProfilePresetOption? _selectedProfilePreset;

    [ObservableProperty]
    private FanCurve? _globalEditingCurve;

    public string AverageFanSpeedDisplay => HasValidFanSpeed ? $"{AverageFanSpeed:F0}" : "—";

    public ObservableCollection<FanChannelViewModel> Channels { get; } = [];
    public ObservableCollection<string> ProfileNames { get; } = [];

    public ObservableCollection<FanStatusViewModel> Fans { get; } = [];
    public ObservableCollection<SensorStatusViewModel> Sensors { get; } = [];
    public ObservableCollection<SensorGroupViewModel> SensorGroups { get; } = [];
    public ObservableCollection<MetricStatusViewModel> PerformanceMetrics { get; } = [];
    public ObservableCollection<float> TemperatureHistory { get; } = [];

    private const int MaxTemperatureHistory = 120;
    private bool _suppressPersist;
    public string CurveDescription { get; private set; } = DefaultFanCurves.DescribeCurve(DefaultFanCurves.CreateBalancedCurve());
    public IReadOnlyList<ControlModeOption> ControlModeOptions { get; } = ControlModeOption.All;
    public IReadOnlyList<DutyPreset> QuickDutyPresets { get; } = DutyPreset.All;
    public IReadOnlyList<ProfilePresetOption> ProfilePresetOptions { get; } = ProfilePresetOption.All;

    public MainViewModel(ControlEngine controlEngine, ProfileManager profileManager, HistoryViewModel history)
    {
        _controlEngine = controlEngine;
        _profileManager = profileManager;
        History = history;
        _selectedModeOption = ControlModeOption.All.First(o => o.Mode == ControlMode.Curve);
        _selectedProfilePreset = ProfilePresetOption.All.First(o => o.Kind == ProfilePresetKind.Balanced);
        _controlEngine.StateUpdated += OnStateUpdated;
        RefreshProfileNames();
        CurveDescription = DefaultFanCurves.DescribeCurve(_profileManager.GetActiveProfile().FanCurves.FirstOrDefault()
            ?? DefaultFanCurves.CreateBalancedCurve());
    }

    public async Task InitializeAsync()
    {
        try
        {
            ApplyProfileToUi();
            await _controlEngine.StartAsync();
        }
        catch (Exception)
        {
            // P0-1 最后兜底：任何初始化异常都不能冒泡到 async void 的 App.OnStartup 导致进程崩溃。
            // 进入只读监控模式并给出清晰提示。
            StatusText = "风扇控制不可用（监控模式）· 初始化异常";
            HardwareCapabilityText = "风扇控制不可用（监控模式）";
            return;
        }

        LoadChannelsFromProfile();
        HardwareCapabilityText = _controlEngine.Capability?.Summary ?? "硬件能力未知";
        FanCount = _controlEngine.Zones.Sum(z => z.Fans.Count);
        StatusText = _controlEngine.Capability is { CanWriteFanPwm: false }
            ? "风扇控制不可用（监控模式）· HAL 初始化失败"
            : FanCount > 0
                ? $"运行中 · 已识别 {FanCount} 路风扇"
                : "运行中 · 未检测到可控风扇，请确认已安装 PawnIO 并以管理员运行";
    }

    private void ApplyProfileToUi()
    {
        var profile = _profileManager.GetActiveProfile();
        _suppressPersist = true;
        ManualDuty = profile.ManualDuty;
        SelectedModeOption = ControlModeOption.All.FirstOrDefault(o => o.Mode == profile.Mode)
            ?? ControlModeOption.All.First(o => o.Mode == ControlMode.Curve);
        GlobalEditingCurve = ProfileJsonSerializer.CloneCurve(profile.FanCurves.FirstOrDefault()
            ?? DefaultFanCurves.CreateBalancedCurve());
        CurveDescription = DefaultFanCurves.DescribeCurve(GlobalEditingCurve);
        OnPropertyChanged(nameof(CurveDescription));
        SelectedProfileName = profile.Name;
        _suppressPersist = false;
    }

    private void RefreshProfileNames()
    {
        ProfileNames.Clear();
        foreach (var profile in _profileManager.Profiles.OrderBy(p => p.Name))
            ProfileNames.Add(profile.Name);
    }

    partial void OnSelectedProfileNameChanged(string? value)
    {
        if (_suppressPersist || string.IsNullOrWhiteSpace(value))
            return;

        if (value.Equals(_profileManager.GetActiveProfile().Name, StringComparison.OrdinalIgnoreCase))
            return;

        _ = SwitchProfileAsync(value);
    }

    partial void OnManualDutyChanged(byte value)
    {
        _profileManager.UpdateManualDuty(value);
        _profileManager.UpdateMode(ControlMode.Manual);
        if (!_suppressPersist)
            _ = _profileManager.PersistAsync();
    }

    partial void OnSelectedModeOptionChanged(ControlModeOption? value)
    {
        if (value is null)
            return;

        _profileManager.UpdateMode(value.Mode);
        if (!_suppressPersist)
            _ = _profileManager.PersistAsync();
    }

    [RelayCommand]
    private void SetQuickDuty(DutyPreset preset)
    {
        SelectedModeOption = ControlModeOption.All.First(o => o.Mode == ControlMode.Manual);
        ManualDuty = preset.Value;
    }

    [RelayCommand]
    private void Exit() => System.Windows.Application.Current.Shutdown();

    [RelayCommand]
    private async Task ApplySelectedChannelAsync()
    {
        if (SelectedChannel is null)
            return;

        var policy = _profileManager.GetChannelPolicy(SelectedChannel.ChannelId);
        if (policy is null)
            return;

        policy.Mode = SelectedChannel.Mode;
        policy.ManualDuty = SelectedChannel.ManualDuty;
        policy.TemperatureSource = SelectedChannel.TemperatureSource;
        policy.CustomSensorId = SelectedChannel.CustomSensorId?.Trim() ?? string.Empty;
        policy.MinimumDuty = SelectedChannel.MinimumDuty;

        if (SelectedChannel.Mode == ControlMode.Curve)
        {
            policy.Curve = SelectedChannel.BuildCurve();
            var validation = FanCurveValidator.Validate(
                policy.Curve,
                SelectedChannel.IsPump ? SelectedChannel.MinimumDuty : null);
            if (!validation.IsValid)
            {
                SelectedChannel.RefreshCurveValidation();
                System.Windows.MessageBox.Show(
                    string.Join(Environment.NewLine, validation.Errors),
                    "曲线无效",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }
        }

        _profileManager.UpdateChannelPolicy(policy);
        SelectedChannel.MarkClean();
        SelectedChannel.RefreshCurveValidation();
        UpdateGlobalCurveDescriptionFromChannels();
        await _profileManager.PersistAsync();
    }

    [RelayCommand]
    private void RevertSelectedChannel()
    {
        if (SelectedChannel is null)
            return;

        var policy = _profileManager.GetChannelPolicy(SelectedChannel.ChannelId);
        if (policy is null)
            return;

        ApplyPolicyToChannelViewModel(SelectedChannel, policy);
        SelectedChannel.MarkClean();
    }

    partial void OnSelectedChannelChanged(FanChannelViewModel? value)
    {
        if (value is null)
            return;

        var policy = _profileManager.GetChannelPolicy(value.ChannelId);
        if (policy is not null)
            ApplyPolicyToChannelViewModel(value, policy);
    }

    private void LoadChannelsFromProfile()
    {
        Channels.Clear();
        foreach (var policy in _profileManager.GetActiveProfile().ChannelPolicies
                     .OrderBy(p => p.Role)
                     .ThenBy(p => p.DisplayName))
        {
            var vm = new FanChannelViewModel
            {
                ChannelId = policy.ChannelId,
                Role = policy.Role,
                DisplayName = policy.DisplayName,
                Mode = policy.Mode,
                ManualDuty = policy.ManualDuty,
                TemperatureSource = policy.TemperatureSource,
                CustomSensorId = policy.CustomSensorId,
                MinimumDuty = policy.MinimumDuty
            };
            vm.LoadCurve(policy.Curve);
            vm.MarkClean();
            Channels.Add(vm);
        }

        SelectedChannel = Channels.FirstOrDefault();
    }

    private static void ApplyPolicyToChannelViewModel(FanChannelViewModel vm, FanChannelPolicy policy)
    {
        vm.DisplayName = policy.DisplayName;
        vm.Mode = policy.Mode;
        vm.ManualDuty = policy.ManualDuty;
        vm.TemperatureSource = policy.TemperatureSource;
        vm.CustomSensorId = policy.CustomSensorId;
        vm.MinimumDuty = policy.MinimumDuty;
        vm.LoadCurve(policy.Curve);
        vm.RefreshEditorBindings();
    }

    public void NotifyChannelCurveChanged()
    {
        SelectedChannel?.RefreshCurveValidation();
        SelectedChannel?.MarkDirty();
    }

    public void OnGlobalCurveChanged()
    {
        if (GlobalEditingCurve is null)
            return;

        CurveDescription = DefaultFanCurves.DescribeCurve(GlobalEditingCurve);
        OnPropertyChanged(nameof(CurveDescription));
    }

    [RelayCommand]
    private async Task ApplyGlobalCurveAsync()
    {
        if (GlobalEditingCurve is null)
            return;

        var validation = FanCurveValidator.Validate(GlobalEditingCurve);
        if (!validation.IsValid)
        {
            System.Windows.MessageBox.Show(
                string.Join(Environment.NewLine, validation.Errors),
                "曲线无效",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        _profileManager.UpdateGlobalCurve(ProfileJsonSerializer.CloneCurve(GlobalEditingCurve));
        _profileManager.SyncGlobalControlToChannels();
        CurveDescription = DefaultFanCurves.DescribeCurve(GlobalEditingCurve);
        OnPropertyChanged(nameof(CurveDescription));
        ReloadChannelsFromActiveProfile();
        await _profileManager.PersistAsync();
    }

    [RelayCommand]
    private void RevertGlobalCurve()
    {
        var profile = _profileManager.GetActiveProfile();
        GlobalEditingCurve = ProfileJsonSerializer.CloneCurve(profile.FanCurves.FirstOrDefault()
            ?? DefaultFanCurves.CreateBalancedCurve());
        CurveDescription = DefaultFanCurves.DescribeCurve(GlobalEditingCurve);
        OnPropertyChanged(nameof(CurveDescription));
    }

    [RelayCommand]
    private async Task CreateProfileAsync()
    {
        var preset = SelectedProfilePreset?.Kind ?? ProfilePresetKind.Balanced;
        var baseName = ProfilePresets.GetDisplayName(preset);
        var name = _profileManager.EnsureUniqueName(baseName);
        if (!_profileManager.TryCreateProfile(name, preset, out var error))
        {
            System.Windows.MessageBox.Show(error, "无法新建 Profile", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        RefreshProfileNames();
        _suppressPersist = true;
        SelectedProfileName = name;
        _suppressPersist = false;
        await SwitchProfileAsync(name);
    }

    [RelayCommand]
    private async Task DuplicateProfileAsync()
    {
        var source = _profileManager.GetActiveProfile().Name;
        var name = _profileManager.EnsureUniqueName($"{source} 副本");
        if (!_profileManager.TryDuplicateProfile(source, name, out var error))
        {
            System.Windows.MessageBox.Show(error, "无法复制 Profile", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        RefreshProfileNames();
        _suppressPersist = true;
        SelectedProfileName = name;
        _suppressPersist = false;
        await SwitchProfileAsync(name);
    }

    [RelayCommand]
    private async Task DeleteProfileAsync()
    {
        var name = SelectedProfileName ?? _profileManager.GetActiveProfile().Name;
        if (!_profileManager.TryRemoveProfile(name, out var error))
        {
            System.Windows.MessageBox.Show(error, "无法删除 Profile", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        RefreshProfileNames();
        _suppressPersist = true;
        SelectedProfileName = _profileManager.GetActiveProfile().Name;
        _suppressPersist = false;
        ApplyProfileToUi();
        ReloadChannelsFromActiveProfile();
        await _profileManager.PersistAsync();
    }

    [RelayCommand]
    private void ExportProfile()
    {
        var name = SelectedProfileName ?? _profileManager.GetActiveProfile().Name;
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "导出 Profile",
            Filter = "FanTuner Profile (*.json)|*.json",
            FileName = $"{name}.json"
        };

        if (dialog.ShowDialog() != true)
            return;

        File.WriteAllText(dialog.FileName, _profileManager.ExportProfile(name));
    }

    [RelayCommand]
    private async Task ImportProfileAsync()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "导入 Profile",
            Filter = "FanTuner Profile (*.json)|*.json"
        };

        if (dialog.ShowDialog() != true)
            return;

        var json = await File.ReadAllTextAsync(dialog.FileName);
        if (!_profileManager.TryImportProfile(json, out var error))
        {
            System.Windows.MessageBox.Show(error, "导入失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        RefreshProfileNames();
        var imported = _profileManager.Profiles[^1].Name;
        _suppressPersist = true;
        SelectedProfileName = imported;
        _suppressPersist = false;
        await SwitchProfileAsync(imported);
    }

    private async Task SwitchProfileAsync(string name)
    {
        if (!await _profileManager.TrySwitchActiveProfileAsync(name))
            return;

        ApplyProfileToUi();
        ReloadChannelsFromActiveProfile();
    }

    private void ReloadChannelsFromActiveProfile()
    {
        LoadChannelsFromProfile();
        _controlEngine.EnsureChannelPoliciesFromActiveProfile();
    }

    private void UpdateGlobalCurveDescriptionFromChannels()
    {
        var cpuPolicy = _profileManager.GetActiveProfile().ChannelPolicies
            .FirstOrDefault(p => p.Role is FanRole.Cpu or FanRole.CpuSecondary);
        var curve = cpuPolicy?.Curve ?? _profileManager.GetActiveProfile().FanCurves.FirstOrDefault();
        if (curve is null)
            return;

        CurveDescription = DefaultFanCurves.DescribeCurve(curve);
        OnPropertyChanged(nameof(CurveDescription));
    }

    private void OnStateUpdated(object? sender, ControlEngineState state)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var cpuReading = CpuTemperatureSelector.SelectDetailed(state.Sensors);
            CpuTemperature = cpuReading.Value;
            CpuTemperatureLabel = cpuReading.SourceLabel;
            AppendTemperatureHistory(CpuTemperature);

            Fans.Clear();
            foreach (var zone in state.Zones)
            {
                foreach (var fan in zone.Fans)
                {
                    Fans.Add(new FanStatusViewModel
                    {
                        Name = string.IsNullOrWhiteSpace(fan.DisplayName) ? fan.Name : fan.DisplayName,
                        SpeedRpm = fan.CurrentSpeed,
                        DutyPercent = fan.CurrentDuty,
                        IsGpu = fan.IsGpu,
                        IsPump = fan.IsPump,
                        TachQuality = fan.TachQuality
                    });
                }
            }

            FanCount = Fans.Count;
            var validSpeeds = Fans.Where(f => f.IsSpeedValid && !f.IsPump).Select(f => f.SpeedRpm).ToList();
            AverageFanSpeed = validSpeeds.Count > 0 ? validSpeeds.Average() : 0;
            HasValidFanSpeed = validSpeeds.Count > 0;
            OnPropertyChanged(nameof(AverageFanSpeedDisplay));

            var baseStatus = FanCount > 0
                ? $"运行中 · 已识别 {FanCount} 路风扇"
                : "运行中 · 未检测到可控风扇，请确认已安装 PawnIO 并以管理员运行";
            StatusText = string.IsNullOrWhiteSpace(state.SafetyMessage)
                ? baseStatus
                : $"{baseStatus} · {state.SafetyMessage}";

            HardwareCapabilityText = state.Capability?.Summary ?? HardwareCapabilityText;
            var alerts = state.Alerts ?? [];
            ShowSafetyBanner = alerts.Count > 0 || state.Safety != SafetyState.Normal;
            SafetyBannerText = state.Safety != SafetyState.Normal && !string.IsNullOrWhiteSpace(state.SafetyMessage)
                ? state.SafetyMessage
                : string.Join(" · ", alerts.Select(a => a.Message));

            RefreshChannelLiveData(state);

            foreach (var channel in Channels)
                channel.RefreshCurvePreview(CpuTemperature);

            UpdatePerformanceDisplays(state.Metrics ?? []);

            Sensors.Clear();
            SensorGroups.Clear();

            var temperatureSensors = state.Sensors
                .Where(s => s.Type == SensorType.Temperature && s.Value is > 0 and < 110)
                .OrderBy(s => s.HardwareName)
                .ThenByDescending(s => s.Value)
                .ToList();

            foreach (var sensor in temperatureSensors.Take(24))
            {
                Sensors.Add(new SensorStatusViewModel
                {
                    Identifier = sensor.Identifier,
                    Group = string.IsNullOrWhiteSpace(sensor.HardwareName) ? "其他" : sensor.HardwareName,
                    Name = HardwareDisplayNames.FormatSensor(sensor.HardwareName, sensor.Name),
                    Value = sensor.Value
                });
            }

            foreach (var group in Sensors
                         .GroupBy(s => s.Group)
                         .OrderBy(g => g.Key))
            {
                var vm = new SensorGroupViewModel { Name = group.Key };
                foreach (var item in group.OrderByDescending(s => s.Value))
                    vm.Sensors.Add(item);
                SensorGroups.Add(vm);
            }
        });
    }

    private void RefreshChannelLiveData(ControlEngineState state)
    {
        var fans = state.Zones.SelectMany(z => z.Fans).Where(f => !f.IsGpu).ToList();
        foreach (var channel in Channels)
        {
            var fan = fans.FirstOrDefault(f =>
                FanChannelIds.Format(f.ControllerId, f.Index)
                    .Equals(channel.ChannelId, StringComparison.OrdinalIgnoreCase));

            if (fan is null)
                continue;

            channel.SpeedDisplay = FanSpeedValidator.Classify(fan.CurrentSpeed, fan.CurrentDuty, fan.IsGpu) switch
            {
                FanTachQuality.Valid => $"{fan.CurrentSpeed:F0}",
                FanTachQuality.Stopped => "停转",
                _ => "—"
            };
            channel.DutyDisplay = $"{fan.CurrentDuty}%";
            channel.TachQuality = fan.TachQuality;
        }
    }

    private void UpdatePerformanceDisplays(IReadOnlyList<TelemetryMetric> metrics)
    {
        var cpuClock = TelemetryMetricQueries.FindFirst(metrics, TelemetryMetricGroup.Cpu, TelemetryMetricType.Clock,
            m => m.SensorName.Contains("Core", StringComparison.OrdinalIgnoreCase)
                 || m.SensorName.Contains("CPU", StringComparison.OrdinalIgnoreCase))
            ?? TelemetryMetricQueries.FindFirst(metrics, TelemetryMetricGroup.Cpu, TelemetryMetricType.Clock);

        var cpuLoad = TelemetryMetricQueries.FindFirst(metrics, TelemetryMetricGroup.Cpu, TelemetryMetricType.Load);
        var cpuPower = TelemetryMetricQueries.FindFirst(metrics, TelemetryMetricGroup.Cpu, TelemetryMetricType.Power);
        var gpuPower = TelemetryMetricQueries.FindFirst(metrics, TelemetryMetricGroup.Gpu, TelemetryMetricType.Power);

        CpuClockDisplay = cpuClock is null ? "—" : TelemetryMetricQueries.FormatDisplay(cpuClock);
        CpuLoadDisplay = cpuLoad is null ? "—" : TelemetryMetricQueries.FormatDisplay(cpuLoad);
        CpuPowerDisplay = cpuPower is null ? "—" : TelemetryMetricQueries.FormatDisplay(cpuPower);
        GpuPowerDisplay = gpuPower is null ? "—" : TelemetryMetricQueries.FormatDisplay(gpuPower);

        PerformanceMetrics.Clear();
        foreach (var metric in metrics
                     .Where(m => m.Group is TelemetryMetricGroup.Motherboard or TelemetryMetricGroup.Other
                         && m.Type is TelemetryMetricType.Voltage or TelemetryMetricType.Temperature)
                     .OrderBy(m => m.Group)
                     .ThenByDescending(m => m.Type == TelemetryMetricType.Temperature)
                     .ThenBy(m => m.SensorName)
                     .Take(12))
        {
            PerformanceMetrics.Add(new MetricStatusViewModel
            {
                Name = HardwareDisplayNames.FormatSensor(metric.HardwareName, metric.SensorName),
                ValueDisplay = TelemetryMetricQueries.FormatDisplay(metric)
            });
        }
    }

    private void AppendTemperatureHistory(float temperature)
    {
        if (temperature <= 0)
            return;

        while (TemperatureHistory.Count >= MaxTemperatureHistory)
            TemperatureHistory.RemoveAt(0);

        TemperatureHistory.Add(temperature);
    }
}

public sealed class FanStatusViewModel
{
    public required string Name { get; init; }
    public float SpeedRpm { get; init; }
    public byte DutyPercent { get; init; }
    public bool IsGpu { get; init; }
    public bool IsPump { get; init; }
    public string TachQuality { get; init; } = "Unavailable";

    public bool IsSpeedValid => FanSpeedValidator.Classify(SpeedRpm, DutyPercent, IsGpu)
        == FanTachQuality.Valid;

    public string SpeedDisplay => FanSpeedValidator.Classify(SpeedRpm, DutyPercent, IsGpu) switch
    {
        FanTachQuality.Valid => $"{SpeedRpm:F0}",
        FanTachQuality.Stopped => "停转",
        FanTachQuality.Unavailable => "—",
        _ => "—"
    };

    public string DutyDisplay => IsGpu ? "—" : $"{DutyPercent}%";
}

public sealed class SensorStatusViewModel
{
    public string Identifier { get; init; } = string.Empty;
    public string Group { get; init; } = "其他";
    public required string Name { get; init; }
    public float Value { get; init; }
    public string ValueDisplay => $"{Value:F1}°C";
}

public sealed class SensorGroupViewModel
{
    public required string Name { get; init; }
    public ObservableCollection<SensorStatusViewModel> Sensors { get; } = [];
}

public sealed class MetricStatusViewModel
{
    public required string Name { get; init; }
    public required string ValueDisplay { get; init; }
}
