using FanTuner.Application.Policies;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Profiles;

public static class ProfileConfigurationNormalizer
{
    public const int LegacySchemaVersion = 1;
    public const int PerChannelPolicySchemaVersion = 2;
    public const int CurrentSchemaVersion = 4;

    public static ProfileStoreData Normalize(ProfileStoreData input)
    {
        var schemaVersion = input.SchemaVersion <= 0 ? LegacySchemaVersion : input.SchemaVersion;
        if (schemaVersion >= PerChannelPolicySchemaVersion && schemaVersion < CurrentSchemaVersion)
            schemaVersion = CurrentSchemaVersion;
        var profiles = input.Profiles.Select(NormalizeProfile).Where(p => !string.IsNullOrWhiteSpace(p.Name)).ToList();

        if (profiles.Count == 0)
            profiles.Add(CreateDefaultProfile());

        var activeName = ResolveActiveProfileName(profiles, input.ActiveProfileName);
        foreach (var profile in profiles)
            profile.IsActive = profile.Name.Equals(activeName, StringComparison.OrdinalIgnoreCase);

        return new ProfileStoreData(profiles, activeName, schemaVersion);
    }

    public static ControlProfile NormalizeProfile(ControlProfile profile)
    {
        profile.Name = string.IsNullOrWhiteSpace(profile.Name) ? "Default" : profile.Name.Trim();
        profile.ManualDuty = Math.Clamp(profile.ManualDuty, (byte)20, (byte)100);
        profile.CoolingPreference = Math.Clamp(profile.CoolingPreference, 0, 100);

        if (profile.FanCurves.Count == 0)
            profile.FanCurves.Add(DefaultFanCurves.CreateBalancedCurve());

        foreach (var curve in profile.FanCurves)
            NormalizeCurve(curve);

        if (profile.Mode == ControlMode.Smart)
            profile.Mode = ControlMode.Curve;

        foreach (var channel in profile.ChannelPolicies)
            DefaultFanPolicyFactory.Normalize(channel);

        return profile;
    }

    private static void NormalizeCurve(FanCurve curve)
    {
        curve.MinDuty = Math.Clamp(curve.MinDuty, (byte)0, (byte)100);
        curve.MaxDuty = Math.Clamp(curve.MaxDuty, curve.MinDuty, (byte)100);
        curve.Hysteresis = Math.Max(0f, curve.Hysteresis);
        curve.StepSize = (byte)Math.Max(0, (int)curve.StepSize);

        curve.CurvePoints = curve.CurvePoints
            .Where(p => p.DutyPercent is >= 0 and <= 100)
            .OrderBy(p => p.TemperatureCelsius)
            .ToList();

        if (curve.CurvePoints.Count == 0)
            curve.CurvePoints.AddRange(DefaultFanCurves.CreateBalancedCurve().CurvePoints);
    }

    private static string ResolveActiveProfileName(IReadOnlyList<ControlProfile> profiles, string? requested)
    {
        if (!string.IsNullOrWhiteSpace(requested))
        {
            var match = profiles.FirstOrDefault(p =>
                p.Name.Equals(requested, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return match.Name;
        }

        return profiles.FirstOrDefault(p => p.IsActive)?.Name ?? profiles[0].Name;
    }

    public static ControlProfile CreateDefaultProfile() => new()
    {
        Name = "Default",
        IsActive = true,
        Mode = ControlMode.Curve,
        ManualDuty = 50,
        FanCurves = [DefaultFanCurves.CreateBalancedCurve()]
    };
}
