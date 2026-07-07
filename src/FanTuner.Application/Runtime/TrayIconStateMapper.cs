using FanTuner.Domain.Enums;
using FanTuner.Domain.Entities;

namespace FanTuner.Application.Runtime;

public static class TrayIconStateMapper
{
    public static TrayIconKind Resolve(ControlEngineState state)
    {
        if (state.Safety == SafetyState.ControlSuspended)
            return TrayIconKind.Suspended;

        if (state.Safety is SafetyState.OverTemperature
            or SafetyState.ActuatorDegraded
            or SafetyState.PumpDegraded
            or SafetyState.SensorUnavailable)
            return TrayIconKind.Warning;

        if (state.Alerts is { Count: > 0 })
            return TrayIconKind.Warning;

        var controllableFans = state.Zones
            .SelectMany(z => z.Fans)
            .Count(f => f.IsControllable && !f.IsGpu);

        if (controllableFans > 0 && state.Safety == SafetyState.Normal)
            return TrayIconKind.Active;

        return TrayIconKind.Normal;
    }

    public static string BuildTooltip(ControlEngineState state)
    {
        var kind = Resolve(state);
        return kind switch
        {
            TrayIconKind.Suspended => "FanTuner · 控制已暂停",
            TrayIconKind.Warning => string.IsNullOrWhiteSpace(state.SafetyMessage)
                ? "FanTuner · 安全告警"
                : $"FanTuner · {state.SafetyMessage}",
            TrayIconKind.Active => BuildActiveTooltip(state),
            _ => "FanTuner 风扇控制"
        };
    }

    private static string BuildActiveTooltip(ControlEngineState state)
    {
        var count = state.Zones.SelectMany(z => z.Fans).Count(f => f.IsControllable && !f.IsGpu);
        return count > 0 ? $"FanTuner · 运行中 · {count} 路风扇" : "FanTuner · 运行中";
    }
}
