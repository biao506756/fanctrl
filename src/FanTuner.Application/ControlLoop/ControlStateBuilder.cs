using FanTuner.Application.Policies;
using FanTuner.Domain.Entities;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.ControlLoop;

public sealed class ControlStateBuilder
{
    private readonly SafetyPolicy _safety;
    private readonly SafetyDiagnosticsBuilder _diagnostics;

    public ControlStateBuilder(SafetyPolicy safety, SafetyDiagnosticsBuilder diagnostics)
    {
        _safety = safety;
        _diagnostics = diagnostics;
    }

    public ControlEngineState Build(
        TelemetrySnapshot snapshot,
        FanControlPlan plan,
        ActuatorResult actuatorResult,
        IReadOnlyList<ThermalZone> zones,
        HardwareCapability? capability = null)
    {
        var safety = plan.Safety;
        var message = plan.SafetyMessage;

        if (actuatorResult.IsControlSuspended && safety != SafetyState.ControlSuspended)
        {
            safety = SafetyState.ControlSuspended;
            message = _safety.DescribeSafetyState(SafetyState.ControlSuspended);
        }
        else if (actuatorResult.Channels.Any(c => !c.WriteSucceeded) && safety == SafetyState.Normal)
        {
            safety = SafetyState.ActuatorDegraded;
            message = _safety.DescribeSafetyState(SafetyState.ActuatorDegraded);
        }

        var (alerts, elevatedSafety, additionalMessage) = _diagnostics.Build(snapshot, safety, capability);
        if (elevatedSafety is not null && safety == SafetyState.Normal)
        {
            safety = elevatedSafety.Value;
            message = additionalMessage ?? _safety.DescribeSafetyState(safety);
        }
        else if (!string.IsNullOrWhiteSpace(message) && alerts.Count > 0 && safety == SafetyState.Normal)
        {
            // keep existing plan message
        }
        else if (safety == SafetyState.Normal && alerts.Any(a => a.Severity == SafetyAlertSeverity.Warning))
        {
            message = alerts.First(a => a.Severity == SafetyAlertSeverity.Warning).Message;
        }

        foreach (var zone in zones)
        {
            zone.Sensors = snapshot.Sensors
                .Where(s => s.Type == SensorType.Temperature)
                .Take(10)
                .ToList();

            foreach (var fan in zone.Fans)
            {
                var channel = actuatorResult.Channels.FirstOrDefault(c =>
                    c.ControllerId == fan.ControllerId && c.FanIndex == fan.Index);

                if (channel is null)
                    continue;

                fan.CurrentDuty = channel.AppliedDuty;
                fan.CurrentSpeed = channel.CurrentSpeed;
                fan.TachQuality = channel.TachQuality;

                var target = plan.Targets.FirstOrDefault(t =>
                    t.ControllerId == fan.ControllerId && t.FanIndex == fan.Index);

                if (target is { ShouldWrite: true } && channel.WriteSucceeded)
                    fan.LastAppliedDuty = target.TargetDuty;
            }
        }

        return new ControlEngineState(
            zones,
            snapshot.Sensors,
            snapshot.Timestamp,
            safety,
            message,
            snapshot.Metrics,
            capability,
            alerts,
            plan.Targets);
    }
}
