using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Policies;

public static class DefaultFanPolicyFactory
{
    public const byte PumpDefaultManualDuty = 70;
    public const byte PumpMinimumDuty = 60;

    public static FanChannelPolicy CreateForRole(
        string controllerId,
        int fanIndex,
        string displayName,
        FanRole role,
        ControlProfile? legacyProfile = null)
    {
        var channelId = FanChannelIds.Format(controllerId, fanIndex);
        var legacyCurve = legacyProfile?.FanCurves.FirstOrDefault() ?? DefaultFanCurves.CreateBalancedCurve();
        var legacyMode = legacyProfile?.Mode ?? ControlMode.Curve;
        var legacyManual = legacyProfile?.ManualDuty ?? (byte)50;

        return role switch
        {
            FanRole.Pump => new FanChannelPolicy
            {
                ChannelId = channelId,
                DisplayName = displayName,
                Role = role,
                Mode = ControlMode.Manual,
                ManualDuty = PumpDefaultManualDuty,
                Curve = CloneCurve(legacyCurve),
                TemperatureSource = TemperatureSourceMode.Fixed,
                MinimumDuty = PumpMinimumDuty,
                MaximumDuty = 100
            },
            FanRole.Chassis => new FanChannelPolicy
            {
                ChannelId = channelId,
                DisplayName = displayName,
                Role = role,
                Mode = legacyMode == ControlMode.Manual ? ControlMode.Manual : ControlMode.Curve,
                ManualDuty = legacyManual,
                Curve = CloneCurve(legacyCurve),
                TemperatureSource = TemperatureSourceMode.MaxCpuGpu,
                MinimumDuty = 20,
                MaximumDuty = 100
            },
            FanRole.Chipset => new FanChannelPolicy
            {
                ChannelId = channelId,
                DisplayName = displayName,
                Role = role,
                Mode = ControlMode.Curve,
                ManualDuty = legacyManual,
                Curve = CloneCurve(legacyCurve),
                TemperatureSource = TemperatureSourceMode.Chipset,
                MinimumDuty = 20,
                MaximumDuty = 100
            },
            FanRole.Cpu or FanRole.CpuSecondary => new FanChannelPolicy
            {
                ChannelId = channelId,
                DisplayName = displayName,
                Role = role,
                Mode = legacyMode,
                ManualDuty = legacyManual,
                Curve = CloneCurve(legacyCurve),
                TemperatureSource = TemperatureSourceMode.CpuCcdAverage,
                MinimumDuty = 20,
                MaximumDuty = 100
            },
            _ => new FanChannelPolicy
            {
                ChannelId = channelId,
                DisplayName = displayName,
                Role = role,
                Mode = legacyMode,
                ManualDuty = legacyManual,
                Curve = CloneCurve(legacyCurve),
                TemperatureSource = TemperatureSourceMode.CpuCcdAverage,
                MinimumDuty = 20,
                MaximumDuty = 100
            }
        };
    }

    public static void Normalize(FanChannelPolicy policy)
    {
        policy.ManualDuty = Math.Clamp(policy.ManualDuty, (byte)0, (byte)100);
        policy.MinimumDuty = Math.Clamp(policy.MinimumDuty, (byte)0, (byte)100);
        policy.MaximumDuty = Math.Clamp(policy.MaximumDuty, policy.MinimumDuty, (byte)100);

        if (policy.Role == FanRole.Pump)
        {
            policy.MinimumDuty = Math.Max(policy.MinimumDuty, PumpMinimumDuty);
            policy.Mode = ControlMode.Manual;
            policy.TemperatureSource = TemperatureSourceMode.Fixed;
            if (policy.ManualDuty < policy.MinimumDuty)
                policy.ManualDuty = policy.MinimumDuty;
        }

        if (policy.Curve.CurvePoints.Count == 0)
            policy.Curve = CloneCurve(DefaultFanCurves.CreateBalancedCurve());

        policy.CustomSensorId ??= string.Empty;
        if (policy.TemperatureSource != TemperatureSourceMode.CustomSensor)
            policy.CustomSensorId = string.Empty;
    }

    private static FanCurve CloneCurve(FanCurve source) => new()
    {
        MinDuty = source.MinDuty,
        MaxDuty = source.MaxDuty,
        Hysteresis = source.Hysteresis,
        StepSize = source.StepSize,
        ResponseTime = source.ResponseTime,
        AllowZeroRpm = source.AllowZeroRpm,
        StopTemperature = source.StopTemperature,
        StartTemperature = source.StartTemperature,
        CurvePoints = source.CurvePoints.ToList()
    };
}
