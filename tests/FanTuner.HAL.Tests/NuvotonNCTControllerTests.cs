using FanTuner.HAL;
using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Controllers;
using FanTuner.HAL.Profiles;
using FanTuner.HAL.Tach;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace FanTuner.HAL.Tests;

/// <summary>
/// NuvotonNCTController 的 HAL 层单元测试。完全基于内存替身（FakeHardware / StubTachService），
/// 不触碰真实 EC / 驱动，可在无管理员权限的 CI 环境跑绿。
/// </summary>
public sealed class NuvotonNCTControllerTests
{
    private static (IFanController Controller, FakeHardware Hardware, IReadOnlyList<FakeControl> Controls, StubTachService Tach)
        Build(int channels, Func<int, float?>? rpmByTach = null) =>
        FanControllerHarness.Build(
            (hw, name, tach) => new NuvotonNCTController(hw, name, tach),
            channels,
            rpmByTach);

    #region SetDutyAsync —— 正常路径

    [Fact]
    public async Task SetDutyAsync_在合法范围内_按原值写入底层()
    {
        var (controller, hardware, controls, _) = Build(1);

        await controller.SetDutyAsync(0, 50);

        Assert.Equal(1, controls[0].SetSoftwareCallCount);
        Assert.Equal(50f, controls[0].LastSoftwareSet);
        Assert.Equal(1, hardware.UpdateCallCount); // 写入后触发硬件刷新
    }

    [Fact]
    public async Task SetDutyAsync_写满速_不溢出()
    {
        var (controller, _, controls, _) = Build(1);

        await controller.SetDutyAsync(0, 100);

        Assert.Equal(100f, controls[0].LastSoftwareSet);
    }

    #endregion

    #region SetDutyAsync —— 安全限幅（不可弱化）

    [Theory]
    [InlineData(1, 10)]   // 低于绝对下限 → 钳到 AbsoluteMinimum(10)
    [InlineData(5, 10)]
    [InlineData(9, 10)]
    [InlineData(10, 10)]
    [InlineData(15, 15)]
    public async Task SetDutyAsync_低于绝对下限_钳到_AbsoluteMinimum(byte input, byte expected)
    {
        var (controller, _, controls, _) = Build(1);

        await controller.SetDutyAsync(0, input);

        // 验证 HAL 保底限幅未被测试弱化：FanDutyLimits.Clamp 行为一致。
        Assert.Equal(expected, (byte)Math.Round(controls[0].LastSoftwareSet));
        Assert.Equal(FanDutyLimits.Clamp(input), (byte)Math.Round(controls[0].LastSoftwareSet));
    }

    [Theory]
    [InlineData(0)]    // 0% 表示停转 / zero-RPM，必须原样透传
    [InlineData(120)]
    [InlineData(255)]
    public async Task SetDutyAsync_零速与超上限_保持限幅语义(byte input)
    {
        var (controller, _, controls, _) = Build(1);

        await controller.SetDutyAsync(0, input);

        Assert.Equal((float)FanDutyLimits.Clamp(input), controls[0].LastSoftwareSet);
    }

    [Fact]
    public async Task SetDutyAsync_零速_允许停转_不强制抬到下限()
    {
        var (controller, _, controls, _) = Build(1);

        await controller.SetDutyAsync(0, 0);

        Assert.Equal(0f, controls[0].LastSoftwareSet);
    }

    #endregion

    #region SetDutyAsync —— 非法 channel 优雅处理

    [Fact]
    public async Task SetDutyAsync_越界channel_不抛异常且不写入()
    {
        var (controller, hardware, controls, _) = Build(1);

        // fanIndex 越界：不应抛异常，也不应触碰任何底层控制。
        await controller.SetDutyAsync(99, 80);
        await controller.SetDutyAsync(-1, 80);

        Assert.Equal(0, controls[0].SetSoftwareCallCount);
        Assert.Equal(0, hardware.UpdateCallCount);
    }

    #endregion

    #region GetDutyAsync

    [Fact]
    public async Task GetDutyAsync_读取软件值并四舍五入钳制()
    {
        var (controller, _, controls, _) = Build(1);
        controls[0].SoftwareValue = 55.5f;

        var duty = await controller.GetDutyAsync(0);

        Assert.Equal(56, duty); // 55.5 -> 56，不超 100
    }

    [Fact]
    public async Task GetDutyAsync_越界channel_返回0()
    {
        var (controller, _, _, _) = Build(1);

        var duty = await controller.GetDutyAsync(7);

        Assert.Equal(0, duty);
    }

    #endregion

