using FanTuner.Application.History;
using FanTuner.Infrastructure.Export;

namespace FanTuner.Application.Tests;

public sealed class TelemetryCsvExporterTests
{
    [Fact]
    public void Export_writes_header_and_values()
    {
        var samples = new List<TelemetryHistorySample>
        {
            new(
                DateTimeOffset.Parse("2026-07-06T10:00:00Z"),
                62f,
                55f,
                95f,
                72f,
                900f,
                45,
                [])
        };

        var csv = TelemetryCsvExporter.Export(samples);

        Assert.Contains("timestamp,cpu_temp_c", csv);
        Assert.Contains("62", csv);
        Assert.Contains("900", csv);
    }

    [Fact]
    public void ExportDetailed_writes_fan_rows()
    {
        var samples = new List<TelemetryHistorySample>
        {
            new(
                DateTimeOffset.Parse("2026-07-06T10:00:00Z"),
                62f,
                null,
                null,
                null,
                900f,
                45,
                [new FanHistorySample("nct6796d:0", "CPU Fan", 900, 45, false)])
        };

        var csv = TelemetryCsvExporter.ExportDetailed(samples);

        Assert.Contains("channel_id,display_name", csv);
        Assert.Contains("CPU Fan", csv);
    }
}
