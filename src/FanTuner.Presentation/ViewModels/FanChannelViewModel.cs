using CommunityToolkit.Mvvm.ComponentModel;
using FanTuner.Application.Profiles;
using FanTuner.Application.Policies;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;
using FanTuner.Presentation.Models;

namespace FanTuner.Presentation.ViewModels;

public sealed partial class FanChannelViewModel : ObservableObject
{
    public string ChannelId { get; init; } = string.Empty;
    public FanRole Role { get; init; }
    public string RoleDisplay => FanRoleDisplay.Format(Role);
    public bool IsPump => Role == FanRole.Pump;
    public bool IsCurveMode => Mode == ControlMode.Curve;
    public double ManualDutyMinimum => Math.Max(MinimumDuty, IsPump ? DefaultFanPolicyFactory.PumpMinimumDuty : (byte)20);
    public int EditRevision { get; private set; }

    [ObservableProperty]
    private string _displayName = string.Empty;

    [ObservableProperty]
    private ControlMode _mode;

    [ObservableProperty]
    private byte _manualDuty;

    [ObservableProperty]
    private TemperatureSourceMode _temperatureSource;

    [ObservableProperty]
    private byte _minimumDuty;

    [ObservableProperty]
    private AirflowRole _airflowRole;

    [ObservableProperty]
    private FanMountLocation _mountLocation;

    [ObservableProperty]
    private int _airflowDutyOffset;

    [ObservableProperty]
    private byte _currentDuty;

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

    [ObservableProperty]
    private string _saveStatusText = "已保存";

    public IReadOnlyList<ControlModeOption> ModeOptions => IsPump
        ? ControlModeOption.All.Where(option => option.Mode == ControlMode.Manual).ToList()
        : ControlModeOption.All;
    public IReadOnlyList<TemperatureSourceOption> TemperatureSourceOptions { get; } = TemperatureSourceOption.All;
    public IReadOnlyList<AirflowRoleOption> AirflowRoleOptions { get; } = AirflowRoleOption.All;
    public IReadOnlyList<FanMountLocationOption> MountLocationOptions { get; } = FanMountLocationOption.All;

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
            MarkDirty();
        }
    }

    public AirflowRoleOption? SelectedAirflowRole
    {
        get => AirflowRoleOptions.FirstOrDefault(option => option.Role == AirflowRole);
        set
        {
            if (value is null || value.Role == AirflowRole)
                return;
            AirflowRole = value.Role;
            OnPropertyChanged();
            MarkDirty();
        }
    }

    public FanMountLocationOption? SelectedMountLocation
    {
        get => MountLocationOptions.FirstOrDefault(option => option.Location == MountLocation);
        set
        {
            if (value is null || value.Location == MountLocation)
                return;
            MountLocation = value.Location;
            OnPropertyChanged();
            MarkDirty();
        }
    }

    partial void OnManualDutyChanged(byte value) => MarkDirty();
    partial void OnDisplayNameChanged(string value) => MarkDirty();
    partial void OnAirflowRoleChanged(AirflowRole value) => MarkDirty();
    partial void OnMountLocationChanged(FanMountLocation value) => MarkDirty();
    partial void OnAirflowDutyOffsetChanged(int value) => MarkDirty();
    partial void OnMinimumDutyChanged(byte value)
    {
        OnPropertyChanged(nameof(ManualDutyMinimum));
        RefreshCurveValidation();
        MarkDirty();
    }

    partial void OnModeChanged(ControlMode value)
    {
        OnPropertyChanged(nameof(IsCurveMode));
        MarkDirty();
    }

    public void LoadCurve(FanCurve curve)
    {
        EditingCurve = ProfileJsonSerializer.CloneCurve(curve);
        RefreshCurveValidation();
    }

    public FanCurve BuildCurve()
        => EditingCurve is null ? new FanCurve() : ProfileJsonSerializer.CloneCurve(EditingCurve);

    public void RefreshCurvePreview(float temperatureCelsius)
    {
        // Kept for design previews; runtime targets come from Application.
        CurvePreviewText = EditingCurve is null ? string.Empty : DefaultFanCurves.DescribeCurve(EditingCurve);
    }

    public void RefreshControlPreview(FanControlTarget? target)
    {
        if (target is null)
        {
            CurvePreviewText = "等待控制状态";
            return;
        }

        var source = target.TemperatureCelsius is { } temperature
            ? $"{target.TemperatureSource ?? "温度"} {temperature:F0}°C · "
            : string.Empty;
        CurvePreviewText = $"{source}{FormatControlReason(target.Reason)} · 目标 PWM {target.TargetDuty}%";
    }

    public static string FormatControlReason(ControlDutyReason reason) => reason switch
    {
        ControlDutyReason.Manual => "手动固定",
        ControlDutyReason.Curve => "温度曲线",
        ControlDutyReason.SmartAirflow => "智能风道",
        ControlDutyReason.DebugOverride => "临时调试",
        ControlDutyReason.LoadPreCooling => "负载预散热",
        ControlDutyReason.CoolingHold => "余热缓降",
        ControlDutyReason.QuietAutomatic => "静音自动",
        ControlDutyReason.Suspended => "控制已暂停",
        ControlDutyReason.SafetyOverTemperature => "过温保护",
        ControlDutyReason.SafetySensorLost => "温度异常保护",
        ControlDutyReason.SafetyExitFallback => "退出保护",
        _ => "自动调速"
    };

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

    public void MarkDirty()
    {
        EditRevision++;
        IsDirty = true;
        SaveStatusText = "有未应用的修改";
    }

    public void MarkClean()
    {
        IsDirty = false;
        SaveStatusText = "已保存";
    }

    public void MarkAppliedPendingSave()
    {
        IsDirty = true;
        SaveStatusText = "已应用 · 正在保存";
    }

    public void RefreshEditorBindings()
    {
        OnPropertyChanged(nameof(SelectedModeOption));
        OnPropertyChanged(nameof(SelectedTemperatureSource));
        OnPropertyChanged(nameof(SelectedAirflowRole));
        OnPropertyChanged(nameof(SelectedMountLocation));
        OnPropertyChanged(nameof(IsCurveMode));
    }
}