    #region GetTachReadingAsync —— 复用 FanSpeedValidator 校验

    [Fact]
    public async Task GetTachReadingAsync_有效转速_返回Valid()
    {
        // DefaultNuvoton 中 PwmIndex=0 的 TachIndex=1。
        var (controller, _, controls, _) = Build(1, _ => 1200f);
        controls[0].SoftwareValue = 60f;

        var reading = await controller.GetTachReadingAsync(0);

        Assert.Equal(1200f, reading.Rpm);
        Assert.Equal(FanTachQuality.Valid, reading.Quality);
        // 复用现有校验逻辑做断言。
        Assert.Equal(FanSpeedValidator.Classify(reading.Rpm, (byte)Math.Round(controls[0].SoftwareValue)), reading.Quality);
    }

    [Fact]
    public async Task GetTachReadingAsync_按主板档案把fanIndex映射到正确的TachIndex()
    {
        // 验证控制器确实用 PwmIndex 查到的 TachIndex 去 tach 服务取转速，
        // 而不是误用 fanIndex 本身（档案映射是生产逻辑，这里只断言映射被正确应用）。
        var (controller, _, _, tach) = Build(1, _ => 1200f);

        await controller.GetTachReadingAsync(0);

        var expectedTachIndex = tach.ActiveProfile.Channels.First(c => c.PwmIndex == 0).TachIndex;
        Assert.Equal(expectedTachIndex, tach.LastTachIndexRequested);
    }

    [Fact]
    public async Task GetTachReadingAsync_无转速信号_返回Unavailable()
    {
        var (controller, _, controls, _) = Build(1, _ => null);
        controls[0].SoftwareValue = 60f;

        var reading = await controller.GetTachReadingAsync(0);

        Assert.Null(reading.Rpm);
        Assert.Equal(FanTachQuality.Unavailable, reading.Quality);
    }

    [Fact]
    public async Task GetTachReadingAsync_零转速且零占空比_返回Stopped()
    {
        // 零占空比 = 主动停转；此时零转速属正常，标记为 Stopped。
        var (controller, _, controls, _) = Build(1, _ => 0f);
        controls[0].SoftwareValue = 0f;

        var reading = await controller.GetTachReadingAsync(0);

        Assert.Equal(0f, reading.Rpm);
        Assert.Equal(FanTachQuality.Stopped, reading.Quality);
    }

    [Fact]
    public async Task GetTachReadingAsync_零转速但有占空比_返回Unavailable()
    {
        // 已命令风扇运转（占空比>0）却读不到转速信号，属可疑，标记 Unavailable（非 Stopped）。
        var (controller, _, controls, _) = Build(1, _ => 0f);
        controls[0].SoftwareValue = 50f;

        var reading = await controller.GetTachReadingAsync(0);

        Assert.Equal(0f, reading.Rpm);
        Assert.Equal(FanTachQuality.Unavailable, reading.Quality);
    }

    [Fact]
    public async Task GetTachReadingAsync_占位低转速_返回Implausible()
    {
        var (controller, _, controls, _) = Build(1, _ => 25f);
        controls[0].SoftwareValue = 60f;

        var reading = await controller.GetTachReadingAsync(0);

        Assert.Equal(FanTachQuality.Implausible, reading.Quality);
    }

    [Fact]
    public async Task GetTachReadingAsync_越界channel_返回Unavailable()
    {
        var (controller, _, _, _) = Build(1);

        var reading = await controller.GetTachReadingAsync(9);

        Assert.Null(reading.Rpm);
        Assert.Equal(FanTachQuality.Unavailable, reading.Quality);
    }

    #endregion

    #region GetSpeedAsync

    [Fact]
    public async Task GetSpeedAsync_按tachIndex读取转速()
    {
        // PwmIndex=0 经主板档案映射到对应 TachIndex，控制器应把转速透传出来。
        var (controller, _, _, _) = Build(1, _ => 1850f);

        var rpm = await controller.GetSpeedAsync(0);

        Assert.Equal(1850f, rpm);
    }

    [Fact]
    public async Task GetSpeedAsync_越界channel_返回0()
    {
        var (controller, _, _, _) = Build(1);

        var rpm = await controller.GetSpeedAsync(-5);

        Assert.Equal(0f, rpm);
    }

    #endregion

    #region DetectFans

    [Fact]
    public void DetectFans_按主板档案映射名称与角色()
    {
        var (controller, _, _, _) = Build(2);

        var fans = controller.DetectFans();

        Assert.Equal(2, fans.Count);
        Assert.Equal("CPU 风扇", fans[0].Name);
        Assert.Equal(FanRole.Cpu, fans[0].Role);
        Assert.Equal("水泵 (W_PUMP)", fans[1].Name);
        Assert.Equal(FanRole.Pump, fans[1].Role);
    }

