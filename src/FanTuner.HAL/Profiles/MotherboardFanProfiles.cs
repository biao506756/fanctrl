namespace FanTuner.HAL.Profiles;

using FanTuner.Domain.Enums;

public sealed record FanChannelProfile(
    int PwmIndex,
    int TachIndex,
    string DisplayName,
    FanRole Role,
    bool Optional = false,
    /// <summary>
    /// Board-profile channel floor for duty (%) when set. <c>null</c> means "use the global
    /// <see cref="FanDutyLimits"/>" — this keeps the legacy (no BoardProfile) path byte-for-byte
    /// identical. Consumed by <c>LhmFanControllerBase.SetDutyAsync</c>.
    /// </summary>
    double? MinDuty = null,
    /// <summary>
    /// Board-profile channel ceiling for duty (%) when set. <c>null</c> falls back to the global
    /// <see cref="FanDutyLimits"/>. Consumed by <c>LhmFanControllerBase.SetDutyAsync</c>.
    /// </summary>
    double? MaxDuty = null,
    /// <summary>
    /// RPM conversion multiplier from the BoardProfile channel. <c>null</c> means no conversion
    /// (legacy behavior). Consumed by <c>LhmFanControllerBase.GetSpeedAsync</c>.
    /// </summary>
    double? RpmMultiplier = null);

public sealed record MotherboardFanProfile(
    string Manufacturer,
    string ProductContains,
    IReadOnlyList<FanChannelProfile> Channels);

public static class MotherboardFanProfiles
{
    /// <summary>
    /// ASRock X570 Steel Legend — tach/PWM mapping aligned with LHM X570 Phantom Gaming 4
    /// and AIDA64 labels (CPU, CPU2, 南桥, 机箱#1).
    /// </summary>
    private static readonly MotherboardFanProfile X570SteelLegend = new(
        "ASRock",
        "X570 Steel Legend",
        [
            new FanChannelProfile(0, 1, "CPU 风扇", FanRole.Cpu),
            new FanChannelProfile(1, 2, "水泵 (W_PUMP)", FanRole.Pump),
            new FanChannelProfile(2, 5, "南桥风扇", FanRole.Chipset),
            new FanChannelProfile(3, 3, "机箱风扇 1", FanRole.Chassis),
            new FanChannelProfile(4, 4, "机箱风扇 2", FanRole.Chassis, Optional: true),
            new FanChannelProfile(5, 0, "机箱风扇 3", FanRole.Chassis, Optional: true),
            new FanChannelProfile(6, 6, "机箱风扇 4", FanRole.Chassis, Optional: true),
        ]);

    private static readonly MotherboardFanProfile DefaultNuvoton = new(
        "ASRock",
        "",
        [
            new FanChannelProfile(0, 0, "CPU 风扇", FanRole.Cpu),
            new FanChannelProfile(1, 1, "水泵 (W_PUMP)", FanRole.Pump),
            new FanChannelProfile(2, 2, "机箱风扇 1", FanRole.Chassis),
            new FanChannelProfile(3, 3, "机箱风扇 2", FanRole.Chassis),
            new FanChannelProfile(4, 4, "机箱风扇 3", FanRole.Chassis, Optional: true),
            new FanChannelProfile(5, 5, "机箱风扇 4", FanRole.Chassis, Optional: true),
            new FanChannelProfile(6, 6, "机箱风扇 5", FanRole.Chassis, Optional: true),
        ]);

    private static readonly IReadOnlyList<MotherboardFanProfile> KnownProfiles =
    [
        X570SteelLegend,
    ];

    public static bool IsVerified(MotherboardFanProfile profile)
        => !string.IsNullOrWhiteSpace(profile.ProductContains)
           && profile.ProductContains.Contains("X570 Steel Legend", StringComparison.OrdinalIgnoreCase);

    public static MotherboardFanProfile Resolve(string? motherboardName)
    {
        if (string.IsNullOrWhiteSpace(motherboardName))
            return DefaultNuvoton;

        foreach (var profile in KnownProfiles)
        {
            if (motherboardName.Contains(profile.Manufacturer, StringComparison.OrdinalIgnoreCase)
                && motherboardName.Contains(profile.ProductContains, StringComparison.OrdinalIgnoreCase))
            {
                return profile;
            }
        }

        return DefaultNuvoton;
    }

    public static FanChannelProfile? FindByPwmIndex(MotherboardFanProfile profile, int pwmIndex)
    {
        return profile.Channels.FirstOrDefault(c => c.PwmIndex == pwmIndex);
    }
}
