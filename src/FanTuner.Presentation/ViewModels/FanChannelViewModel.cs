using CommunityToolkit.Mvvm.ComponentModel;
using FanTuner.Application.Profiles;
using FanTuner.Application.SourceMix;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;
using FanTuner.Presentation.Models;
using System.Collections.ObjectModel;

namespace FanTuner.Presentation.ViewModels;

public sealed partial class FanChannelViewModel : ObservableObject
{
    public string ChannelId { get; init; } = string.Empty;
    public FanRole Role { get; init; }
    public string RoleDisplay => FanRoleDisplay.Format(Role);
    public bool IsPump => Role == FanRole.Pump;
    public bool IsCurveMode => Mode == ControlMode.Curve;
    public bool IsCustomSensor => TemperatureSource == TemperatureSourceMode.CustomSensor;

    [ObservableProperty]
    private string _displayName = string.Empty;

    [ObservableProperty]
    private ControlMode _mode;

    [ObservableProperty]
    private byte _manualDuty;

    [ObservableProperty]
    private TemperatureSourceMode _temperatureSource;

    [ObservableProperty]
    private string _customSensorId = string.Empty;

    [ObservableProperty]
    private byte _minimumDuty;

    [ObservableProperty]
    private string _speedDisplay = "—";

    [ObservableProperty]
    private string _dutyDisplay = "—";

    [ObservableProperty]
    private string _tachQuality = "—";

    [ObservableProperty]
    private string _curvePreviewText = string.Empty;

    [ObservableProperty]
    private string _curveValidationMessage = string.Empty;

    [ObservableProperty]
    private bool _hasCurveValidationError;

    [ObservableProperty]
    private FanCurve? _editingCurve;

    [ObservableProperty]
    private bool _isDirty;

    // --- 多温度源混合（T4） ---
    /// <summary>当前曲线参与混合的温度源可编辑集合，与 <see cref="FanCurve.SourceMix"/> 保持 1:1 同步。</summary>
    public ObservableCollection<SourceMixItem> SourceMixItems { get; } = new();

    /// <summary>可作为混合源的温度源（取自既有 TemperatureSourceMode 体系，排除 Fixed / CustomSensor / 全传感器聚合）。</summary>
    public IReadOnlyList<TemperatureSourceOption> MixSourceOptions { get; } = BuildMixSourceOptions();

    /// <summary>尚可添加的混合源（排除已在集合中的），供 UI 下拉使用。</summary>
    public IReadOnlyList<TemperatureSourceOption> AvailableMixSources
    {
        get
        {
            var taken = SourceMixItems.Select(i => i.Mode).ToHashSet();
            return MixSourceOptions.Where(o => !taken.Contains(o.Mode)).ToList();
        }
    }

    /// <summary>曲线是否已启用多温度源混合。</summary>
    public bool HasMixedSource => SourceMixItems.Count > 0;

    /// <summary>单温度源选择器是否可用：水泵或已启用混合时禁用。</summary>
    public bool TemperatureSourceEnabled => !IsPump && !HasMixedSource;

    private static readonly TemperatureSourceMode[] SupportedMixModes =
    [
        TemperatureSourceMode.CpuCcdAverage,
        TemperatureSourceMode.CpuPackage,
        TemperatureSourceMode.GpuCore,
        TemperatureSourceMode.GpuHotspot,
        TemperatureSourceMode.MaxCpuGpu,
        TemperatureSourceMode.Chipset,
        TemperatureSourceMode.Motherboard,
        TemperatureSourceMode.Vrm,
    ];

    private static readonly HashSet<TemperatureSourceMode> SupportedMixModeSet = new(SupportedMixModes);

    private static IReadOnlyList<TemperatureSourceOption> BuildMixSourceOptions()
        => TemperatureSourceOption.All
            .Where(o => SupportedMixModes.Contains(o.Mode))
            .ToList();

    public IReadOnlyList<ControlModeOption> ModeOptions { get; } = ControlModeOption.All;
    public IReadOnlyList<TemperatureSourceOption> TemperatureSourceOptions { get; } = TemperatureSourceOption.All;

    public float CurveHysteresis
    {
        get => EditingCurve?.Hysteresis ?? 2f;
        set
        {
            if (EditingCurve is null || Math.Abs(EditingCurve.Hysteresis - value) < 0.01f)
                return;
            EditingCurve.Hysteresis = Math.Max(0f, value);
            OnPropertyChanged();
            MarkDirty();
        }
    }

    public byte CurveStepSize
    {
        get => EditingCurve?.StepSize ?? (byte)1;
        set
        {
            if (EditingCurve is null || EditingCurve.StepSize == value)
                return;
            EditingCurve.StepSize = value;
            OnPropertyChanged();
            MarkDirty();
        }
    }

    public double CurveResponseSeconds
    {
        get => EditingCurve?.ResponseTime.TotalSeconds ?? 0;
        set
        {
            if (EditingCurve is null)
                return;
            var seconds = Math.Max(0, value);
            if (Math.Abs(EditingCurve.ResponseTime.TotalSeconds - seconds) < 0.01)
                return;
            EditingCurve.ResponseTime = TimeSpan.FromSeconds(seconds);
            OnPropertyChanged();
            MarkDirty();
        }
    }

