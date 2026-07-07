using System.Text;
using FanTuner.Application.Diagnostics;
using FanTuner.Domain.Enums;

namespace FanTuner.Infrastructure.Export;

public static class DiagnosticsReportExporter
{
    public static string Export(HardwareDiagnosticsSnapshot snapshot)
    {
        var builder = new StringBuilder();
        builder.AppendLine("FanTuner Hardware Diagnostics");
        builder.AppendLine($"Generated: {snapshot.GeneratedAt:O}");
        builder.AppendLine();

        builder.AppendLine("[System]");
        builder.AppendLine($"Administrator: {snapshot.IsAdministrator}");
        builder.AppendLine($"LHM Initialized: {snapshot.LhmInitialized}");
        builder.AppendLine();

        var capability = snapshot.Capability;
        if (capability is not null)
        {
            builder.AppendLine("[Capability]");
            builder.AppendLine($"Mapping Tier: {FormatTier(capability.MappingTier)}");
            builder.AppendLine($"Motherboard: {capability.MotherboardName ?? "Unknown"}");
            builder.AppendLine($"Super I/O: {capability.SuperIoChipName ?? "Unknown"}");
            builder.AppendLine($"PWM Write: {capability.CanWriteFanPwm}");
            builder.AppendLine($"RPM Read: {capability.CanReadFanRpm}");
            builder.AppendLine($"Tach Reflection: {capability.UsesReflectionForTach}");
            builder.AppendLine($"Summary: {capability.Summary}");
            builder.AppendLine();
        }

        builder.AppendLine("[Channels]");
        builder.AppendLine("pwm_index,tach_index,controller,sensor_name,display_name,role,verified,controllable,rpm,duty,tach_quality");
        foreach (var channel in snapshot.Channels)
        {
            builder.Append(channel.PwmIndex);
            builder.Append(',');
            builder.Append(channel.TachIndex);
            builder.Append(',');
            builder.Append(channel.ControllerId);
            builder.Append(',');
            builder.Append(channel.SensorName);
            builder.Append(',');
            builder.Append(channel.DisplayName);
            builder.Append(',');
            builder.Append(channel.Role);
            builder.Append(',');
            builder.Append(channel.IsVerified ? "Yes" : "No");
            builder.Append(',');
            builder.Append(channel.IsControllable);
            builder.Append(',');
            builder.Append(channel.SpeedRpm);
            builder.Append(',');
            builder.Append(channel.DutyPercent);
            builder.Append(',');
            builder.AppendLine(channel.TachQuality);
        }

        builder.AppendLine();
        builder.AppendLine("[Safety Alerts]");
        if (snapshot.Alerts.Count == 0)
        {
            builder.AppendLine("None");
        }
        else
        {
            foreach (var alert in snapshot.Alerts)
                builder.AppendLine($"{alert.Severity}: {alert.Message}");
        }

        builder.AppendLine();
        builder.AppendLine("[Raw Temperature Sensors]");
        foreach (var sensor in snapshot.RawTemperatureSensors.Take(40))
            builder.AppendLine($"{sensor.HardwareName} / {sensor.Name}: {sensor.Value:F1}°C");

        return builder.ToString();
    }

    private static string FormatTier(HardwareMappingTier tier) => tier switch
    {
        HardwareMappingTier.Verified => "Verified",
        HardwareMappingTier.Fallback => "Fallback",
        _ => "Unknown"
    };
}
