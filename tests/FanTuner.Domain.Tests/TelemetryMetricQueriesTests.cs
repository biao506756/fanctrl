using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Domain.Tests;

public sealed class TelemetryMetricQueriesTests
{
    [Fact]
    public void Cpu_total_load_uses_total_even_when_a_core_is_busier()
    {
        var total = Metric("CPU Total", 42, TelemetryMetricGroup.Cpu, TelemetryMetricType.Load);
        TelemetryMetric[] metrics = [Metric("CPU Core #1", 100), Metric("CPU Core Max", 100), total];

        Assert.Same(total, TelemetryMetricQueries.FindCpuTotalLoad(metrics));
    }

    [Fact]
    public void Cpu_total_load_is_unavailable_when_only_core_loads_exist()
    {
        TelemetryMetric[] metrics = [Metric("CPU Core #1", 100), Metric("CPU Core Max", 100)];

        Assert.Null(TelemetryMetricQueries.FindCpuTotalLoad(metrics));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-1)]
    [InlineData(101)]
    public void Cpu_total_load_rejects_invalid_values(float value)
    {
        Assert.Null(TelemetryMetricQueries.FindCpuTotalLoad([Metric("CPU Total", value)]));
    }

    [Fact]
    public void Cpu_total_load_accepts_idle_zero_but_not_invalid_flag()
    {
        var idle = Metric("CPU Total", 0);
        Assert.Same(idle, TelemetryMetricQueries.FindCpuTotalLoad([idle]));
        Assert.Null(TelemetryMetricQueries.FindCpuTotalLoad([idle with { IsValid = false }]));
    }

    [Fact]
    public void Cpu_power_uses_package_instead_of_summing_or_selecting_other_power()
    {
        var package = Metric("CPU Package", 75, TelemetryMetricGroup.Cpu, TelemetryMetricType.Power);
        TelemetryMetric[] metrics = [Metric("CPU PPT Limit", 142, TelemetryMetricGroup.Cpu, TelemetryMetricType.Power), package];

        Assert.Same(package, TelemetryMetricQueries.FindCpuPackagePower(metrics));
    }

    [Fact]
    public void Cpu_clock_does_not_use_bus_clock()
    {
        var core = Metric("Core #1", 4200, TelemetryMetricGroup.Cpu, TelemetryMetricType.Clock);
        Assert.Same(core, TelemetryMetricQueries.FindCpuClock([Metric("Bus Speed", 100, TelemetryMetricGroup.Cpu, TelemetryMetricType.Clock), core]));
        Assert.Null(TelemetryMetricQueries.FindCpuClock([Metric("Bus Speed", 100, TelemetryMetricGroup.Cpu, TelemetryMetricType.Clock)]));
    }

    [Fact]
    public void Gpu_core_and_memory_load_remain_distinct()
    {
        var core = Metric("GPU Core", 34, TelemetryMetricGroup.Gpu);
        var memory = Metric("GPU Memory", 80, TelemetryMetricGroup.Gpu);
        var controller = Metric("GPU Memory Controller", 95, TelemetryMetricGroup.Gpu);

        Assert.Same(core, TelemetryMetricQueries.FindGpuCoreLoad([controller, memory, core]));
        Assert.Same(memory, TelemetryMetricQueries.FindGpuMemoryLoad([controller, memory, core]));
        Assert.Null(TelemetryMetricQueries.FindGpuCoreLoad([controller, memory]));
    }

    [Fact]
    public void Physical_memory_queries_never_return_virtual_memory()
    {
        var physical = Metric("Memory", 20, TelemetryMetricGroup.Memory) with { Id = "/ram/load/0", HardwareName = "Total Memory" };
        var virtualMemory = physical with { Id = "/vram/load/1", HardwareName = "Virtual Memory", Value = 90 };

        Assert.Same(physical, TelemetryMetricQueries.FindMemoryLoad([virtualMemory, physical]));
        Assert.Null(TelemetryMetricQueries.FindMemoryLoad([virtualMemory]));
    }

    [Fact]
    public void Memory_queries_keep_used_and_available_separate()
    {
        var used = Metric("Memory Used", 10, TelemetryMetricGroup.Memory, TelemetryMetricType.Data) with { HardwareName = "Total Memory" };
        var available = used with { SensorName = "Memory Available", Value = 22 };

        Assert.Same(used, TelemetryMetricQueries.FindMemoryUsed([available, used]));
        Assert.Same(available, TelemetryMetricQueries.FindMemoryAvailable([available, used]));
    }

    [Fact]
    public void Motherboard_temperature_uses_named_board_sensor_not_hot_chipset()
    {
        var board = Metric("System", 36, TelemetryMetricGroup.Motherboard, TelemetryMetricType.Temperature);
        var chipset = board with { SensorName = "Chipset", Value = 80 };

        Assert.Same(board, TelemetryMetricQueries.FindMotherboardTemperature([chipset, board]));
        Assert.Null(TelemetryMetricQueries.FindMotherboardTemperature([chipset]));
    }

    [Fact]
    public void Generic_query_rejects_nonfinite_and_out_of_range_metrics()
    {
        Assert.Null(TelemetryMetricQueries.FindFirst([Metric("CPU Total", float.PositiveInfinity)], TelemetryMetricGroup.Cpu, TelemetryMetricType.Load));
        Assert.Null(TelemetryMetricQueries.FindFirst([Metric("CPU Total", 200)], TelemetryMetricGroup.Cpu, TelemetryMetricType.Load));
    }

    private static TelemetryMetric Metric(string name, float value, TelemetryMetricGroup group = TelemetryMetricGroup.Cpu,
        TelemetryMetricType type = TelemetryMetricType.Load)
        => new("/test/" + name, "Test hardware", name, type, group, type == TelemetryMetricType.Data ? "GiB" : "%", value, true);
}