    public bool CurveAllowZeroRpm
    {
        get => EditingCurve?.AllowZeroRpm ?? false;
        set
        {
            if (EditingCurve is null || EditingCurve.AllowZeroRpm == value)
                return;
            EditingCurve.AllowZeroRpm = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowStartStopSettings));
            MarkDirty();
        }
    }

    public float CurveStopTemperature
    {
        get => EditingCurve?.StopTemperature ?? 0f;
        set
        {
            if (EditingCurve is null || Math.Abs(EditingCurve.StopTemperature - value) < 0.01f)
                return;
            EditingCurve.StopTemperature = Math.Max(0f, value);
            OnPropertyChanged();
            MarkDirty();
        }
    }

    public float CurveStartTemperature
    {
        get => EditingCurve?.StartTemperature ?? 0f;
        set
        {
            if (EditingCurve is null || Math.Abs(EditingCurve.StartTemperature - value) < 0.01f)
                return;
            EditingCurve.StartTemperature = Math.Max(0f, value);
            OnPropertyChanged();
            MarkDirty();
        }
    }

    public bool ShowStartStopSettings => IsCurveMode && CurveAllowZeroRpm;

    public ControlModeOption? SelectedModeOption
    {
        get => ModeOptions.FirstOrDefault(o => o.Mode == Mode);
        set
        {
            if (value is null || value.Mode == Mode)
                return;
            Mode = value.Mode;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsCurveMode));
            OnPropertyChanged(nameof(ShowStartStopSettings));
            MarkDirty();
        }
    }

    public TemperatureSourceOption? SelectedTemperatureSource
    {
        get => TemperatureSourceOptions.FirstOrDefault(o => o.Mode == TemperatureSource);
        set
        {
            if (value is null || value.Mode == TemperatureSource)
                return;
            TemperatureSource = value.Mode;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsCustomSensor));
            MarkDirty();
        }
    }

    partial void OnManualDutyChanged(byte value) => MarkDirty();
    partial void OnCustomSensorIdChanged(string value) => MarkDirty();
    partial void OnMinimumDutyChanged(byte value)
    {
        RefreshCurveValidation();
        MarkDirty();
    }

    partial void OnTemperatureSourceChanged(TemperatureSourceMode value)
    {
        OnPropertyChanged(nameof(IsCustomSensor));
        MarkDirty();
    }

    partial void OnModeChanged(ControlMode value)
    {
        OnPropertyChanged(nameof(IsCurveMode));
        OnPropertyChanged(nameof(ShowStartStopSettings));
        MarkDirty();
    }

    partial void OnEditingCurveChanged(FanCurve? value)
    {
        OnPropertyChanged(nameof(CurveHysteresis));
        OnPropertyChanged(nameof(CurveStepSize));
        OnPropertyChanged(nameof(CurveResponseSeconds));
        OnPropertyChanged(nameof(CurveAllowZeroRpm));
        OnPropertyChanged(nameof(CurveStopTemperature));
        OnPropertyChanged(nameof(CurveStartTemperature));
        OnPropertyChanged(nameof(ShowStartStopSettings));
    }

    public void LoadCurve(FanCurve curve)
    {
        EditingCurve = ProfileJsonSerializer.CloneCurve(curve);
        SyncSourceMixItemsFromCurve();
        RefreshCurveValidation();
    }

    public FanCurve BuildCurve()
        => EditingCurve is null ? new FanCurve() : ProfileJsonSerializer.CloneCurve(EditingCurve);

    // --- 多温度源混合（T4）编辑操作 ---

    /// <summary>启用混合并添加默认源：优先选用通道当前温度源，否则 CPU CCD 平均。</summary>
    public void AddDefaultMixSource()
    {
        if (HasMixedSource)
            return;

        var mode = SupportedMixModes.Contains(TemperatureSource)
            ? TemperatureSource
            : TemperatureSourceMode.CpuCcdAverage;
        AddMixSource(mode);
    }

    public void AddMixSource(TemperatureSourceMode mode)
    {
        var current = SourceMixItems
            .Select(i => new SourceMixBinding(i.Mode, i.Weight))
            .ToArray();

        var updated = FanCurveSourceMixMapper.AddSource(current, mode, SupportedMixModeSet);
        if (updated.Count == current.Length)
            return; // 已存在或不在支持集合内 → 无变化

        var added = updated[^1]; // AddSource 仅在追加时改变集合，新项位于末尾
        var option = TemperatureSourceOption.All.FirstOrDefault(o => o.Mode == added.Mode);
        var item = new SourceMixItem
        {
            SourceId = added.Mode.ToString(),
            Mode = added.Mode,
            Title = option?.Title ?? added.Mode.ToString(),
            Weight = added.Weight,
        };
        item.PropertyChanged += OnMixItemPropertyChanged;
        SourceMixItems.Add(item);
        PushSourceMixToCurve();
        RaiseMixChanged();
    }

    public void RemoveMixSource(SourceMixItem item)
    {
        if (item is null)
            return;

        item.PropertyChanged -= OnMixItemPropertyChanged;
        SourceMixItems.Remove(item);
        PushSourceMixToCurve();
        RaiseMixChanged();
    }

    public void ClearMix()
    {
        if (!HasMixedSource)
            return;

        foreach (var i in SourceMixItems)
            i.PropertyChanged -= OnMixItemPropertyChanged;
        SourceMixItems.Clear();
        PushSourceMixToCurve();
        RaiseMixChanged();
    }

    private void OnMixItemPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SourceMixItem.Weight))
            PushSourceMixToCurve();
    }

    private void RaiseMixChanged()
    {
        OnPropertyChanged(nameof(AvailableMixSources));
        OnPropertyChanged(nameof(HasMixedSource));
        OnPropertyChanged(nameof(TemperatureSourceEnabled));
    }

    /// <summary>
    /// 将 <see cref="SourceMixItems"/> 同步回 <see cref="FanCurve.SourceMix"/>。
    /// 核心映射（空集合→null、权重夹取、SourceId 取枚举名）委托给框架无关的
    /// <see cref="FanCurveSourceMixMapper"/>。Domain 中 SourceMix 为 init-only，故重建 FanCurve
    /// （保留同一 CurvePoints 列表引用，以免丢失图表上的点编辑）。
    /// </summary>
    private void PushSourceMixToCurve()
    {
        if (EditingCurve is null)
            return;

        var current = EditingCurve;
        EditingCurve = new FanCurve
        {
            CurvePoints = current.CurvePoints,
            Hysteresis = current.Hysteresis,
            MinDuty = current.MinDuty,
            MaxDuty = current.MaxDuty,
            ResponseTime = current.ResponseTime,
            StepSize = current.StepSize,
            AllowZeroRpm = current.AllowZeroRpm,
            StopTemperature = current.StopTemperature,
            StartTemperature = current.StartTemperature,
            SourceMix = FanCurveSourceMixMapper.ToWeights(
                SourceMixItems.Select(i => new SourceMixBinding(i.Mode, i.Weight)).ToList()),
        };

        MarkDirty();
    }

    private void SyncSourceMixItemsFromCurve()
    {
        foreach (var item in SourceMixItems)
            item.PropertyChanged -= OnMixItemPropertyChanged;
        SourceMixItems.Clear();

        foreach (var binding in FanCurveSourceMixMapper.FromCurve(EditingCurve?.SourceMix))
        {
            var option = TemperatureSourceOption.All.FirstOrDefault(o => o.Mode == binding.Mode);
            var item = new SourceMixItem
            {
                SourceId = binding.Mode.ToString(),
                Mode = binding.Mode,
                Title = option?.Title ?? binding.Mode.ToString(),
                Weight = binding.Weight,
            };
            item.PropertyChanged += OnMixItemPropertyChanged;
            SourceMixItems.Add(item);
        }

        RaiseMixChanged();
    }

    public void RefreshCurvePreview(float temperatureCelsius)
    {
        if (EditingCurve is null)
        {
            CurvePreviewText = string.Empty;
            return;
        }

        if (temperatureCelsius <= 0)
        {
            CurvePreviewText = DefaultFanCurves.DescribeCurve(EditingCurve);
            return;
        }

        var duty = FanCurveCalculator.CalculateDuty(EditingCurve, temperatureCelsius);
        CurvePreviewText = $"当前 {temperatureCelsius:F0}°C → 目标 PWM {duty}%";
    }

    public void RefreshCurveValidation()
    {
        if (EditingCurve is null)
        {
            CurveValidationMessage = string.Empty;
            HasCurveValidationError = false;
            return;
        }

        var floor = IsPump ? MinimumDuty : (byte?)null;
        var result = FanCurveValidator.Validate(EditingCurve, floor);
        HasCurveValidationError = !result.IsValid;
        CurveValidationMessage = result.IsValid
            ? string.Empty
            : string.Join(" · ", result.Errors);
    }

    public void MarkDirty() => IsDirty = true;

    public void MarkClean() => IsDirty = false;

    public void RefreshEditorBindings()
    {
        OnPropertyChanged(nameof(SelectedModeOption));
        OnPropertyChanged(nameof(SelectedTemperatureSource));
        OnPropertyChanged(nameof(IsCurveMode));
        OnPropertyChanged(nameof(IsCustomSensor));
        OnPropertyChanged(nameof(ShowStartStopSettings));
        OnPropertyChanged(nameof(CurveHysteresis));
        OnPropertyChanged(nameof(CurveStepSize));
        OnPropertyChanged(nameof(CurveResponseSeconds));
        OnPropertyChanged(nameof(CurveAllowZeroRpm));
        OnPropertyChanged(nameof(CurveStopTemperature));
        OnPropertyChanged(nameof(CurveStartTemperature));
        OnPropertyChanged(nameof(HasMixedSource));
        OnPropertyChanged(nameof(AvailableMixSources));
        OnPropertyChanged(nameof(TemperatureSourceEnabled));
    }
}
