using FanTuner.Application.Profiles;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Tests;

public sealed class ProfileConfigurationNormalizerTests
{
    [Fact]
    public void Normalize_empty_profiles_uses_default()
    {
        var result = ProfileConfigurationNormalizer.Normalize(new ProfileStoreData([], "Default", 0));

        Assert.Equal(1, result.SchemaVersion);
        Assert.Single(result.Profiles);
        Assert.Equal("Default", result.ActiveProfileName);
        Assert.Equal(ControlMode.Curve, result.Profiles[0].Mode);
    }

    [Fact]
    public void Normalize_clamps_manual_duty_and_invalid_curve_points()
    {
        var profile = new ControlProfile
        {
            Name = "Custom",
            IsActive = true,
            Mode = ControlMode.Manual,
            ManualDuty = 10,
            FanCurves =
            [
                new FanCurve
                {
                    MinDuty = 20,
                    MaxDuty = 100,
                    CurvePoints =
                    [
                        new CurvePoint(60, 150),
                        new CurvePoint(40, 30)
                    ]
                }
            ]
        };

        var result = ProfileConfigurationNormalizer.Normalize(new ProfileStoreData([profile], "Custom", 0));
        var normalized = result.Profiles[0];

        Assert.Equal((byte)20, normalized.ManualDuty);
        Assert.Single(normalized.FanCurves[0].CurvePoints);
        Assert.Equal(40, normalized.FanCurves[0].CurvePoints[0].TemperatureCelsius);
    }

    [Fact]
    public void Normalize_unknown_active_profile_falls_back_to_first()
    {
        var profile = new ControlProfile { Name = "Only", IsActive = false, Mode = ControlMode.Curve };
        var result = ProfileConfigurationNormalizer.Normalize(new ProfileStoreData([profile], "Missing", 1));

        Assert.Equal("Only", result.ActiveProfileName);
        Assert.True(result.Profiles[0].IsActive);
    }

    [Fact]
    public void NormalizeProfile_maps_smart_mode_to_curve()
    {
        var profile = new ControlProfile { Name = "S", Mode = ControlMode.Smart };
        var normalized = ProfileConfigurationNormalizer.NormalizeProfile(profile);

        Assert.Equal(ControlMode.Curve, normalized.Mode);
    }
}
