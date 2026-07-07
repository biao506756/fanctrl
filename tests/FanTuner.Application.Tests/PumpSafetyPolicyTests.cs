using FanTuner.Application.Policies;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL.Abstractions;

namespace FanTuner.Application.Tests;

public sealed class PumpSafetyPolicyTests
{
    private readonly PumpSafetyPolicy _policy = new();

    [Fact]
    public void Evaluate_flags_low_pump_rpm_when_duty_high()
    {
        var fans = new List<FanTelemetry>
        {
            new("ctrl:mb", 1, "Pump", "水泵", 70, 200, 70, "Valid", true, false, true, FanRole.Pump)
        };

        var alerts = _policy.Evaluate(fans);

        Assert.Single(alerts);
        Assert.Equal(SafetyAlertSeverity.Critical, alerts[0].Severity);
    }

    [Fact]
    public void Evaluate_warns_when_tach_unavailable()
    {
        var fans = new List<FanTelemetry>
        {
            new("ctrl:mb", 1, "Pump", "水泵", 70, 0, 70, "Unavailable", true, false, true, FanRole.Pump)
        };

        var alerts = _policy.Evaluate(fans);

        Assert.Single(alerts);
        Assert.Equal(SafetyAlertSeverity.Warning, alerts[0].Severity);
    }
}
