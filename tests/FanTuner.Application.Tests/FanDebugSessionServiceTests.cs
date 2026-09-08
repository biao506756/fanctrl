using FanTuner.Application.Diagnostics;
using FanTuner.Domain.Enums;

namespace FanTuner.Application.Tests;

public sealed class FanDebugSessionServiceTests
{
    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2026, 8, 31, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void StartIdentification_raises_the_selected_channel_by_30_for_five_seconds()
    {
        var service = new FanDebugSessionService(_clock);

        var started = service.TryStartIdentification("nuvoton", 3, 42, FanRole.Chassis, out var error);
        var active = service.GetActiveOverride();

        Assert.True(started, error);
        Assert.NotNull(active);
        Assert.Equal("nuvoton", active.ControllerId);
        Assert.Equal(3, active.FanIndex);
        Assert.Equal((byte)72, active.TargetDuty);
        Assert.Equal(_clock.GetUtcNow().AddSeconds(5), active.ExpiresAt);
    }

    [Fact]
    public void StartManual_limits_any_debug_override_to_sixty_seconds()
    {
        var service = new FanDebugSessionService(_clock);

        var started = service.TryStartManual(
            "nuvoton", 3, 55, FanRole.Chassis, TimeSpan.FromMinutes(5), out var error);
        var active = service.GetActiveOverride();

        Assert.True(started, error);
        Assert.NotNull(active);
        Assert.Equal((byte)55, active.TargetDuty);
        Assert.Equal(_clock.GetUtcNow().AddSeconds(60), active.ExpiresAt);
    }

    [Fact]
    public void StartIdentification_never_reduces_or_undercuts_a_pump()
    {
        var service = new FanDebugSessionService(_clock);

        var started = service.TryStartIdentification("nuvoton", 1, 40, FanRole.Pump, out var error);
        var active = service.GetActiveOverride();

        Assert.True(started, error);
        Assert.NotNull(active);
        Assert.Equal((byte)70, active.TargetDuty);
    }

    [Fact]
    public void StartManual_rejects_a_pump_value_below_60_percent()
    {
        var service = new FanDebugSessionService(_clock);

        var started = service.TryStartManual(
            "nuvoton", 1, 59, FanRole.Pump, TimeSpan.FromSeconds(30), out var error);

        Assert.False(started);
        Assert.Equal("水泵手动调试不得低于 60%", error);
        Assert.Null(service.GetActiveOverride());
    }

    [Fact]
    public void Expired_or_cancelled_session_returns_to_normal_control_without_writing_hardware()
    {
        var service = new FanDebugSessionService(_clock);
        Assert.True(service.TryStartManual(
            "nuvoton", 3, 50, FanRole.Chassis, TimeSpan.FromSeconds(30), out _));

        _clock.Advance(TimeSpan.FromSeconds(31));

        Assert.Null(service.GetActiveOverride());
        Assert.Equal("调试时间已结束，已恢复自动控制", service.GetState().LastEndReason);

        Assert.True(service.TryStartManual(
            "nuvoton", 3, 50, FanRole.Chassis, TimeSpan.FromSeconds(30), out _));
        service.Cancel("已切换 Profile，已恢复自动控制");

        Assert.Null(service.GetActiveOverride());
        Assert.Equal("已切换 Profile，已恢复自动控制", service.GetState().LastEndReason);
    }

    [Fact]
    public void Unsafe_control_context_cancels_and_blocks_debug_sessions()
    {
        var service = new FanDebugSessionService(_clock);
        Assert.True(service.TryStartIdentification("nuvoton", 3, 42, FanRole.Chassis, out _));

        service.UpdateControlSafety(allowsDebug: false, "CPU 温度达到 80°C，已恢复自动控制");
        var startedWhileUnsafe = service.TryStartIdentification("nuvoton", 3, 42, FanRole.Chassis, out var error);

        Assert.Null(service.GetActiveOverride());
        Assert.Equal("CPU 温度达到 80°C，已恢复自动控制", service.GetState().LastEndReason);
        Assert.False(startedWhileUnsafe);
        Assert.Equal("当前温度或控制状态不允许启动调试", error);
    }

    private sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan elapsed) => _now = _now.Add(elapsed);
    }
}
