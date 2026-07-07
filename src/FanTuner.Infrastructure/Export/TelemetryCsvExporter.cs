using System.Globalization;
using System.Text;
using FanTuner.Application.History;

namespace FanTuner.Infrastructure.Export;

public static class TelemetryCsvExporter
{
    public static string Export(IReadOnlyList<TelemetryHistorySample> samples)
    {
        var builder = new StringBuilder();
        builder.AppendLine("timestamp,cpu_temp_c,gpu_temp_c,cpu_power_w,gpu_power_w,avg_fan_rpm,avg_fan_duty_pct");

        foreach (var sample in samples)
        {
            builder.Append(sample.Timestamp.ToString("O", CultureInfo.InvariantCulture));
            builder.Append(',');
            builder.Append(sample.CpuTemperatureCelsius.ToString(CultureInfo.InvariantCulture));
            builder.Append(',');
            builder.Append(FormatNullable(sample.GpuTemperatureCelsius));
            builder.Append(',');
            builder.Append(FormatNullable(sample.CpuPowerWatts));
            builder.Append(',');
            builder.Append(FormatNullable(sample.GpuPowerWatts));
            builder.Append(',');
            builder.Append(sample.AverageFanSpeedRpm.ToString(CultureInfo.InvariantCulture));
            builder.Append(',');
            builder.Append(sample.AverageFanDutyPercent.ToString(CultureInfo.InvariantCulture));
            builder.AppendLine();
        }

        return builder.ToString();
    }

    public static string ExportDetailed(IReadOnlyList<TelemetryHistorySample> samples)
    {
        var builder = new StringBuilder();
        builder.AppendLine("timestamp,channel_id,display_name,speed_rpm,duty_pct,is_pump");

        foreach (var sample in samples)
        {
            foreach (var fan in sample.Fans)
            {
                builder.Append(sample.Timestamp.ToString("O", CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.Append(Escape(fan.ChannelId));
                builder.Append(',');
                builder.Append(Escape(fan.DisplayName));
                builder.Append(',');
                builder.Append(fan.SpeedRpm.ToString(CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.Append(fan.DutyPercent.ToString(CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.Append(fan.IsPump ? "1" : "0");
                builder.AppendLine();
            }
        }

        return builder.ToString();
    }

    private static string FormatNullable(float? value)
        => value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : string.Empty;

    private static string Escape(string value)
    {
        if (!value.Contains(',') && !value.Contains('"'))
            return value;

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