    [Fact]
    public void DetectFans_无控制通道_返回空()
    {
        var (controller, _, _, _) = Build(0);

        Assert.Empty(controller.DetectFans());
    }

    #endregion

    #region 元数据

    [Fact]
    public void 构造后_Id与ChipName可用且带前缀()
    {
        var (controller, _, _, _) = Build(1);

        Assert.Equal("TestChip", controller.ChipName);
        Assert.StartsWith("nuvoton:", controller.Id);
    }

    #endregion

    #region P0-2 —— BoardProfile 限幅与转速换算真正消费（兑现 v0.4 承诺）

    private static (IFanController Controller, FakeHardware Hardware, IReadOnlyList<FakeControl> Controls, StubTachService Tach)
        BuildWithBoardProfile(BoardProfile profile, int channels, Func<int, float?>? rpmByTach = null) =>
        FanControllerHarness.Build(
            (hw, name, tach) => new NuvotonNCTController(hw, name, tach, profile),
            channels,
            rpmByTach);

    private static BoardProfile CpuBoardProfile(byte minDuty, byte maxDuty, double rpmMultiplier) =>
        new BoardProfile(
            "Test Board",
            "Nuvoton NCT6797D",
            [
                new FanChannelMap(
                    "CPU_FAN",
                    null,
                    minDuty,
                    maxDuty,
                    rpmMultiplier,
                    PwmIndex: 0,
                    TachIndex: 1,
                    FanRole.Cpu)
            ]);

    [Fact]
    public async Task SetDutyAsync_板级MinDuty优先于全局FanDutyLimits_低于Min被抬到Min()
    {
        // P0-2 验收（MS-7C94 风格档设 MinDuty=20）：输入 5 应被钳到 20，
        // 既不被拉到 0，也不走全局 AbsoluteMinimum(10)。
        var (controller, _, controls, _) = BuildWithBoardProfile(CpuBoardProfile(20, 90, 1.0), 1);

        await controller.SetDutyAsync(0, 5);

        Assert.Equal(20f, controls[0].LastSoftwareSet);
    }

    [Fact]
    public async Task SetDutyAsync_板级MaxDuty优先_高于Max被钳到Max()
    {
        var (controller, _, controls, _) = BuildWithBoardProfile(CpuBoardProfile(20, 90, 1.0), 1);

        await controller.SetDutyAsync(0, 95);

        Assert.Equal(90f, controls[0].LastSoftwareSet);
    }

    [Theory]
    [InlineData(0)]   // 0% 停转仍原样透传，不受 MinDuty 影响
    [InlineData(50)]  // 区间内原样
    [InlineData(90)]  // 边界
    public async Task SetDutyAsync_板级区间内或零速_不被MinMax改动(byte input)
    {
        var (controller, _, controls, _) = BuildWithBoardProfile(CpuBoardProfile(20, 90, 1.0), 1);

        await controller.SetDutyAsync(0, input);

        Assert.Equal((float)input, controls[0].LastSoftwareSet);
    }

    [Fact]
    public async Task GetSpeedAsync_板级RpmMultiplier生效_转速被换算()
    {
        // P0-2 验收：RpmMultiplier=2.0，tach 返回 1000 -> 控制器返回 2000。
        var (controller, _, _, _) = BuildWithBoardProfile(CpuBoardProfile(20, 100, 2.0), 1, _ => 1000f);

        var rpm = await controller.GetSpeedAsync(0);

        Assert.Equal(2000f, rpm);
    }

    [Fact]
    public async Task GetSpeedAsync_板级RpmMultiplier为1_转速不变()
    {
        var (controller, _, _, _) = BuildWithBoardProfile(CpuBoardProfile(20, 100, 1.0), 1, _ => 1500f);

        var rpm = await controller.GetSpeedAsync(0);

        Assert.Equal(1500f, rpm);
    }

    [Fact]
    public async Task SetDutyAsync_无BoardProfile_回退全局FanDutyLimits_行为不变()
    {
        // fail-safe：无 BoardProfile 时与改造前完全一致（全局限幅，绝不被板级字段影响）。
        var (controller, _, controls, _) = Build(1);

        await controller.SetDutyAsync(0, 5);

        Assert.Equal((float)FanDutyLimits.Clamp(5), controls[0].LastSoftwareSet);
        Assert.Equal(10f, controls[0].LastSoftwareSet); // 全局 AbsoluteMinimum
    }

    #endregion
}
