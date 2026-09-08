using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;
using FanTuner.HAL.Profiles;

namespace FanTuner.Application.Diagnostics;

public sealed record ChannelDiagnosticRow(
    int PwmIndex,
    int TachIndex,
    string ControllerId,
    string SensorName,
    string DisplayName,
    FanRole Role,
    bool IsVerified,
    bool IsControllable,
    float SpeedRpm,
    byte DutyPercent,
    string TachQuality);

public sealed record HardwareDiagnosticsSnapshot(
    DateTimeOffset GeneratedAt,
    bool IsAdministrator,
    bool LhmInitialized,
    HardwareCapability? Capability,
    IReadOnlyList<ChannelDiagnosticRow> Channels,
    IReadOnlyList<SafetyAlert> Alerts,
    IReadOnlyList<SensorReading> RawTemperatureSensors);

public sealed class HardwareDiagnosticsBuilder
{
    public HardwareDiagnosticsSnapshot Build(
        ControlEngineState state,
        IHardwareSession hardwareSession,
        HardwareCapability? capability)
    {
        var profile = hardwareSession.FanTachService.ActiveProfile;
        var isVerified = MotherboardFanProfiles.IsVerified(profile);
        var fans = state.Zones
            .SelectMany(z => z.Fans)
            .Where(f => f.IsControllable && !f.IsGpu)
            .ToList();
        var channels = new List<ChannelDiagnosticRow>();

        foreach (var fan in fans)
        {
            var pwmIndex = fan.Index;
            var mappedChannel = MotherboardFanProfiles.FindByPwmIndex(profile, pwmIndex);
            var tachIndex = mappedChannel?.TachIndex ?? fan.Index;
            channels.Add(new ChannelDiagnosticRow(
                pwmIndex,
                tachIndex,
                fan.ControllerId,
                fan.Name,
                mappedChannel?.DisplayName
                    ?? (string.IsNullOrWhiteSpace(fan.DisplayName) ? fan.Name : fan.DisplayName),
                mappedChannel?.Role ?? fan.Role,
                isVerified && mappedChannel is not null,
                fan.IsControllable,
                fan.CurrentSpeed,
                fan.CurrentDuty,
                fan.TachQuality));
        }

        var sensors = state.Sensors
            .Where(s => s.Type == SensorType.Temperature)
            .OrderByDescending(s => s.Value)
            .ToList();

        return new HardwareDiagnosticsSnapshot(
            state.Timestamp,
            IsRunningAsAdministrator(),
            hardwareSession.FanControllers.Count > 0 || hardwareSession.SensorProviders.Count > 0,
            capability ?? state.Capability,
            channels,
            state.Alerts ?? [],
            sensors);
    }

    private static bool IsRunningAsAdministrator()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(identity);
            return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }
}
