using FanTuner.HAL;
using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Controllers;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace FanTuner.HAL.Tests;

/// <summary>
/// IT87xxController 的 HAL 层单元测试。与 Nuvoton 共享同一套 LhmFanControllerBase 写入逻辑，
/// 此处验证其继承行为一致，并确认 ITE 专属的 id 前缀。
/// </summary>
public sealed class IT87xxControllerTests
{
    private static (IFanController Controller, FakeHardware Hardware, IReadOnlyList<FakeControl> Controls, StubTachService Tach)
        Build(int channels, Func<int, float?>? rpmByTach = null) =>
        FanControllerHarness.Build(
            (hw, name, tach) => new IT87xxController(hw, name, tach),
            channels,
            rpmByTach);

    #region SetDutyAsync —— 正常路径与限幅

    [Fact]
    public async Task SetDutyAsync_合法范围_按原值写入底层()
    {
        var (controller, hardware, controls, _) = Build(1);

        await controller.SetDutyAsync(0, 40);

        Assert.Equal(40f, controls[0].LastSoftwareSet);
        Assert.Equal(1, hardware.UpdateCallCount);
    }

    [Theory]
    [InlineData(1, 10)]   // 低于绝对下限 → 钳到 AbsoluteMinimum(10)
    [InlineData(8, 10)]
    [InlineData(10, 10)]
    [InlineData(40, 40)]
    [InlineData(100, 100)]
    public async Task SetDutyAsync_限幅语义与FanDutyLimits一致(byte input, byte expected)
    {
        var (controller, _, controls, _) = Build(1);

        await controller.SetDutyAsync(0, input);

        Assert.Equal(expected, (byte)Math.Round(controls[0].LastSoftwareSet));
        Assert.Equal(FanDutyLimits.Clamp(input), (byte)Math.Round(controls[0].LastSoftwareSet));
    }

    [Fact]
    public async Task SetDutyAsync_超上限_钳到100()
    {
        var (controller, _, controls, _) = Build(1);

        await controller.SetDutyAsync(0, 200);

        Assert.Equal(100f, controls[0].LastSoftwareSet);
    }

    [Fact]
    public async Task SetDutyAsync_零速_保持停转()
    {
        var (controller, _, controls, _) = Build(1);

        await controller.SetDutyAsync(0, 0);

        Assert.Equal(0f, controls[0].LastSoftwareSet);
    }

    [Fact]
    public async Task SetDutyAsync_越界channel_不抛异常且不写入()
    {
        var (controller, hardware, controls, _) = Build(1);

        await controller.SetDutyAsync(42, 70);

        Assert.Equal(0, controls[0].SetSoftwareCallCount);
        Assert.Equal(0, hardware.UpdateCallCount);
    }

    #endregion

    #region GetDutyAsync

    [Fact]
    public async Task GetDutyAsync_四舍五入钳制()
    {
        var (controller, _, controls, _) = Build(1);
        controls[0].SoftwareValue = 49.4f;

        var duty = await controller.GetDutyAsync(0);

        Assert.Equal(49, duty);
    }

    [Fact]
    public async Task GetDutyAsync_越界channel_返回0()
    {
        var (controller, _, _, _) = Build(1);

        Assert.Equal(0, await controller.GetDutyAsync(3));
    }

    #endregion

    #region GetTachReadingAsync —— 复用 FanSpeedValidator

    [Fact]
    public async Task GetTachReadingAsync_有效转速_返回Valid()
    {
        var (controller, _, controls, _) = Build(1, _ => 2100f);
        controls[0].SoftwareValue = 70f;

        var reading = await controller.GetTachReadingAsync(0);

        Assert.Equal(2100f, reading.Rpm);
        Assert.Equal(FanTachQuality.Valid, reading.Quality);
        Assert.Equal(FanSpeedValidator.Classify(reading.Rpm, (byte)Math.Round(controls[0].SoftwareValue)), reading.Quality);
    }

    [Fact]
    public async Task GetTachReadingAsync_无信号_返回Unavailable()
    {
        var (controller, _, controls, _) = Build(1, _ => null);
        controls[0].SoftwareValue = 80f;

        var reading = await controller.GetTachReadingAsync(0);

        Assert.Null(reading.Rpm);
        Assert.Equal(FanTachQuality.Unavailable, reading.Quality);
    }

    [Fact]
    public async Task GetTachReadingAsync_越界channel_返回Unavailable()
    {
        var (controller, _, _, _) = Build(1);

        var reading = await controller.GetTachReadingAsync(7);

        Assert.Equal(FanTachQuality.Unavailable, reading.Quality);
    }

    #endregion

    #region DetectFans & 元数据

    [Fact]
    public void DetectFans_按主板档案映射()
    {
        var (controller, _, _, _) = Build(1);

        var fans = controller.DetectFans();

        Assert.Single(fans);
        Assert.Equal("CPU 风扇", fans[0].Name);
        Assert.Equal(FanRole.Cpu, fans[0].Role);
    }

    [Fact]
    public void 构造后_Id带ite前缀()
    {
        var (controller, _, _, _) = Build(1);

        Assert.Equal("TestChip", controller.ChipName);
        Assert.StartsWith("ite:", controller.Id);
    }

    #endregion
}
