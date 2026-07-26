using FanTuner.HAL;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace FanTuner.HAL.Tests;

/// <summary>
/// P0-1 验收：启动期 HAL 初始化失败（如 LHM 驱动不可用 / 无管理员权限）绝不能冒泡崩溃进程，
/// 而应进入只读监控模式（IsControlAvailable == false）并触发可观测事件。
/// 通过注入会抛异常的 openComputer 行为，确定性地模拟 LHM Computer.Open() 失败（无需真实驱动）。
/// </summary>
public sealed class HardwareSessionDegradedTests
{
    [Fact]
    public async Task InitializeAsync_HAL_open失败_进入只读监控模式_不抛且IsControlAvailable为false()
    {
        var session = new HardwareSession(
            openComputer: _ => throw new InvalidOperationException("simulated HAL open failure"));

        // 关键：不应冒泡异常导致 async void OnStartup 崩溃进程。
        await session.InitializeAsync();

        Assert.True(session.IsInitialized);
        Assert.False(session.IsControlAvailable); // 只读监控模式
    }

    [Fact]
    public async Task InitializeAsync_HAL_open失败_触发InitializationFailed事件()
    {
        var session = new HardwareSession(
            openComputer: _ => throw new InvalidOperationException("simulated HAL open failure"));

        HardwareInitializationFailedEventArgs? captured = null;
        session.InitializationFailed += (_, e) => captured = e;

        await session.InitializeAsync();

        Assert.NotNull(captured);
        Assert.IsType<InvalidOperationException>(captured!.Error);
    }

    [Fact]
    public async Task InitializeAsync_HAL_open失败_可安全Dispose不抛()
    {
        var session = new HardwareSession(
            openComputer: _ => throw new InvalidOperationException("simulated HAL open failure"));

        await session.InitializeAsync();

        // Dispose 不应因 Open 未成功而再次抛异常。
        await session.DisposeAsync();
    }
}
