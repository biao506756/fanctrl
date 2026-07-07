using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Domain.Tests;

public sealed class TelemetryMetricQueriesTests
{
    [Fact]
    public void FormatDisplay_formats_clock_and_power()
    {
        var clock = new TelemetryMetric("c1", "CPU", "Core #1", TelemetryMetricType.Clock, TelemetryMetricGroup.Cpu, "MHz", 4200, true);
        var power = new TelemetryMetric("p1", "GPU", "Power", TelemetryMetricType.Power, TelemetryMetricGroup.Gpu, "W", 85.5f, true);

        Assert.Equal("4200 MHz", TelemetryMetricQueries.FormatDisplay(clock));
        Assert.Equal("85.5 W", TelemetryMetricQueries.FormatDisplay(power));
    }

    [Fact]
    public void FindFirst_returns_highest_matching_metric()
    {
        var metrics = new List<TelemetryMetric>
        {
            new("c1", "CPU", "Core #1", TelemetryMetricType.Clock, TelemetryMetricGroup.Cpu, "MHz", 3800, true),
            new("c2", "CPU", "Core #2", TelemetryMetricType.Clock, TelemetryMetricGroup.Cpu, "MHz", 4200, true)
        };

        var found = TelemetryMetricQueries.FindFirst(metrics, TelemetryMetricGroup.Cpu, TelemetryMetricType.Clock);

        Assert.NotNull(found);
        Assert.Equal(4200, found!.Value);
    }
}
