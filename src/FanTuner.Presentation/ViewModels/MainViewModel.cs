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
    public FanDebugPanelViewModel DebugPanel { get; }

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
    private string _cpuClockDisplay = "不可用";

    [ObservableProperty]
    private string _cpuLoadDisplay = "不可用";

    [ObservableProperty]
    private string _cpuPowerDisplay = "不可用";

    [ObservableProperty]
    private string _gpuPowerDisplay = "不可用";

    [ObservableProperty]
    private string _hardwareCapabilityText = "检测中…";

    [ObservableProperty]
    private string _safetyBannerText = string.Empty;

    [ObservableProperty]
    private bool _showSafetyBanner;

    [ObservableProperty]
    private bool _isCriticalSafety;

    [ObservableProperty]
    private FanChannelViewModel? _selectedChannel;

    [ObservableProperty]
    private string? _selectedProfileName;

    [ObservableProperty]
    private ProfilePresetOption? _selectedProfilePreset;

    [ObservableProperty]
    private FanCurve? _globalEditingCurve;

    [ObservableProperty]
    private bool _isSmartAirflowEnabled;

    [ObservableProperty] private int _coolingPreference = 50;
    [ObservableProperty] private bool _isLoadAwareCoolingEnabled = true;
    [ObservableProperty] private string _coolingStatusText = "等待控制启动";
    [ObservableProperty] private string _preferenceSaveStatus = "偏好自动保存";
    [ObservableProperty] private bool _hasPreferenceSaveError;
    [ObservableProperty] private string _gpuTemperatureDisplay = "不可用";
    [ObservableProperty] private string _gpuLoadDisplay = "不可用";
    [ObservableProperty] private string _gpuMemoryDisplay = "不可用";
    [ObservableProperty] private string _memoryLoadDisplay = "不可用";
    [ObservableProperty] private string _motherboardTemperatureDisplay = "不可用";

    public string AverageFanSpeedDisplay => HasValidFanSpeed ? $"{AverageFanSpeed:F0}" : "—";
    public string CpuTemperatureDisplay => CpuTemperature is > 0 and < 110 ? $"{CpuTemperature:F0}°C" : "不可用";

    public ObservableCollection<FanChannelViewModel> Channels { get; } = [];
    public ObservableCollection<string> ProfileNames { get; } = [];

    public ObservableCollection<FanStatusViewModel> Fans { get; } = [];
    public ObservableCollection<SensorStatusViewModel> Sensors { get; } = [];
    public ObservableCollection<MetricStatusViewModel> PerformanceMetrics { get; } = [];
    public ObservableCollection<float> TemperatureHistory { get; } = [];
    public ObservableCollection<float> CpuLoadHistory { get; } = [];
    public ObservableCollection<float> FanSpeedHistory { get; } = [];

    private const int MaxTemperatureHistory = 120;
    private bool _suppressPersist;
    private CancellationTokenSource? _preferenceSaveDelay;
    private Task _pendingPreferenceSave = Task.CompletedTask;
    private int _configurationRevision;
    private bool _hasPendingConfiguration;
    private readonly Dictionary<FanChannelViewModel, int> _pendingChannelSaves = [];
    public string CurveDescription { get; private set; } = DefaultFanCurves.DescribeCurve(DefaultFanCurves.CreateBalancedCurve());
    public IReadOnlyList<ControlModeOption> ControlModeOptions { get; } = ControlModeOption.All;
    public IReadOnlyList<DutyPreset> QuickDutyPresets { get; } = DutyPreset.All;
    public IReadOnlyList<ProfilePresetOption> ProfilePresetOptions { get; } = ProfilePresetOption.All;

    public MainViewModel(
        ControlEngine controlEngine,
        ProfileManager profileManager,
        HistoryViewModel history,
        FanDebugPanelViewModel debugPanel)
    {
        _controlEngine = controlEngine;
        _profileManager = profileManager;
        History = history;
        DebugPanel = debugPanel;
        _selectedModeOption = ControlModeOption.All.First(o => o.Mode == ControlMode.Curve);
        _selectedProfilePreset = ProfilePresetOption.All.First(o => o.Kind == ProfilePresetKind.Balanced);
        _controlEngine.StateUpdated += OnStateUpdated;
        RefreshProfileNames();
        CurveDescription = DefaultFanCurves.DescribeCurve(_profileManager.GetActiveProfile().FanCurves.FirstOrDefault()
            ?? DefaultFanCurves.CreateBalancedCurve());
    }

    public async Task PrepareAsync()
    {
        ApplyProfileToUi();
        await _controlEngine.InitializeAsync();
        LoadChannelsFromProfile();
        HardwareCapabilityText = _controlEngine.Capability?.Summary ?? "硬件能力未知";
        FanCount = _controlEngine.Zones.Sum(z => z.Fans.Count);
        StatusText = FanCount > 0
            ? $"准备就绪 · 已识别 {FanCount} 路风扇，等待启动控制"
            : "准备就绪 · 未检测到可控风扇，请确认已安装 PawnIO 并以管理员运行";
    }

    public async Task StartAsync()
    {
        await _controlEngine.StartAsync();
        StatusText = FanCount > 0
            ? $"运行中 · 已识别 {FanCount} 路风扇"
            : "监控运行中 · 当前没有可写 PWM 通道";
    }

    private void ApplyProfileToUi()
    {
        var profile = _profileManager.GetActiveProfile();
        _suppressPersist = true;
        try
        {
        ManualDuty = profile.ManualDuty;
        IsSmartAirflowEnabled = profile.UseSmartAirflow;
        CoolingPreference = profile.CoolingPreference;
        IsLoadAwareCoolingEnabled = profile.UseLoadAwareCooling;
        SelectedModeOption = ControlModeOption.All.FirstOrDefault(o => o.Mode == profile.Mode)
            ?? ControlModeOption.All.First(o => o.Mode == ControlMode.Curve);
        GlobalEditingCurve = ProfileJsonSerializer.CloneCurve(profile.FanCurves.FirstOrDefault()
            ?? DefaultFanCurves.CreateBalancedCurve());
        CurveDescription = DefaultFanCurves.DescribeCurve(GlobalEditingCurve);
        OnPropertyChanged(nameof(CurveDescription));
        SelectedProfileName = profile.Name;
        }
        finally { _suppressPersist = false; }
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
        if (_suppressPersist) return;
        _profileManager.UpdateManualDuty(value);
        _profileManager.UpdateMode(ControlMode.Manual);
        QueuePreferenceSave();
    }

    partial void OnSelectedModeOptionChanged(ControlModeOption? value)
    {
        if (_suppressPersist || value is null)
            return;

        _profileManager.UpdateMode(value.Mode);
        QueuePreferenceSave();
    }

    partial void OnIsSmartAirflowEnabledChanged(bool value)
    {
        if (_suppressPersist)
            return;

        _profileManager.GetActiveProfile().UseSmartAirflow = value;
        QueuePreferenceSave();
    }

    partial void OnCoolingPreferenceChanged(int value)
    {
        if (_suppressPersist) return;
        _profileManager.UpdateCoolingPreference(value);
        QueuePreferenceSave();
    }

    partial void OnIsLoadAwareCoolingEnabledChanged(bool value)
    {
        if (_suppressPersist) return;
        _profileManager.UpdateLoadAwareCooling(value);
        QueuePreferenceSave();
    }

    private void QueuePreferenceSave()
    {
        MarkConfigurationChanged();
        PreferenceSaveStatus = "已生效 · 等待保存";
        _preferenceSaveDelay?.Cancel();
        _preferenceSaveDelay?.Dispose();
        _preferenceSaveDelay = new CancellationTokenSource();
        _pendingPreferenceSave = SavePreferencesAfterDelayAsync(_preferenceSaveDelay.Token);
    }

    private void MarkConfigurationChanged()
    {
        _configurationRevision++;
        _hasPendingConfiguration = true;
    }

    private async Task SavePreferencesAfterDelayAsync(CancellationToken cancellationToken)
    {
        try { await Task.Delay(250, cancellationToken); }
        catch (OperationCanceledException) { return; }
        await SaveConfigurationAsync();
    }

    private async Task<bool> SaveConfigurationAsync()
    {
        var revision = _configurationRevision;
        var pendingChannels = _pendingChannelSaves.ToArray();
        PreferenceSaveStatus = "正在保存…";
        try
        {
            await _profileManager.PersistAsync();
            foreach (var (channel, editRevision) in pendingChannels)
            {
                if (channel.EditRevision == editRevision) channel.MarkClean();
                if (_pendingChannelSaves.GetValueOrDefault(channel) == editRevision)
                    _pendingChannelSaves.Remove(channel);
            }
            if (revision == _configurationRevision)
            {
                _hasPendingConfiguration = false;
                HasPreferenceSaveError = false;
                PreferenceSaveStatus = "已保存 · 重启后保留";
            }
            return true;
        }
        catch (Exception)
        {
            if (revision == _configurationRevision)
            {
                HasPreferenceSaveError = true;
                PreferenceSaveStatus = "已生效，但保存失败 · 可重试";
            }
            foreach (var (channel, editRevision) in pendingChannels)
                if (channel.EditRevision == editRevision) channel.SaveStatusText = "已应用 · 保存失败，可重试";
            return false;
        }
    }

    public async Task FlushPendingPreferencesAsync()
    {
        _preferenceSaveDelay?.Cancel();
        await _pendingPreferenceSave;
        if (_hasPendingConfiguration) await SaveConfigurationAsync();
    }

    [RelayCommand]
    private async Task RetrySavePreferencesAsync() => await FlushPendingPreferencesAsync();

    [RelayCommand]
    private void ResetCoolingPreference() => CoolingPreference = 50;

    [RelayCommand]
    private void SetQuickDuty(DutyPreset preset)
    {
        SelectedModeOption = ControlModeOption.All.First(o => o.Mode == ControlMode.Manual);
        ManualDuty = preset.Value;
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
    private async Task ApplySelectedChannelAsync()
    {
        var selected = SelectedChannel;
        if (selected is null)
            return;

        var current = _profileManager.GetChannelPolicy(selected.ChannelId);
        if (current is null)
            return;

        // Editing and validation must never mutate the running policy.
        var policy = ProfileManager.CloneChannelPolicy(current);

        policy.Mode = selected.Mode;
        policy.DisplayName = selected.DisplayName;
        policy.ManualDuty = selected.ManualDuty;
        policy.TemperatureSource = selected.TemperatureSource;
        policy.MinimumDuty = selected.MinimumDuty;
        policy.AirflowRole = selected.AirflowRole;
        policy.MountLocation = selected.MountLocation;
        policy.AirflowDutyOffset = selected.AirflowDutyOffset;

        if (selected.Mode == ControlMode.Curve)
        {
            policy.Curve = selected.BuildCurve();
            var validation = FanCurveValidator.Validate(
                policy.Curve,
                selected.IsPump ? selected.MinimumDuty : null);
            if (!validation.IsValid)
            {
                selected.RefreshCurveValidation();
                selected.SaveStatusText = "曲线无效 · 请修正后应用";
                return;
            }
        }

        _profileManager.UpdateChannelPolicy(policy);
        ApplyPolicyToChannelViewModel(selected, _profileManager.GetChannelPolicy(selected.ChannelId)!);
        selected.MarkAppliedPendingSave();
        _pendingChannelSaves[selected] = selected.EditRevision;
        UpdateGlobalCurveDescriptionFromChannels();
        MarkConfigurationChanged();
        await SaveConfigurationAsync();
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
        if (_pendingChannelSaves.ContainsKey(SelectedChannel))
        {
            _pendingChannelSaves[SelectedChannel] = SelectedChannel.EditRevision;
            SelectedChannel.MarkAppliedPendingSave();
            SelectedChannel.SaveStatusText = "已恢复当前策略 · 等待保存";
        }
        else SelectedChannel.MarkClean();
    }

    partial void OnSelectedChannelChanged(FanChannelViewModel? value)
    {
        if (value is null)
        {
            DebugPanel.SetSelectedChannel(null);
            return;
        }

        DebugPanel.SetSelectedChannel(value);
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
                MinimumDuty = policy.MinimumDuty,
                AirflowRole = policy.AirflowRole,
                MountLocation = policy.MountLocation,
                AirflowDutyOffset = policy.AirflowDutyOffset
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
        vm.MinimumDuty = policy.MinimumDuty;
        vm.AirflowRole = policy.AirflowRole;
        vm.MountLocation = policy.MountLocation;
        vm.AirflowDutyOffset = policy.AirflowDutyOffset;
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
        CurveDescription = DefaultFanCurves.DescribeCurve(GlobalEditingCurve);
        OnPropertyChanged(nameof(CurveDescription));
        MarkConfigurationChanged();
        await SaveConfigurationAsync();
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
        MarkConfigurationChanged();
        await SaveConfigurationAsync();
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
        MarkConfigurationChanged();
        try
        {
            if (!await _controlEngine.TrySwitchActiveProfileAsync(name)) return;
            await SaveConfigurationAsync();
        }
        catch (Exception)
        {
            HasPreferenceSaveError = true;
            PreferenceSaveStatus = "方案已切换，但保存失败 · 可重试";
        }
        ApplyProfileToUi();
        ReloadChannelsFromActiveProfile();
    }

    private void ReloadChannelsFromActiveProfile()
    {
        _controlEngine.EnsureChannelPoliciesFromActiveProfile();
        LoadChannelsFromProfile();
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
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess()) dispatcher.Invoke(() => ApplyTelemetryState(state));
        else ApplyTelemetryState(state);
    }

    internal void ApplyTelemetryState(ControlEngineState state)
        {
            var cpuReading = CpuTemperatureSelector.SelectDetailed(state.Sensors);
            CpuTemperature = cpuReading.Value;
            CpuTemperatureLabel = cpuReading.SourceLabel;
            OnPropertyChanged(nameof(CpuTemperatureDisplay));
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
            if (HasValidFanSpeed) AppendHistory(FanSpeedHistory, AverageFanSpeed);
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
            IsCriticalSafety = state.Safety != SafetyState.Normal
                || alerts.Any(a => a.Severity == SafetyAlertSeverity.Critical);
            SafetyBannerText = state.Safety != SafetyState.Normal && !string.IsNullOrWhiteSpace(state.SafetyMessage)
                ? state.SafetyMessage
                : string.Join(" · ", alerts.Select(a => a.Message));
            CoolingStatusText = DescribeCoolingState(state);

            RefreshChannelLiveData(state);

            UpdatePerformanceDisplays(state.Metrics ?? []);

            Sensors.Clear();
            foreach (var sensor in state.Sensors
                         .Where(s => s.IsValid && s.Type == SensorType.Temperature && s.Value is > 0 and < 110)
                         .OrderByDescending(s => s.Value)
                         .Take(10))
            {
                Sensors.Add(new SensorStatusViewModel
                {
                    Name = HardwareDisplayNames.FormatSensor(sensor.HardwareName, sensor.Name),
                    Value = sensor.Value
                });
            }
    }

    private static string DescribeCoolingState(ControlEngineState state)
    {
        if (state.Safety != SafetyState.Normal)
            return state.SafetyMessage ?? "安全保护中";
        var criticalAlert = state.Alerts?.FirstOrDefault(alert => alert.Severity == SafetyAlertSeverity.Critical);
        if (criticalAlert is not null) return criticalAlert.Message;
        var warningAlert = state.Alerts?.FirstOrDefault(alert => alert.Severity == SafetyAlertSeverity.Warning);
        if (warningAlert is not null)
            return warningAlert.Message;
        var reasons = state.ControlTargets?.Select(t => t.Reason).ToHashSet() ?? [];
        foreach (var reason in new[] { ControlDutyReason.DebugOverride, ControlDutyReason.LoadPreCooling,
                     ControlDutyReason.CoolingHold, ControlDutyReason.QuietAutomatic, ControlDutyReason.SmartAirflow,
                     ControlDutyReason.Curve, ControlDutyReason.Manual })
            if (reasons.Contains(reason)) return FanChannelViewModel.FormatControlReason(reason);
        return "监控中 · 等待控制状态";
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
                FanTachQuality.Valid => $"{fan.CurrentSpeed:F0} RPM",
                FanTachQuality.Stopped => "停转",
                _ => "—"
            };
            channel.DutyDisplay = $"{fan.CurrentDuty}%";
            channel.CurrentDuty = fan.CurrentDuty;
            channel.TachQuality = fan.TachQuality;
            channel.RefreshControlPreview(state.ControlTargets?.FirstOrDefault(target =>
                FanChannelIds.Format(target.ControllerId, target.FanIndex)
                    .Equals(channel.ChannelId, StringComparison.OrdinalIgnoreCase)));
        }

        DebugPanel.Refresh();
    }

    private void UpdatePerformanceDisplays(IReadOnlyList<TelemetryMetric> metrics)
    {
        var cpuLoad = TelemetryMetricQueries.FindCpuTotalLoad(metrics);
        CpuClockDisplay = FormatMetric(TelemetryMetricQueries.FindCpuClock(metrics));
        CpuLoadDisplay = FormatMetric(cpuLoad);
        CpuPowerDisplay = FormatMetric(TelemetryMetricQueries.FindCpuPackagePower(metrics));
        GpuPowerDisplay = FormatMetric(TelemetryMetricQueries.FindGpuPower(metrics));
        GpuTemperatureDisplay = FormatMetric(TelemetryMetricQueries.FindFirst(metrics,
            TelemetryMetricGroup.Gpu, TelemetryMetricType.Temperature,
            metric => metric.SensorName.Equals("GPU Core", StringComparison.OrdinalIgnoreCase)
                || metric.SensorName.Equals("GPU Temperature", StringComparison.OrdinalIgnoreCase)));
        GpuLoadDisplay = FormatMetric(TelemetryMetricQueries.FindGpuCoreLoad(metrics));
        var gpuMemoryUsed = TelemetryMetricQueries.FindGpuMemoryUsed(metrics);
        var gpuMemoryTotal = TelemetryMetricQueries.FindGpuMemoryTotal(metrics);
        GpuMemoryDisplay = gpuMemoryUsed is not null && gpuMemoryTotal is not null
            ? $"{gpuMemoryUsed.Value:F1} / {gpuMemoryTotal.Value:F1} GiB"
            : FormatMetric(gpuMemoryUsed ?? TelemetryMetricQueries.FindGpuMemoryLoad(metrics));
        MemoryLoadDisplay = FormatMetric(TelemetryMetricQueries.FindMemoryLoad(metrics));
        MotherboardTemperatureDisplay = FormatMetric(TelemetryMetricQueries.FindMotherboardTemperature(metrics));
        if (cpuLoad is not null) AppendHistory(CpuLoadHistory, cpuLoad.Value);

        PerformanceMetrics.Clear();
        foreach (var metric in metrics
                     .Where(m => m.IsValid && float.IsFinite(m.Value)
                         && m.Group is TelemetryMetricGroup.Motherboard or TelemetryMetricGroup.Other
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

    private static string FormatMetric(TelemetryMetric? metric)
        => metric is null ? "不可用" : TelemetryMetricQueries.FormatDisplay(metric);

    private static void AppendHistory(ObservableCollection<float> history, float value)
    {
        while (history.Count >= MaxTemperatureHistory) history.RemoveAt(0);
        history.Add(value);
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
    public required string Name { get; init; }
    public float Value { get; init; }
    public string ValueDisplay => $"{Value:F1}°C";
}

public sealed class MetricStatusViewModel
{
    public required string Name { get; init; }
    public required string ValueDisplay { get; init; }
}
