using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Domain.Services;

public enum ProfilePresetKind
{
    Quiet,
    Balanced,
    Performance,
    Smart,
    PumpFixed
}

public static class ProfilePresets
{
    public static IReadOnlyList<ProfilePresetKind> All { get; } =
    [
        ProfilePresetKind.Quiet,
        ProfilePresetKind.Balanced,
        ProfilePresetKind.Performance,
        ProfilePresetKind.Smart,
        ProfilePresetKind.PumpFixed
    ];

    public static string GetDisplayName(ProfilePresetKind kind) => kind switch
    {
        ProfilePresetKind.Quiet => "安静自动",
        ProfilePresetKind.Balanced => "普通自动",
        ProfilePresetKind.Performance => "性能自动",
        ProfilePresetKind.Smart => "智能自动",
        ProfilePresetKind.PumpFixed => "水泵固定",
        _ => kind.ToString()
    };

    public static ControlProfile Create(ProfilePresetKind kind, string name)
    {
        var profile = kind switch
        {
            ProfilePresetKind.Quiet => CreateQuietProfile(name),
            ProfilePresetKind.Balanced => CreateBalancedProfile(name),
            ProfilePresetKind.Performance => CreatePerformanceProfile(name),
            ProfilePresetKind.Smart => CreateSmartProfile(name),
            ProfilePresetKind.PumpFixed => CreatePumpFixedProfile(name),
            _ => CreateBalancedProfile(name)
        };

        profile.Name = name;
        return profile;
    }

    public static FanCurve CreateQuietCurve() => new()
    {
        MinDuty = 20,
        MaxDuty = 85,
        Hysteresis = 2f,
        StepSize = 1,
        CurvePoints =
        [
            new CurvePoint(35, 20),
            new CurvePoint(45, 22),
            new CurvePoint(55, 28),
            new CurvePoint(65, 36),
            new CurvePoint(75, 48),
            new CurvePoint(85, 62),
            new CurvePoint(90, 75),
        ]
    };

    public static FanCurve CreatePerformanceCurve() => new()
    {
        MinDuty = 30,
        MaxDuty = 100,
        Hysteresis = 1f,
        StepSize = 2,
        CurvePoints =
        [
            new CurvePoint(30, 35),
            new CurvePoint(40, 45),
            new CurvePoint(50, 55),
            new CurvePoint(60, 68),
            new CurvePoint(70, 82),
            new CurvePoint(80, 95),
            new CurvePoint(85, 100),
        ]
    };

    private static ControlProfile CreateQuietProfile(string name) => new()
    {
        Name = name,
        Mode = ControlMode.Curve,
        ManualDuty = 35,
        FanCurves = [CreateQuietCurve()]
    };

    private static ControlProfile CreateBalancedProfile(string name) => new()
    {
        Name = name,
        Mode = ControlMode.Curve,
        ManualDuty = 50,
        FanCurves = [DefaultFanCurves.CreateBalancedCurve()]
    };

    private static ControlProfile CreatePerformanceProfile(string name) => new()
    {
        Name = name,
        Mode = ControlMode.Curve,
        ManualDuty = 70,
        FanCurves = [CreatePerformanceCurve()]
    };

    private static ControlProfile CreateSmartProfile(string name) => new()
    {
        Name = name,
        Mode = ControlMode.Curve,
        ManualDuty = 50,
        FanCurves = [DefaultFanCurves.CreateBalancedCurve()],
        UseSmartAirflow = true
    };

    private static ControlProfile CreatePumpFixedProfile(string name) => new()
    {
        Name = name,
        Mode = ControlMode.Manual,
        ManualDuty = 70,
        FanCurves = [DefaultFanCurves.CreateBalancedCurve()]
    };
}
