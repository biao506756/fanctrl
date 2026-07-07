using FanTuner.Application.Runtime;
using FanTuner.Domain.Entities;
using FanTuner.Domain.Enums;

namespace FanTuner.Application.Tests;

public sealed class TrayIconStateMapperTests
{
    [Fact]
    public void Resolve_active_when_fans_controllable()
    {
        var state = CreateState(SafetyState.Normal, controllableFans: 2);
        Assert.Equal(TrayIconKind.Active, TrayIconStateMapper.Resolve(state));
    }

    [Fact]
    public void Resolve_warning_when_over_temperature()
    {
        var state = CreateState(SafetyState.OverTemperature, controllableFans: 2);
        Assert.Equal(TrayIconKind.Warning, TrayIconStateMapper.Resolve(state));
    }

    [Fact]
    public void Resolve_suspended_when_control_suspended()
    {
        var state = CreateState(SafetyState.ControlSuspended, controllableFans: 2);
        Assert.Equal(TrayIconKind.Suspended, TrayIconStateMapper.Resolve(state));
    }

    private static ControlEngineState CreateState(SafetyState safety, int controllableFans)
    {
        var fans = Enumerable.Range(0, controllableFans).Select(i => new Fan
        {
            Index = i,
            Name = $"Fan {i}",
            ControllerId = "c",
            IsControllable = true
        }).ToList();

        var zone = new ThermalZone { Name = "System", Fans = fans };
        return new ControlEngineState([zone], [], DateTimeOffset.UtcNow, safety);
    }
}
