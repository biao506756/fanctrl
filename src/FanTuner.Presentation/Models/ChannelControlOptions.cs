using FanTuner.Domain.Enums;

namespace FanTuner.Presentation.Models;

public sealed class TemperatureSourceOption
{
    public required TemperatureSourceMode Mode { get; init; }
    public required string Title { get; init; }

    public static IReadOnlyList<TemperatureSourceOption> All { get; } =
    [
        new() { Mode = TemperatureSourceMode.CpuCcdAverage, Title = "CPU CCD 平均" },
        new() { Mode = TemperatureSourceMode.CpuPackage, Title = "CPU Package" },
        new() { Mode = TemperatureSourceMode.GpuCore, Title = "GPU 核心" },
        new() { Mode = TemperatureSourceMode.GpuHotspot, Title = "GPU 热点" },
        new() { Mode = TemperatureSourceMode.MaxCpuGpu, Title = "CPU/GPU 最高" },
        new() { Mode = TemperatureSourceMode.MaxAll, Title = "全部传感器最高" },
        new() { Mode = TemperatureSourceMode.MinAll, Title = "全部传感器最低" },
        new() { Mode = TemperatureSourceMode.AverageAll, Title = "全部传感器平均" },
        new() { Mode = TemperatureSourceMode.Chipset, Title = "芯片组" },
        new() { Mode = TemperatureSourceMode.Motherboard, Title = "主板" },
        new() { Mode = TemperatureSourceMode.Vrm, Title = "VRM" },
        new() { Mode = TemperatureSourceMode.CustomSensor, Title = "指定传感器" },
        new() { Mode = TemperatureSourceMode.Fixed, Title = "固定（手动）" },
    ];
}

public static class FanRoleDisplay
{
    public static string Format(FanRole role) => role switch
    {
        FanRole.Cpu => "CPU 风扇",
        FanRole.CpuSecondary => "CPU 副扇",
        FanRole.Pump => "水泵",
        FanRole.Chassis => "机箱风扇",
        FanRole.Chipset => "芯片组",
        FanRole.Gpu => "显卡",
        _ => "其他"
    };
}
