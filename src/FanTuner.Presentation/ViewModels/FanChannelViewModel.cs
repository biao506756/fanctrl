using CommunityToolkit.Mvvm.ComponentModel;
using FanTuner.Application.Profiles;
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

    public IReadOnlyList<ControlModeOption> ModeOptions { get; } = ControlModeOption.All;
    public IReadOnlyList<TemperatureSourceOption> TemperatureSourceOptions { get; } = TemperatureSourceOption.All;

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

    partial void OnManualDutyChanged(byte value) => MarkDirty();
    partial void OnMinimumDutyChanged(byte value)
    {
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
    }
}
