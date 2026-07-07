using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL.Abstractions;

namespace FanTuner.Application.Policies;

public sealed class PumpSafetyPolicy
{
    public const float MinPumpRpmWhenActive = 500f;
    public const byte MinDutyToEvaluatePump = 55;

    public IReadOnlyList<SafetyAlert> Evaluate(IReadOnlyList<FanTelemetry> fans)
    {
        var alerts = new List<SafetyAlert>();
        var pump = fans.FirstOrDefault(f => f.Role == FanRole.Pump || f.IsPump);
        if (pump is null)
            return alerts;

        var channelId = FanChannelIds.Format(pump.ControllerId, pump.Index);

        if (!Enum.TryParse<FanTachQuality>(pump.TachQuality, out var quality)
            || quality is FanTachQuality.Unavailable)
        {
            alerts.Add(new SafetyAlert(
                SafetyAlertSeverity.Warning,
                "水泵转速读数不可用，请确认 W_PUMP 接线",
                channelId));
            return alerts;
        }

        if (quality == FanTachQuality.Stopped && pump.CurrentDuty >= MinDutyToEvaluatePump)
        {
            alerts.Add(new SafetyAlert(
                SafetyAlertSeverity.Critical,
                $"水泵在 PWM {pump.CurrentDuty}% 时停转",
                channelId));
            return alerts;
        }

        if (pump.CurrentDuty >= MinDutyToEvaluatePump
            && quality == FanTachQuality.Valid
            && pump.CurrentSpeed < MinPumpRpmWhenActive)
        {
            alerts.Add(new SafetyAlert(
                SafetyAlertSeverity.Critical,
                $"水泵转速过低（{pump.CurrentSpeed:F0} RPM）",
                channelId));
        }

        return alerts;
    }
}
